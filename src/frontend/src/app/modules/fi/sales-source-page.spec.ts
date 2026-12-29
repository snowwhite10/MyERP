import { HttpRequest, provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ANIMATION_MODULE_TYPE, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { ActivatedRoute, convertToParamMap, Router } from '@angular/router';
import { provideNzIcons } from 'ng-zorro-antd/icon';
import enErrors from '../../../../public/i18n/en/errors.json';
import enFi from '../../../../public/i18n/en/fi.json';
import enLayout from '../../../../public/i18n/en/layout.json';
import { provideTestTranslations } from '../../../testing/i18n-fixtures';
import { CompanyContextService } from '../../core/company/company-context.service';
import { APP_ICONS } from '../../core/icons';
import { SalesSourcePage } from './sales-source-page';

const API = '/api/v1/ar/sales-sources';
const row = { id: 12, customerId: 4, sourceType: 'Invoice', sourceId: 9, sourceVersion: 2,
  businessDate: '2026-11-25', currency: 'TWD', baseCurrency: 'TWD', grossAmount: 420,
  baseGrossAmount: 420, glJournalId: 28, receivableId: 7, openBaseAmount: 315,
  sourceDocumentNo: 'SI2026110009', customerCode: 'C004', customerName: 'Acme Trading' };
const list = (items: object[]) => JSON.stringify({ items, totalCount: items.length, page: 1, pageSize: 20 });

describe('FI-SRC-UI-001/002/007 source trace screen', () => {
  const current = signal(1);
  beforeEach(() => TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting(),
    ...provideTestTranslations('en'), provideNzIcons(APP_ICONS),
    { provide: ANIMATION_MODULE_TYPE, useValue: 'NoopAnimations' },
    { provide: CompanyContextService, useValue: { current } }] }));
  afterEach(() => TestBed.inject(HttpTestingController).verify());
  const isList = (r: HttpRequest<unknown>) => r.url === API && r.method === 'GET';
  function create(items: object[] = [row]) {
    const fixture = TestBed.createComponent(SalesSourcePage); TestBed.tick();
    const http = TestBed.inject(HttpTestingController);
    http.expectOne(isList).flush(list(items)); fixture.detectChanges();
    return { fixture, page: fixture.componentInstance, http,
      text: (id: string) => (fixture.nativeElement as HTMLElement).querySelector(`[data-testid="${id}"]`)?.textContent?.trim() ?? '' };
  }

  it('renders the saved source, current open amount, journal and linked credit allocation', () => {
    const { page, http, fixture, text } = create();
    expect(text('fi-source-row-12')).toContain('420');
    page.view(12);
    http.expectOne(`${API}/12`).flush(JSON.stringify({ source: row, netAmount: 400, taxAmount: 20,
      baseNetAmount: 400, baseTaxAmount: 20, exchangeRate: 1,
      allocations: [{ id: 31, creditSourceId: 14, receivableId: 7, originalSourceId: 9,
        invoiceLineId: 18, quantity: 1, grossAmount: 105, baseGrossAmount: 105 }] }));
    fixture.detectChanges();
    expect(text('fi-source-open')).toContain('315');
    expect(text('fi-source-allocations')).toContain('105');
    expect(text('fi-source-detail')).toContain('#28');
  });

  it('FI-SRC-UI-008 shows document numbers and customer code and name instead of internal IDs (5.26)', () => {
    const { page, http, fixture, text } = create([row, { ...row, id: 13, sourceType: 'Return', sourceId: 2, customerId: 8,
      sourceDocumentNo: null, customerCode: null, customerName: null, receivableId: null, openBaseAmount: null }]);
    expect(text('fi-source-view-12')).toBe('SI2026110009');
    expect(text('fi-source-customer-12')).toBe('C004 · Acme Trading');
    expect(text('fi-source-row-12')).not.toMatch(/#(12|9|4|7)\b/);
    // A return SD has not numbered for FI reads as its type; a customer MD no longer returns shows a dash.
    expect(text('fi-source-view-13')).toBe('Sales return');
    expect(text('fi-source-customer-13')).toBe('—');
    expect(text('fi-source-row-13')).not.toMatch(/#(13|2|8)\b/);
    page.view(12);
    http.expectOne(`${API}/12`).flush(JSON.stringify({ source: row, netAmount: 400, taxAmount: 20,
      baseNetAmount: 400, baseTaxAmount: 20, exchangeRate: 1,
      allocations: [{ id: 31, creditSourceId: 14, receivableId: 7, originalSourceId: 9, invoiceLineId: 18, quantity: 1,
        grossAmount: 105, baseGrossAmount: 105, originalDocumentNo: 'SI2026110009', creditDocumentNo: 'SR2026120002' }] }));
    fixture.detectChanges();
    expect(text('fi-source-detail-title')).toBe('Invoice · SI2026110009');
    expect(text('fi-source-detail-customer')).toBe('C004 · Acme Trading');
    expect(text('fi-source-allocations')).toContain('SI2026110009');
    expect(text('fi-source-allocations')).toContain('SR2026120002');
    expect(text('fi-source-detail')).not.toMatch(/#(12|14|9|4|7)\b/);
  });

  it('refuses invalid customer/date/source key locally, and a failed read never claims the list is empty', () => {
    const { page, http, fixture, text } = create([]);
    page.customerId = '0'; page.search(); fixture.detectChanges();
    expect(text('fi-source-validation')).toContain('positive whole');
    http.expectNone(isList);
    page.customerId = ''; page.from = '2026-12-01'; page.to = '2026-11-01'; page.search();
    expect(text('fi-source-validation')).toBeTruthy(); http.expectNone(isList);
    page.lookupId = '0'; page.lookup(); http.expectNone(r => r.url.includes('/by-key/'));
    page.reset(); http.expectOne(isList).flush({ errorCode: 'SERVER', traceId: 'trace-31' }, { status: 500, statusText: 'Error' });
    fixture.detectChanges(); expect(text('fi-source-error')).toContain('trace-31');
    expect(text('fi-source-table')).toContain('read failed');
  });

  it('discards a late detail after a company switch and rejects IDs that JavaScript would round', () => {
    const { page, fixture, http, text } = create();
    page.view(12);
    const pending = http.expectOne(`${API}/12`);
    current.set(2); TestBed.tick();
    http.expectOne(isList).flush(list([]));
    pending.flush(JSON.stringify({ source: row, netAmount: 400, taxAmount: 20,
      baseNetAmount: 400, baseTaxAmount: 20, exchangeRate: 1, allocations: [] }));
    fixture.detectChanges();
    expect(text('fi-source-detail')).toBe('');
    page.lookupId = '9007199254740993'; page.lookup(); fixture.detectChanges();
    expect(text('fi-source-validation')).toContain('positive whole');
    http.expectNone(r => r.url.includes('/by-key/'));
    current.set(1);
  });

  it('has translations for every source label in all three languages', () => {
    for (const dict of [enFi, requireFi('hant'), requireFi('hans')]) {
      expect(Object.keys(dict.salesSource).sort()).toEqual(Object.keys(enFi.salesSource).sort());
    }
    expect(enLayout.menu.salesSources).toBeTruthy(); expect(enErrors.http.network).toBeTruthy();
  });
});

function requireFi(which: 'hant' | 'hans') {
  return which === 'hant' ? hantFi : hansFi;
}

describe('FI-SRC-URL-001/002/003 shareable trace state', () => {
  const current = signal(1);
  let query: Record<string, string>;
  const navigate = vi.fn((_commands: unknown[], _extras: { queryParams: Record<string, unknown> }) => Promise.resolve(true));
  const isList = (r: HttpRequest<unknown>) => r.url === API && r.method === 'GET';
  beforeEach(() => {
    current.set(1); query = {}; navigate.mockClear();
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting(),
      ...provideTestTranslations('en'), provideNzIcons(APP_ICONS),
      { provide: ANIMATION_MODULE_TYPE, useValue: 'NoopAnimations' },
      { provide: CompanyContextService, useValue: { current } },
      { provide: ActivatedRoute, useFactory: () => ({ snapshot: { queryParamMap: convertToParamMap(query) } }) },
      { provide: Router, useValue: { navigate,
        createUrlTree: (_commands: unknown[], extras: { queryParams: Record<string, unknown> }) => extras.queryParams,
        serializeUrl: (params: Record<string, unknown>) => `?source=${params['source']}` } }] });
  });
  afterEach(() => TestBed.inject(HttpTestingController).verify());
  const latestUrl = () => navigate.mock.calls.at(-1)?.[1]?.queryParams as Record<string, unknown>;

  it('restores valid filters, paging, sort and detail from a direct link', () => {
    query = { type: 'Return', customerId: '4', from: '2026-11-01', to: '2026-11-30',
      page: '3', pageSize: '50', sort: '-id', source: '12' };
    const fixture = TestBed.createComponent(SalesSourcePage); TestBed.tick();
    const http = TestBed.inject(HttpTestingController);
    const request = http.expectOne(isList);
    expect(request.request.params.get('sourceType')).toBe('Return');
    expect(request.request.params.get('customerId')).toBe('4');
    expect(request.request.params.get('page')).toBe('3');
    expect(request.request.params.get('pageSize')).toBe('50');
    expect(request.request.params.get('sort')).toBe('-id');
    request.flush({ items: [row], totalCount: 120, page: 3, pageSize: 50 });
    http.expectOne(`${API}/12`).flush({ source: row, netAmount: 400, taxAmount: 20,
      baseNetAmount: 400, baseTaxAmount: 20, exchangeRate: 1, allocations: [] });
    fixture.detectChanges();
    expect((fixture.nativeElement as HTMLElement).querySelector('[data-testid="fi-source-detail"]')).toBeTruthy();
    expect(latestUrl()).toMatchObject({ type: 'Return', customerId: '4', page: 3, pageSize: 50, sort: '-id', source: 12 });
    fixture.componentInstance.closeDetail();
    expect(latestUrl()['source']).toBeNull();
  });

  it('drops invalid link values and resets a page beyond the result, retaining submitted filters', () => {
    query = { type: 'Credit', customerId: '9007199254740993', from: '2026-02-30',
      to: '2026-03-01', page: '5', pageSize: '999', sort: 'customerId', source: '-1' };
    TestBed.createComponent(SalesSourcePage); TestBed.tick();
    const http = TestBed.inject(HttpTestingController);
    const request = http.expectOne(isList);
    expect(request.request.params.get('page')).toBe('5');
    expect(request.request.params.has('customerId')).toBe(false);
    expect(request.request.params.has('sourceType')).toBe(false);
    request.flush({ items: [], totalCount: 2, page: 5, pageSize: 20 });
    const fallback = http.expectOne(isList);
    expect(fallback.request.params.get('page')).toBe('1');
    fallback.flush({ items: [row], totalCount: 2, page: 1, pageSize: 20 });
    expect(latestUrl()).toMatchObject({ type: null, customerId: null, from: null,
      page: null, pageSize: null, sort: null, source: null });
  });

  it('keeps the applied query while a new input is unsubmitted, then clears it on company switch', () => {
    query = { type: 'Invoice', customerId: '4', page: '2' };
    const fixture = TestBed.createComponent(SalesSourcePage); TestBed.tick();
    const http = TestBed.inject(HttpTestingController);
    http.expectOne(isList).flush({ items: [row], totalCount: 40, page: 2, pageSize: 20 });
    const page = fixture.componentInstance;
    page.customerId = '8';
    page.onQuery({ pageIndex: 1, pageSize: 20, sort: [], filter: [] }); // nz-table initial default event
    page.onQuery({ pageIndex: 3, pageSize: 20, sort: [], filter: [] });
    const request = http.expectOne(isList);
    expect(request.request.params.get('customerId')).toBe('4');
    expect(latestUrl()).toMatchObject({ customerId: '4', page: 3 });
    request.flush({ items: [row], totalCount: 60, page: 3, pageSize: 20 });
    current.set(2); TestBed.tick();
    const switched = http.expectOne(isList);
    expect(switched.request.params.has('customerId')).toBe(false);
    expect(switched.request.params.get('page')).toBe('1');
    switched.flush(list([]));
    expect(latestUrl()).toMatchObject({ customerId: null, page: null, source: null });
  });
});
import hantFi from '../../../../public/i18n/zh-Hant/fi.json';
import hansFi from '../../../../public/i18n/zh-Hans/fi.json';
