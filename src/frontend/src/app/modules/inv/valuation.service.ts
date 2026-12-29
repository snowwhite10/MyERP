import { HttpClient, HttpParams } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { map, Observable } from 'rxjs';
import { apiErrorKey, jsonTextErrors } from '../../core/http/api-error';
import { parseJsonWithDecimalText } from '../../shared/decimal-text';
import { PagedResult } from '../../shared/list-page/table-query';

const DECIMAL_KEYS = ['onHand', 'value', 'averageUnitCost', 'unpricedQuantity'] as const;

export interface ValuationItemOption { id: number; code: string; name: string }

/** 數量、金額與成本保留伺服器原始十進位文字，不經浮點。 */
export interface InventoryValuation {
  itemId: number;
  cutoffPostedAt: string | null;
  onHand: string;
  value: string | null;
  averageUnitCost: string | null;
  unpricedQuantity: string;
  status: 'Valued' | 'Unpriced';
  movementCount: number;
  provisional: boolean;
}

@Injectable({ providedIn: 'root' })
export class ValuationService {
  private readonly http = inject(HttpClient);
  items(page: number, pageSize: number): Observable<PagedResult<ValuationItemOption>> {
    return this.http.get<PagedResult<ValuationItemOption>>('/api/v1/inv/valuations/items',
      { params: new HttpParams().set('page', page).set('pageSize', pageSize) });
  }
  item(itemId: number, cutoffPostedAt?: string): Observable<InventoryValuation> {
    const params = cutoffPostedAt ? new HttpParams().set('cutoffPostedAt', cutoffPostedAt) : new HttpParams();
    return this.http.get(`/api/v1/inv/valuations/items/${itemId}`, { params, responseType: 'text' }).pipe(jsonTextErrors(),
      map(text => parseJsonWithDecimalText<InventoryValuation>(text, DECIMAL_KEYS)));
  }
  errorKey(error: unknown): string {
    return apiErrorKey(error, ['INV.VALUATION.INVALID_SCOPE', 'INV.VALUATION.NEGATIVE_POOL',
      'INV.VALUATION.TRANSFER_UNPAIRED', 'INV.VALUATION.OVERFLOW', 'MD.ITEM.NOT_FOUND', 'COMMON.PERMISSION.DENIED']);
  }
}
