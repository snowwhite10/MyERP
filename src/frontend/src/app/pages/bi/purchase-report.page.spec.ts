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

import { PurchaseReportPage } from './purchase-report.page';
import { checkPurchaseExport, parsePurchaseReportPage, purchaseExportFileName } from './purchase-report.service';

const API = '/api/v1/bi/reports';
const TOTALS = '{"orderLineCount":1,"receiptLineCount":1,"returnLineCount":0,'
  + '"currencies":[{"currency":"TWD","orderedNet":12345678901234.5678,"orderedTax":500,"orderedGross":12345678901734.5678}]}';
const ORDER = '{"sourceType":"Order","documentId":11,"documentNo":"PO-001","businessDate":"2026-11-02","status":"Approved",'
  + '"lineId":101,"lineNo":1,"orderId":11,"orderLineId":101,"receiptLineId":null,"supplierId":9,"supplierCode":"S009",'
  + '"supplierName":"Kestrel Metals","currency":"TWD","materialId":5,"materialCode":"M005","materialName":"Bolt",'
  + '"quantity":10.5,"unitPrice":12.3456,"originalNet":12345678901234.5678,"originalTax":500,"originalGross":12345678901734.5678}';
const RECEIPT = '{"sourceType":"Receipt","documentId":21,"documentNo":null,"businessDate":"2026-11-03","status":"Posted",'
  + '"lineId":201,"lineNo":1,"orderId":11,"orderLineId":101,"receiptLineId":201,"supplierId":9,"supplierCode":null,'
  + '"supplierName":null,"currency":"TWD","materialId":5,"materialCode":"M005","materialName":"Bolt",'
  + '"quantity":4,"unitPrice":12.3456,"originalNet":null,"originalTax":null,"originalGross":null}';
const BY_SUPPLIER = '{"supplierId":9,"supplierCode":"S009","supplierName":"Kestrel Metals","currency":"TWD",'
  + '"orderLineCount":1,"receiptLineCount":1,"returnLineCount":0,"orderedNet":12345678901234.5678,"orderedTax":500,'
  + '"orderedGross":12345678901734.5678}';
const page = (opts: { items?: string[]; total?: number; page?: number; next?: string | null; set?: string | null; totals?: string } = {}) =>
  `{"from":"2026-11-01","through":"2026-11-30","generatedAt":"2026-12-11T02:10:00","totalCount":${opts.total ?? 2},`
  + `"page":${opts.page ?? 1},"pageSize":50,"totals":${opts.totals ?? TOTALS},"items":[${(opts.items ?? [ORDER, RECEIPT]).join(',')}],`
  + `"nextToken":${opts.next ? `"${opts.next}"` : 'null'},"sourceSetToken":${opts.set === null ? 'null' : `"${opts.set ?? 'SET1'}"`}}`;

describe('BI-PUR-UI purchase report page (WU-BI-002c7a)', () => {
  const select = vi.fn((): unknown => of([{ id: 9, code: 'S009', name: 'Kestrel Metals' }]));
  let granted: Set<string>;
  beforeEach(() => {
    select.mockClear();
    granted = new Set(['BI.PURCHASE_REPORT.VIEW', 'PUR.REPORT.VIEW', 'BI.PURCHASE_REPORT.EXPORT']);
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
    const fixture = TestBed.createComponent(PurchaseReportPage);
    fixture.detectChanges();
    const http = TestBed.inject(HttpTestingController);
    const element = fixture.nativeElement as HTMLElement;
    const text = (id: string) => element.querySelector(`[data-testid="${id}"]`)?.textContent?.trim() ?? null;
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

  it('BI-PUR-UI-001 fresh capture shows summary, translated rows, exact decimals, dash for receipt amounts and saved IDs', () => {
    const { view, http, text, dates, render, element } = open();
    expect(text('bi-pur-supplier')).toBe('All suppliers');
    expect(element.querySelector('[data-testid="bi-pur-table"]')?.textContent).toContain('Enter a date range');
    dates(); view.load();
    const req = one(http, 'purchase-detail');
    expect(query(req)).toBe('from=2026-11-01&through=2026-11-30&pageSize=50&page=1');
    req.flush(page()); render();
    expect(text('bi-pur-period')).toBe('2026-11-01 – 2026-11-30');
    expect(text('bi-pur-sources')).toBe('1 order, 1 receipt, 0 return lines');
    expect(text('bi-pur-total')).toBe('2');
    expect(text('bi-pur-currency-TWD')).toContain('12,345,678,901,234.5678');
    const order = text('bi-pur-row-Order-101')!;
    expect(order).toContain('Order'); expect(order).toContain('PO-001 / 1'); expect(order).toContain('Approved');
    expect(order).toContain('S009 · Kestrel Metals'); expect(order).toContain('12.3456'); expect(order).toContain('10.5');
    // The document number never breaks inside: its cell does not wrap and its column has a fixed width.
    const documentCell = [...element.querySelectorAll('[data-testid="bi-pur-row-Order-101"] td')].find(td => td.textContent?.includes('PO-001'));
    expect(documentCell?.classList).toContain('nowrap');
    const receipt = text('bi-pur-row-Receipt-201')!;
    expect(receipt).toContain('Receipt'); expect(receipt).toContain('Posted'); expect(receipt).toContain('#21 / 1');
    expect(receipt).toContain('#9'); expect(receipt).toContain('—');
    expect(text('bi-pur-page')).toBe('Page 1 of 1');
    expect((element.querySelector('[data-testid="bi-pur-next"]') as HTMLButtonElement).disabled).toBe(true);
  });

  it('BI-PUR-UI-002 invalid or missing dates show an inline reason and send nothing', () => {
    const { view, text, render } = open();
    view.load(); render();
    expect(text('bi-pur-input-error')).toBe('Enter a valid date range of 1 to 366 days.');
    view.from = '2026-01-01'; view.through = '2027-01-02'; view.load(); render();
    expect(text('bi-pur-input-error')).not.toBeNull();
    view.from = '2026-11-30'; view.through = '2026-11-01'; view.load(); render();
    expect(text('bi-pur-input-error')).not.toBeNull();
  });

  it('BI-PUR-UI-003 switching view reopens the same saved set with sourceSetToken, page 1', () => {
    const { view, http, text, dates, render } = open();
    view.switchView('purchase-by-supplier'); // no report yet: no request
    view.switchView('purchase-detail');
    dates(); view.load(); one(http, 'purchase-detail').flush(page());
    view.switchView('purchase-by-supplier');
    const req = one(http, 'purchase-by-supplier');
    expect(query(req)).toBe('from=2026-11-01&through=2026-11-30&pageSize=50&page=1&sourceSetToken=SET1');
    req.flush(page({ items: [BY_SUPPLIER], total: 1 })); render();
    expect(text('bi-pur-row-9-TWD')).toContain('S009 · Kestrel Metals');
    expect(text('bi-pur-total')).toBe('1');
    expect(text('bi-pur-currency-TWD')).toContain('12,345,678,901,734.5678');
  });

  it('BI-PUR-UI-004 next follows the view nextToken; previous rereads earlier pages of the same set', () => {
    const { view, http, text, dates, render } = open();
    dates(); view.load(); one(http, 'purchase-detail').flush(page({ total: 120, next: 'N2' })); render();
    expect(text('bi-pur-page')).toBe('Page 1 of 3');
    view.next();
    let req = one(http, 'purchase-detail');
    expect(query(req)).toBe('from=2026-11-01&through=2026-11-30&pageSize=50&page=2&continuationToken=N2');
    req.flush(page({ total: 120, page: 2, next: 'N3' }));
    view.next(); one(http, 'purchase-detail').flush(page({ total: 120, page: 3 })); render();
    expect(text('bi-pur-page')).toBe('Page 3 of 3');
    view.previous();
    req = one(http, 'purchase-detail');
    expect(query(req)).toContain('page=2&continuationToken=N2');
    req.flush(page({ total: 120, page: 2, next: 'N3' }));
    view.previous();
    req = one(http, 'purchase-detail');
    expect(query(req)).toContain('page=1&sourceSetToken=SET1');
    req.flush(page({ total: 120, next: 'N2' }));
  });

  it('BI-PUR-UI-005 export sends the viewed set and downloads only when rows = count + currency totals', async () => {
    const saved = downloads();
    const { view, http, text, dates, render } = open();
    dates(); view.load(); one(http, 'purchase-detail').flush(page());
    view.exportCsv();
    const req = one(http, 'purchase-detail/export');
    expect(query(req)).toBe('from=2026-11-01&through=2026-11-30&pageSize=50&page=1&sourceSetToken=SET1');
    req.flush(new Blob(['﻿h\nOrder\nReceipt\nTotal\n']), { headers: new HttpHeaders({ 'X-Export-Row-Count': '2' }) });
    await vi.waitFor(() => expect(saved).toEqual(['purchase-detail-20261101-20261130.csv']));
    render();
    expect(text('bi-pur-notice')).toContain('Exported 2 rows plus total rows for 1 currencies');
  });

  it('BI-PUR-UI-006 a short export file is rejected without download', async () => {
    const saved = downloads();
    const { view, http, text, dates, render } = open();
    dates(); view.load(); one(http, 'purchase-detail').flush(page());
    view.exportCsv();
    one(http, 'purchase-detail/export').flush(new Blob(['﻿h\nOrder\nReceipt\n']),
      { headers: new HttpHeaders({ 'X-Export-Row-Count': '2' }) });
    await vi.waitFor(() => { render(); expect(text('bi-pur-error')).toContain('incomplete'); });
    expect(saved).toEqual([]);
  });

  it('BI-PUR-UI-007 without the export grant the button is disabled with a visible reason', () => {
    granted.delete('BI.PURCHASE_REPORT.EXPORT');
    const { element, text } = open();
    expect((element.querySelector('[data-testid="bi-pur-export"]') as HTMLButtonElement).disabled).toBe(true);
    expect(text('bi-pur-export-reason')).toBe('Exporting requires the purchase report export permission.');
  });

  it('BI-PUR-UI-008 409 hides the old page and "Run again" captures a fresh set', () => {
    const { view, http, text, dates, render } = open();
    dates(); view.load(); one(http, 'purchase-detail').flush(page({ total: 120, next: 'N2' }));
    view.next();
    one(http, 'purchase-detail').flush({ errorCode: 'PUR.REPORT.MANIFEST_EXPIRED', traceId: 't-409' }, { status: 409, statusText: 'Conflict' });
    render();
    expect(text('bi-pur-error')).toBe('The saved report data set has expired. Run the report again to get a new one.');
    expect(text('bi-pur-summary')).toBeNull();
    view.rerun();
    expect(query(one(http, 'purchase-detail'))).toBe('from=2026-11-01&through=2026-11-30&pageSize=50&page=1');
  });

  it('BI-PUR-UI-009 400 on a token shows a stale message with rerun; 403 shows permission denied', () => {
    const { view, http, text, dates, render } = open();
    dates(); view.load(); one(http, 'purchase-detail').flush(page());
    view.switchView('purchase-by-product');
    one(http, 'purchase-by-product').flush({ errorCode: 'COMMON.REQUEST.VALIDATION_FAILED' }, { status: 400, statusText: 'Bad' });
    render();
    expect(text('bi-pur-error')).toContain('no longer match'); expect(text('bi-pur-rerun')).toBe('Run again');
    view.rerun();
    one(http, 'purchase-by-product').flush({ errorCode: 'COMMON.PERMISSION.DENIED' }, { status: 403, statusText: 'Forbidden' });
    render();
    expect(text('bi-pur-rerun')).toBeNull();
    expect(text('bi-pur-error')).not.toBeNull();
    view.load();
    one(http, 'purchase-by-product').flush({ traceId: 'trace-500' }, { status: 500, statusText: 'Server' });
    render();
    expect(text('bi-pur-error')).toContain('trace-500');
  });

  it('BI-PUR-UI-010 export 422 too large / inconsistent keep nothing downloaded', async () => {
    const saved = downloads();
    const { view, http, text, dates, render } = open();
    dates(); view.load(); one(http, 'purchase-detail').flush(page());
    view.exportCsv();
    one(http, 'purchase-detail/export').flush(new Blob([JSON.stringify({ errorCode: 'BI.REPORT.EXPORT_TOO_LARGE' })]),
      { status: 422, statusText: 'Unprocessable' });
    await vi.waitFor(() => { render(); expect(text('bi-pur-error')).toContain('more than 10,000 rows'); });
    expect(text('bi-pur-summary')).not.toBeNull();
    view.exportCsv();
    one(http, 'purchase-detail/export').flush(new Blob([JSON.stringify({ errorCode: 'BI.REPORT.SOURCE_INCONSISTENT' })]),
      { status: 422, statusText: 'Unprocessable' });
    await vi.waitFor(() => { render(); expect(text('bi-pur-error')).toContain('changed during export'); });
    expect(text('bi-pur-rerun')).toBe('Run again');
    expect(saved).toEqual([]);
  });

  it('BI-PUR-UI-011 supplier and material filters are sent; changing a filter clears the shown report', () => {
    const { view, http, text, dates, render } = open();
    view.pickSupplier();
    select.mockReturnValueOnce(of([{ id: 5, code: 'M005', name: 'Bolt' }]));
    view.pickMaterial(); render();
    expect(text('bi-pur-supplier')).toBe('S009 · Kestrel Metals');
    expect(text('bi-pur-material')).toBe('M005 · Bolt');
    dates(); view.load();
    const req = one(http, 'purchase-detail');
    expect(query(req)).toBe('from=2026-11-01&through=2026-11-30&supplierId=9&materialId=5&pageSize=50&page=1');
    req.flush(page()); render();
    expect(text('bi-pur-summary')).not.toBeNull();
    view.supplier.set(null); view.clear(); render();
    expect(text('bi-pur-summary')).toBeNull();
    expect(text('bi-pur-supplier')).toBe('All suppliers');
  });

  it('BI-PUR-UI-012 empty set states no rows and no order amounts', () => {
    const { view, http, text, dates, render, element } = open();
    dates(); view.load();
    one(http, 'purchase-detail').flush(page({ items: [], total: 0,
      totals: '{"orderLineCount":0,"receiptLineCount":0,"returnLineCount":0,"currencies":[]}' }));
    render();
    expect(text('bi-pur-empty')).toBe('No approved orders or posted receipts/returns match these filters.');
    expect(text('bi-pur-currency-none')).toBe('This data set has no order amounts.');
    expect((element.querySelector('[data-testid="bi-pur-export"]') as HTMLButtonElement).disabled).toBe(true);
    view.exportCsv();
  });

  it('BI-PUR-UI-013 Traditional and Simplified Chinese labels', () => {
    const { view, http, text, dates, render } = open('zh-Hant');
    dates(); view.load(); one(http, 'purchase-detail').flush(page()); render();
    expect(text('bi-pur-row-Receipt-201')).toContain('收貨');
    expect(text('bi-pur-row-Receipt-201')).toContain('已過帳');
    TestBed.inject(TranslateService).use('zh-Hans'); render();
    expect(text('bi-pur-view-purchase-by-product')).toBe('按物料汇总');
  });

  it('BI-PUR-UI-014 helpers: decimal text parsing, file name and export row check', async () => {
    const parsed = parsePurchaseReportPage(page());
    expect(parsed.totals.currencies[0].orderedNet).toBe('12345678901234.5678');
    expect((parsed.items[1] as { originalNet: string | null }).originalNet).toBeNull();
    expect(purchaseExportFileName('purchase-by-product', { from: '2026-01-01', through: '2026-12-31', supplierId: null, materialId: null }))
      .toBe('purchase-by-product-20260101-20261231.csv');
    const response = (body: string, count: string | null) => ({ headers: new HttpHeaders(count === null ? {} : { 'X-Export-Row-Count': count }),
      body: new Blob([body]) }) as never;
    expect((await checkPurchaseExport(response('h\na\nT1\nT2\n', '1'), 2, 'f.csv')).kind).toBe('saved');
    expect((await checkPurchaseExport(response('h\na\nT1\n', '1'), 2, 'f.csv')).kind).toBe('invalid');
    expect((await checkPurchaseExport(response('h\na\n', null), 0, 'f.csv')).kind).toBe('invalid');
    expect((await checkPurchaseExport(response('h\n"a\n', '0'), 0, 'f.csv')).kind).toBe('invalid');
  });
});
