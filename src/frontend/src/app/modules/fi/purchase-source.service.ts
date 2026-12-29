import { HttpClient, HttpParams } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { map, Observable, timeout, TimeoutError } from 'rxjs';
import { apiErrorKey, jsonTextErrors } from '../../core/http/api-error';
import { parseJsonWithDecimalText } from '../../shared/decimal-text';
import { PagedResult } from '../../shared/list-page/table-query';

const API = '/api/v1/ap/purchase-sources';
const DECIMALS = ['grossAmount', 'baseGrossAmount', 'openAmount', 'openBaseAmount', 'netAmount', 'taxAmount',
  'baseNetAmount', 'baseTaxAmount', 'exchangeRate', 'originalAmount', 'originalBaseAmount'] as const;
/** The only committed purchase source type today (BR-FI-022 keeps purchase returns separate). */
export type PurchaseSourceType = 'PurchaseInvoice';
export interface PurchaseSourceSummary {
  id: number; supplierId: number; sourceType: PurchaseSourceType; sourceId: number; sourceVersion: number;
  businessDate: string; currency: string; baseCurrency: string; grossAmount: string; baseGrossAmount: string;
  glJournalId: number; payableId: number | null; openAmount: string | null; openBaseAmount: string | null;
  sourceDocumentNo?: string | null; supplierCode?: string | null; supplierName?: string | null;
}
export interface PurchasePayableRead {
  id: number; postingDate: string; originalAmount: string; openAmount: string;
  originalBaseAmount: string; openBaseAmount: string;
}
export interface PurchaseSourceDetail {
  source: PurchaseSourceSummary; netAmount: string; taxAmount: string; baseNetAmount: string;
  baseTaxAmount: string; exchangeRate: string; payable: PurchasePayableRead;
}
export interface PurchaseSourceQuery {
  page: number; pageSize: number; supplierId?: number; sourceId?: number;
  from?: string; to?: string; openOnly?: boolean; sort?: string;
}

/** Read-only client for the WU-FI-003c1 committed purchase payable source API (ADR-239). */
@Injectable({ providedIn: 'root' })
export class PurchaseSourceService {
  private readonly http = inject(HttpClient);
  errorKey(error: unknown): string {
    if (error instanceof TimeoutError || (typeof error === 'object' && error !== null && 'name' in error && error.name === 'TimeoutError'))
      return 'fi.purchaseSource.timeout';
    if (typeof error === 'object' && error !== null && 'status' in error && error.status === 404)
      return 'fi.purchaseSource.notFound';
    return apiErrorKey(error, ['FI.PURCHASE_SOURCE.INCONSISTENT_STATE', 'COMMON.PERMISSION.DENIED']);
  }
  list(query: PurchaseSourceQuery): Observable<PagedResult<PurchaseSourceSummary>> {
    let params = new HttpParams().set('page', query.page).set('pageSize', query.pageSize);
    if (query.supplierId) params = params.set('supplierId', query.supplierId);
    if (query.sourceId) params = params.set('sourceId', query.sourceId);
    if (query.openOnly) params = params.set('openOnly', true);
    for (const key of ['from', 'to', 'sort'] as const) {
      const value = query[key];
      if (value) params = params.set(key, value);
    }
    return this.read<PagedResult<PurchaseSourceSummary>>(this.http.get(API, { params, responseType: 'text' }));
  }
  get(id: number): Observable<PurchaseSourceDetail> {
    return this.read<PurchaseSourceDetail>(this.http.get(`${API}/${id}`, { responseType: 'text' }));
  }
  /** Resolve the committed source of a PUR invoice by its permanent key (e.g. after a POST timeout). */
  byInvoice(purchaseInvoiceId: number): Observable<PurchaseSourceDetail> {
    return this.read<PurchaseSourceDetail>(this.http.get(`${API}/by-key/PurchaseInvoice/${purchaseInvoiceId}`, { responseType: 'text' }));
  }
  private read<T>(request: Observable<string>): Observable<T> {
    return request.pipe(timeout(15000), jsonTextErrors(), map(body => parseJsonWithDecimalText<T>(body, DECIMALS)));
  }
}
