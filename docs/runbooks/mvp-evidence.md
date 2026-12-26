# Local MVP verification evidence

| Criteria | Observed evidence |
| --- | --- |
| AC-01 | Windows IIS Express hosted the genuine WCF endpoint. EIG-010 verified 16 PowerShell SOAP cases and the independent .NET 10 client. The production Gateway HTTP handler later passed both live WCF success and typed-fault cases. |
| AC-02–AC-05 | The actual Gateway imported SO-1001 with HTTP 201 and a Location, returned the identical snapshot with HTTP 200, read detail and stable pages, and obtained one 201 and one 200 in the concurrent SO-1002 test. Malformed and missing IDs had their specified distinct responses. |
| AC-06 | Actual Gateway replayed a persisted order when ERP was unavailable. A fresh import returned safe 503 and the persistent count did not change. The Gateway suite covers invalid SOAP, oversized responses, timeouts and safe error classification. |
| AC-07–AC-08 | Eleven tests passed on real SQL Server 2022 Developer with normal TLS validation. They covered forced item-insert failure and rollback, uniqueness, constraints, exact decimals, timestamps, consistent pagination, contention, uncertain commit and cancellation versus timeout. SQL commands use parameters and scoped identities. |
| AC-09 | The gateway regression suite verifies structured phase, duration, status and correlation ID. The real unavailable-ERP case returned a correlation ID consistent with safe diagnostics. The final API composition suppresses transport exception logging in favor of the safe failure category. |
| AC-10 | Local verification passed 104 Gateway unit tests, two production-handler WCF cases, eleven SQL tests and five Angular tests. GitHub Actions defines Windows WCF, Gateway, SQL Server and Angular jobs without a deploy step. Consult the reviewed PR checks for hosted results. |
| AC-11 | [Local runbook](local-mvp.md), the reproducible empty-schema helper and [frontend setup](../../src/Web/README.md) document the validated environment, script order, runtime identity and fixtures. |
| AC-12 | Chrome 151 at a 375 px viewport exercised the real Angular to Gateway to WCF and SQL flow. The browser imported SO-1003, repeated it, opened persisted SO-1002, showed safe SO-9999 details and retried. Keyboard operation and absence of horizontal overflow were verified. |
| AC-13 | The local runbook explains the architecture and safe diagnostic sequence. The [SQL guide](../../database/README.md) explains test isolation and why each real SQL test run needs a fresh database. |

The automated SQL and browser tests use fictional data. Local databases are retained for inspection. Use a fresh dedicated database if a first import must return HTTP 201 again. Public hosting is a separate project milestone.
