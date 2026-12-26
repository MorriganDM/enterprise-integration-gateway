param(
    [string]$ServiceAssemblyPath = (Join-Path $PSScriptRoot '..\..\..\src\LegacyERP\bin\EnterpriseIntegrationGateway.LegacyERP.dll')
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$resolvedAssemblyPath = (Resolve-Path -LiteralPath $ServiceAssemblyPath).Path
$assembly = [System.Reflection.Assembly]::LoadFrom($resolvedAssemblyPath)
$serviceType = $assembly.GetType('EnterpriseIntegrationGateway.LegacyERP.LegacyOrderService', $true)
$orderType = $assembly.GetType('EnterpriseIntegrationGateway.LegacyERP.LegacyOrder', $true)
$itemType = $assembly.GetType('EnterpriseIntegrationGateway.LegacyERP.LegacyOrderItem', $true)
$bindingFlags = [System.Reflection.BindingFlags]::Static -bor [System.Reflection.BindingFlags]::NonPublic
$validator = $serviceType.GetMethod('ValidateFixture', $bindingFlags)
if ($null -eq $validator) {
    throw 'The service fixture validator was not found.'
}

$listDefinition = [System.Collections.Generic.List[object]].GetGenericTypeDefinition()
$itemListType = $listDefinition.MakeGenericType([type[]]@($itemType))
$invariantCulture = [System.Globalization.CultureInfo]::InvariantCulture

function ConvertTo-TestDecimal {
    param([Parameter(Mandatory)][string]$Value)

    return [decimal]::Parse($Value, $script:invariantCulture)
}

function New-TestOrder {
    param(
        [Parameter(Mandatory)][decimal]$UnitPrice,
        [Parameter(Mandatory)][decimal]$TotalAmount,
        [int]$Quantity = 1
    )

    $order = [System.Activator]::CreateInstance($script:orderType)
    $order.ExternalId = 'MONEY-TEST'
    $order.CustomerName = 'Synthetic Validation Test'
    $order.OrderDate = [DateTime]::SpecifyKind([DateTime]'2026-12-23T14:00:00', [DateTimeKind]::Utc)
    $order.TotalAmount = $TotalAmount

    $item = [System.Activator]::CreateInstance($script:itemType)
    $item.ProductCode = 'TEST-01'
    $item.Quantity = $Quantity
    $item.UnitPrice = $UnitPrice

    $items = [System.Activator]::CreateInstance($script:itemListType)
    $items.Add($item)
    $order.Items = $items
    return $order
}

function Invoke-ValidationCase {
    param(
        [Parameter(Mandatory)][string]$Name,
        [Parameter(Mandatory)]$Order,
        [Parameter(Mandatory)][bool]$ShouldReject,
        [string]$ExpectedMessage
    )

    $rejected = $false
    $rejectionMessage = $null
    try {
        [void]$script:validator.Invoke($null, [object[]]@('MONEY-TEST', $Order))
    }
    catch {
        $validationException = $_.Exception
        while ($null -ne $validationException.InnerException -and
               $validationException -isnot [System.InvalidOperationException]) {
            $validationException = $validationException.InnerException
        }
        if ($validationException -isnot [System.InvalidOperationException]) {
            throw
        }
        $rejected = $true
        $rejectionMessage = $validationException.Message
    }

    if ($rejected -ne $ShouldReject) {
        throw "Directed monetary validation case '$Name' had unexpected acceptance/rejection behavior."
    }
    if ($ExpectedMessage -and $rejectionMessage -cne $ExpectedMessage) {
        throw "Directed monetary validation case '$Name' was rejected for '$rejectionMessage', expected '$ExpectedMessage'."
    }

    if ($ShouldReject) {
        Write-Output "PASS rejected $Name"
    }
    else {
        Write-Output "PASS accepted $Name"
    }
}

$maximum = ConvertTo-TestDecimal '999999999999999.9999'
$cases = @(
    @{ Name = 'ordinary exact four-place values'; Price = (ConvertTo-TestDecimal '10.1250'); Total = (ConvertTo-TestDecimal '10.1250'); Quantity = 1; Reject = $false },
    @{ Name = 'DECIMAL(19,4) upper boundary'; Price = $maximum; Total = $maximum; Quantity = 1; Reject = $false },
    @{ Name = 'negative unit price'; Price = (ConvertTo-TestDecimal '-0.0001'); Total = [decimal]0; Quantity = 1; Reject = $true; ExpectedMessage = 'The synthetic order fixture contains an invalid item.' },
    @{ Name = 'unit price with excess precision'; Price = (ConvertTo-TestDecimal '0.00001'); Total = [decimal]0; Quantity = 1; Reject = $true; ExpectedMessage = 'The synthetic order fixture contains an invalid item.' },
    @{ Name = 'total with excess precision'; Price = [decimal]0; Total = (ConvertTo-TestDecimal '0.00001'); Quantity = 1; Reject = $true },
    @{ Name = 'unit price above DECIMAL(19,4) maximum'; Price = (ConvertTo-TestDecimal '1000000000000000'); Total = [decimal]0; Quantity = 1; Reject = $true; ExpectedMessage = 'The synthetic order fixture contains an invalid item.' },
    @{ Name = 'total above DECIMAL(19,4) maximum'; Price = [decimal]0; Total = (ConvertTo-TestDecimal '1000000000000000'); Quantity = 1; Reject = $true },
    @{ Name = 'divergent total'; Price = [decimal]1; Total = (ConvertTo-TestDecimal '1.01'); Quantity = 1; Reject = $true },
    @{ Name = 'calculated line total above DECIMAL(19,4) maximum'; Price = $maximum; Total = $maximum; Quantity = 2; Reject = $true }
)

foreach ($case in $cases) {
    $order = New-TestOrder -UnitPrice $case.Price -TotalAmount $case.Total -Quantity $case.Quantity
    $validationArguments = @{
        Name = $case.Name
        Order = $order
        ShouldReject = $case.Reject
    }
    if ($case.ContainsKey('ExpectedMessage')) {
        $validationArguments.ExpectedMessage = $case.ExpectedMessage
    }
    Invoke-ValidationCase @validationArguments
}

Write-Output "PASS all $($cases.Count) directed monetary validation checks"
