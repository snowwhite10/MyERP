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
import { ComparisonPage } from './comparison-page';

describe('PUR-CMP-LABEL 介面 3.15 readable references', () => {
  const API = '/api/v1/pur/rfqs/3';
  let granted: string[];
  const offer = (quotationId: number, supplierId: number, code: string | null, rateId: number | null) => ({ quotationId, supplierId,
    quotationLineId: quotationId * 10, unitPrice: 60, currencyCode: 'MYR', taxRateId: 2, isComparable: true, unavailableReason: null,
    exchangeRate: 1, exchangeRateId: rateId, exchangeRateFrom: '2026-12-28', exchangeRateTo: null, taxRatePercent: 5,
    taxRateFrom: '2020-01-01', taxRateTo: null, baseNet: 4800, baseTax: 240, baseGross: 5040, status: 'Active',
    supplierCode: code, supplierName: code ? `Supplier ${code}` : null });
  const comparison = (rfqDocumentNo: string | null) => ({ rfqId: 3, comparisonDate: '2026-12-28', baseCurrencyCode: 'MYR', rfqDocumentNo,
    lines: [{ rfqLineId: 4, lineNo: 1, quantity: 80, offers: [{ ...offer(5, 6, 'S0006', null), taxRateCode: 'INVAT5' },
      { ...offer(6, 5, null, 12), taxRateCode: null }] }] });
  const award = { id: 21, rfqLineId: 4, quotationId: 5, supplierId: 6, reason: 'Best cost', quantity: 80, unitPrice: 60,
    currencyCode: 'MYR', baseCurrencyCode: 'MYR', taxRatePercent: 5, exchangeRate: 1, exchangeRateId: null, exchangeRateFrom: '2026-12-28',
    exchangeRateTo: null, comparisonDate: '2026-12-28', baseNet: 4800, baseTax: 240, baseGross: 5040, purchaseOrderId: null, purchaseOrderNo: null };
  beforeEach(() => {
    granted = ['PUR.RFQ.COMPARE'];
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter([]),
      ...provideTestTranslations('en'), provideNzIcons(APP_ICONS), { provide: ANIMATION_MODULE_TYPE, useValue: 'NoopAnimations' },
      { provide: ActivatedRoute, useFactory: () => ({ snapshot: { paramMap: convertToParamMap({ id: '3' }) } }) },
      { provide: CompanyContextService, useValue: { current: signal({ id: 1 }) } },
      { provide: PermissionService, useValue: { has: (c: string) => granted.includes(c), hasAny: (c: string[]) => c.some(x => granted.includes(x)) } }] });
  });
  afterEach(() => TestBed.inject(HttpTestingController).verify());

  async function create(body: object, awards: object[] = []) {
    const fixture = TestBed.createComponent(ComparisonPage);
    TestBed.tick();
    const http = TestBed.inject(HttpTestingController);
    http.expectOne(`${API}/comparison`).flush(body);
    http.expectOne(`${API}/award-context`).flush({ rfqId: 3, documentNo: 'RFQ2026110003', status: 'Sent', version: 2, awards });
    fixture.detectChanges();
    const element = fixture.nativeElement as HTMLElement;
    const text = (id: string) => element.querySelector(`[data-testid="${id}"]`)?.textContent?.replace(/\s+/g, ' ').trim();
    return { element, text };
  }

  it('titles the page with the RFQ number and names each supplier by code · name', async () => {
    const { element, text } = await create(comparison('RFQ2026110003'));
    expect(text('pur-comparison-rfq')).toBe('RFQ2026110003');
    expect(text('pur-comparison-supplier-5')).toBe('S0006 · Supplier S0006');
    expect(text('pur-comparison-supplier-6')).toBe('#5');
    expect(element.querySelector('[data-testid="pur-comparison-line-1"] th')?.textContent?.trim()).toBe('Supplier');
  });

  it('names the input tax rate by its tax code, keeping #ID only when Master Data has no code for it', async () => {
    const { text } = await create(comparison('RFQ2026110003'));
    expect(text('pur-comparison-offer-5')).toContain('· INVAT5');
    expect(text('pur-comparison-offer-5')).not.toContain('#2');
    expect(text('pur-comparison-offer-6')).toContain('· #2');
  });

  it('describes the exchange rate by currency pair and effective date, never by the rate record ID', async () => {
    const { text } = await create(comparison('RFQ2026110003'));
    expect(text('pur-comparison-offer-5')).toContain('MYR → MYR · Effective 2026-12-28');
    expect(text('pur-comparison-offer-5')).not.toContain('Rate source');
    expect(text('pur-comparison-offer-6')).toContain('MYR → MYR · Effective 2026-12-28');
    expect(text('pur-comparison-offer-6')).not.toContain('#12');
  });

  it('uses the award context number when the comparison reply has none, and names the awarded supplier', async () => {
    const { text } = await create(comparison(null), [award]);
    expect(text('pur-comparison-rfq')).toBe('RFQ2026110003');
    expect(text('pur-award-snapshot-1')).toContain('Supplier S0006 · Supplier S0006');
    expect(text('pur-award-snapshot-1')).not.toContain('#6');
  });
});
