# Run the local EIG demo

Use the [automation runbook](local-automation.md) for the setup, start, stop and reset scripts. The commands here are the manual alternative for individual components and earlier environments. Everything uses fictional orders and loopback. The [SQL setup guide](local-sql.md) covers first-time CA, TLS and container configuration and restarting an existing environment.

## Prepare SQL Server

The manual setup creates a reusable database with Initialize-DatabaseIntegrationTest.ps1 -Demo, then applies the versioned schema once. Save the run ID and the database name printed by provisioning. Reuse both on restart. The Gateway uses only that run's restricted runtime identity. Keep schema provisioning and SQL integration tests separate from the live demo. [Database guide](../../database/README.md)

### Manual setup commands

**1. Prepare SQL.** For a fresh host, [configure the local CA and SQL container](local-sql.md). For an existing environment, reuse its container, trust, volumes and credentials. Create a demo once, save the run ID, and skip these scripts on subsequent starts of that database.

```powershell
$run = 'Demo_' + [DateTime]::UtcNow.ToString('yyyyMMddTHHmmssZ') + '_' + [guid]::NewGuid().ToString('N').Substring(0, 6)
powershell.exe -NoProfile -File .\database\local\Initialize-DatabaseIntegrationTest.ps1 -RunId $run -Demo
if ($LASTEXITCODE -ne 0) { throw 'Demo provisioning failed.' }
powershell.exe -NoProfile -File .\database\local\Apply-DatabaseSchema.ps1 -RunId $run
if ($LASTEXITCODE -ne 0) { throw 'Demo schema setup failed.' }
$run
```

**2. Start WCF.** Run from the repository root in a dedicated terminal. For a restart, reuse the Release build if the sources are unchanged.

```powershell
$vswhere = Join-Path ([Environment]::GetFolderPath('ProgramFilesX86')) 'Microsoft Visual Studio\Installer\vswhere.exe'
$msbuild = & $vswhere -latest -products '*' -requires Microsoft.Component.MSBuild -find MSBuild\Current\Bin\MSBuild.exe | Select-Object -First 1
if (!$msbuild) { throw 'MSBuild was not found.' }
& $msbuild .\src\LegacyERP\LegacyERP.csproj /m /p:Configuration=Release /p:UseSharedCompilation=false /nologo
if ($LASTEXITCODE -ne 0) { throw 'WCF build failed.' }
$env:EIG010_EVIDENCE = Join-Path $env:TEMP ('eig-wcf-' + [guid]::NewGuid().ToString('N'))
$env:EIG010_EVIDENCE
powershell.exe -NoProfile -File .\tests\IntegrationTests\EndToEnd\Hold-LocalWcf.ps1
```

**3. Start the Gateway.** Use another terminal at the repository root. Supply the saved run ID and the WCF URL printed by the holder.

```powershell
dotnet build Gateway.sln -c Release
if ($LASTEXITCODE -ne 0) { throw 'Gateway build failed.' }
$run = Read-Host 'Demo run ID'
$legacy = Read-Host 'WCF service URL printed by the holder'
powershell.exe -NoProfile -File .\database\local\Start-DemoGateway.ps1 -RunId $run -LegacyEndpoint $legacy
```

The launcher uses the current-user DPAPI runtime credential with validated SQL TLS. Liveness is available at [127.0.0.1:5070/health](http://127.0.0.1:5070/health). The WCF URL normally uses port 5180, or the next available port printed by the holder. Append ?wsdl to inspect the service metadata.

**4. Start Angular.** Use another terminal at the repository root. Run npm ci for a fresh dependency tree or after the lockfile changes.

```powershell
Set-Location .\src\Web
npm.cmd ci
if ($LASTEXITCODE -ne 0) { throw 'Frontend restore failed.' }
npm.cmd start
```

Open [Orders](http://127.0.0.1:4200/) or [Architecture Explorer](http://127.0.0.1:4200/architecture). The dev proxy sends Orders requests to 127.0.0.1:5070. See the [shutdown instructions](#run-the-components) for startup checks and shutdown.

## Reset between rehearsals

Stop the Gateway and let active imports finish. Keep SQL Server and its trusted certificate available. From the repository root, run the following as the Windows user who provisioned the demo:

```powershell
powershell.exe -NoProfile -File .\database\local\Reset-DemoDatabase.ps1 -DatabaseName (Read-Host 'Exact enrolled demo database name')
```

Review the target and type RESET, a space and the exact database name. Blank or different input cancels. Reset checks the actual database, Developer instance, scoped login and the marker created by provisioning with -Demo. Earlier unmarked databases are ineligible. Use a separate enrolled demo and preserve the earlier databases.

The transaction deletes order items before orders and verifies both tables are empty before commit. Schema, constraints, indexes, identity counters, users and permissions are retained. SQL failures before commit roll back. If a connection failure leaves commit uncertain, leave writers stopped and check both tables before retrying. Repeating the operation on an eligible empty database is safe. To recover previous data, restore a backup separately or reimport the fictional fixtures.

## Run the components

1. Start the WCF holder following the [manual setup commands](#manual-setup-commands). It uses the installed IIS Express template with a session-local config and prints READY with the chosen endpoint. Append ?wsdl to check metadata. Use -IisExpressRoot for a custom IIS Express installation. The holder defaults to a 55-minute maximum lifetime. The orchestrated demo uses -UntilStopped.
2. In another terminal, use the saved run ID and WCF URL with [Start-DemoGateway.ps1](../../database/local/Start-DemoGateway.ps1). It uses the runtime DPAPI credential, certificate-validated SQL and a process-scoped connection string. The default port is 5070. Request /health for process liveness and /api/orders?page=1&pageSize=20 for a read-only SQL check. If selecting a different port, also point the local Angular proxy to that port.
3. Start Angular from src/Web using the lockfile. Open http://127.0.0.1:4200/ for Orders and http://127.0.0.1:4200/architecture for the Explorer. The Explorer can be used while the backend is stopped.

Stop Angular and Gateway with Ctrl+C in their terminals. For WCF, create an empty file called stop in the evidence directory printed at startup, using New-Item -ItemType File -Path (Join-Path $wcfEvidence 'stop') after assigning $wcfEvidence to that printed directory. The holder stops only its own process. Preserve the SQL container, credentials, volumes and databases.

## Demonstrate and diagnose

On an empty demo, type SO-1001. Verify 201 and Location, inspect the saved items, then repeat and verify 200 with the same snapshot. SO-9999 demonstrates a safe 404 and correlation ID when the ERP is available. A saved order still replays if only ERP is down. See the [REST contract](../contracts/gateway/v1/openapi.yaml) and [SOAP contract](../contracts/legacy-orders/v1/README.md).

The following backend smoke test writes fictional orders. Use a separate empty test database with the schema applied and Gateway configured for that database:

```powershell
pwsh -NoProfile -File .\tests\IntegrationTests\EndToEnd\Invoke-BackendSmokeTests.ps1 -GatewayBaseUri http://127.0.0.1:5070/ -IsolatedTestDatabase
```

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
