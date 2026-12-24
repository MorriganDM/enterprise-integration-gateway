# Project status

## Current state

EIG-000 is complete. The approved foundation is recorded by the initial local commit on `main`, with the project documents at the root. The root is the integration workspace. EIG-009 is complete: the owner published the baseline to the public GitHub repository MorriganDM/enterprise-integration-gateway. EIG-001 is complete: the three local implementation worktrees are registered. Codex in the integration workspace is formally designated by the owner as integration coordinator. Legacy has implemented EIG-010 locally on `feat/legacy-wcf` at `47f6ffd`; its implementation and evidence are uncommitted. Database and Gateway delivered specification reports. Their implementation, integrated backend testing and deployment remain pending. The plan targets a local MVP by 2026-12-28.

## Approved decisions

- One monorepo for an independent Windows .NET Framework 4.8 WCF ERP and one layered ASP.NET Core .NET 10 gateway.
- SQL Server with direct ADO.NET, normalized orders/items, database uniqueness and atomic writes.
- Angular uses client-side rendering and may include browser-side animations and interactions. SSR is outside the MVP requirements. The local MVP takes priority over public deployment.
- Intended public hosts are GitHub Pages for Angular, Railway for the gateway, Azure App Service Windows for WCF, and Azure SQL Database. Each requires technical feasibility, security, verified pricing and explicit owner approval.
- Specification-driven tasks with a responsible agent, dedicated branch and isolated worktree. Three development agents use isolated worktrees and respect dependencies, approved shared contracts and file ownership. The Coordinator is the sole agent responsible for independent review, staging, commits, pushes, PRs, CI verification, merging and worktree synchronization. The owner retains final authority and may act personally. Commit, push and merge require explicit authorization for each action. Formal task delegation is a direct owner prompt to the responsible agent with explicit execution authorization. See the [multi-agent governance and first publication plan](docs/workflows/multi-agent-governance.md).
- The owner approved the [EIG-010 technical specification](docs/specifications/EIG-010-windows-wcf-poc.md), including the SOAP wire contract and the live `net10.0` interoperability gate in addition to the PowerShell suite.

- The owner approved restoring the original acyclic WSDL layout, publishing native metadata with normative requiredness, nullability and cardinality notes, fixing the PowerShell runbook and isolating three monetary tests. Centralized Git governance remains in force.
- The owner approved SQL Server 2022 Developer on Docker Compose as the preferred local environment and reports 32 GB RAM and sufficient storage. RAM capacity is no longer a hardware blocker.

- The owner approved all seven shared-contract decisions in the [approved EIG-002/EIG-003 contracts](docs/specifications/EIG-002-EIG-003-consolidated-proposal.md). The implementation baseline and EIG-002/EIG-003 work still require separate authorization. No implementation or verification is claimed for these contracts.

## Latest handoffs

- Legacy handed off the EIG-010 correction snapshot. The Coordinator independently reproduced the corrected service build, live suites and native metadata import. Two runbook PowerShell blocks do not parse as supplied, and capture hardening is pending. Formal acceptance and publication remain pending. See the [EIG-010 follow-up review](docs/reviews/EIG-010-follow-up-review.md).
- Database completed the read-only environment assessment. SQL Server 2022 Developer in Compose is the approved preference. Windows/WSL 2 compatibility, SLAT and firmware virtualization, Docker licensing, image selection and TLS readiness remain to be verified. No running SQL Server was verified. See the [EIG-002 local SQL plan](docs/specifications/EIG-002-local-environment-plan.md). EIG-002 and EIG-003 implementation remain pending.

## Pending decisions

- Accept EIG-010 after the approved WSDL restoration, runbook and money-test corrections, final rerun and Coordinator review. See the [EIG-010 follow-up review](docs/reviews/EIG-010-follow-up-review.md).
- Confirm the final EIG-010 wire contract, then prepare the approved shared baseline after separate implementation authorization.
- Actual solution layout and names, verified build commands and toolchain versions, and local ports, database and container assignments.
- Public hosting validation, gateway-to-ERP access protection, public allowances/rate limits, provider networking, quotas and budget controls.

- The owner approved the 18 selected paths, branch, staging, commit, push and opening the documentation PR in the [first publication checklist](docs/workflows/first-publication-checklist.md). Merge and any protection change require separate authorization.

## Gates and limitations

- **Reported:** Legacy reported Release build, WSDL/XSD capture, 16 PowerShell checks and the two independent .NET 10 client cases. Database and Gateway reported specification-only completion.
- **Independently verified:** Windows Release builds for the .NET Framework 4.8 service and the net10.0 client passed with zero warnings and errors. IIS Express activated the real service at `127.0.0.1:18081` because `5081` was already in use. All four metadata documents returned 200 and matched the supplied captures after port substitution. PowerShell passed 16 checks and the client ran on .NET 10.0.16, passing success and typed fault. The coordinator stopped only the test host and verified its port was free. See the [EIG-010 independent review](docs/reviews/EIG-010-independent-review.md).
- **Follow-up verification:** The corrected snapshot passed both Release builds, nine money checks, 16 PowerShell checks, both .NET 10 cases and live .NET Framework import of the cyclic metadata graph. The Coordinator also isolated the three UnitPrice guard cases. The runbook snippets were not the executed harness and have parser and capture issues. See the [EIG-010 follow-up review](docs/reviews/EIG-010-follow-up-review.md).
- **Proposed:** Runtime criteria passed. Formal EIG-010 acceptance waits for the approved corrections and confirmation of the final snapshot. The downstream contracts and bounded HTTP/XML are approved. EIG-010 is pending final owner acceptance. EIG-002 and EIG-003 remain specification-only, with implementation and verification pending.
- **Blocked or unverified:** Raw captures are review evidence. The approved native metadata publication policy will apply to the final restored WSDL after review. The Windows optional-feature state was reported by the owner; live activation was verified. No usable SQL Server instance was verified; LocalDB inspection failed and Docker/Compose were not found. No generated proxy, SQL tests, integrated Gateway tests or cloud verification was run.
- **Synchronization:** EIG-001 tracks completed worktree preparation. The implementation worktrees at `47f6ffd` still carry the former EIG-001 label for the PoC until the approved documentation is synchronized. Protected-main PR operations and synchronization require owner authorization. Commit, push and merge are separately authorized, and approval to commit or push does not authorize merging.


## Pre-commit repository verification

- Git 2.54.0.windows.1 was available. The starting folder contained only the two documents under docs; Git initially found no repository. GitHub CLI was not found on PATH.
- `git status --short` reported six untracked files, with nothing staged. `git branch --show-current` returned `main`. `git rev-parse --show-toplevel` confirmed the repository root.
- `git worktree list` reported only the root workspace at `0000000 [main]`. `git show-ref` and `git remote -v` listed no refs or remotes.
- `git diff --check` exited 0. Direct inspection of the untracked files identified only intentional Markdown line breaks in the original plan and found no apparent credentials. Ignore checks confirmed representative build output, local config and private-key files are ignored, while the environment example, baseline app configuration and Node lockfile are trackable.
- At initial relocation, the plan matched its original SHA-256 hash, and the original agent instructions matched the prefix of the extended file. The final review clarified the approved hosting and workflow decisions.

## Worktree setup verification

- A fetch from origin confirmed that local main and origin/main both point to 47f6ffd1d1ad5ba79b52d81898a66cff894bca53, with no ahead or behind commits.
- Verified the coordinator workspace on main and three clean sibling worktrees at the same commit: ../eig-legacy-wcf on feat/legacy-wcf, ../eig-database on feat/database, and ../eig-gateway on feat/gateway.
- Both untracked PNG diagrams in docs/diagrams remain in the coordinator workspace at their original paths, with unchanged SHA-256 hashes. They are outside the committed baseline checked out in the sibling worktrees.
- TASKS.md and STATUS.md were updated locally. Worktree preparation did not create commits or publish changes.


## Post-relocation worktree verification

- The Coordinator uses `enterprise-integration-gateway` on `main`. The sibling worktrees are `eig-legacy-wcf` on `feat/legacy-wcf`, `eig-database` on `feat/database`, and `eig-gateway` on `feat/gateway`.
- After the directories moved, `git worktree repair` corrected stale paths. Each worktree resolved its assigned branch and shared the main repository's Git common directory. All Git refs remained unchanged.
- The pending backlog and status edits and all four PNG diagrams in `docs/diagrams/` were verified by SHA-256 before this status note was appended. The diagrams remain untracked in the coordinator workspace.
