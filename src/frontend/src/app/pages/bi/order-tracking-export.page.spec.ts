import { HttpHeaders, provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting, TestRequest } from '@angular/common/http/testing';
import { ANIMATION_MODULE_TYPE, Type } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { TranslateService } from '@ngx-translate/core';
import { provideNzIcons } from 'ng-zorro-antd/icon';
import { of } from 'rxjs';
import { provideTestTranslations } from '../../../testing/i18n-fixtures';
import { PermissionService } from '../../core/auth/permission.service';
import { APP_ICONS } from '../../core/icons';
import { ErpDialogService } from '../../shared/dialogs/dialog.service';

import { PurchaseOrderTrackingPage } from './purchase-order-tracking.page';
import { SalesOrderTrackingPage } from './sales-order-tracking.page';

/**
 * WU-BI-002c6d-T (REQ_F4117.1.5 / REQ_F4117.2.5, BR-BI-040, ADR-281): the frozen tracking CSV export of both order
 * tracking pages. The export reopens the first page's sourceSetToken with the applied filters, downloads only a file
 * whose real data rows equal X-Export-Row-Count and the shown full-set count, and every failure names its cause
 * without a success notice or a download (BI-TRACK-EXP-002／004／007／008, UI level).
 */
interface TrackingExportPage {
  from: string; through: string; report(): { totalCount: number; page: number } | null; firstPage: unknown;
  load(): void; next(): void; exportCsv(): void; rerun(): void; clear(): void; pickSupplier?(): void; pickCustomer?(): void;
}

interface Case {
  name: string; page: Type<unknown>; prefix: string; api: string; view: string; owner: string; exportGrant: string;
  file: string; row: (id: number) => string; pick: (view: TrackingExportPage) => void; filter: string; tooLarge: string;
}

const purchaseRow = (id: number) => `{"orderId":${id},"documentNo":"PO-${id}","businessDate":"2026-11-02","status":"Approved",`
  + '"supplierId":9,"supplierCode":"S009","supplierName":"Kestrel Metals","currency":"TWD",'
  + `"lineId":${id},"lineNo":1,"materialId":5,"materialCode":"M005","materialName":"Bolt","orderedQuantity":2,`
  + '"postedReceived":0,"postedReturned":0,"pendingReceipt":0,"openQuantity":2,"originalGross":20}';
const salesRow = (id: number) => `{"orderId":${id},"documentNo":"SO-${id}","businessDate":"2026-11-02","status":"Approved",`
  + '"customerId":9,"customerCode":"C009","customerName":"Harbor Retail","currency":"TWD",'
  + `"lineId":${id},"lineNo":1,"itemId":5,"itemCode":"M005","itemName":"Bolt","orderedQuantity":2,"postedDelivered":0,`
  + '"postedReturned":0,"pendingDelivery":0,"postedInvoiced":0,"openQuantity":2,"originalGross":20}';

const CASES: Case[] = [
  { name: 'purchase', page: PurchaseOrderTrackingPage, prefix: 'bi-pot', api: '/api/v1/bi/reports/purchase-order-tracking',
    view: 'BI.PURCHASE_REPORT.VIEW', owner: 'PUR.REPORT.VIEW', exportGrant: 'BI.PURCHASE_REPORT.EXPORT',
    file: 'purchase-order-tracking-20261101-20261130.csv', row: purchaseRow, pick: v => v.pickSupplier!(),
    filter: 'supplierId=9', tooLarge: 'supplier/material filter' },
  { name: 'sales', page: SalesOrderTrackingPage, prefix: 'bi-sot', api: '/api/v1/bi/reports/sales-order-tracking',
    view: 'BI.SALES_REPORT.VIEW', owner: 'SAL.REPORT.VIEW', exportGrant: 'BI.SALES_REPORT.EXPORT',
    file: 'sales-order-tracking-20261101-20261130.csv', row: salesRow, pick: v => v.pickCustomer!(),
    filter: 'customerId=9', tooLarge: 'customer/product filter' },
];

describe.each(CASES)('BI-TRACK-EXP $name order tracking export (WU-BI-002c6d-T)', c => {
  let granted: Set<string>;
  const select = vi.fn((): unknown => of([{ id: 9, code: 'X009', name: 'Picked' }]));

  beforeEach(() => {
    select.mockClear();
    granted = new Set([c.view, c.owner, c.exportGrant]);
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting(),
      ...provideTestTranslations('en'), provideNzIcons(APP_ICONS),
      { provide: ANIMATION_MODULE_TYPE, useValue: 'NoopAnimations' },
      { provide: ErpDialogService, useValue: { select } },
      { provide: PermissionService, useValue: { has: (code: string) => granted.has(code),
        hasAny: (codes: string[]) => codes.some(code => granted.has(code)) } }] });
  });
  afterEach(() => { TestBed.inject(HttpTestingController).verify(); vi.restoreAllMocks(); });

  const page = (o: { ids?: number[]; total?: number; page?: number; next?: string | null; set?: string | null } = {}) => {
    const ids = o.ids ?? [101, 102];
    const total = o.total ?? ids.length;
    const set = o.set === undefined ? 'SET1' : o.set;
    return `{"from":"2026-11-01","through":"2026-11-30","generatedAt":"2026-12-11T06:10:00","totalCount":${total},`
      + `"page":${o.page ?? 1},"pageSize":50,"totals":{"lineCount":${total},"openLineCount":${total},"cancelledLineCount":0},`
      + `"items":[${ids.map(c.row).join(',')}],"nextToken":${o.next ? `"${o.next}"` : 'null'},`
      + `"sourceSetToken":${set ? `"${set}"` : 'null'}}`;
  };

  function open(language: 'en' | 'zh-Hant' = 'en') {
    if (language !== 'en') TestBed.inject(TranslateService).use(language);
    const fixture = TestBed.createComponent(c.page);
    fixture.detectChanges();
    const http = TestBed.inject(HttpTestingController);
    const element = fixture.nativeElement as HTMLElement;
    const text = (id: string) => element.querySelector(`[data-testid="${c.prefix}-${id}"]`)?.textContent?.trim() ?? null;
    const button = () => element.querySelector(`[data-testid="${c.prefix}-export"]`) as HTMLButtonElement;
    const view = fixture.componentInstance as TrackingExportPage;
    const render = () => { fixture.detectChanges(); };
    const run = (body = page()) => {
      view.from = '2026-11-01'; view.through = '2026-11-30'; view.load();
      http.expectOne(r => r.url === c.api).flush(body); render();
    };
    return { view, http, text, button, render, run };
  }

  const exportReq = (http: HttpTestingController): TestRequest => http.expectOne(r => r.url === `${c.api}/export`);
  const query = (req: TestRequest) => req.request.params.keys().map(k => `${k}=${req.request.params.get(k)}`).join('&');
  const csv = (count: string | null) => ({
    headers: count === null ? new HttpHeaders() : new HttpHeaders({ 'X-Export-Row-Count': count }) });
  const problem = (body: object, status: number) =>
    [new Blob([JSON.stringify(body)]), { status, statusText: 'Error' }] as const;

  function downloads(): string[] {
    const names: string[] = [];
    vi.spyOn(URL, 'createObjectURL').mockReturnValue('blob:x');
    vi.spyOn(URL, 'revokeObjectURL').mockImplementation(() => undefined);
    vi.spyOn(HTMLAnchorElement.prototype, 'click').mockImplementation(function (this: HTMLAnchorElement) { names.push(this.download); });
    return names;
  }

  it('BI-TRACK-EXP-001/008 export reopens the viewed set with the applied filters and downloads when rows match', async () => {
    const saved = downloads();
    const { view, http, text, button, render, run } = open();
    c.pick(view);
    run();
    expect(button().disabled).toBe(false);
    expect(text('export-reason')).toBeNull();
    view.exportCsv(); render();
    expect(button().disabled).toBe(true);
    expect(text('export')).toBe('Exporting…');
    view.exportCsv(); // a second click while exporting sends nothing more
    const req = exportReq(http);
    expect(query(req)).toBe(`from=2026-11-01&through=2026-11-30&pageSize=50&page=1&sourceSetToken=SET1&${c.filter}`);
    expect(req.request.responseType).toBe('blob');
    // A quoted comma and a quoted line break stay inside one record.
    req.flush(new Blob(['\uFEFFh1,h2\r\n"a, b",1\r\n"line\r\nbreak",2\r\n']), csv('2'));
    await vi.waitFor(() => expect(saved).toEqual([c.file]));
    render();
    expect(text('exported')).toBe('Exported 2 order lines.');
    expect(text('error')).toBeNull();
    http.expectNone(r => r.url === c.api);
  });

  it('BI-TRACK-EXP-001 export from a later page still sends page 1\'s sourceSetToken', async () => {
    const saved = downloads();
    const { view, http, render, run } = open();
    run(page({ ids: [101], total: 51, next: 'N2' }));
    view.next();
    http.expectOne(r => r.url === c.api).flush(page({ ids: [151], total: 51, page: 2, set: null })); render();
    view.exportCsv();
    const req = exportReq(http);
    expect(req.request.params.get('sourceSetToken')).toBe('SET1');
    expect(req.request.params.get('page')).toBe('1');
    expect(req.request.params.has('continuationToken')).toBe(false);
    req.flush(new Blob(['\uFEFFh\n' + 'r\n'.repeat(51)]), csv('51'));
    await vi.waitFor(() => expect(saved).toEqual([c.file]));
  });

  it('BI-TRACK-EXP-002 an empty set or a set without a token cannot be exported and states why', () => {
    const { view, http, text, button, run } = open();
    run(page({ ids: [], total: 0 }));
    expect(button().disabled).toBe(true);
    expect(text('export-reason')).toBe('Run a report with rows before exporting.');
    view.exportCsv();
    http.expectNone(r => r.url === `${c.api}/export`);
    run(page({ set: null }));
    expect(button().disabled).toBe(true);
    expect(text('export-reason')).toBe('This report has no export token. Ask an administrator to check the report service.');
    view.exportCsv();
    http.expectNone(r => r.url === `${c.api}/export`);
  });

  it('BI-TRACK-EXP-004/008 a file whose rows differ from the header or the shown count is not downloaded', async () => {
    const saved = downloads();
    const { view, http, text, render, run } = open();
    run();
    const cases: [string, string | null][] = [
      ['\uFEFFh\r\nr1\r\n', '2'],             // short file
      ['\uFEFFh\r\nr1\r\nr2\r\nr3\r\n', '3'], // consistent file but not the shown 2 rows
      ['\uFEFFh\r\nr1\r\nr2\r\n', null],      // no row-count header
      ['\uFEFFh\r\n"open,1\r\nr2\r\n', '2'],  // unclosed quote
      ['\uFEFFh\r\n', '0'],                   // header only
    ];
    for (const [body, count] of cases) {
      view.exportCsv();
      exportReq(http).flush(new Blob([body]), csv(count));
      await vi.waitFor(() => { render(); expect(text('error')).toBe('The export was incomplete. Run the report again.'); });
      expect(text('exported')).toBeNull();
    }
    expect(saved).toEqual([]);
  });

  it('BI-TRACK-EXP-007 422 too large keeps the report and names the limit; inconsistent offers a rerun', async () => {
    const saved = downloads();
    const { view, http, text, render, run } = open();
    run();
    view.exportCsv();
    exportReq(http).flush(...problem({ errorCode: 'BI.REPORT.EXPORT_TOO_LARGE', traceId: 't-422' }, 422));
    await vi.waitFor(() => { render(); expect(text('error')).toContain('more than 10,000 rows'); });
    expect(text('error')).toContain(c.tooLarge);
    expect(text('error')).not.toContain('t-422'); // trace IDs are shown for 5xx only
    expect(text('lines')).toBe('2');
    expect(text('rerun')).toBeNull();
    view.exportCsv();
    exportReq(http).flush(...problem({ errorCode: 'BI.REPORT.SOURCE_INCONSISTENT' }, 422));
    await vi.waitFor(() => { render(); expect(text('error')).toContain('changed during export'); });
    expect(text('rerun')).toBe('Run again');
    expect(text('exported')).toBeNull();
    expect(saved).toEqual([]);
  });

  it('BI-TRACK-EXP-007 400 and 409 discard the shown set with a rerun; 403 is permission denied', async () => {
    const saved = downloads();
    const { view, http, text, button, render, run } = open();
    run();
    view.exportCsv();
    exportReq(http).flush(...problem({ errorCode: 'COMMON.REQUEST.VALIDATION_FAILED' }, 400));
    await vi.waitFor(() => { render(); expect(text('error')).toContain('no longer match'); });
    expect(view.report()).toBeNull();
    expect(button().disabled).toBe(true);
    expect(text('rerun')).toBe('Run again');
    view.rerun();
    http.expectOne(r => r.url === c.api).flush(page()); render();
    view.exportCsv();
    exportReq(http).flush(...problem({ errorCode: 'PUR.REPORT.MANIFEST_EXPIRED', traceId: 't-409' }, 409));
    await vi.waitFor(() => { render(); expect(text('error')).toContain('expired'); });
    expect(view.report()).toBeNull();
    run();
    view.exportCsv();
    exportReq(http).flush(...problem({ errorCode: 'COMMON.PERMISSION.DENIED' }, 403));
    await vi.waitFor(() => { render(); expect(text('error')).toContain('permission'); });
    expect(text('rerun')).toBeNull();
    expect(text('lines')).toBe('2');
    expect(saved).toEqual([]);
  });

  it('BI-TRACK-EXP-007 500 shows the trace ID and a network timeout names the connection', async () => {
    const saved = downloads();
    const { view, http, text, button, render, run } = open();
    run();
    view.exportCsv();
    exportReq(http).flush(...problem({ errorCode: 'COMMON.INTERNAL', traceId: 'trace-500' }, 500));
    await vi.waitFor(() => { render(); expect(text('error')).toContain('trace-500'); });
    expect(button().disabled).toBe(false);
    view.exportCsv();
    exportReq(http).error(new ProgressEvent('timeout'), { status: 0, statusText: 'Unknown Error' });
    await vi.waitFor(() => { render(); expect(text('error')).toBe('Unable to reach the server. Please check your network and try again.'); });
    expect(text('exported')).toBeNull();
    expect(saved).toEqual([]);
  });

  it('BI-TRACK-EXP-005 without the export grant the button is disabled with a reason and nothing is sent', () => {
    granted.delete(c.exportGrant);
    const { view, http, text, button, run } = open();
    run();
    expect(button().disabled).toBe(true);
    expect(text('export-reason')).toBe('Export permission is required.');
    view.exportCsv();
    http.expectNone(r => r.url === `${c.api}/export`);
  });

  it('BI-TRACK-EXP-007 a filter change during export cancels it and no late file is downloaded', () => {
    const saved = downloads();
    const { view, http, text, render, run } = open();
    run();
    view.exportCsv();
    const req = exportReq(http);
    view.clear(); render();
    expect(req.cancelled).toBe(true);
    expect(text('exported')).toBeNull();
    expect(text('export')).toBe('Export CSV');
    expect(saved).toEqual([]);
  });

  it('BI-TRACK-EXP-008 Traditional Chinese notice uses the same count', async () => {
    const saved = downloads();
    const { view, http, text, render, run } = open('zh-Hant');
    run();
    view.exportCsv();
    exportReq(http).flush(new Blob(['\uFEFF訂單號\r\nr1\r\nr2\r\n']), csv('2'));
    await vi.waitFor(() => expect(saved).toEqual([c.file]));
    render();
    expect(text('exported')).toContain('2');
    expect(text('exported')).not.toBe('Exported 2 order lines.');
  });
});
