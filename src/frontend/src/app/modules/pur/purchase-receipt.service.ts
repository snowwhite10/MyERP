import { HttpClient, HttpErrorResponse, HttpParams, HttpResponse } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { map, Observable, timeout, TimeoutError } from 'rxjs';
import { apiErrorKey, apiErrorTraceId, apiValidationDetails, blobJsonErrors, jsonTextErrors, NETWORK_ERROR_KEY,
  CONFLICT_RELOADED_ERROR_KEY, RATE_LIMITED_ERROR_KEY } from '../../core/http/api-error';
import { parseJsonWithDecimalText } from '../../shared/decimal-text';
import { validIsoDate } from '../../shared/date';
import { SelectDialogQuery } from '../../shared/dialogs/select-dialog';
import { PagedResult } from '../../shared/list-page/table-query';

const API = '/api/v1/pur/purchase-receipts';
/** Quantities and costs stay as the exact server digits (never a JavaScript double). */
const DECIMAL_KEYS = ['totalQuantity', 'quantity', 'unitCost', 'orderedQuantity', 'postedReceived', 'pendingReserved',
  'availableQuantity'] as const;
export const PURCHASE_RECEIPT_EXPORT_FILE = 'purchase-receipts.csv';
export const PURCHASE_RECEIPT_EXPORT_TIMEOUT_MS = 120_000;
/** Saved receipt states (BR-PUR-028): stock is posted only when a receipt becomes Posted. */
export const PURCHASE_RECEIPT_STATUSES = ['Draft', 'PendingApproval', 'Rejected', 'Posted'] as const;
export type PurchaseReceiptStatus = (typeof PURCHASE_RECEIPT_STATUSES)[number];
export const PURCHASE_RECEIPT_SORTS = ['-businessDate', 'businessDate', 'documentNo', '-documentNo'] as const;
export const PURCHASE_RECEIPT_ERROR_CODES = ['PUR.RECEIPT.NOT_FOUND', 'PUR.RECEIPT.EXPORT_LIMIT', 'COMMON.PERMISSION.DENIED',
  'COMMON.CONCURRENCY.CONFLICT', 'PUR.RECEIPT.NOT_SUBMITTABLE', 'PUR.RECEIPT.NOT_DELETABLE', 'PUR.RECEIPT.QUANTITY_EXCEEDED',
  'PUR.RECEIPT.INVALID_SOURCE', 'PUR.RECEIPT.INVALID_LINES', 'PUR.RECEIPT.TRACKING_REQUIRED', 'PUR.RECEIPT.TRACKING_MODE_MISMATCH',
  'PUR.RECEIPT.SERIAL_DUPLICATE', 'PUR.RECEIPT.COST_UNAVAILABLE', 'PUR.RECEIPT.POSTING_CONFLICT', 'PUR.RECEIPT.APPROVAL_STATE_CHANGED'];
/** Errors meaning the saved receipt changed underneath the screen: show the reason, then re-read the saved detail. */
const RELOAD_DETAIL_CODES = ['COMMON.CONCURRENCY.CONFLICT', 'PUR.RECEIPT.NOT_SUBMITTABLE', 'PUR.RECEIPT.NOT_DELETABLE',
  'PUR.RECEIPT.APPROVAL_STATE_CHANGED'];

export interface PurchaseReceiptSummary { id: number; documentNo: string; businessDate: string; purchaseOrderId: number;
  purchaseOrderDocumentNo: string | null; supplierId: number; supplierCode?: string | null; supplierName?: string | null;
  status: PurchaseReceiptStatus; currency: string; lineCount: number; totalQuantity: string; version: number }
export interface PurchaseReceiptTracking { seqNo: number; lotNo: string | null; serialNo: string | null; quantity: string;
  manufactureDate: string | null; expiryDate: string | null }
/** Saved line; order line number and item / warehouse code · name come from GET (007e7a; null on POST / PUT or without MD label).
 * A posted line that recorded only its posted quantity has no warehouse or unit cost (null). */
export interface PurchaseReceiptLine { id: number; lineNumber: number; purchaseOrderLineId: number;
  purchaseOrderLineNumber?: number | null; materialId: number; materialCode?: string | null; materialName?: string | null;
  quantity: string; warehouseId: number | null; warehouseCode?: string | null; warehouseName?: string | null; unitCost: string | null;
  tracking: PurchaseReceiptTracking[] }
export interface PurchaseReceiptDetail { id: number; documentNo: string; status: PurchaseReceiptStatus; version: number;
  purchaseOrderId: number; purchaseOrderNo?: string | null; supplierId: number; supplierCode?: string | null;
  supplierName?: string | null; currency: string; businessDate: string; lines: PurchaseReceiptLine[] }
export interface PurchaseReceiptFilter { keyword: string; from: string; to: string; status: string; purchaseOrderId: number | null }
export interface PurchaseReceiptQuery extends PurchaseReceiptFilter { page: number; pageSize: number; sort: string }
export type PurchaseReceiptFilterIssue = 'range' | 'date' | 'order';
export interface PurchaseReceiptExportFailure { key: string; traceId: string | null; details: string[] }
/** SUBMIT reply: the saved status (PendingApproval, or Posted when the flow has no approval steps) and version. */
export interface PurchaseReceiptActionResult { id: number; documentNo: string; status: PurchaseReceiptStatus; version: number;
  approval?: { status: string } | null }
/**
 * A refused SUBMIT / DELETE: message key, 5xx trace ID, the receipt line a lot / serial refusal points to, field reasons, and
 * what the screen must re-read — the saved detail when the receipt changed, the list when it is gone.
 */
export interface PurchaseReceiptActionFailure { key: string; traceId: string | null; lineNo: number | null; fields: string[];
  reload: 'none' | 'detail' | 'list' }

/** 介面 4.5／4.6 options (007e3a): only PUR.RECEIPT.CREATE or EDIT is needed, never PUR.ORDER.VIEW or MD.VIEW. */
export type PurchaseReceiptTrackingMode = 'None' | 'Lot' | 'Serial';
export interface PurchaseReceiptOrderOption { id: number; documentNo: string; businessDate: string | null; supplierId: number;
  supplierCode: string | null; supplierName: string | null; currency: string; receivableLineCount: number }
/** One order line: available = ordered − posted − pending (reference only; save and submit recheck under lock). */
export interface PurchaseReceiptOrderLineOption { id: number; lineNo: number; materialId: number; materialCode: string | null;
  materialName: string | null; trackingMode: PurchaseReceiptTrackingMode; orderedQuantity: string; postedReceived: string;
  pendingReserved: string; availableQuantity: string; unitCost: string | null }
export interface PurchaseReceiptOrderLines { order: PurchaseReceiptOrderOption; lines: PurchaseReceiptOrderLineOption[] }
export interface PurchaseReceiptWarehouseOption { id: number; code: string; name: string }
/** A lot typed on the form: exact quantity text and optional ISO dates (blank = not sent). */
export interface PurchaseReceiptLotDraft { lotNo: string; quantity: string; manufactureDate: string; expiryDate: string }
/**
 * One receipt row of the form. `lineNumber` is the saved receipt line number (null for a row never saved); a row with a blank
 * quantity is not received and not sent. Serial numbers are typed one per line; lots one entry each.
 */
export interface PurchaseReceiptLineDraft { lineNumber: number | null; purchaseOrderLineId: number;
  trackingMode: PurchaseReceiptTrackingMode; quantity: string; warehouseId: number | null; lots: PurchaseReceiptLotDraft[];
  serials: string }
export interface PurchaseReceiptDraft { purchaseOrderId: number | null; businessDate: string; lines: PurchaseReceiptLineDraft[] }

/** Trimmed, non-blank serial numbers of a row in typed order. */
export function receiptSerials(line: PurchaseReceiptLineDraft): string[] {
  return line.serials.split(/\r?\n/).map(s => s.trim()).filter(s => s.length > 0);
}
/** Rows the user receives (non-blank quantity), in screen order. */
export function receivedLines(draft: PurchaseReceiptDraft): PurchaseReceiptLineDraft[] {
  return draft.lines.filter(line => line.quantity.trim() !== '');
}

/** Line numbers the body sends for the received rows, in the same order (saved numbers kept, new ones from `firstNew`). */
export function receiptLineNumbers(draft: PurchaseReceiptDraft, firstNew = 1): number[] {
  let next = Math.max(1, firstNew);
  return receivedLines(draft).map(line => line.lineNumber ?? next++);
}

/**
 * POST / PUT body: only received rows; a saved row keeps its line number (the server locks its order line), a new row takes the
 * next number above every number ever saved on this receipt (`firstNew`), so a removed saved number is never reused for another
 * order line. Quantities stay exact text; lots carry dates only when typed; serials are quantity 1 each.
 */
export function purchaseReceiptBody(draft: PurchaseReceiptDraft, firstNew = 1): object {
  const numbers = receiptLineNumbers(draft, firstNew);
  return { purchaseOrderId: draft.purchaseOrderId, businessDate: draft.businessDate,
    lines: receivedLines(draft).map((line, index) => ({ lineNumber: numbers[index], purchaseOrderLineId: line.purchaseOrderLineId,
      quantity: line.quantity.trim(), warehouseId: line.warehouseId,
      tracking: line.trackingMode === 'Lot' ? line.lots.map(lot => ({ lotNo: lot.lotNo.trim(), quantity: lot.quantity.trim(),
        manufactureDate: lot.manufactureDate || null, expiryDate: lot.expiryDate || null }))
        : line.trackingMode === 'Serial' ? receiptSerials(line).map(serialNo => ({ serialNo, quantity: '1' })) : [] })) };
}

/** The first reason the typed filters cannot be sent; null when valid (mirrors the server's 400 rules). */
export function purchaseReceiptFilterIssue(filter: PurchaseReceiptFilter): PurchaseReceiptFilterIssue | null {
  if ((filter.from && !validIsoDate(filter.from)) || (filter.to && !validIsoDate(filter.to))) return 'date';
  if (filter.from && filter.to && filter.from > filter.to) return 'range';
  const order = filter.purchaseOrderId;
  if (order !== null && !(Number.isSafeInteger(order) && order > 0)) return 'order';
  return null;
}

/** 介面 4.4 export errors: permission, 10,000-line limit, invalid filters, timeout, network, rate limit; 5xx keeps trace ID. */
export function purchaseReceiptExportFailure(error: unknown): PurchaseReceiptExportFailure {
  const result = (key: string, details: string[] = []) => ({ key, traceId: apiErrorTraceId(error), details });
  if (error instanceof TimeoutError) return result('pur.receipt.exportTimeout');
  if (!(error instanceof HttpErrorResponse)) return result('pur.receipt.exportFailed');
  if (error.status === 0) return result(NETWORK_ERROR_KEY);
  if (error.status === 429) return result(RATE_LIMITED_ERROR_KEY);
  if (error.status === 403) return result('pur.receipt.exportDenied');
  const code = (error.error as { errorCode?: unknown } | null)?.errorCode;
  if (error.status === 422 && code === 'PUR.RECEIPT.EXPORT_LIMIT') return result('errors.PUR.RECEIPT.EXPORT_LIMIT');
  if (error.status === 400) return result('pur.receipt.exportInvalid', apiValidationDetails(error));
  return result('pur.receipt.exportFailed');
}

/** 介面 4.4 SUBMIT / DELETE refusal (REQ_IO_A4.4): reason, the line it names (lot / serial errors carry `lineNo`) and the re-read. */
export function purchaseReceiptActionFailure(error: unknown): PurchaseReceiptActionFailure {
  const body = (error instanceof HttpErrorResponse ? error.error : null) as { errorCode?: unknown; lineNo?: unknown } | null;
  const lineNo = body?.lineNo;
  const reload = error instanceof HttpErrorResponse && error.status === 404 ? 'list'
    : RELOAD_DETAIL_CODES.includes(body?.errorCode as string) ? 'detail' : 'none';
  return { key: reload === 'detail' && body?.errorCode === 'COMMON.CONCURRENCY.CONFLICT' ? CONFLICT_RELOADED_ERROR_KEY
    : apiErrorKey(error, PURCHASE_RECEIPT_ERROR_CODES), traceId: apiErrorTraceId(error),
    lineNo: Number.isSafeInteger(lineNo) && (lineNo as number) > 0 ? lineNo as number : null, fields: apiValidationDetails(error), reload };
}

function optionParams(query: SelectDialogQuery): HttpParams {
  let params = new HttpParams().set('page', query.page).set('pageSize', query.pageSize);
  if (query.keyword.trim()) params = params.set('keyword', query.keyword.trim());
  return params;
}

function filterParams(params: HttpParams, filter: PurchaseReceiptFilter & { sort: string }): HttpParams {
  for (const key of ['keyword', 'from', 'to', 'status', 'sort'] as const) {
    const value = filter[key].trim();
    if (value) params = params.set(key, value);
  }
  if (filter.purchaseOrderId) params = params.set('purchaseOrderId', filter.purchaseOrderId);
  return params;
}

/** Client for 介面 4.4 (WU-PUR-007e1／e2): list, saved detail (also re-read for print), server CSV export, SUBMIT and DELETE. */
@Injectable({ providedIn: 'root' })
export class PurchaseReceiptService {
  private readonly http = inject(HttpClient);
  errorKey(error: unknown): string { return apiErrorKey(error, PURCHASE_RECEIPT_ERROR_CODES); }
  list(query: PurchaseReceiptQuery): Observable<PagedResult<PurchaseReceiptSummary>> {
    const params = filterParams(new HttpParams().set('page', query.page).set('pageSize', query.pageSize), query);
    return this.read<PagedResult<PurchaseReceiptSummary>>(this.http.get(API, { params, responseType: 'text' }));
  }
  get(id: number): Observable<PurchaseReceiptDetail> {
    return this.read<PurchaseReceiptDetail>(this.http.get(`${API}/${id}`, { responseType: 'text' }));
  }
  /** GET /export with the applied filters and sort, never paging; headers follow the interceptor's Accept-Language. */
  export(filter: PurchaseReceiptFilter & { sort: string }): Observable<HttpResponse<Blob>> {
    return this.http.get(`${API}/export`, { params: filterParams(new HttpParams(), filter), observe: 'response', responseType: 'blob' })
      .pipe(blobJsonErrors(), timeout(PURCHASE_RECEIPT_EXPORT_TIMEOUT_MS));
  }
  /** POST /{id}/submit with the saved version: reserves order quantity and starts approval (zero-step flows post stock at once). */
  submit(id: number, version: number): Observable<PurchaseReceiptActionResult> {
    return this.http.post(`${API}/${id}/submit`, { version }, { responseType: 'text' })
      .pipe(jsonTextErrors(), map(text => JSON.parse(text) as PurchaseReceiptActionResult));
  }
  /** DELETE /{id}?version= soft-deletes a Draft receipt (204); its number is never reused. */
  remove(id: number, version: number): Observable<void> {
    return this.http.delete(`${API}/${id}`, { params: new HttpParams().set('version', version), responseType: 'text' })
      .pipe(jsonTextErrors(), map(() => undefined));
  }
  /** GET /order-options: approved orders that still have an open line (keyword = order number; fixed newest-first order). */
  orderOptions(query: SelectDialogQuery): Observable<PagedResult<PurchaseReceiptOrderOption>> {
    return this.read(this.http.get(`${API}/order-options`, { params: optionParams(query), responseType: 'text' }));
  }
  /** GET /order-options/{id}/lines: the order and every line (also fully received ones, so a revision shows its saved rows). */
  orderLines(purchaseOrderId: number): Observable<PurchaseReceiptOrderLines> {
    return this.read(this.http.get(`${API}/order-options/${purchaseOrderId}/lines`, { responseType: 'text' }));
  }
  /** GET /warehouse-options?sort=code: active warehouses of the current company. */
  warehouseOptions(query: SelectDialogQuery): Observable<PagedResult<PurchaseReceiptWarehouseOption>> {
    return this.read(this.http.get(`${API}/warehouse-options`, { params: optionParams(query).set('sort', 'code'), responseType: 'text' }));
  }
  /** POST / saves a Draft (201) without reserving or posting stock. */
  create(draft: PurchaseReceiptDraft): Observable<PurchaseReceiptDetail> {
    return this.read(this.http.post(API, purchaseReceiptBody(draft), { responseType: 'text' }));
  }
  /** GET /{id}/edit: the saved receipt within the EDIT scope (VIEW is not required). */
  getForEdit(id: number): Observable<PurchaseReceiptDetail> {
    return this.read<PurchaseReceiptDetail>(this.http.get(`${API}/${id}/edit`, { responseType: 'text' }));
  }
  /** PUT /{id}?version= replaces every line of a Draft / Rejected receipt (Rejected returns to Draft). */
  update(id: number, version: number, draft: PurchaseReceiptDraft, firstNew: number): Observable<PurchaseReceiptDetail> {
    return this.read(this.http.put(`${API}/${id}`, purchaseReceiptBody(draft, firstNew),
      { params: new HttpParams().set('version', version), responseType: 'text' }));
  }
  private read<T>(request: Observable<string>): Observable<T> {
    return request.pipe(jsonTextErrors(), map(text => parseJsonWithDecimalText<T>(text, DECIMAL_KEYS)));
  }
}
