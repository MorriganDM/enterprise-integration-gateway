# EIG-013 local automation verification

## Scope and baseline

Owner-authorized Windows setup and demo lifecycle. Baseline [03f347d](https://github.com/MorriganDM/enterprise-integration-gateway/tree/03f347df48a7978f045e93a00c4c5e852b906587), branch `feat/setup-automation`. The existing service architecture, business logic, contracts, frontend design and published demo reset safeguards are unchanged. The SQL plumbing accepts an alternate loopback port while keeping the existing defaults. The direct WCF hold command keeps its bounded default.

The execution used an isolated sibling worktree initially clean and on the published baseline. Windows already had Visual Studio/MSBuild, IIS Express, .NET SDK 10.0.405, Node 26.7.0, npm 12.1.0, Windows PowerShell 5.1 and PowerShell 7.7.0. This is clean-checkout evidence on an existing Windows installation. A completely new Windows machine was not tested.

## Observed checks

| Check | Command or method | Result |
| --- | --- | --- |
| Script parsing and whitespace | PowerShell AST parser over changed/new PowerShell files and `git diff --check` | Passed. |
| Initial setup preflight | `pwsh -NoProfile -File .\scripts\Setup-Eig.ps1` | Tool discovery passed. Docker Desktop's `desktop-linux` engine was unavailable. Setup stopped before creating the local profile or reaching its prompts. |
| Fresh frontend dependency restore | `npm.cmd ci --offline --no-audit --fund=false`, then `npm.cmd ci --no-audit --fund=false --fetch-retries=0 --fetch-timeout=20000` in `src/Web` | Offline attempt lacked a cached archive. Network-enabled attempt restored 289 locked packages. npm reported that four package install hooks were blocked by the configured allowlist. No hook exceptions were introduced. |
| Frontend build and tests | `npm.cmd run build`, `npm.cmd test` in `src/Web` | Production build passed. 8 tests passed. |
| Standalone Explorer and owned-process cleanup | Angular CLI `ng.js serve --host 127.0.0.1 --port 4310` from a temporary supervisor with the candidate's Job Object and HTTP readiness helper. GET `/architecture`, followed by a stop request with `Stop-EigSession`. | HTTP 200 with backend absent. Verified the listener belonged to the process job. Confirmed supervisor exit, Angular child exit, port release and removal of the test session journal. |
| Repeated stop | `pwsh -NoProfile -File .\scripts\Stop-Eig.ps1` twice with no active session | Both returned without modifying resources. |
| Real Windows WCF build and holder | MSBuild `src\LegacyERP\LegacyERP.csproj /m /p:Configuration=Release /p:UseSharedCompilation=false /nologo`, then `Hold-LocalWcf.ps1 -UntilStopped` with an isolated evidence directory. GET `LegacyOrderService.svc?wsdl`, then create the holder's stop marker. | Release build passed with no warnings/errors. An initial sandboxed host launch did not initialize IIS Express. The permitted local loopback run returned WSDL HTTP 200 with the real order operation. The stop marker shut down the holder and its exact child PID. |
| Gateway build from empty output | `dotnet build Gateway.sln -c Release` | Restore and compilation passed with no warnings/errors. Unchanged Gateway and SQL integration test suite results are reused from the [published CI](https://github.com/MorriganDM/enterprise-integration-gateway/actions/runs/52261871971). |
| Generated certificate and preserved inputs | Call the candidate certificate generator in a temporary directory. Load the CA and leaf with its key, build a CustomRootTrust chain with the server-authentication policy, verify IP and DNS SANs, and call the generator again. | Verified the chain, matching private key and hostnames 127.0.0.1 and localhost. Demonstrated input reuse and confirmed the generated root was absent from the Windows trust store. |
| Default and isolated Compose configuration | `docker compose --env-file <temporary-input> -f .\database\local\compose.yaml config --quiet`, followed by `config --format json` with synthetic project/volume values. | Both configurations parsed. Verified isolated project and volume names and publication of only 127.0.0.1 on the selected SQL port. No SQL container was started. |

## Live lifecycle acceptance

The owner authorized a fresh isolated profile on the existing Windows installation with the local Docker Desktop Linux x64 engine running. The setup generated its own CA and SQL leaf. Before confirming trust, the review matched the prompt to the profile's newly generated CA, checked the leaf key and DNS/IP names, and verified the server-authentication chain with custom-root validation. After confirmation, the root was present in `CurrentUser\Root` and absent from `LocalMachine\Root`. SQL Server Developer terms were explicitly accepted for this profile.

| Step | Command or observation | Result |
| --- | --- | --- |
| Setup and recovery | `pwsh -NoProfile -File .\scripts\Setup-Eig.ps1` | The first run completed the builds and stopped before SQL creation. In PowerShell 7.7, a PowerShell null passed to the environment API became an empty string, shadowing the external Compose password. After the script explicitly removed the variable and preserved its original value on exit, rerunning setup reused the existing profile, CA and build outputs. Compose created separate volumes and SQL on `127.0.0.1:14334`. The certificate-validated SQL probe, scoped DPAPI provisioning and schema application passed. Orders and OrderItems both started at zero. |
| Start and import | `pwsh -NoProfile -File .\scripts\Start-Eig.ps1 -NoBrowser`, followed by two POSTs to `http://127.0.0.1:4200/api/orders/import/SO-1001` | WCF metadata, Gateway reads and the Angular proxy were ready. The Gateway recorded 201 and 200. One order with ID 1 and two items was persisted. No run ID, endpoint or credential was entered at startup. |
| Stop and restart | `pwsh -NoProfile -File .\scripts\Stop-Eig.ps1`, then `Start-Eig.ps1 -NoBrowser` | The session released ports 4200, 5070 and 5180, stopped its own SQL container and retained both volumes. Restart returned the same persisted order and items without rerunning setup. |
| Reset and restart | After stopping, run `pwsh -NoProfile -File .\scripts\Reset-Eig.ps1` and enter the exact confirmation for the displayed demo target. Then run `Start-Eig.ps1 -NoBrowser`. | The reset committed and verified Orders=0 and OrderItems=0. The restarted Angular proxy returned an empty list. The next two POSTs returned 201 with `Location: /api/orders/2` and 200 with the same snapshot. The detail matched the import, the list contained a single order and the identity advanced from 1 to 2. |

The initial Docker stop reached exit 137 after Docker sent SIGTERM to the launcher and then SIGKILL. The pinned image ran the SQL watchdog as a child of PID 1, consistent with [the SQL Server container issue](https://github.com/microsoft/mssql-docker/issues/968). Stop now targets that single watchdog inside the verified demo container and waits for a bounded, normal exit. The follow-up check saw the SQL Server log record an orderly stop and the container exit with code 0.

The final browser check ran `pwsh -NoProfile -File .\scripts\Start-Eig.ps1 -FrontendPort 4310 -GatewayPort 5071` with browser opening enabled. Chrome opened Orders at `http://127.0.0.1:4310/` automatically and rendered the empty workspace. The test tab was closed and `Stop-Eig.ps1` released the test ports and stopped SQL with exit code 0.

The observed lifecycle is reproducible using the [automation runbook](../runbooks/local-automation.md) on the tested Windows host. A completely new Windows installation and a forced interruption during SQL provisioning were not exercised. Recovery was verified after an actual failure before SQL creation. The [local EIG-012 evidence](local-extension-verification.md) covers cancellation, unauthorized targets and transactional rollback in the unchanged reset mechanism.

The owner accepted EIG-013 with these limits. The cleanup reset left the dedicated database empty, and the final stop retained the database and both volumes. The checks used only the new demo profile and test data. Existing worktrees, databases, volumes and credentials were preserved.
