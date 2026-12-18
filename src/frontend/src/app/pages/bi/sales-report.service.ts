import { HttpClient, HttpParams, HttpResponse } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { map, Observable } from 'rxjs';
import { blobJsonErrors, jsonTextErrors } from '../../core/http/api-error';
import { countCsvDataRows } from '../../shared/export/csv-export';
import { parseJsonWithDecimalText } from '../../shared/decimal-text';

/** BI sales report views over SD's saved movement set (REQ_F4117.2.2–4, ADR-241/268). */
export type SalesReportView = 'sales-detail' | 'sales-by-product' | 'sales-by-client';
export const SALES_REPORT_VIEWS: readonly SalesReportView[] = ['sales-detail', 'sales-by-product', 'sales-by-client'];

const API = '/api/v1/bi/reports';
export const SALES_REPORT_PAGE_SIZE = 50;
/** The nine ordered/returned/invoiced amounts SD saves per summary row and per currency total. */
const AMOUNT_KEYS = ['orderedNet', 'orderedTax', 'orderedGross', 'returnedNet', 'returnedTax', 'returnedGross',
  'invoicedNet', 'invoicedTax', 'invoicedGross'] as const;
/** Quantities and amounts kept as exact decimal text (decimal(19,4) may exceed a double). */
const DECIMAL_KEYS = ['quantity', 'originalNet', 'originalTax', 'originalGross', 'orderedQuantity', 'deliveredQuantity',
  'returnedQuantity', 'invoicedQuantity', ...AMOUNT_KEYS] as const;

export interface SalesDetailRow {
  /** `Order`, `Delivery`, `Return` or `Invoice`. */
  sourceType: string; documentId: number; documentNo: string | null; businessDate: string;
  lineId: number; lineNo: number; orderId: number; orderLineId: number; deliveryLineId: number | null;
  customerId: number; customerCode: string | null; customerName: string | null; currency: string;
  itemId: number; itemCode: string | null; itemName: string | null; quantity: string;
  /** Delivery (outbound) rows carry no commercial amount (null). */
  originalNet: string | null; originalTax: string | null; originalGross: string | null;
}

export interface SalesAmounts {
  orderedNet: string; orderedTax: string; orderedGross: string; returnedNet: string; returnedTax: string;
  returnedGross: string; invoicedNet: string; invoicedTax: string; invoicedGross: string;
}

interface SalesLineCounts { orderLineCount: number; deliveryLineCount: number; returnLineCount: number; invoiceLineCount: number }

export interface SalesProductRow extends SalesAmounts, SalesLineCounts {
  itemId: number; itemCode: string | null; itemName: string | null; currency: string;
  orderedQuantity: string; deliveredQuantity: string; returnedQuantity: string; invoicedQuantity: string;
}

export interface SalesClientRow extends SalesAmounts, SalesLineCounts {
  customerId: number; customerCode: string | null; customerName: string | null; currency: string;
}

export interface SalesCurrencyTotal extends SalesAmounts { currency: string }

/** Full-set totals; identical across the three views of one saved set. */
export interface SalesMovementTotals extends SalesLineCounts { currencies: SalesCurrencyTotal[] }

export type SalesReportRow = SalesDetailRow | SalesProductRow | SalesClientRow;

export interface SalesReportResult<T extends SalesReportRow = SalesReportRow> {
  from: string; through: string; generatedAt: string; totalCount: number; page: number; pageSize: number;
  totals: SalesMovementTotals; items: T[]; nextToken: string | null; sourceSetToken: string | null;
}

export interface SalesReportCriteria { from: string; through: string; customerId: number | null; itemId: number | null }

/** How a page is read: a fresh capture, the shared saved set (page 1), or a view continuation. */
export type SalesReportCursor = { kind: 'fresh' } | { kind: 'set'; token: string } | { kind: 'next'; token: string; page: number };

export type SalesExportOutcome = { kind: 'saved'; count: number; blob: Blob; fileName: string } | { kind: 'invalid' };

export function parseSalesReportPage(text: string): SalesReportResult {
  return parseJsonWithDecimalText<SalesReportResult>(text, DECIMAL_KEYS);
}

/** `sales-detail-20261101-20261130.csv`, the name the server puts in Content-Disposition. */
export function salesExportFileName(view: SalesReportView, criteria: SalesReportCriteria): string {
  return `${view}-${criteria.from.replaceAll('-', '')}-${criteria.through.replaceAll('-', '')}.csv`;
}

/**
 * Total rows the server appends per currency (ADR-268): detail has one amount triple, so it writes ordered, returned
 * and invoiced total rows; each summary writes one row with all nine amounts.
 */
export function salesTotalRowsPerCurrency(view: SalesReportView): number {
  return view === 'sales-detail' ? 3 : 1;
}

/**
 * The export has a header, one row per saved row and the owner's total rows. It is downloaded only when the data rows
 * equal `X-Export-Row-Count` + `totalRows`.
 */
export async function checkSalesExport(response: HttpResponse<Blob>, totalRows: number,
  fileName: string): Promise<SalesExportOutcome> {
  const raw = response.headers.get('X-Export-Row-Count');
  const count = raw !== null && /^\d{1,9}$/.test(raw) ? Number(raw) : Number.NaN;
  if (!Number.isSafeInteger(count) || !response.body) return { kind: 'invalid' };
  let rows: number | null;
  try { rows = countCsvDataRows(await response.body.text()); } catch { return { kind: 'invalid' }; }
  if (rows === null || rows !== count + totalRows) return { kind: 'invalid' };
  return { kind: 'saved', count, blob: response.body, fileName };
}

@Injectable({ providedIn: 'root' })
export class SalesReportService {
  private readonly http = inject(HttpClient);

  read(view: SalesReportView, criteria: SalesReportCriteria, cursor: SalesReportCursor): Observable<SalesReportResult> {
    let params = this.params(criteria).set('page', cursor.kind === 'next' ? cursor.page : 1);
    if (cursor.kind === 'set') params = params.set('sourceSetToken', cursor.token);
    if (cursor.kind === 'next') params = params.set('continuationToken', cursor.token);
    return this.http.get(`${API}/${view}`, { params, responseType: 'text' })
      .pipe(jsonTextErrors(), map(parseSalesReportPage));
  }

  /** CSV of the viewed saved set: same filters and page size, page 1, the viewed sourceSetToken. */
  export(view: SalesReportView, criteria: SalesReportCriteria, sourceSetToken: string): Observable<HttpResponse<Blob>> {
    const params = this.params(criteria).set('page', 1).set('sourceSetToken', sourceSetToken);
    return this.http.get(`${API}/${view}/export`, { params, observe: 'response', responseType: 'blob' })
      .pipe(blobJsonErrors());
  }

  private params(criteria: SalesReportCriteria): HttpParams {
    let params = new HttpParams().set('from', criteria.from).set('through', criteria.through);
    if (criteria.customerId) params = params.set('customerId', criteria.customerId);
    if (criteria.itemId) params = params.set('itemId', criteria.itemId);
    return params.set('pageSize', SALES_REPORT_PAGE_SIZE);
  }
}
