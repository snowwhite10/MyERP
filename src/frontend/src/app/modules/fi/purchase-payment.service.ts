import { HttpClient, HttpErrorResponse, HttpParams } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { map, Observable } from 'rxjs';
import { apiErrorKey, jsonTextErrors } from '../../core/http/api-error';
import { parseJsonWithDecimalText } from '../../shared/decimal-text';
import { PagedResult } from '../../shared/list-page/table-query';

export type PurchasePaymentStatus = 'Draft' | 'Pending' | 'Rejected' | 'Approved' | 'Posted';
export const PURCHASE_PAYMENT_STATUSES = ['Draft', 'Pending', 'Rejected', 'Posted'] as const;
/** List row (BR-FI-173): `unappliedAmount` and `journalId` stay null until the payment is Posted. */
export interface PurchasePaymentSummary {
  id: number; documentNo: string; supplierId: number; supplierCode: string | null; supplierName: string | null;
  businessDate: string; currency: string; amount: string; unappliedAmount: string | null;
  bankAccountId: number; bankAccountCode: string | null; bankAccountName: string | null;
  bankReference: string; status: PurchasePaymentStatus; version: number; journalId: number | null;
}
export interface PurchasePaymentQuery {
  page: number; pageSize: number; keyword?: string; status?: string; from?: string; to?: string; sort?: string;
  unappliedOnly?: boolean;
}
export interface PurchasePaymentDetail {
  id: number; documentNo: string; supplierId: number; supplierCode: string | null; supplierName: string | null;
  bankAccountId: number; bankAccountCode: string | null; bankAccountName: string | null; bankReference: string;
  businessDate: string; currency: string; amount: string; remark: string | null; status: PurchasePaymentStatus; version: number;
  /** Committed unapplied amount and payment journal (same source as the list); null until Posted. */
  unappliedAmount: string | null; journalId: number | null;
}
export interface PurchasePaymentDraft { supplierId: number; bankAccountId: number; bankReference: string; businessDate: string;
  amount: string; remark: string | null; }
export interface PurchasePaymentWorkflowResult { id: number; documentNo: string; status: PurchasePaymentStatus; version: number;
  approval: unknown; posting: unknown | null; }
const API = '/api/v1/ap/purchase-payments';
const DECIMALS = ['amount', 'unappliedAmount'];

/** FI purchase payments (REQ_F4116.3.x, interfaces 6.7–6.9); the server scopes every call to the current company. */
@Injectable({ providedIn: 'root' })
export class PurchasePaymentService {
  private readonly http = inject(HttpClient);
  /** Maps saved-document, MD and posting codes to page messages; anything else falls back to the shared messages. */
  errorKey(error: unknown): string {
    const code = error instanceof HttpErrorResponse ? (error.error as { errorCode?: unknown } | null)?.errorCode : null;
    if (typeof code === 'string') {
      if (code.endsWith('BANK_REFERENCE_DUPLICATE')) return 'fi.purchasePayment.error.reference';
      if (code === 'COMMON.CONCURRENCY.CONFLICT' || code.endsWith('VERSION_CONFLICT') || code.endsWith('SOURCE_CONFLICT')
        || code.endsWith('SOURCE_MISMATCH')) return 'fi.purchasePayment.error.version';
      if (code === 'FI.PURCHASE_PAYMENT.NOT_FOUND' || code.endsWith('SOURCE_NOT_FOUND')) return 'fi.purchasePayment.error.missing';
      if (code.endsWith('INVALID_STATUS') || code.endsWith('APPROVAL_STATE_CHANGED') || code.endsWith('SOURCE_NOT_POSTABLE'))
        return 'fi.purchasePayment.error.status';
      if (code.startsWith('MD.SUPPLIER.')) return 'fi.purchasePayment.error.supplier';
      if (code.includes('FUND_ACCOUNT_')) return 'fi.purchasePayment.error.fund';
      if (code.endsWith('BASE_CURRENCY_MISSING')) return 'fi.purchasePayment.error.currency';
      if (code === 'SYS.NUMBER_RULE.NOT_CONFIGURED') return 'fi.purchasePayment.error.numberRule';
      if (code === 'FI.PURCHASE_PAYMENT_POSTING.MAPPING_MISSING') return 'fi.purchasePayment.error.mapping';
      if (code === 'FI.PURCHASE_PAYMENT_POSTING.ACCOUNT_INVALID') return 'fi.purchasePayment.error.account';
      if (code.startsWith('FI.PURCHASE_PAYMENT_POSTING.')) return 'fi.purchasePayment.error.posting';
      if (code.startsWith('FI.GL_POSTING.')) return `errors.${code}`;
    }
    return apiErrorKey(error, []);
  }
  list(query: PurchasePaymentQuery): Observable<PagedResult<PurchasePaymentSummary>> {
    let params = new HttpParams().set('page', query.page).set('pageSize', query.pageSize);
    for (const key of ['keyword', 'status', 'from', 'to', 'sort'] as const) {
      const value = query[key]?.trim();
      if (value) params = params.set(key, value);
    }
    if (query.unappliedOnly) params = params.set('unappliedOnly', true);
    return this.http.get(API, { params, responseType: 'text' }).pipe(jsonTextErrors(),
      map(text => parseJsonWithDecimalText<PagedResult<PurchasePaymentSummary>>(text, DECIMALS)));
  }
  detail(id: number): Observable<PurchasePaymentDetail> {
    return this.http.get(`${API}/${id}`, { responseType: 'text' }).pipe(jsonTextErrors(),
      map(text => parseJsonWithDecimalText<PurchasePaymentDetail>(text, DECIMALS)));
  }
  /** The amount travels as decimal text; the server reads it with AllowReadingFromString, so no digit is lost. */
  create(draft: PurchasePaymentDraft): Observable<PurchasePaymentDetail> {
    return this.http.post<PurchasePaymentDetail>(API, draft);
  }
  update(id: number, version: number, draft: PurchasePaymentDraft): Observable<PurchasePaymentDetail> {
    return this.http.put<PurchasePaymentDetail>(`${API}/${id}`, { ...draft, version });
  }
  submit(id: number, version: number): Observable<PurchasePaymentWorkflowResult> {
    return this.http.post<PurchasePaymentWorkflowResult>(`${API}/${id}/submit`, { version });
  }
  withdraw(id: number, version: number): Observable<PurchasePaymentWorkflowResult> {
    return this.http.post<PurchasePaymentWorkflowResult>(`${API}/${id}/withdraw`, { version });
  }
  remove(id: number, version: number): Observable<void> {
    return this.http.delete<void>(`${API}/${id}`, { params: new HttpParams().set('version', version) });
  }
}
