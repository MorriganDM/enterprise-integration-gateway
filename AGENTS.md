# AGENTS.md — Enterprise Integration Gateway

## 1. Project context and mission

Enterprise Integration Gateway (EIG) is an original portfolio and learning project, intended to demonstrate real enterprise integration between a fictional legacy ERP and a modern application. It is aligned with the C#/.NET competencies in the CI&T opportunity described in the project brief.

The goal is an explainable, verified implementation: real .NET Framework 4.8 WCF SOAP service, modern .NET 10 ASP.NET Core gateway, secure XML transformation, ADO.NET/SQL Server persistence and a small Angular demonstration UI. All data is fictional. The local demonstrable MVP is more important than cloud deployment.

**Read `PROJECT_PLAN.md` in full before planning or editing code.** It defines scope, architectural boundaries, proposed contracts, acceptance criteria, risks and decisions. Read relevant ADRs, contracts, README, and nested agent instructions when present. If documentation conflicts with an explicit owner instruction or the implementation, surface the discrepancy; do not silently resolve it by changing scope or claiming an unverified plan is implemented.

## 2. Absolute boundaries and permissions

- Do not begin implementing merely because documentation exists. Work only on the explicitly authorized task/increment.
- Never commit, push, merge, deploy, publish, create cloud resources, initiate paid services, upgrade plans, or incur costs without the owner's explicit authorization for that action.
- Never alter approved architectural direction, stack, public contracts, business rules, security posture or deadline silently. Propose the change, explain why and its impact, and obtain approval before expanding or changing scope.
- Never overwrite/discard unrelated modifications or reset the owner's work. Inspect Git status first; stop and ask if an unexpected change conflicts with the task.
- No use of real employer, customer, hospital or other personal/business data. Do not copy code/assets from proprietary systems.
- Do not invent test outcomes, commands run, coverage, performance figures, feature completion, cloud availability or compatibility.

## 3. Technical decisions to preserve

| Area | Rule |
| --- | --- |
| LegacyERP | Actual C# .NET Framework 4.8 with WCF, `.svc`, `Web.config`, SOAP/WSDL, Windows IIS/IIS Express. Do not substitute .NET modern, CoreWCF, or a mock implementation for the real component. |
| Gateway | C# .NET 10, ASP.NET Core Web API, dependency injection, asynchronous I/O and structured logging. |
| Domain and architecture | One deployable gateway with proportionate Api/Application/Domain/Infrastructure separation. Domain has no external technology dependencies. |
| Integration | Explicit adapter boundary for SOAP transport/XML mapping. Use the actual approved WSDL/actions/namespaces; handle SOAP faults and bounded/cancelable I/O. |
| Data | SQL Server + Microsoft.Data.SqlClient via direct ADO.NET. No Entity Framework Core or alternate ORM. |
| Persistence | Parameterized SQL, explicit data types/precision, transaction covering the order header and all items, unique ExternalId and precise concurrent-duplicate recovery. |
| Frontend | Angular + TypeScript + CSS/SCSS with client-side rendering, consuming only the REST API. Browser-side animations and interactions are allowed; SSR is outside the MVP requirements. Implement after the core flow; do not unilaterally redesign or expand scope. |
| Tests | xUnit for gateway; actual SQL Server for relational integration; actual Windows WCF for framework/contract proof. |
| Repo | Monorepo, appropriate independent solutions/OS-specific build paths as necessary. |

Do not attempt to host Microsoft .NET Framework 4.8 natively inside a Linux container. Docker Compose is for compatible components. Distinguish a local Windows service from an isolated/mock contract test and from a verified cloud deployment.

Use simple, justified Adapter and Repository boundaries; prefer clear C# and SQL to speculative abstractions. Do not add CQRS, queues, microservices, authentication subsystems, event sourcing or generic frameworks without discussion.

## 4. Specification-driven workflow

For each task:

1. Read the project plan and relevant repository instructions. Confirm the authorized increment, dependencies and current acceptance criteria.
2. Inspect actual code, project manifests, toolchain, configuration templates, Git state and relevant tests before suggesting modifications. Do not assume paths or technologies from outdated descriptions.
3. Define the small, testable scope, expected behavior, affected contracts and validation plan. If a project-plan decision is marked **proposed**, confirm it with the owner before relying on it for an implementation affecting that contract.
4. Implement incrementally. Preserve appropriate responsibility boundaries and existing public behavior. Avoid unrelated refactors and excessive dependencies.
5. Add or update tests alongside behavior, including relevant failures. Run targeted tests and appropriate regression/build checks.
6. Inspect the diff for unintended changes, secrets and contract drift. Record exact commands executed, results and limits.
7. Update relevant specifications, documentation, examples, schema scripts, tests, runbooks and ADRs. Keep the broader plan current but never downgrade acceptance criteria to hide failures.
8. Report what changed, why, verification evidence, pending requirements and the next smallest step. Do not proceed into the next milestone without authorization.

When blocked by a required toolchain, provider limit, network access, secret or unresolved decision, report the blocker and offer a safe alternative. Do not fabricate success or use architectural substitutions to hide it.

## 5. Contracts and data integrity

Treat reviewed contracts in `PROJECT_PLAN.md` and `docs/contracts/` as stable. Before changing them, assess effects on ERP, adapter, API, database, UI and tests. Update OpenAPI, examples, tests, and consumers together after approval.

- Preserve the MVP endpoints: POST `/api/orders/import/{externalId}`, GET `/api/orders`, GET `/api/orders/{id}`, GET `/health`.
- The approved import behavior is idempotent: first committed import wins, new import 201, existing import 200, original snapshot remains unchanged. Confirm implementation authorization before editing; enforce uniqueness in the database rather than relying on process-local state.
- Validate and canonicalize external identifiers consistently. Verify upstream ID matches the request; reject invalid XML, invalid order/items and inconsistent money values before beginning the write transaction.
- Do not keep a SQL transaction open during SOAP network calls. Begin a local transaction only for persistence, use the same connection/transaction for header/items, commit before reporting creation, and rollback on failure.
- Detect the specific unique-external-ID conflict, read the actual committed winner, and do not misclassify unrelated SQL failures as duplicates.
- Use decimal values for money; do not use binary floating point for relational monetary calculations. Use agreed precision, validation and timestamp semantics. Keep API errors stable and safe.
- SQL schema changes must be versioned. Do not silently rewrite applied migrations, drop persistent data or reset schemas outside a disposable, explicitly identified test environment.
- Liveness must not be presented as proof of ERP or database readiness. Preserve lightweight `/health` unless a separate, bounded readiness design is approved.

## 6. Security and cost controls

- Treat every external SOAP/XML response and request as untrusted. Prohibit DTD and external entity resolution, bound document/response size and complexity, use expected types/namespaces, and never concatenate unescaped user input into XML.
- Use parameterized SQL commands, explicit value types/lengths and appropriate least-privilege identities. Never expose SQL Server to the public internet or disable certificate verification.
- Keep credentials, connection strings, provider tokens, service keys and production configuration outside source control and frontend bundles. Use local secret management, environment variables and provider secret stores; only placeholders in example files.
- Use HTTPS publicly; protect gateway-to-ERP communication separately with an approved, server-side credential/access mechanism. Never expose its secret in JavaScript, logs or API responses.
- Public demo is anonymous only because it uses bounded fictional fixtures. Before deployment, verify fixed importable ID allowlist, request/rate/payload ceilings, narrow CORS origins, trusted proxy handling and database access controls. CORS is not authentication.
- Avoid logs that leak tokens, raw private data, connection strings or stack traces to users. Correlate requests and capture useful timings/failure categories.
- Deploy only after explicit approval, proof of compatibility, cost checks and secure connectivity. Free-tier availability and provider behavior are not guaranteed. Where Azure SQL free tier offers a stop-at-limit setting, select auto-pause until next month; never allow paid overage without approval.
- Validate Railway plan, spending controls and sleeping behavior. Avoid background polling/open idle connections that unnecessarily consume cloud resources. Do not upgrade a provider, activate paid features or use paid alternatives without authorization.
- Treat any unverified cloud networking/security limitation as a deployment blocker. Cloudflare Tunnel is a conditional fallback for the original Windows ERP, not permission to expose unrelated local services.

## 7. Testing and verification expectations

Write tests appropriate to the behavior and keep existing tests passing whenever possible.

- Unit: rules, DTO mapping, validation, orchestration, fault/error mapping and idempotent existing-order handling.
- SOAP contract: verify actual WCF service and WSDL on Windows; use deterministic fault/XML fixtures for malformed messages, namespace mismatch, DTD/XXE rejection, not-found, timeout and unavailability.
- SQL Server integration: actual schema and SQL, read/write, precision, constraints, item rollback after header insert and competing imports from separate operation scopes/connections.
- API: status codes, Location on creation, Problem Details, list/detail/pagination, safe failure responses and request cancellation as appropriate.
- UI: interaction states, empty/error/retry, responsive behavior, accessible rule compliance and browser smoke tests.
- Full flow: only claim end-to-end success when actual Framework WCF + modern Gateway + SQL Server and relevant UI are exercised.
- Public demo: only claim deployment or public availability when authorized cloud smoke tests prove it.

Mocks are useful for unit tests but are not evidence of framework or SQL Server compatibility. Never replace SQL Server-specific integration tests with SQLite merely to obtain passing tests. Do not skip, weaken, delete or change a failing test just to obtain a green result unless the test is demonstrably incorrect and the correction is explained.

Document observed output; distinguish executed pass/fail, skipped, not run, environment-blocked and not applicable. If test execution is impossible, say exactly why and provide the next verification command once known.

## 8. Build and test commands

**Status at planning baseline (2026-12-24): no repository or implementation was inspected or initialized, so no project-specific commands have been executed or verified.** Do not claim otherwise.

Discover the actual files and installed tooling when implementation begins. Record exact working directories, prerequisites, solution names, versions and validated commands in this section or link to the authoritative README commands when verified.

| Area | Planned verification | Status |
| --- | --- | --- |
| LegacyERP | Windows MSBuild using .NET Framework 4.8 targeting pack plus compatible web application tooling; host on Windows IIS Express, retrieve WSDL, run the PowerShell SOAP suite and execute the live .NET 10 interoperability client | Pending PoC |
| Gateway | .NET 10 SDK restore, Release build, xUnit unit and integration project execution | Pending project setup |
| SQL Server | Docker Compose or approved compatible local instance; readiness and versioned schema setup; isolated SQL integration tests | Pending |
| Angular | Pinned Node.js/npm, lockfile install, production build and test command from package.json | Pending |
| GitHub Actions | Independent Windows legacy build, modern gateway build/test, SQL integration and Angular checks | Pending |
| Authorized cloud deploy | Verified provider-specific deployment procedure and smoke tests | Pending approval and PoC |

Do not run destructive commands, migrations against non-test data, or provider deployments merely as part of a test. Validate all actual commands rather than inventing expected outputs.

## 9. Documentation and communication

- Repository documentation and code-facing artifacts are in English. Speak with the owner in Brazilian Portuguese, unless asked otherwise.
- Prefer clear incremental explanations and concrete trade-offs. The owner should be able to explain why .NET Framework runs on Windows, SOAP/WSDL and XML handling, adapter/repository roles, ADO.NET parameters and transactions, idempotency, and failure classification.
- When the owner is practicing a concept, offer hints and small exercises first; provide implementation assistance when explicitly authorized. For Codex implementation tasks, keep changes and reports concrete and reviewable.
- Keep PROJECT_PLAN.md, README.md, API/legacy contracts, ADRs, database scripts and AGENTS.md (where appropriate) aligned with approved decisions and observed state. Label hypothetical, planned, proposed, verified and blocked items accurately.
- A short final task report should state: (1) objective and changed files, (2) behavior/design decisions, (3) exact verification commands and outcomes, (4) unresolved risks or deviations, (5) suggested next increment.
- Never invent professional results, production usage, CI/CD success or employer association. This is a synthetic portfolio project aligned with learning goals.

## 10. Release gates

Local demonstrable MVP requires satisfaction of the plan's local acceptance criteria, real legacy integration, transactional SQL Server persistence, idempotency/concurrency evidence, safe failure handling, workable UI and reproducible docs. Public deployment is a separate gated milestone and cannot be reported as complete without actual verification.

Respect the target date without sacrificing integrity. If time runs short, defer optional visualization, UI polish, deployment or other noncritical tasks first. Raise a scope/replanning decision instead of silently reducing core correctness or safety.

The first implementation increment is the Windows .NET Framework 4.8 WCF proof of concept. The approved [EIG-010 technical specification](docs/specifications/EIG-010-windows-wcf-poc.md) defines its contract, file boundaries and verification gates. Start scaffolding and verification only after explicit implementation authorization.

## 11. Multi-agent implementation workflow

The repository root is the Coordinator's integration workspace. The Coordinator maintains the central task and status records (`TASKS.md` and `STATUS.md`), routes proposed changes to shared contracts and architecture through owner review, and verifies cross-component effects. See the [multi-agent governance and first publication plan](docs/workflows/multi-agent-governance.md) for the publication procedure and diagrams.

### 11.1 Versioning and integration

- The Coordinator is the sole agent responsible for independent implementation review, selecting and staging approved files, organizing and creating commits, publishing remote branches, creating and tracking pull requests, verifying CI checks against the reviewed head, merging and synchronizing worktrees.
- The owner retains final authority and may perform these operations personally. Among agents, the Coordinator performs commit, push and merge actions only with explicit authorization for each action. Commit and push authorization does not imply merge authorization. PR operations, protected-branch integration and synchronization follow the owner's explicit authorization and applicable repository protections. Deployment remains a separately authorized action.
- The Coordinator must not modify files, stage changes or commit in a worktree in active use by an agent. Defer synchronization until handoff. After release, verify the branch, base, index, reviewed files and exclusions before any authorized operation. Preserve unrelated changes and never force-remove an agent's worktree.

### 11.2 Executor responsibilities

| Responsible role | Assigned branch | Task-specific ownership boundary |
| --- | --- | --- |
| Agent 01 — Legacy ERP | `feat/legacy-wcf` | .NET Framework 4.8, WCF/SOAP, ERP fixtures and assigned contract smoke tests under the authorized LegacyERP and test paths. |
| Agent 02 — Database | `feat/database` | SQL Server, versioned SQL scripts, ADO.NET persistence and assigned SQL integration tests under the authorized database, persistence and test paths. |
| Agent 03 — Gateway | `feat/gateway` | ASP.NET Core API, Domain, Application, the assigned SOAP adapter paths and corresponding gateway tests. |

- Executors implement only within task boundaries, run authorized local checks, update pertinent technical documentation and deliver a changed-file list, reproducible evidence, blockers, divergences and shared-contract impacts. They may inspect Git state and diffs read-only. Staging, commits, publication, PR operations, merges and branch synchronization remain with the Coordinator among agents.
- One active implementation task has one responsible agent, one dedicated branch and one isolated worktree. Before editing, check the directory, `git rev-parse --show-toplevel`, `git branch --show-current` and `git status --short` against the assignment. Report conflicting changes before editing, and confirm when the worktree is no longer in use and ready for handoff.
- Respect task file ownership. Route changes to shared WSDL, REST and SQL contracts, architecture, solution files and overlapping paths through the Coordinator. Coordinate shared local ports, database and container names, and cleanup ownership before using them.

### 11.3 Formal delegation

A prompt sent directly by the owner to the responsible agent with explicit authorization to execute its stated scope constitutes formal delegation. The agent proceeds without requesting the same authorization again. Use an unambiguous authorization sentence in future delegated prompts, such as “As project owner, I explicitly authorize you to execute [task ID and scope] now in [worktree and branch].” A draft prompt prepared for owner review does not authorize work.

Before work begins, record the task, dependencies, exact file boundaries, shared contract revision and expected evidence. Preserve each task's restrictions. A read-only assessment or documentation delegation authorizes only that scope. Create branches and worktrees only with explicit owner approval and an existing base commit. Start parallel implementation only after applicable dependencies and shared contracts are ready. The Windows WCF PoC remains the first implementation increment.
