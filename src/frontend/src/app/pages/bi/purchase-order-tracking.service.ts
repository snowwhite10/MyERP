import { HttpClient, HttpParams, HttpResponse } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { map, Observable } from 'rxjs';
import { blobJsonErrors, jsonTextErrors } from '../../core/http/api-error';
import { parseJsonWithDecimalText } from '../../shared/decimal-text';

/** BI purchase order tracking over PUR's saved tracking set (REQ_F4117.1.1, ADR-240, WU-BI-002c1). */
const API = '/api/v1/bi/reports/purchase-order-tracking';
export const PURCHASE_ORDER_TRACKING_PAGE_SIZE = 50;
/** Quantities and amounts kept as exact decimal text (decimal(19,4) may exceed a double). */
const DECIMAL_KEYS = ['orderedQuantity', 'postedReceived', 'postedReturned', 'pendingReceipt', 'openQuantity',
  'originalGross'] as const;

export interface PurchaseOrderTrackingRow {
  orderId: number; documentNo: string | null; businessDate: string;
  /** `Approved` or `Cancelled`. */
  status: string;
  supplierId: number; supplierCode: string | null; supplierName: string | null; currency: string;
  lineId: number; lineNo: number; materialId: number; materialCode: string | null; materialName: string | null;
  /** Base-unit quantities. Pending receipt is reserved by unapproved receipts and never counted as received. */
  orderedQuantity: string; postedReceived: string; postedReturned: string; pendingReceipt: string;
  /** Ordered − Posted received for Approved lines; 0 for Cancelled lines (a Posted return does not reopen it). */
  openQuantity: string; originalGross: string | null;
}

/** Full-set counts (not the current page). Quantities span units, so they are never added. */
export interface PurchaseOrderTrackingTotals { lineCount: number; openLineCount: number; cancelledLineCount: number }

export interface PurchaseOrderTrackingResult {
  from: string; through: string; generatedAt: string; totalCount: number; page: number; pageSize: number;
  totals: PurchaseOrderTrackingTotals; items: PurchaseOrderTrackingRow[]; nextToken: string | null; sourceSetToken: string | null;
}

export interface PurchaseOrderTrackingCriteria {
  from: string; through: string; supplierId: number | null; materialId: number | null; openOnly: boolean;
}

/**
 * Fresh reads capture a source set; the first page's sourceSetToken can reopen it for export.
 */
export type PurchaseOrderTrackingCursor = { kind: 'fresh' } | { kind: 'next'; token: string; page: number };

export function parsePurchaseOrderTrackingPage(text: string): PurchaseOrderTrackingResult {
  const result = parseJsonWithDecimalText<PurchaseOrderTrackingResult>(text, DECIMAL_KEYS);
  return { ...result, nextToken: result.nextToken ?? null, sourceSetToken: result.sourceSetToken ?? null };
}

@Injectable({ providedIn: 'root' })
export class PurchaseOrderTrackingService {
  private readonly http = inject(HttpClient);

  read(criteria: PurchaseOrderTrackingCriteria, cursor: PurchaseOrderTrackingCursor): Observable<PurchaseOrderTrackingResult> {
    let params = new HttpParams().set('from', criteria.from).set('through', criteria.through);
    if (criteria.supplierId) params = params.set('supplierId', criteria.supplierId);
    if (criteria.materialId) params = params.set('materialId', criteria.materialId);
    if (criteria.openOnly) params = params.set('openOnly', true);
    params = params.set('pageSize', PURCHASE_ORDER_TRACKING_PAGE_SIZE).set('page', cursor.kind === 'next' ? cursor.page : 1);
    if (cursor.kind === 'next') params = params.set('continuationToken', cursor.token);
    return this.http.get(API, { params, responseType: 'text' }).pipe(jsonTextErrors(), map(parsePurchaseOrderTrackingPage));
  }

  export(criteria: PurchaseOrderTrackingCriteria, sourceSetToken: string): Observable<HttpResponse<Blob>> {
    let params = new HttpParams().set('from', criteria.from).set('through', criteria.through)
      .set('pageSize', PURCHASE_ORDER_TRACKING_PAGE_SIZE).set('page', 1).set('sourceSetToken', sourceSetToken);
    if (criteria.supplierId) params = params.set('supplierId', criteria.supplierId);
    if (criteria.materialId) params = params.set('materialId', criteria.materialId);
    if (criteria.openOnly) params = params.set('openOnly', true);
    return this.http.get(`${API}/export`, { params, observe: 'response', responseType: 'blob' }).pipe(blobJsonErrors());
  }
}
