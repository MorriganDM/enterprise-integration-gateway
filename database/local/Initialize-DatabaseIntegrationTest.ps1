#requires -Version 5.1
[CmdletBinding()]
param(
    [string] $RunId,

    [switch] $Demo,

    [ValidateRange(1024, 65535)]
    [int] $SqlPort = 14333,

    [string] $EnvironmentFile
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

if ($PSVersionTable.PSEdition -ne 'Desktop') {
    throw 'Run this local bootstrap script in Windows PowerShell 5.1 so Export-Clixml uses the current-user DPAPI store.'
}

if ([string]::IsNullOrWhiteSpace($RunId)) {
    $randomBytes = New-Object byte[] 4
    $random = [System.Security.Cryptography.RandomNumberGenerator]::Create()
    try {
        $random.GetBytes($randomBytes)
    }
    finally {
        $random.Dispose()
    }

    $RunId = [DateTime]::UtcNow.ToString('yyyyMMddTHHmmssZ') + '_' + [BitConverter]::ToString($randomBytes).Replace('-', '')
}

if ($RunId -notmatch '^[A-Za-z0-9_]{1,32}$') {
    throw 'RunId must contain only ASCII letters, digits, and underscores (1 to 32 characters).'
}

$databaseName = 'EIG_Test_' + $RunId
$provisionerLogin = 'EIG_TestProvisioner_' + $RunId
$runtimeLogin = 'EIG_TestRuntime_' + $RunId
$secretRoot = Join-Path $env:LOCALAPPDATA 'EIG\SqlServer\tests'
if (!$EnvironmentFile) {
    $EnvironmentFile = Join-Path $env:LOCALAPPDATA 'EIG\SqlServer\eig-sql-dev\compose.env'
}
$provisionerCredentialPath = Join-Path $secretRoot ($databaseName + '.provisioner.xml')
$runtimeCredentialPath = Join-Path $secretRoot ($databaseName + '.runtime.xml')

if (-not (Test-Path -LiteralPath $environmentFile -PathType Leaf)) {
    throw 'The approved local SQL environment file is missing.'
}

if ((Test-Path -LiteralPath $provisionerCredentialPath) -or
    (Test-Path -LiteralPath $runtimeCredentialPath)) {
    throw 'A local credential file already exists for this run ID. Choose a new run ID; this script never overwrites credentials.'
}

$environmentValues = @{}
foreach ($line in [System.IO.File]::ReadAllLines($environmentFile)) {
    if ($line -match '^\s*([A-Za-z_][A-Za-z0-9_]*)=(.*)$') {
        $value = $Matches[2]
        if ($value.Length -ge 2 -and
            (($value[0] -eq '"' -and $value[$value.Length - 1] -eq '"') -or
             ($value[0] -eq "'" -and $value[$value.Length - 1] -eq "'"))) {
            $value = $value.Substring(1, $value.Length - 2)
        }

        $environmentValues[$Matches[1]] = $value
    }
}

$bootstrapPassword = $environmentValues['MSSQL_SA_PASSWORD']
if ([string]::IsNullOrWhiteSpace($bootstrapPassword)) {
    throw 'The approved SQL bootstrap credential is not present in the local environment file.'
}

function New-RunPassword {
    $bytes = New-Object byte[] 32
    $generator = [System.Security.Cryptography.RandomNumberGenerator]::Create()
    try {
        $generator.GetBytes($bytes)
    }
    finally {
        $generator.Dispose()
    }

    return 'Aa!' + [BitConverter]::ToString($bytes).Replace('-', '')
}

function New-SqlIdentifier([string] $value) {
    return '[' + $value.Replace(']', ']]') + ']'
}

function New-SqlLiteral([string] $value) {
    return "'" + $value.Replace("'", "''") + "'"
}

function New-LocalSqlConnectionString([string] $catalog, [string] $login, [string] $password) {
    $builder = New-Object System.Data.SqlClient.SqlConnectionStringBuilder
    $builder['Data Source'] = "tcp:127.0.0.1,$SqlPort"
    $builder['Initial Catalog'] = $catalog
    $builder['Integrated Security'] = $false
    $builder['User ID'] = $login
    $builder['Password'] = $password
    $builder['Encrypt'] = $true
    $builder['TrustServerCertificate'] = $false
    $builder['Connect Timeout'] = 5
    $builder['Persist Security Info'] = $false
    return $builder.ConnectionString
}

function New-LocalCredentialFile([string] $login, [string] $password, [string] $path) {
    $securePassword = ConvertTo-SecureString -String $password -AsPlainText -Force
    $credential = New-Object System.Management.Automation.PSCredential($login, $securePassword)
    $credential | Export-Clixml -Path $path
}

$provisionerPassword = New-RunPassword
$runtimePassword = New-RunPassword
$connection = $null

try {
    New-Item -ItemType Directory -Path $secretRoot -Force | Out-Null
    New-LocalCredentialFile $provisionerLogin $provisionerPassword $provisionerCredentialPath
    New-LocalCredentialFile $runtimeLogin $runtimePassword $runtimeCredentialPath

    $connectionString = New-LocalSqlConnectionString 'master' 'sa' $bootstrapPassword
    $connection = New-Object System.Data.SqlClient.SqlConnection($connectionString)
    $connection.Open()

    $editionCommand = $connection.CreateCommand()
    $editionCommand.CommandText = "SELECT CONVERT(nvarchar(128), SERVERPROPERTY('Edition'));"
    $editionCommand.CommandTimeout = 5
    $edition = [string] $editionCommand.ExecuteScalar()
    $editionCommand.Dispose()
    if ($edition -notmatch 'Developer') {
        throw 'The connected SQL Server edition is not Developer; no database was created.'
    }

    $existenceCommand = $connection.CreateCommand()
    $existenceCommand.CommandText = @'
SELECT
    CASE WHEN EXISTS (SELECT 1 FROM sys.databases WHERE name = @DatabaseName) THEN 1 ELSE 0 END,
    CASE WHEN EXISTS (SELECT 1 FROM sys.server_principals WHERE name = @ProvisionerLogin) THEN 1 ELSE 0 END,
    CASE WHEN EXISTS (SELECT 1 FROM sys.server_principals WHERE name = @RuntimeLogin) THEN 1 ELSE 0 END;
'@
    $existenceCommand.CommandTimeout = 5
    [void] $existenceCommand.Parameters.Add('@DatabaseName', [System.Data.SqlDbType]::NVarChar, 128)
    [void] $existenceCommand.Parameters.Add('@ProvisionerLogin', [System.Data.SqlDbType]::NVarChar, 128)
    [void] $existenceCommand.Parameters.Add('@RuntimeLogin', [System.Data.SqlDbType]::NVarChar, 128)
    $existenceCommand.Parameters['@DatabaseName'].Value = $databaseName
    $existenceCommand.Parameters['@ProvisionerLogin'].Value = $provisionerLogin
    $existenceCommand.Parameters['@RuntimeLogin'].Value = $runtimeLogin
    $existing = $existenceCommand.ExecuteReader()
    try {
        [void] $existing.Read()
        if ($existing.GetInt32(0) -ne 0 -or $existing.GetInt32(1) -ne 0 -or $existing.GetInt32(2) -ne 0) {
            throw 'A database or login already exists for this run ID. Nothing was overwritten or removed; choose a new run ID.'
        }
    }
    finally {
        $existing.Dispose()
        $existenceCommand.Dispose()
    }

    $databaseIdentifier = New-SqlIdentifier $databaseName
    $createDatabase = $connection.CreateCommand()
    $createDatabase.CommandText = "CREATE DATABASE $databaseIdentifier;"
    $createDatabase.CommandTimeout = 15
    [void] $createDatabase.ExecuteNonQuery()
    $createDatabase.Dispose()

    $provisionerIdentifier = New-SqlIdentifier $provisionerLogin
    $runtimeIdentifier = New-SqlIdentifier $runtimeLogin
    $createLogins = $connection.CreateCommand()
    $createLogins.CommandText = @"
CREATE LOGIN $provisionerIdentifier WITH PASSWORD=$(New-SqlLiteral $provisionerPassword), CHECK_POLICY = ON, CHECK_EXPIRATION = OFF;
CREATE LOGIN $runtimeIdentifier WITH PASSWORD=$(New-SqlLiteral $runtimePassword), CHECK_POLICY = ON, CHECK_EXPIRATION = OFF;
"@
    $createLogins.CommandTimeout = 10
    [void] $createLogins.ExecuteNonQuery()
    $createLogins.Dispose()

    $connection.ChangeDatabase($databaseName)
    $grantDatabaseAccess = $connection.CreateCommand()
    $grantDatabaseAccess.CommandText = @"
CREATE USER $provisionerIdentifier FOR LOGIN $provisionerIdentifier;
ALTER ROLE [db_owner] ADD MEMBER $provisionerIdentifier;
CREATE USER $runtimeIdentifier FOR LOGIN $runtimeIdentifier;
GRANT SELECT, INSERT ON SCHEMA::[dbo] TO $runtimeIdentifier;
IF @IsDemo = 1
    EXEC sys.sp_addextendedproperty @name = N'EIG.DemoResetTarget', @value = @DemoTarget;
"@
    $grantDatabaseAccess.CommandTimeout = 10
    $grantDatabaseAccess.Parameters.Add('@IsDemo', [System.Data.SqlDbType]::Bit).Value = $Demo.IsPresent
    $grantDatabaseAccess.Parameters.Add('@DemoTarget', [System.Data.SqlDbType]::NVarChar, 128).Value = $databaseName
    [void] $grantDatabaseAccess.ExecuteNonQuery()
    $grantDatabaseAccess.Dispose()

    Write-Output "Created empty database $databaseName on the approved loopback SQL endpoint."
    Write-Output "Created test-scoped identities $provisionerLogin and $runtimeLogin; runtime has SELECT and INSERT on dbo in this database only."
    Write-Output "DPAPI-protected current-user credentials: $provisionerCredentialPath and $runtimeCredentialPath"
    Write-Output 'The versioned schema will be applied by the integration test fixture. This script does not remove databases or modify EIG_Dev.'
}
finally {
    if ($connection) {
        $connection.Dispose()
    }

    $bootstrapPassword = $null
    $environmentValues.Clear()
    $provisionerPassword = $null
    $runtimePassword = $null
}
