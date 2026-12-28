#requires -Version 5.1
[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [string] $RunId,

    [ValidateRange(1024, 65535)]
    [int] $SqlPort = 14333
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

if ($PSVersionTable.PSEdition -ne 'Desktop') {
    throw 'Run this local schema bootstrap script in Windows PowerShell 5.1 so it can read the current-user DPAPI credential file.'
}

if ($RunId -notmatch '^[A-Za-z0-9_]{1,32}$') {
    throw 'RunId must contain only ASCII letters, digits, and underscores (1 to 32 characters).'
}

$databaseName = 'EIG_Test_' + $RunId
$secretRoot = Join-Path $env:LOCALAPPDATA 'EIG\SqlServer\tests'
$credentialPath = Join-Path $secretRoot ($databaseName + '.provisioner.xml')
$schemaPath = (Resolve-Path (Join-Path $PSScriptRoot '..\001_create_schema.sql')).Path

if (-not (Test-Path -LiteralPath $credentialPath -PathType Leaf)) {
    throw 'The DPAPI-protected test provisioner credential is missing for this run ID.'
}

$credential = Import-Clixml -LiteralPath $credentialPath
$builder = New-Object System.Data.SqlClient.SqlConnectionStringBuilder
$builder['Data Source'] = "tcp:127.0.0.1,$SqlPort"
$builder['Initial Catalog'] = $databaseName
$builder['Integrated Security'] = $false
$builder['User ID'] = $credential.UserName
$builder['Password'] = $credential.GetNetworkCredential().Password
$builder['Encrypt'] = $true
$builder['TrustServerCertificate'] = $false
$builder['Connect Timeout'] = 5
$builder['Persist Security Info'] = $false

$connection = New-Object System.Data.SqlClient.SqlConnection($builder.ConnectionString)
try {
    $connection.Open()
    $schema = [System.IO.File]::ReadAllText($schemaPath)
    $command = $connection.CreateCommand()
    $command.CommandText = $schema
    $command.CommandTimeout = 15
    [void] $command.ExecuteNonQuery()
    $command.Dispose()

    $verify = $connection.CreateCommand()
    $verify.CommandText = @'
SELECT
    (SELECT COUNT_BIG(*) FROM dbo.Orders) AS OrderCount,
    (SELECT COUNT_BIG(*) FROM dbo.OrderItems) AS OrderItemCount;
'@
    $verify.CommandTimeout = 5
    $reader = $verify.ExecuteReader()
    try {
        [void] $reader.Read()
        $orderCount = $reader.GetInt64(0)
        $orderItemCount = $reader.GetInt64(1)
    }
    finally {
        $reader.Dispose()
        $verify.Dispose()
    }

    if ($orderCount -ne 0 -or $orderItemCount -ne 0) {
        throw 'The schema was applied, but the EIG-004 database is not empty.'
    }

    Write-Output "Applied database/001_create_schema.sql to $databaseName."
    Write-Output 'Verified Orders=0 and OrderItems=0. No database was created, removed, or modified outside this run ID.'
}
finally {
    $connection.Dispose()
    $credential = $null
}
