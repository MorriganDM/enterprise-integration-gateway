# EIG-010 Windows WCF proof of concept

This runbook builds and verifies the real .NET Framework 4.8 WCF service on Windows. The service is hosted by IIS Express on one loopback-only HTTP binding. It also captures the generated WSDL/XSD import graph and runs both the PowerShell contract suite and the independent .NET 10 interoperability client.

## Verified environment

- Windows 10 Pro, display version 26H2, x64, build `26300.10251` (the PowerShell host reported Windows NT `10.0.26300.0`).
- Installed .NET Framework runtime registry version `4.8.10008`, release `534296` (Framework 4.8.1 runtime). The .NET Framework 4.8 targeting/reference assemblies are present under `C:\Program Files (x86)\Reference Assemblies\Microsoft\Framework\.NETFramework\v4.8`.
- Visual Studio Community MSBuild: `C:\Program Files\Microsoft Visual Studio\18\Community\MSBuild\Current\Bin\MSBuild.exe`, version `18.13.1.56102`. The installed web application targets are under `C:\Program Files\Microsoft Visual Studio\18\Community\MSBuild\Microsoft\VisualStudio\v18.0\WebApplications`.
- IIS Express: `C:\Program Files\IIS Express\iisexpress.exe`, file version `10.0.26013.1000`.
- The live host procedure and the PowerShell contract checks ran under Windows PowerShell `5.1.26100.10248` (`C:\WINDOWS\System32\WindowsPowerShell\v1.0\powershell.exe`).
- `dotnet --list-sdks` from the interoperability client directory reported `10.0.405`, `11.0.100`, and `11.0.101`. `global.json` in that directory pins SDK `10.0.405`; `dotnet --version` confirmed that SDK was selected for the client build and run.
- `dotnet --list-runtimes` includes `Microsoft.NETCore.App 10.0.16`. The live client reported runtime `.NET 10.0.16`.
- A non-elevated `Get-WindowsOptionalFeature -Online -FeatureName WCF-HTTP-Activation45` query returned “The requested operation requires elevation.” No elevation or Windows feature change was requested. The actual `.svc` activation and SOAP requests succeeded under IIS Express, confirming that WCF HTTP hosting was usable in this session.
- No Windows or terminal restart was needed. The pinned SDK was selected in the current terminal, and the service built, activated, and served SOAP requests.

## Build the service

Run from the repository root in Windows PowerShell:

```powershell
& 'C:\Program Files\Microsoft Visual Studio\18\Community\MSBuild\Current\Bin\MSBuild.exe' `
  .\src\LegacyERP\LegacyERP.csproj /t:Rebuild /p:Configuration=Release `
  /p:UseSharedCompilation=false /nologo
```

Observed exit code: `0`; build succeeded with `0 Warning(s)` and `0 Error(s)`. The compiler command referenced the .NET Framework 4.8 reference assemblies, including `System.ServiceModel.dll`.

## Host, capture metadata, and run live checks

Run the following from the repository root in one Windows PowerShell session. The process object returned by `Start-Process -PassThru` is retained through all requests and its `finally` block stops only that process. The user-level IIS Express configuration is copied to a unique temporary directory; the selected site's complete binding list is replaced in the copy with one HTTP loopback binding. The original configuration and any pre-existing listener are left alone.

```powershell
$repo = (Get-Location).Path
$iisExpress = 'C:\Program Files\IIS Express\iisexpress.exe'
$userConfig = Join-Path $env:USERPROFILE 'Documents\IISExpress\config\applicationhost.config'
$testRoot = Join-Path $repo 'tests\ContractTests\LegacyWcf'
$clientRoot = Join-Path $testRoot 'InteropClient'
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
    if (!(Test-Path -LiteralPath $userConfig)) { throw "IIS Express config not found: $userConfig" }

    foreach ($candidate in 5081..5199) {
        if (Test-PortAvailable $candidate) { $port = $candidate; break }
    }
    if ($null -eq $port) { throw 'No free loopback TCP port found in 5081-5199.' }
    $endpoint = "http://127.0.0.1:$port/LegacyOrderService.svc"
    "Selected endpoint: $endpoint (5081 is preferred when free)"

    New-Item -ItemType Directory -Force -Path $hostDirectory, $evidenceDirectory | Out-Null
    $hostConfig = Join-Path $hostDirectory 'applicationhost.config'
    Copy-Item -LiteralPath $userConfig -Destination $hostConfig
    $config = [System.Xml.XmlDocument]::new()
    $config.PreserveWhitespace = $true
    $config.Load($hostConfig)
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
      -PassThru -WindowStyle Hidden
    $hostProcessId = $hostProcess.Id
    "Started IIS Express process object; PID $hostProcessId"

    $wsdl = $null
    for ($attempt = 1; $attempt -le 30; $attempt++) {
        $hostProcess.Refresh()
        if ($hostProcess.HasExited) { throw "IIS Express PID $hostProcessId exited during startup." }
        try {
            $wsdl = Invoke-BoundedHttpRequest -Uri ([Uri]"${endpoint}?wsdl") -TimeoutMilliseconds 3000 -MaximumResponseBytes 262144
            if ($wsdl.StatusCode -eq 200) { break }
        }
        catch { Start-Sleep -Milliseconds 500 }
    }
    if ($null -eq $wsdl -or $wsdl.StatusCode -ne 200) {
        throw "The registered URL ${endpoint}?wsdl did not return HTTP 200."
    }
    "Registered URL confirmed before SOAP calls: ${endpoint}?wsdl HTTP 200"

    # Walk and capture every reachable WSDL/XSD import with finite, direct loopback requests.
    $rootMetadataUri = [Uri]"${endpoint}?wsdl"
    $metadataQueue = [System.Collections.Generic.Queue[object]]::new()
    $metadataQueue.Enqueue([pscustomobject]@{ Uri = $rootMetadataUri; Name = 'wsdl-root.xml' })
    $metadataSeen = @{}
    $metadataGraph = @{}
    while ($metadataQueue.Count -gt 0) {
        $entry = $metadataQueue.Dequeue()
        $sourceKey = $entry.Uri.AbsoluteUri
        if ($metadataSeen.ContainsKey($sourceKey)) { continue }
        $metadataSeen[$sourceKey] = $entry.Name
        $metadataResponse = Invoke-BoundedHttpRequest -Uri $entry.Uri -MaximumResponseBytes 262144 -TimeoutMilliseconds 10000
        if ($metadataResponse.StatusCode -ne 200) { throw "Metadata $($entry.Uri) returned HTTP $($metadataResponse.StatusCode)." }
        [System.IO.File]::WriteAllBytes((Join-Path $evidenceDirectory $entry.Name), $metadataResponse.Bytes)

        $settings = [System.Xml.XmlReaderSettings]::new()
        $settings.DtdProcessing = [System.Xml.DtdProcessing]::Prohibit
        $settings.XmlResolver = $null
        $settings.MaxCharactersInDocument = 262144
        $metadataStream = [System.IO.MemoryStream]::new($metadataResponse.Bytes)
        $metadataReader = [System.Xml.XmlReader]::Create($metadataStream, $settings)
        $metadataDocument = [System.Xml.XmlDocument]::new()
        $metadataDocument.XmlResolver = $null
        try { $metadataDocument.Load($metadataReader) }
        finally { $metadataReader.Dispose(); $metadataStream.Dispose() }

        $children = @()
        foreach ($import in $metadataDocument.SelectNodes("//*[local-name()='import' or local-name()='include' or local-name()='redefine']")) {
            $location = $import.GetAttribute('location')
            if ([string]::IsNullOrWhiteSpace($location)) { $location = $import.GetAttribute('schemaLocation') }
            if ([string]::IsNullOrWhiteSpace($location)) { continue }
            $childUri = [Uri]::new($entry.Uri, $location)
            if ($childUri.Scheme -ne 'http' -or $childUri.Host -ne '127.0.0.1' -or
                $childUri.Port -ne $port -or $childUri.AbsolutePath -ne ([Uri]$endpoint).AbsolutePath) {
                throw "Metadata import escaped the local endpoint: $childUri"
            }
            $children += $childUri.AbsoluteUri
            if (-not $metadataSeen.ContainsKey($childUri.AbsoluteUri)) {
                $name = switch -Regex ($childUri.Query) {
                    '^\?wsdl=wsdl0$' { 'contract.wsdl'; break }
                    '^\?xsd=xsd0$' { 'orders.xsd'; break }
                    '^\?xsd=xsd1$' { 'serialization.xsd'; break }
                    default { 'metadata-import-' + ($metadataSeen.Count + $metadataQueue.Count + 1) + '.xml' }
                }
                $metadataQueue.Enqueue([pscustomobject]@{ Uri = $childUri; Name = $name })
            }
        }
        $metadataGraph[$sourceKey] = @($children)
        "Captured $($entry.Name): HTTP 200, $($metadataResponse.Bytes.Length) bytes, $($children.Count) imports"
    }

    $visitState = @{}
    $visitMetadata = {
        param([string]$Node)
        if ($visitState.ContainsKey($Node) -and $visitState[$Node] -eq 1) { throw "WSDL/XSD import cycle detected at $Node." }
        if ($visitState.ContainsKey($Node) -and $visitState[$Node] -eq 2) { return }
        $visitState[$Node] = 1
        foreach ($child in $metadataGraph[$Node]) { & $visitMetadata $child }
        $visitState[$Node] = 2
    }
    & $visitMetadata $rootMetadataUri.AbsoluteUri
    if ($metadataSeen.Count -lt 2) { throw 'The WSDL import graph did not include its contract metadata.' }
    "Reachable WSDL/XSD documents: $($metadataSeen.Count); import graph acyclic: True"

    function Save-SyntheticExchange([Uri]$Endpoint, [string]$EvidenceDirectory, [string]$Id, [string]$Name, [int]$ExpectedStatus) {
        $soapAction = 'urn:eig:legacy:orders:v1/GetOrderByExternalId'
        $envelope = '<soap:Envelope xmlns:soap="http://schemas.xmlsoap.org/soap/envelope/"><soap:Body><GetOrderByExternalId xmlns="urn:eig:legacy:orders:v1"><ExternalId>{0}</ExternalId></GetOrderByExternalId></soap:Body></soap:Envelope>' -f $Id
        $requestBytes = [System.Text.UTF8Encoding]::new($false).GetBytes($envelope)
        $soapResponse = Invoke-BoundedHttpRequest -Uri $Endpoint -Method 'POST' -Body $requestBytes `
          -ContentType 'text/xml; charset=utf-8' -SoapAction ('"{0}"' -f $soapAction) `
          -TimeoutMilliseconds 10000 -MaximumResponseBytes 262144
        $crlf = "`r`n"
        $requestHeaders = ('POST {0} HTTP/1.1{1}Host: {2}{1}SOAPAction: "{3}"{1}Content-Type: text/xml; charset=utf-8{1}Content-Length: {4}{1}{1}' -f $Endpoint.PathAndQuery, $crlf, $Endpoint.Authority, $soapAction, $requestBytes.Length)
        $statusLine = "HTTP/$($soapResponse.ProtocolVersion) $($soapResponse.StatusCode) $($soapResponse.StatusDescription)"
        [System.IO.File]::WriteAllText((Join-Path $EvidenceDirectory "$Name.request-headers.txt"), $requestHeaders, [System.Text.UTF8Encoding]::new($false))
        [System.IO.File]::WriteAllBytes((Join-Path $EvidenceDirectory "$Name.request.xml"), $requestBytes)
        [System.IO.File]::WriteAllText((Join-Path $EvidenceDirectory "$Name.response-headers.txt"), ($statusLine + $crlf + $soapResponse.Headers), [System.Text.UTF8Encoding]::new($false))
        [System.IO.File]::WriteAllBytes((Join-Path $EvidenceDirectory "$Name.response.xml"), $soapResponse.Bytes)
        "Captured ${Id}: HTTP $($soapResponse.StatusCode), request $($requestBytes.Length) bytes, response $($soapResponse.Bytes.Length) bytes"
        if ($soapResponse.StatusCode -ne $ExpectedStatus) { throw "$Id returned HTTP $($soapResponse.StatusCode), expected $ExpectedStatus." }
        if ($Id -eq 'SO-9999') {
            $faultText = [System.Text.Encoding]::UTF8.GetString($soapResponse.Bytes)
            if ($faultText -notmatch '<OrderNotFound xmlns="urn:eig:legacy:orders:v1"' -or
                $faultText -notmatch '<ExternalId>SO-9999</ExternalId>') {
                throw 'Captured not-found response did not contain the exact typed OrderNotFound detail.'
            }
        }
    }
    Save-SyntheticExchange -Endpoint ([Uri]$endpoint) -EvidenceDirectory $evidenceDirectory -Id 'SO-1001' -Name 'success-so-1001' -ExpectedStatus 200
    Save-SyntheticExchange -Endpoint ([Uri]$endpoint) -EvidenceDirectory $evidenceDirectory -Id 'SO-9999' -Name 'fault-so-9999' -ExpectedStatus 500

    # Run the child PowerShell process so its exit does not bypass this host's finally block.
    & powershell.exe -NoProfile -File (Join-Path $testRoot 'Invoke-SmokeTests.ps1') `
      -Endpoint ([Uri]$endpoint)
    $smokeExit = $LASTEXITCODE
    "PowerShell live-service suite exit code: $smokeExit"
    if ($smokeExit -ne 0) { throw 'The PowerShell live-service suite failed.' }

    Push-Location $clientRoot
    try {
        dotnet --version
        dotnet --list-sdks
        dotnet --list-runtimes
        dotnet build .\InteropClient.csproj --configuration Release
        $clientBuildExit = $LASTEXITCODE
        "Client Release build exit code: $clientBuildExit"
        if ($clientBuildExit -ne 0) { throw 'The interoperability client build failed.' }
        dotnet run --project .\InteropClient.csproj --configuration Release --no-build -- `
          --endpoint $endpoint
        $clientRunExit = $LASTEXITCODE
        "Live .NET 10 client exit code: $clientRunExit"
        if ($clientRunExit -ne 0) { throw 'The .NET 10 interoperability client failed.' }
    }
    finally { Pop-Location }
}
finally {
    if ($null -ne $hostProcess) {
        $hostProcess.Refresh()
        if (-not $hostProcess.HasExited) {
            "Stopping only the IIS Express process object started above, PID $hostProcessId"
            $hostProcess.Kill()
            $hostProcess.WaitForExit(15000) | Out-Null
        }
        else { "IIS Express PID $hostProcessId had already exited." }
    }
    if ($null -ne $port) {
        $released = $false
        for ($attempt = 1; $attempt -le 20; $attempt++) {
            if (Test-PortAvailable $port) { $released = $true; break }
            Start-Sleep -Milliseconds 250
        }
        "Port $port released after owned host shutdown: $released"
        if (-not $released) { throw "Port $port remains unavailable; inspect the listener without stopping it." }
    }
    if (Test-Path -LiteralPath $hostDirectory) {
        Remove-Item -LiteralPath $hostDirectory -Recurse -Force
    }
}
```

The host block above captures both SOAP exchanges during the host lifetime. All local requests use a 10-second request/read deadline, disable proxy and automatic redirection, and stream at most 256 KiB per response. Captures are written outside the source patch. The `SO-9999` response is checked for the exact `{urn:eig:legacy:orders:v1}OrderNotFound` detail.

## Directed monetary validation checks

Run after the service Release build, from the repository root:

```powershell
& .\tests\ContractTests\LegacyWcf\Invoke-MoneyValidationTests.ps1
```

Observed exit code: `0`; all nine directed checks passed. They accepted an exact four-place value and the `DECIMAL(19,4)` maximum, and rejected negative price, excessive precision, unit/total above the maximum, a divergent total, and a calculated line total above the maximum. These cases call the fixture validator directly and do not add invalid fixtures to the service. The service's three approved fixture values and item order remain unchanged.

## Live PowerShell suite

`Invoke-SmokeTests.ps1` ran against the registered IIS Express endpoint above. Observed exit code: `0`; all `16` checks passed:

| Check | Observed result |
| --- | --- |
| SO-1001, exact ordered decimal items | HTTP 200 |
| SO-1002, four-place decimal fixture | HTTP 200 |
| SO-1003, zero-price fixture and item order | HTTP 200 |
| Repeated SO-1001 | HTTP 200 |
| Trim and invariant-uppercase normalization | HTTP 200 |
| SO-9999 typed `OrderNotFound` detail with canonical ID | HTTP 500 |
| Missing, nil, blank, invalid-character, and 51-character IDs | rejected |
| Wrong operation namespace | rejected without internal exception detail |
| Malformed SOAP XML and DTD | rejected |
| Request larger than 16 KiB | HTTP 413 |
| Valid SO-1001 after rejection cases | HTTP 200 |

The test client enforces a 16 KiB request ceiling and reads no more than 256 KiB from a response or SOAP fault. XML parsing prohibits DTDs and sets `XmlResolver` to null.

## Independent .NET 10 client

The host block above runs these commands while IIS Express is live and before its `finally` cleanup. If running them separately, keep IIS Express live and set `$endpoint` to the URL printed by the port-selection step.

```powershell
Set-Location .\tests\ContractTests\LegacyWcf\InteropClient
dotnet --version
dotnet --list-sdks
dotnet --list-runtimes
dotnet build .\InteropClient.csproj --configuration Release
dotnet run --project .\InteropClient.csproj --configuration Release --no-build -- `
  --endpoint $endpoint
```

Observed selected SDK: `10.0.405` (exit `0`); SDK list also included `11.0.100` and `11.0.101`. The Release `net10.0` build exited `0` with no warnings or errors. The client ran on `.NET 10.0.16`, verified SO-1001 with HTTP 200 and SO-9999 with HTTP 500 plus the exact `{urn:eig:legacy:orders:v1}OrderNotFound` detail, and exited `0`. It returns a nonzero exit code if either assertion fails.

## Observed metadata and contract differences

The native root WSDL has `targetNamespace="http://tempuri.org/"` and imports the EIG contract WSDL at `?wsdl=wsdl0`. The root WSDL contains the service and SOAP 1.1 binding; the imported contract WSDL contains the EIG port type, messages, wrappers and typed fault. The contract WSDL imports the order and serialization XSD documents. This is the original acyclic WSDL/XSD import graph. No `ServiceBehavior.Namespace` override, custom exporter, schema generation or manual XSD edit is used.

The WSDL graph contains the `GetOrderByExternalId` port type/operation, request and response wrappers and message QNames, the document/literal SOAP 1.1 binding, SOAP action `urn:eig:legacy:orders:v1/GetOrderByExternalId`, and typed fault action `urn:eig:legacy:orders:v1/GetOrderByExternalId/OrderNotFound`. Every WSDL/XSD import is fetched from the loopback endpoint and checked for reachability. A depth-first graph check reports an error if an import cycle is present.

The normative contract requires a non-null `ExternalId`. A successful response contains exactly one non-null `Order` with 1–100 items. The generated XSD remains native and continues to declare request `ExternalId` as `minOccurs="0" nillable="true"`, response `Order` as `minOccurs="0" nillable="true"`, and `OrderItem` as `minOccurs="0" maxOccurs="unbounded"` (cardinality `0..unbounded`). The runtime rejects missing or nil `ExternalId` and always returns one order on success. It validates the 1–100 item limit even though the generated schema does not express it. The XSD's optional/nillable and cardinality semantics are preserved.

## Evidence from the latest verification

The final procedure was executed on 2026-12-24 under Windows PowerShell `5.1.26100.10248`. The service Release rebuild exited `0` with zero warnings and errors. The nine directed monetary checks and all sixteen live PowerShell contract checks each exited `0`.

The port preflight selected `http://127.0.0.1:5082/LegacyOrderService.svc` because preferred port `5081` was unavailable; the procedure left the pre-existing condition untouched. IIS Express PID `24332` was started by this run, and the registered `?wsdl` URL returned HTTP 200 before SOAP calls. The procedure stopped only the retained IIS Express process object in `finally`. Port `5082` was released, and a subsequent listener check found no listeners on ports `5081` or `5082`.

The client Release build and live interoperability run each exited `0`. `dotnet --version` selected SDK `10.0.405` even though SDKs `11.0.100` and `11.0.101` are also installed; the client observed runtime `.NET 10.0.16`. It verified SO-1001 with HTTP 200 and SO-9999 with HTTP 500 and the exact typed `OrderNotFound` detail.

The run captured the registered root WSDL, imported contract WSDL, and both imported XSDs. All four documents returned HTTP 200, every import was reachable from the loopback endpoint, and the import graph check reported `acyclic: True`. The synthetic SOAP capture recorded SO-1001 HTTP 200 (639-byte response) and SO-9999 HTTP 500 (387-byte response) with the exact `{urn:eig:legacy:orders:v1}OrderNotFound` element.

The raw captures and full verification log are retained outside the patch. Use the evidence directory selected by the procedure or provided through the configured environment variable.
They include `wsdl-root.xml`, `contract.wsdl`, `orders.xsd`, `serialization.xsd`, request/response headers and raw envelopes for both SO-1001 and SO-9999, plus `verification-run.log`. Earlier captures were preserved. No Git commit, push, merge, deployment, installation, or administrative Windows change was performed.

No Gateway adapter choice is made by this PoC. The Coordinator and owner can review the newly observed WSDL import graph before deciding whether it is acceptable for publication.
