# Task backlog

The integration coordinator maintains this register. Planned tasks require explicit owner authorization and resolution of applicable proposed decisions before implementation. Ownership below is proposed for future increments. A row describing a milestone may be split into smaller tasks with separate branches and worktrees before assignment.

| ID | Task | Depends on | Responsible role | Status | Acceptance evidence |
| --- | --- | --- | --- | --- | --- |
| EIG-000 | Initialize repository and document workflow | — | Integration coordinator | Complete | Initial local commit on main, root documentation and ignore rules verified, with a single integration worktree and no application files. |
| EIG-001 | Prove Windows WCF interoperability | EIG-000, SOAP PoC scope approval | Agent 01 — Legacy ERP | Planned | Actual Framework 4.8 service under IIS/IIS Express, observed WSDL and deterministic synthetic SOAP round-trip. |
| EIG-002 | Define and verify SQL Server schema and ADO.NET persistence | EIG-000, EIG-001 before implementation starts, approved schema and repository interface | Agent 02 — Database | Planned | Versioned schema, parameterized queries, unique ExternalId, atomic rollback and concurrent duplicate recovery tested on real SQL Server. |
| EIG-003 | Implement gateway domain, orchestration and API | EIG-001, approved business rules and REST/adapter/repository contracts | Agent 03 — Gateway | Planned | Verified domain invariants, SOAP/XML mapping and faults, import/list/detail behavior and lightweight liveness. Use approved interfaces to coordinate parallel persistence work. |
| EIG-004 | Integrate and verify backend | EIG-001, EIG-002, EIG-003 | Integration coordinator | Planned | Real WCF to Gateway to SQL Server flow verifies 201/200, no duplicate or partial writes, reads, safe failure mapping and correlation. |
| EIG-005 | Build Angular demo | EIG-004 | Owner assigns before start | Planned | Import/list/detail, loading/success/existing/failure/empty states, responsive keyboard-operable UI and only REST access. |
| EIG-006 | Verify local MVP and reproducible setup | EIG-004, EIG-005 | Integration coordinator | Planned | Document observed evidence for AC-01 through AC-13 and verify setup with synthetic fixtures. |
| EIG-007 | Set up platform-specific CI | Validated build/test commands for each component | Owner assigns before start | Planned | Independent Windows legacy, gateway, real SQL Server and Angular checks with observed results. |
| EIG-008 | Validate optional public demo | EIG-006, provider, security, cost and deployment approvals | Owner assigns before start | Conditional | Resolve provider compatibility and safeguards, verify real public smoke tests for AC-14 before claiming deployment. |
| EIG-009 | Publish repository to GitHub | EIG-000, owner approval of repository owner and visibility, remote creation and push | Integration coordinator | Pending approval | Approved GitHub repository and initial main published after authorization. |
