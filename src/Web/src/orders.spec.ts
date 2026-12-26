import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { afterEach, beforeEach, describe, expect, it } from 'vitest';
import { OrdersApi, describeProblem } from './orders-api';
import { BrlPipe } from './orders.component';

describe('Orders REST client', () => {
  let api: OrdersApi;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    api = TestBed.inject(OrdersApi);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it.each([
    [201, true],
    [200, false],
  ])('distinguishes HTTP %i and preserves monetary and ID precision', async (status, created) => {
    const pending = api.import('SO/1003');
    const request = http.expectOne('/api/orders/import/SO%2F1003');
    expect(request.request.method).toBe('POST');
    expect(request.request.body).toBeNull();
    request.flush('{"id":9223372036854775807,"totalAmount":999999999999999.9999}', { status, statusText: 'OK' });
    const result = await pending;
    expect(result.created).toBe(created);
    expect(result.order.id).toBe('9223372036854775807');
    expect(new BrlPipe().transform(result.order.totalAmount)).toBe('R$\u00a0999.999.999.999.999,9999');
  });

  it('paginates using the requested page and the approved page size', async () => {
    const pending = api.list(2);
    const request = http.expectOne('/api/orders?page=2&pageSize=20');
    request.flush('{"items":[],"page":2,"pageSize":20,"totalCount":21}');
    await expect(pending).resolves.toEqual({ items: [], page: 2, pageSize: 20, totalCount: 21 });
  });

  it('reads a separate detail resource by its exact persisted ID', async () => {
    const pending = api.detail('9223372036854775807');
    http.expectOne('/api/orders/9223372036854775807').flush('{"id":9223372036854775807,"items":[]}');
    await expect(pending).resolves.toEqual({ id: '9223372036854775807', items: [] });
  });

  it('uses safe mapped error text and shows the code and correlation ID', async () => {
    const pending = api.import('SO-9999').catch(describeProblem);
    http.expectOne('/api/orders/import/SO-9999').flush(
      '{"code":"legacy_order_not_found","detail":"Untrusted response detail","correlationId":"trace-123"}',
      { status: 404, statusText: 'Not Found' },
    );
    await expect(pending).resolves.toEqual({
      message: 'The order was not found in the legacy ERP.',
      code: 'legacy_order_not_found',
      correlationId: 'trace-123',
    });
  });
});
