import { HttpClient, HttpHeaders, HttpParams } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { map, Observable, timeout } from 'rxjs';
import { PagedResult } from '../../shared/list-page/table-query';
import { pricingTokens } from './document-pricing';
import { QuotationDraftForm, validateQuotationDraft } from './quotation-draft-form';

export { pricingTokens };

const API = '/api/v1/sal/quotations';

/** JSON decimal tokens are assembled from validated text so six-place values never pass through Number. */
export function quotationDraftJson(draft: QuotationDraftForm): string {
  if (Object.keys(validateQuotationDraft(draft)).length) throw new Error('Invalid quotation draft');
  const lines = draft.lines.map(line => `{${[
    `"lineNo":${line.lineNo}`, `"itemId":${line.itemId}`, `"quantity":${line.quantity}`,
    `"unitPrice":${line.unitPrice}`, `"discountRate":${line.discountRate}`,
    `"currencyCode":${JSON.stringify(line.currencyCode)}`, `"taxRateId":${line.taxRateId}`,
    ...pricingTokens(line),
  ].join(',')}}`).join(',');
  return `{${[
    `"customerId":${draft.customerId}`, `"businessDate":${JSON.stringify(draft.businessDate)}`,
    `"expiryDate":${JSON.stringify(draft.expiryDate)}`, `"remark":${JSON.stringify(draft.remark.trim())}`,
    `"lines":[${lines}]`,
  ].join(',')}}`;
}

export type SalesQuotationStatus = 'Draft' | 'Pending' | 'Rejected' | 'Approved' | 'Voided';

export interface SalesQuotationSummary {
  id: number;
  documentNo: string;
  customerId: number;
  customerName: string;
  businessDate: string;
  expiryDate: string;
  status: SalesQuotationStatus;
  originalGross: number;
  version: number;
}

export interface SalesQuotationLineDetail {
  id: number;
  lineNo: number;
  itemId: number;
  itemCode: string;
  itemName: string;
  quantity: number;
  unitPrice: number;
  discountRate: number;
  taxRateId: number;
  taxRatePercent: number;
  originalNet: number;
  originalTax: number;
  originalGross: number;
  baseNet: number;
  baseTax: number;
  baseGross: number;
  /** ADR-160 saved provenance; Legacy = saved before pricing rules. Absent from older mocks = Legacy. */
  pricingMode?: SalesLinePricingMode;
  pricingRuleId?: number | null;
  pricingRuleVersion?: number | null;
  ruleUnitPrice?: number | string | null;
  ruleDiscountCeiling?: number | string | null;
  overrideReason?: string | null;
  overrideBy?: number | null;
  overrideAt?: string | null;
}

export type SalesLinePricingMode = 'Legacy' | 'Rule' | 'Override';

export interface SalesQuotationDetail extends SalesQuotationSummary {
  customerCode: string;
  currencyCode: string;
  baseCurrencyCode: string;
  exchangeRate: number;
  originalNet: number;
  originalTax: number;
  baseNet: number;
  baseTax: number;
  baseGross: number;
  remark: string | null;
  lines: SalesQuotationLineDetail[];
  approvalInstanceId: number | null;
  isExpired: boolean;
  approvalHistory: {
    instanceId: number;
    status: string;
    submittedAt: string;
    steps: { stepNo: number; name: string; status: string; actedBy: number | null;
      actedAt: string | null; comment: string | null }[];
  }[];
}

export type SalesQuotationEditableDetail = Omit<SalesQuotationDetail, 'lines'> & {
  lines: (Omit<SalesQuotationLineDetail, 'quantity' | 'unitPrice' | 'discountRate' | 'ruleUnitPrice' | 'ruleDiscountCeiling'> & {
    quantity: string; unitPrice: string; discountRate: string;
    ruleUnitPrice?: string | null; ruleDiscountCeiling?: string | null;
  })[];
};

export interface SalesQuotationQuery {
  page: number;
  pageSize: number;
  keyword?: string;
  from?: string;
  to?: string;
  status?: SalesQuotationStatus;
  customerId?: number;
  sort?: string;
}

/** Reads only persisted SD data. The server applies company and VIEW data scope. */
@Injectable({ providedIn: 'root' })
export class SalesQuotationService {
  private readonly http = inject(HttpClient);

  list(query: SalesQuotationQuery): Observable<PagedResult<SalesQuotationSummary>> {
    let params = new HttpParams().set('page', query.page).set('pageSize', query.pageSize);
    for (const key of ['keyword', 'from', 'to', 'status', 'sort'] as const) {
      const value = query[key]?.trim();
      if (value) params = params.set(key, value);
    }
    if (query.customerId != null) params = params.set('customerId', query.customerId);
    return this.http.get<PagedResult<SalesQuotationSummary>>(API, { params });
  }

  get(id: number): Observable<SalesQuotationDetail> {
    return this.http.get<SalesQuotationDetail>(`${API}/${id}`);
  }

  /** Parse the three editable decimals as text before JSON.parse can round them. */
  getEditable(id: number): Observable<SalesQuotationEditableDetail> {
    return this.http.get(`${API}/${id}`, { responseType: 'text' }).pipe(map(raw => {
      const exact = raw.replace(/("(?:quantity|unitPrice|discountRate|ruleUnitPrice|ruleDiscountCeiling)"\s*:\s*)(-?(?:0|[1-9]\d*)(?:\.\d+)?(?:[eE][+-]?\d+)?)/g,
        '$1"$2"');
      return JSON.parse(exact) as SalesQuotationEditableDetail;
    }));
  }

  create(draft: QuotationDraftForm): Observable<SalesQuotationDetail> {
    return this.http.post<SalesQuotationDetail>(API, quotationDraftJson(draft),
      { headers: new HttpHeaders({ 'Content-Type': 'application/json' }) });
  }

  replace(id: number, version: number, draft: QuotationDraftForm): Observable<SalesQuotationDetail> {
    if (!Number.isSafeInteger(id) || id <= 0 || !Number.isSafeInteger(version) || version <= 0)
      throw new Error('Invalid quotation identity or version');
    return this.http.put<SalesQuotationDetail>(`${API}/${id}`,
      `{"version":${version},"draft":${quotationDraftJson(draft)}}`,
      { headers: new HttpHeaders({ 'Content-Type': 'application/json' }) });
  }

  /** REQ_F4112.1.3: send a current-version Draft to SYS approval; 200 is Pending, or Approved when no step applies. */
  submit(id: number, version: number): Observable<SalesQuotationDetail> { return this.command(id, version, 'submit'); }
  /** REQ_F4112.1.3: void a current-version Approved quotation that no order was made from. */
  void(id: number, version: number): Observable<SalesQuotationDetail> { return this.command(id, version, 'void'); }
  /** Soft-delete a current-version Draft (204, no body); the document number is never reused. */
  remove(id: number, version: number): Observable<void> {
    this.requireVersion(id, version);
    return this.http.delete<void>(`${API}/${id}`, { params: new HttpParams().set('version', version) }).pipe(timeout(10000));
  }
  private command(id: number, version: number, action: 'submit' | 'void'): Observable<SalesQuotationDetail> {
    this.requireVersion(id, version);
    return this.http.post<SalesQuotationDetail>(`${API}/${id}/${action}`, { version }).pipe(timeout(10000));
  }
  private requireVersion(id: number, version: number): void {
    if (!Number.isSafeInteger(id) || id <= 0 || !Number.isSafeInteger(version) || version <= 0)
      throw new Error('Invalid quotation identity or version');
  }
}
