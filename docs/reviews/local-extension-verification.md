# Local verification of the post-MVP extensions

Base revision: 0a090fd95e95ed25d39d003031e83bb6f98d2858. The [accepted MVP evidence](../runbooks/mvp-evidence.md) describes the earlier integrated stack. The checks below cover the extension candidate and its local setup separately.

## Architecture Explorer

The final frontend matched all 24 inputs of the reviewed source manifest. With Node 26.7.0 and npm 12.1.0, the production build and all eight frontend tests passed. Five tests cover the existing Orders client. Three cover Explorer behavior.

The four-section review in Edge covered navigation, fullscreen, keyboard, touch, reduced motion and responsive layout. It made zero Explorer requests to the backend. The later connection and timing review verified bidirectional particles, the operation counter, 30-second progression, repeated traversals, hover and manual pause/resume. It measured the first transition in real time and exercised all ten operations and wraparound with accelerated completion. Orders browser checks used intercepted fixtures for the frontend and left the real demo database untouched. [EIG-011 specification](../specifications/eig-011-architecture-explorer.md)

The five-minute presentation target depends on the owner's narrated rehearsal with the live Orders segment.

## Demo reset and local integration

The reset was verified on a disposable enrolled SQL Server Developer database over validated TLS. A populated reset emptied both tables and a second reset succeeded. Cancellation preserved rows. System and development targets and an unmarked database were refused. A deliberate SQL error after item deletion rolled back both table changes. The checks also confirmed preservation of schema metadata, indexes, identity counters, users and grants. [Demo reset procedure](../runbooks/local-mvp.md#reset-between-rehearsals)

From a clean copy of the published base plus the candidate files, the WCF Release build and nine monetary checks passed. Gateway Release built and 104 unit tests passed. Local dependency caches were reused. A separate backend rehearsal started WCF from the installed IIS Express template and launched the Gateway through the repository-relative script. It used a disposable demo on the existing trusted local SQL instance. The real flow produced 201 on first import, 200 on replay, one of each for concurrent imports, persisted reads and distinct safe errors. [Gateway launcher](../../database/local/Start-DemoGateway.ps1) · [Writing smoke check](../../tests/IntegrationTests/EndToEnd/Invoke-BackendSmokeTests.ps1)

The latest pre-extension [GitHub Actions run](https://github.com/MorriganDM/enterprise-integration-gateway/actions/runs/52003459324) passed its Windows, Gateway, SQL and Angular jobs on the reviewed documentation PR head. Extension CI is a separate check on the eventual publication PRs.

## Fresh SQL setup check

On a separate SQL Server 2022 Developer Compose instance, the documented OpenSSL recipe produced the development CA and a leaf certificate that verified for 127.0.0.1. The Compose configuration used the pinned image, separate volumes and an alternate loopback port to preserve the existing environment. A SQL client authenticated with the new CA and reported an encrypted session. A new disposable database accepted the versioned schema and demo marker. Orders and OrderItems both contained zero rows. The verification container was stopped.

The fresh check kept the new CA inside the disposable container. Interactive Windows trust import and full dependency downloads on a blank machine were outside this check. The repository Gateway launcher and current-user DPAPI provisioning path were exercised separately against the existing trusted local SQL environment, as recorded above.
