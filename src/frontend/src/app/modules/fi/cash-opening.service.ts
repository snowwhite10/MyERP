import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { map, Observable } from 'rxjs';
import { apiErrorKey, jsonTextErrors } from '../../core/http/api-error';
import { parseJsonWithDecimalText } from '../../shared/decimal-text';
import { GL_POSTING_ERROR_CODES } from './gl-posting-errors';

/** WU-FI-010a3b1d: one permanent opening claim per MD fund account (`/api/v1/cm/cash-openings`, ADR-283). */
export type CashOpeningStatus = 'Draft' | 'Pending' | 'Rejected' | 'Posted';
export interface CashOpeningApprovalStep {
  stepNo: number; name: string; status: string; actedAt: string | null; comment: string | null; actedByName?: string | null;
}
export interface CashOpeningApprovalRound {
  instanceId: number; status: 'Pending' | 'Approved' | 'Rejected' | 'Cancelled'; submittedAt: string;
  steps: CashOpeningApprovalStep[]; submittedByName?: string | null;
}
export interface CashOpeningDetail {
  id: number; fundAccountId: number; fundAccountCode: string | null; fundAccountName: string | null;
  effectiveDate: string; baseCurrency: string; amount: string;
  offsetAccountId: number | null; offsetAccountCode: string | null; offsetAccountName: string | null;
  status: CashOpeningStatus; version: number; approvalInstanceId: number | null; glJournalId: number | null;
  createdAt: string; updatedAt: string | null; approvalHistory?: CashOpeningApprovalRound[];
}
export interface CashOpeningDraft { effectiveDate: string; amount: string; offsetAccountId: number | null; }
export interface CashOpeningWorkflowResult { opening: CashOpeningDetail; approval: { status: string } | null; }

/** Every code the opening API can return, including GL posting rejections relayed by submit / final approval. */
export const CASH_OPENING_ERROR_CODES = [
  'FI.CASH_OPENING.NOT_FOUND', 'FI.CASH_OPENING.ALREADY_EXISTS', 'FI.CASH_OPENING.INVALID_STATUS',
  'FI.CASH_OPENING.ACCOUNT_INACTIVE', 'FI.CASH_OPENING.ACCOUNT_CURRENCY_MISMATCH', 'FI.CASH_OPENING.ACCOUNT_UNMAPPED',
  'FI.CASH_OPENING.BASE_CURRENCY_MISSING', 'FI.CASH_OPENING.HISTORY_EXISTS', 'FI.CASH_OPENING.OFFSET_ACCOUNT_INVALID',
  'FI.CASH_OPENING.APPROVAL_STATE_CHANGED', 'FI.CASH_OPENING.APPROVAL_RESULT_INVALID',
  'FI.CASH_OPENING.BASE_CURRENCY_CHANGED', 'FI.CASH_OPENING.LOCK_TIMEOUT', 'FI.CASH_OPENING.INCONSISTENT_STATE',
  'COMMON.CONCURRENCY.CONFLICT', 'COMMON.PERMISSION.DENIED', ...GL_POSTING_ERROR_CODES,
] as const;

/** Signed amount with at most 15 integer and 4 fraction digits (decimal(19,4)); zero is a valid, explicit opening. */
export const CASH_OPENING_AMOUNT = /^-?\d{1,15}(\.\d{1,4})?$/;

export type CashOpeningIssues = Partial<Record<keyof CashOpeningDraft, string>>;

export function cashOpeningIssues(draft: CashOpeningDraft): CashOpeningIssues {
  const issues: CashOpeningIssues = {};
  if (!/^\d{4}-\d{2}-\d{2}$/.test(draft.effectiveDate)) issues.effectiveDate = 'fi.cashOpening.validation.dateRequired';
  const amount = draft.amount.trim();
  if (!CASH_OPENING_AMOUNT.test(amount)) issues.amount = 'fi.cashOpening.validation.amountInvalid';
  else if (!isZeroAmount(amount) && !draft.offsetAccountId) issues.offsetAccountId = 'fi.cashOpening.validation.offsetRequired';
  return issues;
}

export function isZeroAmount(amount: string): boolean { return /^-?0+(\.0+)?$/.test(amount.trim()); }

@Injectable({ providedIn: 'root' })
export class CashOpeningService {
  private readonly http = inject(HttpClient);
  private readonly api = '/api/v1/cm/cash-openings';

  errorKey(error: unknown): string { return apiErrorKey(error, CASH_OPENING_ERROR_CODES); }
  /** 404 FI.CASH_OPENING.NOT_FOUND on GET means the account has no claim yet (or is not visible in this company). */
  isMissing(error: unknown): boolean {
    return error instanceof HttpErrorResponse && error.status === 404;
  }
  get(fundAccountId: number): Observable<CashOpeningDetail> {
    return this.http.get(`${this.api}/${fundAccountId}`, { responseType: 'text' }).pipe(jsonTextErrors(),
      map(text => parseJsonWithDecimalText<CashOpeningDetail>(text, ['amount'])));
  }
  create(fundAccountId: number, draft: CashOpeningDraft): Observable<CashOpeningDetail> {
    return this.http.post<CashOpeningDetail>(this.api, { fundAccountId, ...this.body(draft) });
  }
  update(fundAccountId: number, version: number, draft: CashOpeningDraft): Observable<CashOpeningDetail> {
    return this.http.put<CashOpeningDetail>(`${this.api}/${fundAccountId}`, { version, ...this.body(draft) });
  }
  submit(fundAccountId: number, version: number): Observable<CashOpeningWorkflowResult> {
    return this.http.post<CashOpeningWorkflowResult>(`${this.api}/${fundAccountId}/submit`, { version });
  }
  withdraw(fundAccountId: number, version: number): Observable<CashOpeningWorkflowResult> {
    return this.http.post<CashOpeningWorkflowResult>(`${this.api}/${fundAccountId}/withdraw`, { version });
  }
  /** Amount travels as JSON text (the API reads numbers from strings) so no digit passes through a double. */
  private body(draft: CashOpeningDraft): { effectiveDate: string; amount: string; offsetAccountId: number | null } {
    const amount = draft.amount.trim();
    return { effectiveDate: draft.effectiveDate, amount, offsetAccountId: isZeroAmount(amount) ? null : draft.offsetAccountId };
  }
}
