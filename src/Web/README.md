# EIG Orders and Architecture Explorer

The Angular application displays synthetic orders from the Gateway REST API. The local development server proxies `/api/**` to `http://127.0.0.1:5070` using `proxy.conf.json`. The frontend does not connect to WCF or SQL Server directly and requires no credentials.

## Run locally

From `src/Web`, use Node.js **26.7.0** and npm **12.1.0**.

```sh
npm ci
npm start
```

Open `http://127.0.0.1:4200`. If the Gateway uses another loopback port, adjust the target in the local proxy configuration before starting the dev server. Use a current browser with JSON reviver source support, such as Chrome 151, so decimal amounts and 64-bit order IDs can be preserved exactly.

## Present the architecture

Choose **Architecture Explorer** or open `/architecture` directly. The four sections simulate the integration entirely in the browser. **Orders** opens the operational workspace at `/` and requests the Gateway list. Both entry points need the same Angular index fallback when serving the production build.

Choose one of four sections with 1–4, Left and Right or Page Up and Page Down. F toggles fullscreen. The notes button opens supporting information. The Solution Flow loops automatically. Hover over its caption or progress bar to pause temporarily, use Space on the page or the pause button to toggle playback, and use Up and Down or the operation arrows to inspect the flow. In Orders, type the external ID manually.

For an isolated preview, check that a separate loopback port is free and run `npm start -- --port 4397` from this directory. Record the terminal and listener PID. Open `http://127.0.0.1:4397/architecture` with the browser network panel recording and backend traffic blocked. Exercise both scenarios, fullscreen, keyboard controls, reduced motion and narrow layouts. Check for zero backend attempts before opening Orders. Intercept Orders requests with synthetic responses for dashboard checks when the proxy targets a running demo. Stop that terminal with Ctrl+C and confirm the listener has closed.

## Verify

```sh
npm run build
npm test
```

The production client output is in `dist/web/browser`. It expects the REST API to be routed at the same origin. The dev proxy applies only to the local development server.

From the workspace, import a synthetic fixture such as `SO-1003` in an isolated database where that order is absent. Repeat the import to check that the original order remains unchanged. Open the persisted detail from the list to inspect its item values, BRL labels and UTC timestamps. Enter `SO-9999` to check the missing-order message and correlation ID. Use Tab and Enter to operate the form and list at narrow widths.
