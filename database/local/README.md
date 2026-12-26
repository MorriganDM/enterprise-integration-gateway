# Local SQL Server development environment

This Compose project provides the local SQL Server 2022 Developer instance used by EIG. It binds SQL Server to IPv4 loopback only (`127.0.0.1:14333`) and stores database files in the named Docker volume `eig-sql-dev-data`. The TLS bootstrap service copies the server certificate and private key from an external, read-only host directory into the dedicated `eig-sql-dev-tls` volume; SQL Server mounts that volume read-only.

This runbook starts, stops, and verifies the SQL Server environment. It does not create databases, apply a schema, or reset data. The provisioned development database target is `EIG_Dev`; future integration tests must use a separate disposable database named `EIG_Test_<run-id>`.

## Prerequisites and local configuration

- Docker Desktop is installed and running with its Linux x86-64 engine and Docker Compose available.
- `sqlcmd` is installed on Windows.
- Store the external local Compose environment file at `%LOCALAPPDATA%\EIG\SqlServer\eig-sql-dev\compose.env`. Keep it outside Git and restrict access to the current Windows user and `SYSTEM`.
- That file supplies `EIG_SQL_IMAGE`, `EIG_SQL_TLS_SOURCE`, `EIG_SQL_CONFIG`, and `MSSQL_SA_PASSWORD`. Keep the SQL password out of shell history and command arguments. `EIG_SQL_TLS_SOURCE` must point to the local directory containing `server.pem` and `server.key`; `EIG_SQL_CONFIG` must point to this directory's `mssql.conf`.
- The approved image reference is `mcr.microsoft.com/mssql/server:2022-CU28-GDR1-ubuntu-22.04@sha256:aa8b3d8c1fcfbc2613c30c9f47df4cdb83cca7d1af3793809be23d9268dc8aff` (`linux/amd64`). Keep the tag and digest together so the source release is recognizable and the pulled content is immutable.
- The local development CA and SQL Server leaf certificate are managed outside the repository. The leaf certificate must cover the hostname used by the client, including DNS `localhost` and IP `127.0.0.1`; do not work around a certificate error by disabling verification.

From the repository root, prepare reusable PowerShell arguments:

```powershell
$repoRoot = (git rev-parse --show-toplevel).Trim()
$envFile = Join-Path $env:LOCALAPPDATA 'EIG\SqlServer\eig-sql-dev\compose.env'
$composeFile = Join-Path $repoRoot 'database\local\compose.yaml'
$composeArgs = @('--project-directory', $repoRoot, '--env-file', $envFile, '-f', $composeFile)
```

The environment file is intentionally not included in this repository. Compose interpolates its values when it reads `compose.yaml`; never print the resolved Compose configuration because it contains the SQL bootstrap password.

## Start and stop

Validate that the external variables resolve and the Compose model is valid, then start the SQL Server service:

```powershell
docker compose @composeArgs config --quiet
docker compose @composeArgs up -d
```

`up -d` reuses the named volumes. To stop SQL Server while retaining the database and TLS files:

```powershell
docker compose @composeArgs stop sqlserver
```

Run the same `up -d` command to start it again. Do not use `down --volumes`, `volume rm`, or volume-pruning commands for routine shutdown; those operations can remove persistent database or TLS data. Do not remove either named volume as a troubleshooting step.

## Verify container and SQL readiness

Check the Compose service state and the loopback-only port mapping:

```powershell
docker compose @composeArgs ps
```

If the service is still starting or has exited, inspect only the SQL Server service log:

```powershell
docker compose @composeArgs logs --tail 100 sqlserver
```

Then use `sqlcmd` to make an authenticated connection as the runtime identity and execute a minimal query against the existing development database:

```powershell
sqlcmd -S 'tcp:127.0.0.1,14333' -d EIG_Dev -N -U EIG_GatewayRuntime -Q 'SET NOCOUNT ON; SELECT 1 AS Ready;'
```

`sqlcmd` prompts for the password because `-P` is omitted. `-N` requests encryption. Do not add `-C`: leaving it out preserves normal server-certificate validation. A successful check returns `Ready` with value `1`.

To verify the SQL Server edition separately, use the provisioning identity against `master`:

```powershell
sqlcmd -S 'tcp:127.0.0.1,14333' -d master -N -U EIG_Provisioner -Q "SET NOCOUNT ON; SELECT CAST(SERVERPROPERTY('Edition') AS nvarchar(128)) AS Edition, CAST(SERVERPROPERTY('ProductVersion') AS nvarchar(128)) AS ProductVersion;"
```

The reported edition should be Developer. Both checks use the same TLS-validated loopback endpoint as the gateway. Do not put either password in a command line or use a trust-server-certificate bypass.

## Security and data handling notes

- `compose.yaml` passes the SQL bootstrap password to the SQL Server container through its environment because the official SQL Server image requires it. The value is not stored in the repository, but a local Docker administrator can inspect container configuration; protect the external environment file and Docker access accordingly.
- The one-shot TLS bootstrap runs as container root to install the leaf files with SQL Server-readable ownership and restrictive file permissions. Its host certificate directory is mounted read-only. The SQL Server service receives only a read-only mount of the dedicated TLS volume.
- `mssql.conf` forces TLS 1.2 and encrypted SQL connections. The host port is explicitly bound to `127.0.0.1`, not all network interfaces.
- Use `EIG_Provisioner` only for approved database provisioning work and `EIG_GatewayRuntime` for application connections. Do not use `sa` as the gateway identity.
- Keep `EIG_Dev` separate from each `EIG_Test_<run-id>` database. Any future test cleanup must target only the exact disposable database created by that test run; this runbook contains no database cleanup command.
- SQL Server readiness is proven by an authenticated SQL query, not by container state alone. No schema or migrations are applied by this runbook.
