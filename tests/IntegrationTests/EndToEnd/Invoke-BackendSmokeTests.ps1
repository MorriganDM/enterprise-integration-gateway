#requires -Version 7.5
[CmdletBinding()]
param(
    [Parameter(Mandatory)]
    [uri] $GatewayBaseUri,

    [Parameter(Mandatory)]
    [switch] $IsolatedTestDatabase
)

$ErrorActionPreference = 'Stop'
if (-not $IsolatedTestDatabase) {
    throw 'Run against an isolated test database. This suite writes two fictional orders.'
}
if (-not $GatewayBaseUri.IsAbsoluteUri -or -not $GatewayBaseUri.IsLoopback -or
    $GatewayBaseUri.Scheme -notin @('http', 'https') -or
    $GatewayBaseUri.AbsolutePath -ne '/' -or $GatewayBaseUri.Query -or
    $GatewayBaseUri.Fragment -or $GatewayBaseUri.UserInfo) {
    throw 'Provide the root HTTP(S) URI of the Gateway on loopback.'
}

function Assert-Condition([bool] $Condition, [string] $Message) {
    if (-not $Condition) { throw $Message }
}

function Read-Response($PendingResponse) {
    $response = $PendingResponse.GetAwaiter().GetResult()
    try {
        $body = $response.Content.ReadAsStringAsync().GetAwaiter().GetResult()
        $mediaType = $response.Content.Headers.ContentType.MediaType
        $json = if ($mediaType -in @('application/json', 'application/problem+json') -and $body) {
            ConvertFrom-Json -InputObject $body -AsHashtable -DateKind String
        }
        [pscustomobject]@{
            Status = [int] $response.StatusCode
            ContentType = $mediaType
            Location = $response.Headers.Location
            Json = $json
        }
    }
    finally {
        $response.Dispose()
    }
}

function Test-Problem($Response, [int] $Status, [string] $Code) {
    Assert-Condition ($Response.Status -eq $Status) "Expected HTTP $Status for $Code."
    Assert-Condition ($Response.ContentType -eq 'application/problem+json') "Expected Problem Details for $Code."
    Assert-Condition ($Response.Json.code -ceq $Code) "Unexpected Problem Details code for HTTP $Status."
    Assert-Condition (-not [string]::IsNullOrWhiteSpace($Response.Json.correlationId)) "Missing correlationId for $Code."
}

function Test-EqualSnapshot($Expected, $Actual) {
    foreach ($field in @('id', 'externalId', 'customerName', 'orderDate', 'totalAmount', 'importedAt')) {
        Assert-Condition ($Expected.ContainsKey($field) -and $Actual.ContainsKey($field) -and
            $Expected[$field] -ceq $Actual[$field]) "The persisted order field $field changed."
    }
    Assert-Condition ($Expected.items.Count -ge 1 -and $Expected.items.Count -eq $Actual.items.Count) 'The persisted item count changed.'
    for ($line = 0; $line -lt $Expected.items.Count; $line++) {
        foreach ($field in @('id', 'productCode', 'quantity', 'unitPrice')) {
            Assert-Condition ($Expected.items[$line].ContainsKey($field) -and $Actual.items[$line].ContainsKey($field) -and
                $Expected.items[$line][$field] -ceq $Actual.items[$line][$field]) "The persisted item field $field changed on line $($line + 1)."
        }
    }
}

$handler = [System.Net.Http.HttpClientHandler]::new()
$handler.AllowAutoRedirect = $false
$handler.UseProxy = $false
$client = [System.Net.Http.HttpClient]::new($handler)
$client.BaseAddress = $GatewayBaseUri
$client.Timeout = [TimeSpan]::FromSeconds(60)
$client.MaxResponseContentBufferSize = 1024 * 1024

try {
    $health = Read-Response ($client.GetAsync('health'))
    Assert-Condition ($health.Status -eq 200) 'The Gateway liveness request failed.'
    $initial = Read-Response ($client.GetAsync('api/orders?page=1&pageSize=20'))
    Assert-Condition ($initial.Status -eq 200 -and $initial.Json.totalCount -eq 0) 'Expected an empty isolated test database.'

    $created = Read-Response ($client.PostAsync('api/orders/import/so-1001', $null))
    Assert-Condition ($created.Status -eq 201) 'Expected HTTP 201 for the first SO-1001 import.'
    Assert-Condition ($created.Json.externalId -ceq 'SO-1001' -and [long] $created.Json.id -gt 0) 'Missing canonical ID or persisted order ID.'
    $detailPath = "api/orders/$($created.Json.id)"
    Assert-Condition ($created.Location.OriginalString -ceq "/$detailPath") 'Unexpected Location for SO-1001.'
    Assert-Condition ($created.Json.items.Count -eq 2 -and [decimal] $created.Json.totalAmount -eq 125.50) 'SO-1001 fixture values differ.'
    Assert-Condition (($created.Json.items.productCode -join ',') -ceq 'PROD-01,PROD-02') 'SO-1001 item order differs.'
    Assert-Condition ($created.Json.items[0].quantity -eq 2 -and [decimal] $created.Json.items[0].unitPrice -eq 30.25) 'SO-1001 first line differs.'
    Assert-Condition ($created.Json.items[1].quantity -eq 1 -and [decimal] $created.Json.items[1].unitPrice -eq 65.00) 'SO-1001 second line differs.'

    $repeat = Read-Response ($client.PostAsync('api/orders/import/SO-1001', $null))
    Assert-Condition ($repeat.Status -eq 200) 'Expected HTTP 200 for repeated SO-1001.'
    Test-EqualSnapshot $created.Json $repeat.Json
    $details = Read-Response ($client.GetAsync($detailPath))
    Assert-Condition ($details.Status -eq 200) 'Could not retrieve SO-1001 by persisted ID.'
    Test-EqualSnapshot $created.Json $details.Json
    Write-Output 'PASS first import, Location, repeat and detail return the same complete snapshot'

    $pendingFirst = $client.PostAsync('api/orders/import/SO-1002', $null)
    $pendingSecond = $client.PostAsync('api/orders/import/SO-1002', $null)
    $first = Read-Response $pendingFirst
    $second = Read-Response $pendingSecond
    Assert-Condition ((@($first.Status, $second.Status) | Sort-Object) -join ',' -eq '200,201') 'Expected one 201 and one 200 for concurrent imports.'
    Test-EqualSnapshot $first.Json $second.Json
    Assert-Condition ($first.Json.externalId -ceq 'SO-1002' -and $first.Json.items.Count -eq 1 -and
        [decimal] $first.Json.totalAmount -eq 30.3750 -and [decimal] $first.Json.items[0].unitPrice -eq 10.1250) 'SO-1002 persisted values differ.'
    Write-Output 'PASS concurrent imports return one Created and one Existing with the same complete snapshot'

    $list = Read-Response ($client.GetAsync('api/orders?page=1&pageSize=20'))
    Assert-Condition ($list.Status -eq 200 -and $list.Json.totalCount -eq 2 -and
        $list.Json.items.Count -eq 2 -and $list.Json.page -eq 1 -and $list.Json.pageSize -eq 20) 'Unexpected list or pagination.'
    Assert-Condition (($list.Json.items.externalId -join ',') -ceq 'SO-1002,SO-1001') 'Unexpected summary order.'
    $pastEnd = Read-Response ($client.GetAsync('api/orders?page=2&pageSize=20'))
    Assert-Condition ($pastEnd.Status -eq 200 -and $pastEnd.Json.totalCount -eq 2 -and
        $pastEnd.Json.items.Count -eq 0) 'Unexpected past-end page.'

    Test-Problem (Read-Response ($client.GetAsync('api/orders/not-a-number'))) 400 'invalid_request'
    Test-Problem (Read-Response ($client.GetAsync('api/orders/9223372036854775807'))) 404 'order_not_found'
    Test-Problem (Read-Response ($client.PostAsync('api/orders/import/SO-9999', $null))) 404 'legacy_order_not_found'
    $afterFault = Read-Response ($client.GetAsync('api/orders?page=1&pageSize=20'))
    Assert-Condition ($afterFault.Status -eq 200 -and $afterFault.Json.totalCount -eq 2) 'An invalid or unknown order changed the persisted count.'
    Write-Output 'PASS pagination, malformed ID, separate not-found codes and unchanged count'
}
finally {
    $client.Dispose()
}
