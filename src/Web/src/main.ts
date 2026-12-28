import { provideHttpClient } from '@angular/common/http';
import { bootstrapApplication } from '@angular/platform-browser';
const root = document.querySelector('eig-orders')!;

async function start() {
  if (/^\/architecture\/?$/.test(location.pathname)) {
    document.title = 'Architecture Explorer | Enterprise Integration Gateway';
    root.replaceWith(document.createElement('eig-explorer'));
    const { ExplorerComponent } = await import('./explorer/explorer.component');
    return bootstrapApplication(ExplorerComponent);
  }
  const { OrdersComponent } = await import('./orders.component');
  return bootstrapApplication(OrdersComponent, { providers: [provideHttpClient()] });
}

start().catch(() => {
  document.body.textContent = 'The application could not start. Reload to try again.';
});
