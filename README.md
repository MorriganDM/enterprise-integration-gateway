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

Choose the Architecture Explorer for a frontend-only walkthrough, or the full demo to import fictional orders through WCF and SQL Server.

### Architecture Explorer

Use a current browser, Git, Node.js 26.7.0 and npm 12.1.0. In a Windows terminal:

```powershell
git clone https://github.com/MorriganDM/enterprise-integration-gateway.git
Set-Location .\enterprise-integration-gateway\src\Web
npm.cmd ci
if ($LASTEXITCODE -ne 0) { throw 'Frontend restore failed.' }
npm.cmd start
```

Open [Architecture Explorer](http://127.0.0.1:4200/architecture). It runs client-side. SQL Server, WCF and Gateway are unnecessary for the presentation. Stop the Angular dev server with Ctrl+C.

### Full Integration Demo

Use Windows x64, Docker Desktop with its Linux x64 engine and Compose v2, PowerShell 7.4 or later, Windows PowerShell 5.1, .NET 10, Visual Studio/MSBuild web tooling, the .NET Framework 4.8 Targeting Pack, IIS Express, and the Node/npm versions above. See the [prerequisite installation and troubleshooting guide](docs/runbooks/local-automation.md#prerequisites) for workloads and system requirements.

**First setup.** Start Docker Desktop in Linux-container mode, then run:

```powershell
git clone https://github.com/MorriganDM/enterprise-integration-gateway.git
Set-Location .\enterprise-integration-gateway
pwsh -NoProfile -File .\scripts\Setup-Eig.ps1
```

Review and explicitly accept the SQL Server Developer license and current-user CA trust when prompted. Setup prepares isolated SQL resources, restores dependencies and compiles all three applications. It preserves existing EIG environments.

**Start or restart.** From the same checkout under the same Windows account:

```powershell
pwsh -NoProfile -File .\scripts\Start-Eig.ps1
```

The script opens [Orders](http://127.0.0.1:4200/) after the local stack is ready. [Architecture Explorer](http://127.0.0.1:4200/architecture) and [Gateway health](http://127.0.0.1:5070/health) use the default loopback ports. Start prints the exact WCF endpoint. Stop an independently running frontend on port 4200, or use the [documented port options](docs/runbooks/local-automation.md#start-rehearse-and-stop).

**Demonstrate.** On an empty demo, import SO-1001 and check HTTP 201 with Location. Repeat to see HTTP 200 and the original persisted snapshot. SO-1002 and SO-1003 are additional fixtures. SO-9999 demonstrates a safe not-found response with a correlation ID.

**Stop or reset.** Stop the session, then reset only if you want an empty database for another rehearsal.

```powershell
pwsh -NoProfile -File .\scripts\Stop-Eig.ps1
pwsh -NoProfile -File .\scripts\Reset-Eig.ps1
```

Reset identifies the configured demo, displays the target and requires its exact confirmation. It retains the schema, identities and permissions. Start again for another rehearsal. See the [automation runbook](docs/runbooks/local-automation.md), [manual startup and reset](docs/runbooks/local-mvp.md) and the [standalone SQL environment](docs/runbooks/local-sql.md).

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

Build the WCF project first for its checks. [SQL integration tests](database/README.md#sql-integration-tests) use a separate test database. [GitHub Actions](.github/workflows/ci.yml) runs Windows WCF, Gateway, SQL and Angular jobs on pull requests. See the [latest published baseline run](https://github.com/MorriganDM/enterprise-integration-gateway/actions/runs/52261871971) and the [automation verification record](docs/reviews/eig-013-local-automation.md).

## Limitations and next steps

New imports depend on the Windows WCF host. The Explorer runs client-side and its animations are educational simulations. Local verification uses synthetic data and loopback services. Public hosting is deferred until compatibility, security, cost and deployment requirements in [AC-14](PROJECT_PLAN.md#13-acceptance-criteria) are verified.
