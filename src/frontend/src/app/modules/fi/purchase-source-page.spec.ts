import { HttpRequest, provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ANIMATION_MODULE_TYPE, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { ActivatedRoute, Router, convertToParamMap } from '@angular/router';
import { provideNzIcons } from 'ng-zorro-antd/icon';
import enErrors from '../../../../public/i18n/en/errors.json';
import enFi from '../../../../public/i18n/en/fi.json';
import enLayout from '../../../../public/i18n/en/layout.json';
import hansErrors from '../../../../public/i18n/zh-Hans/errors.json';
import hansFi from '../../../../public/i18n/zh-Hans/fi.json';
import hantErrors from '../../../../public/i18n/zh-Hant/errors.json';
import hantFi from '../../../../public/i18n/zh-Hant/fi.json';
import { provideTestTranslations } from '../../../testing/i18n-fixtures';
import { CompanyContextService } from '../../core/company/company-context.service';
import { APP_ICONS } from '../../core/icons';
import { PurchaseSourcePage } from './purchase-source-page';

const API = '/api/v1/ap/purchase-sources';
const row = { id: 12, supplierId: 4, sourceType: 'PurchaseInvoice', sourceId: 9, sourceVersion: 3,
  businessDate: '2026-11-26', currency: 'TWD', baseCurrency: 'TWD', grossAmount: 8.4, baseGrossAmount: 8.4,
  glJournalId: 28, payableId: 7, openAmount: 8.4, openBaseAmount: 8.4,
  sourceDocumentNo: 'INV-0009', supplierCode: 'S004', supplierName: 'Fourth Coffee' };
const detail = (openBase = 8.4) => JSON.stringify({ source: { ...row, openAmount: openBase, openBaseAmount: openBase },
  netAmount: 8, taxAmount: 0.4, baseNetAmount: 8, baseTaxAmount: 0.4, exchangeRate: 1,
  payable: { id: 7, postingDate: '2026-11-26', originalAmount: 8.4, openAmount: openBase, originalBaseAmount: 8.4, openBaseAmount: openBase } });
const list = (items: object[]) => JSON.stringify({ items, totalCount: items.length, page: 1, pageSize: 20 });

describe('FI-PSRC-UI-001/002/004/006/007 purchase source trace screen 6.33', () => {
  const current = signal(1);
  beforeEach(() => TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting(),
    ...provideTestTranslations('en'), provideNzIcons(APP_ICONS),
    { provide: ANIMATION_MODULE_TYPE, useValue: 'NoopAnimations' },
    { provide: CompanyContextService, useValue: { current } }] }));
  afterEach(() => TestBed.inject(HttpTestingController).verify());
  const isList = (r: HttpRequest<unknown>) => r.url === API && r.method === 'GET';
  function create(items: object[] = [row]) {
    const fixture = TestBed.createComponent(PurchaseSourcePage); TestBed.tick();
    const http = TestBed.inject(HttpTestingController);
    http.expectOne(isList).flush(list(items)); fixture.detectChanges();
    return { fixture, page: fixture.componentInstance, http,
      text: (id: string) => (fixture.nativeElement as HTMLElement).querySelector(`[data-testid="${id}"]`)?.textContent?.trim() ?? '' };
  }

  it('renders the saved source, payable, journal and open balance; a fully paid payable is labelled so', () => {
    const { page, http, fixture, text } = create();
    expect(text('fi-psource-row-12')).toContain('8.4');
    expect(text('fi-psource-row-12')).toContain('#28');
    page.view(12);
    http.expectOne(`${API}/12`).flush(detail());
    fixture.detectChanges();
    expect(text('fi-psource-journal')).toBe('#28');
    expect(text('fi-psource-open-base')).toContain('8.4');
    expect(text('fi-psource-payable')).toContain('2026-11-26');
    expect(text('fi-psource-state')).toBe('Unpaid');
    page.openKey(9);
    http.expectOne(`${API}/by-key/PurchaseInvoice/9`).flush(detail(0));
    fixture.detectChanges();
    expect(text('fi-psource-state')).toBe('Fully paid');
  });

  it('FI-PSRC-UI-008 shows the invoice number, supplier code and name and payable state instead of internal IDs (5.28)', () => {
    const { page, http, fixture, text } = create([row, { ...row, id: 13, sourceId: 10, supplierId: 5, sourceDocumentNo: null,
      supplierCode: null, supplierName: null, openAmount: 0, openBaseAmount: 0 }]);
    expect(text('fi-psource-view-12')).toBe('INV-0009');
    expect(text('fi-psource-supplier-12')).toBe('S004 · Fourth Coffee');
    expect(text('fi-psource-row-12')).toContain('Unpaid');
    expect(text('fi-psource-row-12')).not.toMatch(/#(12|9|4|7)\b/);
    // Without a number or an MD label the cell says so in words; it never falls back to the internal ID.
    expect(text('fi-psource-view-13')).toBe('Purchase invoice (no number)');
    expect(text('fi-psource-supplier-13')).toBe('—');
    expect(text('fi-psource-row-13')).toContain('Fully paid');
    expect(text('fi-psource-row-13')).not.toMatch(/#(13|10|5)\b/);
    page.view(12);
    http.expectOne(`${API}/12`).flush(detail()); fixture.detectChanges();
    expect(text('fi-psource-detail-supplier')).toBe('S004 · Fourth Coffee');
    expect(text('fi-psource-detail')).not.toMatch(/#(12|9|4|7)\b/);
  });

  it('marks a list row whose payable is missing instead of showing a zero balance', () => {
    const { text } = create([{ ...row, payableId: null, openAmount: null, openBaseAmount: null }]);
    expect(text('fi-psource-row-12')).toContain('Payable missing');
    expect(text('fi-psource-row-12')).toContain('—');
  });

  it('sends supplier, invoice, dates and open-only, and an active filter changes the empty text', () => {
    const { page, http, fixture, text } = create([]);
    expect(text('fi-psource-table')).toContain('No posted purchase payable sources yet');
    page.supplierId = ' 4 '; page.invoiceId = '9'; page.from = '2026-11-01'; page.to = '2026-11-30'; page.openOnly = true;
    page.search();
    const request = http.expectOne(isList);
    expect(request.request.params.get('supplierId')).toBe('4');
    expect(request.request.params.get('sourceId')).toBe('9');
    expect(request.request.params.get('openOnly')).toBe('true');
    expect(request.request.params.get('sort')).toBe('-businessDate');
    request.flush(list([])); fixture.detectChanges();
    expect(text('fi-psource-table')).toContain('No posted sources match');
  });

  it('refuses invalid supplier/invoice/date/key locally, and a failed read never claims the list is empty', () => {
    const { page, http, fixture, text } = create([]);
    page.supplierId = '0'; page.search(); fixture.detectChanges();
    expect(text('fi-psource-validation')).toContain('positive whole supplier');
    page.supplierId = ''; page.invoiceId = '1.5'; page.search(); fixture.detectChanges();
    expect(text('fi-psource-validation')).toContain('positive whole purchase invoice');
    page.invoiceId = ''; page.from = '2026-12-01'; page.to = '2026-11-01'; page.search(); fixture.detectChanges();
    expect(text('fi-psource-validation')).toContain('end date');
    page.lookupId = '9007199254740993'; page.lookup();
    http.expectNone(isList); http.expectNone(r => r.url.includes('/by-key/'));
    page.reset();
    http.expectOne(isList).flush({ errorCode: 'SERVER', traceId: 'trace-41' }, { status: 500, statusText: 'Error' });
    fixture.detectChanges();
    expect(text('fi-psource-error')).toContain('trace-41');
    expect(text('fi-psource-table')).toContain('read failed');
  });

  it('explains a source without payable and retries the same detail read', () => {
    const { page, http, fixture, text } = create();
    page.view(12);
    http.expectOne(`${API}/12`).flush({ errorCode: 'FI.PURCHASE_SOURCE.INCONSISTENT_STATE', traceId: 'trace-42' },
      { status: 500, statusText: 'Error' });
    fixture.detectChanges();
    expect(text('fi-psource-error')).toContain('no payable record');
    expect(text('fi-psource-detail')).toBe('');
    page.retry();
    http.expectOne(`${API}/12`).flush(detail()); fixture.detectChanges();
    expect(text('fi-psource-error')).toBe('');
    expect(text('fi-psource-detail-title')).toBe('Purchase invoice INV-0009');
  });

  it('discards a late detail after a company switch', () => {
    const { page, fixture, http, text } = create();
    page.view(12);
    const pending = http.expectOne(`${API}/12`);
    current.set(2); TestBed.tick();
    http.expectOne(isList).flush(list([]));
    pending.flush(detail()); fixture.detectChanges();
    expect(text('fi-psource-detail')).toBe('');
    current.set(1); TestBed.tick();
    http.expectOne(isList).flush(list([]));
  });

  it('has translations for every label and source error in all three languages', () => {
    for (const dict of [hantFi, hansFi]) {
      expect(Object.keys(dict.purchaseSource).sort()).toEqual(Object.keys(enFi.purchaseSource).sort());
    }
    for (const dict of [enErrors, hantErrors, hansErrors]) {
      expect(Object.keys(dict.FI.PURCHASE_SOURCE).sort()).toEqual(['INCONSISTENT_STATE', 'NOT_FOUND']);
    }
    expect(enLayout.menu.purchaseSources).toBeTruthy();
  });
});

describe('FI-PSRC-URL-001/002/003 shareable purchase trace', () => {
  const current = signal(1);
  let query: Record<string, string>;
  const navigate = vi.fn((_commands: unknown[], _extras: { queryParams: Record<string, unknown> }) => Promise.resolve(true));
  const isList = (r: HttpRequest<unknown>) => r.url === API && r.method === 'GET';
  const latestUrl = () => navigate.mock.calls.at(-1)?.[1]?.queryParams as Record<string, unknown>;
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

  it('restores submitted filters, paging, sort and FI detail, then closes the shareable detail', () => {
    query = { supplierId: '4', invoiceId: '9', from: '2026-11-01', to: '2026-11-30',
      openOnly: 'true', page: '2', pageSize: '50', sort: '-id', source: '12' };
    const fixture = TestBed.createComponent(PurchaseSourcePage); TestBed.tick();
    const http = TestBed.inject(HttpTestingController);
    const request = http.expectOne(isList);
    expect(request.request.params.get('supplierId')).toBe('4');
    expect(request.request.params.get('sourceId')).toBe('9');
    expect(request.request.params.get('openOnly')).toBe('true');
    expect(request.request.params.get('page')).toBe('2');
    expect(request.request.params.get('pageSize')).toBe('50');
    expect(request.request.params.get('sort')).toBe('-id');
    request.flush({ items: [row], totalCount: 60, page: 2, pageSize: 50 });
    http.expectOne(`${API}/12`).flush(JSON.parse(detail())); fixture.detectChanges();
    expect(latestUrl()).toMatchObject({ supplierId: '4', invoiceId: '9', openOnly: 'true', page: 2, source: 12 });
    fixture.componentInstance.closeDetail();
    expect(latestUrl()['source']).toBeNull();
  });

  it('discards invalid URL values and falls back from a page beyond the result', () => {
    query = { supplierId: '9007199254740993', invoiceId: '-1', from: '2026-02-30', to: '2026-03-01',
      openOnly: 'yes', page: '5', pageSize: '999', sort: 'supplierId', source: '0' };
    TestBed.createComponent(PurchaseSourcePage); TestBed.tick();
    const http = TestBed.inject(HttpTestingController);
    const first = http.expectOne(isList);
    expect(first.request.params.get('page')).toBe('5');
    expect(first.request.params.has('supplierId')).toBe(false);
    expect(first.request.params.has('sourceId')).toBe(false);
    first.flush({ items: [], totalCount: 2, page: 5, pageSize: 20 });
    const fallback = http.expectOne(isList);
    expect(fallback.request.params.get('page')).toBe('1');
    fallback.flush({ items: [row], totalCount: 2, page: 1, pageSize: 20 });
    expect(latestUrl()).toMatchObject({ supplierId: null, invoiceId: null, from: null,
      page: null, pageSize: null, sort: null, source: null });
  });

  it('pages with applied filters while edits remain unsent, then clears company state', () => {
    query = { supplierId: '4', page: '2', source: '12' };
    const fixture = TestBed.createComponent(PurchaseSourcePage); TestBed.tick();
    const http = TestBed.inject(HttpTestingController);
    http.expectOne(isList).flush({ items: [row], totalCount: 60, page: 2, pageSize: 20 });
    http.expectOne(`${API}/12`).flush(JSON.parse(detail()));
    const page = fixture.componentInstance;
    page.supplierId = '8';
    page.onQuery({ pageIndex: 1, pageSize: 20, sort: [], filter: [] });
    page.onQuery({ pageIndex: 3, pageSize: 20, sort: [], filter: [] });
    const next = http.expectOne(isList);
    expect(next.request.params.get('supplierId')).toBe('4');
    next.flush({ items: [row], totalCount: 60, page: 3, pageSize: 20 });
    current.set(2); TestBed.tick();
    const switched = http.expectOne(isList);
    expect(switched.request.params.has('supplierId')).toBe(false);
    expect(switched.request.params.get('page')).toBe('1');
    switched.flush({ items: [], totalCount: 0, page: 1, pageSize: 20 });
    expect(latestUrl()).toMatchObject({ supplierId: null, page: null, source: null });
  });

  it('writes the resolved FI ID after permanent-key lookup and leaves modified link clicks to the browser', () => {
    const fixture = TestBed.createComponent(PurchaseSourcePage); TestBed.tick();
    const http = TestBed.inject(HttpTestingController);
    http.expectOne(isList).flush(list([row])); fixture.detectChanges();
    const page = fixture.componentInstance;
    page.openKey(9);
    expect(latestUrl()['source']).toBeNull();
    http.expectOne(`${API}/by-key/PurchaseInvoice/9`).flush(JSON.parse(detail())); fixture.detectChanges();
    expect(latestUrl()['source']).toBe(12);
    const link = (fixture.nativeElement as HTMLElement).querySelector('[data-testid="fi-psource-view-12"]') as HTMLAnchorElement;
    expect(link.getAttribute('href')).toBe('?source=12');
    const modified = new MouseEvent('click', { button: 0, ctrlKey: true, cancelable: true });
    page.onSourceClick(modified, 12);
    expect(modified.defaultPrevented).toBe(false);
    http.expectNone(`${API}/12`);
    const plain = new MouseEvent('click', { button: 0, cancelable: true });
    page.onSourceClick(plain, 12);
    expect(plain.defaultPrevented).toBe(true);
    http.expectOne(`${API}/12`).flush(JSON.parse(detail()));
  });
});
