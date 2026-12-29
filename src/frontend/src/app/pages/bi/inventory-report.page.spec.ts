import { HttpHeaders, provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting, TestRequest } from '@angular/common/http/testing';
import { ANIMATION_MODULE_TYPE } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { TranslateService } from '@ngx-translate/core';
import { provideNzIcons } from 'ng-zorro-antd/icon';
import { of, throwError } from 'rxjs';
import { provideTestTranslations } from '../../../testing/i18n-fixtures';
import { PermissionService } from '../../core/auth/permission.service';
import { APP_ICONS } from '../../core/icons';
import { InventorySelectionOptionsService } from '../../modules/inv/selection-options.service';
import { ErpDialogService } from '../../shared/dialogs/dialog.service';

import { InventoryReportPage } from './inventory-report.page';
import { checkInventoryExport, inventoryExportFileName, parseInventoryReportPage } from './inventory-report.service';

const API = '/api/v1/bi/reports';
const TOTALS = '{"sourceRowCount":4,"openingRowCount":1,"movementCount":3,"inboundCount":2,"outboundCount":1,"balanceRowCount":2,"negativeClosingCount":1}';
const BALANCE_A = '{"itemId":5,"warehouseId":2,"locationId":9,"openingQuantity":12345678901234.123456,"inboundQuantity":3,'
  + '"outboundQuantity":0.5,"closingQuantity":12345678901236.623456,"negativeClosing":false}';
const BALANCE_NEG = '{"itemId":6,"warehouseId":3,"locationId":null,"openingQuantity":0,"inboundQuantity":0,'
  + '"outboundQuantity":2,"closingQuantity":-2,"negativeClosing":true}';
const move = (id: number, type: string, direction: string, item = 5, warehouse = 2, location: number | null = 9, documentNo?: string) =>
  `{"movementId":${id},"sourceType":"${type}","sourceId":${id * 10},"sourceLineNo":1,"direction":"${direction}","itemId":${item},`
  + `"warehouseId":${warehouse},"locationId":${location ?? 'null'},"quantity":2.5,"businessDate":"2026-11-02","postedAt":"2026-11-02T09:15:30"`
  + `${documentNo ? `,"documentNo":"${documentNo}"` : ''}}`;
const SUMMARY = '{"itemId":5,"warehouseId":2,"locationId":9,"direction":"In","movementCount":2,"quantity":3}';
const page = (opts: { items?: string[]; total?: number; page?: number; next?: string | null; set?: string | null; totals?: string } = {}) =>
  `{"from":"2026-11-01","through":"2026-11-30","queriedAt":"2026-12-11T06:00:00+08:00","expiresAt":"2026-12-11T06:10:00+08:00",`
  + `"totalCount":${opts.total ?? 2},"page":${opts.page ?? 1},"pageSize":50,"totals":${opts.totals ?? TOTALS},`
  + `"items":[${(opts.items ?? [BALANCE_A, BALANCE_NEG]).join(',')}],"nextToken":${opts.next ? `"${opts.next}"` : 'null'},`
  + `"sourceSetToken":${opts.set === null ? 'null' : `"${opts.set ?? 'SET1'}"`}}`;
const paged = (items: { id: number; code: string; name: string }[]) => of({ items, totalCount: items.length, page: 1, pageSize: 200 });

describe('BI-INV-UI inventory report page (WU-BI-002c7c)', () => {
  const select = vi.fn((): unknown => of([{ id: 5, code: 'M005', name: 'Steel bolt' }]));
  let granted: Set<string>;
  let options: { items: ReturnType<typeof vi.fn>; warehouses: ReturnType<typeof vi.fn>; locations: ReturnType<typeof vi.fn> };
  beforeEach(() => {
    select.mockClear();
    granted = new Set(['BI.INVENTORY_REPORT.VIEW', 'INV.REPORT.VIEW', 'BI.INVENTORY_REPORT.EXPORT']);
    options = {
      items: vi.fn(() => paged([{ id: 5, code: 'M005', name: 'Steel bolt' }])),
      warehouses: vi.fn(() => paged([{ id: 2, code: 'W02', name: 'Main' }])),
      locations: vi.fn((warehouseId: number) => paged(warehouseId === 2 ? [{ id: 9, code: 'A-01', name: 'Rack A' }] : [])),
    };
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting(),
      ...provideTestTranslations('en'), provideNzIcons(APP_ICONS),
      { provide: ANIMATION_MODULE_TYPE, useValue: 'NoopAnimations' },
      { provide: ErpDialogService, useValue: { select } },
      { provide: InventorySelectionOptionsService, useValue: options },
      { provide: PermissionService, useValue: { has: (code: string) => granted.has(code),
        hasAny: (codes: string[]) => codes.some(code => granted.has(code)) } }] });
  });
  afterEach(() => { TestBed.inject(HttpTestingController).verify(); vi.restoreAllMocks(); });

  function open(language: 'en' | 'zh-Hant' | 'zh-Hans' = 'en') {
    if (language !== 'en') TestBed.inject(TranslateService).use(language);
    const fixture = TestBed.createComponent(InventoryReportPage);
    fixture.detectChanges();
    const http = TestBed.inject(HttpTestingController);
    const element = fixture.nativeElement as HTMLElement;
    const text = (id: string) => element.querySelector(`[data-testid="${id}"]`)?.textContent?.replace(/\s+/g, ' ').trim() ?? null;
    const button = (id: string) => element.querySelector(`[data-testid="${id}"]`) as HTMLButtonElement;
    const view = fixture.componentInstance;
    const dates = () => { view.from = '2026-11-01'; view.through = '2026-11-30'; };
    const render = () => { fixture.detectChanges(); };
    return { view, http, element, text, button, dates, render };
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

  it('BI-INV-UI-001 fresh capture shows balance summary, MD names, exact base-unit quantities and a flagged negative closing', () => {
    const { view, http, text, dates, render, element, button } = open();
    expect(text('bi-inv-item')).toBe('All items');
    expect(element.querySelector('[data-testid="bi-inv-table"]')?.textContent).toContain('Enter a date range');
    dates(); view.load();
    const req = one(http, 'inventory-balance');
    expect(query(req)).toBe('from=2026-11-01&through=2026-11-30&pageSize=50&page=1');
    req.flush(page()); render();
    expect(text('bi-inv-period')).toBe('2026-11-01 – 2026-11-30');
    expect(text('bi-inv-queried')).toBe('2026-12-11 06:00:00');
    expect(text('bi-inv-sources')).toBe('1 opening balances, 3 movements (2 in, 1 out)');
    expect(text('bi-inv-keys')).toBe('2 keys, 1 with a negative closing');
    expect(text('bi-inv-total')).toBe('2');
    const a = text('bi-inv-row-5-2-9')!;
    expect(a).toContain('M005 · Steel bolt'); expect(a).toContain('W02 · Main'); expect(a).toContain('A-01 · Rack A');
    expect(a).toContain('12,345,678,901,234.123456'); expect(a).toContain('12,345,678,901,236.623456');
    expect(a).not.toContain('Negative');
    const neg = element.querySelector('[data-testid="bi-inv-row-6-3-0"]')!;
    expect(neg.classList).toContain('negative');
    expect(neg.textContent).toContain('#6'); expect(neg.textContent).toContain('#3'); expect(neg.textContent).toContain('—');
    expect(neg.textContent).toContain('-2'); expect(neg.textContent).toContain('Negative');
    expect(options.locations).toHaveBeenCalledTimes(1); // only warehouse 2 has a location row
    expect(text('bi-inv-page')).toBe('Page 1 of 1');
    expect(button('bi-inv-next').disabled).toBe(true);
    expect(text('bi-inv-names-unavailable')).toBeNull();
  });

  it('BI-INV-UI-002 invalid or missing dates show an inline reason and send nothing', () => {
    const { view, text, render } = open();
    view.load(); render();
    expect(text('bi-inv-input-error')).toBe('Enter a valid date range of 1 to 366 days.');
    view.from = '2026-01-01'; view.through = '2027-01-02'; view.load(); render();
    expect(text('bi-inv-input-error')).not.toBeNull();
    view.from = '2026-11-30'; view.through = '2026-11-01'; view.load(); render();
    expect(text('bi-inv-input-error')).not.toBeNull();
  });

  it('BI-INV-UI-003 switching view reopens the same saved set; detail and summary translate source and direction', () => {
    const { view, http, text, dates, render } = open();
    view.switchView('inventory-flow-detail'); // no report yet: no request
    view.switchView('inventory-balance');
    dates(); view.load(); one(http, 'inventory-balance').flush(page());
    view.switchView('inventory-flow-detail');
    let req = one(http, 'inventory-flow-detail');
    expect(query(req)).toBe('from=2026-11-01&through=2026-11-30&pageSize=50&page=1&sourceSetToken=SET1');
    req.flush(page({ items: [move(1, 'TRANSFER', 'Out', 5, 2, 9, 'TR2026110001'), move(2, 'TRANSFER', 'In', 5, 7, null)], total: 2 })); render();
    const out = text('bi-inv-row-1')!;
    expect(out).toContain('2026-11-02'); expect(out).toContain('2026-11-02 09:15'); expect(out).toContain('Stock transfer');
    expect(out).toContain('Out'); expect(out).toContain('2.5');
    // The document is the owning module's number with the line; never the internal source ID.
    expect(text('bi-inv-document-1')).toBe('TR2026110001 / 1');
    expect(text('bi-inv-document-2')).toBe('—');
    expect(out).not.toContain('#10');
    expect(text('bi-inv-row-2')).toContain('In');
    expect(text('bi-inv-row-2')).toContain('#7');
    view.switchView('inventory-flow-summary');
    req = one(http, 'inventory-flow-summary');
    expect(query(req)).toContain('sourceSetToken=SET1');
    req.flush(page({ items: [SUMMARY], total: 1 })); render();
    const s = text('bi-inv-row-5-2-9-In')!;
    expect(s).toContain('M005 · Steel bolt'); expect(s).toContain('In'); expect(s).toContain('2'); expect(s).toContain('3');
    expect(options.items).toHaveBeenCalledTimes(1); // names load once per company
  });

  it('BI-INV-UI-004 next follows the view nextToken; previous rereads earlier pages of the same set', () => {
    const { view, http, text, dates, render } = open();
    dates(); view.load(); one(http, 'inventory-balance').flush(page({ total: 120, next: 'N2' })); render();
    expect(text('bi-inv-page')).toBe('Page 1 of 3');
    view.next();
    let req = one(http, 'inventory-balance');
    expect(query(req)).toBe('from=2026-11-01&through=2026-11-30&pageSize=50&page=2&continuationToken=N2');
    req.flush(page({ total: 120, page: 2, next: 'N3' }));
    view.next(); one(http, 'inventory-balance').flush(page({ total: 120, page: 3 })); render();
    expect(text('bi-inv-page')).toBe('Page 3 of 3');
    view.previous();
    req = one(http, 'inventory-balance');
    expect(query(req)).toContain('page=2&continuationToken=N2');
    req.flush(page({ total: 120, page: 2, next: 'N3' }));
    view.previous();
    req = one(http, 'inventory-balance');
    expect(query(req)).toContain('page=1&sourceSetToken=SET1');
    req.flush(page({ total: 120, next: 'N2' }));
  });

  it('BI-INV-UI-005 export downloads only when data rows = X-Export-Row-Count (no total row)', async () => {
    const saved = downloads();
    const { view, http, text, dates, render } = open();
    dates(); view.load(); one(http, 'inventory-balance').flush(page());
    view.exportCsv();
    const req = one(http, 'inventory-balance/export');
    expect(query(req)).toBe('from=2026-11-01&through=2026-11-30&pageSize=50&page=1&sourceSetToken=SET1');
    req.flush(new Blob(['﻿h\n5,2,9\n6,3,\n']), { headers: new HttpHeaders({ 'X-Export-Row-Count': '2' }) });
    await vi.waitFor(() => expect(saved).toEqual(['inventory-balance-20261101-20261130.csv']));
    render();
    expect(text('bi-inv-notice')).toContain('Exported 2 rows');
  });

  it('BI-INV-UI-006 an export with an extra (total) row or a missing count is rejected; nothing is downloaded', async () => {
    const saved = downloads();
    const { view, http, text, dates, render } = open();
    dates(); view.load(); one(http, 'inventory-balance').flush(page());
    view.exportCsv();
    one(http, 'inventory-balance/export').flush(new Blob(['﻿h\n5,2,9\n6,3,\nTotal\n']),
      { headers: new HttpHeaders({ 'X-Export-Row-Count': '2' }) });
    await vi.waitFor(() => { render(); expect(text('bi-inv-error')).toContain('incomplete'); });
    view.exportCsv();
    one(http, 'inventory-balance/export').flush(new Blob(['﻿h\n5,2,9\n']));
    await vi.waitFor(() => { render(); expect(text('bi-inv-error')).toContain('incomplete'); });
    expect(saved).toEqual([]);
  });

  it('BI-INV-UI-007 without the export grant the button is disabled with a visible reason', () => {
    granted.delete('BI.INVENTORY_REPORT.EXPORT');
    const { text, button } = open();
    expect(button('bi-inv-export').disabled).toBe(true);
    expect(text('bi-inv-export-reason')).toBe('Exporting requires the inventory report export permission.');
  });

  it('BI-INV-UI-008 409 hides the old page and "Run again" captures a fresh set', () => {
    const { view, http, text, dates, render } = open();
    dates(); view.load(); one(http, 'inventory-balance').flush(page({ total: 120, next: 'N2' }));
    view.next();
    one(http, 'inventory-balance').flush({ errorCode: 'INV.REPORT.MANIFEST_EXPIRED', traceId: 't-409' }, { status: 409, statusText: 'Conflict' });
    render();
    expect(text('bi-inv-error')).toContain('The saved report data set has expired. Run the report again to get a new one.');
    expect(text('bi-inv-summary')).toBeNull();
    view.rerun();
    expect(query(one(http, 'inventory-balance'))).toBe('from=2026-11-01&through=2026-11-30&pageSize=50&page=1');
  });

  it('BI-INV-UI-009 400 stale token with rerun; 403 denied without rerun; 500 shows trace; 422 source limit named', () => {
    const { view, http, text, dates, render } = open();
    dates(); view.load(); one(http, 'inventory-balance').flush(page());
    view.switchView('inventory-flow-summary');
    one(http, 'inventory-flow-summary').flush({ errorCode: 'COMMON.REQUEST.VALIDATION_FAILED' }, { status: 400, statusText: 'Bad' });
    render();
    expect(text('bi-inv-error')).toContain('no longer match'); expect(text('bi-inv-rerun')).toBe('Run again');
    expect(text('bi-inv-summary')).toBeNull();
    view.rerun();
    one(http, 'inventory-flow-summary').flush({ errorCode: 'COMMON.PERMISSION.DENIED' }, { status: 403, statusText: 'Forbidden' });
    render();
    expect(text('bi-inv-rerun')).toBeNull(); expect(text('bi-inv-error')).not.toBeNull();
    view.load();
    one(http, 'inventory-flow-summary').flush({ traceId: 'trace-500' }, { status: 500, statusText: 'Server' });
    render();
    expect(text('bi-inv-error')).toContain('trace-500');
    view.load();
    one(http, 'inventory-flow-summary').flush({ errorCode: 'INV.REPORT.SOURCE_LIMIT', traceId: 't-422' }, { status: 422, statusText: 'Unprocessable' });
    render();
    expect(text('bi-inv-error')).toContain('More than 100,000 stock rows');
    expect(text('bi-inv-rerun')).toBeNull();
    view.load();
    one(http, 'inventory-flow-summary').flush({ errorCode: 'INV.REPORT.SOURCE_INCOMPLETE' }, { status: 422, statusText: 'Unprocessable' });
    render();
    expect(text('bi-inv-error')).toContain('Inventory source data is incomplete');
  });

  it('BI-INV-UI-010 export 422 too large / inconsistent keep nothing downloaded and keep the viewed page', async () => {
    const saved = downloads();
    const { view, http, text, dates, render } = open();
    dates(); view.load(); one(http, 'inventory-balance').flush(page());
    view.exportCsv();
    one(http, 'inventory-balance/export').flush(new Blob([JSON.stringify({ errorCode: 'BI.REPORT.EXPORT_TOO_LARGE' })]),
      { status: 422, statusText: 'Unprocessable' });
    await vi.waitFor(() => { render(); expect(text('bi-inv-error')).toContain('more than 10,000 rows'); });
    expect(text('bi-inv-summary')).not.toBeNull();
    view.exportCsv();
    one(http, 'inventory-balance/export').flush(new Blob([JSON.stringify({ errorCode: 'BI.REPORT.SOURCE_INCONSISTENT' })]),
      { status: 422, statusText: 'Unprocessable' });
    await vi.waitFor(() => { render(); expect(text('bi-inv-error')).toContain('changed during export'); });
    expect(text('bi-inv-rerun')).toBe('Run again');
    expect(saved).toEqual([]);
  });

  it('BI-INV-UI-011 item, warehouse and location filters are sent; location needs a warehouse; changing a filter clears the report', () => {
    const { view, http, text, button, dates, render } = open();
    expect(button('bi-inv-location-pick').disabled).toBe(true);
    expect(text('bi-inv-location-hint')).toBe('Choose a warehouse first.');
    view.pick('location');
    expect(select).not.toHaveBeenCalled();
    view.pick('item');
    select.mockReturnValueOnce(of([{ id: 2, code: 'W02', name: 'Main' }]));
    view.pick('warehouse');
    select.mockReturnValueOnce(of([{ id: 9, code: 'A-01', name: 'Rack A' }]));
    view.pick('location'); render();
    expect(text('bi-inv-item')).toBe('M005 · Steel bolt');
    expect(text('bi-inv-warehouse')).toBe('W02 · Main');
    expect(text('bi-inv-location')).toBe('A-01 · Rack A');
    expect(text('bi-inv-location-hint')).toBeNull();
    dates(); view.load();
    const req = one(http, 'inventory-balance');
    expect(query(req)).toBe('from=2026-11-01&through=2026-11-30&itemId=5&warehouseId=2&locationId=9&pageSize=50&page=1');
    req.flush(page()); render();
    expect(text('bi-inv-summary')).not.toBeNull();
    view.unpick('warehouse'); render();
    expect(text('bi-inv-summary')).toBeNull();
    expect(text('bi-inv-warehouse')).toBe('All warehouses');
    expect(text('bi-inv-location')).toBe('All locations');
  });

  it('BI-INV-UI-012 empty set states the reason per view; export disabled', () => {
    const { view, http, text, button, dates, render } = open();
    const none = '{"sourceRowCount":0,"openingRowCount":0,"movementCount":0,"inboundCount":0,"outboundCount":0,"balanceRowCount":0,"negativeClosingCount":0}';
    dates(); view.load();
    one(http, 'inventory-balance').flush(page({ items: [], total: 0, totals: none })); render();
    expect(text('bi-inv-empty')).toBe('No stock balance or posted movement matches these filters.');
    expect(button('bi-inv-export').disabled).toBe(true);
    view.switchView('inventory-flow-detail');
    one(http, 'inventory-flow-detail').flush(page({ items: [], total: 0, totals: none })); render();
    expect(text('bi-inv-empty')).toBe('No posted movements match these filters in this period.');
    view.exportCsv(); // no request
  });

  it('BI-INV-UI-013 Chinese labels; unknown source type and direction shown as sent; name failure keeps IDs with a note', () => {
    options.items.mockReturnValue(throwError(() => new Error('offline')));
    const { view, http, text, dates, render } = open('zh-Hant');
    dates(); view.switchView('inventory-flow-detail'); view.load();
    one(http, 'inventory-flow-detail').flush(page({ items: [move(1, 'SALES_OUTBOUND', 'Out'), move(2, 'ADJUST', 'Sideways')], total: 2 }));
    render();
    expect(text('bi-inv-row-1')).toContain('銷售出庫'); expect(text('bi-inv-row-1')).toContain('出庫');
    expect(text('bi-inv-row-2')).toContain('ADJUST'); expect(text('bi-inv-row-2')).toContain('Sideways');
    expect(text('bi-inv-row-1')).toContain('#5');
    expect(text('bi-inv-names-unavailable')).toBe('無法載入名稱，暫以 ID（#ID）顯示；數量不受影響。');
    TestBed.inject(TranslateService).use('zh-Hans'); render();
    expect(text('bi-inv-view-inventory-flow-summary')).toBe('进出汇总');
  });

  it('BI-INV-UI-014 helpers: decimal text parsing, file name and export row check', async () => {
    const parsed = parseInventoryReportPage(page());
    expect((parsed.items[0] as { openingQuantity: string }).openingQuantity).toBe('12345678901234.123456');
    expect((parsed.items[1] as { closingQuantity: string }).closingQuantity).toBe('-2');
    expect(inventoryExportFileName('inventory-flow-summary', { from: '2026-01-01', through: '2026-12-31', itemId: null,
      warehouseId: null, locationId: null })).toBe('inventory-flow-summary-20260101-20261231.csv');
    const response = (body: string, count: string | null) => ({ headers: new HttpHeaders(count === null ? {} : { 'X-Export-Row-Count': count }),
      body: new Blob([body]) }) as never;
    expect((await checkInventoryExport(response('h\na\nb\n', '2'), 'f.csv')).kind).toBe('saved');
    expect((await checkInventoryExport(response('h\na\nb\nT\n', '2'), 'f.csv')).kind).toBe('invalid');
    expect((await checkInventoryExport(response('h\na\n', null), 'f.csv')).kind).toBe('invalid');
    expect((await checkInventoryExport(response('h\n"a\n', '0'), 'f.csv')).kind).toBe('invalid');
  });
});
