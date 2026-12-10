import { HttpClient, HttpParams } from '@angular/common/http';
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

/** WU-FI-007c1 client for `/api/v1/ar/other-collections` (AR.OTHER_COLLECTION.VIEW) and the GL income map (GL.OTHER_COLLECTION_MAP.VIEW). */
@Injectable({ providedIn: 'root' })
export class OtherCollectionService {
  private readonly http = inject(HttpClient);
  errorKey(error: unknown): string { return apiErrorKey(error, []); }
  list(query: OtherCollectionQuery): Observable<PagedResult<OtherCollectionSummary>> {
    let params = new HttpParams().set('page', query.page).set('pageSize', query.pageSize);
    for (const key of ['keyword', 'status', 'from', 'to', 'sort'] as const) {
      const value = query[key]?.trim();
      if (value) params = params.set(key, value);
    }
    return this.http.get('/api/v1/ar/other-collections', { params, responseType: 'text' }).pipe(jsonTextErrors(),
      map(text => parseJsonWithDecimalText<PagedResult<OtherCollectionSummary>>(text, ['amount'])));
  }
  maps(): Observable<{ items: OtherCollectionMapRow[] }> {
    return this.http.get<{ items: OtherCollectionMapRow[] }>('/api/v1/gl/other-collection-account-map');
  }
}
