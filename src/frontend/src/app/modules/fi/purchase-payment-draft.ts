import { validIsoDate } from '../../shared/date';
import { PurchasePaymentDraft } from './purchase-payment.service';

export type PurchasePaymentField = keyof PurchasePaymentDraft;
export type PurchasePaymentIssues = Partial<Record<PurchasePaymentField, string>>;

/** Client preflight mirrors PurchasePaymentDraftService.Validate; the server remains authoritative. */
export function purchasePaymentIssues(draft: PurchasePaymentDraft): PurchasePaymentIssues {
  const issues: PurchasePaymentIssues = {};
  const reference = draft.bankReference.trim();
  if (!Number.isSafeInteger(draft.supplierId) || draft.supplierId <= 0) issues.supplierId = 'supplierRequired';
  if (!Number.isSafeInteger(draft.bankAccountId) || draft.bankAccountId <= 0) issues.bankAccountId = 'fundRequired';
  if (!reference || reference.length > 50 || /[\x00-\x1f\x7f]/.test(reference)) issues.bankReference = 'referenceInvalid';
  if (!validIsoDate(draft.businessDate)) issues.businessDate = 'dateInvalid';
  const amount = draft.amount.trim();
  if (!/^(?:0|[1-9]\d{0,14})(?:\.\d{1,4})?$/.test(amount) || !/[1-9]/.test(amount)) issues.amount = 'amountInvalid';
  if ((draft.remark ?? '').trim().length > 500) issues.remark = 'remarkInvalid';
  return issues;
}
