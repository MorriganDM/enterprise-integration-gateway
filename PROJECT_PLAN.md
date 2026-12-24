# Enterprise Integration Gateway (EIG) — Project Plan

**Status:** Planning baseline; implementation not started\
**Target MVP date:** 2026-12-28 (Monday)\
**Last updated:** 2026-12-24\
**Owner:** Pedro Nascimento\
**Audience:** Project owner, ChatGPT, Codex and other development agents

> This document is the source of truth for the project scope, technical decisions and acceptance criteria. Approved changes must be recorded here (or in a linked architecture decision record). The companion `AGENTS.md` governs agent behavior. Nothing described as planned or proposed should be represented as implemented or verified.

## 1. Overview

Enterprise Integration Gateway is an original, non-commercial portfolio simulation of a business that operates a legacy ERP and needs a modern integration boundary.

The fictional ERP exposes sales orders through a real SOAP service running on .NET Framework 4.8 and Windows Communication Foundation (WCF). A modern .NET 10 gateway retrieves those orders, processes XML, validates and transforms the data, persists orders and their items in Microsoft SQL Server using ADO.NET, and exposes REST endpoints. A small Angular application demonstrates the integration flow.

All orders, customer names and business data are fictional. The project is designed for learning, technical interview preparation and portfolio demonstration rather than production-scale operation.

## 2. Objectives and professional motivation

### 2.1 Primary objectives

- Demonstrate actual interoperability between .NET Framework and modern .NET, not two modern services pretending to be a legacy system.
- Implement an end-to-end SOAP/XML-to-REST/JSON integration.
- Practice relational modeling, parameterized SQL, transactions, integrity constraints, indexes and ADO.NET.
- Design failure handling, observability, validation and testable integration boundaries.
- Deliver a reproducible local demo as the highest-priority outcome.
- Prepare a clear technical explanation of the implementation and its trade-offs for interviews.

### 2.2 Professional alignment

The project is informed by the competencies in the CI&T Mid Level .NET Developer opportunity (32829), as provided in the project brief. The reference is a learning guide, not a claim that the vacancy remains available, that its requirements have been independently reconfirmed, or that the project constitutes professional employment experience.

| Competency | Planned demonstration |
| --- | --- |
| C# / .NET Framework | WCF service built and executed on .NET Framework 4.8 |
| Modern .NET / REST | ASP.NET Core .NET 10 API and JSON contracts |
| SOAP / XML | WSDL, SOAP request and response, secure XML deserialization and mapping |
| ADO.NET / SQL Server | Explicit SQL commands, connections, parameters, transactions and integration tests |
| Data modeling / optimization | Normalized order/item relationship, unique key, relevant indexes, query-plan analysis when useful |
| Design patterns | Adapter at the legacy boundary; Repository at the persistence boundary when justified |
| Automated testing | xUnit unit and SQL Server integration tests; WCF contract and error validation |
| Root-cause analysis | Correlation IDs, structured logs, reproducible fault scenarios and short incident notes |
| CI/CD / Azure | OS-appropriate GitHub Actions checks; optional validated Azure/Railway deployment |
| Specification-driven development / agentic SDLC | Versioned specifications, acceptance tests, incremental tasks and evidence-based agent review |

The owner must understand the core backend decisions, including binding, XML mapping, SQL transactions, idempotency, asynchronous I/O and failure classification. A polished UI is valuable but does not replace that understanding.

## 3. Scope and priorities

### 3.1 Functional requirements

| ID | Requirement | Priority |
| --- | --- | --- |
| FR-01 | Legacy ERP returns a fictional order and its items by external identifier through a WCF SOAP operation. | Must |
| FR-02 | Gateway requests an order through SOAP over HTTP(S) and processes a valid XML response. | Must |
| FR-03 | Gateway validates the external identifier, order, items and calculated monetary values. | Must |
| FR-04 | Gateway persists the order and its items atomically using ADO.NET and SQL Server. | Must |
| FR-05 | Importing the same external identifier again does not create duplicates, including concurrent requests. | Must |
| FR-06 | REST API lists imported orders and retrieves an order with its items. | Must |
| FR-07 | API classifies missing ERP orders, malformed XML, unavailable ERP, timeouts and persistence failures. | Must |
| FR-08 | API exposes a lightweight health endpoint and structured diagnostics. | Must |
| FR-09 | Angular UI allows a user to select or enter a documented demo order ID, import it, see the result, list orders and inspect details. | Must |
| FR-10 | UI communicates loading, success, already-imported, failure and empty states. | Must |
| FR-11 | Public deployment on the proposed providers, subject to successful compatibility, cost and security checks. | Should |
| FR-12 | Animated integration flow, service status visualization and sanitized, illustrative XML/JSON view. | Could |

### 3.2 Non-functional requirements

- **Compatibility:** the legacy component targets .NET Framework 4.8, hosted by IIS/IIS Express on Windows; the gateway targets .NET 10.
- **Reliability:** database-level integrity and transaction atomicity; duplicate imports are safe; bounded requests, timeouts and error handling.
- **Security:** fictional data, controlled input, safe XML parsing, parameterized SQL, secret management and HTTPS for public traffic.
- **Maintainability:** explicit integration boundaries, contracts, practical separation of concerns and versioned SQL scripts; avoid abstractions without a concrete benefit.
- **Observability:** structured logs and correlation identifiers; no secrets or raw sensitive payloads in logs or error responses.
- **Performance:** small bounded order payloads, indexed lookups, async gateway I/O, no N+1 item loading for lists; measure before adding optimizations. No invented latency or throughput SLA.
- **Reproducibility:** documented setup, dependency versions, SQL provisioning, demo fixtures and platform-specific build commands validated during development.
- **Accessibility:** keyboard-operable UI, readable contrast, clear status feedback, responsive layout and reduced-motion support for optional animations.
- **Budget:** no paid resource may be created, upgraded or used without explicit approval. Public uptime is not a requirement for the local MVP.

## 4. Architecture

### 4.1 Logical architecture

```mermaid
flowchart LR
    User[Demo user] --> Web[Angular frontend]
    Web -->|REST / JSON| Api[ASP.NET Core API - .NET 10]
    Api --> App[Application use cases]
    App --> Domain[Order domain and rules]
    App --> Adapter[SOAP adapter]
    Adapter -->|SOAP / XML over HTTP or HTTPS| ERP[WCF ERP - .NET Framework 4.8]
    App --> Repo[ADO.NET repository]
    Repo -->|Parameterized SQL / transaction| DB[(SQL Server)]
```

- The ERP is an independent Windows-hosted application with deterministic fictional fixtures; no connection to the gateway database.
- The gateway is a single deployable API. Application, domain and infrastructure projects separate code responsibilities without introducing additional network services.
- Angular communicates only with the gateway; it never receives SQL credentials or an ERP authentication secret.
- The gateway is the integration and validation boundary. External XML contracts are not exposed directly as domain objects or public JSON.

### 4.2 Responsibility and dependency boundaries

| Component | Responsibility |
| --- | --- |
| LegacyERP | Implement WCF operation, SOAP contract, XML serialization, fictional fixtures and faults. |
| Gateway.Api | HTTP routing, REST DTOs, validation at the HTTP boundary, dependency composition, OpenAPI, exception/error mapping, CORS and rate limiting. |
| Gateway.Application | Import/list/detail use cases, orchestration, application errors and interfaces for the legacy adapter and repository. |
| Gateway.Domain | Orders, order items and business invariants; no dependency on HTTP, XML or SQL technologies. |
| Gateway.Infrastructure | SOAP client/adapter, XML processing, ADO.NET persistence, infrastructure-specific exceptions and configuration. |
| Web | Demo interface, REST client, presentation and interaction states. |

Proposed dependency direction: Application depends on Domain; Infrastructure implements Application interfaces and may depend on Domain; API composes Application and Infrastructure. Domain must not depend on other projects. LegacyERP and Web remain independently buildable.

Use dependency injection, Adapter and Repository where they provide testable seams. Do not automatically introduce CQRS, MediatR, DDD aggregates, microservices, event buses, service meshes or generic repository frameworks.

### 4.3 Stack and platform compatibility

| Layer | Chosen technology |
| --- | --- |
| Legacy ERP | C#, .NET Framework 4.8, WCF, IIS/IIS Express, `.svc`, `Web.config`, SOAP, XML, WSDL |
| Gateway | C#, .NET 10, ASP.NET Core Web API, async I/O, dependency injection, OpenAPI/Swagger, structured logging |
| SOAP integration | Typed DTOs, secure XML processing, SOAP adapter; choose and document client strategy after contract PoC |
| Persistence | Microsoft SQL Server, Microsoft.Data.SqlClient, ADO.NET, versioned SQL scripts |
| Tests | xUnit for modern gateway, real SQL Server integration tests, WCF contract smoke tests |
| UI | Angular, TypeScript, CSS/SCSS, responsive layout |
| Tooling | Git, GitHub, Docker Compose for compatible Linux components, GitHub Actions |

Entity Framework Core is explicitly excluded. Do not replace .NET Framework 4.8 with .NET 10, CoreWCF or a simulated SOAP endpoint to claim success. Pin compatible versions in project manifests/lockfiles after validation; do not invent currently installed tooling versions.

## 5. Repository organization

One GitHub repository (monorepo). Proposed structure; refine with approval if tooling requires changes:

```text
EnterpriseIntegrationGateway/
├── src/
│   ├── LegacyERP/                # Windows-only .NET Framework WCF web application
│   ├── Gateway.Api/
│   ├── Gateway.Application/
│   ├── Gateway.Domain/
│   ├── Gateway.Infrastructure/
│   └── Web/
├── tests/
│   ├── UnitTests/
│   ├── IntegrationTests/
│   └── ContractTests/           # optional separate smoke-test location
├── database/
│   ├── 001_create_schema.sql
│   └── fixtures/               # optional synthetic DB fixtures used by tests
├── docs/
│   ├── contracts/
│   ├── adr/
│   └── runbooks/
├── .github/workflows/
├── PROJECT_PLAN.md
├── AGENTS.md
├── README.md
├── .gitignore
├── .env.example                 # placeholders only
└── docker-compose.yml
```

A separate modern solution and Windows legacy solution may be preferable to forcing incompatible build tools into one solution. Decide actual solution names and build commands when initializing the repository; record them in README and AGENTS. Database scripts are ordered and versioned; schema changes become new scripts rather than silently editing already-applied scripts.

## 6. Contracts — proposed baseline for owner approval

The following concrete choices resolve initial ambiguities and should be accepted or revised before implementation. Once approved, keep contract tests and docs synchronized. Examples use synthetic data only.

### 6.1 SOAP contract

- Service: `LegacyOrderService`; operation: `GetOrderByExternalId`.
- Transport: SOAP 1.1 using WCF `basicHttpBinding` with HTTP for local development and compatible HTTPS transport for public hosting.
- Proposed stable namespace: `urn:eig:legacy:orders:v1`.
- Contract: an external order identifier is required; a successful response contains exactly one order and one or more items. WCF publishes a WSDL in the PoC, and a reviewed copy is committed to `docs/contracts/`.
- Order fields: ExternalId, CustomerName, OrderDate, TotalAmount, Items. Item fields: ProductCode, Quantity, UnitPrice.
- Missing order: use a documented typed SOAP fault (e.g., `OrderNotFound`), distinct from transport and unexpected faults; record generated namespace/action/fault detail once discovered. No random fault injection on the public endpoint.
- Deterministic fixture IDs: proposed `SO-1001`, `SO-1002`, `SO-1003`; an unknown ID is a reproducible not-found case. Test doubles may produce malformed XML, timeout and unavailability.
- Verify target framework, IIS activation, appropriate binding, WSDL accessibility, XML namespaces and a real SOAP exchange on Windows before implementing the full adapter.
- Decide between a supported WCF client/proxy and a narrowly scoped HTTP+XML client. Either must demonstrate explicit typed XML processing or a clear serialization/deserialization exercise, correct SOAP actions/fault handling, cancellation, bounded responses and secure parsing. Do not manually concatenate unescaped XML or parse tags with regex. Never change the ERP technology merely to simplify the client.

### 6.2 Validation and mapping

Proposed business rules:

- External ID is trimmed, normalized to uppercase invariant, validated against a documented restricted identifier format (ASCII letters, digits and hyphens; 1–50 characters). Enforce identical normalization in fixtures, gateway and unique storage behavior.
- Response external ID must match the requested canonical ID.
- Customer name is nonempty and at most 200 characters; product code is nonempty and at most 50 characters; reject invalid dates and missing values.
- Quantity is a positive integer; UnitPrice is nonnegative; total must equal the sum of quantities multiplied by prices using `decimal`, within the chosen SQL precision. Proposed demo amounts are expressed in one fixed fictional currency convention (document it as BRL if approved); no exchange rates.
- Proposed limit: 100 line items per order; maximum monetary scale of four decimal places, rejection rather than silent truncation of excess precision, overflow or inconsistent totals. Validate all fields before obtaining a write transaction.
- OrderDate and ImportedAt use documented UTC semantics and ISO 8601 API timestamps. Legacy date formats and timezone handling must be explicitly tested.
- Treat invalid or inconsistent upstream data as an integration failure; never persist a partially validated order.

### 6.3 REST API v1

Initial public route prefix remains `/api/orders`; do not add a versioned route prefix without discussion.

| Method and path | Success | Contract |
| --- | --- | --- |
| POST `/api/orders/import/{externalId}` | 201 Created on a new import; 200 OK if already imported | Returns full persisted order with items. Set `Location: /api/orders/{id}` on creation. |
| GET `/api/orders` | 200 OK | Return a bounded, deterministically ordered list of imported order summaries; proposed `page=1&pageSize=20`, maximum 100; include pagination metadata. |
| GET `/api/orders/{id}` | 200 OK | Return a persisted order and its items. |
| GET `/health` | 200 OK while API process is responsive | Lightweight liveness only, no SOAP/SQL call or assertion that dependencies are available. |

Example import/detail representation:

```json
{
  "id": 1,
  "externalId": "SO-1001",
  "customerName": "Example Retail Ltd",
  "orderDate": "2026-12-23T14:00:00Z",
  "totalAmount": 125.50,
  "importedAt": "2026-12-24T12:00:00Z",
  "items": [
    {
      "id": 1,
      "productCode": "PROD-01",
      "quantity": 2,
      "unitPrice": 62.75
    }
  ]
}
```

The list returns `items` (summary records excluding line items), `page`, `pageSize` and `totalCount` unless a simpler bounded alternative is agreed. Use stable ordering (ImportedAt DESC, Id DESC). Keep ordering, page-size limits and pagination semantics explicit.

Proposed error contract: ASP.NET Core Problem Details (`application/problem+json`) with stable machine-readable `code`, `status`, `title`, safe detail and correlation identifier. Do not return exception stack traces, SQL errors, ERP URLs or credentials.

| Situation | Status | Proposed code |
| --- | --- | --- |
| Invalid external ID, internal ID or pagination | 400 | `invalid_request` |
| Unknown legacy order | 404 | `legacy_order_not_found` |
| Unknown imported order ID | 404 | `order_not_found` |
| Malformed XML, inconsistent upstream order, unexpected SOAP fault | 502 | `legacy_response_invalid` or `legacy_fault` |
| ERP temporarily unreachable | 503 | `legacy_unavailable` |
| ERP deadline exceeded | 504 | `legacy_timeout` |
| Database temporarily inaccessible | 503 | `database_unavailable` |
| Request rate exceeded | 429 | `rate_limit_exceeded` |
| Unexpected internal failure | 500 | `internal_error` |

An already-imported external ID is not an error. Use 200 versus 201 to distinguish outcomes. A response body may be standardized further before implementation; update OpenAPI and UI together if changed.

### 6.4 Idempotency, concurrency and consistency

Proposed import behavior: **first valid committed import wins**. Repeated import returns the original persisted snapshot, without updating it or requiring ERP availability. Refreshing an order is outside scope.

1. Canonicalize and validate external ID.
2. Check for an existing persisted order. If found, return it as 200 OK.
3. Fetch SOAP response outside the database transaction; apply deadline and cancellation.
4. Securely deserialize, map and validate the complete response.
5. Start a SQL transaction. Insert the order and all item rows using the same connection and transaction.
6. Commit; return 201 only after successful commit.
7. Enforce database uniqueness on ExternalId. If a concurrent insert loses specifically because of that constraint, roll back, read the committed winning snapshot on a valid connection, and return 200. Do not swallow other constraint errors.
8. For any other write failure, roll back and report the classified error. Ensure cancellation or uncertain commit is safe to retry via the unique key.

No distributed transaction is needed: the ERP operation is read-only, and all database writes occur in one SQL transaction. Avoid holding a transaction open across SOAP I/O. Do not depend on an in-process lock for cross-instance uniqueness.

## 7. Relational data model

### 7.1 Proposed schema

**Orders**

| Column | SQL type | Constraints |
| --- | --- | --- |
| Id | BIGINT IDENTITY | Primary key |
| ExternalId | NVARCHAR(50) | NOT NULL, UNIQUE |
| CustomerName | NVARCHAR(200) | NOT NULL |
| OrderDate | DATETIME2(3) | NOT NULL; UTC |
| TotalAmount | DECIMAL(19,4) | NOT NULL, CHECK >= 0 |
| ImportedAt | DATETIME2(3) | NOT NULL; UTC consistently set on persistence |

**OrderItems**

| Column | SQL type | Constraints |
| --- | --- | --- |
| Id | BIGINT IDENTITY | Primary key |
| OrderId | BIGINT | NOT NULL, FK to Orders(Id) |
| ProductCode | NVARCHAR(50) | NOT NULL |
| Quantity | INT | NOT NULL, CHECK > 0 |
| UnitPrice | DECIMAL(19,4) | NOT NULL, CHECK >= 0 |

Relationship: Orders 1:N OrderItems. An imported order must have at least one item; enforce this in the use case and atomic persistence, not by falsely claiming a simple FK enforces the minimum. Use a unique index/constraint on Orders.ExternalId; apply consistent collation/normalization. Create a nonclustered index on OrderItems.OrderId and a justified index for list ordering (ImportedAt, Id). Validate indexes against actual queries; inspect execution plans before optimizing.

Do not assume a particular product-code uniqueness rule without a business requirement; duplicate codes on separate source lines are acceptable if valid. No delete operations in MVP; use default restrictive foreign-key deletion behavior.

### 7.2 ADO.NET standards

- Use Microsoft.Data.SqlClient, async connection opening and async command/reader operations where supported.
- Use parameterized commands with explicit compatible SQL types, lengths and decimal precision/scale; avoid string-built SQL and indiscriminate `AddWithValue`.
- Open connections for bounded operations, dispose resources deterministically, and avoid keeping transactions/connections alive unnecessarily.
- Use transactions for header + line-item persistence; retrieve generated keys safely (for example, `OUTPUT INSERTED.Id`).
- Handle duplicate external ID constraint violations by identifying the relevant constraint, not by treating every SQL exception as a duplicate.
- Integration tests must run against SQL Server, not SQLite or an in-memory substitute. Azure SQL compatibility must be tested separately before deployment.
- Define an initialization/provisioning method that is repeatable, version-tracked and never silently drops user data.

## 8. Local development

| Component | Preferred execution |
| --- | --- |
| LegacyERP | Windows host, IIS or IIS Express; .NET Framework 4.8 Developer Pack and compatible Visual Studio/MSBuild tooling |
| Gateway | Local .NET 10 SDK or Linux container |
| SQL Server | Supported SQL Server container via Docker Compose, local dev database |
| Web | Angular dev server, pinned supported Node.js/npm versions |
| Compose | SQL Server, gateway if useful, optional local supporting services only |

A Linux container cannot natively run Microsoft .NET Framework 4.8. Keep legacy hosting on Windows. If the gateway is containerized, validate access to the Windows ERP endpoint through a suitable host address and IIS binding/firewall configuration; do not assume container `localhost` reaches the host. Restrict local service exposure while permitting only necessary connections.

Setup documentation must cover prerequisites, SQL Server license/developer use, environment variables, schema initialization, ERP startup, gateway startup, frontend startup, fixture IDs, test commands and troubleshooting. Verify Docker image/platform compatibility and available memory on the owner's environment. Actual commands and ports are to be recorded after project creation and execution; do not represent speculative commands as verified.

Suggested configuration keys (names provisional): `ConnectionStrings__GatewayDb`, `LegacyErp__Endpoint`, `LegacyErp__TimeoutSeconds`, `LegacyErp__ApiKey` (if approved), `Cors__AllowedOrigins`. Frontend receives only public API base URL, not secrets. Supply placeholders in example configuration.

## 9. UI design and demonstration

Angular will initially use client-side rendering (CSR). Browser-side animations and interactive experiences remain in scope; server-side rendering (SSR) is outside the MVP requirements.

Build UI after the backend path is operational. Proposed screens: a single responsive integration workspace with import action, order list and detail view.

- Show a small example list of valid fictional IDs and an import form; prevent accidental repeated clicks while a request is pending, but rely on backend idempotency for correctness.
- Distinguish new imports from existing imports using HTTP status and messages.
- Handle loading, errors, empty lists, retry after failure, and cold-start waiting honestly.
- Provide an optional animated diagram showing ERP → gateway → SQL → REST response. Label it as an illustration unless actual server telemetry exists; never infer that components are online from an animation.
- If showing availability, use a bounded on-demand status check agreed after core MVP; distinguish API liveness from ERP/DB readiness. Do not create continuous polls that keep cloud resources awake.
- Optional XML/JSON views must be synthetic or sanitized, display text without unsafe HTML injection and never expose credentials.
- Discuss art direction after the backend. Respect keyboard navigation, contrast and reduced-motion settings. No login/admin panel in MVP.

## 10. Security and public demo guardrails

### 10.1 Baseline requirements

- Use fictional data exclusively. No employer/customer data, credentials, tokens or private connection strings in the repository, docs, fixtures, frontend bundles or logs.
- Use local secret management, environment variables and provider secret stores. Include only placeholder config. Scan prospective changes for secrets.
- Validate identifiers and payload sizes; use strict SOAP namespaces and expected types. Configure XML readers to prohibit DTDs, external entities and external resource resolution; bound XML document size and parsing work. Reject malformed or unexpected messages safely.
- Use parameterized SQL and a least-privilege runtime DB identity; separate schema provisioning rights from runtime access where practical.
- Do not expose local SQL Server to the public internet. Azure SQL access must be constrained to the feasible network/security model; require encrypted connections, certificate validation and narrow firewall rules. Validate Railway outbound addressing constraints before opening access. Do not enable broadly unrestricted access as an expedient workaround.
- Use HTTPS in public environments and normal certificate validation. Never disable TLS validation to make a deployment pass.
- Protect gateway-to-ERP calls independently of browser/API use. Choose a TLS-protected, server-to-server secret or an equivalent supported authentication/access control strategy in the PoC. Keep the secret server-side only.
- Restrict CORS to approved UI origins, but do not treat CORS as authentication. Log safe identifiers and correlation metadata instead of full upstream XML, tokens or infrastructure connection details.
- Define explicit connection/operation deadlines, cancellation propagation and maximum payload size; test abuse cases. Starting values (proposed): 10-second ERP deadline, 256 KiB XML cap, 50-character external identifier, 100 items; adjust based on measurements and cold-start tests.

### 10.2 Public anonymous MVP

Full user identity and authentication are outside scope. This does not authorize an unlimited public write endpoint. Before publishing:

- Restrict importable orders to the preapproved synthetic fixture ID set at the public boundary, with strict validation.
- Enforce reasonable import rate limits (proposed starting envelope: 10 imports/minute per client and a global ceiling; tune based on deployment and proxy semantics), bounded pagination and request limits. Account for trusted proxy/header handling; IP-only limiting is not a complete abuse defense.
- Verify an invalid or excessive request cannot repeatedly wake or overload the ERP/database; use safe, bounded behavior and operational monitoring.
- Restrict Swagger/public metadata exposure as appropriate; WSDL may be available for development/controlled validation but avoid unnecessary public admin surfaces.
- Treat deployment as blocked if provider networking, server-to-server protection, limits or budget safeguards cannot be verified.

## 11. Hosting plan (conditional, not provisioned)

| Component | Preferred provider | Validation needed |
| --- | --- | --- |
| Angular | GitHub Pages (intended static host) | Build output, base path, SPA refresh/deep links, HTTPS, API URL and CORS |
| Gateway | Railway with Serverless/app sleeping | .NET 10 build/image, cost limits, HTTPS, database networking, cold boot, no background activity keeping it awake |
| LegacyERP | Azure App Service Windows, Free F1 | Real .NET Framework 4.8 WCF `.svc` activation, WSDL, SOAP HTTP(S) transport, authentication, supported plan/region and quotas |
| Database | Azure SQL Database free tier | Subscription eligibility, SQL compatibility, firewall, encrypted connections, free-limit stop behavior and idle pause |
| CI/CD | GitHub Actions | Runner/toolchain support, protected secrets, explicit deployment approval |

All public hosting choices are conditional on technical feasibility, security, verified pricing and explicit owner approval. The local MVP takes precedence.

Cloud topology: public UI → HTTPS gateway → HTTPS legacy ERP; gateway → encrypted Azure SQL. No second ERP implementation.

### 11.1 Mandatory hosting proof of concept

Do not assume successful deployment merely because a provider supports Windows or .NET.

1. Confirm Windows F1 availability, subscription eligibility and current quotas without creating paid resources. Validate that the real Framework 4.8 WCF application can be deployed with its web configuration and SOAP binding, then retrieve WSDL and execute one synthetic SOAP request through HTTPS.
2. Confirm that a .NET 10 gateway deployment can reach the WCF endpoint with the approved service-to-service protection and can connect to Azure SQL using TLS and feasible access rules.
3. Test SQL schema and transactions against Azure SQL, confirm free-tier stop-at-limit setting and measure cold-start/retry behavior.
4. Confirm the actual cost exposure of all selected plans, configure enforceable spending/usage controls where available, and obtain owner authorization before creating or deploying resources.
5. Record verified region, plan, configuration, deployment commands and limitations in a short runbook; mark each item validated/blocked, never inferred.

Cloud limits change and vary by account. Free Azure App Service uses shared resources and CPU/bandwidth quotas; CPU quota is not equivalent to wall-clock uptime, but exceeding relevant quotas can interrupt service. Verify the account's actual daily/short CPU limits and reset behavior before relying on it. Railway sleeping can reduce usage but is not inherently a guarantee of zero spend; open connections, polling, background traffic, egress and the selected account plan matter. Azure SQL supports an eligible free tier with monthly limits (check actual offering); choose **auto-pause until next month when free limit is reached**, not paid overage, whenever available. Inaccessible database or suspended provider capacity must be handled as a legitimate demo failure mode.

Official references reviewed for planning on 2026-12-24 (recheck at provisioning):

- Azure App Service quotas: https://learn.microsoft.com/en-us/azure/app-service/web-sites-monitor
- Azure App Service cost planning: https://learn.microsoft.com/en-us/azure/app-service/overview-manage-costs
- Azure SQL free tier: https://learn.microsoft.com/en-us/azure/azure-sql/database/free-tier
- Azure SQL free tier FAQ: https://learn.microsoft.com/en-us/azure/azure-sql/database/free-tier-faq
- Railway Serverless: https://docs.railway.com/deployments/serverless
- Railway cost control: https://docs.railway.com/pricing/cost-control
- Railway free plan: https://docs.railway.com/pricing/free-plan

These documents inform the cost/availability assumptions; they do not establish account eligibility or prove WCF F1 compatibility for this application.

### 11.2 Fallbacks

- If public WCF hosting fails, preserve the same local Windows WCF application and use a Cloudflare Tunnel only after approving the access control, TLS, endpoint and cost model. Prefer a controlled demo window; the computer must be running and reachable. Do not open inbound router ports or publish IIS administration endpoints.
- If secure Azure SQL networking is not feasible from Railway, evaluate an approved alternative gateway host or keep the demo local. Never weaken DB security to achieve deployment.
- If a provider plan is unavailable, depleted or would incur cost, do not upgrade automatically. Preserve local documentation, smoke-test evidence and optionally a recorded demonstration. A production migration or a second implementation is not the fallback.

## 12. Testing and quality strategy

| Layer | Key tests |
| --- | --- |
| Unit (xUnit) | External ID normalization/validation, mapping, monetary validation, order-not-found behavior, import orchestration, error classification, existing-order short circuit |
| XML/SOAP contract | Actual WCF WSDL/success/typed fault from Windows; fixture-driven valid namespaces, malformed XML, oversized payload, disallowed DTD/external entities, mismatched ID and SOAP fault parsing |
| Infrastructure/SQL integration (xUnit) | Real SQL Server schema, write/read, parameters, item FK and checks, precise decimal round-trip, transactional rollback, repeated import, simultaneous imports across separate connections/services |
| API integration | 201 + Location, 200 existing, list pagination, detail, 400, 404, 502, 503, 504, safe 500, Problem Details, request cancellation where practical |
| Frontend | Import states, empty/error/retry states, rendering summary/detail, ability to navigate with keyboard and a responsive smoke test |
| End-to-end | Real local .NET Framework WCF → .NET 10 gateway → SQL Server → Angular demonstration |
| Cloud smoke (only after approval) | Real SOAP over HTTPS, API and UI, Azure SQL connectivity/schema, limits and secure config; cold start and dependency unavailable behavior |

Prefer deterministic tests and injectable ERP adapter/fakes for controlled error cases. Use actual server behavior where compatibility is the point. For SQL transaction rollback, force a real DB-side failure after header insertion in an isolated test; confirm neither header nor items survive. For concurrency, run competing imports from independent operation scopes using separate connections and assert exactly one header and an intact item set. Test a retry after an ambiguous outcome. Isolate and reset only disposable test databases; never run destructive tests on a shared or public database.

Capture commands, exit codes and relevant output. Report failures, skipped tests, platform limits and unverified results separately. Do not claim coverage, performance, build or deployment results without execution.

## 13. Acceptance criteria

| ID | Observable acceptance evidence |
| --- | --- |
| AC-01 | Actual .NET Framework 4.8 WCF service runs on Windows and responds to an observed SOAP request according to the WSDL. |
| AC-02 | Gateway imports a valid fixture and returns 201 JSON with all persisted items and a valid Location header. |
| AC-03 | Repeating an import returns 200 and the same persisted order ID/snapshot without duplicates or requiring ERP availability. |
| AC-04 | Concurrent identical imports produce one unique order and complete items; losing imports resolve to the existing snapshot. |
| AC-05 | List/detail read persisted orders correctly; unknown internal or ERP ID returns 404 with distinct error codes. |
| AC-06 | Malformed/unsafe XML or inconsistent upstream values produce safe 502; unreachable ERP produces 503; deadline produces 504; no invalid/partial data is written. |
| AC-07 | A failed item insert rolls back the order and all items; transaction behavior is demonstrated by real SQL Server tests. |
| AC-08 | SQL commands are parameterized, constraints and relevant indexes are present, and no credentials are committed. |
| AC-09 | Logs contain a useful correlation identifier and timing/status context without credentials or leaked internals. |
| AC-10 | Relevant automated test suites execute successfully; skips and environment constraints are documented honestly. |
| AC-11 | Setup from documented prerequisites is reproducible, including schema and fictional fixtures. |
| AC-12 | Angular demonstrates import, read, loading, success, existing, failure and empty states without direct ERP/DB access. |
| AC-13 | Documents identify trade-offs, debt, risks and verified vs. pending results. |
| AC-14 | If public deployment is approved, provider compatibility, safeguards, HTTPS and secure connectivity are validated in real smoke tests before claiming public availability. |

## 14. CI/CD and operational diagnostics

CI is separate from deployment. Implement appropriate GitHub Actions jobs once actual project/toolchain commands exist:

1. Modern gateway: supported Linux (or verified alternate runner), install .NET 10 SDK, restore/build Release and execute unit tests.
2. SQL integration: start a disposable SQL Server instance on a compatible runner, initialize scripts, wait for readiness, run integration tests and clean up.
3. Legacy ERP: compatible Windows runner with .NET Framework 4.8 targeting pack and appropriate MSBuild/web application build tooling; verify artifact generation. Run actual WCF smoke test only if runner supports hosting; otherwise retain explicit Windows local verification.
4. Angular: pin compatible Node.js, install via lockfile, build, test and run relevant lint/check commands.
5. Quality: formatting/lint where configured, secret hygiene, meaningful build/test artifacts and separate reporting of failures or skips.

No automatic deploy may be enabled before provider PoCs, cost/security checks and owner approval. Later deployment jobs should be manually triggered or gated by environment approvals; never disclose secrets in build artifacts.

Structured logging should include correlation ID, operation, canonical synthetic external ID when useful, phase, duration, result/failure category and whether retry is appropriate. Keep API liveness independent of expensive dependency checks. Document short diagnostic scenarios (e.g., SOAP timeout vs. SQL failure) and how to isolate the true cause; do not mislabel every upstream error as a timeout.

## 15. Execution schedule and gates

Target: demonstrable local MVP by Monday, 2026-12-28. These dates are proposed focus windows, not promises or assumptions about the owner's availability.

| Window | Focus and deliverable | Gate |
| --- | --- | --- |
| Dec 24 | Approve planning baseline, SOAP/REST contracts, domain rules and data model; identify Windows tooling; begin WCF PoC only after explicit implementation instruction. | Contract baseline agreed |
| Dec 25 | Complete WCF PoC, scaffold compatible solutions, SQL container and schema; prove a real order retrieval. | WCF + SQL independently usable |
| Dec 26 | Implement typed SOAP adapter, XML validation, mapping, ADO.NET transaction and import/list/detail endpoints. | Successful end-to-end backend path |
| Dec 27 | Add failure/concurrency tests and diagnostics; minimal Angular integration workspace. | Core acceptance evidence and UI smoke test |
| Dec 28 | Finish responsive UI, run regression, document setup/known limitations, rehearse an interview explanation. | Local demo ready |
| After core gate if time allows | CI runner checks, cloud PoCs and authorized deployment. | All cloud compatibility, security and budget gates satisfied |

The WCF PoC precedes full gateway implementation because toolchain/hosting compatibility is a critical risk. Cloud validation may be time-boxed separately when authorized; do not let it block the local MVP. If the deadline becomes unrealistic, cut optional animation/XML viewer/public deployment first. Do not cut atomic persistence, secure XML parsing, critical failure handling or verification. Replan openly rather than claiming completion prematurely.

## 16. Risks and alternatives

| Risk | Impact | Mitigation / alternative |
| --- | --- | --- |
| Windows WCF build/hosting or F1 compatibility failure | Legacy endpoint cannot be publicly hosted as planned | Test local Windows PoC first; separately validate F1; conditional local tunnel or local demo |
| Azure SQL free tier eligibility, pause or networking | Cloud import unavailable or unsafe connectivity | Verify in account; select stop-at-free-limit; use encrypted restrictive access; local SQL fallback |
| Railway idle/wake and quotas | Slow first request, cost or temporary downtime | Verify plan; avoid polling/open idle connections; bounded deadlines and honest UI states |
| SOAP namespaces/fault/client mismatch | Valid contract fails or malformed messages accepted | Freeze actual WSDL, choose client strategy by PoC, add contract/unsafe XML tests |
| Concurrent imports and uncertain commit | Duplicate/partial rows | Unique external key, transaction, precise duplicate handling, replay-safe return and real concurrency test |
| SQL Server platform/memory constraints | Local or CI tests cannot run | Verify supported container/hardware or an approved Windows SQL instance; don't substitute SQLite for SQL behavior |
| Public demo abuse | Excessive usage/data or budget exhaustion | Fixed fixture IDs, limits, backend-to-backend protection, narrow networking, stop at limits; hold deploy if not safe |
| Tight deadline / tool quota / personal availability | Incomplete features | Time-box, defer optional UI/cloud polish, retain testable backend; no claims about unverified results |

## 17. Out of scope

- Production ERP implementation, live/customer/company data, actual payment, accounting or inventory integration.
- Full user authentication, multi-tenancy, authorization administration or customer accounts.
- Order update/delete, bulk or scheduled imports, event streaming, queues, webhooks, reconciliation and incremental synchronization.
- Additional databases, EF Core, ORM substitution, microservices beyond the natural legacy/gateway boundary, distributed transactions and Kubernetes.
- Commercial SLA, production hardening/certification, high-volume performance guarantees and paid hosting.
- Rewriting the WCF ERP in another runtime or keeping two equivalent implementations.

## 18. Definition of done

The local MVP is done only when the owner has reviewable evidence that AC-01 through AC-13 are satisfied (or formally records an explicitly accepted exception, its impact and next step), including a real Windows WCF integration, a real SQL Server transaction/concurrency test, a functional Angular demonstration, secure handling of synthetic data and reproducible setup.

Cloud readiness is a separate milestone; AC-14 and authorized deployment are required to describe a public demo as deployed. A repository with green tests alone does not establish that cloud services or the full end-to-end path are available.

Every completed increment includes: accepted specification, focused implementation, tests appropriate to the task, observed verification output, documented limitations, and necessary documentation updates. Do not perform commit/push/merge/deploy actions without owner authorization.

## 19. Initial architecture decision register

| ADR | Decision | Status | Rationale |
| --- | --- | --- | --- |
| ADR-001 | Real .NET Framework 4.8 WCF ERP hosted on Windows | Approved direction | Demonstrate genuine legacy integration and compatibility constraints |
| ADR-002 | Modern .NET 10 ASP.NET Core gateway, layered code in one deployable service | Approved direction | Practice modern API architecture without distributed complexity |
| ADR-003 | ADO.NET / SQL Server; no EF Core | Approved direction | Exercise explicit commands, parameters, transactions, schema and optimization |
| ADR-004 | One monorepo; separate solutions if necessary | Approved direction | Shared documentation and CI, independent build toolchains |
| ADR-005 | First committed import wins; 201 created/200 existing | Proposed baseline | Straightforward idempotency and concurrency semantics |
| ADR-006 | WCF basicHttpBinding SOAP 1.1, actual WSDL; client strategy selected by PoC | Proposed contract | Compatibility and explicit XML learning, without premature transport decisions |
| ADR-007 | Normalized Orders/OrderItems; DB uniqueness and transactional write | Approved direction; details proposed | Enforce data integrity beyond process-level checks |
| ADR-008 | Angular UI after backend; minimal functionality and accessible polish | Approved direction | Focus deadline and portfolio value on working integration |
| ADR-009 | Public cloud topology with F1, Azure SQL free tier, Railway Serverless and static frontend | Conditional | Preserve real Framework 4.8 with minimal cost; provider PoC and approval required |
| ADR-010 | Local demo is the critical milestone; cloud optional | Approved direction | Avoid deadline dependency on free tier or provider compatibility |
| ADR-011 | Anonymous synthetic fixture demo with strict public limits; full auth excluded | Proposed baseline | Mitigate abuse without adding account management |
| ADR-012 | Specification-driven, incremental, verified agent-assisted development | Approved direction | Support learning and honest interview preparation |

Record accepted changes in this table or a numbered ADR under `docs/adr/`; keep status and rationale current.

## 20. Working method and immediate next steps

1. Owner reviews the proposed contract decisions, especially import idempotency, money/date semantics, pagination, status mappings, and SOAP client strategy.
2. Turn the first implementation increment into a narrow specification with acceptance criteria: **prove the real .NET Framework 4.8 WCF service on Windows**, including WSDL and one synthetic order round-trip.
3. Owner explicitly authorizes implementation and provides the repository/workspace location.
4. Codex inspects the actual repository, current tooling and any existing changes, then proposes or executes only the authorized increment.
5. Test, review and update documentation before proceeding. Discuss backend concepts with the owner; keep important choices explainable.
6. Continue the remaining increments in the schedule, with cloud validation gated by compatibility, security, spending limits and explicit authorization.

Use English for repository documentation, identifiers and technical artifacts; discuss decisions, guidance and progress with Pedro in Brazilian Portuguese unless he requests otherwise.
