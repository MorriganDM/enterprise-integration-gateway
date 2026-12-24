# EIG-010 independent integration review

**Review disposition:** AC-01 and the live interoperability gates independently reproduced. Recommend technical acceptance of the PoC. Final handoff and protected-main integration await the owner decision on the metadata publication policy and the focused runbook correction below. This review grants no implementation or Git mutation authorization.

The [follow-up review](EIG-010-follow-up-review.md) records the corrected snapshot, native metadata import and new acceptance blockers.

## Independent results

Tested the uncommitted snapshot in `eig-legacy-wcf` on `feat/legacy-wcf`, HEAD `47f6ffd`, from a disposable copy. Both Release builds completed with zero errors and warnings. MSBuild `18.13.1.56102` built the genuine .NET Framework 4.8 web project against the Framework reference assemblies. The client selected SDK `10.0.405` from its scoped `global.json`, restored using an empty local package source, built for `net10.0`, and ran on `.NET 10.0.16`.

The initial restricted command could build but could not enumerate TCP listeners. A local diagnostic identified an existing IIS Express process on `5081`. The independent run probed `18081`, configured exactly one binding in a temporary applicationhost file, observed the registration of `http://127.0.0.1:18081/`, and activated the real `.svc`. It stopped only its own IIS Express PID `25524` and confirmed the test port was free afterwards. The existing host and Windows configuration were left untouched. The owner-reported Windows optional-feature state remains separate from the independently proven IIS Express activation.

| Approved criterion | Independent evidence |
| --- | --- |
| Windows Release build and loopback activation | Release MSBuild succeeded. The `.svc` activated on Windows IIS Express using the explicit loopback binding above. |
| SOAP metadata | Root WSDL, imported WSDL, order XSD and serialization XSD returned HTTP 200. The retrieved texts matched all four supplied artifacts exactly after substituting `18081` with `5081` in endpoint addresses. SOAP 1.1 document/literal binding, operation identity, wrapper/type QNames and all three actions were reviewed. See the discrepancies below. |
| PowerShell | `Invoke-SmokeTests.ps1 -Endpoint http://127.0.0.1:18081/LegacyOrderService.svc -TimeoutSeconds 10` returned 0 and passed 16 checks. All three fixtures, repeat lookup and canonicalization succeeded. Unknown ID returned the typed fault with HTTP 500. Missing, nil, blank, invalid-character and 51-character IDs and the wrong namespace returned generic HTTP 500 without the typed detail. Malformed XML and harmless DTD returned HTTP 400. The over-limit request returned HTTP 413. A subsequent valid call succeeded. |
| Independent .NET 10 interoperability | `dotnet build .\InteropClient.csproj --configuration Release --no-restore` and `dotnet run --project .\InteropClient.csproj --configuration Release --no-build -- --endpoint http://127.0.0.1:18081/LegacyOrderService.svc --timeout-seconds 10` returned 0. SO-1001 returned HTTP 200, correct ordered items, decimals and UTC fields. SO-9999 returned HTTP 500 with the exact fault QName and ID. These were separate calls from PowerShell. |
| Handoff and reproduction | Independently captured request/response evidence below. Runbook covers versions, checked commands and results. Its host setup should replace the entire binding list, set a port only after a free-port check, and record/stop only the process it starts. Keep raw captures out of the implementation patch and publish reviewed metadata separately. |

Both consumers disable redirects and proxy use, cap the response stream at 262,144 bytes before XML parsing, prohibit DTDs, disable external resolution and use finite XML limits. The PowerShell client sets request and read timeouts; the .NET 10 client uses a token through the response read. The live suite covers the server request cap. Consumer rejection of an oversized response is supported by source inspection and was not exercised against a separate responder. Server configuration layers the 16 KiB WCF and IIS request limits, sets explicit finite reader quotas and disables internal fault detail. The typed missing-order fault is declared and resolved by its detail QName. Lookup uses trim, anchored ASCII validation, invariant uppercase and ordinal keys. All current fixtures match the approved values. The fixture guard compares rounded totals and has no explicit monetary magnitude/scale check. Replace this comparison with exact validation when hardening fixture validation; it did not affect the approved fixtures or observed results.

### Independent synthetic exchange evidence

POST `http://127.0.0.1:18081/LegacyOrderService.svc` used `Content-Type: text/xml; charset=utf-8` and quoted `SOAPAction: "urn:eig:legacy:orders:v1/GetOrderByExternalId"`. The SOAP 1.1 Body contained the following operation element, using each ID in turn.

```xml
<GetOrderByExternalId xmlns="urn:eig:legacy:orders:v1">
  <ExternalId>SO-1001</ExternalId>
</GetOrderByExternalId>
```

| Request ID | Observed response status and content type | Observed response body |
| --- | --- | --- |
| SO-1001 | 200, `text/xml; charset=utf-8` | `GetOrderByExternalIdResponse/Order` in the contract namespace with Example Retail Ltd, `2026-12-23T14:00:00Z`, 125.50 and ordered lines PROD-01 × 2 at 30.25 and PROD-02 × 1 at 65.00. Matches the supplied success envelope. |
| SO-9999 | 500, `text/xml; charset=utf-8` | SOAP 1.1 `Fault` with `s:Client` and detail `{urn:eig:legacy:orders:v1}OrderNotFound`, containing `ExternalId=SO-9999`. Matches the supplied fault envelope. |

### Metadata disposition

| Finding | Classification and recommendation |
| --- | --- |
| Root WSDL uses `http://tempuri.org/` | **Non-blocking for functional acceptance.** It is the service/binding metadata namespace. The imported port type, operation wrappers, types and fault detail use the approved namespace. Set `ServiceBehavior.Namespace` to the contract namespace and align the endpoint `bindingNamespace` if the emitted binding remains separated. This is native WCF metadata configuration. Re-export and compare imports, QNames, actions and envelopes. |
| Wrapper `ExternalId` and `Order` optional/nillable | **Owner approval required for publication with this generated schema.** It is a metadata fidelity discrepancy. Missing/nil input is rejected and successful responses contain one non-null Order. `MessageBodyMember` has no required/nullability setting. `DataMember(IsRequired=true)` only controls presence inside a data contract, not wrapper nullability. Prefer documenting the stricter normative runtime requirement alongside authentic WCF output. If schema-level enforcement is required, approve a separate contract-first/custom metadata change and regression tests; changing serializers is not a routine fix. |
| `OrderItem` is 0..unbounded in XSD | **Non-blocking business invariant.** The approved specification explicitly permits looser generated cardinality if runtime enforces 1–100. The fixture guard checks the range and every observed response fits it. Collection naming attributes and reader quotas do not express these XSD bounds. Keep the runtime test and document the range; avoid a custom exporter solely for this term. |

No observed wire-behavior discrepancy blocked the live acceptance criteria. Do not label the permissive generated XSD as independently enforcing the normative contract. Publication with an explanatory note, as opposed to designing a strict schema, is an explicit owner decision.

### Inventory and publication boundary

All 17 new files are untracked, unstaged and inside the two assigned directory prefixes. No ignored build, host or user artifacts were listed. A targeted secret search found no apparent credentials or private keys. The 11 editor-summary files are:

- `src/LegacyERP/`: `LegacyERP.csproj`, `LegacyOrderService.cs`, `LegacyOrderService.svc`, `Properties/AssemblyInfo.cs`, `ServiceContracts.cs`, `Web.config`.
- `tests/ContractTests/LegacyWcf/`: `Invoke-SmokeTests.ps1`, `RUNBOOK.md`, `InteropClient/InteropClient.csproj`, `InteropClient/Program.cs`, `InteropClient/global.json`.

Six additional evidence files under `tests/ContractTests/LegacyWcf/ObservedMetadata/` are `wsdl-root.xml`, `contract.wsdl`, `orders.xsd`, `serialization.xsd`, `success-so-1001.xml` and `fault-so-9999.xml`. Preserve them for handoff. Exclude raw local captures from the implementation PR. With owner approval, publish a curated set under `docs/contracts/legacy-orders/v1/` with resolvable relative imports, explicitly labeled local endpoint addresses and an explanation of generated-schema fidelity. Keep provenance for raw and curated files.

### Focused follow-up prompt for Legacy

After explicit assignment, update the runbook to probe the port, remove all bindings on the selected site in the temporary copy, set exactly one loopback binding, show the captured registration and stop only the recorded process. Parameterize the port in all commands and send raw captures as review evidence. As a small metadata cleanup, align the root service namespace through native WCF attributes/configuration, rerun Release, both suites and the metadata capture, and report any change to wire QNames/actions. Preserve the serializer, required runtime fields and item cardinality. Do not rewrite generated XSD to hide its limitations. If touching fixture validation, enforce exact decimal sum, range and scale checks without changing fixture values.

## Adapter recommendation

**Proposed selection: bounded HTTP/XML over HttpClient.** The observed protocol is one SOAP 1.1 document/literal operation, a fixed SOAPAction, a simple typed payload and a typed detail QName for the 500 fault. The BCL client independently demonstrated both exchanges on .NET 10. Production Infrastructure still needs a configured HttpClient, explicit deadline including body reads, propagated caller cancellation, bounded streaming reads, secure XML, explicit envelope/field validation, and mapping of known faults, unexpected faults, invalid responses and transport failures. Test captured responses and the real endpoint, and test over-limit responses with and without Content-Length, wrong namespaces, duplicate/missing/nil fields, unsafe XML, timeout and cancellation. Keep endpoint configuration server-side, disable redirects and preserve certificate validation for future approved HTTPS.

A generated proxy would reduce manual SOAP mapping and can use the WCF typed fault model. Its actual generation, build and invocation have not been verified. The permissive schemas may produce nullable members and unbounded arrays, so domain validation and quotas remain necessary. If the owner wants the proxy alternative evaluated, use trusted local WSDL/XSD and a separately approved tool/package set. Generate and build for .NET 10, then verify both live exchanges, correct typed fault dispatch and channel lifetime, bounded payloads, deadline and cancellation. No proxy tooling was installed.

References: [WCF service namespace](https://learn.microsoft.com/en-us/dotnet/api/system.servicemodel.servicebehaviorattribute.namespace?view=netframework-4.8.1), [WCF service metadata mapping](https://learn.microsoft.com/en-us/dotnet/framework/wcf/feature-details/servicedescription-and-wsdl-reference), [message body member attributes](https://learn.microsoft.com/en-us/dotnet/api/system.servicemodel.messagebodymemberattribute), [WCF data contract schema](https://learn.microsoft.com/en-us/dotnet/framework/wcf/feature-details/data-contract-schema-reference), [dotnet-svcutil](https://learn.microsoft.com/en-us/dotnet/core/additional-tools/dotnet-svcutil-guide).

## Diagrams

The [diagram index](../workflows/multi-agent-governance.md#diagrams) uses SVG extensions for the five diagrams previously stored with PNG extensions. The governance update revised the coordination flow and added the centralized publication flow. The WCF diagrams remain planning and prior implementation references; use this review for the observed independent port and results. The worktree and workspace layout diagrams continue to describe the recorded topology.
