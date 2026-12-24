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

The repository baseline contains planning and workflow documentation. Application implementation has not started. Solution names, prerequisites, build commands and local port assignments will be recorded once validated. The first implementation increment, subject to authorization and contract review, is the Windows WCF proof of concept. The intended public hosts are GitHub Pages for Angular, Railway for the gateway, Azure App Service Windows for WCF, and Azure SQL Database for persistence. Public hosting depends on technical feasibility, security, verified pricing and explicit owner approval. The local MVP takes precedence.

- [Project plan](PROJECT_PLAN.md) for scope, architectural decisions and acceptance criteria.
- [Agent instructions](AGENTS.md) for architecture constraints and worktree workflow.
- [Task backlog](TASKS.md) for acceptance criteria, dependencies and ownership.
- [Project status](STATUS.md) for decisions, blockers and verification evidence.
