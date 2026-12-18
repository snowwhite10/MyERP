import { HttpClient, HttpParams, HttpResponse } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { map, Observable } from 'rxjs';
import { blobJsonErrors, jsonTextErrors } from '../../core/http/api-error';
import { parseJsonWithDecimalText } from '../../shared/decimal-text';

/** BI sales order tracking over SD's saved tracking set (REQ_F4117.2.1, WU-BI-002a5d2, WU-BI-002c3). */
const API = '/api/v1/bi/reports/sales-order-tracking';
export const SALES_ORDER_TRACKING_PAGE_SIZE = 50;
/** Quantities and amounts kept as exact decimal text (decimal(19,4) may exceed a double). */
const DECIMAL_KEYS = ['orderedQuantity', 'postedDelivered', 'postedReturned', 'pendingDelivery', 'postedInvoiced',
  'openQuantity', 'originalGross'] as const;

export interface SalesOrderTrackingRow {
  orderId: number; documentNo: string | null; businessDate: string;
  /** `Approved` or `Cancelled`. */
  status: string;
  customerId: number; customerCode: string | null; customerName: string | null; currency: string;
  lineId: number; lineNo: number; itemId: number; itemCode: string | null; itemName: string | null;
  /** Base-unit quantities. Pending delivery is on unposted deliveries and never counted as delivered. */
  orderedQuantity: string; postedDelivered: string; postedReturned: string; pendingDelivery: string; postedInvoiced: string;
  /** Ordered − Posted delivered for Approved lines; 0 for Cancelled lines (a Posted return does not reopen it). */
  openQuantity: string; originalGross: string | null;
}

/** Full-set counts (not the current page). Quantities span units, so they are never added. */
export interface SalesOrderTrackingTotals { lineCount: number; openLineCount: number; cancelledLineCount: number }

export interface SalesOrderTrackingResult {
  from: string; through: string; generatedAt: string; totalCount: number; page: number; pageSize: number;
  totals: SalesOrderTrackingTotals; items: SalesOrderTrackingRow[]; nextToken: string | null; sourceSetToken: string | null;
}

export interface SalesOrderTrackingCriteria {
  from: string; through: string; customerId: number | null; itemId: number | null; openOnly: boolean;
}

/**
 * Fresh reads capture a source set; the first page's sourceSetToken can reopen it for export.
 */
export type SalesOrderTrackingCursor = { kind: 'fresh' } | { kind: 'next'; token: string; page: number };

export function parseSalesOrderTrackingPage(text: string): SalesOrderTrackingResult {
  const result = parseJsonWithDecimalText<SalesOrderTrackingResult>(text, DECIMAL_KEYS);
  return { ...result, nextToken: result.nextToken ?? null, sourceSetToken: result.sourceSetToken ?? null };
}

@Injectable({ providedIn: 'root' })
export class SalesOrderTrackingService {
  private readonly http = inject(HttpClient);

  read(criteria: SalesOrderTrackingCriteria, cursor: SalesOrderTrackingCursor): Observable<SalesOrderTrackingResult> {
    let params = new HttpParams().set('from', criteria.from).set('through', criteria.through);
    if (criteria.customerId) params = params.set('customerId', criteria.customerId);
    if (criteria.itemId) params = params.set('itemId', criteria.itemId);
    if (criteria.openOnly) params = params.set('openOnly', true);
    params = params.set('pageSize', SALES_ORDER_TRACKING_PAGE_SIZE).set('page', cursor.kind === 'next' ? cursor.page : 1);
    if (cursor.kind === 'next') params = params.set('continuationToken', cursor.token);
    return this.http.get(API, { params, responseType: 'text' }).pipe(jsonTextErrors(), map(parseSalesOrderTrackingPage));
  }

  export(criteria: SalesOrderTrackingCriteria, sourceSetToken: string): Observable<HttpResponse<Blob>> {
    let params = new HttpParams().set('from', criteria.from).set('through', criteria.through)
      .set('pageSize', SALES_ORDER_TRACKING_PAGE_SIZE).set('page', 1).set('sourceSetToken', sourceSetToken);
    if (criteria.customerId) params = params.set('customerId', criteria.customerId);
    if (criteria.itemId) params = params.set('itemId', criteria.itemId);
    if (criteria.openOnly) params = params.set('openOnly', true);
    return this.http.get(`${API}/export`, { params, observe: 'response', responseType: 'blob' }).pipe(blobJsonErrors());
  }
}
