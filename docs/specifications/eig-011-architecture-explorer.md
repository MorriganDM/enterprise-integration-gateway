# EIG-011 — Interactive Architecture Explorer

## 1. Objective

Extend the existing Enterprise Integration Gateway Angular application with an interactive, visually engaging technical presentation.

The owner-approved Final Presentation Simplification supersedes the six chapters and ten primary scenes. Support spoken narration and a brief live Orders demonstration with a total target below five minutes. Only an owner-led rehearsal can establish the total. Keep individual section timing estimates out of the presentation and evidence.

## 2. Implementation environment

- Worktree: an isolated checkout of the EIG repository
- Branch: `feat/architecture-explorer`
- Expected base: `0a090fd95e95ed25d39d003031e83bb6f98d2858`
- Implementation scope: existing Angular application under `src/Web`
- Preferred implementation agent: Astra 6.3 High, selected by the owner.

Read the current `AGENTS.md`, `PROJECT_PLAN.md`, `STATUS.md`, `TASKS.md`, published contracts, implementation, runbooks, verification evidence, and governance documentation before designing the presentation.

Treat the published implementation and approved contracts as the source of technical truth.

## 3. Navigation and presentation experience

Keep Orders at `/` and Architecture Explorer at `/architecture`. Use exactly four directly selectable sections, one screen each. Retain fullscreen, keyboard access and optional presenter notes. Remove scene navigation, chapter counters and mandatory reading steps. Keep the established dark palette, typography, shared navigation and illustrations. Use English throughout the application.

The approved Orders dashboard changes only to remove the hardcoded SO-1001, SO-1002 and SO-1003 shortcut buttons. Users enter IDs manually. Preserve the input, import button, layout, styles, navigation, loading, 201 creation, 200 replay, pagination, detail, exact BRL amounts, UTC, empty and safe failure states, correlation IDs, retries and accessibility.

## 4. Sections

### The Problem

Use the existing modern application, integration gateway and legacy ERP illustrations. Both connections have arrowheads at both ends and luminous particles that travel out and back continuously. The primary message is “Modernize without replacing the legacy ERP.”

### The Solution Flow

Keep Angular, ASP.NET Core, WCF ERP and SQL Server visible in a single persistent diagram. Continuously loop the first import and repeated import. Show only a short title and a concise sentence for the active operation. Identify the simulation. Keep supporting contract details in optional notes.

- Send the REST request, normalize the external ID and check for an existing order.
- On a miss, request SOAP, receive and validate XML, then commit the header and lines together. Return HTTP 201 Created with JSON.
- Repeat the import, read the stored snapshot and return HTTP 200 OK without another SOAP call or database write.

Show the current operation and total as Step 01 / 10. Each operation advances automatically after 30 seconds of active playback. This interval is a presentation aid. The presenter can advance manually at any time. The luminous particle completes five traversals in the operation's direction, restarting from its origin each time. Show remaining time with a subtle progress bar. Hover over the explanatory text or bar to freeze movement and time together. Resume at the same position on leave. Provide compact previous and next operation arrows and a keyboard- and touch-accessible pause/resume control. Manual selection immediately restarts the full interval and particle sequence. These controls are local to the flow. Respect reduced motion.

### Agentic Development

One continuously animated diagram connects the human owner and AI technical mentor, AI Coordinator, specialized AI implementation agents, isolated Git worktrees, independent review, automated tests, pull requests and CI. Accurately credit substantial AI implementation, human governance and verified integration.

### Results & Next Steps

Summarize the delivered local MVP, real SOAP integration, transactional persistence, tests and CI. Distinguish conditional, deferred public hosting evaluation and production security and feasibility checks.

## 5. Supporting information

Retain useful secondary details in presenter notes, including the verified fixture, Gateway boundaries, domain and SQL safeguards, governance, historical test and CI evidence with revisions, and deployment gates. Use the published contracts, implementation and MVP evidence as the basis for these details.

## 6. Simulation and technical accuracy

All Architecture Explorer animations must be frontend-only educational simulations.

The presentation must not:

- Import real orders.
- Write to SQL Server.
- Invoke WCF.
- Require credentials.
- Depend on the availability of the backend.
- Present simulated activity as live telemetry.

Clearly identify simulated flows and illustrative payloads.

The existing Orders workspace must continue using the real Gateway API.

If any discrepancy exists between this specification, approved documentation, and the implementation, report it before making an architectural or factual change.

## 7. Technical constraints

- Preserve the existing Angular and TypeScript stack.
- Prefer native Angular capabilities, SVG, CSS, and TypeScript.
- Do not introduce animation libraries or additional runtime dependencies without owner approval.
- Do not create a separate frontend application.
- Do not change the Gateway, WCF service, SQL schema, API contracts, or acceptance criteria of the completed MVP.
- Do not modify the running demonstration environment.
- Do not introduce external tracking, external services, paid assets, or network-dependent presentation content.
- Respect reduced-motion preferences.
- Ensure animations can be paused and reset.
- Clean up animation timers, subscriptions, and event listeners when navigating away.
- Maintain keyboard accessibility, visible focus, readable contrast, and meaningful accessible labels.

## 8. Acceptance criteria

AC-011-01: The existing Orders workspace remains functional and accessible.

AC-011-02: The Architecture Explorer is accessible through application navigation.

AC-011-03: All four approved sections fit their respective presentation screens and use accurate English content.

AC-011-04: The first-import and existing-order scenarios run as one automatic loop in a persistent diagram.

AC-011-05: Transactions, concurrency, failure handling, and security decisions are explained visually and accurately.

AC-011-06: The Agentic Development section faithfully represents the documented development process and verified historical evidence.

AC-011-07: The Results & Next Steps section clearly distinguishes implemented local infrastructure from deferred hosting options.

AC-011-08: Four-section navigation and fullscreen work. Flow-only controls support complete manual operation playback, a remaining-time bar, synchronized hover pause/resume and manual pause/resume.

AC-011-09: The presentation works without a running backend and does not issue order-import or other backend requests.

AC-011-10: The interface is readable at desktop presentation resolutions and usable on narrow screens.

AC-011-11: Keyboard navigation and reduced-motion behavior are verified.

AC-011-12: Existing frontend tests continue passing, and focused tests cover new presentation behavior.

AC-011-13: The production frontend build succeeds using the pinned toolchain.

AC-011-14: No unauthorized backend, infrastructure, dependency, or contract changes are introduced.

AC-011-15: The owner receives one screenshot of each of the four sections and one of Orders and can review the complete interactive presentation before publication.

## 9. Verification and handoff

The implementation agent must:

- Inspect the existing application before modifying it.
- Use the pinned Node.js and npm versions.
- Implement the feature within the assigned worktree.
- Run relevant frontend builds and automated tests.
- Verify navigation, animation controls, fullscreen behavior, reduced motion, and responsive layouts in a browser.
- Verify the presentation independently of backend availability.
- Exercise the redesigned operational dashboard, including its error and retry states. Use isolated or intercepted responses to protect the running demonstration and its database. Identify simulated evidence.
- Provide only the five final screenshots. Keep the earlier evidence intact. Record the loop, hover, manual controls, accessibility and responsive checks.
- Report changed files, commands, test results, limitations, and unresolved discrepancies.
- Release the worktree to the Coordinator for independent review.

The Coordinator should preserve the approved specification in:

`docs/specifications/eig-011-architecture-explorer.md`

Update affected project documentation as appropriate without changing the completed MVP acceptance criteria.

No commit, push, pull request, merge, deployment, paid service, or destructive operation is authorized by this implementation specification.

Stop after implementation, verification, and review handoff. Await the owner's visual and technical acceptance.

## 10. Out of scope

- Video production.
- Music or audio generation.
- Narration scripts.
- Public hosting.
- Backend extensions.
- Production monitoring.
- Additional ERP functionality.

The approved increment covers the interactive presentation and visual unification of the existing Orders workspace.
