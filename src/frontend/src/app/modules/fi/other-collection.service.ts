import { HttpClient, HttpErrorResponse, HttpParams } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { map, Observable } from 'rxjs';
import { apiErrorKey, jsonTextErrors } from '../../core/http/api-error';
import { parseJsonWithDecimalText } from '../../shared/decimal-text';
import { PagedResult } from '../../shared/list-page/table-query';

export type OtherCollectionStatus = 'Draft' | 'Pending' | 'Rejected' | 'Approved' | 'Posted';
export const OTHER_COLLECTION_STATUSES = ['Draft', 'Pending', 'Rejected', 'Posted'] as const;
/** One non-AR income row (BR-FI-055): no customer, receivable or unapplied amount. */
export interface OtherCollectionSummary {
  id: number; documentNo: string; payerDescription: string; businessDate: string; currency: string; amount: string;
  incomeCategoryId: number; incomeCategoryCode: string | null; incomeCategoryName: string | null;
  bankAccountId: number; bankAccountCode: string | null; bankAccountName: string | null;
  bankReference: string; status: OtherCollectionStatus; version: number; journalId: number | null;
}
export interface OtherCollectionQuery {
  page: number; pageSize: number; keyword?: string; status?: string; from?: string; to?: string; sort?: string;
}
export interface OtherCollectionMapRow {
  incomeCategoryId: number; incomeCategoryCode: string | null; incomeCategoryName: string | null;
  incomeCategoryActive: boolean; configured: boolean; version: number;
  incomeAccount: { id: number; code: string | null; name: string | null; isActive: boolean; isPostable: boolean; isUsable: boolean } | null;
}
export interface OtherCollectionDetail extends OtherCollectionSummary { remark: string | null; createdAt: string; createdBy: number;
  updatedAt: string | null; updatedBy: number | null; }
/** Editable fields; `amount` stays decimal text so a 19,4 value is never rounded by a JavaScript number. */
export interface OtherCollectionDraft { payerDescription: string; incomeCategoryId: number; bankAccountId: number;
  bankReference: string; businessDate: string; amount: string; remark: string | null; }
export interface OtherCollectionWorkflowResult { id: number; documentNo: string; status: OtherCollectionStatus; version: number;
  approval: unknown; posting: unknown | null; }
const API = '/api/v1/ar/other-collections';

/** WU-FI-007c1/c2 client for `/api/v1/ar/other-collections` (AR.OTHER_COLLECTION.*) and the GL income map (GL.OTHER_COLLECTION_MAP.VIEW). */
@Injectable({ providedIn: 'root' })
export class OtherCollectionService {
  private readonly http = inject(HttpClient);
  /** Maps FI.OTHER_COLLECTION* codes to `fi.otherCollection.error.*`; anything else falls back to the shared keys. */
  errorKey(error: unknown): string {
    const code = error instanceof HttpErrorResponse ? (error.error as { errorCode?: unknown } | null)?.errorCode : null;
    if (typeof code === 'string') {
      if (code.endsWith('BANK_REFERENCE_DUPLICATE')) return 'fi.otherCollection.error.reference';
      if (code === 'COMMON.CONCURRENCY.CONFLICT' || code.endsWith('VERSION_CONFLICT') || code.endsWith('SOURCE_CONFLICT'))
        return 'fi.otherCollection.error.version';
      if (code.endsWith('NOT_FOUND')) return 'fi.otherCollection.error.missing';
      if (code.endsWith('INVALID_STATUS') || code.endsWith('APPROVAL_STATE_CHANGED')) return 'fi.otherCollection.error.status';
      if (code.endsWith('MAPPING_MISSING')) return 'fi.otherCollection.error.mapping';
      if (code.includes('CATEGORY_')) return 'fi.otherCollection.error.category';
      if (code.includes('FUND_ACCOUNT_')) return 'fi.otherCollection.error.fund';
      if (code.endsWith('ACCOUNT_INVALID')) return 'fi.otherCollection.error.account';
      if (code.endsWith('BASE_CURRENCY_MISSING') || code.endsWith('BASE_CURRENCY_CHANGED')) return 'fi.otherCollection.error.currency';
      if (code === 'SYS.NUMBER_RULE.NOT_CONFIGURED') return 'fi.otherCollection.error.numberRule';
      if (code.startsWith('FI.OTHER_COLLECTION_POSTING.')) return 'fi.otherCollection.error.posting';
    }
    return apiErrorKey(error, []);
  }
  list(query: OtherCollectionQuery): Observable<PagedResult<OtherCollectionSummary>> {
    let params = new HttpParams().set('page', query.page).set('pageSize', query.pageSize);
    for (const key of ['keyword', 'status', 'from', 'to', 'sort'] as const) {
      const value = query[key]?.trim();
      if (value) params = params.set(key, value);
    }
    return this.http.get(API, { params, responseType: 'text' }).pipe(jsonTextErrors(),
      map(text => parseJsonWithDecimalText<PagedResult<OtherCollectionSummary>>(text, ['amount'])));
  }
  maps(): Observable<{ items: OtherCollectionMapRow[] }> {
    return this.http.get<{ items: OtherCollectionMapRow[] }>('/api/v1/gl/other-collection-account-map');
  }
  detail(id: number): Observable<OtherCollectionDetail> {
    return this.http.get(`${API}/${id}`, { responseType: 'text' }).pipe(jsonTextErrors(),
      map(text => parseJsonWithDecimalText<OtherCollectionDetail>(text, ['amount'])));
  }
  create(draft: OtherCollectionDraft): Observable<OtherCollectionDetail> {
    return this.http.post<OtherCollectionDetail>(API, draft);
  }
  update(id: number, version: number, draft: OtherCollectionDraft): Observable<OtherCollectionDetail> {
    return this.http.put<OtherCollectionDetail>(`${API}/${id}`, { ...draft, version });
  }
  submit(id: number, version: number): Observable<OtherCollectionWorkflowResult> {
    return this.http.post<OtherCollectionWorkflowResult>(`${API}/${id}/submit`, { version });
  }
  withdraw(id: number, version: number): Observable<OtherCollectionWorkflowResult> {
    return this.http.post<OtherCollectionWorkflowResult>(`${API}/${id}/withdraw`, { version });
  }
  remove(id: number, version: number): Observable<void> {
    return this.http.delete<void>(`${API}/${id}`, { params: new HttpParams().set('version', version) });
  }
}
