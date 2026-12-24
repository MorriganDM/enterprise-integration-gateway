[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [Uri]$Endpoint,

    [ValidateRange(1, 60)]
    [int]$TimeoutSeconds = 10
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Xml.Linq

$script:SoapNamespace = 'http://schemas.xmlsoap.org/soap/envelope/'
$script:ContractNamespace = 'urn:eig:legacy:orders:v1'
$script:SoapAction = '"urn:eig:legacy:orders:v1/GetOrderByExternalId"'
$script:MaximumRequestBytes = 16KB
$script:MaximumResponseBytes = 256KB
$script:Passed = 0

function New-SoapEnvelope {
    param(
        [AllowNull()]
        [string]$ExternalId,

        [switch]$OmitExternalId,

        [string]$OperationNamespace = $script:ContractNamespace,

        [string]$OperationContent = $null
    )

    if ([string]::IsNullOrEmpty($OperationContent)) {
        if ($OmitExternalId) {
            $OperationContent = '<GetOrderByExternalId xmlns="{0}" />' -f $OperationNamespace
        }
        elseif ($null -eq $ExternalId) {
            $OperationContent = '<GetOrderByExternalId xmlns="{0}"><ExternalId xsi:nil="true" xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance" /></GetOrderByExternalId>' -f $OperationNamespace
        }
        else {
            $escapedId = [System.Security.SecurityElement]::Escape($ExternalId)
            $OperationContent = '<GetOrderByExternalId xmlns="{0}"><ExternalId>{1}</ExternalId></GetOrderByExternalId>' -f $OperationNamespace, $escapedId
        }
    }

    return '<soap:Envelope xmlns:soap="{0}"><soap:Body>{1}</soap:Body></soap:Envelope>' -f $script:SoapNamespace, $OperationContent
}

function Read-BoundedBody {
    param(
        [Parameter(Mandatory = $true)]
        [System.IO.Stream]$Stream,

        [Parameter(Mandatory = $true)]
        [int]$Limit
    )

    $buffer = New-Object byte[] 8192
    $memory = New-Object System.IO.MemoryStream
    try {
        while ($true) {
            $remainingWithProbe = $Limit + 1 - [int]$memory.Length
            if ($remainingWithProbe -le 0) {
                throw "Response body exceeded the $Limit-byte limit."
            }

            $requested = [Math]::Min($buffer.Length, $remainingWithProbe)
            $read = $Stream.Read($buffer, 0, $requested)
            if ($read -eq 0) {
                break
            }

            $memory.Write($buffer, 0, $read)
            if ($memory.Length -gt $Limit) {
                throw "Response body exceeded the $Limit-byte limit."
            }
        }

        return ,$memory.ToArray()
    }
    finally {
        $memory.Dispose()
    }
}

function Invoke-SoapRequest {
    param(
        [Parameter(Mandatory = $true)]
        [byte[]]$Body,

        [string]$Action = $script:SoapAction,

        [switch]$AllowOversizedRequest
    )

    if (-not $AllowOversizedRequest -and $Body.Length -gt $script:MaximumRequestBytes) {
        throw "The smoke test generated a request of $($Body.Length) bytes, above the request cap."
    }
    $request = [System.Net.HttpWebRequest]::Create($Endpoint)
    $request.Method = 'POST'
    $request.ContentType = 'text/xml; charset=utf-8'
    $request.Headers['SOAPAction'] = $Action
    $request.ContentLength = $Body.Length
    $request.Timeout = $TimeoutSeconds * 1000
    $request.ReadWriteTimeout = $TimeoutSeconds * 1000
    $request.AllowAutoRedirect = $false
    $request.KeepAlive = $false
    $request.Proxy = $null

    $requestStream = $request.GetRequestStream()
    try {
        $requestStream.Write($Body, 0, $Body.Length)
    }
    finally {
        $requestStream.Dispose()
    }

    $response = $null
    try {
        try {
            $response = [System.Net.HttpWebResponse]$request.GetResponse()
        }
        catch [System.Net.WebException] {
            if ($null -eq $_.Exception.Response) {
                throw
            }

            $response = [System.Net.HttpWebResponse]$_.Exception.Response
        }

        $responseStream = $response.GetResponseStream()
        try {
            $responseBytes = Read-BoundedBody -Stream $responseStream -Limit $script:MaximumResponseBytes
        }
        finally {
            if ($null -ne $responseStream) {
                $responseStream.Dispose()
            }
        }

        return [pscustomobject]@{
            StatusCode = [int]$response.StatusCode
            ContentType = $response.ContentType
            Bytes = $responseBytes
        }
    }
    finally {
        if ($null -ne $response) {
            $response.Dispose()
        }
    }
}

function Read-SoapDocument {
    param(
        [Parameter(Mandatory = $true)]
        [byte[]]$Bytes
    )

    $settings = New-Object System.Xml.XmlReaderSettings
    $settings.DtdProcessing = [System.Xml.DtdProcessing]::Prohibit
    $settings.XmlResolver = $null
    $settings.MaxCharactersInDocument = $script:MaximumResponseBytes
    $settings.MaxCharactersFromEntities = 0

    $stream = New-Object System.IO.MemoryStream(, $Bytes)
    try {
        $reader = [System.Xml.XmlReader]::Create($stream, $settings)
        try {
            return [System.Xml.Linq.XDocument]::Load($reader)
        }
        finally {
            $reader.Dispose()
        }
    }
    finally {
        $stream.Dispose()
    }
}

function Get-OrderFromResponse {
    param(
        [Parameter(Mandatory = $true)]
        [pscustomobject]$Response
    )

    if ($Response.StatusCode -ne 200) {
        $bodyPreview = [System.Text.Encoding]::UTF8.GetString($Response.Bytes)
        if ($bodyPreview.Length -gt 2000) {
            $bodyPreview = $bodyPreview.Substring(0, 2000)
        }
        throw "Expected HTTP 200, received $($Response.StatusCode). Response: $bodyPreview"
    }

    $document = Read-SoapDocument -Bytes $Response.Bytes
    $body = $document.Root.Element([System.Xml.Linq.XName]::Get('Body', $script:SoapNamespace))
    $operation = $body.Element([System.Xml.Linq.XName]::Get('GetOrderByExternalIdResponse', $script:ContractNamespace))
    if ($null -eq $operation) {
        throw 'The response wrapper is absent or uses the wrong namespace.'
    }

    $orderElement = $operation.Element([System.Xml.Linq.XName]::Get('Order', $script:ContractNamespace))
    if ($null -eq $orderElement) {
        throw 'The response does not contain the required Order element.'
    }

    $itemsElement = $orderElement.Element([System.Xml.Linq.XName]::Get('Items', $script:ContractNamespace))
    $items = @()
    if ($null -ne $itemsElement) {
        foreach ($itemElement in $itemsElement.Elements([System.Xml.Linq.XName]::Get('OrderItem', $script:ContractNamespace))) {
            $items += [pscustomobject]@{
                ProductCode = $itemElement.Element([System.Xml.Linq.XName]::Get('ProductCode', $script:ContractNamespace)).Value
                Quantity = [int]$itemElement.Element([System.Xml.Linq.XName]::Get('Quantity', $script:ContractNamespace)).Value
                UnitPrice = [decimal]::Parse(
                    $itemElement.Element([System.Xml.Linq.XName]::Get('UnitPrice', $script:ContractNamespace)).Value,
                    [Globalization.NumberStyles]::Number,
                    [Globalization.CultureInfo]::InvariantCulture)
            }
        }
    }

    return [pscustomobject]@{
        ExternalId = $orderElement.Element([System.Xml.Linq.XName]::Get('ExternalId', $script:ContractNamespace)).Value
        CustomerName = $orderElement.Element([System.Xml.Linq.XName]::Get('CustomerName', $script:ContractNamespace)).Value
        OrderDate = $orderElement.Element([System.Xml.Linq.XName]::Get('OrderDate', $script:ContractNamespace)).Value
        TotalAmount = [decimal]::Parse(
            $orderElement.Element([System.Xml.Linq.XName]::Get('TotalAmount', $script:ContractNamespace)).Value,
            [Globalization.NumberStyles]::Number,
            [Globalization.CultureInfo]::InvariantCulture)
        Items = $items
    }
}

function Assert-Order {
    param(
        [Parameter(Mandatory = $true)]
        [pscustomobject]$Actual,

        [Parameter(Mandatory = $true)]
        [string]$ExternalId,

        [Parameter(Mandatory = $true)]
        [string]$CustomerName,

        [Parameter(Mandatory = $true)]
        [string]$OrderDate,

        [Parameter(Mandatory = $true)]
        [decimal]$TotalAmount,

        [Parameter(Mandatory = $true)]
        [object[]]$Items
    )

    if ($Actual.ExternalId -cne $ExternalId -or $Actual.CustomerName -cne $CustomerName) {
        throw "Order identity did not match expected fixture $ExternalId."
    }
    if ($Actual.OrderDate -cne $OrderDate) {
        throw "Order date did not match expected UTC instant for $ExternalId."
    }
    if ($Actual.TotalAmount -ne $TotalAmount) {
        throw "Order total did not match expected decimal value for $ExternalId."
    }
    if ($Actual.Items.Count -ne $Items.Count) {
        throw "Order item count did not match expected fixture $ExternalId."
    }

    for ($index = 0; $index -lt $Items.Count; $index++) {
        $expectedItem = $Items[$index]
        $actualItem = $Actual.Items[$index]
        if ($actualItem.ProductCode -cne $expectedItem.ProductCode -or
            $actualItem.Quantity -ne $expectedItem.Quantity -or
            $actualItem.UnitPrice -ne [decimal]$expectedItem.UnitPrice) {
            throw "Order item $index did not match expected fixture $ExternalId."
        }
    }
}

function Assert-Rejected {
    param(
        [Parameter(Mandatory = $true)]
        [pscustomobject]$Response,

        [Parameter(Mandatory = $true)]
        [string]$Scenario
    )

    if ($Response.StatusCode -eq 200) {
        throw "$Scenario unexpectedly returned HTTP 200."
    }

    $text = [System.Text.Encoding]::UTF8.GetString($Response.Bytes)
    foreach ($privatePattern in @('<ExceptionDetail(?:\s|>)', '<ExceptionType>', '<StackTrace>', 'System\.Exception', 'Server Error in', ' at System\.ServiceModel\.', ' at EnterpriseIntegrationGateway\.', 'C:\\Windows\\')) {
        if ($text -match $privatePattern) {
            throw "$Scenario response exposed a private exception detail (pattern: $privatePattern)."
        }
    }
}

function Invoke-ExpectedRejection {
    param(
        [Parameter(Mandatory = $true)]
        [string]$Scenario,

        [Parameter(Mandatory = $true)]
        [byte[]]$Body,

        [string]$Action = $script:SoapAction
    )

    $response = Invoke-SoapRequest -Body $Body -Action $Action
    Assert-Rejected -Response $response -Scenario $Scenario
    Write-Output "PASS $Scenario (HTTP $($response.StatusCode), $($response.Bytes.Length) response bytes)"
    $script:Passed++
}

function Get-RequestBytes {
    param([string]$Xml)
    return ,([System.Text.UTF8Encoding]::new($false).GetBytes($Xml))
}

try {
    Write-Output "Endpoint: $Endpoint"

    $fixture1001 = @(
        [pscustomobject]@{ ProductCode = 'PROD-01'; Quantity = 2; UnitPrice = [decimal]30.25 },
        [pscustomobject]@{ ProductCode = 'PROD-02'; Quantity = 1; UnitPrice = [decimal]65.00 }
    )
    $fixture1002 = @(
        [pscustomobject]@{ ProductCode = 'PROD-03'; Quantity = 3; UnitPrice = [decimal]10.1250 }
    )
    $fixture1003 = @(
        [pscustomobject]@{ ProductCode = 'PROD-04'; Quantity = 2; UnitPrice = [decimal]0.00 },
        [pscustomobject]@{ ProductCode = 'PROD-05'; Quantity = 1; UnitPrice = [decimal]4.50 }
    )

    $response = Invoke-SoapRequest -Body (Get-RequestBytes (New-SoapEnvelope -ExternalId 'SO-1001'))
    $order = Get-OrderFromResponse -Response $response
    Assert-Order -Actual $order -ExternalId 'SO-1001' -CustomerName 'Example Retail Ltd' -OrderDate '2026-12-23T14:00:00Z' -TotalAmount ([decimal]125.50) -Items $fixture1001
    Write-Output 'PASS SO-1001 fixture and ordered decimal items'
    $script:Passed++

    $response = Invoke-SoapRequest -Body (Get-RequestBytes (New-SoapEnvelope -ExternalId 'SO-1002'))
    $order = Get-OrderFromResponse -Response $response
    Assert-Order -Actual $order -ExternalId 'SO-1002' -CustomerName 'Example Market Ltd' -OrderDate '2026-12-23T15:00:00Z' -TotalAmount ([decimal]30.3750) -Items $fixture1002
    Write-Output 'PASS SO-1002 four-decimal fixture'
    $script:Passed++

    $response = Invoke-SoapRequest -Body (Get-RequestBytes (New-SoapEnvelope -ExternalId 'SO-1003'))
    $order = Get-OrderFromResponse -Response $response
    Assert-Order -Actual $order -ExternalId 'SO-1003' -CustomerName 'Example Supplies Ltd' -OrderDate '2026-12-23T16:00:00Z' -TotalAmount ([decimal]4.50) -Items $fixture1003
    Write-Output 'PASS SO-1003 zero-price and ordered items'
    $script:Passed++

    $response = Invoke-SoapRequest -Body (Get-RequestBytes (New-SoapEnvelope -ExternalId 'SO-1001'))
    $order = Get-OrderFromResponse -Response $response
    Assert-Order -Actual $order -ExternalId 'SO-1001' -CustomerName 'Example Retail Ltd' -OrderDate '2026-12-23T14:00:00Z' -TotalAmount ([decimal]125.50) -Items $fixture1001
    Write-Output 'PASS repeated SO-1001 fixture'
    $script:Passed++

    $response = Invoke-SoapRequest -Body (Get-RequestBytes (New-SoapEnvelope -ExternalId ' so-1001 '))
    $order = Get-OrderFromResponse -Response $response
    Assert-Order -Actual $order -ExternalId 'SO-1001' -CustomerName 'Example Retail Ltd' -OrderDate '2026-12-23T14:00:00Z' -TotalAmount ([decimal]125.50) -Items $fixture1001
    Write-Output 'PASS trimmed invariant uppercase normalization'
    $script:Passed++

    $faultResponse = Invoke-SoapRequest -Body (Get-RequestBytes (New-SoapEnvelope -ExternalId 'so-9999'))
    if ($faultResponse.StatusCode -ne 500) {
        throw "Expected SO-9999 HTTP 500, received $($faultResponse.StatusCode)."
    }
    $faultDocument = Read-SoapDocument -Bytes $faultResponse.Bytes
    $faultBody = $faultDocument.Root.Element([System.Xml.Linq.XName]::Get('Body', $script:SoapNamespace))
    $fault = $faultBody.Element([System.Xml.Linq.XName]::Get('Fault', $script:SoapNamespace))
    $detail = $fault.Element([System.Xml.Linq.XName]::Get('detail'))
    $typedFault = $detail.Element([System.Xml.Linq.XName]::Get('OrderNotFound', $script:ContractNamespace))
    if ($null -eq $typedFault -or
        $typedFault.Element([System.Xml.Linq.XName]::Get('ExternalId', $script:ContractNamespace)).Value -cne 'SO-9999') {
        throw 'SO-9999 did not return the exact typed OrderNotFound detail and canonical ID.'
    }
    Write-Output "PASS SO-9999 typed fault detail (HTTP 500, $($faultResponse.Bytes.Length) response bytes)"
    $script:Passed++

    Invoke-ExpectedRejection -Scenario 'missing ExternalId' -Body (Get-RequestBytes (New-SoapEnvelope -ExternalId $null -OmitExternalId))
    Invoke-ExpectedRejection -Scenario 'null ExternalId' -Body (Get-RequestBytes (New-SoapEnvelope -ExternalId $null))
    Invoke-ExpectedRejection -Scenario 'blank ExternalId' -Body (Get-RequestBytes (New-SoapEnvelope -ExternalId '   '))
    Invoke-ExpectedRejection -Scenario 'invalid ExternalId character' -Body (Get-RequestBytes (New-SoapEnvelope -ExternalId 'SO/1001'))
    Invoke-ExpectedRejection -Scenario 'ExternalId over 50 characters' -Body (Get-RequestBytes (New-SoapEnvelope -ExternalId ('A' * 51)))
    Invoke-ExpectedRejection -Scenario 'wrong operation namespace' -Body (Get-RequestBytes (New-SoapEnvelope -ExternalId 'SO-1001' -OperationNamespace 'urn:eig:legacy:orders:wrong'))
    Invoke-ExpectedRejection -Scenario 'malformed SOAP XML' -Body (Get-RequestBytes '<soap:Envelope xmlns:soap="http://schemas.xmlsoap.org/soap/envelope/"><soap:Body>')

    $dtdEnvelope = '<!DOCTYPE soap:Envelope [<!ENTITY local "SO-1001">]>' + (New-SoapEnvelope -ExternalId '&local;')
    Invoke-ExpectedRejection -Scenario 'DTD request' -Body (Get-RequestBytes $dtdEnvelope)

    $largeId = 'A' * 17000
    $largeBody = Get-RequestBytes (New-SoapEnvelope -ExternalId $largeId)
    if ($largeBody.Length -le $script:MaximumRequestBytes) {
        throw 'Oversized request test did not exceed 16 KiB.'
    }
    $largeResponse = Invoke-SoapRequest -Body $largeBody -AllowOversizedRequest
    Assert-Rejected -Response $largeResponse -Scenario 'request over 16 KiB'
    Write-Output "PASS request over 16 KiB (HTTP $($largeResponse.StatusCode), $($largeResponse.Bytes.Length) response bytes)"
    $script:Passed++

    $response = Invoke-SoapRequest -Body (Get-RequestBytes (New-SoapEnvelope -ExternalId 'SO-1001'))
    $order = Get-OrderFromResponse -Response $response
    Assert-Order -Actual $order -ExternalId 'SO-1001' -CustomerName 'Example Retail Ltd' -OrderDate '2026-12-23T14:00:00Z' -TotalAmount ([decimal]125.50) -Items $fixture1001
    Write-Output 'PASS valid call after rejection cases'
    $script:Passed++

    Write-Output "PASS all $script:Passed PowerShell live-service checks"
    exit 0
}
catch {
    [Console]::Error.WriteLine("FAIL: {0}", $_.Exception.Message)
    exit 1
}
