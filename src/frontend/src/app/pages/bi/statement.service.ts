import { HttpClient, HttpParams, HttpResponse } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { map, Observable } from 'rxjs';
import { blobJsonErrors, jsonTextErrors } from '../../core/http/api-error';
import { countCsvDataRows } from '../../shared/export/csv-export';
import { parseJsonWithDecimalText } from '../../shared/decimal-text';

/** BI statement facade (ADR-261): `client-statement` reads FI AR, `supplier-statement` reads FI AP. */
export type StatementKind = 'client-statement' | 'supplier-statement';

const API = '/api/v1/bi/reports';
/** Money keys kept as exact decimal text; decimal(19,4) may exceed a JavaScript double. */
const MONEY_KEYS = ['opening', 'charges', 'credits', 'allocations', 'closing', 'signedAmount', 'runningBalance'] as const;
export const STATEMENT_PAGE_SIZE = 50;

export interface StatementLine {
  lineId: number;
  businessDate: string;
  postingTime: string;
  postingSequence: number;
  /** FI movement kind: `Charge`, `Credit` or `Allocation`. */
  movementKind: string;
  sourceModule: string;
  sourceId: number;
  /** Source document number from the owning module (invoice, return, settlement); null when unavailable. */
  documentNo?: string | null;
  journalId: number;
  signedAmount: string;
  runningBalance: string;
}

/** One page of a saved FI statement capture; amounts are exact decimal text. */
export interface StatementPage {
  manifestId: number;
  from: string;
  through: string;
  baseCurrency: string;
  capturedAt: string;
  expiresAt: string;
  opening: string;
  charges: string;
  /** Client statements only; supplier statements have no credit movements. */
  credits?: string;
  allocations: string;
  closing: string;
  totalLines: number;
  page: number;
  pageSize: number;
  lines: StatementLine[];
}

export interface StatementCriteria { partnerId: number; from: string; through: string }

export type StatementExportOutcome = { kind: 'saved'; count: number; blob: Blob; fileName: string } | { kind: 'invalid' };

/** Parses a statement page response, keeping money as exact decimal text. */
export function parseStatementPage(text: string): StatementPage {
  return parseJsonWithDecimalText<StatementPage>(text, MONEY_KEYS);
}

/**
 * The export file has a header, an `Opening` row, one row per saved line and a `Closing` row. It is accepted only
 * when the manifest header matches the viewed manifest and the data rows equal `X-Export-Row-Count` + 2.
 */
export async function checkStatementExport(response: HttpResponse<Blob>, manifestId: number,
  kind: StatementKind): Promise<StatementExportOutcome> {
  const raw = response.headers.get('X-Export-Row-Count');
  const count = raw !== null && /^\d{1,9}$/.test(raw) ? Number(raw) : Number.NaN;
  if (!Number.isSafeInteger(count) || !response.body
    || response.headers.get('X-Statement-Manifest-Id') !== String(manifestId)) return { kind: 'invalid' };
  let rows: number | null;
  try { rows = countCsvDataRows(await response.body.text()); } catch { return { kind: 'invalid' }; }
  if (rows === null || rows !== count + 2) return { kind: 'invalid' };
  return { kind: 'saved', count, blob: response.body, fileName: `${kind}-${manifestId}.csv` };
}

@Injectable({ providedIn: 'root' })
export class StatementService {
  private readonly http = inject(HttpClient);

  /** Without `manifestId` FI captures a new committed set; with it the same saved set is reread. */
  read(kind: StatementKind, criteria: StatementCriteria, page: number, manifestId?: number): Observable<StatementPage> {
    let params = this.params(kind, criteria).set('page', page).set('pageSize', STATEMENT_PAGE_SIZE);
    if (manifestId) params = params.set('manifestId', manifestId);
    return this.http.get(`${API}/${kind}`, { params, responseType: 'text' })
      .pipe(jsonTextErrors(), map(parseStatementPage));
  }

  /** CSV of the viewed manifest; errors are read back from the Blob body. */
  export(kind: StatementKind, criteria: StatementCriteria, manifestId: number): Observable<HttpResponse<Blob>> {
    const params = this.params(kind, criteria).set('manifestId', manifestId);
    return this.http.get(`${API}/${kind}/export`, { params, observe: 'response', responseType: 'blob' })
      .pipe(blobJsonErrors());
  }

  private params(kind: StatementKind, criteria: StatementCriteria): HttpParams {
    return new HttpParams().set(kind === 'client-statement' ? 'customerId' : 'supplierId', criteria.partnerId)
      .set('from', criteria.from).set('through', criteria.through);
  }
}
