# Enterprise Integration Gateway

A local demonstration of integration between a Windows legacy ERP and a modern web application. The demo imports fictional sales orders from a real .NET Framework 4.8 WCF service, validates them in an ASP.NET Core .NET 10 gateway, stores orders and lines transactionally in SQL Server 2022, and reads the persisted records from Angular.

```text
Angular  →  Gateway REST  →  Windows WCF SOAP
                  |
                  └────────→ SQL Server / ADO.NET
```

## Run the demo

Follow the [local setup and rehearsal guide](docs/runbooks/local-mvp.md), then the [Angular instructions](src/Web/README.md). Start with a fresh isolated SQL database. Use `SO-1001` to show a first import and repeat the same ID to show the existing record. Open the order detail to inspect item order, BRL values and UTC dates. Use `SO-9999` to demonstrate a safe not-found error with a correlation ID.

The development services use loopback. Deployment is outside this MVP.

## Engineering and verification

- [SOAP contract](docs/contracts/legacy-orders/v1/README.md) and [REST contract](docs/contracts/gateway/v1/openapi.yaml)
- [SQL schema and test procedure](database/README.md)
- [Acceptance criteria](PROJECT_PLAN.md#13-acceptance-criteria) and [local verification evidence](docs/runbooks/mvp-evidence.md)

The gateway enforces bounded XML and exact money validation before any write. SQL uses parameterized ADO.NET commands, a named unique constraint and one transaction for the order and its lines. The first valid commit wins. A repeat or concurrent loser returns the original persisted snapshot.
