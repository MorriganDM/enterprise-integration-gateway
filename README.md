# Enterprise Integration Gateway

Enterprise Integration Gateway (EIG) is a portfolio project for demonstrating interoperability between a fictional legacy ERP and a modern integration API. It uses synthetic sales orders to exercise SOAP/XML, validation, transactional SQL persistence, idempotent imports, and REST/JSON. A reproducible local demo is the primary milestone.

## Planned architecture

| Component | Role |
| --- | --- |
| Legacy ERP | .NET Framework 4.8 WCF service on Windows IIS or IIS Express, exposing a SOAP order operation and WSDL. |
| Gateway | One ASP.NET Core API on .NET 10, with API, Application, Domain and Infrastructure responsibilities. |
| Persistence | SQL Server via Microsoft.Data.SqlClient and direct ADO.NET, with parameterized commands and atomic order/item writes. |
| Demo UI | Angular and TypeScript with client-side rendering, consuming the gateway REST API. Browser-side animations and interactions are in scope; SSR is outside the MVP requirements. |

The gateway will fetch and validate SOAP/XML orders, map them into the domain, persist them in SQL Server, and expose imports and reads over REST. The planned test strategy includes a real Windows WCF exchange, xUnit and real SQL Server integration tests.

## Current status

The published baseline contains planning and workflow documentation. The Windows WCF proof of concept has been implemented locally and independently exercised. The latest runtime verification passed. Final handoff, acceptance and publication are pending. See the [EIG-010 follow-up review](docs/reviews/EIG-010-follow-up-review.md). See the [EIG-010 independent review](docs/reviews/EIG-010-independent-review.md) and the [approved EIG-002/EIG-003 contracts](docs/specifications/EIG-002-EIG-003-consolidated-proposal.md). Shared contract approval is recorded; implementation and verification are pending. The intended public hosts are GitHub Pages for Angular, Railway for the gateway, Azure App Service Windows for WCF, and Azure SQL Database for persistence. Public hosting depends on technical feasibility, security, verified pricing and explicit owner approval. The local MVP takes precedence.

- [Project plan](PROJECT_PLAN.md) for scope, architectural decisions and acceptance criteria.
- [Agent instructions](AGENTS.md) for architecture constraints and worktree workflow.
- [Task backlog](TASKS.md) for acceptance criteria, dependencies and ownership.
- [Project status](STATUS.md) for decisions, blockers and verification evidence.
- [Multi-agent governance and first publication plan](docs/workflows/multi-agent-governance.md) for owner delegation, centralized Git operations, handoff and protected-branch PRs.
