import { provideHttpClient } from '@angular/common/http';
import { bootstrapApplication } from '@angular/platform-browser';
import { OrdersComponent } from './orders.component';

bootstrapApplication(OrdersComponent, {
  providers: [provideHttpClient()],
}).catch(() => {
  const root = document.querySelector('eig-orders');
  if (root) root.textContent = 'The orders workspace could not start. Reload to try again.';
});
