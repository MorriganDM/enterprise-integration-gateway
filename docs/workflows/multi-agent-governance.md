# Multi-agent integration procedures

[AGENTS.md](../../AGENTS.md) defines the operating rules. The project plan and approved specifications define component boundaries and acceptance criteria. Record operational state in the current checkpoint and [project status](../../STATUS.md).

## Delegation record

Capture the owner authorization or its reference, assigned agent, task, base SHA, approved paths, dependencies, allowed actions, expected evidence and expiration. For an executor handoff, add a changed-file manifest, exact test commands and results, known gaps, temporary service ownership and confirmation of release.

## Publication and synchronization

Verify the applicable CI checks against the exact reviewed PR HEAD. If the HEAD changes, invalidate the prior review until the new candidate is assessed. An owner-approved merge must identify the reviewed HEAD.

Prepare publication from a clean isolated context based on a verified remote target. Compare the candidate against its approved manifest, review credentials and artifacts, record the CI results and confirm the exact HEAD before integration. Use the configured GitHub rules. An independent technical review cannot satisfy a platform-required human approval.

After an authorized merge, verify the resulting remote SHA. Before updating a released worktree, record its branch, SHA, index and tracked and untracked changes. Use a fast-forward for an ancestor branch with compatible files. For diverged branches or colliding local work, preserve the existing worktree and prepare an explicitly authorized non-destructive update plan. Record the canonical AGENTS.md revision in task handoffs while worktrees differ.

## History and diagrams

The [first publication checklist](first-publication-checklist.md) and session checkpoint retain the original publication sequence and evidence. The current status record and GitHub show the CI jobs present for the reviewed revision.

![Owner delegation, executor handoff and Coordinator responsibilities](../diagrams/multi-agent-coordination-flow.svg)

![Centralized versioning and protected-main integration](../diagrams/git-publication-flow.svg)

- [Worktree topology](../diagrams/git-worktree-topology.svg)
- [Local workspace layout](../diagrams/local-workspace-layout.svg)
- [WCF PoC flow](../diagrams/wcf-proof-of-concept-flow.svg)
- [Observed WCF topology](../diagrams/wcf-poc-implemented-topology.svg)
