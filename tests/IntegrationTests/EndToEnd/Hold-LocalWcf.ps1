#requires -Version 5.1
[CmdletBinding()]
param(
    [string] $IisExpressRoot,
    [switch] $UntilStopped
)

$ErrorActionPreference = 'Stop'
$repo = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '..\..\..')).Path
if (!$IisExpressRoot) {
    $IisExpressRoot = Join-Path $env:ProgramFiles 'IIS Express'
    if (!(Test-Path -LiteralPath (Join-Path $IisExpressRoot 'iisexpress.exe'))) {
        $IisExpressRoot = Join-Path ([Environment]::GetFolderPath('ProgramFilesX86')) 'IIS Express'
    }
}
$iisExpress = Join-Path $IisExpressRoot 'iisexpress.exe'
$template = Join-Path $IisExpressRoot 'config\templates\PersonalWebServer'
$hostTemplate = Join-Path $template 'applicationhost.config'
$aspNetTemplate = Join-Path $template 'aspnet.config'
$hostDirectory = Join-Path $env:TEMP ('EIG010-IISExpress-' + [guid]::NewGuid().ToString('N'))
$evidenceDirectory = if ($env:EIG010_EVIDENCE) { $env:EIG010_EVIDENCE } else { Join-Path $env:TEMP ('EIG010-evidence-' + [guid]::NewGuid().ToString('N')) }
$hostProcess = $null
$port = $null

function Test-PortAvailable([int]$Candidate) {
    $listener = $null
    try {
        $listener = [System.Net.Sockets.TcpListener]::new([System.Net.IPAddress]::Loopback, $Candidate)
        $listener.ExclusiveAddressUse = $true
        $listener.Start()
        return $true
    }
    catch { return $false }
    finally { if ($null -ne $listener) { $listener.Stop() } }
}

function Invoke-BoundedHttpRequest {
    param(
        [Parameter(Mandatory)][Uri]$Uri,
        [string]$Method = 'GET',
        [byte[]]$Body = $null,
        [string]$ContentType,
        [string]$SoapAction,
        [ValidateRange(1, 60000)][int]$TimeoutMilliseconds = 10000,
        [ValidateRange(1, 262144)][int]$MaximumResponseBytes = 262144
    )

    $request = [System.Net.HttpWebRequest]::Create($Uri)
    $request.Method = $Method
    $request.Proxy = $null
    $request.AllowAutoRedirect = $false
    $request.Timeout = $TimeoutMilliseconds
    $request.ReadWriteTimeout = $TimeoutMilliseconds
    $request.KeepAlive = $false
    if ($ContentType) { $request.ContentType = $ContentType }
    if ($SoapAction) { $request.Headers['SOAPAction'] = $SoapAction }
    if ($null -ne $Body) {
        $request.ContentLength = $Body.Length
        $requestStream = $request.GetRequestStream()
        try { $requestStream.Write($Body, 0, $Body.Length) }
        finally { $requestStream.Dispose() }
    }

    $response = $null
    try {
        try { $response = [System.Net.HttpWebResponse]$request.GetResponse() }
        catch [System.Net.WebException] {
            if ($null -eq $_.Exception.Response) { throw }
            $response = [System.Net.HttpWebResponse]$_.Exception.Response
        }

        $responseStream = $response.GetResponseStream()
        $memory = [System.IO.MemoryStream]::new()
        try {
            $buffer = New-Object byte[] 8192
            while ($true) {
                $remaining = $MaximumResponseBytes + 1 - [int]$memory.Length
                if ($remaining -le 0) { throw "HTTP response exceeded $MaximumResponseBytes bytes." }
                $read = $responseStream.Read($buffer, 0, [Math]::Min($buffer.Length, $remaining))
                if ($read -eq 0) { break }
                $memory.Write($buffer, 0, $read)
                if ($memory.Length -gt $MaximumResponseBytes) { throw "HTTP response exceeded $MaximumResponseBytes bytes." }
            }
            $responseBytes = $memory.ToArray()
        }
        finally { $memory.Dispose(); $responseStream.Dispose() }

        return [pscustomobject]@{
            StatusCode = [int]$response.StatusCode
            StatusDescription = $response.StatusDescription
            ProtocolVersion = $response.ProtocolVersion
            Headers = $response.Headers.ToString()
            Bytes = $responseBytes
        }
    }
    finally { if ($null -ne $response) { $response.Dispose() } }
}

try {
    if (!(Test-Path -LiteralPath $iisExpress)) { throw "IIS Express not found: $iisExpress" }
    if (!(Test-Path -LiteralPath $hostTemplate) -or !(Test-Path -LiteralPath $aspNetTemplate)) { throw "IIS Express templates not found under $template" }

    foreach ($candidate in 5180..5199) {
        if (Test-PortAvailable $candidate) { $port = $candidate; break }
    }
    if ($null -eq $port) { throw 'No free loopback TCP port found in 5180-5199.' }
    $endpoint = "http://127.0.0.1:$port/LegacyOrderService.svc"
    "Selected endpoint: $endpoint"

    New-Item -ItemType Directory -Force -Path $hostDirectory, $evidenceDirectory | Out-Null
    $hostConfig = Join-Path $hostDirectory 'applicationhost.config'
    Copy-Item -LiteralPath $hostTemplate -Destination $hostConfig
    $config = [System.Xml.XmlDocument]::new()
    $config.PreserveWhitespace = $true
    $config.XmlResolver = $null
    $config.Load($hostConfig)
    $aspNetConfig = Join-Path $hostDirectory 'aspnet.config'
    Copy-Item -LiteralPath $aspNetTemplate -Destination $aspNetConfig
    foreach ($pool in $config.SelectNodes('/configuration/system.applicationHost/applicationPools/add[@CLRConfigFile]')) {
        $pool.SetAttribute('CLRConfigFile', $aspNetConfig)
    }
    $site = $config.SelectSingleNode("/configuration/system.applicationHost/sites/site[@name='WebSite1']")
    if ($null -eq $site) { throw 'WebSite1 was not found in the copied IIS Express config.' }
    $rootVirtualDirectory = $site.SelectSingleNode("application[@path='/']/virtualDirectory[@path='/']")
    if ($null -eq $rootVirtualDirectory) { throw 'The site root virtual directory was not found.' }
    $rootVirtualDirectory.SetAttribute('physicalPath', (Join-Path $repo 'src\LegacyERP'))
    $bindings = $site.SelectSingleNode('bindings')
    if ($null -eq $bindings) { throw 'The selected site bindings element was not found.' }
    while ($bindings.HasChildNodes) { [void]$bindings.RemoveChild($bindings.FirstChild) }
    $binding = $config.CreateElement('binding')
    $binding.SetAttribute('protocol', 'http')
    $binding.SetAttribute('bindingInformation', "127.0.0.1:${port}:")
    [void]$bindings.AppendChild($binding)
    $config.Save($hostConfig)

    $hostProcess = Start-Process -FilePath $iisExpress `
      -ArgumentList @(('/config:"{0}"' -f $hostConfig), '/site:WebSite1', '/systray:false') `
      -PassThru -WindowStyle Hidden -RedirectStandardOutput (Join-Path $evidenceDirectory "iis.stdout.log") -RedirectStandardError (Join-Path $evidenceDirectory "iis.stderr.log")
    $hostProcessId = $hostProcess.Id
    "Started IIS Express process object; PID $hostProcessId"

    $check=$null
    $until=[DateTime]::UtcNow.AddSeconds(25)
    do {
        if($hostProcess.HasExited){throw "IIS Express exit $($hostProcess.ExitCode)"}
        try {
            $check=Invoke-BoundedHttpRequest -Uri ([uri]($endpoint+'?wsdl')) -TimeoutMilliseconds 2000
            if($check.StatusCode -eq 200){break}
        } catch {}
        Start-Sleep -Milliseconds 400
    } while([DateTime]::UtcNow -lt $until)
    if(!$check -or $check.StatusCode -ne 200){throw 'WSDL readiness failed.'}
    $readyFile = Join-Path $evidenceDirectory 'ready.json'
    $pendingReady = Join-Path $evidenceDirectory 'ready.pending'
    [pscustomobject]@{Endpoint=$endpoint;Pid=$hostProcess.Id} | ConvertTo-Json -Compress | Set-Content -LiteralPath $pendingReady
    if ([IO.File]::Exists($readyFile)) { [IO.File]::Replace($pendingReady, $readyFile, $null) }
    else { [IO.File]::Move($pendingReady, $readyFile) }
    "READY $endpoint PID $($hostProcess.Id)"
    $until=[DateTime]::UtcNow.AddMinutes(55)
    while (!$hostProcess.HasExited -and ($UntilStopped -or [DateTime]::UtcNow -lt $until) -and
        !(Test-Path -LiteralPath (Join-Path $evidenceDirectory 'stop'))) {
        Start-Sleep -Milliseconds 500
    }
} finally {
    if($hostProcess -and !$hostProcess.HasExited){Stop-Process -InputObject $hostProcess; [void]$hostProcess.WaitForExit(8000)}
    'WCF cleanup finished.'
}
