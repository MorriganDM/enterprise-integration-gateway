# EIG orders workspace

The Angular application displays synthetic orders from the Gateway REST API. The local development server proxies `/api/**` to `http://127.0.0.1:5070` using `proxy.conf.json`. The frontend does not connect to WCF or SQL Server directly and requires no credentials.

## Run locally

From `src/Web`, use Node.js **26.7.0** and npm **12.1.0**.

```sh
npm ci
npm start
```

Open `http://127.0.0.1:4200`. If the Gateway uses another loopback port, adjust the target in the local proxy configuration before starting the dev server. Use a current browser with JSON reviver source support, such as Chrome 151, so decimal amounts and 64-bit order IDs can be preserved exactly.

## Verify

```sh
npm run build
npm test
```

The production client output is in `dist/web/browser`. It expects the REST API to be routed at the same origin. The dev proxy applies only to the local development server.

From the workspace, import a synthetic fixture such as `SO-1003` in an isolated database where that order is absent. Repeat the import to check that the original order remains unchanged. Open the persisted detail from the list to inspect its item values, BRL labels and UTC timestamps. Enter `SO-9999` to check the missing-order message and correlation ID. Use Tab and Enter to operate the form and list at narrow widths.
