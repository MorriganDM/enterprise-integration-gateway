# EIG-002 and EIG-003 consolidated implementation proposal

**Revision 2. All seven shared-contract decisions are approved. Implementation and verification are pending.** The [EIG-010 follow-up review](../reviews/EIG-010-follow-up-review.md) records interoperability evidence for the prior WCF snapshot. The restored wire contract must be verified before the adapter is implemented.

## Domain and shared representation

- `ExternalOrderId` is the canonical domain type. Trim, validate 1–50 ASCII characters from `[A-Za-z0-9-]`, then uppercase invariantly and compare ordinally. Invalid REST input fails before I/O. An upstream ID must already equal the requested canonical ID. Persistence accepts only the canonical value and stores it unchanged.
- Customer name and product code must contain non-whitespace content and fit 200 and 50 UTF-16 code units respectively. Preserve supplied values. Orders require 1–100 lines and positive integer quantities. Preserve source order as contiguous, one-based `LineNumber`; keep repeated product codes on distinct lines.
- Use C# `decimal` and SQL `DECIMAL(19,4)` for BRL. Validate nonnegative amounts up to `999999999999999.9999`, representable exactly at four decimal places. Trailing zeroes beyond four places can be removed without changing value. Reject nonzero excess precision, overflow and mismatched totals. Calculate the sum with checked arithmetic before opening the write transaction. Never round money to make it valid.
- Use `DateTimeOffset` with zero offset in Application/Domain and `DATETIME2(3)` in SQL. Require explicit UTC for the upstream date and reject nonzero sub-millisecond precision instead of silently changing a source timestamp. Write SQL parameters with scale 3 in UTC. SQL generates `ImportedAt` using `CONVERT(datetime2(3), SYSUTCDATETIME())` and returns the persisted value. Apply UTC explicitly on read; do not interpret SQL dates in the machine timezone. Serialize REST timestamps in ISO 8601 with `Z`.

## EIG-002 — Database

| Object | Approved definition |
| --- | --- |
| `Orders` | `Id BIGINT IDENTITY` clustered PK. `ExternalId NVARCHAR(50)` with column collation `Latin1_General_100_BIN2` and named `UQ_Orders_ExternalId`. `CustomerName NVARCHAR(200)`, `OrderDate DATETIME2(3)`, `TotalAmount DECIMAL(19,4) CHECK (TotalAmount >= 0)`, `ImportedAt DATETIME2(3)` with UTC default above. All are NOT NULL. |
| `OrderItems` | `Id BIGINT IDENTITY` clustered PK. `OrderId BIGINT` with restrictive FK to `Orders.Id`. `LineNumber TINYINT CHECK (LineNumber BETWEEN 1 AND 100)`, `ProductCode NVARCHAR(50)`, `Quantity INT CHECK (Quantity > 0)`, `UnitPrice DECIMAL(19,4) CHECK (UnitPrice >= 0)`. All are NOT NULL. Named unique constraint on `(OrderId, LineNumber)`. |
| Indexes and constraints | Unique constraints support external lookup and item retrieval ordered by `LineNumber`. Add `IX_Orders_ImportedAt_Id` for `(ImportedAt DESC, Id DESC)`; validate the query before adding INCLUDE columns. Add a canonical ID check using binary comparison and byte length so trailing spaces cannot bypass validation. Test lower case, empty, whitespace, non-ASCII and disallowed characters in SQL. Keep the minimum of one line and cross-row monetary sum in Application and in the write contract. |

Use `Microsoft.Data.SqlClient`, explicit parameter types, lengths, decimal precision/scale and date scale. Use a single local transaction for the header and all items, returning actual IDs and database timestamp through `OUTPUT INSERTED`. `Created` is available only after confirmed commit. Concurrency recovery applies only to the specific named external-ID uniqueness violation during the header insert, after rollback and reread on a fresh connection. All other integrity failures keep their own diagnostic category.

### Uncertain commit, cancellation and deadlines

- Before commit starts, pass the caller cancellation token through linked operation deadlines and use a short independent cleanup budget for rollback or connection disposal. Check cancellation immediately before initiating commit. Cleanup must not depend on an already canceled request token.
- Once commit is initiated, await it with a bounded database-operation token independent of caller disconnect. A lost acknowledgment or timeout is ambiguous. Dispose the original transaction/connection and, if the caller is still active and the deadline allows, perform one bounded read of the canonical ID using a fresh connection and committed visibility. If a complete snapshot exists, return `AlreadyExists`; its presence does not establish which attempt inserted it. An absent result or failed read leaves `CommitOutcomeUnknown`. No automatic blind write retry. If the caller disconnected, preserve cancellation and record a safe diagnostic; repeating the same POST checks the snapshot first, then may try to insert under the same unique key.
- Approved initial budgets: 5 seconds for SQL connect, 5 seconds per SQL command, 15 seconds total per repository operation and up to 2 seconds for best-effort cleanup. Reconciliation has at most 2 seconds within the remaining operation budget. Configure command timeout and cancellation separately. Use a separate 10-second SOAP deadline spanning headers and body. Distinguish client cancellation, SQL timeout/unavailability, uncertain commit and integrity failures. Revisit measured values before changing them.
- Approved HTTP policy: `503 database_unavailable` for transient SQL connectivity failure or exhausted SQL deadline, `503 database_commit_uncertain` for unresolved commit ambiguity with safe guidance to retry the same ID, `500 internal_error` for other unhandled persistence failures. A canceled caller may receive no response. `504 legacy_timeout` applies to the ERP deadline.

### Pagination and local provisioning

Parse page as a positive `int` and size as an `int` in 1–100. Compute `((long)page - 1) * pageSize` and use a `BIGINT` offset and `COUNT_BIG`. Return an empty page when the offset meets/exceeds the count. Use a short read-only `SERIALIZABLE` transaction for count and page at MVP scale, with the same filters and bounded deadline, and test for contention. The order is `ImportedAt DESC, Id DESC`. Consistency is per response. Concurrent inserts may shift results between separate page requests; document this offset-pagination trade-off.

The owner approved SQL Server 2022 Developer in Docker Compose as the preferred local environment. An authorized existing instance is a fallback. `sqlcmd` and `SqlLocalDB` exist. `MSSQLLocalDB` was listed but inspect failed at LocalDB registry access; the service-control query required privileges. No usable server was established. Docker commands were absent from PATH and Docker Desktop was absent at the standard install path. The owner reports 32 GB DDR5 and sufficient storage on the x64 host. Host virtualization/WSL compatibility, Docker licensing, the Linux engine and TLS readiness remain unverified. With approval, target a supported SQL Server 2022 Developer CU and pinned image digest for development/testing. Confirm Docker/Compose and applicable license, Linux x86-64 backend and resources before provision. Prefer loopback host mapping `127.0.0.1:14333:1433` if available; coordinate names and ports with the other worktrees. Verify a successful authenticated `SELECT 1`, use trusted TLS and keep credentials out of the repository. Separate provisioning and runtime identities. Integration tests use a uniquely named disposable database and drop only their own identified database under separate authorization for execution.

For the MVP, use numbered SQL scripts applied in order to a fresh database, with one documented provisioning entry point that refuses to initialize an existing nonempty database. Do not rerun applied scripts or build a general migration engine. Add newer numbered scripts as needed. Introduce a minimal version ledger only when persistent upgrades become a real requirement; hash enforcement and automatic drift reconciliation are deferred.

### EIG-002 acceptance

Against an actual approved SQL Server, prove schema bootstrap, named unique/FK/check constraints, consistent UTC and exact decimal round-trip for zero, 30.3750 and the upper bound, and rejection of excess precision/overflow. Use a test-only SQL trigger or equivalent database-side failure on the second otherwise valid line in a disposable database to demonstrate real rollback even though domain types reject invalid data before I/O. Synchronize two concurrent attempts after both initial reads miss and assert one complete winning snapshot, one Created and one AlreadyExists. Verify ordinal uniqueness, repeat product codes, list ordering with tied timestamps, page/count consistency, a non-ID constraint error, SQL deadline versus cancellation, and safe retry with a simulated lost commit acknowledgment followed by a real database lookup.

## EIG-003 — Gateway

Keep four projects in an independent `Gateway.sln`: Api composes Application and Infrastructure; Application depends on Domain; Infrastructure implements Application ports and uses Domain; Domain has no framework, SQL or SOAP dependencies. Keep one deployable API. Tests are separate projects. Implement the approved bounded HttpClient/XML adapter after confirming the final EIG-010 wire contract and receiving explicit implementation authorization.

| Route | Approved result |
| --- | --- |
| `POST /api/orders/import/{externalId}` | No body. 201 with `Location: /api/orders/{id}` and persisted detail for confirmed creation; 200 with the same persisted detail for an existing, concurrent or reconciled snapshot. |
| `GET /api/orders?page=1&pageSize=20` | 200 with `items` (summaries), `page`, `pageSize`, `totalCount` (64-bit). Maximum size 100. Invalid query is 400. A valid past-end page is 200 with empty `items`. |
| `GET /api/orders/{id}` | Bind the path segment as text, then parse invariantly as ASCII digits in the positive Int64 range. Malformed, overflowing or nonpositive ID is 400; valid absent ID is 404. Do not apply `{id:long}`, which would bypass the 400 validation for malformed IDs. |
| `GET /health` | Process liveness only, independent of database and ERP. |

Use separate REST DTOs. Return item arrays in ascending persisted `LineNumber`; keep the existing public item shape and make the ordering explicit in OpenAPI. Corrected SO-1001 example is below. IDs and importedAt are illustrative.

```json
{
  "id": 1,
  "externalId": "SO-1001",
  "customerName": "Example Retail Ltd",
  "orderDate": "2026-12-23T14:00:00Z",
  "totalAmount": 125.50,
  "importedAt": "2026-12-24T12:00:00Z",
  "items": [
    { "id": 1, "productCode": "PROD-01", "quantity": 2, "unitPrice": 30.25 },
    { "id": 2, "productCode": "PROD-02", "quantity": 1, "unitPrice": 65.00 }
  ]
}
```

For import: canonicalize, read existing, call ERP outside any SQL transaction if absent, validate the entire typed payload, then store if absent. Never update the first committed snapshot. Use Problem Details with stable `code` and `correlationId`. In addition to the database cases above, map 400 `invalid_request`, 404 `legacy_order_not_found` or `order_not_found`, 502 `legacy_response_invalid` or `legacy_fault`, 503 `legacy_unavailable` and 504 `legacy_timeout`. Reserve 429 for approved rate-limit configuration. Log a correlation identifier, phase, duration and safe failure category. Keep raw XML, SQL diagnostics and credentials out of public responses and logs.

### Approved C# boundary — signatures, not application code

Agent 03 is the single implementation owner of Domain and Application contracts. The coordinator reviews changes with Database and obtains owner approval. No parallel copies of shared types.

```csharp
public interface IOrderRepository
{
    Task<OrderSnapshot?> FindByExternalIdAsync(ExternalOrderId id, CancellationToken cancellationToken);
    Task<OrderSnapshot?> GetByIdAsync(long id, CancellationToken cancellationToken);
    Task<OrderPage> ListAsync(OrderListQuery query, CancellationToken cancellationToken);
    Task<StoreOrderResult> StoreIfAbsentAsync(ValidatedOrder order, CancellationToken cancellationToken);
}

public interface ILegacyOrderReader
{
    Task<UpstreamOrder?> GetByExternalIdAsync(ExternalOrderId id, CancellationToken cancellationToken);
}
```

Domain owns `ExternalOrderId`, `ValidatedOrder` and validated item types, including line order. Application owns `UpstreamOrder` (typed source values before business validation), `OrderSnapshot` (including persistent IDs and ImportedAt, with ordered item snapshots), `OrderListQuery` (page and size), `OrderPage` (summaries and long total count) and `StoreOrderResult` (`Created` or `AlreadyExists`, each with a complete snapshot). Repository lookup null means absent. ERP null means an exact typed not-found for the requested ID. Boundary exceptions carry stable categories for ERP invalid/fault/unavailable/timeout and persistence unavailable/commit-unknown/integrity/unexpected. Cancellation propagates as cancellation. SQL and WCF exception types remain within Infrastructure.

### EIG-003 acceptance

Prove canonicalization and early validation, decimal and UTC behavior, response identity check, 201 with Location, existing or recovered 200 without mutation, 400 for malformed/overflow IDs, distinct 404 errors, stable pagination and liveness independence. Exercise cancellation and timeouts by layer, safe Problem Details and no stack/payload disclosure. Use captured envelopes and a real WCF call for success and typed fault, with defensive tests for malformed/unsafe/oversized XML and unexpected fields/faults. Under EIG-004 verify real Windows WCF + .NET 10 Gateway + SQL Server, including concurrent imports and safe replay.

## Approved ownership and future PR sequence

| Owner | Exclusive paths after authorization |
| --- | --- |
| Agent 01 | Existing `src/LegacyERP/**` and `tests/ContractTests/LegacyWcf/**`. Handoff raw captures to the coordinator. |
| Agent 02 | `database/**`, `src/Gateway.Infrastructure/Persistence/**`, `tests/IntegrationTests/Database/**`. Optional Compose files and env template stay under `database/local/**`. |
| Agent 03 | `Gateway.sln`, `src/Gateway.Api/**`, `src/Gateway.Application/**`, `src/Gateway.Domain/**`, `src/Gateway.Infrastructure/Gateway.Infrastructure.csproj`, `src/Gateway.Infrastructure/LegacySoap/**`, `tests/UnitTests/Gateway/**`, `tests/IntegrationTests/Gateway/**`. |
| Coordinator | Central planning files, `docs/specifications/**`, `docs/reviews/**`, `docs/contracts/legacy-orders/v1/**` and approved integration-only changes explicitly assigned for EIG-004. |

Agent 02 requests shared manifest/package or solution edits from Agent 03; Agent 03 adds approved SqlClient packaging to the infrastructure manifest in the common baseline. Register persistence in API composition only after the implementation is present, or stage it in the coordinator-reviewed integration change.

Share this document revision and current base SHA out-of-band until authorized publication. With explicit approval, publish only the selected documentation diff through a documentation PR. Preserve local edits and diagrams; never copy the dirty coordinator tree wholesale. Review and integrate EIG-010 through a scoped PR after handoff and owner acceptance. Then Agent 03 authors a minimal common contract/project baseline, reviewed by Database and coordinator, and integrated by the coordinator through a protected-main PR after approval. Both development agents update to that same SHA before implementation. Fast-forward only clean, nondiverged worktrees; coordinate explicitly for active or diverged branches, preserving their work. Later integrate Database and Gateway through separate PRs in buildable order, with required checks and explicit owner authorization. Run EIG-004 against the actual combined stack before declaring backend completion.

## Approval record

The owner approved all seven decisions below. REST and pagination are grouped in one row so the table matches the approval. The SQL Server 2022 Developer Compose preference, WCF metadata policy and centralized Git workflow remain approved.

| Approved decision | Scope |
| --- | --- |
| Persistence identity and item order | Use the approved schema and deterministic ordering: canonical ASCII ExternalId stored unchanged under binary collation with named uniqueness; one-based LineNumber in storage, with items returned in that order and the existing REST shape preserved. |
| UTC and money | Use UTC DateTimeOffset and SQL DATETIME2(3). Reject nonzero sub-millisecond source precision, generate and return ImportedAt at the database, and persist exact BRL DECIMAL(19,4) without rounding. |
| Shared ownership and ports | Agent 03 owns the four-project Domain/Application contracts, including IOrderRepository and ILegacyOrderReader. Agent 02 implements ADO.NET against the same approved baseline. Use the listed path boundaries and keep the shared baseline limited to buildable project/interfaces/types. |
| Atomicity and retry | First confirmed commit wins. Return 201 only for confirmed creation; 200 with persisted snapshot for repeat, concurrent loser or successful reconciliation. Attempt one bounded reread on unknown commit when possible, otherwise 503 database_commit_uncertain; never blindly retry a write. |
| REST and errors | Use the existing four routes. Invalid detail ID returns 400; valid absent ID returns 404. Keep the approved Problem Details codes and correlation ID, including database_commit_uncertain; enable 429 only with separately approved rate-limit settings. Page 1, size 20, maximum 100, Int64 offset/count and ImportedAt DESC/Id DESC. Use a short bounded SERIALIZABLE read for count/page consistency within one response, with no cross-request snapshot guarantee. |
| Adapter and deadlines | Use bounded HttpClient/XML based on the live BCL interoperability evidence, contingent on confirmation of the final wire contract. Use the approved starting budgets: SOAP 10 s; SQL connection and each command 5 s, repository operation 15 s, cleanup up to 2 s and reconciliation up to 2 s within remaining budget. Keep caller cancellation distinct from downstream timeout. |
| Local schema bootstrap | Apply versioned SQL scripts for new empty bases, without a migration ledger for the MVP. Treat engine installation, image pinning, TLS trust and instance provisioning as separately authorized environment actions. |

Legacy correction, Database readiness and desk preparation of the documentation PR can run concurrently after their respective delegations. Paper review of project signatures can also proceed while the EIG-010 rerun and host readiness are pending. The scoped shared code baseline requires separate authorization, EIG-010 acceptance and approved contracts. Once available, Gateway domain/application/API and SOAP work require no running local SQL Server; their tests may use doubles for repository behavior. Database real-SQL validation and EIG-004 integration do require the approved provisioned environment. Gateway work that does not require real SQL can start independently after its gates and explicit delegation are satisfied.

## Conditional implementation prompts

**Database (Agent 02).** After EIG-010 acceptance, confirmation of the approved SQL environment, common baseline publication and explicit task authorization, verify `eig-database` / `feat/database` and its agreed SHA. Work only in the three Agent 02 path prefixes above. Implement the versioned schema, lean local provisioning and async SqlClient repository against the approved Application interface. Use exact decimal and UTC mappings, preserve LineNumber, and apply the approved transaction, ambiguity and deadline policy. Run the EIG-002 checks against the approved disposable SQL Server database. Deliver diff, commands, observed evidence and blockers. Request manifest/interface changes through Agent 03 and the coordinator. Installation and Git integration require separate authorization.

**Gateway (Agent 03).** After EIG-010 acceptance and explicit authorization for the shared baseline, verify `eig-gateway` / `feat/gateway` and the agreed SHA. As the shared contract owner, submit the minimal project/contract baseline first for separate review. Once the baseline is integrated and implementation authorized, use only the Agent 03 paths above. Implement four-project API, validated domain, orchestration, agreed Problem Details, ordering/pagination and the approved SOAP adapter against the frozen WSDL/envelopes. Coordinate SQL registration with Agent 02. Run Gateway tests, including real WCF exchanges where available, and report results, diff and limitations. Preserve the sequence and commit semantics of the agreed repository port. Installation and Git integration require separate authorization.

References: [ASP.NET Core route constraints](https://learn.microsoft.com/en-us/aspnet/core/fundamentals/routing?view=aspnetcore-10.0), [SQL Server container requirements](https://learn.microsoft.com/en-us/sql/linux/install-upgrade/quickstart-install-docker?view=sql-server-linux-ver17), [SqlClient command timeout](https://learn.microsoft.com/en-us/dotnet/api/microsoft.data.sqlclient.sqlcommand.commandtimeout).
