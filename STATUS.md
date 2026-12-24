# Project status

## Current state

EIG-000 is complete. The approved foundation is recorded by the initial local commit on `main`, with the project documents at the root. The root is the integration workspace. Application, build/test and deployment work remain planned. The plan targets a local MVP by 2026-12-28.

## Approved decisions

- One monorepo for an independent Windows .NET Framework 4.8 WCF ERP and one layered ASP.NET Core .NET 10 gateway.
- SQL Server with direct ADO.NET, normalized orders/items, database uniqueness and atomic writes.
- Angular uses client-side rendering and may include browser-side animations and interactions. SSR is outside the MVP requirements. The local MVP takes priority over public deployment.
- Intended public hosts are GitHub Pages for Angular, Railway for the gateway, Azure App Service Windows for WCF, and Azure SQL Database. Each requires technical feasibility, security, verified pricing and explicit owner approval.
- Specification-driven tasks with a responsible agent, dedicated branch and isolated worktree. Three development agents use isolated worktrees and respect dependencies, approved shared contracts and file ownership. The designated integration coordinator manages the central records and is the only role authorized to integrate into `main`, with explicit owner approval.

## Pending decisions

- SOAP binding/namespace, payload and typed fault details, fixture IDs and limits. Choose the SOAP client strategy after the Windows contract PoC.
- Identifier normalization, timestamp and currency conventions, decimal precision, payload/item bounds, and exact SQL schema/index/collation details.
- First-committed import semantics and 201/200 behavior, list pagination and ordering, and Problem Details codes.
- Actual solution layout and names, verified build commands and toolchain versions, and local ports, database and container assignments.
- Public hosting validation, gateway-to-ERP access protection, public allowances/rate limits, provider networking, quotas and budget controls.
- Designate the integration coordinator for ongoing development and approve repository visibility and owner before creating the GitHub remote.

## Gates and limitations

- Repository publication and implementation are pending. Remote creation, pushes and branch/worktree creation require owner approval. The first implementation increment is the Windows WCF PoC, after owner authorization and SOAP PoC scope approval.
- Build, test and hosting compatibility are unverified. Deployment requires separate approval and provider, cost and security evidence.

## Pre-commit repository verification

- Git 2.54.0.windows.1 was available. The starting folder contained only the two documents under docs; Git initially found no repository. GitHub CLI was not found on PATH.
- `git status --short` reported six untracked files, with nothing staged. `git branch --show-current` returned `main`. `git rev-parse --show-toplevel` returned `E:/Projetos/enterprise-integration-gateway`.
- `git worktree list` reported only the root workspace at `0000000 [main]`. `git show-ref` and `git remote -v` listed no refs or remotes.
- `git diff --check` exited 0. Direct inspection of the untracked files identified only intentional Markdown line breaks in the original plan and found no apparent credentials. Ignore checks confirmed representative build output, local config and private-key files are ignored, while the environment example, baseline app configuration and Node lockfile are trackable.
- At initial relocation, the plan matched its original SHA-256 hash, and the original agent instructions matched the prefix of the extended file. The final review clarified the approved hosting and workflow decisions.
