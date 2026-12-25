import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting, TestRequest } from '@angular/common/http/testing';
import { ANIMATION_MODULE_TYPE } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { ActivatedRoute } from '@angular/router';
import { provideNzIcons } from 'ng-zorro-antd/icon';
import { of } from 'rxjs';
import { provideTestTranslations } from '../../../testing/i18n-fixtures';
import { PermissionService } from '../../core/auth/permission.service';
import { CompanyContextService } from '../../core/company/company-context.service';
import { ErpLanguage } from '../../core/i18n/languages';
import { APP_ICONS } from '../../core/icons';
import { ErpDialogService } from '../../shared/dialogs/dialog.service';
import { FINANCE_REPORT_PERMISSIONS, FinanceReportPage } from './finance-report.page';
import { FinanceReportKind } from './finance-report.service';

const API = '/api/v1/fi/reports';
const partner = { id: 7, code: 'P007', name: 'Harbor Trading', categoryId: null, isActive: true, version: 1 };

type PageOptions = { page?: number; total?: number; ids?: number[]; next?: string | null; export?: string | null; source?: [string, string] };

const arApRow = (id: number, [module, type]: [string, string]) =>
  `{"partnerId":7,"partnerLabel":"P007 Harbor Trading","principalId":${id},"sourceModule":"${module}","sourceType":"${type}",`
  + `"sourceId":${900 + id},"documentReference":"${module}/${type}/${900 + id}","journalId":${500 + id},"businessDate":"2026-12-01",`
  + `"postingTime":"2026-12-01T10:00:00+08:00","baseCurrency":"TWD","documentCurrency":"USD","originalBase":999999999999999.9999,`
  + `"creditBase":100.5000,"settlementBase":0,"openBase":999999999999899.4999,"allocationCount":2,"isOutstanding":true}`;

function arAp(kind: FinanceReportKind, o: PageOptions = {}): string {
  const ids = o.ids ?? [1, 2];
  const total = o.total ?? ids.length;
  const source = o.source ?? (kind === 'ar-details' ? ['SD', 'Invoice'] : ['PUR', 'PurchaseInvoice']);
  return `{"page":{"pageNumber":${o.page ?? 1},"pageSize":50,"hasNext":${!!o.next},"cutoffSequence":12,"asOf":"2026-12-25",`
    + `"rows":[${ids.map(id => arApRow(id, source as [string, string])).join(',')}],"totals":{"original":1000000000000000.0001,"credit":201,`
    + `"settled":0,"open":999999999999799.0001,"rowCount":${total},"outstandingCount":${total}}},"includeZeroOpen":false,`
    + `"nextToken":${o.next ? `"${o.next}"` : 'null'},"exportToken":${o.export === null ? 'null' : `"${o.export ?? 'EXP1'}"`}}`;
}

const otherRow = (kind: string, id: number, signed: string) =>
  `{"businessDate":"2026-12-02","postingTime":"2026-12-02T09:00:00+08:00","kind":${kind},"sourceId":${id},"documentReference":"DOC${id}",`
  + `"categoryId":3,"categoryLabel":"Rent","accountCode":"6102","accountName":"Rent expense","journalId":${700 + id},"baseCurrency":"TWD",`
  + `"grossBase":${signed.replace('-', '')},"signedBase":${signed}}`;
const other = (rows: string[]) =>
  `{"page":{"pageNumber":1,"pageSize":50,"hasNext":false,"cutoffSequence":9,"from":"2026-12-01","through":"2026-12-31","totalRows":${rows.length},`
  + `"rows":[${rows.join(',')}],"totals":{"income":500.25,"expense":800,"net":-299.75,"rowCount":${rows.length},"incomeCount":1,"expenseCount":1}},`
  + `"nextToken":null,"exportToken":"EXPO"}`;

/** Header plus `count` rows plus the scope／trailer rows of the report. */
const csv = (count: number, extra: number) => new Blob(['\uFEFF' + Array.from({ length: 1 + count + extra }, (_, i) => `r${i}`).join('\r\n') + '\r\n']);

describe('BI-FIN-UI finance report pages (WU-BI-001c-T)', () => {
  const select = vi.fn(() => of([partner]));
  let granted: Set<string>;

  beforeEach(() => {
    select.mockClear();
    granted = new Set(Object.values(FINANCE_REPORT_PERMISSIONS).flatMap(p => [p.view, p.export]));
  });
  afterEach(() => { TestBed.inject(HttpTestingController).verify(); vi.restoreAllMocks(); });

  function open(kind: FinanceReportKind = 'ar-details', language: ErpLanguage = 'en') {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting(),
      ...provideTestTranslations(language), provideNzIcons(APP_ICONS),
      { provide: ANIMATION_MODULE_TYPE, useValue: 'NoopAnimations' },
      { provide: ActivatedRoute, useValue: { snapshot: { data: { report: kind } } } },
      { provide: ErpDialogService, useValue: { select } },
      { provide: PermissionService, useValue: { has: (code: string) => granted.has(code),
        hasAny: (codes: string[]) => codes.some(code => granted.has(code)) } }] });
    const fixture = TestBed.createComponent(FinanceReportPage);
    fixture.detectChanges();
    const http = TestBed.inject(HttpTestingController);
    const element = fixture.nativeElement as HTMLElement;
    const view = fixture.componentInstance;
    const find = (id: string) => element.querySelector<HTMLElement>(`[data-testid="bi-fin-${id}"]`);
    const text = (id: string) => find(id)?.textContent?.trim().replace(/\s+/g, ' ') ?? null;
    const button = (id: string) => find(id) as HTMLButtonElement;
    const render = () => fixture.detectChanges();
    const read = () => http.expectOne(r => r.url === `${API}/${kind}`);
    const exported = () => http.expectOne(r => r.url === `${API}/${kind}/export`);
    const rowIds = () => [...element.querySelectorAll('[data-testid^="bi-fin-row-"]')].map(r => r.getAttribute('data-testid')!.slice('bi-fin-row-'.length));
    const run = (body = arAp(kind)) => {
      view.asOf = '2026-12-25'; view.from = '2026-12-01'; view.through = '2026-12-31';
      view.load(); read().flush(body); render();
    };
    return { view, http, element, text, button, render, read, exported, rowIds, run };
  }

  const query = (req: TestRequest) => req.request.params.keys().map(k => `${k}=${req.request.params.get(k)}`).join('&');
  const fail = (req: TestRequest, status: number, body: object = {}) => req.flush(
    req.request.responseType === 'blob' ? new Blob([JSON.stringify(body)]) : JSON.stringify(body), { status, statusText: 'Error' });

  function downloads(): string[] {
    const names: string[] = [];
    vi.spyOn(URL, 'createObjectURL').mockReturnValue('blob:x');
    vi.spyOn(URL, 'revokeObjectURL').mockImplementation(() => undefined);
    vi.spyOn(HTMLAnchorElement.prototype, 'click').mockImplementation(function (this: HTMLAnchorElement) { names.push(this.download); });
    return names;
  }

  it('BI-FIN-UI-001 AR first page freezes a new set and shows exact full-set totals and rows', () => {
    const { view, text, rowIds, read, render } = open();
    expect(text('table')).toContain('Enter an as-of date');
    view.pickPartner(); view.asOf = '2026-12-25'; view.includeZeroOpen = true; view.load();
    const req = read();
    expect(query(req)).toBe('asOf=2026-12-25&includeZeroOpen=true&customerId=7&pageSize=50');
    req.flush(arAp('ar-details', { total: 120, next: 'N2' })); render();
    expect(text('partner')).toBe('P007 · Harbor Trading');
    expect(text('period')).toBe('2026-12-25');
    expect(text('cutoff')).toBe('12');
    expect(text('total')).toBe('120');
    expect(text('outstanding')).toBe('120');
    expect(text('totals')).toBe('Original 1,000,000,000,000,000.0001 · Credited 201 · Settled 0 · Open 999,999,999,999,799.0001');
    expect(rowIds()).toEqual(['1', '2']);
    expect(text('row-1')).toContain('999,999,999,999,899.4999');
    expect(text('page')).toBe('Page 1 of 3');
  });

  it('BI-FIN-UI-002 AP sends supplierId and other income/expense sends its range and direction', () => {
    const ap = open('ap-details');
    ap.view.pickPartner(); ap.view.asOf = '2026-12-25'; ap.view.load();
    const req = ap.read();
    expect(query(req)).toBe('asOf=2026-12-25&includeZeroOpen=false&supplierId=7&pageSize=50');
    req.flush(arAp('ap-details'));
    TestBed.inject(HttpTestingController).verify();
    TestBed.resetTestingModule();

    const o = open('other-income-expenses');
    o.view.direction = 'OtherPayment'; o.view.from = '2026-12-01'; o.view.through = '2026-12-31'; o.view.load();
    const otherReq = o.read();
    expect(query(otherReq)).toBe('from=2026-12-01&through=2026-12-31&kind=OtherPayment&pageSize=50');
    otherReq.flush(other([otherRow('"OtherCollection"', 1, '500.25'), otherRow('1', 1, '-800.0000')])); o.render();
    // Names and ordinals both work, and the same source ID in both directions stays two rows.
    expect(o.rowIds()).toEqual(['OtherCollection-1', 'OtherPayment-1']);
    expect(o.text('row-OtherCollection-1')).toContain('Other income');
    expect(o.text('row-OtherPayment-1')).toContain('Other expense');
    expect(o.text('row-OtherPayment-1')).toContain('-800');
    expect(o.text('counts')).toBe('1 income, 1 expense');
    expect(o.text('totals')).toBe('Income 500.25 · Expense 800 · Net -299.75');
  });

  it('BI-FIN-UI-003 next follows nextToken; previous and an already read page send nothing', () => {
    const { view, http, text, render, run, read, rowIds, button } = open();
    run(arAp('ar-details', { total: 52, next: 'N2' }));
    expect(button('prev').disabled).toBe(true);
    view.next();
    const second = read();
    expect(query(second)).toBe('asOf=2026-12-25&includeZeroOpen=false&pageSize=50&continuationToken=N2');
    second.flush(arAp('ar-details', { page: 2, total: 52, ids: [51, 52], export: null })); render();
    expect(rowIds()).toEqual(['51', '52']);
    expect(text('page')).toBe('Page 2 of 2');
    expect(button('next').disabled).toBe(true);
    view.previous(); render();
    expect(rowIds()).toEqual(['1', '2']);
    view.next(); render();
    expect(rowIds()).toEqual(['51', '52']);
    http.expectNone(r => r.url.startsWith(API));
  });

  it('BI-FIN-UI-004 invalid dates give an inline reason, clear the old report and send nothing', () => {
    const ar = open();
    ar.run();
    for (const asOf of ['', '2026-02-30']) {
      ar.view.asOf = asOf; ar.view.load(); ar.render();
      expect(ar.text('input-error')).toBe('Enter a valid as-of date.');
      expect(ar.text('summary')).toBeNull();
    }
    ar.http.verify();
    TestBed.resetTestingModule();
    const o = open('other-income-expenses');
    for (const [from, through] of [['', '2026-12-31'], ['2026-12-31', '2026-12-01'], ['2026-01-01', '2027-01-02'], ['2026-02-30', '2026-03-01']]) {
      o.view.from = from; o.view.through = through; o.view.load(); o.render();
      expect(o.text('input-error')).toBe('Enter a valid date range of 1 to 366 days.');
    }
    o.view.from = '2024-01-01'; o.view.through = '2024-12-31'; o.view.load(); // 366 days in a leap year
    o.read().flush(other([])); o.render();
    expect(o.text('input-error')).toBeNull();
    expect(o.text('table')).toContain('No posted other income or expense in this period.');
  });

  const EXPORTS: [FinanceReportKind, number, string, string][] = [
    ['ar-details', 10, 'ar-detail-20261225.csv', 'EXP1'], ['ap-details', 10, 'ap-detail-20261225.csv', 'EXP1'],
    ['other-income-expenses', 7, 'other-income-expense-20261201-20261231.csv', 'EXPO']];
  for (const [kind, extra, file, token] of EXPORTS) {
    it(`BI-FIN-UI-005 ${kind} export sends the export token and downloads only a complete file`, async () => {
      const saved = downloads();
      const { view, run, exported, text, render } = open(kind);
      run(kind === 'other-income-expenses' ? other([otherRow('0', 1, '500.25'), otherRow('1', 2, '-800')]) : arAp(kind));
      view.exportCsv();
      const req = exported();
      expect(req.request.params.get('continuationToken')).toBe(token);
      expect(req.request.params.get('pageSize')).toBe('50');
      req.flush(csv(2, extra), { headers: { 'X-Export-Row-Count': '2' } });
      await vi.waitFor(() => expect(saved).toEqual([file]));
      render();
      expect(text('notice')).toContain('Exported 2 rows');
      for (const [body, count] of [[csv(1, extra), '2'], [csv(2, extra), '3'], [csv(2, extra), 'x'], [csv(2, 0), '2']] as const) {
        view.exportCsv();
        exported().flush(body, { headers: { 'X-Export-Row-Count': count } });
        await vi.waitFor(() => expect(view.exporting()).toBe(false));
        render();
        expect(text('error')).toContain('nothing was downloaded');
        expect(text('notice')).toBeNull();
      }
      expect(saved).toHaveLength(1);
    });
  }

  it('BI-FIN-UI-006 export from page 2 sends the first page token', async () => {
    const saved = downloads();
    const { view, run, read, exported } = open();
    run(arAp('ar-details', { total: 52, next: 'N2' }));
    view.next(); read().flush(arAp('ar-details', { page: 2, total: 52, ids: [51, 52], export: null }));
    view.exportCsv();
    const req = exported();
    expect(req.request.params.get('continuationToken')).toBe('EXP1');
    req.flush(csv(52, 10), { headers: { 'X-Export-Row-Count': '52' } });
    await vi.waitFor(() => expect(saved).toHaveLength(1));
  });

  it('BI-FIN-UI-007 turning the page during an export keeps the export and frees the button', async () => {
    const saved = downloads();
    const { view, run, read, exported, render, button, text } = open();
    run(arAp('ar-details', { total: 52, next: 'N2' }));
    view.exportCsv();
    const req = exported();
    view.next(); read().flush(arAp('ar-details', { page: 2, total: 52, ids: [51, 52], export: null }));
    req.flush(csv(52, 10), { headers: { 'X-Export-Row-Count': '52' } });
    await vi.waitFor(() => expect(view.exporting()).toBe(false));
    render();
    expect(saved).toEqual(['ar-detail-20261225.csv']);
    expect(text('notice')).toContain('Exported 52 rows');
    expect(button('export').disabled).toBe(false);
  });

  it('BI-FIN-UI-008 a set that expires during an export drops the late file and frees the button', async () => {
    const saved = downloads();
    const { view, run, read, exported, render, button, text } = open();
    run(arAp('ar-details', { total: 52, next: 'N2' }));
    view.exportCsv();
    const late = exported();
    view.next(); fail(read(), 409); render();
    view.rerun(); read().flush(arAp('ar-details', { export: 'EXP2' }));
    if (!late.cancelled) late.flush(csv(52, 10), { headers: { 'X-Export-Row-Count': '52' } });
    await new Promise(resolve => setTimeout(resolve, 20));
    render();
    expect(saved).toEqual([]);
    expect(text('notice')).toBeNull();
    expect(button('export').disabled).toBe(false);
  });

  it('BI-FIN-UI-009 400 and 409 hide the old page and run again without a token', () => {
    const { view, run, read, render, text, rowIds } = open();
    for (const [status, message] of [[409, 'expired'], [400, 'no longer match']] as const) {
      run(arAp('ar-details', { total: 52, next: 'N2' }));
      view.next(); fail(read(), status); render();
      expect(text('error')).toContain(message);
      expect(rowIds()).toEqual([]);
      expect(text('summary')).toBeNull();
      expect(text('table')).toContain('No report to show');
      view.rerun();
      const fresh = read();
      expect(fresh.request.params.has('continuationToken')).toBe(false);
      expect(fresh.request.params.get('asOf')).toBe('2026-12-25');
      fresh.flush(arAp('ar-details')); render();
      expect(text('error')).toBeNull();
      expect(rowIds()).toEqual(['1', '2']);
    }
  });

  it('BI-FIN-UI-010 403 on the next page hides the rows already shown; 403 on export keeps them', async () => {
    const { view, run, read, exported, render, text, rowIds, button } = open();
    run(arAp('ar-details', { total: 52, next: 'N2' }));
    view.exportCsv(); fail(exported(), 403);
    await vi.waitFor(() => expect(view.failure()).not.toBeNull());
    render();
    expect(rowIds()).toEqual(['1', '2']);
    view.next(); fail(read(), 403); render();
    expect(text('error')).toContain('permission');
    expect(rowIds()).toEqual([]);
    expect(text('summary')).toBeNull();
    expect(button('export').disabled).toBe(true);
  });

  it('BI-FIN-UI-011 404 and 422 name the cause; 500 shows the trace ID; network failure is an error', () => {
    const ar = open();
    const cases: [number, object, string][] = [
      [404, { errorCode: 'FI.AR_DETAIL.CUSTOMER_NOT_FOUND' }, 'customer no longer exists'],
      [422, { errorCode: 'FI.AR_DETAIL.SOURCE_INCOMPLETE' }, 'incomplete'],
      [422, { errorCode: 'FI.AR_DETAIL.BASE_CURRENCY_MISSING' }, 'no base currency'],
      [422, { errorCode: 'FI.AR_DETAIL.TOO_MANY_ROWS' }, '10,000 rows'],
      [422, { errorCode: 'FI.UNKNOWN' }, 'could not be produced'],
      [500, { traceId: 'trace-500' }, 'Trace ID: trace-500'],
    ];
    ar.view.asOf = '2026-12-25';
    for (const [status, body, message] of cases) {
      ar.view.load(); fail(ar.read(), status, body); ar.render();
      expect(ar.text('error')).toContain(message);
      expect(ar.text('notice')).toBeNull();
      expect(ar.text('table')).toContain('No report to show');
    }
    ar.view.load(); ar.read().error(new ProgressEvent('error')); ar.render();
    expect(ar.text('error')).toBeTruthy();
    expect(ar.view.loading()).toBe(false);
    ar.http.verify();
    TestBed.resetTestingModule();
    const ap = open('ap-details');
    ap.view.asOf = '2026-12-25'; ap.view.load(); fail(ap.read(), 404); ap.render();
    expect(ap.text('error')).toContain('supplier no longer exists');
  });

  it('BI-FIN-UI-012 a 500 on a later page keeps the shown page; going back clears the message', () => {
    const { view, run, read, render, text, rowIds } = open();
    run(arAp('ar-details', { total: 120, next: 'N2' }));
    view.next(); read().flush(arAp('ar-details', { page: 2, total: 120, ids: [51], next: 'N3', export: null }));
    view.next(); fail(read(), 500, { traceId: 't3' }); render();
    expect(rowIds()).toEqual(['51']);
    expect(text('error')).toContain('t3');
    view.previous(); render();
    expect(rowIds()).toEqual(['1', '2']);
    expect(text('error')).toBeNull();
  });

  it('BI-FIN-UI-013 without the export grant the button is disabled with a reason and nothing is sent', () => {
    for (const kind of ['ar-details', 'ap-details', 'other-income-expenses'] as const) {
      granted.delete(FINANCE_REPORT_PERMISSIONS[kind].export);
      const { view, http, run, button, text } = open(kind);
      run(kind === 'other-income-expenses' ? other([otherRow('0', 1, '500.25')]) : arAp(kind));
      expect(button('export').disabled).toBe(true);
      expect(button('export').getAttribute('aria-describedby')).toBe('bi-fin-export-reason');
      expect(text('export-reason')).toContain('export permission');
      view.exportCsv();
      http.expectNone(r => r.url.endsWith('/export'));
      http.verify();
      TestBed.resetTestingModule();
    }
    open();
  });

  it('BI-FIN-UI-014 an empty set states its reason and cannot be exported', () => {
    const { view, http, run, button, text } = open();
    run(arAp('ar-details', { ids: [] }));
    expect(text('total')).toBe('0');
    expect(text('empty')).toContain('No posted items match');
    expect(text('page')).toBe('Page 1 of 1');
    expect(button('export').disabled).toBe(true);
    view.exportCsv();
    http.expectNone(r => r.url.endsWith('/export'));
  });

  it('BI-FIN-UI-015 a criteria or company change cancels the read and clears partner, rows and tokens', () => {
    const { view, run, read, render, rowIds, text } = open();
    const company = TestBed.inject(CompanyContextService);
    company.setCompanies([{ id: 1, code: 'TW01', name: 'Taipei' }, { id: 2, code: 'HK01', name: 'Hong Kong' }]);
    company.select(1); render();
    view.pickPartner();
    run();
    company.select(2); render();
    expect(rowIds()).toEqual([]);
    expect(view.partner()).toBeNull();
    expect(view.exportToken).toBeNull();
    view.load();
    const late = read();
    view.clear(); render();
    expect(late.cancelled).toBe(true);
    expect(text('summary')).toBeNull();
    expect(view.loading()).toBe(false);
  });

  const SOURCES: [ErpLanguage, string, string, string][] = [
    ['en', 'Sales invoice', 'Purchase invoice', 'Source'], ['zh-Hant', '銷售發票', '採購發票', '來源'], ['zh-Hans', '销售发票', '采购发票', '来源']];
  for (const [language, sales, purchase, heading] of SOURCES) {
    it(`BI-FIN-UI-016 ${language} names the source document instead of the raw code; an unknown code is shown as sent`, () => {
      const ar = open('ar-details', language);
      ar.run();
      expect(ar.element.querySelector('thead')?.textContent).toContain(heading);
      expect(ar.text('source-1')).toBe(sales);
      ar.run(arAp('ar-details', { source: ['XX', 'NewType'] }));
      expect(ar.text('source-1')).toBe('XX · NewType');
      ar.http.verify();
      TestBed.resetTestingModule();
      const ap = open('ap-details', language);
      ap.run();
      expect(ap.text('source-1')).toBe(purchase);
    });
  }
});
