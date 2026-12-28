#requires -Version 7.4
[CmdletBinding()]
param(
    [ValidateRange(1024,65535)][int] $FrontendPort = 4200,
    [ValidateRange(1024,65535)][int] $GatewayPort = 5070,
    [switch] $NoBrowser
)

. (Join-Path $PSScriptRoot 'Eig.Local.ps1')
$lock = Enter-EigLock
try {
    $profile = Get-EigProfile
    if (!$profile.Complete) { throw 'Run Setup-Eig.ps1 to finish provisioning and build before starting.' }
    if (Test-Path -LiteralPath (Join-Path $EigHome 'setup-owns-sql')) {
        throw 'Setup was interrupted while it owned SQL. Rerun Setup-Eig.ps1 to recover before starting.'
    }
    if (Test-Path -LiteralPath $EigActiveFile) {
        throw 'This checkout already has an active or interrupted session. Run Stop-Eig.ps1 before another start.'
    }
    if ($FrontendPort -eq $GatewayPort -or $FrontendPort -eq $profile.SqlPort -or $GatewayPort -eq $profile.SqlPort) {
        throw 'Frontend, Gateway and SQL must use different loopback ports.'
    }
    foreach ($port in @($FrontendPort, $GatewayPort)) {
        if (!(Test-EigPort $port)) { throw "Loopback port $port is occupied. Choose a different -FrontendPort or -GatewayPort." }
    }
    foreach ($artifact in @('src\LegacyERP\bin\EnterpriseIntegrationGateway.LegacyERP.dll', 'src\Gateway.Api\bin\Release\net10.0\Gateway.Api.dll',
                            'src\Web\node_modules\@angular\cli\bin\ng.js')) {
        if (!(Test-Path -LiteralPath (Join-Path $EigRepo $artifact) -PathType Leaf)) {
            throw "Required build output is missing: $artifact. Run Setup-Eig.ps1."
        }
    }
    Confirm-EigDocker $profile.Context
    $container = Get-EigSqlContainer $profile
    if (!$container) { throw 'The configured SQL container is missing. Run Setup-Eig.ps1 to resume.' }

    $token = [guid]::NewGuid().ToString('N')
    $session = Get-EigSessionPath $token
    New-Item -ItemType Directory -Path $session | Out-Null
    Write-EigState @{ FrontendPort = $FrontendPort; GatewayPort = $GatewayPort } (Join-Path $session 'request.json')
    $active = @{ Token = $token; StopSql = !$container.Running; SqlContainerId = $container.Id; Supervisor = $null }
    Write-EigState $active $EigActiveFile
    try {
        Start-EigSql $profile
        Invoke-EigSqlProbe $profile 'Runtime'

        $worker = Join-Path $PSScriptRoot 'Invoke-EigSession.ps1'
        $supervisor = Start-Process -FilePath (Join-Path $PSHOME 'pwsh.exe') -ArgumentList @(
            '-NoProfile', '-File', ('"{0}"' -f $worker), '-SessionToken', $token
        ) -WindowStyle Hidden -PassThru -RedirectStandardOutput (Join-Path $session 'supervisor.stdout.log') -RedirectStandardError (Join-Path $session 'supervisor.stderr.log')
        $active.Supervisor = @{ Id = $supervisor.Id; Created = $supervisor.StartTime.ToUniversalTime().Ticks.ToString() }
        Write-EigState $active $EigActiveFile
        $readyFile = Join-Path $session 'ready.json'
        $failureFile = Join-Path $session 'failed.json'
        $deadline = [DateTime]::UtcNow.AddSeconds(210)
        while (!(Test-Path -LiteralPath $readyFile -PathType Leaf)) {
            if (Test-Path -LiteralPath $failureFile -PathType Leaf) {
                throw (Get-EigState $failureFile).Error
            }
            if ($supervisor.HasExited -or [DateTime]::UtcNow -ge $deadline) {
                throw 'The EIG supervisor stopped or exceeded the readiness deadline.'
            }
            Start-Sleep -Milliseconds 400
        }
        $ready = Get-EigState $readyFile
        if ($supervisor.HasExited) { throw 'The EIG supervisor exited after initial readiness.' }
    }
    catch {
        $startFailure = $_
        try { Stop-EigSession $profile $active }
        catch { Write-Warning "Cleanup is still pending. Run Stop-Eig.ps1. $($_.Exception.Message)" }
        throw "Demo startup failed. Session logs: $session. $($startFailure.Exception.Message)"
    }

    Write-Host "Orders: $($ready.Frontend)"
    Write-Host "Architecture Explorer: $($ready.Frontend)architecture"
    Write-Host "Gateway: $($ready.Gateway)"
    Write-Host "WCF: $($ready.Wcf)"
    Write-Host 'Stop with pwsh -NoProfile -File .\scripts\Stop-Eig.ps1.'
    if (!$NoBrowser) {
        try { Start-Process $ready.Frontend }
        catch { Write-Warning 'The demo is running. Open the printed Orders URL manually.' }
    }
}
finally { $lock.Dispose() }
