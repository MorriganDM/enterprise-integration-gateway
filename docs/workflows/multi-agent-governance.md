# Multi-agent governance and first publication plan

The owner approved the operating model in [AGENTS.md, section 11](../../AGENTS.md#11-multi-agent-implementation-workflow). The owner approved the documentation publication scope and actions in the [first publication checklist](first-publication-checklist.md). Later publication stages and sole-maintainer PR policy remain proposals. Each remote or Git write action still requires the applicable owner authorization.

## Roles and delegation

| Role | Responsibility |
| --- | --- |
| Owner | Final authority for task scope, acceptance, publication, merge and repository protections. May perform versioning and integration personally. |
| Coordinator | Sole agent responsible for independent implementation review, selecting and staging approved files, organizing and creating commits, publishing remote branches, creating and tracking PRs, checking CI for the PR head, merging and synchronizing worktrees. Maintains the central task and status records. |
| Legacy, Database and Gateway | Deliver the authorized changes, local tests, component documentation, changed-file lists, reproducible evidence and blockers. Read-only Git inspection is allowed. Staging, committing, publishing, PR operations, merging and synchronization are reserved to the Coordinator among agents. |

A prompt sent directly by the owner to the responsible agent, with explicit permission to execute the stated task, constitutes formal delegation. Once received, the agent proceeds within the stated boundaries without requesting the same authorization again. The Coordinator prepares task prompts and routes findings, while the owner authorizes and delegates. A prompt drafted for review does not start the task.

Use this authorization line in a future prompt **when the owner sends it as a delegation**:

> As project owner, I explicitly authorize you, [responsible agent], to execute [task ID and scope] now in [worktree and branch] against [approved baseline].

Include allowed paths, prerequisites, shared contract revision, test permissions and required evidence. Carry over task restrictions. A documentation or assessment prompt grants only that scope. Commit, push and merge are separately authorized actions. Permission to commit and push does not imply permission to merge. Obtain explicit authorization before opening PRs or synchronizing task branches.

## Handoff and protection of active work

The Coordinator reviews the agent's report and evidence and may reproduce checks from a disposable snapshot. The Coordinator never modifies files, stages or commits in a worktree an agent is actively using. Also defer branch synchronization until the worktree is released. A handoff should identify the branch, base SHA, intended paths, local exclusions and evidence, and confirm that editing has stopped. Recheck the status and reviewed content after handoff and before staging. If the state changed, review the new snapshot before proceeding. Preserve unrelated edits, index state, diagrams and raw evidence. To prepare publication while an agent is active, work from the Coordinator's own workspace or an authorized isolated publication worktree for an unrelated branch.

## Proposed first publication sequence

See the [first publication checklist](first-publication-checklist.md) for the selected paths, proposed commit messages and conditional execution prompts.

| Order | Proposed branch and PR | Contents and gate |
| --- | --- | --- |
| 1 | `docs/multi-agent-governance` → `main` | Publish only approved documentation from an isolated publication worktree based on the verified target SHA. Select existing local edits path by path. Keep the governance rules, publication plan, linked diagrams and updated index links in one documentation commit, together with any reviewed files required to resolve those links. Use a separate commit for any additional documentation only if both commits remain independently reviewable and their links resolve. Exclude drafts outside the approved set, raw local evidence, credentials and machine artifacts. |
| 2 | `feat/legacy-wcf` → `main` | Wait for the Legacy handoff, independent review of the corrected snapshot and formal owner acceptance of EIG-010. Preserve the checked-out task branch and its outstanding edits until release. Review approved code, smoke tests, .NET 10 interoperability client and runbook as one buildable PoC unit. A separate correction or evidence-summary commit is appropriate only when independently reviewable and consistent with the accepted implementation. Keep raw WSDL/SOAP captures and temporary host/build outputs out of the implementation PR. Stage only reviewed paths, inspect the staged diff, commit and publish the defined branch with explicit authorizations. |
| 3 | `contracts/legacy-orders-v1` → `main` | After the implementation PR, publish the separately reviewed WSDL/XSD and examples under `docs/contracts/legacy-orders/v1/`, subject to the owner's generated-metadata policy. Preserve capture provenance and validate relative imports and examples. |
| 4 | `contracts/gateway-baseline` → `main` | After EIG-010 acceptance, authorize the minimal buildable shared-project and interface baseline separately. Agent 03 is the proposed author of Domain/Application contracts, with Database and Coordinator review. The Coordinator handles staging, publication and PR integration after handoff. This baseline does not authorize the full Gateway feature. |

For each PR, record base and head SHAs, scope, review evidence, limitations, and relevant dependencies. Check the protections and CI actually configured for `main`. Record checks as passed, failed, pending or unavailable. EIG-007 CI setup is still planned; local evidence is not a substitute for a configured required check. Request merge authorization against the reviewed PR head after checks and applicable review requirements are met. If the head changes, reassess the evidence and the owner decision before merge. Only the owner or Coordinator acting with explicit merge authorization integrates through the PR.

After an authorized merge, verify the resulting `origin/main` SHA. Synchronize only released worktrees. Confirm clean index and working tree and check ancestry before an authorized fast-forward. A divergent branch or a worktree with local changes needs a separately agreed update plan that preserves the existing work. Publish the common baseline SHA before Database and Gateway implementation. EIG-003 remains pending acceptance of EIG-010, adapter and downstream contract approval, the shared baseline and explicit implementation authorization.

## Sole-maintainer approval policy proposal

GitHub does not allow a PR author to approve their own PR. A Coordinator review provides technical evidence but does not by itself satisfy an approving review required on GitHub. If a qualified independent human reviewer is available, keep the existing requirement and obtain that real review. Treat the actual repository protection rules and the PR author identity as facts to confirm before publication.

If the repository has one eligible human and a required approving review blocks that person's PR, the proposed long-term policy is to keep `main` protected and require PRs, configured status checks, and conversation resolution while allowing zero required approving reviews on `main` where supported. Require the owner's explicit acceptance of the reviewed SHA, recorded in the PR discussion, before any merge. Record the Coordinator's independent review and the available check results. A permitted, PR-only owner bypass is a narrower one-off option only if already configured or separately approved by the owner. Keep CI gates in force and record any exception. If neither path is authorized or available, leave the PR open. No protection change or bypass is authorized by this plan.

[GitHub approving reviews](https://docs.github.com/en/pull-requests/how-tos/review-pull-requests/approving-a-pull-request-with-required-reviews) · [GitHub protected branches](https://docs.github.com/en/repositories/configuring-branches-and-merges-in-your-repository/managing-protected-branches/about-protected-branches) · [GitHub repository rulesets](https://docs.github.com/en/repositories/configuring-branches-and-merges-in-your-repository/managing-rulesets/creating-rulesets-for-a-repository)

## Diagrams

![Owner delegation, executor handoff and Coordinator responsibilities](../diagrams/multi-agent-coordination-flow.svg)

![Centralized versioning and protected-main integration](../diagrams/git-publication-flow.svg)

- [Worktree topology](../diagrams/git-worktree-topology.svg)
- [Local workspace layout](../diagrams/local-workspace-layout.svg)
- [WCF PoC flow](../diagrams/wcf-proof-of-concept-flow.svg)
- [Observed WCF topology](../diagrams/wcf-poc-implemented-topology.svg)
