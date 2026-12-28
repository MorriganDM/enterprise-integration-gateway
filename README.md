# Enterprise Integration Gateway

EIG is a portfolio and learning project inspired by a CI&T .NET developer opportunity. It demonstrates how a team can use an existing ERP from a modern application while replacing workflows incrementally. All orders and customer data are fictional.

## Architecture

```mermaid
flowchart LR
    Angular[Angular and TypeScript] -->|REST over HTTP and JSON| Gateway[ASP.NET Core Gateway]
    Gateway -->|SOAP 1.1 and XML| ERP[WCF ERP in Windows IIS Express]
    Gateway -->|ADO.NET and SQL| SQL[(SQL Server)]
```

Angular 22 runs the Orders workspace and the four-section [Architecture Explorer](docs/specifications/eig-011-architecture-explorer.md). The .NET 10 Gateway separates API, application, domain and infrastructure responsibilities inside one deployable service. The ERP is real .NET Framework 4.8 WCF. SQL Server 2022 Developer uses a versioned schema, a loopback listener and validated TLS.

The Gateway checks for a stored order before calling SOAP. It validates the upstream response, then writes the order and its items in one SQL transaction using parameterized ADO.NET commands. A database uniqueness constraint resolves competing imports and the first committed snapshot is retained. [SOAP contract](docs/contracts/legacy-orders/v1/README.md) · [REST contract](docs/contracts/gateway/v1/openapi.yaml) · [Architecture decisions](PROJECT_PLAN.md)

## Local setup

**Prerequisites.** Use Windows with Visual Studio MSBuild and web application build tools, .NET Framework 4.8 targeting pack and IIS Express. Install the .NET 10 SDK selected in [global.json](global.json), Windows PowerShell 5.1 and PowerShell 7, Node 26.7.0 and npm 12.1.0. Use a current browser with JSON reviver source support for precise numbers. A fresh SQL setup also needs Docker Desktop with its Linux x64 engine, Compose and OpenSSL 3.

**1. Prepare SQL.** For a fresh host, [configure the local CA and SQL container](docs/runbooks/local-sql.md). For an existing environment, reuse its container, trust, volumes and credentials. Create a demo once, save the run ID, and skip these scripts on subsequent starts of that database.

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

Open [Orders](http://127.0.0.1:4200/) or [Architecture Explorer](http://127.0.0.1:4200/architecture). The dev proxy sends Orders requests to 127.0.0.1:5070. See the [local demo runbook](docs/runbooks/local-mvp.md) for startup checks and shutdown.

## Demonstrate and reset

On an empty demo database, type SO-1001. The first import returns HTTP 201 with Location and a persisted order with items. Repeat the same import. HTTP 200 returns the original snapshot, with a single list entry. Use SO-1002 and SO-1003 for other fixtures, or SO-9999 for a safe not-found error and correlation ID.

To reset between rehearsals, stop the Gateway and run from the repository root:

```powershell
powershell.exe -NoProfile -File .\database\local\Reset-DemoDatabase.ps1 -DatabaseName (Read-Host 'Exact enrolled demo database name')
```

The reset requires explicit confirmation and an enrolled demo database created with -Demo. It preserves the schema, identities and permissions. [Reset safeguards and recovery](docs/runbooks/local-mvp.md#reset-between-rehearsals)

## Engineering workflow and verification

The owner defined requirements and architecture and authorized integration. Specialized AI agents implemented substantial portions in isolated Git worktrees. An AI coordinator managed handoffs and integration with independent review, CI evidence and human acceptance. [Governance](docs/workflows/multi-agent-governance.md)

The [accepted MVP evidence](docs/runbooks/mvp-evidence.md) covers live WCF, Gateway, SQL Server and Angular. The [extension verification notes](docs/reviews/local-extension-verification.md) record the separate Explorer and demo reset results. From the repository root, run:

```powershell
dotnet test .\tests\UnitTests\Gateway\Gateway.UnitTests.csproj -c Release
powershell.exe -NoProfile -File .\tests\ContractTests\LegacyWcf\Invoke-MoneyValidationTests.ps1
Push-Location .\src\Web
try {
    npm.cmd test
    npm.cmd run build
} finally { Pop-Location }
```

Build the WCF project first for its checks. [SQL integration tests](database/README.md#sql-integration-tests) use a separate test database. [GitHub Actions](.github/workflows/ci.yml) runs Windows WCF, Gateway, SQL and Angular jobs on pull requests. [Latest pre-extension CI](https://github.com/MorriganDM/enterprise-integration-gateway/actions/runs/52003459324)

## Limitations and next steps

New imports depend on the Windows WCF host. The Explorer runs client-side and its animations are educational simulations. Local verification uses synthetic data and loopback services. Public hosting is deferred until compatibility, security, cost and deployment requirements in [AC-14](PROJECT_PLAN.md#13-acceptance-criteria) are verified.
