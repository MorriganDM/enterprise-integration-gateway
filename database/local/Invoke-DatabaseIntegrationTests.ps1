#requires -Version 5.1
[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [string] $RunId
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

if ($RunId -notmatch '^[A-Za-z0-9_]{1,32}$') {
    throw 'RunId must contain only ASCII letters, digits, and underscores (1 to 32 characters).'
}

$databaseName = 'EIG_Test_' + $RunId
$secretRoot = Join-Path $env:LOCALAPPDATA 'EIG\SqlServer\tests'
$provisionerPath = Join-Path $secretRoot ($databaseName + '.provisioner.xml')
$runtimePath = Join-Path $secretRoot ($databaseName + '.runtime.xml')
$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
$testProject = Join-Path $repoRoot 'tests\IntegrationTests\Database\Database.IntegrationTests.csproj'

if (-not (Test-Path -LiteralPath $provisionerPath -PathType Leaf) -or
    -not (Test-Path -LiteralPath $runtimePath -PathType Leaf)) {
    throw 'DPAPI-protected test credentials are missing for this run ID.'
}

function New-TestConnectionString([System.Management.Automation.PSCredential] $credential) {
    $builder = New-Object System.Data.SqlClient.SqlConnectionStringBuilder
    $builder['Data Source'] = 'tcp:127.0.0.1,14333'
    $builder['Initial Catalog'] = $databaseName
    $builder['Integrated Security'] = $false
    $builder['User ID'] = $credential.UserName
    $builder['Password'] = $credential.GetNetworkCredential().Password
    $builder['Encrypt'] = $true
    $builder['TrustServerCertificate'] = $false
    $builder['Connect Timeout'] = 5
    $builder['Persist Security Info'] = $false
    return $builder.ConnectionString
}

$provisionerCredential = Import-Clixml -LiteralPath $provisionerPath
$runtimeCredential = Import-Clixml -LiteralPath $runtimePath
$env:EIG_DATABASE_TEST_PROVISIONER_CONNECTION_STRING = New-TestConnectionString $provisionerCredential
$env:EIG_DATABASE_TEST_RUNTIME_CONNECTION_STRING = New-TestConnectionString $runtimeCredential

try {
    & dotnet test $testProject --no-restore --verbosity minimal -m:1 -nodeReuse:false
    if ($LASTEXITCODE -ne 0) {
        throw "SQL Server integration tests failed with exit code $LASTEXITCODE."
    }
}
finally {
    Remove-Item Env:EIG_DATABASE_TEST_PROVISIONER_CONNECTION_STRING -ErrorAction SilentlyContinue
    Remove-Item Env:EIG_DATABASE_TEST_RUNTIME_CONNECTION_STRING -ErrorAction SilentlyContinue
    $provisionerCredential = $null
    $runtimeCredential = $null
}
