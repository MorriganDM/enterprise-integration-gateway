#requires -Version 7.4
[CmdletBinding()]
param([Parameter(Mandatory)][ValidatePattern('^[a-f0-9]{32}$')][string] $SessionToken)

. (Join-Path $PSScriptRoot 'Eig.Local.ps1')
$profile = Get-EigProfile
$session = Get-EigSessionPath $SessionToken
$request = Get-EigState (Join-Path $session 'request.json')
$stop = Join-Path $session 'stop'
$wcf = $null

function Start-SessionProcess([string] $File, [string] $Name, [string] $Directory, [string[]] $Arguments) {
    $quoted = $Arguments | ForEach-Object { '"' + $_ + '"' }
    Start-Process -FilePath $File -ArgumentList $quoted -WorkingDirectory $Directory -WindowStyle Hidden -PassThru -RedirectStandardOutput (Join-Path $session "$Name.stdout.log") -RedirectStandardError (Join-Path $session "$Name.stderr.log")
}

function Wait-EigHttp([string] $Name, [Diagnostics.Process] $Process, [uri] $Uri, [int] $Port) {
    $deadline = [DateTime]::UtcNow.AddSeconds(60)
    do {
        if (Test-Path -LiteralPath $stop) { throw 'Start cancelled.' }
        if ($Process.HasExited) { throw "$Name exited before readiness. See the session logs." }
        try {
            $listeners = @(Get-NetTCPConnection -State Listen -LocalPort $Port -ErrorAction SilentlyContinue)
            if ($listeners.Count -eq 1 -and $listeners[0].LocalAddress -ceq '127.0.0.1' -and
                [EigProcessJob]::OwnsProcess($listeners[0].OwningProcess)) {
                $response = Invoke-WebRequest -Uri $Uri -NoProxy -MaximumRedirection 0 -ConnectionTimeoutSeconds 2 -OperationTimeoutSeconds 2
                if ($response.StatusCode -eq 200) { return }
            }
        }
        catch { }
        Start-Sleep -Milliseconds 400
    } while ([DateTime]::UtcNow -lt $deadline)
    throw "$Name did not prove HTTP readiness on its owned loopback listener."
}

try {
    if (Test-Path -LiteralPath $stop) { return }
    Add-Type -Path (Join-Path $PSScriptRoot 'EigProcessJob.cs')
    [EigProcessJob]::AttachSupervisor()
    $supervisor = Get-Process -Id $PID
    Write-EigState @{ Id = $PID; Created = $supervisor.StartTime.ToUniversalTime().Ticks.ToString() } (Join-Path $session 'owner.json')
    $wcfEvidence = Join-Path $session 'wcf'
    New-Item -ItemType Directory -Path $wcfEvidence | Out-Null
    $env:EIG010_EVIDENCE = $wcfEvidence

    $wcf = Start-SessionProcess $EigWindowsPowerShell 'wcf' $EigRepo @(
        '-NoProfile', '-File', (Join-Path $EigRepo 'tests\IntegrationTests\EndToEnd\Hold-LocalWcf.ps1'),
        '-IisExpressRoot', $profile.IisExpress, '-UntilStopped')
    $wcfReady = Join-Path $wcfEvidence 'ready.json'
    $deadline = [DateTime]::UtcNow.AddSeconds(45)
    while (!(Test-Path -LiteralPath $wcfReady -PathType Leaf)) {
        if ($wcf.HasExited -or [DateTime]::UtcNow -gt $deadline -or (Test-Path -LiteralPath $stop)) {
            throw 'WCF did not report readiness. See the WCF session logs.'
        }
        Start-Sleep -Milliseconds 350
    }
    $legacy = Get-EigState $wcfReady
    if ($legacy.Endpoint -cnotmatch '^http://127\.0\.0\.1:51(?:8|9)\d/LegacyOrderService\.svc$' -or
        ![EigProcessJob]::OwnsProcess($legacy.Pid)) { throw 'The WCF endpoint is not owned by this session.' }

    # Explicit URL settings are insufficient when inherited named Kestrel endpoints exist.
    Get-ChildItem Env: | Where-Object { $_.Name -match '^(?:(?:ASPNETCORE|DOTNET)_)?Kestrel[:_]' } |
        ForEach-Object { [Environment]::SetEnvironmentVariable($_.Name, $null, 'Process') }
    $gatewayBase = "http://127.0.0.1:$($request.GatewayPort)"
    $gateway = Start-SessionProcess $EigWindowsPowerShell 'gateway' $EigRepo @(
        '-NoProfile', '-File', (Join-Path $EigRepo 'database\local\Start-DemoGateway.ps1'),
        '-RunId', $profile.RunId, '-LegacyEndpoint', $legacy.Endpoint, '-Port', $request.GatewayPort,
        '-SqlPort', $profile.SqlPort)
    Wait-EigHttp 'Gateway and SQL' $gateway "$gatewayBase/api/orders?page=1&pageSize=1" $request.GatewayPort

    $webDirectory = Join-Path $EigRepo 'src\Web'
    $proxy = Join-Path $session 'proxy.conf.json'
    Write-EigState @{ '/api/**' = @{ target = $gatewayBase } } $proxy
    $frontendBase = "http://127.0.0.1:$($request.FrontendPort)"
    $angular = Start-SessionProcess (Get-Command node.exe).Source 'angular' $webDirectory @(
        (Join-Path $webDirectory 'node_modules\@angular\cli\bin\ng.js'), 'serve',
        '--host', '127.0.0.1', '--port', $request.FrontendPort, '--proxy-config', $proxy)
    Wait-EigHttp 'Angular' $angular "$frontendBase/architecture" $request.FrontendPort
    Wait-EigHttp 'Angular proxy and live list' $angular "$frontendBase/api/orders?page=1&pageSize=1" $request.FrontendPort
    Write-EigState @{ Frontend = "$frontendBase/"; Gateway = $gatewayBase; Wcf = $legacy.Endpoint } (Join-Path $session 'ready.json')

    while (!(Test-Path -LiteralPath $stop)) {
        if ($wcf.HasExited -or $gateway.HasExited -or $angular.HasExited) { throw 'A demo component exited. See the session logs.' }
        Start-Sleep -Milliseconds 500
    }
}
catch {
    Write-EigState @{ Error = $_.Exception.Message } (Join-Path $session 'failed.json')
    throw
}
finally {
    if ($wcf -and !$wcf.HasExited) {
        New-Item -ItemType File -Path (Join-Path $wcfEvidence 'stop') -Force | Out-Null
        [void]$wcf.WaitForExit(10000)
    }
}
