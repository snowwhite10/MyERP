import { HttpClient, HttpParams, HttpResponse } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { map, Observable } from 'rxjs';
import { jsonTextErrors } from '../../core/http/api-error';
import { parseJsonWithDecimalText } from '../../shared/decimal-text';

/** 基本單位數量保留伺服器原始十進位文字（decimal(19,6) 可能超過 double 精度）。 */
const DECIMAL_KEYS = ['openingQuantity', 'inboundQuantity', 'outboundQuantity', 'closingQuantity'] as const;

export interface StockFlowFilters {
  from: string; to: string; itemId?: number; warehouseId?: number; locationId?: number;
  page?: number; pageSize?: number;
}
export interface StockFlowRow {
  itemId: number; warehouseId: number; locationId: number | null;
  openingQuantity: string; inboundQuantity: string; outboundQuantity: string;
  closingQuantity: string; negativeClosing: boolean;
}
export interface StockFlowPage {
  queriedAt: string; totalCount: number; items: StockFlowRow[]; page: number; pageSize: number;
}

@Injectable({ providedIn: 'root' })
export class StockFlowService {
  private readonly http = inject(HttpClient);
  private readonly path = '/api/v1/inv/reports/stock-flow';
  private params(filters: StockFlowFilters): HttpParams {
    let params = new HttpParams().set('from', filters.from).set('to', filters.to);
    for (const key of ['itemId', 'warehouseId', 'locationId', 'page', 'pageSize'] as const) {
      const value = filters[key];
      if (value !== undefined && value !== null) params = params.set(key, value);
    }
    return params;
  }
  query(filters: StockFlowFilters): Observable<StockFlowPage> {
    return this.http.get(this.path, { params: this.params(filters), responseType: 'text' }).pipe(jsonTextErrors(),
      map(text => parseJsonWithDecimalText<StockFlowPage>(text, DECIMAL_KEYS)));
  }
  export(filters: StockFlowFilters): Observable<HttpResponse<Blob>> {
    return this.http.get(this.path + '/export', { params: this.params(filters), observe: 'response', responseType: 'blob' });
  }
}
