# Run the local EIG demo

Use Windows with Visual Studio MSBuild and .NET Framework 4.8 targeting tools, IIS Express, .NET SDK 10, Docker Desktop with Linux containers, and the Node/npm versions pinned by `src/Web`. The service data is fictional. All endpoints used by this guide are loopback.

## Prepare SQL Server

Start the existing SQL Server 2022 Developer instance using the [SQL provisioning guide](../../database/README.md). Keep the data and TLS volumes. Keep the approved CA trusted and credentials outside Git. Use the runtime identity for the gateway and a separate provisioning identity for the versioned schema.

For an authorized isolated demo run from the repository root, choose a fresh run ID and use the Windows PowerShell scripts:

```powershell
$run = 'Demo_' + [DateTime]::UtcNow.ToString('yyyyMMddTHHmmssZ')
powershell.exe -NoProfile -File database/local/Initialize-DatabaseIntegrationTest.ps1 -RunId $run
powershell.exe -NoProfile -File database/local/Apply-DatabaseSchema.ps1 -RunId $run
```

This creates a dedicated database and dedicated identities. The schema requires an empty database. Reuse the prepared database after startup. To verify the repository suite, use a different fresh run ID and run `Invoke-DatabaseIntegrationTests.ps1 -RunId <id>` after restore. The test fixture applies its own schema.

## Run the components

1. Build WCF Release using the [Legacy runbook](../../tests/ContractTests/LegacyWcf/RUNBOOK.md). In a separate terminal from the repository root, set the evidence directory and start the same loopback holder used during local verification. Keep this terminal open and note the printed endpoint.
```powershell
$env:EIG010_EVIDENCE = Join-Path $env:TEMP ('eig-demo-' + [guid]::NewGuid().ToString('N'))
powershell.exe -NoProfile -File tests/IntegrationTests/EndToEnd/Hold-LocalWcf.ps1
```

To request a controlled shutdown, create an empty file named `stop` in the printed session's evidence directory from another terminal. The holder stops its own process and also has a bounded lifetime.

2. Build the gateway with `dotnet build Gateway.sln -c Release`. In a PowerShell 7 terminal owned by the same Windows user, configure the following values. Use the endpoint that IIS Express reported.

```powershell
$endpoint = 'http://127.0.0.1:5180/LegacyOrderService.svc'
$database = 'EIG_Test_' + $run
$directory = Join-Path $env:LOCALAPPDATA 'EIG/SqlServer/tests'
$runtime = Import-Clixml (Join-Path $directory "$database.runtime.xml")
$connection = [System.Data.SqlClient.SqlConnectionStringBuilder]::new()
$connection['Data Source'] = 'tcp:127.0.0.1,14333'
$connection['Initial Catalog'] = $database
$connection['User ID'] = $runtime.UserName
$connection['Password'] = $runtime.GetNetworkCredential().Password
$connection['Encrypt'] = $true
$connection['TrustServerCertificate'] = $false
$connection['Persist Security Info'] = $false
try {
    $env:ConnectionStrings__GatewayDb = $connection.ConnectionString
    $env:LegacyErp__Endpoint = $endpoint
    dotnet run --project src/Gateway.Api -c Release --no-build -- --urls http://127.0.0.1:5070
} finally {
    Remove-Item Env:ConnectionStrings__GatewayDb,Env:LegacyErp__Endpoint -ErrorAction SilentlyContinue
    $connection.Clear()
}
```

3. Start Angular from `src/Web` using the package lockfile and its documented loopback start command. Use the local development proxy for the gateway at port 5070. The browser only accesses the REST API.

## Demonstrate and diagnose

Start with an empty database. Import SO-1001, inspect the persisted detail and repeat the same ID. Also try SO-9999. For the scripted backend acceptance, run:

```powershell
pwsh -NoProfile -File tests/IntegrationTests/EndToEnd/Invoke-BackendSmokeTests.ps1 -GatewayBaseUri http://127.0.0.1:5070/ -IsolatedTestDatabase
```

The runner writes fictional orders to the isolated database. The already-imported order must still replay if the ERP is unreachable. New imports fail safely when the ERP is unavailable. Use the response correlation ID with gateway diagnostics. `/health` reports only the gateway process liveness. Compare the [REST contract](../contracts/gateway/v1/openapi.yaml) and [SOAP contract](../contracts/legacy-orders/v1/README.md).

Stop the Angular and gateway terminal processes and the IIS Express process you started. Preserve the existing SQL infrastructure and test data unless specifically authorized to clean the isolated run.


## Study the demonstrated flow

```mermaid
sequenceDiagram
    participant UI as Angular demo
    participant API as ASP.NET Core Gateway
    participant WCF as Windows WCF ERP
    participant DB as SQL Server
    UI->>API: POST import by external ID
    API->>DB: Read canonical external ID
    alt existing snapshot
        DB-->>API: Persisted order and items
        API-->>UI: 200 existing
    else first import
        API->>WCF: SOAP 1.1 order request
        WCF-->>API: Order or typed fault
        API->>API: Bound XML, validate identity and exact values
        API->>DB: Insert header and lines in one transaction
        DB-->>API: Committed snapshot or unique-key contention
        API-->>UI: 201 created, 200 winner, or safe Problem Details
    end
```

- Read `LegacyOrderService.GetOrderByExternalId` in [LegacyOrderService.cs](../../src/LegacyERP/LegacyOrderService.cs) together with [Web.config](../../src/LegacyERP/Web.config) to see why the legacy service uses Windows, SOAP 1.1 and a typed fault.
- Compare the bounded [SOAP adapter](../../src/Gateway.Infrastructure/LegacySoap/LegacySoapOrderReader.cs) and [upstream mapper](../../src/Gateway.Application/Orders/UpstreamOrderMapper.cs). The first enforces the wire format. The second checks the order identity, assigns line numbers and applies the domain rules.
- Follow [OrderApplicationService.cs](../../src/Gateway.Application/Orders/OrderApplicationService.cs) and the [SQL repository](../../src/Gateway.Infrastructure/Persistence/SqlOrderRepository.cs). Explain why the existing-order lookup precedes SOAP and why the SOAP call stays outside the transaction. Review the named uniqueness constraint and the bounded reconciliation after an ambiguous commit.
- Compare [GatewayEndpoints.cs](../../src/Gateway.Api/Endpoints/GatewayEndpoints.cs) with the [error middleware](../../src/Gateway.Api/Errors/GatewayProblemDetailsMiddleware.cs). Explain the 400, 404, 502, 503 and 504 distinction and use the correlation ID to find the structured failure category.
- Demo limitation: results are fictional and the infrastructure is local. The SQL and HTTP tests establish transaction and integration behavior for the reviewed source. Local liveness is independent of WCF and SQL readiness.
