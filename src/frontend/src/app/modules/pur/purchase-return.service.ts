import { HttpClient, HttpErrorResponse, HttpParams, HttpResponse } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { catchError, map, Observable, throwError, timeout, TimeoutError } from 'rxjs';
import { apiErrorKey, apiErrorTraceId, apiValidationDetails, blobJsonErrors, jsonTextErrors, NETWORK_ERROR_KEY,
  CONFLICT_RELOADED_ERROR_KEY, RATE_LIMITED_ERROR_KEY } from '../../core/http/api-error';
import { parseJsonWithDecimalText } from '../../shared/decimal-text';
import { validIsoDate } from '../../shared/date';
import { SelectDialogQuery } from '../../shared/dialogs/select-dialog';
import { PagedResult } from '../../shared/list-page/table-query';

const API = '/api/v1/pur/purchase-returns';
/** Quantities, costs and amounts stay as the exact server digits (never a JavaScript double). */
const DECIMAL_KEYS = ['totalQuantity', 'returnAmount', 'quantity', 'receiptUnitCost', 'originalUnitCost', 'returnableQuantity',
  'receivedQuantity', 'postedReturned', 'pendingReturnReserved', 'invoicedOrMatched', 'uninvoicedReturnable', 'unitCost'] as const;
export const PURCHASE_RETURN_EXPORT_FILE = 'purchase-returns.csv';
export const PURCHASE_RETURN_EXPORT_TIMEOUT_MS = 120_000;
/** Saved return states (BR-PUR-032): stock leaves the warehouse only when a return becomes Posted. */
export const PURCHASE_RETURN_STATUSES = ['Draft', 'PendingApproval', 'Rejected', 'Posted'] as const;
export type PurchaseReturnStatus = (typeof PURCHASE_RETURN_STATUSES)[number];
export const PURCHASE_RETURN_SORTS = ['-businessDate', 'businessDate', 'documentNo', '-documentNo'] as const;
export const PURCHASE_RETURN_ERROR_CODES = ['PUR.RETURN.NOT_FOUND', 'PUR.RETURN.EXPORT_LIMIT', 'COMMON.PERMISSION.DENIED',
  'COMMON.CONCURRENCY.CONFLICT', 'PUR.RETURN.NOT_SUBMITTABLE', 'PUR.RETURN.NOT_DELETABLE', 'PUR.RETURN.INVALID_SOURCE',
  'PUR.RETURN.QUANTITY_EXCEEDED', 'PUR.RETURN.INVOICED_QUANTITY_EXCEEDED', 'PUR.RETURN.TRACKING_REQUIRED', 'PUR.RETURN.INVALID_LINES',
  'PUR.RETURN.COST_UNAVAILABLE', 'PUR.RETURN.POSTING_CONFLICT', 'PUR.RETURN.APPROVAL_STATE_CHANGED',
  // A zero-step SUBMIT posts at once: INV stock / lot / serial / original-receipt refusals arrive with their own codes.
  'INV.STOCK.INSUFFICIENT', 'INV.LOT.INSUFFICIENT', 'INV.LOT.NOT_FOUND', 'INV.SERIAL.NOT_AVAILABLE', 'INV.SERIAL.NOT_FOUND',
  'INV.PURCHASE_RETURN.ITEM_MISMATCH', 'INV.PURCHASE_RETURN.ORIGINAL_NOT_FOUND', 'INV.PURCHASE_RETURN.ORIGINAL_NOT_RECEIPT',
  'INV.PURCHASE_RETURN.QUANTITY_EXCEEDED', 'INV.PURCHASE_RETURN.TRACKING_NOT_FROM_ORIGINAL'];
/** Errors meaning the saved return changed underneath the screen: show the reason, then re-read the saved detail. */
const RELOAD_DETAIL_CODES = ['COMMON.CONCURRENCY.CONFLICT', 'PUR.RETURN.NOT_SUBMITTABLE', 'PUR.RETURN.NOT_DELETABLE',
  'PUR.RETURN.APPROVAL_STATE_CHANGED'];
/** Quantities inside a refusal's `receiptLines` stay exact text too. */
const SHORTAGE_DECIMAL_KEYS = ['requested', 'returnable', 'invoicedOrMatched'] as const;

/**
 * LIST row (007c5). `returnAmount` is the base-currency Σ round(quantity × cost, 4); until Posted it uses the receipt unit cost
 * and `amountEstimated` is true, after posting it uses the original inventory receipt cost.
 */
export interface PurchaseReturnSummary { id: number; documentNo: string; businessDate: string; purchaseOrderId: number;
  purchaseOrderDocumentNo: string | null; supplierId: number; supplierCode?: string | null; supplierName?: string | null;
  status: PurchaseReturnStatus; currency: string; lineCount: number;
  totalQuantity: string; returnAmount: string; amountEstimated: boolean; version: number }
export interface PurchaseReturnTracking { seqNo: number; lotNo: string | null; serialNo: string | null; quantity: string }
/**
 * A saved return line: its Posted receipt line, the receipt cost, and the original inventory cost (null until Posted); item and
 * warehouse code · name come from GET (007e7a; null on POST / PUT or without MD label).
 */
export interface PurchaseReturnLine { id: number; lineNumber: number; receiptId: number; receiptDocumentNo: string;
  receiptLineId: number; receiptLineNumber: number; materialId: number; materialCode?: string | null; materialName?: string | null;
  warehouseId: number; warehouseCode?: string | null; warehouseName?: string | null; locationId: number | null;
  quantity: string; receiptUnitCost: string; originalUnitCost: string | null; returnableQuantity: string;
  tracking: PurchaseReturnTracking[] }
export interface PurchaseReturnDetail { id: number; documentNo: string; status: PurchaseReturnStatus; version: number;
  purchaseOrderId: number; purchaseOrderNo: string | null; supplierId: number; supplierCode?: string | null;
  supplierName?: string | null; currency: string; businessDate: string;
  lines: PurchaseReturnLine[] }
export interface PurchaseReturnFilter { keyword: string; from: string; to: string; status: string; purchaseOrderId: number | null }
export interface PurchaseReturnQuery extends PurchaseReturnFilter { page: number; pageSize: number; sort: string }
export type PurchaseReturnFilterIssue = 'range' | 'date' | 'order';
export interface PurchaseReturnExportFailure { key: string; traceId: string | null; details: string[] }
/** SUBMIT reply: the saved status (PendingApproval, or Posted when the flow has no approval steps) and version. */
export interface PurchaseReturnActionResult { id: number; documentNo: string; status: PurchaseReturnStatus; version: number;
  approval?: { status: string } | null }
/** One source receipt line a SUBMIT refused for quantity: requested vs still returnable (and invoiced / matched when limited by invoices). */
export interface PurchaseReturnShortage { receiptLineId: number; requested: string; returnable: string; invoicedOrMatched: string | null }
/**
 * A refused SUBMIT / DELETE: message key, 5xx trace ID, the return line numbers it names, per receipt-line shortages, field
 * reasons, and what the screen must re-read — the saved detail when the return changed, the list when it is gone.
 */
export interface PurchaseReturnActionFailure { key: string; traceId: string | null; lineNos: number[]; shortages: PurchaseReturnShortage[];
  fields: string[]; reload: 'none' | 'detail' | 'list' }

/** 介面 4.17／4.18 options (007e5a): only PUR.RETURN.CREATE or EDIT is needed, never ORDER / RECEIPT.VIEW or MD.VIEW. */
export type PurchaseReturnTrackingMode = 'None' | 'Lot' | 'Serial';
export interface PurchaseReturnOrderOption { id: number; documentNo: string; businessDate: string | null; supplierId: number;
  supplierCode: string | null; supplierName: string | null; currency: string; returnableLineCount: number }
/**
 * One Posted receipt line of the order (also fully returned ones, so a revision shows its saved rows). `returnableQuantity` is the
 * draft-save limit; `uninvoicedReturnable` additionally excludes invoiced / matched quantity (the SUBMIT limit). Reference only.
 */
export interface PurchaseReturnOrderLineOption { receiptId: number; receiptDocumentNo: string; receiptDate: string | null;
  receiptLineId: number; receiptLineNumber: number; materialId: number; materialCode: string | null; materialName: string | null;
  trackingMode: PurchaseReturnTrackingMode; warehouseId: number; warehouseCode: string | null; warehouseName: string | null;
  receivedQuantity: string; postedReturned: string; pendingReturnReserved: string; invoicedOrMatched: string;
  returnableQuantity: string; uninvoicedReturnable: string; unitCost: string; tracking: PurchaseReturnTracking[] }
export interface PurchaseReturnOrderLines { order: PurchaseReturnOrderOption; lines: PurchaseReturnOrderLineOption[] }
export interface PurchaseReturnWarehouseOption { id: number; code: string; name: string }
/** A lot captured on the receipt line; `quantity` is what this return takes from it (blank = none). */
export interface PurchaseReturnLotDraft { lotNo: string; captured: string; quantity: string }
/**
 * One return row of the form, for one Posted receipt line. `lineNumber` is the saved return line number (null for a row never
 * saved); a blank quantity means not returned and the row is not sent. `warehouseId` null issues from the receipt warehouse.
 */
export interface PurchaseReturnLineDraft { lineNumber: number | null; receiptLineId: number; trackingMode: PurchaseReturnTrackingMode;
  quantity: string; warehouseId: number | null; lots: PurchaseReturnLotDraft[]; serials: string[] }
export interface PurchaseReturnDraft { purchaseOrderId: number | null; businessDate: string; lines: PurchaseReturnLineDraft[] }

/** Rows the user returns (non-blank quantity), in screen order. */
export function returnedLines(draft: PurchaseReturnDraft): PurchaseReturnLineDraft[] {
  return draft.lines.filter(line => line.quantity.trim() !== '');
}
/** Line numbers the body sends for the returned rows, in the same order (saved numbers kept, new ones from `firstNew`). */
export function returnLineNumbers(draft: PurchaseReturnDraft, firstNew = 1): number[] {
  let next = Math.max(1, firstNew);
  return returnedLines(draft).map(line => line.lineNumber ?? next++);
}
/**
 * POST / PUT body: only returned rows; a saved row keeps its number, a new row takes the next number above every number ever
 * saved (`firstNew`). Quantities stay exact text; `warehouseId` null lets the server use the receipt warehouse; lots carry only
 * the ones given a quantity, serials are quantity 1 each.
 */
export function purchaseReturnBody(draft: PurchaseReturnDraft, firstNew = 1): object {
  const numbers = returnLineNumbers(draft, firstNew);
  return { purchaseOrderId: draft.purchaseOrderId, businessDate: draft.businessDate,
    lines: returnedLines(draft).map((line, index) => ({ lineNumber: numbers[index], receiptLineId: line.receiptLineId,
      quantity: line.quantity.trim(), warehouseId: line.warehouseId,
      tracking: line.trackingMode === 'Lot' ? line.lots.filter(lot => lot.quantity.trim()).map(lot => ({ lotNo: lot.lotNo, quantity: lot.quantity.trim() }))
        : line.trackingMode === 'Serial' ? line.serials.map(serialNo => ({ serialNo, quantity: '1' })) : [] })) };
}

function optionParams(query: SelectDialogQuery): HttpParams {
  let params = new HttpParams().set('page', query.page).set('pageSize', query.pageSize);
  if (query.keyword.trim()) params = params.set('keyword', query.keyword.trim());
  return params;
}

const positiveInts =(value: unknown): number[] => (Array.isArray(value) ? value : [value])
  .filter((n): n is number => Number.isSafeInteger(n) && (n as number) > 0);
const decimalText = (value: unknown): string | null => typeof value === 'string' ? value : typeof value === 'number' ? String(value) : null;

/** 介面 4.16 SUBMIT / DELETE refusal (REQ_IO_A4.16): reason, the return lines and receipt-line shortages it names, and the re-read. */
export function purchaseReturnActionFailure(error: unknown): PurchaseReturnActionFailure {
  const body = (error instanceof HttpErrorResponse ? error.error : null) as
    { errorCode?: unknown; lineNo?: unknown; lineNos?: unknown; receiptLines?: unknown } | null;
  const reload = error instanceof HttpErrorResponse && error.status === 404 ? 'list'
    : RELOAD_DETAIL_CODES.includes(body?.errorCode as string) ? 'detail' : 'none';
  const lineNos = [...new Set([...positiveInts(body?.lineNos), ...positiveInts(body?.lineNo)])].sort((a, b) => a - b).slice(0, 50);
  const shortages = (Array.isArray(body?.receiptLines) ? body.receiptLines as Record<string, unknown>[] : []).slice(0, 50)
    .flatMap(s => {
      const requested = decimalText(s?.['requested']); const returnable = decimalText(s?.['returnable']);
      const id = s?.['receiptLineId'];
      return Number.isSafeInteger(id) && requested !== null && returnable !== null
        ? [{ receiptLineId: id as number, requested, returnable, invoicedOrMatched: decimalText(s['invoicedOrMatched']) }] : [];
    });
  return { key: reload === 'detail' && body?.errorCode === 'COMMON.CONCURRENCY.CONFLICT' ? CONFLICT_RELOADED_ERROR_KEY
    : apiErrorKey(error, PURCHASE_RETURN_ERROR_CODES), traceId: apiErrorTraceId(error), lineNos, shortages,
    fields: apiValidationDetails(error), reload };
}

/** Like `jsonTextErrors`, but the shortage quantities of a refusal keep the server's exact digits. */
function decimalTextErrors<T>(): (source: Observable<T>) => Observable<T> {
  return catchError((error: unknown) => {
    if (error instanceof HttpErrorResponse && typeof error.error === 'string') {
      let parsed: unknown = null;
      try { parsed = parseJsonWithDecimalText(error.error, SHORTAGE_DECIMAL_KEYS); } catch { parsed = null; }
      return throwError(() => new HttpErrorResponse({ error: parsed, headers: error.headers, status: error.status,
        statusText: error.statusText, url: error.url ?? undefined }));
    }
    return throwError(() => error);
  });
}

/** The first reason the typed filters cannot be sent; null when valid (mirrors the server's 400 rules). */
export function purchaseReturnFilterIssue(filter: PurchaseReturnFilter): PurchaseReturnFilterIssue | null {
  if ((filter.from && !validIsoDate(filter.from)) || (filter.to && !validIsoDate(filter.to))) return 'date';
  if (filter.from && filter.to && filter.from > filter.to) return 'range';
  const order = filter.purchaseOrderId;
  if (order !== null && !(Number.isSafeInteger(order) && order > 0)) return 'order';
  return null;
}

/** 介面 4.16 export errors: permission, 10,000-line limit, invalid filters, timeout, network, rate limit; 5xx keeps trace ID. */
export function purchaseReturnExportFailure(error: unknown): PurchaseReturnExportFailure {
  const result = (key: string, details: string[] = []) => ({ key, traceId: apiErrorTraceId(error), details });
  if (error instanceof TimeoutError) return result('pur.return.exportTimeout');
  if (!(error instanceof HttpErrorResponse)) return result('pur.return.exportFailed');
  if (error.status === 0) return result(NETWORK_ERROR_KEY);
  if (error.status === 429) return result(RATE_LIMITED_ERROR_KEY);
  if (error.status === 403) return result('pur.return.exportDenied');
  const code = (error.error as { errorCode?: unknown } | null)?.errorCode;
  if (error.status === 422 && code === 'PUR.RETURN.EXPORT_LIMIT') return result('errors.PUR.RETURN.EXPORT_LIMIT');
  if (error.status === 400) return result('pur.return.exportInvalid', apiValidationDetails(error));
  return result('pur.return.exportFailed');
}

function filterParams(params: HttpParams, filter: PurchaseReturnFilter & { sort: string }): HttpParams {
  for (const key of ['keyword', 'from', 'to', 'status', 'sort'] as const) {
    const value = filter[key].trim();
    if (value) params = params.set(key, value);
  }
  if (filter.purchaseOrderId) params = params.set('purchaseOrderId', filter.purchaseOrderId);
  return params;
}

/** Client for 介面 4.16 (WU-PUR-007e4): list, saved detail (also re-read for print), server CSV export, SUBMIT and DELETE. */
@Injectable({ providedIn: 'root' })
export class PurchaseReturnService {
  private readonly http = inject(HttpClient);
  errorKey(error: unknown): string { return apiErrorKey(error, PURCHASE_RETURN_ERROR_CODES); }
  list(query: PurchaseReturnQuery): Observable<PagedResult<PurchaseReturnSummary>> {
    const params = filterParams(new HttpParams().set('page', query.page).set('pageSize', query.pageSize), query);
    return this.read<PagedResult<PurchaseReturnSummary>>(this.http.get(API, { params, responseType: 'text' }));
  }
  get(id: number): Observable<PurchaseReturnDetail> {
    return this.read<PurchaseReturnDetail>(this.http.get(`${API}/${id}`, { responseType: 'text' }));
  }
  /** GET /export with the applied filters and sort, never paging; headers follow the interceptor's Accept-Language. */
  export(filter: PurchaseReturnFilter & { sort: string }): Observable<HttpResponse<Blob>> {
    return this.http.get(`${API}/export`, { params: filterParams(new HttpParams(), filter), observe: 'response', responseType: 'blob' })
      .pipe(blobJsonErrors(), timeout(PURCHASE_RETURN_EXPORT_TIMEOUT_MS));
  }
  /** POST /{id}/submit with the saved version: reserves receipt-line quantity and starts approval (zero-step flows post at once). */
  submit(id: number, version: number): Observable<PurchaseReturnActionResult> {
    return this.http.post(`${API}/${id}/submit`, { version }, { responseType: 'text' })
      .pipe(decimalTextErrors(), map(text => JSON.parse(text) as PurchaseReturnActionResult));
  }
  /** DELETE /{id}?version= soft-deletes a Draft return (204); its number is never reused. */
  remove(id: number, version: number): Observable<void> {
    return this.http.delete(`${API}/${id}`, { params: new HttpParams().set('version', version), responseType: 'text' })
      .pipe(jsonTextErrors(), map(() => undefined));
  }
  /** GET /order-options: purchase orders with a Posted receipt line still returnable (keyword = order number; newest first). */
  orderOptions(query: SelectDialogQuery): Observable<PagedResult<PurchaseReturnOrderOption>> {
    return this.read(this.http.get(`${API}/order-options`, { params: optionParams(query), responseType: 'text' }));
  }
  /** GET /order-options/{id}/lines: the order and every Posted receipt line with returnable quantities, cost and captured lots / serials. */
  orderLines(purchaseOrderId: number): Observable<PurchaseReturnOrderLines> {
    return this.read(this.http.get(`${API}/order-options/${purchaseOrderId}/lines`, { responseType: 'text' }));
  }
  /** GET /warehouse-options?sort=code: active warehouses of the current company. */
  warehouseOptions(query: SelectDialogQuery): Observable<PagedResult<PurchaseReturnWarehouseOption>> {
    return this.read(this.http.get(`${API}/warehouse-options`, { params: optionParams(query).set('sort', 'code'), responseType: 'text' }));
  }
  /** POST / saves a Draft (201) without reserving or issuing stock; refusals keep exact shortage digits. */
  create(draft: PurchaseReturnDraft): Observable<PurchaseReturnDetail> {
    return this.http.post(API, purchaseReturnBody(draft), { responseType: 'text' })
      .pipe(decimalTextErrors(), map(text => parseJsonWithDecimalText<PurchaseReturnDetail>(text, DECIMAL_KEYS)));
  }
  /** GET /{id}/edit: the saved return within the EDIT scope (VIEW is not required). */
  getForEdit(id: number): Observable<PurchaseReturnDetail> {
    return this.read<PurchaseReturnDetail>(this.http.get(`${API}/${id}/edit`, { responseType: 'text' }));
  }
  /** PUT /{id}?version= replaces every line of a Draft / Rejected return (Rejected returns to Draft). */
  update(id: number, version: number, draft: PurchaseReturnDraft, firstNew: number): Observable<PurchaseReturnDetail> {
    return this.http.put(`${API}/${id}`, purchaseReturnBody(draft, firstNew), { params: new HttpParams().set('version', version), responseType: 'text' })
      .pipe(decimalTextErrors(), map(text => parseJsonWithDecimalText<PurchaseReturnDetail>(text, DECIMAL_KEYS)));
  }
  private read<T>(request: Observable<string>): Observable<T> {
    return request.pipe(jsonTextErrors(), map(text => parseJsonWithDecimalText<T>(text, DECIMAL_KEYS)));
  }
}
