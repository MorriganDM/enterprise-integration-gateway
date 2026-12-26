# Session checkpoint

## Final outcome — local MVP complete

The execution cycle closed on 2026-12-26, ahead of the 2026-12-27 16:00 Brasília cutoff. The owner accepted the local MVP on 2026-12-26 (Brasília time) in the Codex message “EIG — Final Documentation and Local Environment Closure” (message ID `01a2b3e7-660d-78a0-9876-e3c0a0d1ef88`). In that message, the owner accepted the recovery report and recognized completion of the local MVP. The accepted scope is the published MVP revision identified in that report. EIG-002 through EIG-007 are complete, and the [acceptance evidence](../runbooks/mvp-evidence.md) records AC-01 through AC-13 against the published MVP revision `938e7578f2e3c262b1be02c9ff100770113d6ccc`. Public hosting and AC-14 remain a future, separately authorized milestone.

| Integration | Reviewed PR head | Published squash commit |
| --- | --- | --- |
| [PR #6](https://github.com/MorriganDM/enterprise-integration-gateway/pull/6) — SQL persistence and hosted SQL tests | `25660f200f4e702c604482185876ca064470dc50` | `c0fb156e414a67ee15437c7430d9a7bef7e7d49e` |
| [PR #7](https://github.com/MorriganDM/enterprise-integration-gateway/pull/7) — Gateway composition, real backend and runbook | `43c2d5660ce4f7926967f56a84c6ba69a5279bfd` | `5b0d74a11d194a089adeec623b1f86707c935b1f` |
| [PR #8](https://github.com/MorriganDM/enterprise-integration-gateway/pull/8) — Angular, acceptance evidence and Angular CI | `70e2a7a8110f138f2b981eb2199c981d404a8542` | `938e7578f2e3c262b1be02c9ff100770113d6ccc` |

## Evidence and limits

- **EIG-010 and AC-01.** The real .NET Framework 4.8 service published WSDL under Windows IIS Express. Sixteen PowerShell SOAP cases and both independent .NET 10 success and typed-fault cases passed. The four-document native metadata graph was acyclic. See the [independent follow-up review](../reviews/EIG-010-follow-up-review.md) and [published contract](../contracts/legacy-orders/v1/README.md).
- **EIG-002.** Eleven SQL Server 2022 Developer tests passed over authenticated TLS, with zero failures or skips. The suite established item-insert rollback, unique-key concurrency, consistent pagination, uncertain-commit reconciliation, timeout and cancellation. The initial hosted SQL check failed on the TLS hostname. The reviewed correction matched the ephemeral host name and retained certificate validation.
- **EIG-003 and EIG-004.** The Gateway passed 104 tests and two live WCF cases with the production handler. On an isolated schema, the real WCF/Gateway/SQL path verified 201 and Location, identical 200 replay, competing imports, persisted detail and list, invalid identifiers and distinct not-found codes. With the ERP unreachable, an existing order still replayed and a fresh import returned safe 503 with a correlation ID and an unchanged persisted count. Controlled Gateway tests cover invalid SOAP/XML and upstream timeouts. The rollback claim comes from the real SQL suite.
- **EIG-005.** The production build and five Angular tests passed. Chrome 151 at 375 px exercised keyboard interaction, first import and replay, persisted detail, safe not-found and retry against the real backend.
- **EIG-006 and EIG-007.** The [local runbook and study guide](../runbooks/local-mvp.md) and the [evidence table](../runbooks/mvp-evidence.md) record the demonstrated setup and acceptance results. The [hosted CI run](https://github.com/MorriganDM/enterprise-integration-gateway/actions/runs/51996306940) passed all four component jobs on the reviewed PR #8 head. The separate live tests establish the end-to-end results.

## Worktrees and local infrastructure

Executor handoffs released their worktrees and preserved local edits and evidence. At recovery, the Coordinator's local `main` was `47f6ffd` and its local `origin/main` tracking ref was `621bb24`. Database and Gateway remained at `a82c01b`, Legacy at `abdb461`, Angular at `621bb24`, and the historical documentation worktree at `3734656`. Raw SOAP captures, machine-local SQL inputs and the earlier checkpoints remain in their original locations.

At execution close the recorded temporary ports 5180, 5070, 5071 and 4200 were free. The persistent SQL Server loopback listener at `127.0.0.1:14333`, the data and TLS volumes, development and verification databases, and protected credentials were retained. These are closure observations. The documentation review reused the recorded evidence.

## Resumption

Use the [local runbook](../runbooks/local-mvp.md) from a clean standalone copy pinned to the published MVP revision. A fresh 201 demonstration requires an authorized separate database and run-scoped identities. Reuse the existing trusted SQL infrastructure, and stop only the temporary processes started for the demo.

The earlier temporary execution delegation ended with MVP completion. Publication of this closure, synchronization of worktrees and any future hosting require the applicable owner authorization under [AGENTS.md](../../AGENTS.md).
