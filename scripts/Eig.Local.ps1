#requires -Version 7.0

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
if (!$IsWindows) { throw 'Use PowerShell 7 on Windows for the full EIG demo.' }

$EigRepo = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '..')).Path
$EigWindowsPowerShell = Join-Path $env:SystemRoot 'System32\WindowsPowerShell\v1.0\powershell.exe'
$EigCheckoutId = [Convert]::ToHexString([Security.Cryptography.SHA256]::HashData(
    [Text.Encoding]::UTF8.GetBytes($EigRepo.ToUpperInvariant()))).Substring(0, 24).ToLowerInvariant()
$EigHome = Join-Path $env:LOCALAPPDATA "EIG\Automation\$EigCheckoutId"
$EigProfileFile = Join-Path $EigHome 'profile.json'
$EigActiveFile = Join-Path $EigHome 'active.json'
$EigCompose = Join-Path $EigRepo 'database\local\compose.yaml'

function Write-EigState($Value, [string] $Path) {
    $pending = "$Path.$([guid]::NewGuid().ToString('N')).pending"
    [IO.File]::WriteAllText($pending, ($Value | ConvertTo-Json -Depth 8), [Text.UTF8Encoding]::new($false))
    [IO.File]::Move($pending, $Path, $true)
}

function Get-EigState([string] $Path) {
    Get-Content -LiteralPath $Path -Raw | ConvertFrom-Json -AsHashtable
}

function Enter-EigLock {
    $lock = [Threading.Mutex]::new($false, "Local\EIG-Automation-$EigCheckoutId")
    try {
        if (!$lock.WaitOne(0)) { throw 'Another EIG lifecycle operation is running for this checkout.' }
    }
    catch [Threading.AbandonedMutexException] { }
    catch { $lock.Dispose(); throw }
    $lock
}

function Get-EigProfile {
    if (!(Test-Path -LiteralPath $EigProfileFile -PathType Leaf)) { throw 'Run Setup-Eig.ps1 for this checkout first.' }
    $profile = Get-EigState $EigProfileFile
    if ($profile.Version -ne 1 -or $profile.Project -cnotmatch '^eig-demo-[a-f0-9]{12}$' -or
        $profile.SqlPort -notin (14334..14359) -or $profile.RunId -cnotmatch '^Auto_[a-f0-9]{24}$' -or
        $profile.Context -cnotin @('desktop-linux', 'default') -or $profile.Complete -isnot [bool]) {
        throw 'EIG profile is invalid. Preserve it and follow the recovery guide.'
    }
    $profile
}

function Test-EigPort([int] $Port) {
    $listener = [Net.Sockets.TcpListener]::new([Net.IPAddress]::Loopback, $Port)
    $listener.ExclusiveAddressUse = $true
    try { $listener.Start(); $true }
    catch [Net.Sockets.SocketException] { $false }
    finally { $listener.Stop() }
}

function Invoke-EigNative([string] $File, [string] $Failure, [string[]] $Arguments) {
    & $File @Arguments
    if ($LASTEXITCODE -ne 0) { throw "$Failure (exit $LASTEXITCODE)." }
}

function Invoke-EigDocker([string] $Context, [string] $Failure, [string[]] $Arguments) {
    Invoke-EigNative docker.exe $Failure (@('--context', $Context) + $Arguments)
}

function Confirm-EigDocker([string] $Context) {
    if ($Context -cnotin @('desktop-linux', 'default')) { throw 'Use a local Docker Desktop Linux context.' }
    $endpoint = Invoke-EigDocker $Context 'Cannot inspect Docker context' @(
        'context', 'inspect', $Context, '--format', '{{.Endpoints.docker.Host}}')
    if ($endpoint -cnotin @('npipe:////./pipe/dockerDesktopLinuxEngine', 'npipe:////./pipe/docker_engine')) {
        throw 'The Docker context is not a supported local Windows named pipe.'
    }
    $engine = Invoke-EigDocker $Context 'Start Docker Desktop in Linux container mode' @(
        'info', '--format', '{{.OSType}}/{{.Architecture}}')
    if ($engine -cnotmatch '^linux/(x86_64|amd64)$') { throw 'SQL Server requires Docker Desktop with a Linux x64 engine.' }
    Invoke-EigDocker $Context 'Docker Compose v2 is required' @('compose', 'version', '--short') | Out-Null
}

function Get-EigSqlContainer($Profile) {
    $name = "$($Profile.Project)-sqlserver"
    $ids = @(Invoke-EigDocker $Profile.Context 'Cannot list SQL containers' @(
        'ps', '-aq', '--no-trunc', '--filter', ('name=^/{0}$' -f $name)))
    if ($ids.Count -gt 1) { throw 'More than one Docker container matched the demo name.' }
    if (!$ids.Count) { return }
    if ($ids[0] -cnotmatch '^[a-f0-9]{64}$') { throw 'Invalid Docker container ID.' }
    $lines = @(Invoke-EigDocker $Profile.Context 'Cannot inspect SQL container ownership' @(
        'inspect', '--format',
        '{{index .Config.Labels "com.docker.compose.project"}} {{index .Config.Labels "com.docker.compose.service"}} {{.State.Running}} {{json .HostConfig.PortBindings}}',
        $ids[0]))
    $project, $service, $running, $mapping = $lines[0] -split ' ', 4
    $ports = $mapping | ConvertFrom-Json -AsHashtable
    $binding = @($ports['1433/tcp'])
    if ($project -cne $Profile.Project -or $service -cne 'sqlserver' -or
        $ports.Count -ne 1 -or $binding.Count -ne 1 -or $binding[0].HostIp -cne '127.0.0.1' -or
        [string]$binding[0].HostPort -cne [string]$Profile.SqlPort) {
        throw "Container $name does not match the owned Compose project and exact loopback binding."
    }
    @{ Id = $ids[0]; Running = ($running -ceq 'true') }
}

function Assert-EigComposeVolumes($Profile) {
    foreach ($suffix in @('data', 'tls')) {
        $name = "$($Profile.Project)-$suffix"
        $volumes = @(Invoke-EigDocker $Profile.Context 'Cannot list Docker volumes' @(
            'volume', 'ls', '-q', '--filter', ('name=^{0}$' -f $name)))
        if (!$volumes.Count -and $Profile.Complete) {
            throw "Required volume $name is missing for a completed demo. No replacement was created."
        }
        if ($volumes.Count) {
            $project = Invoke-EigDocker $Profile.Context 'Cannot inspect Docker volume ownership' @(
                'volume', 'inspect', '--format', '{{index .Labels "com.docker.compose.project"}}', $name)
            if ($project -cne $Profile.Project) { throw "Existing Docker volume $name is not owned by this project." }
        }
    }
}

function Start-EigSql($Profile, [switch] $AllowCreate) {
    $container = Get-EigSqlContainer $Profile
    if ($container -and $container.Running) { return }
    if (!(Test-EigPort $Profile.SqlPort)) { throw "SQL loopback port $($Profile.SqlPort) is occupied." }
    if ($container -and (!$AllowCreate -or $Profile.Complete)) {
        Invoke-EigDocker $Profile.Context 'Cannot start the demo SQL container' @('start', $container.Id) | Out-Null
        return
    }
    if (!$AllowCreate) { throw 'The demo SQL container is missing. Run Setup-Eig.ps1 to resume.' }
    Assert-EigComposeVolumes $Profile
    $values = @{
        EIG_SQL_CONTAINER_NAME = "$($Profile.Project)-sqlserver"
        EIG_SQL_HOST_PORT = [string]$Profile.SqlPort
        EIG_SQL_RESTART = 'no'
        EIG_SQL_DATA_VOLUME = "$($Profile.Project)-data"
        EIG_SQL_TLS_VOLUME = "$($Profile.Project)-tls"
        EIG_SQL_TLS_SOURCE = (Join-Path $EigHome 'sql\server-tls').Replace('\', '/')
        MSSQL_SA_PASSWORD = $null
        COMPOSE_REMOVE_ORPHANS = 'false'
    }
    $previous = @{}
    try {
        foreach ($name in $values.Keys) {
            $previous[$name] = [Environment]::GetEnvironmentVariable($name, 'Process')
            # A PowerShell null can become an empty string that overrides Compose's env file.
            [Environment]::SetEnvironmentVariable($name, ($values[$name] ?? [NullString]::Value), 'Process')
        }
        $composeArgs = @('compose', '--project-name', $Profile.Project,
            '--env-file', (Join-Path $EigHome 'sql\compose.env'), '-f', $EigCompose)
        Invoke-EigDocker $Profile.Context 'Invalid SQL Compose configuration' ($composeArgs + @('config', '--quiet'))
        Invoke-EigDocker $Profile.Context 'Cannot create the demo SQL container' ($composeArgs + @('up', '-d', '--no-recreate'))
    }
    finally {
        foreach ($name in $previous.Keys) {
            [Environment]::SetEnvironmentVariable($name, ($previous[$name] ?? [NullString]::Value), 'Process')
        }
    }
}

function Stop-EigSql($Profile, [string] $ExpectedContainerId) {
    $container = Get-EigSqlContainer $Profile
    if ($ExpectedContainerId -and $container -and $container.Id -cne $ExpectedContainerId) {
        throw 'The demo SQL container identity changed. It was not stopped.'
    }
    if ($container -and $container.Running) {
        # The pinned SQL image's launcher does not forward SIGTERM to its watchdog.
        $signal = 'watchdog=$(pgrep -P 1 -x sqlservr); [[ $watchdog =~ ^[1-9][0-9]*$ ]] && (( watchdog > 1 )) && kill -TERM -- "$watchdog"'
        Invoke-EigDocker $Profile.Context 'Cannot signal the owned SQL Server watchdog' @(
            'exec', $container.Id, '/bin/bash', '-ec', $signal) | Out-Null
        $deadline = [DateTime]::UtcNow.AddSeconds(30)
        do {
            $state = Invoke-EigDocker $Profile.Context 'Cannot inspect the owned SQL container shutdown' @(
                'inspect', '--format', '{{.State.Running}} {{.State.ExitCode}}', $container.Id)
            if ($state -ceq 'false 0') { return }
            if ($state -cne 'true 0') { throw "The owned SQL container reported an unexpected shutdown state: $state." }
            Start-Sleep -Milliseconds 400
        } while ([DateTime]::UtcNow -lt $deadline)
        throw 'The owned SQL Server did not stop within 30 seconds. Its session state was preserved.'
    }
}

function Invoke-EigSqlProbe($Profile, [string] $Mode) {
    Invoke-EigNative $EigWindowsPowerShell 'Validated SQL connectivity or demo verification failed' @(
        '-NoProfile', '-File', (Join-Path $PSScriptRoot 'Invoke-EigSqlProbe.ps1'),
        '-SqlPort', [string]$Profile.SqlPort, '-RunId', $Profile.RunId, '-Mode', $Mode,
        '-EnvironmentFile', (Join-Path $EigHome 'sql\compose.env'))
}

function Get-EigProcess($Identity) {
    if (!$Identity) { return }
    $process = Get-Process -Id $Identity.Id -ErrorAction SilentlyContinue
    if ($process -and !$process.HasExited -and
        $process.StartTime.ToUniversalTime().Ticks.ToString() -ceq $Identity.Created) { $process }
}

function Get-EigSessionPath([string] $Token) {
    if ($Token -cnotmatch '^[a-f0-9]{32}$') { throw 'Invalid EIG session identity.' }
    Join-Path $EigHome "session-$Token"
}

function Stop-EigSession($Profile, $Active) {
    $session = Get-EigSessionPath $Active.Token
    if (Test-Path -LiteralPath $session -PathType Container) {
        $stopFile = Join-Path $session 'stop'
        if (!(Test-Path -LiteralPath $stopFile)) { New-Item -ItemType File -Path $stopFile | Out-Null }
        $ownerFile = Join-Path $session 'owner.json'
        $identity = $Active.Supervisor
        if (Test-Path -LiteralPath $ownerFile -PathType Leaf) { $identity = Get-EigState $ownerFile }
        $owner = Get-EigProcess $identity
        if ($owner -and !$owner.WaitForExit(20000)) {
            $owner = Get-EigProcess $identity
            if ($owner) {
                $owner.Kill()
                if (!$owner.WaitForExit(10000)) { throw 'The EIG supervisor did not stop. Session state was preserved.' }
            }
        }
    }
    if ($Active.StopSql) {
        Confirm-EigDocker $Profile.Context
        Stop-EigSql $Profile $Active.SqlContainerId
    }
    Remove-Item -LiteralPath $EigActiveFile
}
