import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ANIMATION_MODULE_TYPE, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { ActivatedRoute, convertToParamMap, provideRouter } from '@angular/router';
import { provideNzIcons } from 'ng-zorro-antd/icon';
import { provideTestTranslations } from '../../../testing/i18n-fixtures';
import { PermissionService } from '../../core/auth/permission.service';
import { CompanyContextService } from '../../core/company/company-context.service';
import { APP_ICONS } from '../../core/icons';
import { QuotationPage, currencyOptionReason, taxRateOptionReason } from './quotation-page';

describe('PUR-QUOTE-CTX-006 quotation option reasons', () => {
  it('explains an empty currency list only after the context has loaded', () => {
    expect(currencyOptionReason(false, 0)).toBeNull();
    expect(currencyOptionReason(true, 0)).toBe('pur.quotation.noCurrencies');
    expect(currencyOptionReason(true, 1)).toBeNull();
  });

  it('asks for a quote date before explaining missing input tax rates', () => {
    expect(taxRateOptionReason('', null, 0)).toBe('pur.quotation.taxNeedsDate');
    expect(taxRateOptionReason('2028-02-30', null, 0)).toBe('pur.quotation.taxNeedsDate');
    expect(taxRateOptionReason('', '', 1)).toBeNull();
  });

  it('says the quote date has no effective rate only for the completed lookup of that date', () => {
    expect(taxRateOptionReason('2028-02-29', '2028-02-29', 0)).toBe('pur.quotation.noTaxRates');
    // 請求進行中、失敗或回應屬於舊日期時不下結論，避免誤導用戶。
    expect(taxRateOptionReason('2028-02-29', null, 0)).toBeNull();
    expect(taxRateOptionReason('2028-03-01', '2028-02-29', 0)).toBeNull();
    expect(taxRateOptionReason('2028-02-29', '2028-02-29', 2)).toBeNull();
  });
});

describe('PUR-QUOTE-LABEL 介面 3.14 readable references', () => {
  const API = '/api/v1/pur/rfqs/3';
  let granted: string[];
  let query: Record<string, string>;
  const invited = [{ supplierId: 5, code: 'S0005', name: 'Litware Tools Ltd.' }, { supplierId: 6, code: null, name: null }];
  const summary = (id: number, supplierId: number, code: string | null) => ({ id, rfqId: 3, supplierId, status: 'Active',
    currentRevisionNo: 1, quoteDate: '2026-12-03', validUntil: '2026-12-31', version: 1, isExpired: false,
    rfqDocumentNo: 'RFQ2026110003', supplierCode: code, supplierName: code ? 'Litware Tools Ltd.' : null });
  const detail = { id: 5, rfqId: 3, supplierId: 5, status: 'Active', currentRevisionNo: 1, version: 1, isExpired: false,
    rfqDocumentNo: 'RFQ2026110003', supplierCode: 'S0005', supplierName: 'Litware Tools Ltd.',
    revisions: [{ id: 1, revisionNo: 1, quoteDate: '2026-12-03', validUntil: '2026-12-31', remark: null, lines: [
      { id: 11, rfqLineId: 4, unitPrice: 63.6, currencyCode: 'MYR', taxRateId: 2, rfqLineNo: 1, itemId: 77, itemCode: 'M-77', itemName: 'Bolt', taxRateCode: 'INVAT5' },
      { id: 12, rfqLineId: 8, unitPrice: 1, currencyCode: 'MYR', taxRateId: 9, rfqLineNo: 2, itemId: 78, itemCode: null, itemName: null }] }] };
  const context = { rfq: { id: 3, status: 'Sent', documentNo: 'RFQ2026110003',
    lines: [{ id: 4, lineNo: 1, itemId: 77, requisitionLineId: null, requiredDate: '2026-12-20', quantity: 80, remark: null }],
    invitations: [{ id: 1, supplierId: 6, supplierCodeSnapshot: 'S0006', supplierNameSnapshot: 'Fabrikam', sentAt: '2026-12-01T00:00:00' }] },
    currencies: [{ code: 'MYR', name: 'Malaysian Ringgit' }], taxRates: [{ id: 2, code: 'INVAT5', name: 'Input VAT 5%', ratePercent: 5 }] };
  beforeEach(() => {
    granted = ['PUR.QUOTATION.VIEW'];
    query = {};
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter([]),
      ...provideTestTranslations('en'), provideNzIcons(APP_ICONS), { provide: ANIMATION_MODULE_TYPE, useValue: 'NoopAnimations' },
      { provide: ActivatedRoute, useFactory: () => ({ snapshot: { paramMap: convertToParamMap({ id: '3' }), queryParamMap: convertToParamMap(query) } }) },
      { provide: CompanyContextService, useValue: { current: signal({ id: 1 }) } },
      { provide: PermissionService, useValue: { has: (c: string) => granted.includes(c), hasAny: (c: string[]) => c.some(x => granted.includes(x)) } }] });
  });
  afterEach(() => TestBed.inject(HttpTestingController).verify());

  async function create(options: object = invited, status = 200) {
    const fixture = TestBed.createComponent(QuotationPage);
    TestBed.tick();
    const http = TestBed.inject(HttpTestingController);
    http.expectOne(`${API}/quotations/supplier-options`).flush(options, { status, statusText: status === 200 ? 'OK' : 'Error' });
    const element = fixture.nativeElement as HTMLElement;
    const text = (id: string) => element.querySelector(`[data-testid="${id}"]`)?.textContent?.replace(/\s+/g, ' ').trim();
    return { fixture, http, element, text };
  }

  it('shows the RFQ number, supplier code · name and revision lines by line number and item for a view-only reader', async () => {
    const { fixture, http, text } = await create();
    http.expectOne(r => r.url === `${API}/quotations`).flush({ items: [summary(5, 5, 'S0005'), summary(6, 6, null)], totalCount: 2, page: 1, pageSize: 20 });
    fixture.detectChanges();
    expect(text('pur-quotation-rfq')).toBe('RFQ2026110003');
    expect(text('pur-quotation-supplier-5')).toBe('S0005 · Litware Tools Ltd.');
    expect(text('pur-quotation-supplier-6')).toBe('#6');
    fixture.componentInstance.view(summary(5, 5, 'S0005') as never);
    http.expectOne(`${API}/quotations/5`).flush(detail);
    fixture.detectChanges();
    expect(text('pur-quotation-detail-title')).toBe('Supplier S0005 · Litware Tools Ltd. · Active');
    expect(text('pur-quotation-line-11')).toContain('1 · M-77 · Bolt');
    expect(text('pur-quotation-line-12')).toContain('2 · #78');
    // Without the quote context (no QUOTE permission) the saved detail still names the tax code; a rate MD no longer has keeps #ID.
    expect(text('pur-quotation-line-11')).toContain('INVAT5');
    expect(text('pur-quotation-line-11')).not.toContain('#2');
    expect(text('pur-quotation-line-12')).toContain('#9');
  });

  it('uses the quote context for the title, invited supplier snapshots and the tax rate code · percent', async () => {
    granted = ['PUR.QUOTATION.VIEW', 'PUR.QUOTATION.QUOTE'];
    const { fixture, http, text } = await create();
    http.expectOne(r => r.url === `${API}/quotations`).flush({ items: [{ ...summary(6, 6, null), rfqDocumentNo: null }], totalCount: 1, page: 1, pageSize: 20 });
    http.expectOne(r => r.url === `${API}/quotation-context`).flush(context);
    fixture.detectChanges();
    expect(text('pur-quotation-rfq')).toBe('RFQ2026110003');
    expect(text('pur-quotation-supplier-6')).toBe('S0006 · Fabrikam');
    fixture.componentInstance.view(summary(5, 5, 'S0005') as never);
    http.expectOne(`${API}/quotations/5`).flush(detail);
    fixture.detectChanges();
    expect(text('pur-quotation-line-11')).toContain('INVAT5 (5%)');
    expect(text('pur-quotation-line-12')).toContain('#9');
  });

  it('PUR-QUOTE-UI-012 puts the close button beside the detail title and groups Add revision / Withdraw in one spaced row', async () => {
    granted = ['PUR.QUOTATION.VIEW', 'PUR.QUOTATION.QUOTE'];
    const { fixture, http, element } = await create();
    http.expectOne(r => r.url === `${API}/quotations`).flush({ items: [summary(5, 5, 'S0005')], totalCount: 1, page: 1, pageSize: 20 });
    http.expectOne(r => r.url === `${API}/quotation-context`).flush(context);
    fixture.detectChanges();
    fixture.componentInstance.view(summary(5, 5, 'S0005') as never);
    http.expectOne(`${API}/quotations/5`).flush(detail);
    fixture.detectChanges();
    const head = element.querySelector('[data-testid="pur-quotation-detail"] > .detail-head')!;
    expect(head.querySelector('[data-testid="pur-quotation-detail-title"]')).not.toBeNull();
    expect(head.querySelector('button')?.getAttribute('aria-label')).toBe(head.querySelector('button')?.getAttribute('title'));
    const actions = element.querySelector('[data-testid="pur-quotation-detail"] > .actions')!;
    expect(actions.querySelector('[data-testid="pur-quotation-revise"]')).not.toBeNull();
    expect(actions.querySelector('[data-testid="pur-quotation-withdraw"]')).not.toBeNull();
  });

  it('filters by an invited supplier chosen by code · name instead of a typed supplier ID', async () => {
    const { fixture, http, element } = await create();
    http.expectOne(r => r.url === `${API}/quotations`).flush({ items: [], totalCount: 0, page: 1, pageSize: 20 });
    fixture.detectChanges();
    const select = element.querySelector<HTMLSelectElement>('[data-testid="pur-quotation-supplier"]')!;
    expect(select.tagName).toBe('SELECT');
    expect([...select.options].map(x => x.textContent?.trim())).toEqual(['All', 'S0005 · Litware Tools Ltd.', '#6']);
    expect(element.querySelector('label:has([data-testid="pur-quotation-supplier"])')?.textContent).toContain('Supplier');
    expect(element.querySelector('label:has([data-testid="pur-quotation-supplier"])')?.textContent).not.toContain('Supplier ID');
    select.value = select.options[1].value; select.dispatchEvent(new Event('change'));
    element.querySelector<HTMLButtonElement>('[data-testid="pur-quotation-search"]')!.click();
    const filtered = http.expectOne(r => r.url === `${API}/quotations`);
    expect(filtered.request.params.get('supplierId')).toBe('5');
    filtered.flush({ items: [], totalCount: 0, page: 1, pageSize: 20 });
    element.querySelector<HTMLButtonElement>('[data-testid="pur-quotation-reset"]')!.click();
    expect(http.expectOne(r => r.url === `${API}/quotations`).request.params.has('supplierId')).toBe(false);
  });

  it('keeps a supplierId link working: an uninvited ID stays selectable as #ID and is sent', async () => {
    query = { supplierId: '9' };
    const { fixture, http, element } = await create();
    expect(http.expectOne(r => r.url === `${API}/quotations`).request.params.get('supplierId')).toBe('9');
    fixture.detectChanges(); await fixture.whenStable(); fixture.detectChanges();
    const select = element.querySelector<HTMLSelectElement>('[data-testid="pur-quotation-supplier"]')!;
    expect([...select.options].map(x => x.textContent?.trim())).toEqual(['All', 'S0005 · Litware Tools Ltd.', '#6', '#9']);
    expect(select.selectedOptions[0]?.textContent?.trim()).toBe('#9');
  });

  it('keeps the list and the All choice when the supplier options cannot load', async () => {
    const { fixture, http, element, text } = await create({ traceId: 'x' }, 500);
    http.expectOne(r => r.url === `${API}/quotations`).flush({ items: [summary(5, 5, 'S0005')], totalCount: 1, page: 1, pageSize: 20 });
    fixture.detectChanges();
    const select = element.querySelector<HTMLSelectElement>('[data-testid="pur-quotation-supplier"]')!;
    expect([...select.options].map(x => x.textContent?.trim())).toEqual(['All']);
    expect(text('pur-quotation-supplier-5')).toBe('S0005 · Litware Tools Ltd.');
  });

  it('falls back to the RFQ ID in the title while nothing carries the number', async () => {
    const { fixture, http, text } = await create();
    http.expectOne(r => r.url === `${API}/quotations`).flush({ items: [], totalCount: 0, page: 1, pageSize: 20 });
    fixture.detectChanges();
    expect(text('pur-quotation-rfq')).toBe('#3');
  });
});
