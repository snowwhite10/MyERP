import { HttpHeaders, provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting, TestRequest } from '@angular/common/http/testing';
import { ANIMATION_MODULE_TYPE } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { TranslateService } from '@ngx-translate/core';
import { provideNzIcons } from 'ng-zorro-antd/icon';
import { of } from 'rxjs';
import { provideTestTranslations } from '../../../testing/i18n-fixtures';
import { PermissionService } from '../../core/auth/permission.service';
import { APP_ICONS } from '../../core/icons';
import { ErpDialogService } from '../../shared/dialogs/dialog.service';

import { SalesReportPage } from './sales-report.page';
import { checkSalesExport, parseSalesReportPage, salesExportFileName, salesTotalRowsPerCurrency } from './sales-report.service';

const API = '/api/v1/bi/reports';
const AMOUNTS = '"orderedNet":12345678901234.5678,"orderedTax":500,"orderedGross":12345678901734.5678,'
  + '"returnedNet":100,"returnedTax":5,"returnedGross":105,"invoicedNet":2000,"invoicedTax":100,"invoicedGross":2100';
const TOTALS = `{"orderLineCount":1,"deliveryLineCount":1,"returnLineCount":0,"invoiceLineCount":2,"currencies":[{"currency":"TWD",${AMOUNTS}}]}`;
const line = (type: string, id: number, no: string | null, money: string | null, customer = '"C007","customerName":"Aurora Retail"') =>
  `{"sourceType":"${type}","documentId":${id},"documentNo":${no ? `"${no}"` : 'null'},"businessDate":"2026-11-02",`
  + `"lineId":${id * 10},"lineNo":1,"orderId":11,"orderLineId":110,"deliveryLineId":null,"customerId":7,"customerCode":${customer},`
  + `"currency":"TWD","itemId":5,"itemCode":"P005","itemName":"Desk lamp","quantity":10.5,`
  + `"originalNet":${money ?? 'null'},"originalTax":${money ? '500' : 'null'},"originalGross":${money ? '12345678901734.5678' : 'null'}}`;
const ORDER = line('Order', 11, 'SO-001', '12345678901234.5678');
const DELIVERY = line('Delivery', 21, null, null, 'null,"customerName":null');
const BY_CLIENT = `{"customerId":7,"customerCode":"C007","customerName":"Aurora Retail","currency":"TWD","orderLineCount":1,`
  + `"deliveryLineCount":1,"returnLineCount":0,"invoiceLineCount":2,${AMOUNTS}}`;
const BY_PRODUCT = `{"itemId":5,"itemCode":"P005","itemName":"Desk lamp","currency":"TWD","orderLineCount":1,"deliveryLineCount":1,`
  + `"returnLineCount":0,"invoiceLineCount":2,"orderedQuantity":10.5,"deliveredQuantity":4,"returnedQuantity":0,"invoicedQuantity":4,${AMOUNTS}}`;
const page = (opts: { items?: string[]; total?: number; page?: number; next?: string | null; set?: string | null; totals?: string } = {}) =>
  `{"from":"2026-11-01","through":"2026-11-30","generatedAt":"2026-12-11T02:10:00","totalCount":${opts.total ?? 2},`
  + `"page":${opts.page ?? 1},"pageSize":50,"totals":${opts.totals ?? TOTALS},"items":[${(opts.items ?? [ORDER, DELIVERY]).join(',')}],`
  + `"nextToken":${opts.next ? `"${opts.next}"` : 'null'},"sourceSetToken":${opts.set === null ? 'null' : `"${opts.set ?? 'SET1'}"`}}`;

describe('BI-SD-UI sales report page (WU-BI-002c7b)', () => {
  const select = vi.fn((): unknown => of([{ id: 7, code: 'C007', name: 'Aurora Retail' }]));
  let granted: Set<string>;
  beforeEach(() => {
    select.mockClear();
    granted = new Set(['BI.SALES_REPORT.VIEW', 'SAL.REPORT.VIEW', 'BI.SALES_REPORT.EXPORT']);
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting(),
      ...provideTestTranslations('en'), provideNzIcons(APP_ICONS),
      { provide: ANIMATION_MODULE_TYPE, useValue: 'NoopAnimations' },
      { provide: ErpDialogService, useValue: { select } },
      { provide: PermissionService, useValue: { has: (code: string) => granted.has(code),
        hasAny: (codes: string[]) => codes.some(code => granted.has(code)) } }] });
  });
  afterEach(() => { TestBed.inject(HttpTestingController).verify(); vi.restoreAllMocks(); });

  function open(language: 'en' | 'zh-Hant' | 'zh-Hans' = 'en') {
    if (language !== 'en') TestBed.inject(TranslateService).use(language);
    const fixture = TestBed.createComponent(SalesReportPage);
    fixture.detectChanges();
    const http = TestBed.inject(HttpTestingController);
    const element = fixture.nativeElement as HTMLElement;
    const text = (id: string) => element.querySelector(`[data-testid="${id}"]`)?.textContent?.replace(/\s+/g, ' ').trim() ?? null;
    const view = fixture.componentInstance;
    const dates = () => { view.from = '2026-11-01'; view.through = '2026-11-30'; };
    const render = () => { fixture.detectChanges(); };
    return { view, http, element, text, dates, render };
  }
  const one = (http: HttpTestingController, path: string): TestRequest => http.expectOne(r => r.url === `${API}/${path}`);
  function downloads(): string[] {
    const names: string[] = [];
    vi.spyOn(URL, 'createObjectURL').mockReturnValue('blob:x');
    vi.spyOn(URL, 'revokeObjectURL').mockImplementation(() => undefined);
    vi.spyOn(HTMLAnchorElement.prototype, 'click').mockImplementation(function (this: HTMLAnchorElement) { names.push(this.download); });
    return names;
  }
  const query = (req: TestRequest) => req.request.params.keys().map(k => `${k}=${req.request.params.get(k)}`).join('&');

  it('BI-SD-UI-001 fresh capture shows summary, translated rows, exact decimals, dash for delivery amounts and saved IDs', () => {
    const { view, http, text, dates, render, element } = open();
    expect(text('bi-sal-customer')).toBe('All customers');
    expect(element.querySelector('[data-testid="bi-sal-table"]')?.textContent).toContain('Enter a date range');
    dates(); view.load();
    const req = one(http, 'sales-detail');
    expect(query(req)).toBe('from=2026-11-01&through=2026-11-30&pageSize=50&page=1');
    req.flush(page()); render();
    expect(text('bi-sal-period')).toBe('2026-11-01 – 2026-11-30');
    expect(text('bi-sal-sources')).toBe('1 order, 1 outbound, 0 return, 2 invoice lines');
    expect(text('bi-sal-total')).toBe('2');
    const twd = text('bi-sal-currency-TWD')!;
    expect(twd).toContain('Ordered'); expect(twd).toContain('12,345,678,901,234.5678');
    expect(twd).toContain('Returned'); expect(twd).toContain('105');
    expect(twd).toContain('Invoiced'); expect(twd).toContain('2,100');
    const order = text('bi-sal-row-Order-110')!;
    expect(order).toContain('Sales order'); expect(order).toContain('SO-001 / 1');
    expect(order).toContain('C007 · Aurora Retail'); expect(order).toContain('P005 · Desk lamp'); expect(order).toContain('10.5');
    // The document number never breaks inside: its cell does not wrap and its column has a fixed width.
    const documentCell = [...element.querySelectorAll('[data-testid="bi-sal-row-Order-110"] td')].find(td => td.textContent?.includes('SO-001'));
    expect(documentCell?.classList).toContain('nowrap');
    const delivery = text('bi-sal-row-Delivery-210')!;
    expect(delivery).toContain('Outbound'); expect(delivery).toContain('#21 / 1');
    expect(delivery).toContain('#7'); expect(delivery).toContain('—');
    expect(text('bi-sal-page')).toBe('Page 1 of 1');
    expect((element.querySelector('[data-testid="bi-sal-next"]') as HTMLButtonElement).disabled).toBe(true);
  });

  it('BI-SD-UI-002 invalid or missing dates show an inline reason and send nothing', () => {
    const { view, text, render } = open();
    view.load(); render();
    expect(text('bi-sal-input-error')).toBe('Enter a valid date range of 1 to 366 days.');
    view.from = '2026-01-01'; view.through = '2027-01-02'; view.load(); render();
    expect(text('bi-sal-input-error')).not.toBeNull();
    view.from = '2026-11-30'; view.through = '2026-11-01'; view.load(); render();
    expect(text('bi-sal-input-error')).not.toBeNull();
  });

  it('BI-SD-UI-003 switching view reopens the same saved set with sourceSetToken, page 1', () => {
    const { view, http, text, dates, render } = open();
    view.switchView('sales-by-client'); // no report yet: no request
    view.switchView('sales-detail');
    dates(); view.load(); one(http, 'sales-detail').flush(page());
    view.switchView('sales-by-client');
    let req = one(http, 'sales-by-client');
    expect(query(req)).toBe('from=2026-11-01&through=2026-11-30&pageSize=50&page=1&sourceSetToken=SET1');
    req.flush(page({ items: [BY_CLIENT], total: 1 })); render();
    const client = text('bi-sal-row-7-TWD')!;
    expect(client).toContain('C007 · Aurora Retail'); expect(client).toContain('12,345,678,901,734.5678'); expect(client).toContain('2,100');
    expect(text('bi-sal-total')).toBe('1');
    view.switchView('sales-by-product');
    req = one(http, 'sales-by-product');
    expect(query(req)).toContain('sourceSetToken=SET1');
    req.flush(page({ items: [BY_PRODUCT], total: 1 })); render();
    const product = text('bi-sal-row-5-TWD')!;
    expect(product).toContain('P005 · Desk lamp'); expect(product).toContain('10.5'); expect(product).toContain('105');
  });

  it('BI-SD-UI-004 next follows the view nextToken; previous rereads earlier pages of the same set', () => {
    const { view, http, text, dates, render } = open();
    dates(); view.load(); one(http, 'sales-detail').flush(page({ total: 120, next: 'N2' })); render();
    expect(text('bi-sal-page')).toBe('Page 1 of 3');
    view.next();
    let req = one(http, 'sales-detail');
    expect(query(req)).toBe('from=2026-11-01&through=2026-11-30&pageSize=50&page=2&continuationToken=N2');
    req.flush(page({ total: 120, page: 2, next: 'N3' }));
    view.next(); one(http, 'sales-detail').flush(page({ total: 120, page: 3 })); render();
    expect(text('bi-sal-page')).toBe('Page 3 of 3');
    view.previous();
    req = one(http, 'sales-detail');
    expect(query(req)).toContain('page=2&continuationToken=N2');
    req.flush(page({ total: 120, page: 2, next: 'N3' }));
    view.previous();
    req = one(http, 'sales-detail');
    expect(query(req)).toContain('page=1&sourceSetToken=SET1');
    req.flush(page({ total: 120, next: 'N2' }));
  });

  it('BI-SD-UI-005 detail export downloads only when rows = count + three total rows per currency', async () => {
    const saved = downloads();
    const { view, http, text, dates, render } = open();
    dates(); view.load(); one(http, 'sales-detail').flush(page());
    view.exportCsv();
    const req = one(http, 'sales-detail/export');
    expect(query(req)).toBe('from=2026-11-01&through=2026-11-30&pageSize=50&page=1&sourceSetToken=SET1');
    req.flush(new Blob(['﻿h\nOrder\nDelivery\nOrdered\nReturned\nInvoiced\n']), { headers: new HttpHeaders({ 'X-Export-Row-Count': '2' }) });
    await vi.waitFor(() => expect(saved).toEqual(['sales-detail-20261101-20261130.csv']));
    render();
    expect(text('bi-sal-notice')).toContain('Exported 2 rows plus 3 total rows for 1 currencies');
  });

  it('BI-SD-UI-006 a detail file with one total row per currency is rejected; summary needs exactly one', async () => {
    const saved = downloads();
    const { view, http, text, dates, render } = open();
    dates(); view.load(); one(http, 'sales-detail').flush(page());
    view.exportCsv();
    one(http, 'sales-detail/export').flush(new Blob(['﻿h\nOrder\nDelivery\nTotal\n']),
      { headers: new HttpHeaders({ 'X-Export-Row-Count': '2' }) });
    await vi.waitFor(() => { render(); expect(text('bi-sal-error')).toContain('incomplete'); });
    expect(saved).toEqual([]);
    view.switchView('sales-by-client');
    one(http, 'sales-by-client').flush(page({ items: [BY_CLIENT], total: 1 }));
    view.exportCsv();
    one(http, 'sales-by-client/export').flush(new Blob(['﻿h\nC007\nTotal\n']), { headers: new HttpHeaders({ 'X-Export-Row-Count': '1' }) });
    await vi.waitFor(() => expect(saved).toEqual(['sales-by-client-20261101-20261130.csv']));
    render();
    expect(text('bi-sal-notice')).toContain('Exported 1 rows plus 1 total rows for 1 currencies');
  });

  it('BI-SD-UI-007 without the export grant the button is disabled with a visible reason', () => {
    granted.delete('BI.SALES_REPORT.EXPORT');
    const { element, text } = open();
    expect((element.querySelector('[data-testid="bi-sal-export"]') as HTMLButtonElement).disabled).toBe(true);
    expect(text('bi-sal-export-reason')).toBe('Exporting requires the sales report export permission.');
  });

  it('BI-SD-UI-008 409 hides the old page and "Run again" captures a fresh set', () => {
    const { view, http, text, dates, render } = open();
    dates(); view.load(); one(http, 'sales-detail').flush(page({ total: 120, next: 'N2' }));
    view.next();
    one(http, 'sales-detail').flush({ errorCode: 'SAL.REPORT.MANIFEST_EXPIRED', traceId: 't-409' }, { status: 409, statusText: 'Conflict' });
    render();
    expect(text('bi-sal-error')).toBe('The saved report data set has expired. Run the report again to get a new one.');
    expect(text('bi-sal-summary')).toBeNull();
    view.rerun();
    expect(query(one(http, 'sales-detail'))).toBe('from=2026-11-01&through=2026-11-30&pageSize=50&page=1');
  });

  it('BI-SD-UI-009 400 on a token shows a stale message with rerun; 403 permission denied; 500 trace', () => {
    const { view, http, text, dates, render } = open();
    dates(); view.load(); one(http, 'sales-detail').flush(page());
    view.switchView('sales-by-product');
    one(http, 'sales-by-product').flush({ errorCode: 'COMMON.REQUEST.VALIDATION_FAILED' }, { status: 400, statusText: 'Bad' });
    render();
    expect(text('bi-sal-error')).toContain('no longer match'); expect(text('bi-sal-rerun')).toBe('Run again');
    expect(text('bi-sal-summary')).toBeNull();
    view.rerun();
    one(http, 'sales-by-product').flush({ errorCode: 'COMMON.PERMISSION.DENIED' }, { status: 403, statusText: 'Forbidden' });
    render();
    expect(text('bi-sal-rerun')).toBeNull();
    expect(text('bi-sal-error')).not.toBeNull();
    view.load();
    one(http, 'sales-by-product').flush({ traceId: 'trace-500' }, { status: 500, statusText: 'Server' });
    render();
    expect(text('bi-sal-error')).toContain('trace-500');
  });

  it('BI-SD-UI-010 export 422 too large / inconsistent keep nothing downloaded', async () => {
    const saved = downloads();
    const { view, http, text, dates, render } = open();
    dates(); view.load(); one(http, 'sales-detail').flush(page());
    view.exportCsv();
    one(http, 'sales-detail/export').flush(new Blob([JSON.stringify({ errorCode: 'BI.REPORT.EXPORT_TOO_LARGE' })]),
      { status: 422, statusText: 'Unprocessable' });
    await vi.waitFor(() => { render(); expect(text('bi-sal-error')).toContain('more than 10,000 rows'); });
    expect(text('bi-sal-summary')).not.toBeNull();
    view.exportCsv();
    one(http, 'sales-detail/export').flush(new Blob([JSON.stringify({ errorCode: 'BI.REPORT.SOURCE_INCONSISTENT' })]),
      { status: 422, statusText: 'Unprocessable' });
    await vi.waitFor(() => { render(); expect(text('bi-sal-error')).toContain('changed during export'); });
    expect(text('bi-sal-rerun')).toBe('Run again');
    expect(saved).toEqual([]);
  });

  it('BI-SD-UI-011 customer and item filters are sent; changing a filter clears the shown report', () => {
    const { view, http, text, dates, render } = open();
    view.pickCustomer();
    select.mockReturnValueOnce(of([{ id: 5, code: 'P005', name: 'Desk lamp' }]));
    view.pickItem(); render();
    expect(text('bi-sal-customer')).toBe('C007 · Aurora Retail');
    expect(text('bi-sal-item')).toBe('P005 · Desk lamp');
    dates(); view.load();
    const req = one(http, 'sales-detail');
    expect(query(req)).toBe('from=2026-11-01&through=2026-11-30&customerId=7&itemId=5&pageSize=50&page=1');
    req.flush(page()); render();
    expect(text('bi-sal-summary')).not.toBeNull();
    view.customer.set(null); view.clear(); render();
    expect(text('bi-sal-summary')).toBeNull();
    expect(text('bi-sal-customer')).toBe('All customers');
  });

  it('BI-SD-UI-012 empty set states no rows and no amounts; export disabled', () => {
    const { view, http, text, dates, render, element } = open();
    dates(); view.load();
    one(http, 'sales-detail').flush(page({ items: [], total: 0,
      totals: '{"orderLineCount":0,"deliveryLineCount":0,"returnLineCount":0,"invoiceLineCount":0,"currencies":[]}' }));
    render();
    expect(text('bi-sal-empty')).toBe('No approved orders or posted outbound, return or invoice lines match these filters.');
    expect(text('bi-sal-currency-none')).toBe('This data set has no amounts.');
    expect((element.querySelector('[data-testid="bi-sal-export"]') as HTMLButtonElement).disabled).toBe(true);
    view.exportCsv();
  });

  it('BI-SD-UI-013 Traditional and Simplified Chinese labels; unknown source type shown as sent', () => {
    const { view, http, text, dates, render } = open('zh-Hant');
    dates(); view.load(); one(http, 'sales-detail').flush(page({ items: [DELIVERY, line('Adjust', 31, 'X-1', null)], total: 2 })); render();
    expect(text('bi-sal-row-Delivery-210')).toContain('銷售出庫');
    expect(text('bi-sal-row-Adjust-310')).toContain('Adjust');
    TestBed.inject(TranslateService).use('zh-Hans'); render();
    expect(text('bi-sal-view-sales-by-client')).toBe('按客户汇总');
  });

  it('BI-SD-UI-014 helpers: decimal text parsing, file name, total rows per view and export row check', async () => {
    const parsed = parseSalesReportPage(page());
    expect(parsed.totals.currencies[0].orderedNet).toBe('12345678901234.5678');
    expect(parsed.totals.currencies[0].invoicedGross).toBe('2100');
    expect((parsed.items[1] as { originalNet: string | null }).originalNet).toBeNull();
    expect(salesExportFileName('sales-by-product', { from: '2026-01-01', through: '2026-12-31', customerId: null, itemId: null }))
      .toBe('sales-by-product-20260101-20261231.csv');
    expect(salesTotalRowsPerCurrency('sales-detail')).toBe(3);
    expect(salesTotalRowsPerCurrency('sales-by-product')).toBe(1);
    expect(salesTotalRowsPerCurrency('sales-by-client')).toBe(1);
    const response = (body: string, count: string | null) => ({ headers: new HttpHeaders(count === null ? {} : { 'X-Export-Row-Count': count }),
      body: new Blob([body]) }) as never;
    expect((await checkSalesExport(response('h\na\nT1\nT2\n', '1'), 2, 'f.csv')).kind).toBe('saved');
    expect((await checkSalesExport(response('h\na\nT1\n', '1'), 2, 'f.csv')).kind).toBe('invalid');
    expect((await checkSalesExport(response('h\na\n', null), 0, 'f.csv')).kind).toBe('invalid');
    expect((await checkSalesExport(response('h\n"a\n', '0'), 0, 'f.csv')).kind).toBe('invalid');
  });
});
