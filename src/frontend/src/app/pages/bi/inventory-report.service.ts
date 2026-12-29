import { HttpClient, HttpParams, HttpResponse } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { map, Observable } from 'rxjs';
import { blobJsonErrors, jsonTextErrors } from '../../core/http/api-error';
import { countCsvDataRows } from '../../shared/export/csv-export';
import { parseJsonWithDecimalText } from '../../shared/decimal-text';

/** BI inventory report views over INV's saved Posted movement set (REQ_F4116.3.1–3, ADR-263/265/269). */
export type InventoryReportView = 'inventory-balance' | 'inventory-flow-detail' | 'inventory-flow-summary';
export const INVENTORY_REPORT_VIEWS: readonly InventoryReportView[] = ['inventory-balance', 'inventory-flow-detail', 'inventory-flow-summary'];

const API = '/api/v1/bi/reports';
export const INVENTORY_REPORT_PAGE_SIZE = 50;
/** Base-unit quantities kept as exact decimal text (decimal(19,6) may exceed a double). */
const DECIMAL_KEYS = ['quantity', 'openingQuantity', 'inboundQuantity', 'outboundQuantity', 'closingQuantity'] as const;

/** One Posted INV movement; a transfer has one In and one Out row. */
export interface InventoryDetailRow {
  movementId: number; sourceType: string; sourceId: number; sourceLineNo: number;
  /** `In` or `Out`. */
  direction: string; itemId: number; warehouseId: number; locationId: number | null; quantity: string;
  businessDate: string; postedAt: string;
  /** Source document number from the owning module (INV, PUR or SD); null when the source has none (opening stock). */
  documentNo?: string | null;
}

/** Opening + inbound − outbound = closing for one item/warehouse/location key. */
export interface InventoryBalanceRow {
  itemId: number; warehouseId: number; locationId: number | null; openingQuantity: string; inboundQuantity: string;
  outboundQuantity: string; closingQuantity: string; negativeClosing: boolean;
}

export interface InventorySummaryRow {
  itemId: number; warehouseId: number; locationId: number | null; direction: string; movementCount: number; quantity: string;
}

/** Full-set counts, identical across the three views of one saved set. INV gives no quantity totals across items. */
export interface InventoryFlowTotals {
  sourceRowCount: number; openingRowCount: number; movementCount: number; inboundCount: number; outboundCount: number;
  balanceRowCount: number; negativeClosingCount: number;
}

export type InventoryReportRow = InventoryDetailRow | InventoryBalanceRow | InventorySummaryRow;

export interface InventoryReportResult<T extends InventoryReportRow = InventoryReportRow> {
  from: string; through: string; queriedAt: string; expiresAt: string; totalCount: number; page: number; pageSize: number;
  totals: InventoryFlowTotals; items: T[]; nextToken: string | null; sourceSetToken: string | null;
}

export interface InventoryReportCriteria {
  from: string; through: string; itemId: number | null; warehouseId: number | null; locationId: number | null;
}

/** How a page is read: a fresh capture, the shared saved set (page 1), or a view continuation. */
export type InventoryReportCursor = { kind: 'fresh' } | { kind: 'set'; token: string } | { kind: 'next'; token: string; page: number };

export type InventoryExportOutcome = { kind: 'saved'; count: number; blob: Blob; fileName: string } | { kind: 'invalid' };

export function parseInventoryReportPage(text: string): InventoryReportResult {
  return parseJsonWithDecimalText<InventoryReportResult>(text, DECIMAL_KEYS);
}

/** `inventory-balance-20261101-20261130.csv`, the name the server puts in Content-Disposition. */
export function inventoryExportFileName(view: InventoryReportView, criteria: InventoryReportCriteria): string {
  return `${view}-${criteria.from.replaceAll('-', '')}-${criteria.through.replaceAll('-', '')}.csv`;
}

/**
 * The export has a header and one row per saved row; INV quantities are in different base units per item, so the
 * server writes no total row (ADR-269). It is downloaded only when the data rows equal `X-Export-Row-Count`.
 */
export async function checkInventoryExport(response: HttpResponse<Blob>, fileName: string): Promise<InventoryExportOutcome> {
  const raw = response.headers.get('X-Export-Row-Count');
  const count = raw !== null && /^\d{1,9}$/.test(raw) ? Number(raw) : Number.NaN;
  if (!Number.isSafeInteger(count) || !response.body) return { kind: 'invalid' };
  let rows: number | null;
  try { rows = countCsvDataRows(await response.body.text()); } catch { return { kind: 'invalid' }; }
  if (rows === null || rows !== count) return { kind: 'invalid' };
  return { kind: 'saved', count, blob: response.body, fileName };
}

@Injectable({ providedIn: 'root' })
export class InventoryReportService {
  private readonly http = inject(HttpClient);

  read(view: InventoryReportView, criteria: InventoryReportCriteria, cursor: InventoryReportCursor): Observable<InventoryReportResult> {
    let params = this.params(criteria).set('page', cursor.kind === 'next' ? cursor.page : 1);
    if (cursor.kind === 'set') params = params.set('sourceSetToken', cursor.token);
    if (cursor.kind === 'next') params = params.set('continuationToken', cursor.token);
    return this.http.get(`${API}/${view}`, { params, responseType: 'text' })
      .pipe(jsonTextErrors(), map(parseInventoryReportPage));
  }

  /** CSV of the viewed saved set: same filters and page size, page 1, the viewed sourceSetToken. */
  export(view: InventoryReportView, criteria: InventoryReportCriteria, sourceSetToken: string): Observable<HttpResponse<Blob>> {
    const params = this.params(criteria).set('page', 1).set('sourceSetToken', sourceSetToken);
    return this.http.get(`${API}/${view}/export`, { params, observe: 'response', responseType: 'blob' })
      .pipe(blobJsonErrors());
  }

  private params(criteria: InventoryReportCriteria): HttpParams {
    let params = new HttpParams().set('from', criteria.from).set('through', criteria.through);
    if (criteria.itemId) params = params.set('itemId', criteria.itemId);
    if (criteria.warehouseId) params = params.set('warehouseId', criteria.warehouseId);
    if (criteria.locationId) params = params.set('locationId', criteria.locationId);
    return params.set('pageSize', INVENTORY_REPORT_PAGE_SIZE);
  }
}
