#requires -Version 7.4
[CmdletBinding()]
param()

. (Join-Path $PSScriptRoot 'Eig.Local.ps1')
$lock = Enter-EigLock
try {
    $profile = Get-EigProfile
    if (!$profile.Complete) { throw 'No completed demo profile. Finish Setup-Eig.ps1 first.' }
    if (Test-Path -LiteralPath $EigActiveFile) { throw 'Run Stop-Eig.ps1 before resetting between rehearsals.' }
    if (Test-Path -LiteralPath (Join-Path $EigHome 'setup-owns-sql')) {
        throw 'Run Setup-Eig.ps1 to finish recovering the interrupted setup before resetting.'
    }
    Confirm-EigDocker $profile.Context
    $container = Get-EigSqlContainer $profile
    if (!$container) { throw 'The configured demo SQL container is missing.' }
    $ownsSql = !$container.Running
    $token = [guid]::NewGuid().ToString('N')
    $active = @{ Token = $token; StopSql = $ownsSql; SqlContainerId = $container.Id; Supervisor = $null }
    Write-EigState $active $EigActiveFile
    try {
        Start-EigSql $profile
        Invoke-EigSqlProbe $profile 'Runtime'
        Invoke-EigNative $EigWindowsPowerShell 'Demo reset failed' @(
            '-NoProfile', '-File', (Join-Path $EigRepo 'database\local\Reset-DemoDatabase.ps1'),
            '-DatabaseName', ('EIG_Test_' + $profile.RunId), '-SqlPort', [string]$profile.SqlPort)
    }
    finally { Stop-EigSession $profile $active }
}
finally { $lock.Dispose() }
