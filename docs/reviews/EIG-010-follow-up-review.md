# EIG-010 follow-up review

**Disposition: runtime verification passed. Recommend withholding formal acceptance and the implementation PR until the documented reproduction procedure is executable and loopback-only.** This follow-up supplements the [original independent review](EIG-010-independent-review.md). The service and client were verified from a disposable copy of `feat/legacy-wcf` at `47f6ffd`. No implementation worktree was changed.

## Reproduced and inspected evidence

| Check | Result |
| --- | --- |
| Release builds | Windows MSBuild 18.13.1.56102 built the .NET Framework 4.8 service. SDK 10.0.405 built the `net10.0` client. Both succeeded with zero warnings and errors. |
| IIS Express | A disposable config contained exactly one loopback binding on 18081. The independent harness probed the port, observed IIS Express URL registration, activated the .svc, stopped only its own host in cleanup and verified the port was free afterwards. The two runs used PIDs 21928 and 25492. Neither ran the broken runbook blocks as written. |
| PowerShell and BCL client | 16 PowerShell live cases and both independent .NET 10.0.16 cases passed with exit 0. SO-1001 returned HTTP 200 (639 bytes); SO-9999 returned HTTP 500 with the typed detail (387 bytes). |
| Money validation | All nine directed cases passed. The implementation validates range, checks exact representability at scale four by equality without changing the input, guards the computed sum and compares it exactly. Three submitted UnitPrice rejection cases also use an invalid TotalAmount, so the total guard can mask a price regression. The Coordinator independently repeated negative, fifth-decimal and above-maximum UnitPrice with valid zero TotalAmount and asserted the actual item guard. All three passed. |
| Captures | Both WSDL files and the two XSD files returned HTTP 200. All four matched the follow-up capture text after substituting the endpoint port. Both XSDs also matched the original captures by hash. The recorded synthetic requests and 200/500 envelopes preserved the approved wire shapes. Redact local paths, accounts, machine headers and unrelated listener details from evidence intended for publication. |
| Untracked and ignored files | All 18 untracked files were inspected by path and checked individually with `git diff --no-index --check -- NUL <path>`. No whitespace diagnostics were reported. Twelve files are implementation/test/docs candidates and the six files under `ObservedMetadata` are historical raw evidence. Ignored bin/obj outputs were present and are excluded. The ordinary index was empty. |

## Blocking handoff findings

The **published runbook would not reproduce the run as written**. The PowerShell parser detected an unescaped apostrophe in the selected-site bindings error message, which breaks the host block, and a separate invalid `$Id:` interpolation in the evidence helper. The intent of replacing all bindings and retaining the process object in a finally block is sound. The checked-in examples still need the following focused fixes:

1. Provide a single pasteable verification sequence, or unambiguous callable blocks, that parses in Windows PowerShell 5.1 and invokes both evidence captures inside the owned host lifetime. Quote the IIS config path so spaces are supported. Use an exclusive loopback port probe, capture the owned host's URL registration before requests and retain the process object for cleanup. Keep the host process ID and the temporary paths scoped to this invocation.
2. Keep metadata and evidence requests on the intended literal loopback endpoint with proxy use and redirects disabled, bounded timeouts and capped response reads (256 KiB for SOAP). The current capture helper uses unbounded CopyTo and does not explicitly disable redirects or set finite task-level timeouts. Generate safe XML with the fixed synthetic IDs and describe the recreated request header artifact accurately. Protect cleanup and verify the temporary path before deleting it.
3. Fix the three UnitPrice test cases so TotalAmount is independently valid and the intended item-validation branch is asserted. Preserve all fixtures, existing suites and wire contracts. Reparse the runbook blocks, run its actual procedure against loopback and report the rerun. Do not publish the raw transcripts, headers, paths or host configuration.

## Metadata recommendation

The follow-up folded the service, contract and types into the EIG namespace in the root WSDL, with the SOAP binding in the imported `tempuri.org` WSDL. The binding document imports the root. The four-document graph is resolvable and the cycle is a metadata layout issue, not a SOAP request/fault change.

.NET Framework's native `WsdlImporter` loaded either complete capture set offline with one BasicHttpBinding endpoint and zero diagnostics. More importantly, a live `MetadataExchangeClient` HTTP GET from the current root with reference resolution enabled and at most eight references retrieved four sections and produced one matching endpoint with zero diagnostics. This verifies circular traversal for that Framework importer. The .NET 10 BCL client proved the wire exchange independently. A .NET 10 generated proxy or another WSDL toolchain was not tested.

**Owner decision:** restore the earlier acyclic native graph by reverting only the new service namespace override. Keep money validation and the wire contract intact. The previous live cyclic-graph import remains evidence of that snapshot. Final acceptance requires the rerun with the restored graph, the corrected runbook and the isolated UnitPrice cases.

The owner also approved native WSDL/XSD publication with stable relative imports in a curated bundle and normative documentation. Request ExternalId is required and non-null. Success returns exactly one non-null Order and 1–100 items. Runtime and consumer validation enforce these requirements despite the native schema's optional/nillable wrappers and 0..unbounded item cardinality. No exporter or schema change is required.

[WCF metadata architecture](https://learn.microsoft.com/en-us/dotnet/framework/wcf/feature-details/metadata-architecture-overview)
