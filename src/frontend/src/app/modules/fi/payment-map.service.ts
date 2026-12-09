import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { apiErrorKey } from '../../core/http/api-error';
import { accountUnusable, SalesMappedAccount } from './sales-map.service';

const API = '/api/v1/gl/purchase-payment-account-map';

/** Request fields, in screen order; also the keys of the 422 `accountErrors` extension (ADR-254). */
export const PAYMENT_MAP_FIELDS = ['unappliedPaymentAccountCode', 'payableAccountCode'] as const;
export type PaymentMapField = (typeof PAYMENT_MAP_FIELDS)[number];
/** MD account code length (`varchar(30)`, BR-FI-170). */
export const PAYMENT_MAP_CODE_MAX = 30;

/** 422 reason on the AP field when it equals the unapplied-payment code (trimmed, case-insensitive). */
export const PAYMENT_MAP_SAME_ACCOUNT = 'FI.PAYMENT_MAP.SAME_ACCOUNT';
/** Read warning: the AP control code differs from the purchase invoice map's payable code (allowed, ADR-251). */
export const PAYMENT_MAP_PAYABLE_DIFFERS = 'FI.PAYMENT_MAP.PAYABLE_DIFFERS_FROM_PURCHASE_MAP';

/** Reasons the server may give per field; anything else is shown as a generic invalid-account reason. */
export const PAYMENT_MAP_ACCOUNT_REASONS = ['MD.ACCOUNT.NOT_FOUND', 'MD.ACCOUNT.INACTIVE', 'MD.ACCOUNT.NOT_POSTABLE',
  PAYMENT_MAP_SAME_ACCOUNT] as const;

/** Mapped account with its current MD label (same shape as the sales and purchase invoice maps). */
export type PaymentMappedAccount = SalesMappedAccount;

/**
 * `GET` result; an unconfigured company has `configured=false`, version 0 and null accounts. `purchaseInvoicePayableAccountCode`
 * is the purchase invoice map's AP code (null when that map is not set up); `warnings` may hold `PAYABLE_DIFFERS_FROM_PURCHASE_MAP`.
 */
export interface PurchasePaymentAccountMap {
  configured: boolean;
  version: number;
  unappliedPaymentAccount: PaymentMappedAccount | null;
  payableAccount: PaymentMappedAccount | null;
  purchaseInvoicePayableAccountCode: string | null;
  warnings: string[];
  createdAt: string | null;
  createdBy: number | null;
  updatedAt: string | null;
  updatedBy: number | null;
}

export type PaymentMapCodes = Record<PaymentMapField, string>;

/** `PUT` result: `changed=false` means the codes equal the saved ones and no new version was created. */
export interface PaymentMapWriteResult { map: PurchasePaymentAccountMap; changed: boolean; }

/** Errors this page names; all others fall back to the shared generic messages. */
export const PAYMENT_MAP_ERROR_CODES = ['FI.PAYMENT_MAP.VERSION_CONFLICT', 'FI.PAYMENT_MAP.ACCOUNT_INVALID',
  PAYMENT_MAP_SAME_ACCOUNT, PAYMENT_MAP_PAYABLE_DIFFERS, 'COMMON.PERMISSION.DENIED'];

/** Account of the map for a request field. */
export function paymentMappedAccount(map: PurchasePaymentAccountMap, field: PaymentMapField): PaymentMappedAccount | null {
  return field === 'unappliedPaymentAccountCode' ? map.unappliedPaymentAccount : map.payableAccount;
}

/** True when the saved account would make payment or write-off posting fail (missing, inactive or has child accounts). */
export const paymentAccountUnusable = accountUnusable;

/** True when the saved AP control account differs from the purchase invoice map's payable account. */
export function payableDiffersFromPurchaseMap(map: PurchasePaymentAccountMap): boolean {
  return map.configured && (map.warnings ?? []).includes(PAYMENT_MAP_PAYABLE_DIFFERS);
}

/** Per-field reasons of a 422 `FI.PAYMENT_MAP.ACCOUNT_INVALID`; unknown fields are ignored, unknown reasons kept as `other`. */
export function paymentMapAccountErrors(error: unknown): Partial<Record<PaymentMapField, string>> {
  if (!(error instanceof HttpErrorResponse) || error.status !== 422) return {};
  const body = error.error as { errorCode?: unknown; accountErrors?: unknown } | null;
  if (body?.errorCode !== 'FI.PAYMENT_MAP.ACCOUNT_INVALID' || !body.accountErrors || typeof body.accountErrors !== 'object') return {};
  const reasons = body.accountErrors as Record<string, unknown>;
  const result: Partial<Record<PaymentMapField, string>> = {};
  for (const field of PAYMENT_MAP_FIELDS) {
    const reason = reasons[field];
    if (reason === undefined) continue;
    result[field] = (PAYMENT_MAP_ACCOUNT_REASONS as readonly unknown[]).includes(reason) ? String(reason) : 'other';
  }
  return result;
}

/** FI purchase payment account map (REQ_F4116.3.8, interface 6.34); the server scopes the map to the current company. */
@Injectable({ providedIn: 'root' })
export class PaymentMapService {
  private readonly http = inject(HttpClient);

  errorKey(error: unknown): string { return apiErrorKey(error, PAYMENT_MAP_ERROR_CODES); }

  get(): Observable<PurchasePaymentAccountMap> { return this.http.get<PurchasePaymentAccountMap>(API); }

  /** `version` 0 creates the map; otherwise it must be the saved version (409 when stale). */
  save(version: number, codes: PaymentMapCodes): Observable<PaymentMapWriteResult> {
    return this.http.put<PaymentMapWriteResult>(API, { version, ...codes });
  }
}
