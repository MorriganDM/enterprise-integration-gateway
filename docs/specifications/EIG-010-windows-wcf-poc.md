# EIG-010 — Windows WCF proof of concept

**Revision 1. Owner-approved technical specification. The initial implementation was exercised; final corrections, rerun and owner acceptance remain pending.**

EIG-001 records completed worktree preparation. EIG-010 is the Windows WCF PoC, formerly labeled EIG-001 in the documentation at commit `47f6ffd`. Codex in the integration workspace is the designated integration coordinator. Agent 01 — Legacy ERP owns implementation in `eig-legacy-wcf` on `feat/legacy-wcf`.

## Scope and file ownership

| Path relative to the Legacy worktree | Authorized implementation scope after the owner starts EIG-010 |
| --- | --- |
| `src/LegacyERP/**` | Independent C# web application targeting .NET Framework 4.8, genuine WCF, `LegacyERP.csproj`, `LegacyOrderService.svc`, `Web.config`, typed contracts and in-memory fixtures. A Windows solution may reside in this directory if needed. |
| `tests/ContractTests/LegacyWcf/**` | PowerShell smoke suite, synthetic envelopes and expectations, and an English reproduction runbook. |
| `tests/ContractTests/LegacyWcf/InteropClient/**` | Minimal, independent console project `InteropClient.csproj` targeting `net10.0`, using BCL HTTP/XML for this test. Its project and any SDK version selector belong in this directory. |

The coordinator reviews the observed metadata and owns publication under `docs/contracts/legacy-orders/v1/`, as well as central documentation and shared contracts. Keep local captures, binaries and machine settings out of the patch. EIG-010 covers local service and contract verification. Gateway, Database, UI, CI and public hosting work remain in their respective tasks.

## Approved wire contract

Use Windows IIS Express as the primary host. Use local loopback HTTP on port 5081 if available. If occupied, coordinate a different loopback port and document it. Verify the active listener and effective binding before sending requests. Use the built-in WCF `basicHttpBinding` text encoder, SOAP 1.1, UTF-8 and `text/xml`. Publish WSDL over HTTP GET at `LegacyOrderService.svc?wsdl`. Set error behavior so application exception details remain private and IIS preserves the declared SOAP fault body.

Let **N** be `urn:eig:legacy:orders:v1`. Pin names, namespaces and serialization order explicitly. All application elements below are in **N**. Prefix choice has no significance.

| Part | Approved shape |
| --- | --- |
| Identity | Service `LegacyOrderService`, contract `ILegacyOrderService`, operation `GetOrderByExternalId`. |
| Request | SOAP 1.1 Body containing `GetOrderByExternalId` with one required, non-null `ExternalId` of type `xs:string`. Send `SOAPAction: "urn:eig:legacy:orders:v1/GetOrderByExternalId"`. |
| Success | HTTP 200 and `GetOrderByExternalIdResponse` containing exactly one `Order`. Required members in order are `ExternalId` and `CustomerName` (`xs:string`), `OrderDate` (`xs:dateTime`, UTC), `TotalAmount` (`xs:decimal`) and `Items`. |
| Items | `Items` holds 1–100 `OrderItem` elements in fixture order. Required members in order are `ProductCode` (`xs:string`), `Quantity` (`xs:int`, positive) and `UnitPrice` (`xs:decimal`, nonnegative). Enforce required values and cardinality even where generated schema allows looser values. |
| Valid unknown ID | Declare a typed `OrderNotFoundFault` through WCF `FaultContract` and return HTTP 500 with a SOAP 1.1 `Fault`. Its `detail` contains `{urn:eig:legacy:orders:v1}OrderNotFound` with the canonical `ExternalId`. The declared fault action in metadata is `urn:eig:legacy:orders:v1/GetOrderByExternalId/OrderNotFound`. Identify the fault by detail QName and typed fields. |
| Invalid input | Reject missing, null, blank or invalid IDs and malformed or unsafe XML without returning an order, a typed not-found detail or internal exception content. Record actual HTTP and SOAP behavior for rejections made by IIS or WCF before dispatch. |

Trim the identifier, check that it contains 1–50 ASCII characters from `[A-Za-z0-9-]`, then uppercase invariantly. Return the canonical ID. Order dates are fixed UTC instants. Amounts use exact decimal arithmetic compatible with `DECIMAL(19,4)`. BRL is the fixed currency convention and adds no field to the wire contract. The total equals the sum of quantity times unit price. Each fixture has 1–100 items.

| ID | Fictional customer | OrderDate | Items in order (code, quantity, price) | Total |
| --- | --- | --- | --- | --- |
| `SO-1001` | Example Retail Ltd | `2026-12-23T14:00:00Z` | `PROD-01`, 2, 30.25 / `PROD-02`, 1, 65.00 | 125.50 |
| `SO-1002` | Example Market Ltd | `2026-12-23T15:00:00Z` | `PROD-03`, 3, 10.1250 | 30.3750 |
| `SO-1003` | Example Supplies Ltd | `2026-12-23T16:00:00Z` | `PROD-04`, 2, 0.00 / `PROD-05`, 1, 4.50 | 4.50 |
| `SO-9999` | — | — | Valid missing ID | `OrderNotFound` |

Limit inbound SOAP messages to **16 KiB (16,384 bytes)** and consumer response bodies to **256 KiB (262,144 bytes)** before parsing, for successes and faults. Configure explicit finite WCF reader quotas and document their values. Consumers must limit bytes actually read, including when Content-Length is absent, and use bounded XML parsing with DTDs prohibited and external resolution disabled. Serialize requests safely and match XML by namespace URI and local name. Use explicit deadlines and disable redirects for SOAP calls. Retrieve metadata and schema imports only from the local service during verification.

## Acceptance and evidence

| Gate | Expected evidence |
| --- | --- |
| Windows build and activation | Successful Release build with Windows MSBuild and the .NET Framework 4.8 target. IIS Express activates the real `.svc` on the documented loopback listener. |
| Metadata | HTTP 200 at `?wsdl`. Capture the actual WSDL and required WSDL/XSD imports. Compare operations, binding, actions, wrapper and type QNames, and the declared fault with this specification. Report any deviation for coordinator review. |
| PowerShell smoke suite | Call the live endpoint for all three fixtures and compare IDs, exact decimal values, UTC timestamps, item counts and ordered contents. Repeat `SO-1001` and confirm ` so-1001 ` returns the same fixture. Confirm `SO-9999` gives HTTP 500 and the exact typed fault detail. Exercise absent/empty/invalid ID, wrong namespace, malformed SOAP, a harmless DTD and a request over 16 KiB. Confirm safe rejection and a subsequent successful call. |
| Real .NET 10 interoperability | Build and run the independent `net10.0` console client on the .NET 10 runtime. Send real SOAP HTTP POSTs to the same running IIS Express endpoint for `SO-1001` and `SO-9999`. Assert the HTTP 200 response, canonical ID, UTC date, totals and items, then assert HTTP 500, SOAP Fault, exact detail QName and canonical missing ID. Record runtime version, endpoint, checks and exit code. The client must fail with a nonzero exit code if a check or the response-size limit fails. |
| Reproduction and handoff | Provide the verified worktree-relative commands, tooling versions, exit codes, loopback binding, observed WSDL/XSD, and synthetic request/response headers and bodies for both success and fault. Include changed files and any failed, blocked or unrun checks. |

The PowerShell and .NET 10 gate results must come from separate calls to the live service. The console project uses no production Gateway code. Its test transport is evidence for interoperability, while the final Gateway SOAP adapter decision remains open pending the real WSDL and results.

### Verification commands to validate during implementation

From the Legacy worktree, inspect `git rev-parse --show-toplevel`, `git branch --show-current`, `git --no-optional-locks status --short --branch` and `git rev-parse --short HEAD` before editing. Use Windows MSBuild with the .NET Framework 4.8 targeting pack and Web Application targets. The host command uses CLR v4.0, while the project target must remain .NET Framework 4.8.

```powershell
dotnet --list-sdks
dotnet --list-runtimes
msbuild.exe -version
msbuild.exe .\src\LegacyERP\LegacyERP.csproj /t:Rebuild /p:Configuration=Release /nologo

# Run the host in a dedicated terminal.
$app = (Resolve-Path .\src\LegacyERP).Path
& "$env:ProgramFiles\IIS Express\iisexpress.exe" "/path:$app" /port:5081 /clr:v4.0 /systray:false
```

From a second terminal at the Legacy worktree root, substitute the agreed port if needed.

```powershell
$endpoint = 'http://localhost:5081/LegacyOrderService.svc'
curl.exe --fail --show-error --max-time 10 --include "${endpoint}?wsdl"
powershell.exe -NoProfile -File .\tests\ContractTests\LegacyWcf\Invoke-SmokeTests.ps1 -Endpoint $endpoint -TimeoutSeconds 10

Push-Location .\tests\ContractTests\LegacyWcf\InteropClient
try {
    dotnet --version
    dotnet build .\InteropClient.csproj --configuration Release
    if ($LASTEXITCODE -ne 0) { throw 'Interop client build failed.' }
    dotnet run --project .\InteropClient.csproj --configuration Release --no-build -- --endpoint $endpoint --timeout-seconds 10
    if ($LASTEXITCODE -ne 0) { throw 'Interop client verification failed.' }
} finally {
    Pop-Location
}
```

Use a .NET 10 SDK selector in the interop project directory if required to select the installed .NET 10 SDK when future SDKs coexist. Report the actual commands run and the runtime observed by the client. Stop the dedicated host after verification.

## Downstream dependencies and document synchronization

EIG-002 starts after EIG-010 acceptance and approval of the schema, persistence rules and repository interface. Use the observed canonical identifiers, UTC timestamps, decimals and item counts to validate column choices. EIG-003 starts after EIG-010 acceptance and approval of the gateway rules and REST, adapter and repository contracts. Use the actual WSDL/XSD and success/fault cases to select the final SOAP adapter and define its tests. EIG-004 needs EIG-010, EIG-002 and EIG-003.

The coordinator provides this revision with the authorized assignment while the implementation worktrees still carry the old document baseline. Version the documentary changes through a separately authorized documentation branch and review into protected `main`. With authorization, update clean, non-diverged implementation branches by fast-forward to the reviewed commit. Coordinate synchronization before updating any worktree with local work.
