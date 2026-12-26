import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { firstValueFrom } from 'rxjs';

export interface OrderSummary {
  id: string;
  externalId: string;
  customerName: string;
  orderDate: string;
  totalAmount: string;
  importedAt: string;
}

export interface OrderDetail extends OrderSummary {
  items: { id: string; productCode: string; quantity: number; unitPrice: string }[];
}

export interface OrderPage {
  items: OrderSummary[];
  page: number;
  pageSize: number;
  totalCount: number;
}

export interface ProblemView {
  message: string;
  code?: string;
  correlationId?: string;
}

const problemMessages: Record<string, string> = {
  invalid_request: 'Check the order ID and try again.',
  legacy_order_not_found: 'The order was not found in the legacy ERP.',
  order_not_found: 'The imported order could not be found.',
  legacy_response_invalid: 'The legacy ERP returned an invalid response.',
  legacy_fault: 'The legacy ERP could not complete the request.',
  legacy_unavailable: 'The legacy ERP is unavailable.',
  legacy_timeout: 'The legacy ERP did not respond in time.',
  database_unavailable: 'The order database is unavailable.',
  database_commit_uncertain: 'The import could not be confirmed. Retry the same order ID to check.',
  internal_error: 'The gateway could not complete the request.',
};

export function describeProblem(error: unknown): ProblemView {
  const fallback = { message: 'The request could not be completed. Try again.' };
  if (!(error instanceof HttpErrorResponse) || typeof error.error !== 'string') {
    return fallback;
  }
  try {
    const body: unknown = JSON.parse(error.error);
    if (!body || typeof body !== 'object') return fallback;
    const { code, correlationId } = body as Record<string, unknown>;
    const safeCode = typeof code === 'string' && /^[a-z][a-z0-9_]{0,63}$/.test(code) ? code : undefined;
    return {
      message: (safeCode && Object.hasOwn(problemMessages, safeCode) ? problemMessages[safeCode] : undefined) ?? fallback.message,
      code: safeCode,
      correlationId: typeof correlationId === 'string' && /^[a-zA-Z0-9._:-]{1,128}$/.test(correlationId) ? correlationId : undefined,
    };
  } catch {
    return fallback;
  }
}

function readOrders<T>(body: string | null): T {
  return JSON.parse(body ?? '', (key: string, value: unknown, context?: { source?: string }) => {
    // Preserve exact REST numbers where binary floating point would change a decimal or Int64.
    if (typeof value === 'number' && (key === 'id' || key === 'totalAmount' || key === 'unitPrice')) {
      if (!context?.source) throw new Error('This browser cannot read order numbers without rounding.');
      return context.source;
    }
    return value;
  }) as T;
}

@Injectable({ providedIn: 'root' })
export class OrdersApi {
  private readonly http = inject(HttpClient);

  async import(externalId: string): Promise<{ order: OrderDetail; created: boolean }> {
    const response = await firstValueFrom(this.http.post(
      '/api/orders/import/' + encodeURIComponent(externalId), null,
      { observe: 'response', responseType: 'text' },
    ));
    if (response.status !== 200 && response.status !== 201) throw new Error('Unexpected import status.');
    return { order: readOrders(response.body), created: response.status === 201 };
  }

  async list(page: number): Promise<OrderPage> {
    const result = await firstValueFrom(this.http.get('/api/orders', {
      params: { page, pageSize: 20 }, responseType: 'text',
    }));
    return readOrders(result);
  }

  async detail(id: string): Promise<OrderDetail> {
    const result = await firstValueFrom(this.http.get('/api/orders/' + encodeURIComponent(id), {
      responseType: 'text',
    }));
    return readOrders(result);
  }
}
