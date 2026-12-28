import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, inject, Pipe, PipeTransform, signal } from '@angular/core';
import { describeProblem, OrderDetail, OrderPage, OrdersApi, ProblemView } from './orders-api';
import { WorkspaceHeaderComponent } from './workspace-header.component';

@Pipe({ name: 'brl' })
export class BrlPipe implements PipeTransform {
  transform(amount: string): string {
    const [whole, fraction = ''] = amount.split('.');
    return 'R$\u00a0' + whole.replace(/\B(?=(\d{3})+(?!\d))/g, '.') + ',' + fraction.padEnd(2, '0');
  }
}

@Component({
  selector: 'eig-orders',
  imports: [DatePipe, BrlPipe, WorkspaceHeaderComponent],
  styleUrl: './orders.component.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './orders.component.html',
})
export class OrdersComponent {
  private readonly api = inject(OrdersApi);
  protected readonly externalId = signal('');
  protected readonly pendingImport = signal(false);
  protected readonly lastImport = signal('');
  protected readonly importFailure = signal<ProblemView | null>(null);
  protected readonly importResult = signal<{ id: string; created: boolean } | null>(null);

  protected readonly page = signal<OrderPage | null>(null);
  protected readonly listPage = signal(1);
  protected readonly loadingList = signal(true);
  protected readonly listFailure = signal<ProblemView | null>(null);

  protected readonly selectedId = signal('');
  protected readonly selectedOrder = signal<OrderDetail | null>(null);
  protected readonly loadingDetail = signal(false);
  protected readonly detailFailure = signal<ProblemView | null>(null);
  private listGeneration = 0;
  private detailGeneration = 0;

  ngOnInit(): void {
    void this.loadPage(1);
  }

  protected submit(event: SubmitEvent): void {
    event.preventDefault();
    void this.importOrder(this.externalId());
  }

  protected async importOrder(value: string): Promise<void> {
    if (this.pendingImport()) return;
    const id = value.trim();
    this.importResult.set(null);
    this.importFailure.set(null);
    this.lastImport.set(id);
    if (!id) {
      this.importFailure.set({ message: 'Enter an external order ID.' });
      return;
    }
    this.pendingImport.set(true);
    try {
      const result = await this.api.import(id);
      this.importResult.set({ id: result.order.externalId, created: result.created });
      ++this.detailGeneration;
      this.selectedId.set(result.order.id);
      this.selectedOrder.set(result.order);
      this.detailFailure.set(null);
      this.loadingDetail.set(false);
      void this.loadPage(1);
    } catch (error) {
      this.importFailure.set(describeProblem(error));
    } finally {
      this.pendingImport.set(false);
    }
  }

  protected async loadPage(page: number): Promise<void> {
    const generation = ++this.listGeneration;
    this.listPage.set(page);
    this.loadingList.set(true);
    this.listFailure.set(null);
    try {
      const result = await this.api.list(page);
      if (generation === this.listGeneration) this.page.set(result);
    } catch (error) {
      if (generation === this.listGeneration) this.listFailure.set(describeProblem(error));
    } finally {
      if (generation === this.listGeneration) this.loadingList.set(false);
    }
  }

  protected async showOrder(id: string): Promise<void> {
    const generation = ++this.detailGeneration;
    this.selectedId.set(id);
    this.selectedOrder.set(null);
    this.loadingDetail.set(true);
    this.detailFailure.set(null);
    try {
      const order = await this.api.detail(id);
      if (generation === this.detailGeneration) this.selectedOrder.set(order);
    } catch (error) {
      if (generation === this.detailGeneration) this.detailFailure.set(describeProblem(error));
    } finally {
      if (generation === this.detailGeneration) this.loadingDetail.set(false);
    }
  }
}
