# First publication checklist

**PR 1 scope and publication actions approved. Later stages remain proposals.** This checklist implements the [Coordinator workflow](multi-agent-governance.md) after separate owner authorizations. The current documented base is `47f6ffd`. Verify the remote target SHA and actual PR protections before publication. Use `main` as PR base in each stage. Wait for an explicit handoff and verify any changed snapshot before staging. The Coordinator exclusively performs agent-side Git operations; the owner may perform them personally.

## PR 1 — Central documentation

- **Branch:** `docs/multi-agent-governance`
- **Proposed commit:** `docs: record EIG governance and first publication plan`
- **Scope:** The owner approved these 18 paths, branch creation, staging, the named commit, push and opening the PR. Merge remains separately authorized. Keep their links resolvable in the same commit.

```text
AGENTS.md
PROJECT_PLAN.md
README.md
STATUS.md
TASKS.md
docs/diagrams/git-publication-flow.svg
docs/diagrams/git-worktree-topology.svg
docs/diagrams/local-workspace-layout.svg
docs/diagrams/multi-agent-coordination-flow.svg
docs/diagrams/wcf-poc-implemented-topology.svg
docs/diagrams/wcf-proof-of-concept-flow.svg
docs/reviews/EIG-010-independent-review.md
docs/reviews/EIG-010-follow-up-review.md
docs/specifications/EIG-010-windows-wcf-poc.md
docs/specifications/EIG-002-EIG-003-consolidated-proposal.md
docs/specifications/EIG-002-local-environment-plan.md
docs/workflows/multi-agent-governance.md
docs/workflows/first-publication-checklist.md
```

Use a Coordinator-controlled publication worktree from the verified PR base to isolate the approved branch. Copy the selected reviewed content, preserving the existing local working tree. Before committing, verify staged paths, whitespace, local links, SVGs and absence of machine data. Publish the approved documentation branch and open the first PR under the authorization for this stage. Reconcile pending status if newer evidence changes the facts before publishing.

## PR 2 — EIG-010 implementation

- **Branch:** `feat/legacy-wcf`
- **Proposed commit:** `feat(legacy): deliver verified Windows WCF proof of concept`
- **Gate:** Legacy corrects the runbook and directed tests, implements the owner-approved native WSDL layout, verifies the final snapshot, and hands off the released worktree. The Coordinator independently reviews the rerun and the owner formally accepts EIG-010. The exact staged list must be confirmed on the final snapshot.

```text
src/LegacyERP/LegacyERP.csproj
src/LegacyERP/LegacyOrderService.cs
src/LegacyERP/LegacyOrderService.svc
src/LegacyERP/Properties/AssemblyInfo.cs
src/LegacyERP/ServiceContracts.cs
src/LegacyERP/Web.config
tests/ContractTests/LegacyWcf/InteropClient/InteropClient.csproj
tests/ContractTests/LegacyWcf/InteropClient/Program.cs
tests/ContractTests/LegacyWcf/InteropClient/global.json
tests/ContractTests/LegacyWcf/Invoke-MoneyValidationTests.ps1
tests/ContractTests/LegacyWcf/Invoke-SmokeTests.ps1
tests/ContractTests/LegacyWcf/RUNBOOK.md
```

Keep the twelve paths in one buildable commit. The six earlier `ObservedMetadata` files, newer raw captures, transcripts, local host details, binaries and obj output remain outside this PR. Remove or sanitize machine-specific evidence pointers in the public runbook. Review the staged diff and evidence on the agreed PR base after PR 1. Since the uncommitted files remain on an older branch base, agree on a non-destructive synchronization plan before changing its base. Preserve the original handoff and untracked evidence; never force-update a ref or stash/discard local work as an implicit part of this procedure.

## Later publication and integration

- **PR 3:** `contracts/legacy-orders-v1`, proposed commit `docs(contracts): publish reviewed Legacy Orders SOAP metadata`. After PR 2, publish only `docs/contracts/legacy-orders/v1/README.md`, `service.wsdl`, `contract.wsdl`, `orders.xsd`, `serialization.xsd`, `success-so-1001.xml` and `fault-so-9999.xml` in that directory. Validate relative imports, endpoint placeholders, headers removed from public examples and normative requiredness, non-nullability and cardinality notes.
- **PR 4:** `contracts/gateway-baseline`, proposed commit `feat(contracts): establish shared Gateway domain and repository ports`. After EIG-010 acceptance and a separate minimal-baseline delegation, Agent 03 authors the approved project files and Domain/Application interfaces. Review exact paths before staging. Keep full EIG-002 and EIG-003 implementation outside this PR.
- **Sync:** Between PRs verify current head SHA, required checks and actual PR approval rules. Obtain merge authorization separately against that head; follow the sole-maintainer policy only after the owner approves it. Verify the resulting remote SHA. Synchronize only released worktrees after owner authorization. Use fast-forward for clean ancestor branches, and coordinate divergent snapshots separately. Implementation and later EIG-004 integration remain gated.

## Proposed next prompts for owner delivery

**Legacy — final EIG-010 correction.** “As project owner, I explicitly authorize Agent 01 to execute this focused EIG-010 correction in `eig-legacy-wcf` on `feat/legacy-wcf`. Verify the branch, base SHA and reviewed snapshot first. Limit changes to `src/LegacyERP/LegacyOrderService.cs`, `tests/ContractTests/LegacyWcf/Invoke-MoneyValidationTests.ps1` and `tests/ContractTests/LegacyWcf/RUNBOOK.md`.

- Remove only the new service-namespace override and restore the original acyclic WCF metadata layout. Keep native WSDL/XSD, approved wire namespaces, SOAP 1.1 binding, actions, QNames, typed fault, fixtures and money validation. The original outer WSDL namespace is acceptable. Document required, non-null ExternalId, one non-null Order on success and 1–100 items as normative rules where the native schema is looser. Do not rewrite native schema semantics.
- Correct both PowerShell syntax errors. Make the actual runbook executable in Windows PowerShell 5.1. Use a temporary IIS Express config with one explicit loopback binding, an exclusive availability probe, recorded URL registration and cleanup limited to the started host. Capture during the owned host lifetime, with redirects and proxies disabled, finite deadlines and a 256 KiB SOAP response cap.
- Isolate the three negative UnitPrice cases with a valid TotalAmount and assert the intended item guard. Preserve the existing nine-case suite and all fixtures.
- Exit criteria: both Release builds pass, all nine money checks and all 16 live smoke cases pass, and the independent .NET 10 client confirms HTTP 200 SO-1001 and HTTP 500 with the exact typed SO-9999 fault. Execute the documented host and capture procedure, verify the native import graph is acyclic with all documents reachable from the local root, and capture fresh WSDL/XSD and representative success and fault exchanges outside the patch. Reproduce loopback host shutdown. Provide exact changed files, commands, versions, endpoint, exit codes and any discrepancy, then release the worktree for independent review and formal owner acceptance. The normative schema differences are already accepted for publication with documentation. No custom metadata generation, Git publication, installation, Windows settings changes or deployment.”

**Database — remaining prerequisites and provisioning preparation.** “As project owner, I explicitly authorize Agent 02 to verify the remaining prerequisites read-only and prepare the SQL Server 2022 Developer on Docker Compose provisioning procedure in `eig-database` / `feat/database`. Use the [local SQL plan](../specifications/EIG-002-local-environment-plan.md). The owner reports 32 GB RAM and sufficient storage. RAM capacity is not a hardware blocker.

- Verify the applicable Windows edition/build and servicing support, SLAT and firmware virtualization status, WSL 2 version and Linux backend readiness, available Docker/Compose or compatible local engine, storage location and available loopback port. Use passive checks. If a check is inaccessible or would start a service or require elevation, record it for the owner.
- Confirm Developer licensing for development/tests and whether Docker Desktop is free for the actual use. Identify a specific supported SQL Server 2022 CU tag and image digest if verifiable without pulling it. Prepare the staged procedure for the approved backend, loopback port, trusted TLS, provisioning/runtime identities, `EIG_Dev`, disposable `EIG_Test_<run-id>` databases and authenticated `SELECT 1` readiness. Distinguish verified data, recommendations and unknowns.
- List actions that require the owner or a separate authorization: firmware/UEFI or Windows features if needed, elevation, WSL/Docker install or update, restart, license acceptance or any cost, certificate trust changes, downloading and running the image, and creating or removing local databases. Prepare these steps without performing them. Do not start a daemon, modify files or host configuration, provision the environment, implement EIG-002/EIG-003, or perform Git publication or deployment.”

**Coordinator — publication.** “As project owner, I explicitly authorize the Coordinator to perform only [named stage, paths, branch and allowed actions] from this checklist. Publish and open the stated PR only if included in this authorization. Return the reviewed commit SHA, PR, checks and any blocking protection requirements. Merge awaits my separate approval on the reviewed head.”
