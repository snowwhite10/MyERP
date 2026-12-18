import { HttpClient, HttpParams, HttpResponse } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { map, Observable } from 'rxjs';
import { blobJsonErrors, jsonTextErrors } from '../../core/http/api-error';
import { countCsvDataRows } from '../../shared/export/csv-export';
import { parseJsonWithDecimalText } from '../../shared/decimal-text';

/** BI purchase report views over PUR's saved movement set (REQ_F4117.1.2–4, ADR-241/267). */
export type PurchaseReportView = 'purchase-detail' | 'purchase-by-product' | 'purchase-by-supplier';
export const PURCHASE_REPORT_VIEWS: readonly PurchaseReportView[] = ['purchase-detail', 'purchase-by-product', 'purchase-by-supplier'];

const API = '/api/v1/bi/reports';
export const PURCHASE_REPORT_PAGE_SIZE = 50;
/** Quantities, prices and amounts kept as exact decimal text (decimal(19,4) may exceed a double). */
const DECIMAL_KEYS = ['quantity', 'unitPrice', 'originalNet', 'originalTax', 'originalGross', 'orderedQuantity',
  'postedReceivedQuantity', 'postedReturnedQuantity', 'orderedNet', 'orderedTax', 'orderedGross'] as const;

export interface PurchaseDetailRow {
  /** `Order`, `Receipt` or `Return`. */
  sourceType: string; documentId: number; documentNo: string | null; businessDate: string; status: string;
  lineId: number; lineNo: number; orderId: number; orderLineId: number; receiptLineId: number | null;
  supplierId: number; supplierCode: string | null; supplierName: string | null; currency: string;
  materialId: number; materialCode: string | null; materialName: string | null; quantity: string; unitPrice: string;
  /** Saved amounts exist on order rows only; receipt/return rows are null. */
  originalNet: string | null; originalTax: string | null; originalGross: string | null;
}

export interface PurchaseProductRow {
  materialId: number; materialCode: string | null; materialName: string | null; currency: string;
  orderLineCount: number; receiptLineCount: number; returnLineCount: number; orderedQuantity: string;
  postedReceivedQuantity: string; postedReturnedQuantity: string; orderedNet: string; orderedTax: string; orderedGross: string;
}

export interface PurchaseSupplierRow {
  supplierId: number; supplierCode: string | null; supplierName: string | null; currency: string;
  orderLineCount: number; receiptLineCount: number; returnLineCount: number;
  orderedNet: string; orderedTax: string; orderedGross: string;
}

export interface PurchaseCurrencyTotal { currency: string; orderedNet: string; orderedTax: string; orderedGross: string }

/** Full-set totals; identical across the three views of one saved set. */
export interface PurchaseMovementTotals {
  orderLineCount: number; receiptLineCount: number; returnLineCount: number; currencies: PurchaseCurrencyTotal[];
}

export type PurchaseReportRow = PurchaseDetailRow | PurchaseProductRow | PurchaseSupplierRow;

export interface PurchaseReportResult<T extends PurchaseReportRow = PurchaseReportRow> {
  from: string; through: string; generatedAt: string; totalCount: number; page: number; pageSize: number;
  totals: PurchaseMovementTotals; items: T[]; nextToken: string | null; sourceSetToken: string | null;
}

export interface PurchaseReportCriteria { from: string; through: string; supplierId: number | null; materialId: number | null }

/** How a page is read: a fresh capture, the shared saved set (page 1), or a view continuation. */
export type PurchaseReportCursor = { kind: 'fresh' } | { kind: 'set'; token: string } | { kind: 'next'; token: string; page: number };

export type PurchaseExportOutcome = { kind: 'saved'; count: number; blob: Blob; fileName: string } | { kind: 'invalid' };

export function parsePurchaseReportPage(text: string): PurchaseReportResult {
  return parseJsonWithDecimalText<PurchaseReportResult>(text, DECIMAL_KEYS);
}

/** `purchase-detail-20261101-20261130.csv`, the name the server puts in Content-Disposition. */
export function purchaseExportFileName(view: PurchaseReportView, criteria: PurchaseReportCriteria): string {
  return `${view}-${criteria.from.replaceAll('-', '')}-${criteria.through.replaceAll('-', '')}.csv`;
}

/**
 * The export has a header, one row per saved row and one total row per currency (ADR-267). It is downloaded only when
 * the data rows equal `X-Export-Row-Count` + the number of currencies of the viewed set.
 */
export async function checkPurchaseExport(response: HttpResponse<Blob>, currencies: number,
  fileName: string): Promise<PurchaseExportOutcome> {
  const raw = response.headers.get('X-Export-Row-Count');
  const count = raw !== null && /^\d{1,9}$/.test(raw) ? Number(raw) : Number.NaN;
  if (!Number.isSafeInteger(count) || !response.body) return { kind: 'invalid' };
  let rows: number | null;
  try { rows = countCsvDataRows(await response.body.text()); } catch { return { kind: 'invalid' }; }
  if (rows === null || rows !== count + currencies) return { kind: 'invalid' };
  return { kind: 'saved', count, blob: response.body, fileName };
}

@Injectable({ providedIn: 'root' })
export class PurchaseReportService {
  private readonly http = inject(HttpClient);

  read(view: PurchaseReportView, criteria: PurchaseReportCriteria, cursor: PurchaseReportCursor): Observable<PurchaseReportResult> {
    let params = this.params(criteria).set('page', cursor.kind === 'next' ? cursor.page : 1);
    if (cursor.kind === 'set') params = params.set('sourceSetToken', cursor.token);
    if (cursor.kind === 'next') params = params.set('continuationToken', cursor.token);
    return this.http.get(`${API}/${view}`, { params, responseType: 'text' })
      .pipe(jsonTextErrors(), map(parsePurchaseReportPage));
  }

  /** CSV of the viewed saved set: same filters and page size, page 1, the viewed sourceSetToken. */
  export(view: PurchaseReportView, criteria: PurchaseReportCriteria, sourceSetToken: string): Observable<HttpResponse<Blob>> {
    const params = this.params(criteria).set('page', 1).set('sourceSetToken', sourceSetToken);
    return this.http.get(`${API}/${view}/export`, { params, observe: 'response', responseType: 'blob' })
      .pipe(blobJsonErrors());
  }

  private params(criteria: PurchaseReportCriteria): HttpParams {
    let params = new HttpParams().set('from', criteria.from).set('through', criteria.through);
    if (criteria.supplierId) params = params.set('supplierId', criteria.supplierId);
    if (criteria.materialId) params = params.set('materialId', criteria.materialId);
    return params.set('pageSize', PURCHASE_REPORT_PAGE_SIZE);
  }
}
