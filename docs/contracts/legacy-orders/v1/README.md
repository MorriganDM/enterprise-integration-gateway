# Legacy Orders SOAP contract v1

Native WCF metadata and synthetic examples from the independently reproduced EIG-010 handoff on `feat/legacy-wcf`. The owner formally accepted the EIG-010 snapshot. The accepted WCF implementation is available in main through PR 2. The [follow-up review](../../../reviews/EIG-010-follow-up-review.md) records runtime and interoperability evidence.

## Use the bundle

Start from [service.wsdl](service.wsdl). It imports [contract.wsdl](contract.wsdl), which imports [orders.xsd](orders.xsd) and [serialization.xsd](serialization.xsd). Imports are relative for offline use. The service address illustrates the default loopback endpoint and can be overridden for the actual IIS Express port. Only import and address locations were relocated. Schema files and response examples preserve the native payload bytes. The outer WSDL namespace `http://tempuri.org/` is native metadata. The SOAP operation, actions, application wrappers and typed fault use `urn:eig:legacy:orders:v1`.

- SOAP 1.1, document/literal, `basicHttpBinding`, media type `text/xml; charset=utf-8`.
- Operation `GetOrderByExternalId`; request SOAPAction `urn:eig:legacy:orders:v1/GetOrderByExternalId`.
- [SO-1001 success](success-so-1001.xml) returns HTTP 200 and the approved order.
- [SO-9999 fault](fault-so-9999.xml) returns HTTP 500 and the typed `{urn:eig:legacy:orders:v1}OrderNotFound` detail with the canonical ID. The fault action is `urn:eig:legacy:orders:v1/GetOrderByExternalId/OrderNotFound`.

## Normative runtime requirements

A request supplies one required, non-null `ExternalId`. A successful response supplies exactly one non-null `Order` containing **1–100** items. The service rejects missing or nil IDs; consumers enforce the required fields, identity and item range. The native XSD describes the wrapper fields as optional/nillable and the item collection as 0..unbounded. These schema declarations do not supersede the normative runtime rules. Refer to the [approved EIG-010 specification](../../../specifications/EIG-010-windows-wcf-poc.md) for the fixture and payload requirements.

The bundle excludes raw HTTP headers, host diagnostics, Windows paths and process transcripts.
