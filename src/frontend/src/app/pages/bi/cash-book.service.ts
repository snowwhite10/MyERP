import { HttpClient, HttpParams } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { map, Observable } from 'rxjs';
import { jsonTextErrors } from '../../core/http/api-error';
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
}
