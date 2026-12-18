import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting, TestRequest } from '@angular/common/http/testing';
import { ANIMATION_MODULE_TYPE } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { TranslateService } from '@ngx-translate/core';
import { provideNzIcons } from 'ng-zorro-antd/icon';
import { of } from 'rxjs';
import { provideTestTranslations } from '../../../testing/i18n-fixtures';
import { routes } from '../../app.routes';
import { PermissionService } from '../../core/auth/permission.service';
import { APP_ICONS } from '../../core/icons';
import { MAIN_MENU } from '../../layout/menu';
import { ErpDialogService } from '../../shared/dialogs/dialog.service';

import { PurchaseOrderTrackingPage } from './purchase-order-tracking.page';
import { parsePurchaseOrderTrackingPage } from './purchase-order-tracking.service';

const API = '/api/v1/bi/reports/purchase-order-tracking';
const APPROVED = '{"orderId":11,"documentNo":"PO-001","businessDate":"2026-11-02","status":"Approved","supplierId":9,'
  + '"supplierCode":"S009","supplierName":"Kestrel Metals","currency":"TWD","lineId":101,"lineNo":1,"materialId":5,'
  + '"materialCode":"M005","materialName":"Bolt","orderedQuantity":12345678901234.5678,"postedReceived":4,'
  + '"postedReturned":1.5,"pendingReceipt":2,"openQuantity":12345678901230.5678,"originalGross":1050}';
const CANCELLED = '{"orderId":12,"documentNo":null,"businessDate":"2026-11-03","status":"Cancelled","supplierId":8,'
  + '"supplierCode":null,"supplierName":null,"currency":"USD","lineId":102,"lineNo":2,"materialId":6,'
  + '"materialCode":"M006","materialName":"Nut","orderedQuantity":3,"postedReceived":0,'
  + '"postedReturned":0,"pendingReceipt":0,"openQuantity":0,"originalGross":null}';
const page = (opts: { items?: string[]; total?: number; page?: number; next?: string | null } = {}) =>
  `{"from":"2026-11-01","through":"2026-11-30","generatedAt":"2026-12-11T06:10:00","totalCount":${opts.total ?? 2},`
  + `"page":${opts.page ?? 1},"pageSize":50,"totals":{"lineCount":${opts.total ?? 2},"openLineCount":1,"cancelledLineCount":1},`
  + `"items":[${(opts.items ?? [APPROVED, CANCELLED]).join(',')}],"nextToken":${opts.next ? `"${opts.next}"` : 'null'}}`;

describe('BI-POT-UI purchase order tracking page (WU-BI-002c7e1)', () => {
  const select = vi.fn((): unknown => of([{ id: 9, code: 'S009', name: 'Kestrel Metals' }]));
  beforeEach(() => {
    select.mockClear();
    const granted = new Set(['BI.PURCHASE_REPORT.VIEW', 'PUR.REPORT.VIEW']);
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting(),
      ...provideTestTranslations('en'), provideNzIcons(APP_ICONS),
      { provide: ANIMATION_MODULE_TYPE, useValue: 'NoopAnimations' },
      { provide: ErpDialogService, useValue: { select } },
      { provide: PermissionService, useValue: { has: (code: string) => granted.has(code),
        hasAny: (codes: string[]) => codes.some(code => granted.has(code)) } }] });
  });
  afterEach(() => { TestBed.inject(HttpTestingController).verify(); });

  function open(language: 'en' | 'zh-Hant' = 'en') {
    if (language !== 'en') TestBed.inject(TranslateService).use(language);
    const fixture = TestBed.createComponent(PurchaseOrderTrackingPage);
    fixture.detectChanges();
    const http = TestBed.inject(HttpTestingController);
    const element = fixture.nativeElement as HTMLElement;
    const text = (id: string) => element.querySelector(`[data-testid="${id}"]`)?.textContent?.trim() ?? null;
    const view = fixture.componentInstance;
    const dates = () => { view.from = '2026-11-01'; view.through = '2026-11-30'; };
    const render = () => { fixture.detectChanges(); };
    return { view, http, element, text, dates, render };
  }
  const one = (http: HttpTestingController): TestRequest => http.expectOne(r => r.url === API);
  const query = (req: TestRequest) => req.request.params.keys().map(k => `${k}=${req.request.params.get(k)}`).join('&');

  it('BI-POT-UI-001 fresh capture shows full-set counts, separate exact quantities, translated status and saved IDs', () => {
    const { view, http, text, dates, render, element } = open();
    expect(text('bi-pot-supplier')).toBe('All suppliers');
    expect(element.querySelector('[data-testid="bi-pot-table"]')?.textContent).toContain('Enter a date range');
    dates(); view.load();
    const req = one(http);
    expect(query(req)).toBe('from=2026-11-01&through=2026-11-30&pageSize=50&page=1');
    req.flush(page()); render();
    expect(text('bi-pot-period')).toBe('2026-11-01 – 2026-11-30');
    expect(text('bi-pot-lines')).toBe('2');
    expect(text('bi-pot-open-lines')).toBe('1');
    expect(text('bi-pot-cancelled-lines')).toBe('1');
    const approved = element.querySelector('[data-testid="bi-pot-row-101"]')!;
    const cells = [...approved.querySelectorAll('td')].map(td => td.textContent!.trim());
    expect(cells).toEqual(['2026-11-02', 'PO-001 / 1', 'Approved', 'S009 · Kestrel Metals', 'M005 · Bolt',
      '12,345,678,901,234.5678', '4', '1.5', '2', '12,345,678,901,230.5678', 'TWD', '1,050']);
    expect(approved.querySelectorAll('td.open').length).toBe(1);
    const cancelled = element.querySelector('[data-testid="bi-pot-row-102"]')!;
    expect(cancelled.classList).toContain('cancelled');
    expect(cancelled.textContent).toContain('#12 / 2');
    expect(cancelled.textContent).toContain('Cancelled');
    expect(cancelled.textContent).toContain('#8');
    expect(cancelled.textContent).toContain('—');
    expect(cancelled.querySelectorAll('td.open').length).toBe(0);
    expect(text('bi-pot-page')).toBe('Page 1 of 1');
    expect((element.querySelector('[data-testid="bi-pot-next"]') as HTMLButtonElement).disabled).toBe(true);
  });

  it('BI-POT-UI-002 invalid or missing dates show an inline reason and send nothing', () => {
    const { view, text, render } = open();
    view.load(); render();
    expect(text('bi-pot-input-error')).toBe('Enter a valid date range of 1 to 366 days.');
    view.from = '2026-01-01'; view.through = '2027-01-02'; view.load(); render();
    expect(text('bi-pot-input-error')).not.toBeNull();
    view.from = '2026-11-30'; view.through = '2026-11-01'; view.load(); render();
    expect(text('bi-pot-input-error')).not.toBeNull();
  });

  it('BI-POT-UI-003 supplier, material and open-only are sent; changing a filter clears the shown report', () => {
    const { view, http, text, dates, render } = open();
    view.pickSupplier();
    select.mockReturnValueOnce(of([{ id: 5, code: 'M005', name: 'Bolt' }]));
    view.pickMaterial();
    view.openOnly = true;
    dates(); view.load();
    const req = one(http);
    expect(query(req)).toBe('from=2026-11-01&through=2026-11-30&supplierId=9&materialId=5&openOnly=true&pageSize=50&page=1');
    req.flush(page()); render();
    expect(text('bi-pot-supplier')).toBe('S009 · Kestrel Metals');
    view.openOnly = false; view.clear(); render();
    expect(view.report()).toBeNull();
    expect(text('bi-pot-summary')).toBeNull();
  });

  it('BI-POT-UI-004 next follows nextToken; previous rereads stored tokens and keeps page 1 without a new capture', () => {
    const { view, http, text, dates, render } = open();
    dates(); view.load(); one(http).flush(page({ total: 120, next: 'N2' })); render();
    expect(text('bi-pot-page')).toBe('Page 1 of 3');
    view.next();
    let req = one(http);
    expect(query(req)).toBe('from=2026-11-01&through=2026-11-30&pageSize=50&page=2&continuationToken=N2');
    req.flush(page({ total: 120, page: 2, next: 'N3' }));
    view.next(); one(http).flush(page({ total: 120, page: 3, items: [CANCELLED] })); render();
    expect(text('bi-pot-page')).toBe('Page 3 of 3');
    view.previous();
    req = one(http);
    expect(query(req)).toContain('page=2&continuationToken=N2');
    req.flush(page({ total: 120, page: 2, next: 'N3' }));
    view.previous(); render();
    http.expectNone(API);
    expect(text('bi-pot-page')).toBe('Page 1 of 3');
    expect(text('bi-pot-row-101')).toContain('PO-001 / 1');
  });

  it('BI-POT-UI-005 empty set states the reason, and the open-only reason when filtered', () => {
    const { view, http, text, dates, render } = open();
    dates(); view.load(); one(http).flush(page({ items: [], total: 0 })); render();
    expect(text('bi-pot-empty')).toBe('No approved or cancelled order lines match these filters.');
    view.openOnly = true; view.load(); one(http).flush(page({ items: [], total: 0 })); render();
    expect(text('bi-pot-empty')).toBe('No approved order lines with an open quantity match these filters.');
  });

  it('BI-POT-UI-006 409 on a continuation hides the old page and "Run again" captures fresh', () => {
    const { view, http, text, dates, render } = open();
    dates(); view.load(); one(http).flush(page({ total: 120, next: 'N2' }));
    view.next();
    one(http).flush({ errorCode: 'PUR.REPORT.MANIFEST_EXPIRED', traceId: 't-409' }, { status: 409, statusText: 'Conflict' });
    render();
    expect(view.report()).toBeNull();
    expect(text('bi-pot-error')).toContain('expired');
    view.previous(); http.expectNone(API);
    view.rerun();
    const req = one(http);
    expect(query(req)).toBe('from=2026-11-01&through=2026-11-30&pageSize=50&page=1');
    req.flush(page()); render();
    expect(text('bi-pot-error')).toBeNull();
    expect(text('bi-pot-lines')).toBe('2');
  });

  it('BI-POT-UI-007 400 stale with rerun; 403 denied without rerun; 500 shows the trace ID', () => {
    const { view, http, text, dates, render } = open();
    dates(); view.load(); one(http).flush(page({ total: 120, next: 'N2' }));
    view.next();
    one(http).flush({ errorCode: 'COMMON.VALIDATION.FAILED' }, { status: 400, statusText: 'Bad' }); render();
    expect(text('bi-pot-error')).toContain('no longer match');
    expect(text('bi-pot-rerun')).not.toBeNull();
    view.load(); one(http).flush({ errorCode: 'COMMON.PERMISSION.DENIED' }, { status: 403, statusText: 'Forbidden' }); render();
    expect(text('bi-pot-error')).not.toBeNull();
    expect(text('bi-pot-rerun')).toBeNull();
    view.load(); one(http).flush({ traceId: 'trace-500' }, { status: 500, statusText: 'Server' }); render();
    expect(text('bi-pot-error')).toContain('trace-500');
  });

  it('BI-POT-UI-008 route needs BI and PUR VIEW; the menu entry needs BI VIEW', () => {
    const shell = routes.flatMap(r => r.children ?? []);
    const route = shell.find(r => r.path === 'bi/purchase-order-tracking');
    expect(route?.canActivate?.length).toBe(2);
    expect(MAIN_MENU.find(m => m.route === '/bi/purchase-order-tracking')?.permission).toBe('BI.PURCHASE_REPORT.VIEW');
  });

  it('BI-POT-UI-009 export is not offered yet: disabled with a visible reason', () => {
    const { element, text } = open();
    const button = element.querySelector('[data-testid="bi-pot-export"]') as HTMLButtonElement;
    expect(button.disabled).toBe(true);
    expect(button.getAttribute('aria-describedby')).toBe('bi-pot-export-reason');
    expect(text('bi-pot-export-reason')).toContain('not available yet');
  });

  it('BI-POT-UI-010 Traditional Chinese labels; unknown status shown as sent; decimal text parsing', () => {
    const { view, http, text, dates, render } = open('zh-Hant');
    dates(); view.load();
    one(http).flush(page({ items: [APPROVED, CANCELLED.replace('"Cancelled"', '"Closed"')] })); render();
    expect(text('bi-pot-row-101')).toContain('已核准');
    expect(text('bi-pot-row-102')).toContain('Closed');
    expect(text('bi-pot-cancelled-lines')).toBe('1');
    const parsed = parsePurchaseOrderTrackingPage(page());
    expect(parsed.items[0].orderedQuantity).toBe('12345678901234.5678');
    expect(parsed.items[1].originalGross).toBeNull();
    expect(parsed.nextToken).toBeNull();
  });
});
