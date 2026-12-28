#requires -Version 7.4
[CmdletBinding()]
param([ValidateSet('desktop-linux','default')][string] $DockerContext = 'desktop-linux')

. (Join-Path $PSScriptRoot 'Eig.Local.ps1')

function Get-EigBuildTools {
    $missing = [Collections.Generic.List[string]]::new()
    $programFilesX86 = [Environment]::GetFolderPath('ProgramFilesX86')
    $vswhere = Join-Path $programFilesX86 'Microsoft Visual Studio\Installer\vswhere.exe'
    $msbuild = if (Test-Path -LiteralPath $vswhere -PathType Leaf) {
        & $vswhere -latest -products '*' -requires Microsoft.Component.MSBuild Microsoft.VisualStudio.Workload.WebBuildTools Microsoft.Net.Component.4.8.TargetingPack -find 'MSBuild\Current\Bin\MSBuild.exe' |
            Select-Object -First 1
        if ($LASTEXITCODE -ne 0) { throw 'Visual Studio Installer could not report installed build tools.' }
    }
    # Full Visual Studio uses the Web workload under a different ID.
    if (!$msbuild -and (Test-Path -LiteralPath $vswhere -PathType Leaf)) {
        $msbuild = & $vswhere -latest -products '*' -requires Microsoft.Component.MSBuild Microsoft.VisualStudio.Workload.NetWeb Microsoft.Net.Component.4.8.TargetingPack -find 'MSBuild\Current\Bin\MSBuild.exe' |
            Select-Object -First 1
    }
    if (!$msbuild) { $missing.Add('Install Visual Studio or Build Tools with the web workload, MSBuild and the .NET Framework 4.8 Targeting Pack.') }
    $iisRoot = @($env:ProgramFiles, $programFilesX86) | ForEach-Object { Join-Path $_ 'IIS Express' } |
        Where-Object {
            (Test-Path -LiteralPath (Join-Path $_ 'iisexpress.exe') -PathType Leaf) -and
            (Test-Path -LiteralPath (Join-Path $_ 'config\templates\PersonalWebServer\applicationhost.config') -PathType Leaf) -and
            (Test-Path -LiteralPath (Join-Path $_ 'config\templates\PersonalWebServer\aspnet.config') -PathType Leaf)
        } | Select-Object -First 1
    if (!$iisRoot) { $missing.Add('Install IIS Express and its ASP.NET configuration templates through Visual Studio Installer or the Microsoft IIS Express installer.') }
    if (!(Test-Path -LiteralPath $EigWindowsPowerShell -PathType Leaf)) { $missing.Add('Enable Windows PowerShell 5.1 for the DPAPI and legacy scripts.') }
    if (!(Get-Command git.exe -ErrorAction SilentlyContinue)) { $missing.Add('Install Git for Windows and add git.exe to PATH.') }
    if (!(Get-Command docker.exe -ErrorAction SilentlyContinue)) { $missing.Add('Install Docker Desktop for Windows with WSL 2 and the Linux x64 engine.') }
    $dotnet = Get-Command dotnet.exe -ErrorAction SilentlyContinue
    if (!$dotnet -or ((& $dotnet.Source --version 2>$null) -notmatch '^10\.0\.')) {
        $missing.Add('Install the .NET 10 SDK selected by global.json (10.0.405 or a compatible later .NET 10 feature band).')
    }
    $node = Get-Command node.exe -ErrorAction SilentlyContinue
    $npm = Get-Command npm.cmd -ErrorAction SilentlyContinue
    if (!$node -or ((& $node.Source --version) -cne 'v26.7.0')) { $missing.Add('Install Node.js 26.7.0 and select it on PATH.') }
    if (!$npm -or ((& $npm.Source --version) -cne '12.1.0')) { $missing.Add('Select npm 12.1.0 for the pinned Node.js toolchain.') }
    if ($missing.Count) { throw ("Missing prerequisites. See docs/runbooks/local-automation.md." + [Environment]::NewLine + ($missing -join [Environment]::NewLine)) }
    @{ MSBuild = $msbuild; IisExpress = $iisRoot }
}

function New-EigSqlInputs($Profile) {
    $target = Join-Path $EigHome 'sql'
    if (Test-Path -LiteralPath $target -PathType Container) { return }
    $pending = Join-Path $EigHome ('sql-pending-' + [guid]::NewGuid().ToString('N'))
    $leafDirectory = New-Item -ItemType Directory -Path (Join-Path $pending 'server-tls')
    $now = [DateTimeOffset]::UtcNow
    $from = $now.AddMinutes(-10)
    $sha256 = [Security.Cryptography.HashAlgorithmName]::SHA256
    $padding = [Security.Cryptography.RSASignaturePadding]::Pkcs1
    $caKey = [Security.Cryptography.RSA]::Create(2048)
    $leafKey = [Security.Cryptography.RSA]::Create(2048)
    $ca = $null
    $leaf = $null
    try {
        $caRequest = [Security.Cryptography.X509Certificates.CertificateRequest]::new(
            "CN=EIG local SQL CA $($Profile.Project)", $caKey, $sha256, $padding)
        $caRequest.CertificateExtensions.Add([Security.Cryptography.X509Certificates.X509BasicConstraintsExtension]::new($true, $true, 0, $true))
        $caUsage = [Security.Cryptography.X509Certificates.X509KeyUsageFlags]'KeyCertSign, CrlSign'
        $caRequest.CertificateExtensions.Add([Security.Cryptography.X509Certificates.X509KeyUsageExtension]::new($caUsage, $true))
        $ca = $caRequest.CreateSelfSigned($from, $now.AddDays(365))
        $leafRequest = [Security.Cryptography.X509Certificates.CertificateRequest]::new('CN=localhost', $leafKey, $sha256, $padding)
        $leafRequest.CertificateExtensions.Add([Security.Cryptography.X509Certificates.X509BasicConstraintsExtension]::new($false, $false, 0, $true))
        $leafUsage = [Security.Cryptography.X509Certificates.X509KeyUsageFlags]'DigitalSignature, KeyEncipherment'
        $leafRequest.CertificateExtensions.Add([Security.Cryptography.X509Certificates.X509KeyUsageExtension]::new($leafUsage, $true))
        $serverAuthentication = [Security.Cryptography.OidCollection]::new()
        [void]$serverAuthentication.Add([Security.Cryptography.Oid]::new('1.3.6.1.5.5.7.3.1'))
        $leafRequest.CertificateExtensions.Add([Security.Cryptography.X509Certificates.X509EnhancedKeyUsageExtension]::new($serverAuthentication, $false))
        $names = [Security.Cryptography.X509Certificates.SubjectAlternativeNameBuilder]::new()
        $names.AddIpAddress([Net.IPAddress]::Loopback)
        $names.AddDnsName('localhost')
        $leafRequest.CertificateExtensions.Add($names.Build())
        $serial = [Security.Cryptography.RandomNumberGenerator]::GetBytes(16)
        $serial[0] = $serial[0] -band 127
        $leaf = $leafRequest.Create($ca, $from, $now.AddDays(90), $serial)
        [IO.File]::WriteAllBytes((Join-Path $pending 'ca.cer'), $ca.Export('Cert'))
        [IO.File]::WriteAllText((Join-Path $leafDirectory 'server.pem'), $leaf.ExportCertificatePem() + [Environment]::NewLine)
        [IO.File]::WriteAllText((Join-Path $leafDirectory 'server.key'), $leafKey.ExportRSAPrivateKeyPem() + [Environment]::NewLine)
        $bootstrap = 'Aa1!' + [Convert]::ToHexString([Security.Cryptography.RandomNumberGenerator]::GetBytes(24))
        [IO.File]::WriteAllText((Join-Path $pending 'compose.env'), "MSSQL_SA_PASSWORD=$bootstrap" + [Environment]::NewLine)
        [IO.Directory]::Move($pending, $target)
    }
    finally {
        if ($ca) { $ca.Dispose() }
        if ($leaf) { $leaf.Dispose() }
        $caKey.Dispose()
        $leafKey.Dispose()
    }
}

function Confirm-EigSqlTrust {
    $path = Join-Path $EigHome 'sql\ca.cer'
    $ca = Get-PfxCertificate -FilePath $path
    try {
        if ($ca.NotAfter -le [DateTime]::Now) { throw 'The demo CA has expired. See the recovery procedure.' }
        if (Test-Path -LiteralPath "Cert:\CurrentUser\Root\$($ca.Thumbprint)") { return $true }
        Write-Host "CA subject: $($ca.Subject)"
        Write-Host "CA thumbprint: $($ca.Thumbprint)"
        Write-Host "CA file: $path"
        Write-Host 'This adds the displayed CA to the Windows current-user trusted roots.'
        if ((Read-Host 'Type TRUST to authorize the import') -cne 'TRUST') { return $false }
        $store = [Security.Cryptography.X509Certificates.X509Store]::new('Root', 'CurrentUser')
        try { $store.Open('ReadWrite'); $store.Add($ca) }
        finally { $store.Dispose() }
        if (!(Test-Path -LiteralPath "Cert:\CurrentUser\Root\$($ca.Thumbprint)")) {
            throw 'Windows did not confirm the CA trust change.'
        }
        $true
    }
    finally { $ca.Dispose() }
}

function New-EigRunId {
    'Auto_' + [guid]::NewGuid().ToString('N').Substring(0, 24)
}

Push-Location -LiteralPath $EigRepo
$lock = $null
try {
    $lock = Enter-EigLock
    if (Test-Path -LiteralPath $EigActiveFile) { throw 'Run Stop-Eig.ps1 before setup or rebuild.' }
    $tools = Get-EigBuildTools
    if (Test-Path -LiteralPath $EigProfileFile) {
        $profile = Get-EigProfile
        Confirm-EigDocker $profile.Context
    }
    else {
        Confirm-EigDocker $DockerContext
        Write-Host 'Review SQL Server container terms and the Developer Edition non-production restriction.'
        Write-Host 'https://learn.microsoft.com/sql/linux/sql-server-linux-docker-container-deployment?view=sql-server-ver17'
        if ((Read-Host 'Type ACCEPT SQL SERVER to accept the license for this demo') -cne 'ACCEPT SQL SERVER') {
            Write-Host 'Setup cancelled before creating EIG resources.'
            return
        }
        $port = 14334..14359 | Where-Object { Test-EigPort $_ } | Select-Object -First 1
        if (!$port) { throw 'No free loopback SQL port in 14334-14359.' }
        if (!(Test-Path -LiteralPath $EigHome)) {
            New-Item -ItemType Directory -Path $EigHome | Out-Null
        }
        elseif (@(Get-ChildItem -LiteralPath $EigHome -Force).Count) {
            throw 'Unidentified files exist in the EIG profile folder. Preserve them and follow the recovery guide.'
        }
        if ((Get-Item -LiteralPath $EigHome -Force).Attributes -band [IO.FileAttributes]::ReparsePoint) {
            throw 'The EIG profile folder must be a regular private directory.'
        }
        $sid = [Security.Principal.WindowsIdentity]::GetCurrent().User
        $systemSid = [Security.Principal.SecurityIdentifier]::new('S-1-5-18')
        $acl = Get-Acl -LiteralPath $EigHome
        $acl.SetAccessRuleProtection($true, $false)
        foreach ($rule in @($acl.Access)) { [void]$acl.RemoveAccessRuleSpecific($rule) }
        $acl.AddAccessRule([Security.AccessControl.FileSystemAccessRule]::new(
            $sid, 'FullControl', 'ContainerInherit,ObjectInherit', 'None', 'Allow'))
        $acl.AddAccessRule([Security.AccessControl.FileSystemAccessRule]::new(
            $systemSid, 'ReadAndExecute', 'ContainerInherit,ObjectInherit', 'None', 'Allow'))
        Set-Acl -LiteralPath $EigHome -AclObject $acl
        $profile = @{ Version = 1; Context = $DockerContext; SqlPort = $port; IisExpress = $tools.IisExpress
            Project = 'eig-demo-' + [guid]::NewGuid().ToString('N').Substring(0, 12)
            RunId = New-EigRunId; ProvisionPending = $false; AbandonedRunIds = @()
            Complete = $false }
        Write-EigState $profile $EigProfileFile
    }

    New-EigSqlInputs $profile
    if (!(Confirm-EigSqlTrust)) {
        Write-Host 'CA trust was declined. Run Setup-Eig.ps1 to resume.'
        return
    }

    Invoke-EigNative $tools.MSBuild 'WCF Release build failed' @(
        'src\LegacyERP\LegacyERP.csproj', '/m', '/p:Configuration=Release', '/p:UseSharedCompilation=false', '/nologo')
    Invoke-EigNative dotnet.exe 'Gateway Release build failed' @('build', 'Gateway.sln', '-c', 'Release')
    Push-Location (Join-Path $EigRepo 'src\Web')
    try {
        $lockHash = (Get-FileHash -LiteralPath package-lock.json).Hash
        $hashPath = Join-Path $EigHome 'npm-lock.sha256'
        if (!(Test-Path -LiteralPath 'node_modules\@angular\cli\bin\ng.js' -PathType Leaf) -or
            !(Test-Path -LiteralPath $hashPath -PathType Leaf) -or (Get-Content -LiteralPath $hashPath -Raw) -cne $lockHash) {
            Invoke-EigNative npm.cmd 'Angular dependency restore failed' @('ci')
            [IO.File]::WriteAllText($hashPath, $lockHash)
        }
        Invoke-EigNative npm.cmd 'Angular production build failed' @('run', 'build')
    }
    finally { Pop-Location }

    $sqlJournal = Join-Path $EigHome 'setup-owns-sql'
    $container = Get-EigSqlContainer $profile
    $ownsSql = (Test-Path -LiteralPath $sqlJournal) -or !$container -or !$container.Running
    if ($ownsSql -and !(Test-Path -LiteralPath $sqlJournal)) {
        New-Item -ItemType File -Path $sqlJournal | Out-Null
    }
    try {
        Start-EigSql $profile -AllowCreate
        Invoke-EigSqlProbe $profile 'Server'
        $enrollment = Invoke-EigSqlProbe $profile 'Enrollment'
        if ($enrollment -ne 'Ready' -and $profile.Complete) {
            throw 'A previously completed demo failed verification. Its database and credentials were preserved.'
        }
        if ($enrollment -eq 'Incomplete') {
            if ($profile.ProvisionPending) {
                $profile.AbandonedRunIds += $profile.RunId
                $profile.RunId = New-EigRunId
                Write-Host 'Preserving the incomplete SQL run and reserving a new demo identity.'
            }
            $profile.ProvisionPending = $true
            Write-EigState $profile $EigProfileFile
            Invoke-EigNative $EigWindowsPowerShell 'Demo database provisioning failed' @(
                '-NoProfile', '-File', (Join-Path $EigRepo 'database\local\Initialize-DatabaseIntegrationTest.ps1'),
                '-RunId', $profile.RunId, '-Demo', '-SqlPort', [string]$profile.SqlPort,
                '-EnvironmentFile', (Join-Path $EigHome 'sql\compose.env'))
            $enrollment = Invoke-EigSqlProbe $profile 'Enrollment'
        }
        if ($enrollment -eq 'Enrolled') {
            Invoke-EigNative $EigWindowsPowerShell 'Demo schema setup failed' @(
                '-NoProfile', '-File', (Join-Path $EigRepo 'database\local\Apply-DatabaseSchema.ps1'),
                '-RunId', $profile.RunId, '-SqlPort', [string]$profile.SqlPort)
            $enrollment = Invoke-EigSqlProbe $profile 'Enrollment'
        }
        if ($enrollment -ne 'Ready') { throw 'The demo database did not pass enrollment and schema verification.' }
        $profile.ProvisionPending = $false
        $profile.Complete = $true
        $profile.IisExpress = $tools.IisExpress
        Write-EigState $profile $EigProfileFile
    }
    finally {
        if ($ownsSql) {
            Stop-EigSql $profile
            Remove-Item -LiteralPath $sqlJournal
        }
    }
    Write-Host 'Setup complete. Run pwsh -NoProfile -File .\scripts\Start-Eig.ps1 from this checkout.'
}
finally {
    if ($lock) { $lock.Dispose() }
    Pop-Location
}
