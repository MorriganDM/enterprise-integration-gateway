# Project status

## Current state

The owner accepted the local MVP. EIG-002 through EIG-007 are complete, and AC-01 through AC-13 are evidenced on the published MVP revision `938e7578f2e3c262b1be02c9ff100770113d6ccc`. The walkthrough uses Windows .NET Framework 4.8 WCF, an ASP.NET Core .NET 10 Gateway, SQL Server 2022 through ADO.NET, and Angular through the Gateway REST API. See the [final checkpoint](docs/workflows/session-checkpoint.md), [acceptance evidence](docs/runbooks/mvp-evidence.md), and [execution and study guide](docs/runbooks/local-mvp.md).

## Approved decisions

- One monorepo contains the independent Windows WCF ERP and the layered .NET 10 Gateway. The ERP uses the [approved SOAP contract](docs/contracts/legacy-orders/v1/README.md). SQL Server uses direct ADO.NET, normalized order and item tables, database uniqueness and atomic writes.
- The [approved Gateway and persistence decisions](docs/specifications/EIG-002-EIG-003-consolidated-proposal.md) govern the [REST contract](docs/contracts/gateway/v1/openapi.yaml). Angular uses client-side rendering and accesses only the REST API.
- SQL Server 2022 Developer on Docker Compose is the approved local setup. Run-scoped test identities, trusted TLS and dedicated databases were used for verification.
- The owner retains approval authority. The Coordinator maintains task and status records, reviews released snapshots independently and handles agent-side Git operations within the applicable authorization. See [AGENTS.md](AGENTS.md) and the [integration procedures](docs/workflows/multi-agent-governance.md).

## Verified handoffs

| Increment | Accepted result |
| --- | --- |
| EIG-010 | Real Windows IIS Express WCF PoC, PowerShell SOAP suite, independent .NET 10 success and typed fault, and the restored acyclic native WSDL/XSD bundle. [PR #2](https://github.com/MorriganDM/enterprise-integration-gateway/pull/2) and [PR #3](https://github.com/MorriganDM/enterprise-integration-gateway/pull/3). |
| EIG-002 | Transactional schema and persistence. Eleven tests passed on real SQL Server with certificate validation, including rollback, concurrent duplicate recovery, uncertain commit, timeout and cancellation. [PR #6](https://github.com/MorriganDM/enterprise-integration-gateway/pull/6). |
| EIG-003 and EIG-004 | The Gateway passed 104 tests and two live WCF adapter cases. The real backend proved creation, idempotent replay, concurrent import, persisted list/detail, distinct 404s and a safe 503 with no additional write. [PR #7](https://github.com/MorriganDM/enterprise-integration-gateway/pull/7). |
| EIG-005 and EIG-006 | Angular production build and five tests passed. A 375 px Chrome 151 smoke exercised keyboard operation and the real stack. Execution, study and acceptance evidence are linked above. [PR #7](https://github.com/MorriganDM/enterprise-integration-gateway/pull/7) and [PR #8](https://github.com/MorriganDM/enterprise-integration-gateway/pull/8). |
| EIG-007 | Windows WCF, .NET 10 Gateway, SQL Server and Angular jobs passed on the reviewed PR #8 head `70e2a7a8110f138f2b981eb2199c981d404a8542`. [GitHub Actions run](https://github.com/MorriganDM/enterprise-integration-gateway/actions/runs/51996306940). |

## Local environment and future work

EIG-011 (Architecture Explorer) and EIG-012 (demo reset and portable local setup) were integrated in [PR #10](https://github.com/MorriganDM/enterprise-integration-gateway/pull/10) and [PR #11](https://github.com/MorriganDM/enterprise-integration-gateway/pull/11). The owner accepted EIG-013 based on the live setup, start, import, stop, reset and restart on an existing Windows host. The final check verified that Start opened Orders automatically in Chrome. The [automation verification record](docs/reviews/eig-013-local-automation.md) records the remaining limits.

The executor worktrees were released. At cycle close, temporary IIS Express, Gateway and Angular processes had stopped. The persistent SQL instance, volumes, databases and protected local inputs were retained. The published MVP revision and the older local worktree revisions are recorded in the [checkpoint](docs/workflows/session-checkpoint.md).

EIG-008 and AC-14 are future work. GitHub Pages, Railway, Azure App Service Windows and Azure SQL remain conditional options. Public hosting requires a separate owner authorization and verification of compatibility, security controls, connectivity and cost. The local MVP has no deployment workflow.

## Repository setup history

### Pre-commit repository verification

- Git 2.54.0.windows.1 was available. The starting folder contained only the two documents under docs; Git initially found no repository. GitHub CLI was not found on PATH.
- `git status --short` reported six untracked files, with nothing staged. `git branch --show-current` returned `main`. `git rev-parse --show-toplevel` confirmed the repository root.
- `git worktree list` reported only the root workspace at `0000000 [main]`. `git show-ref` and `git remote -v` listed no refs or remotes.
- `git diff --check` exited 0. Direct inspection of the untracked files identified only intentional Markdown line breaks in the original plan and found no apparent credentials. Ignore checks confirmed representative build output, local config and private-key files are ignored, while the environment example, baseline app configuration and Node lockfile are trackable.
- At initial relocation, the plan matched its original SHA-256 hash, and the original agent instructions matched the prefix of the extended file. The final review clarified the approved hosting and workflow decisions.

### Worktree setup verification

- A fetch from origin confirmed that local main and origin/main both point to 47f6ffd1d1ad5ba79b52d81898a66cff894bca53, with no ahead or behind commits.
- Verified the coordinator workspace on main and three clean sibling worktrees at the same commit: ../eig-legacy-wcf on feat/legacy-wcf, ../eig-database on feat/database, and ../eig-gateway on feat/gateway.
- Both untracked PNG diagrams in docs/diagrams remain in the coordinator workspace at their original paths, with unchanged SHA-256 hashes. They are outside the committed baseline checked out in the sibling worktrees.
- TASKS.md and STATUS.md were updated locally. Worktree preparation did not create commits or publish changes.


### Post-relocation worktree verification

- The Coordinator uses `enterprise-integration-gateway` on `main`. The sibling worktrees are `eig-legacy-wcf` on `feat/legacy-wcf`, `eig-database` on `feat/database`, and `eig-gateway` on `feat/gateway`.
- After the directories moved, `git worktree repair` corrected stale paths. Each worktree resolved its assigned branch and shared the main repository's Git common directory. All Git refs remained unchanged.
- The pending backlog and status edits and all four PNG diagrams in `docs/diagrams/` were verified by SHA-256 before this status note was appended. The diagrams remain untracked in the coordinator workspace.
