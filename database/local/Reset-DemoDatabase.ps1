#requires -Version 5.1
[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [ValidatePattern('^EIG_Test_[A-Za-z0-9_]{1,32}$')]
    [string] $DatabaseName,

    [ValidateRange(1024, 65535)]
    [int] $SqlPort = 14333
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
if ($PSVersionTable.PSEdition -ne 'Desktop') {
    throw 'Use Windows PowerShell 5.1 under the account that provisioned the demo database.'
}

$login = 'EIG_TestProvisioner_' + $DatabaseName.Substring('EIG_Test_'.Length)
$credentialPath = Join-Path $env:LOCALAPPDATA "EIG\SqlServer\tests\$DatabaseName.provisioner.xml"
$credential = Import-Clixml -LiteralPath $credentialPath
if ($credential -isnot [pscredential] -or $credential.UserName -cne $login) {
    throw 'The stored provisioner credential does not match the requested database.'
}

$builder = New-Object System.Data.SqlClient.SqlConnectionStringBuilder
$builder['Data Source'] = "tcp:127.0.0.1,$SqlPort"
$builder['Initial Catalog'] = $DatabaseName
$builder['Encrypt'] = $true
$builder['TrustServerCertificate'] = $false
$builder['Connect Timeout'] = 5
$builder['Persist Security Info'] = $false
$builder['Pooling'] = $false

$password = $credential.Password.Copy()
$password.MakeReadOnly()
$sqlCredential = New-Object System.Data.SqlClient.SqlCredential($login, $password)
$connection = New-Object System.Data.SqlClient.SqlConnection($builder.ConnectionString, $sqlCredential)
$transaction = $null
$command = $null

$guard = @'
IF DB_ID() <= 4
    OR DB_NAME() COLLATE Latin1_General_100_BIN2 <> @DatabaseName
    OR COALESCE(CONVERT(nvarchar(128), SERVERPROPERTY('Edition')), N'') NOT LIKE N'%Developer%'
    OR ORIGINAL_LOGIN() COLLATE Latin1_General_100_BIN2 <> @Login
    OR COALESCE(IS_SRVROLEMEMBER('sysadmin'), 1) <> 0
    OR COALESCE(IS_ROLEMEMBER('db_owner'), 0) <> 1
    OR NOT EXISTS (
        SELECT 1 FROM sys.extended_properties
        WHERE class = 0 AND major_id = 0 AND minor_id = 0 AND name = N'EIG.DemoResetTarget'
          AND CONVERT(nvarchar(128), value) COLLATE Latin1_General_100_BIN2 = @DatabaseName
    )
    OR OBJECT_ID(N'dbo.OrderItems', N'U') IS NULL
    OR OBJECT_ID(N'dbo.Orders', N'U') IS NULL
    THROW 51012, 'Database is not an enrolled EIG demo reset target.', 1;
'@

try {
    $connection.Open()
    $command = $connection.CreateCommand()
    $command.CommandTimeout = 20
    $command.CommandText = $guard
    $command.Parameters.Add('@DatabaseName', [System.Data.SqlDbType]::NVarChar, 128).Value = $DatabaseName
    $command.Parameters.Add('@Login', [System.Data.SqlDbType]::NVarChar, 128).Value = $login
    [void] $command.ExecuteNonQuery()

    Write-Host "Target: $DatabaseName on tcp:127.0.0.1,$SqlPort"
    Write-Host 'This deletes all imported orders and order items.'
    if ((Read-Host "Type RESET $DatabaseName to continue") -cne "RESET $DatabaseName") {
        Write-Output 'Reset cancelled. No data was deleted.'
        return
    }

    $transaction = $connection.BeginTransaction()
    $command.Transaction = $transaction
    $command.CommandText = $guard + @'

SET XACT_ABORT ON;
SET LOCK_TIMEOUT 5000;

-- Take the header lock first, matching the order used by imports.
DECLARE @LockedOrders bigint;
SELECT @LockedOrders = COUNT_BIG(*) FROM dbo.Orders WITH (TABLOCKX, HOLDLOCK);

DELETE FROM dbo.OrderItems WITH (TABLOCKX);
DELETE FROM dbo.Orders;

IF EXISTS (SELECT 1 FROM dbo.OrderItems) OR EXISTS (SELECT 1 FROM dbo.Orders)
    THROW 51013, 'The demo tables are not empty.', 1;
'@
    [void] $command.ExecuteNonQuery()
    $transaction.Commit()
    Write-Output "Reset committed for $DatabaseName. Verified Orders=0 and OrderItems=0."
}
catch [System.Data.SqlClient.SqlException] {
    if ($_.Exception.Number -eq 51012) {
        throw 'Reset refused. The requested database is not an enrolled EIG demonstration target.'
    }

    throw "Reset failed (SQL error $($_.Exception.Number)). Check the database before retrying if the commit outcome is unknown."
}
finally {
    if ($command) { $command.Dispose() }
    if ($transaction) { $transaction.Dispose() }
    $connection.Dispose()
    $password.Dispose()
}
