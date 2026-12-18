import { HttpClient, HttpParams, HttpResponse } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { map, Observable } from 'rxjs';
import { blobJsonErrors, jsonTextErrors } from '../../core/http/api-error';
import { countCsvDataRows } from '../../shared/export/csv-export';
import { parseJsonWithDecimalText } from '../../shared/decimal-text';

/**
 * BI finance reports over FI's saved report sets (WU-BI-001c, ADR-275): AR detail, AP detail and other income／expense.
 * The first read freezes one FI set (10-minute TTL); later pages follow `nextToken` and the export sends the first
 * page's `exportToken` with the same filters and page size, so the file equals what was viewed.
 */
export type FinanceReportKind = 'ar-details' | 'ap-details' | 'other-income-expenses';

const API = '/api/v1/fi/reports';
export const FINANCE_REPORT_PAGE_SIZE = 50;
/** Saved decimal(19,4) amounts kept as exact text (may exceed a double). */
const DECIMAL_KEYS = ['originalBase', 'creditBase', 'settlementBase', 'openBase', 'original', 'credit', 'settled', 'open',
  'grossBase', 'signedBase', 'income', 'expense', 'net'] as const;

export interface ArApDetailRow {
  partnerId: number; partnerLabel: string; principalId: number; sourceModule: string; sourceType: string;
  sourceId: number; documentReference: string; journalId: number; businessDate: string; postingTime: string;
  baseCurrency: string; documentCurrency: string; originalBase: string; creditBase: string; settlementBase: string;
  openBase: string; allocationCount: number; isOutstanding: boolean;
}

export interface ArApDetailTotals { original: string; credit: string; settled: string; open: string; rowCount: number; outstandingCount: number }

export interface OtherIncomeExpenseRow {
  businessDate: string; postingTime: string;
  /** `OtherCollection`／`OtherPayment` (string or the enum ordinal, depending on the server serializer). */
  kind: string | number; sourceId: number; documentReference: string; categoryId: number; categoryLabel: string;
  accountCode: string; accountName: string; journalId: number; baseCurrency: string; grossBase: string; signedBase: string;
}

export interface OtherIncomeExpenseTotals { income: string; expense: string; net: string; rowCount: number; incomeCount: number; expenseCount: number }

/** One normalised page of either report family. */
export interface FinanceReportResult {
  pageNumber: number; pageSize: number; hasNext: boolean; cutoffSequence: number;
  /** AR／AP only. */ asOf?: string; includeZeroOpen?: boolean;
  /** Other income／expense only. */ from?: string; through?: string; totalRows?: number;
  arApRows: ArApDetailRow[]; otherRows: OtherIncomeExpenseRow[];
  arApTotals: ArApDetailTotals | null; otherTotals: OtherIncomeExpenseTotals | null;
  nextToken: string | null; exportToken: string | null;
}

export interface FinanceReportCriteria {
  kind: FinanceReportKind;
  /** AR／AP: as-of date, optional partner and history switch. */
  asOf: string; partnerId: number | null; includeZeroOpen: boolean;
  /** Other: inclusive range ≤ 366 days and optional direction. */
  from: string; through: string; direction: 'OtherCollection' | 'OtherPayment' | null;
}

export type FinanceExportOutcome = { kind: 'saved'; count: number; blob: Blob; fileName: string } | { kind: 'invalid' };

interface RawResult {
  page: {
    pageNumber: number; pageSize: number; hasNext: boolean; cutoffSequence: number; asOf?: string; from?: string;
    through?: string; totalRows?: number; rows: unknown[]; totals: ArApDetailTotals | OtherIncomeExpenseTotals;
  };
  includeZeroOpen?: boolean; nextToken: string | null; exportToken: string | null;
}

export function parseFinanceReportPage(kind: FinanceReportKind, text: string): FinanceReportResult {
  const raw = parseJsonWithDecimalText<RawResult>(text, DECIMAL_KEYS);
  const other = kind === 'other-income-expenses';
  const p = raw.page;
  return {
    pageNumber: p.pageNumber, pageSize: p.pageSize, hasNext: p.hasNext, cutoffSequence: p.cutoffSequence,
    asOf: p.asOf, from: p.from, through: p.through, totalRows: p.totalRows, includeZeroOpen: raw.includeZeroOpen,
    arApRows: other ? [] : p.rows as ArApDetailRow[], otherRows: other ? p.rows as OtherIncomeExpenseRow[] : [],
    arApTotals: other ? null : p.totals as ArApDetailTotals, otherTotals: other ? p.totals as OtherIncomeExpenseTotals : null,
    nextToken: raw.nextToken ?? null, exportToken: raw.exportToken ?? null,
  };
}

/** The name the server puts in Content-Disposition. */
export function financeExportFileName(criteria: FinanceReportCriteria): string {
  const compact = (date: string) => date.replaceAll('-', '');
  switch (criteria.kind) {
    case 'ar-details': return `ar-detail-${compact(criteria.asOf)}.csv`;
    case 'ap-details': return `ap-detail-${compact(criteria.asOf)}.csv`;
    default: return `other-income-expense-${compact(criteria.from)}-${compact(criteria.through)}.csv`;
  }
}

/**
 * Non-data CSV records around the rows (ADR-095): AR／AP have 6 scope lines and 4 trailer lines; other income／expense
 * has 4 scope lines and 3 trailer lines. `countCsvDataRows` treats the first record as the header.
 */
export function financeExportExtraRows(kind: FinanceReportKind): number {
  return kind === 'other-income-expenses' ? 4 + 3 : 6 + 4;
}

/** Downloaded only when `X-Export-Row-Count` is a whole number and the file holds exactly that many rows. */
export async function checkFinanceExport(response: HttpResponse<Blob>, kind: FinanceReportKind,
  fileName: string): Promise<FinanceExportOutcome> {
  const raw = response.headers.get('X-Export-Row-Count');
  const count = raw !== null && /^\d{1,9}$/.test(raw) ? Number(raw) : Number.NaN;
  if (!Number.isSafeInteger(count) || !response.body) return { kind: 'invalid' };
  let rows: number | null;
  try { rows = countCsvDataRows(await response.body.text()); } catch { return { kind: 'invalid' }; }
  if (rows === null || rows !== count + financeExportExtraRows(kind)) return { kind: 'invalid' };
  return { kind: 'saved', count, blob: response.body, fileName };
}

/** `OtherCollection`／`OtherPayment`／`Reversal`／`Compensation`, whether the server sent the name or the ordinal. */
export function otherKindName(kind: string | number): string {
  if (typeof kind === 'string') return kind;
  return ['OtherCollection', 'OtherPayment', 'Reversal', 'Compensation'][kind] ?? String(kind);
}

@Injectable({ providedIn: 'root' })
export class FinanceReportService {
  private readonly http = inject(HttpClient);

  /** `continuationToken` null starts a new saved set; otherwise reads the next page of the same set. */
  read(criteria: FinanceReportCriteria, continuationToken: string | null): Observable<FinanceReportResult> {
    let params = this.params(criteria);
    if (continuationToken) params = params.set('continuationToken', continuationToken);
    return this.http.get(`${API}/${criteria.kind}`, { params, responseType: 'text' })
      .pipe(jsonTextErrors(), map(text => parseFinanceReportPage(criteria.kind, text)));
  }

  /** CSV of the viewed saved set: same filters and page size with the first page's exportToken. */
  export(criteria: FinanceReportCriteria, exportToken: string): Observable<HttpResponse<Blob>> {
    const params = this.params(criteria).set('continuationToken', exportToken);
    return this.http.get(`${API}/${criteria.kind}/export`, { params, observe: 'response', responseType: 'blob' })
      .pipe(blobJsonErrors());
  }

  private params(criteria: FinanceReportCriteria): HttpParams {
    let params = new HttpParams();
    if (criteria.kind === 'other-income-expenses') {
      params = params.set('from', criteria.from).set('through', criteria.through);
      if (criteria.direction) params = params.set('kind', criteria.direction);
    } else {
      params = params.set('asOf', criteria.asOf).set('includeZeroOpen', criteria.includeZeroOpen);
      if (criteria.partnerId) params = params.set(criteria.kind === 'ar-details' ? 'customerId' : 'supplierId', criteria.partnerId);
    }
    return params.set('pageSize', FINANCE_REPORT_PAGE_SIZE);
  }
}
