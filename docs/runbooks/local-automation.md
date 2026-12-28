# Automate the local EIG demo

The Windows lifecycle scripts create a dedicated SQL Server Developer Compose project and a demo database for each checkout. Run the commands from the repository root under the same Windows account. Use the [manual runbook](local-mvp.md) for individual components, test commands and older manually provisioned databases.

## Prerequisites

| Requirement | What to install or enable |
| --- | --- |
| Windows on x64 | A Windows 11 x64 system supported by [Docker Desktop](https://docs.docker.com/desktop/setup/install/windows-install/), hardware virtualization, WSL 2 and its Linux containers engine. Allow at least 8 GB system RAM and space for the SQL image, Docker volumes, build tools and restored dependencies. |
| Git | [Git for Windows](https://git-scm.com/install/windows), visible on PATH. |
| PowerShell | [PowerShell 7.4 or later](https://learn.microsoft.com/powershell/scripting/install/install-powershell-on-windows) for orchestration and certificate generation. The included Windows PowerShell 5.1 runs the DPAPI credential and WCF scripts. Use `pwsh` for the four public entry points. |
| Visual Studio | [Visual Studio or Build Tools](https://visualstudio.microsoft.com/downloads/). Select **ASP.NET and web development** in Visual Studio, or **Web development build tools** in Build Tools. Include MSBuild, the .NET Framework 4.8 Targeting Pack and IIS Express. |
| .NET | [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0), selected through [global.json](../../global.json) (baseline SDK 10.0.405). |
| Frontend | [Node.js 26.7.0](https://nodejs.org/download/release/v26.7.0/), npm 12.1.0 and a current browser with JSON reviver source support for precise numbers. |
| Docker | Docker Desktop with local Linux x64 engine and Compose v2. Start Desktop and review its license separately. Use the default desktop-linux context, or pass `Setup-Eig.ps1 -DockerContext default` for the local default named pipe. |
| Network and permissions | First-time image and dependency restoration need registry access. The Windows account needs Docker access and permission to manage its own trusted roots. Use an account with no pre-existing EIG configuration to exercise the fresh setup path. |

## First setup

Run the commands in the [README](../../README.md#full-integration-demo). Setup checks the installed tools and Docker engine before creating the checkout profile. Review the SQL Server Developer Edition terms and enter **ACCEPT SQL SERVER** when requested. Then review the generated CA subject, thumbprint and file location before entering **TRUST**. Windows may show its own confirmation. Decline either prompt to stop; rerun setup when ready. OpenSSL is unnecessary for this path.

Setup generates a dedicated CA and a leaf certificate for 127.0.0.1 and localhost. It places the leaf and key in the isolated Compose volume, and trusts the CA only in the current user's root store. The temporary CA signing key exists in process memory and is never exported. Preserve the host-side key, approved trust, credentials and volumes. The demo leaf expires after 90 days and the CA after 365 days. Consult recovery before expiration rather than bypassing validation.

The Compose project receives its bootstrap password through a private local environment file. Docker administrators can inspect container environment values and must be trusted. The Gateway uses only its scoped DPAPI runtime credential. Changing Windows users breaks credential access and may change trust. Keep private profile files, logs and credentials out of Git and external attachments. Use [local-sql.md](local-sql.md) for the standalone SQL environment.

Builds restore required dependencies, compile Windows WCF and the Gateway in Release, and build Angular. The initial database receives the versioned schema and is verified empty. SQL readiness requires an authenticated connection with TLS validation, after at most roughly 90 seconds of retrying. SQL publishes only on 127.0.0.1, using a port in 14334–14359. The automation leaves the standalone SQL configuration and port 14333 available for older workspaces.

## Start, rehearse and stop

Start opens Orders after WCF metadata, the Gateway read-only SQL query, Angular and its API proxy respond successfully. Default frontend and Gateway URLs are http://127.0.0.1:4200/ and http://127.0.0.1:5070/. WCF selects an available port in 5180–5199 and prints the active endpoint. The [Architecture Explorer](http://127.0.0.1:4200/architecture) can also run with Angular alone.

If the default frontend or Gateway ports are already occupied, choose distinct free ports, for example:

    pwsh -NoProfile -File .\scripts\Start-Eig.ps1 -FrontendPort 4310 -GatewayPort 5071

Add `-NoBrowser` for an unattended readiness check. The generated proxy follows the selected Gateway port. Use the printed Orders URL in a supported browser. During an automated demo, WCF stays up until the session stops. Direct calls to the test holder retain its default 55-minute limit.

Import SO-1001 in Orders and check 201 Created and Location in the browser Network panel. Import SO-1001 again and check 200 OK and the same persisted snapshot. SO-1002 and SO-1003 are other fixtures. SO-9999 produces a safe not-found response with a correlation ID. The Explorer illustrates the behavior through educational animations.

Stop with `Stop-Eig.ps1`, preserving the database, volumes, certificates and credentials. The Windows process job contains only the session supervisor and its descendant WCF, Gateway and Angular processes. Stop checks that the supervisor process ID still matches its creation time. It stops SQL only if the same owned container was started by this operation. An already running SQL container is left available. A second stop is safe.

## Reset between rehearsals

Stop the demo and allow outstanding imports to finish. Run `Reset-Eig.ps1` from the same checkout. It uses the saved demo identity and temporarily starts the owned SQL container if necessary. Check the printed target and type **RESET** followed by a space and the exact database name to delete its imported orders. Any other response cancels. The reset preserves schema, constraints, indexes, identities, users and permissions, and checks both tables are empty. See the [standalone reset runbook](local-mvp.md#reset-between-rehearsals) for safeguards and transaction recovery.

## Recover or troubleshoot

- **Docker unavailable.** Start Docker Desktop, wait for its local Linux engine, then run `docker info` and `docker compose version`. Resolve WSL 2, virtualization, Docker access or registry errors before rerunning setup. The automation will refuse a remote Docker endpoint.
- **License declined, CA declined or build interrupted.** Rerun setup under the same user from the same checkout. Accepted SQL terms and generated input files are reused. Only trust the exact certificate shown. The browser and services are never opened by setup.
- **TLS trust or expiration.** Confirm the profile CA is valid and trusted in the current Windows account. Keep certificate validation enabled. If the setup inputs are lost or the certificate has expired, preserve the original profile and use a new checkout to generate a separate, explicitly trusted demo. The scripts do not rotate existing certificates or remove trust automatically.
- **Interrupted database provisioning.** Rerun setup. It verifies the actual enrollment, scoped credentials and schema before reusing a run. If the pending run cannot be resumed safely, it retains its partial database, identities and files, records the old run in the profile and reserves a new identity. Setup refuses to replace a previously completed database that fails its verification.
- **Interrupted start, port conflicts or failed service.** Run stop, inspect the local session log folder printed on startup failure, and start again. Check port conflicts before relaunch. If SQL cleanup was interrupted during setup, rerun setup first. Avoid removing or recreating containers, volumes or databases as a troubleshooting step.
- **Dependency restore blocked.** Check access to NuGet, the npm registry and the Microsoft container registry, as applicable. Rerun setup after restoring access. Use the lockfile and configured .NET SDK; no local downloads, private package settings or tool paths are committed.
- **Files moved or another account used.** The profile is keyed to the current checkout path and Windows user. Use the original checkout/account to resume its active session. A new checkout receives its own profile; it does not adopt the old database.

The profile and session logs live beneath `%LOCALAPPDATA%\EIG\Automation`. The existing runtime and provisioner credentials remain under `%LOCALAPPDATA%\EIG\SqlServer\tests`. The documented setup is a local development workflow. Public hosting remains deferred.
