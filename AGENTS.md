# AGENTS.md — Enterprise Integration Gateway

## Scope and authority

Surface discrepancies between approved documentation, owner instructions and observed implementation. Do not silently reconcile them by changing scope, contracts or acceptance criteria.

Read [PROJECT_PLAN.md](PROJECT_PLAN.md) in full and the applicable approved specifications before implementation. The plan and specifications define architecture, contracts and acceptance criteria. [STATUS.md](STATUS.md), [TASKS.md](TASKS.md) and the current checkpoint locate progress and remaining work. This root file defines general operating rules for every worktree.

Work only within the owner's explicit delegation. The owner may delegate directly or authorize the Coordinator to delegate a defined scope. Record the task, assignee, worktree, branch, applicable SHA and contract revision, paths, dependencies, permitted actions, restrictions, evidence and expiration or stopping condition. Resolve conflicts against the applicable owner instructions and platform constraints. A draft, checkpoint or approval of a specification is no execution grant. Temporary authority ends at its stated boundary, on revocation or on an instruction to stop. Confirm the scope on resumption without asking again about decisions that remain authorized.

Keep architecture, contracts and acceptance criteria stable. Obtain owner authorization before changing them or undertaking Git writes, deployment, administrative changes, costs or work outside the delegation. A grant may explicitly cover several actions within a period. It gives no permission outside that scope or to bypass platform rules.

## Execution and handoff

Never discard, overwrite, reset or clean unrelated work, including tracked and untracked files. Never delete branches, worktrees, databases, volumes or credentials without explicit scope-specific owner authorization.

The Coordinator assigns disjoint file ownership and is the sole agent responsible for staging, commits, publication, PRs, merges and worktree synchronization. The owner may perform these actions personally. Executors implement, verify and report only within their assigned scope.

Before editing, confirm repository root, branch, base, index and local changes. Protect concurrent work. The Coordinator does not edit, stage or synchronize a worktree in active use by an executor. Review a released snapshot independently, preserving unrelated and untracked files. For publication verify the approved scope, base, reviewed HEAD, CI evidence and applicable protections. An explicit grant to publish covers a merge only if it says so. Revalidate when the candidate changes. See the [integration procedures](docs/workflows/multi-agent-governance.md).

## Verification and resource ownership

Never weaken, delete, skip or alter a failing test merely to obtain a passing result. Correct a test only when its defect is demonstrated and documented.

Use the real component where compatibility, transactional behavior or end-to-end operation is the criterion. Keep fakes limited to evidence they can establish. Use reproducible commands in the applicable runbook and record command, revision or manifest of reviewed contents, execution context, toolchain, result and limitations. Distinguish passed, failed, skipped, blocked and unexecuted cases. Following a material change, treat earlier passes as evidence for the earlier snapshot.

Isolate SQL tests from development and other test runs. Use fresh databases when schema initialization requires one. Establish each test's starting data and avoid relying on its execution order. Keep test identities restricted, require validated TLS and use parameterized SQL. Preserve existing databases, credentials and volumes. A readiness check or an error category alone does not prove rollback or atomicity. Validate those invariants against actual SQL Server as specified.

Treat SOAP/XML as untrusted. Preserve the approved quotas, safe XML parsing and exact validation. Keep secrets and private paths out of Git, logs, frontend assets and shared evidence. Use fictional data.

For temporary services, record the owner, process identity, endpoint, declared binding, users and cleanup condition. Check availability before binding and verify readiness from the actual consumer context. Use loopback for local testing. Finish active test operations and stop only the exact temporary process the task owns. Confirm release and preserve persistent infrastructure and data. Keep platform-specific startup and cleanup commands in the component runbook.

## Completion and interruption

Update affected specifications, contracts, tests, runbooks and decision records as part of an authorized increment. Preserve the distinction between proposed, approved, implemented and verified behavior.

The increment is done when its approved criteria are verified, evidence is recorded and the worktree is released. End the task at that point. Repeat a successful verification only after relevant changes or for a documented technical reason. Report the same blocker after two unsuccessful resolution attempts. Continue independent authorized work when available. End execution when no authorized work can proceed.

On a stop instruction, cycle cutoff or quota interruption, preserve local edits and evidence, safely conclude temporary operations and record the exact resume point. Include revisions, pending paths, test outcomes, active resources and remaining dependencies. Keep cycle dates, temporary permissions and current execution state in their respective records. Keep repository documentation in English and communicate with the owner in Brazilian Portuguese unless requested otherwise.
