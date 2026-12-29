import { HttpClient, HttpParams, HttpResponse } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { map, Observable } from 'rxjs';
import { blobJsonErrors, jsonTextErrors } from '../../core/http/api-error';
import { countCsvDataRows } from '../../shared/export/csv-export';
import { parseJsonWithDecimalText } from '../../shared/decimal-text';

/** BI cash book facade over FI's frozen fund-account book (WU-FI-010b1, ADR-286). */
const API = '/api/v1/bi/reports/cash-book';
/** Money keys kept as exact decimal text; decimal(19,4) may exceed a JavaScript double. */
const MONEY_KEYS = ['opening', 'debits', 'credits', 'closing', 'debit', 'credit', 'runningBalance'] as const;
export const CASH_BOOK_PAGE_SIZE = 50;

export interface CashBookLine {
  journalLineId: number;
  journalId: number;
  businessDate: string;
  postedAt: string;
  sourceModule: string;
  sourceType: string;
  sourceId: number;
  /** Source document number from the owning module; null when the source has none (e.g. a fund account opening). */
  documentNo?: string | null;
  accountCode: string;
  debit: string;
  credit: string;
  runningBalance: string;
}

/** One page of a frozen FI cash book; totals describe the whole range. Amounts are exact decimal text. */
export interface CashBookResult {
  companyId: number;
  fundAccountId: number;
  fundAccountCode: string;
  fundAccountName: string;
  fundAccountActive: boolean;
  baseCurrency: string;
  from: string;
  through: string;
  openingEffectiveDate: string;
  opening: string;
  debits: string;
  credits: string;
  closing: string;
  pageNumber: number;
  pageSize: number;
  totalRows: number;
  lines: CashBookLine[];
  /** Null on the last page. */
  nextToken: string | null;
  expiresAt: string;
}

export interface CashBookCriteria { fundAccountId: number; from: string; through: string }

export function parseCashBookPage(text: string): CashBookResult {
  return parseJsonWithDecimalText<CashBookResult>(text, MONEY_KEYS);
}

@Injectable({ providedIn: 'root' })
export class CashBookService {
  private readonly http = inject(HttpClient);

  /** Without a token FI freezes a new cutoff; with `nextToken` it pages the same frozen set. */
  read(criteria: CashBookCriteria, continuationToken?: string): Observable<CashBookResult> {
    let params = new HttpParams().set('fundAccountId', criteria.fundAccountId).set('from', criteria.from)
      .set('through', criteria.through).set('pageSize', CASH_BOOK_PAGE_SIZE);
    if (continuationToken) params = params.set('continuationToken', continuationToken);
    return this.http.get(API, { params, responseType: 'text' }).pipe(jsonTextErrors(), map(parseCashBookPage));
  }

  /** Whole-range CSV; the backend opens its own FI cutoff and follows every page (pageSize 200). */
  export(criteria: CashBookCriteria): Observable<HttpResponse<Blob>> {
    const params = new HttpParams().set('fundAccountId', criteria.fundAccountId).set('from', criteria.from)
      .set('through', criteria.through);
    return this.http.get(`${API}/export`, { params, observe: 'response', responseType: 'blob' })
      .pipe(blobJsonErrors());
  }
}

export type CashBookExportOutcome =
  { kind: 'saved'; count: number; blob: Blob; fileName: string; closing: string } | { kind: 'invalid' };

/**
 * WU-FI-010b2 (ADR-287): download only a complete file. X-Export-Row-Count must be a non-negative integer and the
 * file must hold exactly that many movement rows plus Opening and Closing; X-Cash-Book-Closing must be decimal text.
 */
export async function checkCashBookExport(response: HttpResponse<Blob>, criteria: CashBookCriteria):
  Promise<CashBookExportOutcome> {
  const raw = response.headers.get('X-Export-Row-Count');
  const count = raw !== null && /^\d{1,9}$/.test(raw) ? Number(raw) : Number.NaN;
  const closing = response.headers.get('X-Cash-Book-Closing');
  if (!Number.isSafeInteger(count) || !response.body || closing === null || !/^-?\d+(\.\d+)?$/.test(closing)) {
    return { kind: 'invalid' };
  }
  let rows: number | null;
  try { rows = countCsvDataRows(await response.body.text()); } catch { return { kind: 'invalid' }; }
  if (rows === null || rows !== count + 2) return { kind: 'invalid' };
  const day = (value: string) => value.replaceAll('-', '');
  return { kind: 'saved', count, blob: response.body, closing,
    fileName: `cash-book-${criteria.fundAccountId}-${day(criteria.from)}-${day(criteria.through)}.csv` };
}

/** Decimal texts equal in value ("10.50" = "10.5000"); used to tell whether the file matches the screen. */
export function sameDecimal(a: string, b: string): boolean {
  const norm = (v: string) => {
    const negative = v.startsWith('-');
    const [int, frac = ''] = v.replace(/^-/, '').split('.');
    const i = int.replace(/^0+(?=\d)/, ''); const f = frac.replace(/0+$/, '');
    const text = f ? `${i}.${f}` : i;
    return negative && text !== '0' ? `-${text}` : text;
  };
  return norm(a.trim()) === norm(b.trim());
}
