#requires -Version 5.1
[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [ValidatePattern('^[A-Za-z0-9_]{1,32}$')]
    [string] $RunId,

    [Parameter(Mandatory = $true)]
    [uri] $LegacyEndpoint,

    [ValidateRange(1024, 65535)]
    [int] $Port = 5070,

    [ValidateRange(1024, 65535)]
    [int] $SqlPort = 14333
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

if ($PSVersionTable.PSEdition -ne 'Desktop') {
    throw 'Run this launcher in Windows PowerShell 5.1 as the Windows user who provisioned the demo.'
}
if (!$LegacyEndpoint.IsAbsoluteUri -or $LegacyEndpoint.Scheme -ne 'http' -or
    $LegacyEndpoint.Host -ne '127.0.0.1' -or $LegacyEndpoint.Port -lt 1024 -or
    $LegacyEndpoint.AbsolutePath -cne '/LegacyOrderService.svc' -or
    $LegacyEndpoint.UserInfo -or $LegacyEndpoint.Query -or $LegacyEndpoint.Fragment) {
    throw 'Use the HTTP loopback service URL printed by the WCF holder, without a query string.'
}

$project = Join-Path $PSScriptRoot '..\..\src\Gateway.Api'
$assembly = Join-Path $project 'bin\Release\net10.0\Gateway.Api.dll'
if (!(Test-Path -LiteralPath $assembly -PathType Leaf)) {
    throw 'Build Gateway.sln in Release before using this launcher.'
}

$database = 'EIG_Test_' + $RunId
$credentialPath = Join-Path $env:LOCALAPPDATA "EIG\SqlServer\tests\$database.runtime.xml"
$credential = Import-Clixml -LiteralPath $credentialPath
if ($credential -isnot [pscredential] -or $credential.UserName -cne "EIG_TestRuntime_$RunId") {
    throw 'The current-user credential does not match the requested demo runtime identity.'
}

$builder = [System.Data.SqlClient.SqlConnectionStringBuilder]::new()
$builder['Data Source'] = "tcp:127.0.0.1,$SqlPort"
$builder['Initial Catalog'] = $database
$builder['User ID'] = $credential.UserName
$builder['Password'] = $credential.GetNetworkCredential().Password
$builder['Encrypt'] = $true
$builder['TrustServerCertificate'] = $false
$builder['Persist Security Info'] = $false
$builder['Connect Timeout'] = 5

$previousDb = [Environment]::GetEnvironmentVariable('ConnectionStrings__GatewayDb', 'Process')
$previousErp = [Environment]::GetEnvironmentVariable('LegacyErp__Endpoint', 'Process')
Push-Location -LiteralPath $project
try {
    $env:ConnectionStrings__GatewayDb = $builder.ConnectionString
    $env:LegacyErp__Endpoint = $LegacyEndpoint.AbsoluteUri
    $builder.Clear()
    Write-Host "Gateway database: $database on tcp:127.0.0.1,$SqlPort"
    & dotnet.exe $assembly --urls "http://127.0.0.1:$Port"
    if ($LASTEXITCODE -ne 0) { throw 'The local Gateway exited with an error.' }
}
finally {
    [Environment]::SetEnvironmentVariable('ConnectionStrings__GatewayDb', $previousDb, 'Process')
    [Environment]::SetEnvironmentVariable('LegacyErp__Endpoint', $previousErp, 'Process')
    $builder.Clear()
    Pop-Location
}
