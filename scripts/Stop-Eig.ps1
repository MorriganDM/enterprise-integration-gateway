#requires -Version 7.4
[CmdletBinding()]
param()

. (Join-Path $PSScriptRoot 'Eig.Local.ps1')
$lock = Enter-EigLock
try {
    if (!(Test-Path -LiteralPath $EigActiveFile -PathType Leaf)) {
        Write-Host 'No EIG demo session is registered for this checkout.'
        return
    }
    Stop-EigSession (Get-EigProfile) (Get-EigState $EigActiveFile)
    Write-Host 'EIG demo stopped. Demo data, volumes and local configuration were retained.'
}
finally { $lock.Dispose() }
