import { HttpClient, HttpErrorResponse, HttpHeaders, HttpParams } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { map, Observable } from 'rxjs';
import { apiErrorKey, jsonTextErrors } from '../../core/http/api-error';
import { parseJsonWithDecimalText } from '../../shared/decimal-text';
import { PagedResult } from '../../shared/list-page/table-query';
import { amountUnits, unitsText } from './collection-settlement.service';

const API = '/api/v1/ap/payment-settlements';
/** Money keys read as exact decimal text (`decimal(19,4)` can exceed a JavaScript number). */
const AMOUNT_KEYS = ['totalAmount', 'amount', 'payableOpenAmount', 'paymentUnappliedAmount', 'payableOpenBaseAmount'] as const;
const JSON_HEADERS = new HttpHeaders({ 'Content-Type': 'application/json' });

/** Write-off states (`Approved` only exists inside the posting transaction; deleted rows are never listed). */
export type PaymentSettlementStatus = 'Draft' | 'Pending' | 'Rejected' | 'Approved' | 'Posted';
export const PAYMENT_SETTLEMENT_STATUSES = ['Draft', 'Pending', 'Rejected', 'Posted'] as const;

/** List row (`PurchasePaymentSettlementSummary`, BR-FI-173): supplier labels null when MD has no current-company record. */
export interface PaymentSettlementSummary {
  id: number; documentNo: string; supplierId: number; supplierCode: string | null; supplierName: string | null;
  businessDate: string; currency: string; paymentId: number; paymentDocumentNo: string | null;
  /** Exact decimal text: the sum of the lines. */
  totalAmount: string;
  lineCount: number; status: PaymentSettlementStatus; version: number;
  /** The write-off journal once Posted, otherwise null. */
  journalId: number | null;
}

/**
 * One saved line; `payableOpenAmount` is the payable's open base amount when read (posting re-checks it); `postingDate` and
 * `purchaseInvoiceId` are the payable's posting date and PUR purchase invoice ID (WU-FI-006c5).
 */
export interface PaymentSettlementLine {
  lineNo: number; payableId: number; amount: string; payableOpenAmount: string; postingDate: string; purchaseInvoiceId: number;
  sourceDocumentNo?: string | null;
}

/** Detail (`PurchasePaymentSettlementDraftDetail`): the payment's current unapplied amount (null when not posted). */
export interface PaymentSettlementDetail {
  id: number; documentNo: string; supplierId: number; supplierCode: string | null; supplierName: string | null;
  businessDate: string; currency: string; paymentId: number; paymentDocumentNo: string | null;
  paymentUnappliedAmount: string | null; totalAmount: string; remark: string | null;
  status: PaymentSettlementStatus; version: number; lines: PaymentSettlementLine[];
}

/** Posting receipt returned when SYS approved at once: the payment's unapplied amount and each payable's open amount after it. */
export interface PaymentSettlementPosting {
  baseCurrency: string; totalAmount: string; paymentUnappliedAmount: string; journalId: number;
  allocations: { payableId: number; amount: string; payableOpenBaseAmount: string }[];
}
export interface PaymentSettlementWorkflowResult {
  id: number; documentNo: string; status: PaymentSettlementStatus; version: number;
  approval: { instanceId: number; status: string; currentStepNo: number | null; stepCount: number };
  posting: PaymentSettlementPosting | null;
}

/** One refused line from a 422 `lineErrors` extension (1-based line in payable ID order). */
export interface PaymentSettlementLineError { line: number; payableId: number; reason: string }

export interface PaymentSettlementQuery {
  page: number; pageSize: number; keyword?: string; status?: string; from?: string; to?: string; sort?: string;
  supplierId?: number | null; paymentId?: number | null;
}

/** Form line as typed: the amount keeps the user's text; open amount and source come from the picker or the saved detail. */
export interface PaymentSettlementDraftLine {
  payableId: number; amount: string;
  /** Open base amount when read (exact text); null when unknown. Posting re-checks it. */
  openAmount: string | null;
  /** PUR purchase invoice ID of the payable (from the picker or the saved detail). */
  invoiceId: number | null; postingDate: string | null; sourceDocumentNo?: string | null;
}
/** Form values (WU-FI-006c2). The supplier follows the chosen payment and is not sent (the server derives it). */
export interface PaymentSettlementDraft {
  paymentId: number | null; supplierId: number | null; businessDate: string; remark: string; lines: PaymentSettlementDraftLine[];
}
export type PaymentSettlementHeaderField = 'paymentId' | 'businessDate' | 'lines' | 'remark';
export type PaymentSettlementLineField = 'payableId' | 'amount';
/** Issue keys (suffixes under `fi.paymentSettlement.issue`, or full `errors.*` keys) per header field and per line index. */
export interface PaymentSettlementIssues {
  header: Partial<Record<PaymentSettlementHeaderField, string>>;
  lines: Record<number, string>;
}

/** Same limits as the server (BR-FI-044): 1–1000 lines, each amount > 0 with ≤ 15 integer digits and 4 decimals; remark ≤ 500. */
export const PAYMENT_SETTLEMENT_MAX_LINES = 1000;
export const PAYMENT_SETTLEMENT_REMARK_MAX = 500;
const AMOUNT = /^(?:0|[1-9]\d{0,14})(?:\.\d{1,4})?$/;

/** Plain decimal text of an amount field (spaces and thousands separators removed). */
export function paymentLineAmountText(line: PaymentSettlementDraftLine): string { return line.amount.trim().replaceAll(',', ''); }

/** Exact total of the valid line amounts (invalid ones count as 0) as plain text. */
export function paymentSettlementTotalText(draft: PaymentSettlementDraft): string {
  return unitsText(draft.lines.reduce((sum, line) => {
    const text = paymentLineAmountText(line);
    return sum + (AMOUNT.test(text) ? amountUnits(text)! : 0n);
  }, 0n));
}

/**
 * Screen checks before sending (mirroring the server where the screen knows the numbers): payment and date required, the
 * date not before the payment's date, 1–1000 lines, each amount valid, positive and not above the payable's open amount,
 * and the total not above the payment's unapplied amount. The server re-checks everything.
 */
export function paymentSettlementIssues(draft: PaymentSettlementDraft, paymentUnapplied: string | null,
  paymentDate: string | null): PaymentSettlementIssues {
  const header: Partial<Record<PaymentSettlementHeaderField, string>> = {};
  const lines: Record<number, string> = {};
  if (!draft.paymentId) header.paymentId = 'paymentRequired';
  if (!/^\d{4}-\d{2}-\d{2}$/.test(draft.businessDate)) header.businessDate = 'required';
  else if (paymentDate && draft.businessDate < paymentDate) header.businessDate = 'beforePayment';
  if (draft.remark.trim().length > PAYMENT_SETTLEMENT_REMARK_MAX) header.remark = 'tooLong';
  if (!draft.lines.length) header.lines = 'noLines';
  else if (draft.lines.length > PAYMENT_SETTLEMENT_MAX_LINES) header.lines = 'tooManyLines';
  draft.lines.forEach((line, index) => {
    const text = paymentLineAmountText(line);
    if (!text) lines[index] = 'required';
    else if (!AMOUNT.test(text)) lines[index] = 'amountFormat';
    else if (/^0+(\.0+)?$/.test(text)) lines[index] = 'amountPositive';
    else {
      const open = amountUnits(line.openAmount);
      if (open !== null && amountUnits(text)! > open) lines[index] = 'exceedsOpen';
    }
  });
  const unapplied = amountUnits(paymentUnapplied);
  if (!header.lines && unapplied !== null && amountUnits(paymentSettlementTotalText(draft))! > unapplied) header.lines = 'exceedsUnapplied';
  return { header, lines };
}

export function hasPaymentSettlementIssues(issues: PaymentSettlementIssues): boolean {
  return Object.keys(issues.header).length > 0 || Object.keys(issues.lines).length > 0;
}

/**
 * Request JSON in screen line order: amounts written as JSON numbers from the validated digits, never through a JavaScript
 * double; blank remark → null; `version` added for a replacement. The supplier is not sent.
 */
export function paymentSettlementJson(draft: PaymentSettlementDraft, version?: number): string {
  const lines = draft.lines.map(line => {
    const amount = paymentLineAmountText(line);
    if (!AMOUNT.test(amount)) throw new Error('Invalid write-off amount');
    return `{"payableId":${JSON.stringify(line.payableId)},"amount":${amount}}`;
  });
  const fields = JSON.stringify({ ...(version === undefined ? {} : { version }), paymentId: draft.paymentId,
    businessDate: draft.businessDate, remark: draft.remark.trim() || null });
  return `${fields.slice(0, -1)},"lines":[${lines.join(',')}]}`;
}

/** Fields named in a 400 `errors` map: header fields and `lines[i].payableId` / `lines[i].amount` (request order = screen order). */
export function paymentSettlementFieldErrors(error: unknown):
  { header: PaymentSettlementHeaderField[]; lines: Record<number, PaymentSettlementLineField> } {
  const result = { header: [] as PaymentSettlementHeaderField[], lines: {} as Record<number, PaymentSettlementLineField> };
  if (!(error instanceof HttpErrorResponse) || error.status !== 400) return result;
  const errors = (error.error as { errors?: unknown } | null)?.errors;
  if (!errors || typeof errors !== 'object') return result;
  for (const raw of Object.keys(errors)) {
    const key = raw.replace(/^\$\./, '').toLowerCase();
    const line = /^lines\[(\d+)\](?:\.(payableid|amount))?$/.exec(key);
    if (line) result.lines[Number(line[1])] = line[2] === 'payableid' ? 'payableId' : 'amount';
    else for (const field of ['paymentId', 'businessDate', 'lines', 'remark'] as const)
      if (key === field.toLowerCase() && !result.header.includes(field)) result.header.push(field);
  }
  return result;
}

/** Line reasons inside `lineErrors` (PurchasePaymentSettlementLineReasons); each has an `errors.json` text. */
export const PAYMENT_SETTLEMENT_LINE_REASONS = [
  'FI.PAYMENT_SETTLEMENT.LINE.PAYABLE_NOT_FOUND', 'FI.PAYMENT_SETTLEMENT.LINE.PAYABLE_MISMATCH',
  'FI.PAYMENT_SETTLEMENT.LINE.PAYABLE_AFTER_SETTLEMENT', 'FI.PAYMENT_SETTLEMENT.LINE.EXCEEDS_OPEN',
] as const;

/** Codes the write-off screens name: Draft/submit checks, SYS workflow, and posting refusals on an immediate approval. */
export const PAYMENT_SETTLEMENT_ERROR_CODES = [
  'FI.PAYMENT_SETTLEMENT.NOT_FOUND', 'FI.PAYMENT_SETTLEMENT.INVALID_STATUS', 'FI.PAYMENT_SETTLEMENT.PAYMENT_NOT_POSTED',
  'FI.PAYMENT_SETTLEMENT.PAYMENT_MISMATCH', 'FI.PAYMENT_SETTLEMENT.PAYMENT_INSUFFICIENT', 'FI.PAYMENT_SETTLEMENT.ALLOCATION_INVALID',
  'FI.PAYMENT_SETTLEMENT.APPROVAL_RESULT_INVALID', 'FI.PAYMENT_SETTLEMENT.APPROVAL_STATE_CHANGED',
  'FI.PAYMENT_SETTLEMENT.BASE_CURRENCY_CHANGED',
  'FI.PAYMENT_WRITEOFF_POSTING.ACCOUNT_INVALID', 'FI.PAYMENT_WRITEOFF_POSTING.ALLOCATION_INVALID',
  'FI.PAYMENT_WRITEOFF_POSTING.INCONSISTENT_STATE', 'FI.PAYMENT_WRITEOFF_POSTING.INVALID_INPUT',
  'FI.PAYMENT_WRITEOFF_POSTING.INVALID_SOURCE', 'FI.PAYMENT_WRITEOFF_POSTING.LOCK_TIMEOUT',
  'FI.PAYMENT_WRITEOFF_POSTING.MAPPING_MISSING', 'FI.PAYMENT_WRITEOFF_POSTING.PAYMENT_INSUFFICIENT',
  'FI.PAYMENT_WRITEOFF_POSTING.PAYMENT_MISMATCH', 'FI.PAYMENT_WRITEOFF_POSTING.PAYMENT_NOT_POSTED',
  'FI.PAYMENT_WRITEOFF_POSTING.SOURCE_CONFLICT', 'FI.PAYMENT_WRITEOFF_POSTING.SOURCE_MISMATCH',
  'FI.PAYMENT_WRITEOFF_POSTING.SOURCE_NOT_FOUND', 'FI.PAYMENT_WRITEOFF_POSTING.SOURCE_NOT_POSTABLE',
  'FI.PAYMENT_WRITEOFF_POSTING.WRITE_FAILED',
  'SYS.NUMBER_RULE.NOT_CONFIGURED', 'COMMON.CONCURRENCY.CONFLICT', 'COMMON.PERMISSION.DENIED',
] as const;

/** Line errors of a 422 response, in line order; malformed entries are dropped so a bad payload never breaks the screen. */
export function paymentSettlementLineErrors(error: unknown): PaymentSettlementLineError[] {
  if (!(error instanceof HttpErrorResponse) || error.status !== 422) return [];
  const body = error.error as { lineErrors?: unknown } | null;
  if (!Array.isArray(body?.lineErrors)) return [];
  return (body.lineErrors as Partial<PaymentSettlementLineError>[])
    .filter((e): e is PaymentSettlementLineError => Number.isInteger(e?.line) && Number.isInteger(e?.payableId) && typeof e?.reason === 'string')
    .sort((a, b) => a.line - b.line);
}

/** i18n key of one line reason: the known codes under `errors.`, otherwise the generic line text. */
export function paymentSettlementLineReasonKey(reason: string): string {
  return (PAYMENT_SETTLEMENT_LINE_REASONS as readonly string[]).includes(reason) ? `errors.${reason}` : 'fi.paymentSettlement.lineReasonUnknown';
}

/** FI purchase payment write-offs (REQ_F4116.6.x, interfaces 6.15–6.16); the server scopes every call to the current company. */
@Injectable({ providedIn: 'root' })
export class PaymentSettlementService {
  private readonly http = inject(HttpClient);
  errorKey(error: unknown): string { return apiErrorKey(error, PAYMENT_SETTLEMENT_ERROR_CODES); }
  list(query: PaymentSettlementQuery): Observable<PagedResult<PaymentSettlementSummary>> {
    let params = new HttpParams().set('page', query.page).set('pageSize', query.pageSize);
    for (const key of ['keyword', 'status', 'from', 'to', 'sort'] as const) {
      const value = query[key]?.trim();
      if (value) params = params.set(key, value);
    }
    for (const key of ['supplierId', 'paymentId'] as const) {
      const value = query[key];
      if (value) params = params.set(key, value);
    }
    return this.read<PagedResult<PaymentSettlementSummary>>(this.http.get(API, { params, responseType: 'text' }));
  }
  get(id: number): Observable<PaymentSettlementDetail> {
    return this.read<PaymentSettlementDetail>(this.http.get(`${API}/${id}`, { responseType: 'text' }));
  }
  create(draft: PaymentSettlementDraft): Observable<PaymentSettlementDetail> {
    return this.read<PaymentSettlementDetail>(this.http.post(API, paymentSettlementJson(draft), { headers: JSON_HEADERS, responseType: 'text' }));
  }
  update(id: number, version: number, draft: PaymentSettlementDraft): Observable<PaymentSettlementDetail> {
    return this.read<PaymentSettlementDetail>(this.http.put(`${API}/${id}`, paymentSettlementJson(draft, version),
      { headers: JSON_HEADERS, responseType: 'text' }));
  }
  remove(id: number, version: number): Observable<void> {
    return this.http.delete<void>(`${API}/${id}`, { params: new HttpParams().set('version', version) });
  }
  submit(id: number, version: number): Observable<PaymentSettlementWorkflowResult> {
    return this.read<PaymentSettlementWorkflowResult>(this.http.post(`${API}/${id}/submit`, { version }, { responseType: 'text' }));
  }
  withdraw(id: number, version: number): Observable<PaymentSettlementWorkflowResult> {
    return this.read<PaymentSettlementWorkflowResult>(this.http.post(`${API}/${id}/withdraw`, { version }, { responseType: 'text' }));
  }
  private read<T>(request: Observable<string>): Observable<T> {
    return request.pipe(jsonTextErrors(), map(text => parseJsonWithDecimalText<T>(text, AMOUNT_KEYS)));
  }
}
