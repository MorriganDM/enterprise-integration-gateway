#requires -Version 5.1
[CmdletBinding()]
param(
    [Parameter(Mandatory)][ValidateRange(1024,65535)][int] $SqlPort,
    [Parameter(Mandatory)][ValidatePattern('^Auto_[a-f0-9]{24}$')][string] $RunId,
    [Parameter(Mandatory)][ValidateSet('Server','Enrollment','Runtime')][string] $Mode,
    [Parameter(Mandatory)][string] $EnvironmentFile
)
Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
if ($PSVersionTable.PSEdition -ne 'Desktop') { throw 'Use Windows PowerShell 5.1 for current-user DPAPI.' }

function New-Connection([string] $Database, [string] $Login, [string] $Password) {
    $builder = [System.Data.SqlClient.SqlConnectionStringBuilder]::new()
    $builder['Data Source'] = "tcp:127.0.0.1,$SqlPort"
    $builder['Initial Catalog'] = $Database
    $builder['User ID'] = $Login
    $builder['Password'] = $Password
    $builder['Encrypt'] = $true
    $builder['TrustServerCertificate'] = $false
    $builder['Persist Security Info'] = $false
    $builder['Pooling'] = $false
    $builder['Connect Timeout'] = 3
    [System.Data.SqlClient.SqlConnection]::new($builder.ConnectionString)
}
function Invoke-Scalar($Connection, [string] $Query, [string] $Target) {
    $command = $Connection.CreateCommand()
    try {
        $command.CommandText = $Query
        $command.CommandTimeout = 3
        $command.Parameters.Add('@Target', [Data.SqlDbType]::NVarChar, 128).Value = $Target
        $command.ExecuteScalar()
    }
    finally { $command.Dispose() }
}
if ($Mode -eq 'Server') {
    $line = @(Get-Content -LiteralPath $EnvironmentFile | Where-Object { $_ -cmatch '^MSSQL_SA_PASSWORD=Aa1![A-F0-9]{48}$' })
    if ($line.Count -ne 1) { throw 'Invalid local SQL bootstrap input.' }
    $password = $line[0].Substring('MSSQL_SA_PASSWORD='.Length)
    $clock = [Diagnostics.Stopwatch]::StartNew()
    do {
        $connection = New-Connection master sa $password
        try {
            $connection.Open()
            $edition = Invoke-Scalar $connection "SELECT CONVERT(nvarchar(128), SERVERPROPERTY('Edition'));" ''
            if ($edition -notlike '*Developer*') { throw 'The local SQL Server instance is not Developer edition.' }
            return
        }
        catch [System.Data.SqlClient.SqlException] {
            if ($clock.Elapsed.TotalSeconds -ge 90) {
                throw "SQL readiness timed out with certificate validation enabled (SQL error $($_.Exception.Number))."
            }
        }
        finally { $connection.Dispose() }
        Start-Sleep -Milliseconds 800
    } while ($true)
}

$target = "EIG_Test_$RunId"
$directory = Join-Path $env:LOCALAPPDATA 'EIG\SqlServer\tests'
if ($Mode -eq 'Runtime') {
    $runtimeLogin = "EIG_TestRuntime_$RunId"
    $runtime = Import-Clixml -LiteralPath (Join-Path $directory "$target.runtime.xml")
    if ($runtime -isnot [pscredential] -or $runtime.UserName -cne $runtimeLogin) {
        throw 'The DPAPI runtime credential does not match this demo.'
    }
    $password = $runtime.GetNetworkCredential().Password
    $clock = [Diagnostics.Stopwatch]::StartNew()
    do {
        $connection = New-Connection $target $runtimeLogin $password
        try {
            $connection.Open()
            [void](Invoke-Scalar $connection 'SELECT (SELECT COUNT_BIG(*) FROM dbo.Orders) + (SELECT COUNT_BIG(*) FROM dbo.OrderItems);' $target)
            return
        }
        catch [System.Data.SqlClient.SqlException] {
            if ($clock.Elapsed.TotalSeconds -ge 90) {
                throw "Demo SQL readiness timed out with certificate validation enabled (SQL error $($_.Exception.Number))."
            }
        }
        finally { $connection.Dispose() }
        Start-Sleep -Milliseconds 800
    } while ($true)
}
$schema = 0
try {
    foreach ($role in @('provisioner', 'runtime')) {
        $credentialFile = Join-Path $directory "$target.$role.xml"
        if (!(Test-Path -LiteralPath $credentialFile -PathType Leaf)) { 'Incomplete'; return }
        $credential = Import-Clixml -LiteralPath $credentialFile
        $expectedLogin = if ($role -eq 'provisioner') { "EIG_TestProvisioner_$RunId" } else { "EIG_TestRuntime_$RunId" }
        if ($credential -isnot [pscredential] -or $credential.UserName -cne $expectedLogin) { 'Incomplete'; return }
        $connection = New-Connection $target $expectedLogin $credential.GetNetworkCredential().Password
        try {
            $connection.Open()
            if ($role -eq 'provisioner') {
                $schema = Invoke-Scalar $connection @'
SELECT CASE
    WHEN DB_ID() <= 4
      OR DB_NAME() COLLATE Latin1_General_100_BIN2 <> @Target
      OR IS_ROLEMEMBER('db_owner') <> 1
      OR COALESCE(IS_SRVROLEMEMBER('sysadmin'), 1) <> 0
      OR NOT EXISTS (
          SELECT 1 FROM sys.extended_properties
          WHERE class = 0 AND major_id = 0 AND minor_id = 0 AND name = N'EIG.DemoResetTarget'
            AND CONVERT(nvarchar(128), value) COLLATE Latin1_General_100_BIN2 = @Target
      ) THEN -1
    WHEN OBJECT_ID(N'dbo.Orders', N'U') IS NULL AND OBJECT_ID(N'dbo.OrderItems', N'U') IS NULL THEN 0
    WHEN OBJECT_ID(N'dbo.Orders', N'U') IS NOT NULL AND OBJECT_ID(N'dbo.OrderItems', N'U') IS NOT NULL THEN 1
    ELSE -1 END;
'@ $target
                if ($schema -lt 0) { 'Incomplete'; return }
            }
            else {
                if ((Invoke-Scalar $connection "SELECT CASE WHEN IS_ROLEMEMBER('db_owner') = 0 AND IS_SRVROLEMEMBER('sysadmin') = 0 THEN 1 ELSE 0 END;" $target) -ne 1) {
                    'Incomplete'
                    return
                }
                if ($schema -eq 1) {
                    [void](Invoke-Scalar $connection 'SELECT (SELECT COUNT_BIG(*) FROM dbo.Orders) + (SELECT COUNT_BIG(*) FROM dbo.OrderItems);' $target)
                }
            }
        }
        finally { $connection.Dispose() }
    }
}
catch [System.Data.SqlClient.SqlException] { 'Incomplete'; return }
if ($schema -eq 0) { 'Enrolled' } else { 'Ready' }
