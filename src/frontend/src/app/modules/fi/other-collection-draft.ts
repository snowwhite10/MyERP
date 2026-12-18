import { validIsoDate } from '../../shared/date';
import { OtherCollectionDraft } from './other-collection.service';

export type OtherCollectionField = keyof OtherCollectionDraft;
export type OtherCollectionIssues = Partial<Record<OtherCollectionField, string>>;

/** Client preflight mirrors OtherCollectionDocumentService field limits (BR-FI-052); the server remains authoritative. */
export function otherCollectionIssues(draft: OtherCollectionDraft): OtherCollectionIssues {
  const issues: OtherCollectionIssues = {};
  const payer = draft.payerDescription.trim();
  const reference = draft.bankReference.trim();
  if (!payer || payer.length > 200 || /[\x00-\x1f\x7f]/.test(payer)) issues.payerDescription = 'payerInvalid';
  if (!Number.isSafeInteger(draft.incomeCategoryId) || draft.incomeCategoryId <= 0) issues.incomeCategoryId = 'categoryRequired';
  if (!Number.isSafeInteger(draft.bankAccountId) || draft.bankAccountId <= 0) issues.bankAccountId = 'fundRequired';
  if (!reference || reference.length > 50 || /[\x00-\x1f\x7f]/.test(reference)) issues.bankReference = 'referenceInvalid';
  if (!validIsoDate(draft.businessDate)) issues.businessDate = 'dateInvalid';
  const amount = draft.amount.trim();
  if (!/^(?:0|[1-9]\d{0,14})(?:\.\d{1,4})?$/.test(amount) || !/[1-9]/.test(amount)) issues.amount = 'amountInvalid';
  if ((draft.remark ?? '').trim().length > 500) issues.remark = 'remarkInvalid';
  return issues;
}
