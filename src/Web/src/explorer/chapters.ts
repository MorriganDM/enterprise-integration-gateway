export const sections = [
  {
    name: 'The Problem',
    notes: [
      'A fictional sales team needs browser access to existing ERP orders. Angular expects JSON, while the .NET Framework 4.8 WCF service speaks SOAP 1.1 and XML.',
      'The Gateway translates between the two interfaces so the team can modernize one workflow at a time.',
    ],
  },
  {
    name: 'The Solution Flow',
    notes: [
      'This simulation uses synthetic order SO-1001. Angular sends POST /api/orders/import/so-1001 without a body. The API trims, validates and uppercases the external ID.',
      'The Application layer checks SQL first. On a miss, Infrastructure calls GetOrderByExternalId outside the transaction. The adapter bounds the XML response to 256 KiB and prohibits DTDs and external resolution.',
      'Domain validation checks the matching ID, UTC date, quantities and exact BRL total. The two lines add up to 2 × 30.25 + 65.00 = 125.50.',
      'Parameterized ADO.NET commands insert the header and items together. A failed item rolls back the transaction. Only confirmed creation returns 201 with Location. A concurrent insert that loses on UQ_Orders_ExternalId rolls back and reads the winner on a fresh connection.',
      'Repeated imports return the original snapshot with 200 even if the ERP is offline, provided the Gateway and database remain available. Fresh imports can return safe Problem Details with a correlation ID for missing orders (404), invalid XML (502), unavailability (503) or timeout (504).',
    ],
  },
  {
    name: 'Agentic Development',
    notes: [
      'The human owner approved specifications, acceptance criteria and execution. The AI technical mentor advised the owner and provided independent review.',
      'Written delegation fixed each base revision, path and permission. Specialists implemented WCF, persistence, Gateway and Angular in isolated Git worktrees. Checkpoints preserved evidence and recovery steps.',
      'The AI Coordinator independently reviewed released work, managed authorized pull requests and checked CI. The owner retained authorization and accepted the local MVP.',
    ],
  },
  {
    name: 'Results & Next Steps',
    notes: [
      'Historical evidence for the accepted MVP (938e757) includes 104 Gateway unit tests, two live WCF cases, eleven SQL Server tests and five Angular tests.',
      'GitHub Actions run 51996306940 passed the Windows WCF, Gateway, SQL Server and Angular jobs on PR #8 (70e2a7a). The real local integration checks were separate.',
      'GitHub Pages, Railway, Azure App Service Windows and Azure SQL Database are conditional options. Verify Windows WCF activation, HTTPS and service authentication, rate limits, validated SQL TLS, firewall rules, compatibility and costs before requesting deployment approval.',
    ],
  },
];

export type Flow = 'request' | 'lookup' | 'soap' | 'xml' | 'write' | 'reply' | 'snapshot';

interface Operation {
  title: string;
  body: string;
  flow: Flow;
  repeat?: boolean;
}

export const operations: Operation[] = [
  { flow: 'request', title: 'Import an order', body: 'Angular sends a REST request and the Gateway normalizes the ID to SO-1001.' },
  { flow: 'lookup', title: 'Check for a stored order', body: 'SQL Server finds no snapshot for this ID.' },
  { flow: 'soap', title: 'Request the legacy order', body: 'The Gateway calls GetOrderByExternalId over SOAP before opening a transaction.' },
  { flow: 'xml', title: 'Validate the XML response', body: 'The Gateway checks the XML structure, order ID, UTC date and exact totals.' },
  { flow: 'write', title: 'Save the complete order', body: 'One SQL transaction commits the order and both items together.' },
  { flow: 'reply', title: 'HTTP 201 Created', body: 'After commit, the Gateway returns the new order as JSON.' },
  { flow: 'request', repeat: true, title: 'Repeat the import', body: 'Angular requests SO-1001 again using the same REST endpoint.' },
  { flow: 'lookup', repeat: true, title: 'Find the original order', body: 'This time the lookup finds a committed snapshot in SQL Server.' },
  { flow: 'snapshot', repeat: true, title: 'Reuse the stored snapshot', body: 'The Gateway reads the original order and items without another SOAP call or database write.' },
  { flow: 'reply', repeat: true, title: 'HTTP 200 OK', body: 'Angular receives the same order ID, import time and items as JSON.' },
];
