import { HttpHeaders, HttpResponse, provideHttpClient } from '@angular/common/http';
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
import { ClientStatementPage, statementCutoff, statementRangeDays } from './client-statement.page';
import { statementReduction } from './statement-page.base';
import { checkStatementExport, parseStatementPage } from './statement.service';

const API = '/api/v1/bi/reports/client-statement';
const customer = { id: 7, code: 'C007', name: 'Harbor Trading', categoryId: null, isActive: true, version: 1 };
const line = (seq: number, kind: string, amount: string, balance: string) =>
  `{"lineId":${seq},"businessDate":"2026-03-0${seq}","postingTime":"2026-03-0${seq}T10:00:00","postingSequence":${seq},`
  + `"movementKind":"${kind}","sourceModule":"SD","sourceId":${100 + seq},"journalId":${500 + seq},"signedAmount":${amount},"runningBalance":${balance}}`;
const page = (opts: { manifestId?: number; page?: number; total?: number; lines?: string[] } = {}) =>
  `{"manifestId":${opts.manifestId ?? 41},"from":"2026-03-01","through":"2026-03-31","baseCurrency":"TWD",`
  + `"capturedAt":"2026-12-10T19:53:00+08:00","expiresAt":"2026-12-10T20:03:00+08:00","opening":999999999999999.9999,`
  + `"charges":100.5,"credits":20,"allocations":30,"closing":1000000000000050.4999,"totalLines":${opts.total ?? 3},`
  + `"page":${opts.page ?? 1},"pageSize":50,"lines":[${(opts.lines ?? [line(1, 'Charge', '100.5', '1000000000000100.4999'),
    line(2, 'Credit', '-20', '1000000000000080.4999'), line(3, 'Allocation', '-30', '1000000000000050.4999')]).join(',')}]}`;

describe('BI-STMT-UI client statement page (WU-FI-009b2)', () => {
  const select = vi.fn(() => of([customer]));
  let granted: Set<string>;
  beforeEach(() => {
    select.mockClear();
    granted = new Set(['BI.CLIENT_STATEMENT.VIEW', 'AR.STATEMENT.VIEW', 'BI.CLIENT_STATEMENT.EXPORT']);
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting(),
      ...provideTestTranslations('en'), provideNzIcons(APP_ICONS),
      { provide: ANIMATION_MODULE_TYPE, useValue: 'NoopAnimations' },
      { provide: ErpDialogService, useValue: { select } },
      { provide: PermissionService, useValue: { has: (code: string) => granted.has(code),
        hasAny: (codes: string[]) => codes.some(code => granted.has(code)) } }] });
  });
  afterEach(() => { TestBed.inject(HttpTestingController).verify(); vi.restoreAllMocks(); });

  function open(language: 'en' | 'zh-Hant' = 'en') {
    if (language !== 'en') TestBed.inject(TranslateService).use(language);
    const fixture = TestBed.createComponent(ClientStatementPage);
    fixture.detectChanges();
    const http = TestBed.inject(HttpTestingController);
    const element = fixture.nativeElement as HTMLElement;
    const text = (id: string) => element.querySelector(`[data-testid="${id}"]`)?.textContent?.trim() ?? null;
    const view = fixture.componentInstance;
    const choose = () => { view.pickPartner(); view.from = '2026-03-01'; view.through = '2026-03-31'; };
    const render = () => { fixture.detectChanges(); };
    return { view, http, element, text, choose, render };
  }

  const first = (http: HttpTestingController): TestRequest => http.expectOne(r => r.url === API);

  it('BI-STMT-UI-001 captures without manifestId and shows currency, cutoff, exact opening/closing and ordered lines', () => {
    const { view, http, text, choose, render, element } = open();
    choose(); view.load();
    const request = first(http);
    expect(request.request.params.get('customerId')).toBe('7');
    expect(request.request.params.get('from')).toBe('2026-03-01');
    expect(request.request.params.get('through')).toBe('2026-03-31');
    expect(request.request.params.get('page')).toBe('1');
    expect(request.request.params.get('pageSize')).toBe('50');
    expect(request.request.params.has('manifestId')).toBe(false);
    request.flush(page());
    render();
    expect(text('bi-stmt-summary-partner')).toBe('C007 · Harbor Trading');
    expect(text('bi-stmt-currency')).toBe('TWD');
    expect(text('bi-stmt-captured')).toBe('2026-12-10 19:53:00 +08:00');
    expect(text('bi-stmt-expires')).toBe('2026-12-10 20:03:00 +08:00');
    expect(text('bi-stmt-opening')).toBe('999,999,999,999,999.9999 TWD');
    expect(text('bi-stmt-closing')).toBe('1,000,000,000,000,050.4999 TWD');
    expect(text('bi-stmt-credits')).toBe('-20 TWD');
    expect(text('bi-stmt-total')).toBe('3');
    const rows = [...element.querySelectorAll('[data-testid^="bi-stmt-line-"]')].map(row => row.getAttribute('data-testid'));
    expect(rows).toEqual(['bi-stmt-line-1', 'bi-stmt-line-2', 'bi-stmt-line-3']);
    expect(text('bi-stmt-line-3')).toContain('Collection applied');
    expect(text('bi-stmt-line-3')).toContain('SD #103');
    expect(text('bi-stmt-line-1')).toContain('1,000,000,000,000,100.4999 TWD');
    expect(text('bi-stmt-empty')).toBeNull();
  });

  it('BI-STMT-UI-015 the source column shows document numbers, else the translated document type', () => {
    const { view, http, text, choose, render } = open();
    choose(); view.load();
    const numbered = (seq: number, kind: string, module: string, no: string | null) =>
      `{"lineId":${seq},"businessDate":"2026-03-0${seq}","postingTime":"2026-03-0${seq}T10:00:00","postingSequence":${seq},`
      + `"movementKind":"${kind}","sourceModule":"${module}","sourceId":${seq},"journalId":${50 + seq},"signedAmount":1,`
      + `"runningBalance":${seq},"documentNo":${no === null ? 'null' : `"${no}"`}}`;
    first(http).flush(page({ total: 4, lines: [numbered(1, 'Charge', 'SD', 'SI2026110001'), numbered(2, 'Credit', 'SD', 'SR2026110001'),
      numbered(3, 'Allocation', 'FI', null), numbered(4, 'Allocation', 'XX', null)] }));
    render();
    expect(text('bi-stmt-source-1')).toBe('SI2026110001');
    expect(text('bi-stmt-source-2')).toBe('SR2026110001');
    expect(text('bi-stmt-source-3')).toBe('Collection settlement');
    expect(text('bi-stmt-source-4')).toBe('XX #4');
  });

  it('BI-STMT-UI-002 another page rereads the same manifest with unchanged criteria', () => {
    const { view, http, choose } = open();
    choose(); view.load();
    first(http).flush(page({ total: 120 }));
    view.goTo(2);
    const next = first(http);
    expect(next.request.params.get('manifestId')).toBe('41');
    expect(next.request.params.get('page')).toBe('2');
    expect(next.request.params.get('customerId')).toBe('7');
    next.flush(page({ total: 120, page: 2 }));
    expect(view.statement()?.page).toBe(2);
  });

  it('BI-STMT-UI-003 requires a customer and a 1–366 day range before any request', () => {
    const { view, http, text, render, choose } = open();
    view.load(); render();
    expect(text('bi-stmt-input-error')).toBe('Choose a customer first.');
    choose(); view.through = '2027-03-02'; view.load(); render();
    expect(text('bi-stmt-input-error')).toContain('1 to 366 days');
    view.through = '2026-02-28'; view.load();
    view.from = '2026-02-30'; view.through = '2026-03-01'; view.load();
    http.expectNone(API);
    expect(statementRangeDays('2024-01-01', '2024-12-31')).toBe(366);
    expect(statementRangeDays('2026-02-30', '2026-03-01')).toBeNaN();
  });

  it('BI-STMT-UI-004 an expired manifest hides the old page and offers a fresh capture', () => {
    const { view, http, text, render, choose, element } = open();
    choose(); view.load();
    first(http).flush(page({ total: 120 }));
    view.goTo(2);
    first(http).flush({ errorCode: 'FI.STATEMENT.MANIFEST_INVALID' }, { status: 409, statusText: 'Conflict' });
    render();
    expect(text('bi-stmt-error')).toContain('expired');
    expect(element.querySelector('[data-testid="bi-stmt-summary"]')).toBeNull();
    view.recapture();
    const fresh = first(http);
    expect(fresh.request.params.has('manifestId')).toBe(false);
    expect(fresh.request.params.get('page')).toBe('1');
    fresh.flush(page({ manifestId: 42 }));
    render();
    expect(text('bi-stmt-error')).toBeNull();
    expect(view.statement()?.manifestId).toBe(42);
  });

  it('BI-STMT-UI-005 names 404, 422, 400, 403, 500 with trace and network failures; a read never shows success', () => {
    const { view, http, text, render, choose } = open();
    const cases: [object | null, number, string][] = [
      [{ errorCode: 'FI.STATEMENT.CUSTOMER_NOT_FOUND' }, 404, 'not found in the current company'],
      [{ errorCode: 'FI.STATEMENT.SOURCE_INCOMPLETE' }, 422, 'incomplete'],
      [{ errorCode: 'COMMON.REQUEST.VALIDATION_FAILED' }, 400, ''],
      [{}, 403, ''],
      [{ traceId: 'trace-500' }, 500, 'trace-500'],
      [null, 0, ''],
    ];
    choose();
    for (const [body, status, expected] of cases) {
      view.load();
      first(http).flush(body, { status, statusText: 'x' });
      render();
      const message = text('bi-stmt-error');
      expect(message).toBeTruthy();
      if (expected) expect(message).toContain(expected);
      expect(text('bi-stmt-notice')).toBeNull();
      expect(view.statement()).toBeNull();
    }
  });

  it('BI-STMT-UI-006 empty period shows opening equals closing explanation', () => {
    const { view, http, text, render, choose } = open();
    choose(); view.load();
    first(http).flush(page({ total: 0, lines: [] }));
    render();
    expect(text('bi-stmt-empty')).toContain('closing balance equals the opening balance');
  });

  it('BI-STMT-UI-007 changing criteria cancels the in-flight capture and shows nothing stale', () => {
    const { view, http, choose } = open();
    choose(); view.load();
    const late = first(http);
    view.clear();
    expect(late.cancelled).toBe(true);
    expect(view.statement()).toBeNull();
    expect(view.loading()).toBe(false);
  });

  it('BI-STMT-UI-008 export without permission is disabled with a visible reason', () => {
    granted.delete('BI.CLIENT_STATEMENT.EXPORT');
    const { text, element } = open();
    expect((element.querySelector('[data-testid="bi-stmt-export"]') as HTMLButtonElement).disabled).toBe(true);
    expect(text('bi-stmt-export-reason')).toContain('export permission');
  });

  it('BI-STMT-UI-009 exports the viewed manifest and downloads only a complete file', async () => {
    const create = vi.spyOn(URL, 'createObjectURL').mockReturnValue('blob:x');
    vi.spyOn(URL, 'revokeObjectURL').mockImplementation(() => undefined);
    vi.spyOn(HTMLAnchorElement.prototype, 'click').mockImplementation(() => undefined);
    const { view, http, text, render, choose } = open();
    choose(); view.load();
    first(http).flush(page());
    view.exportCsv();
    const request = http.expectOne(r => r.url === `${API}/export`);
    expect(request.request.params.get('manifestId')).toBe('41');
    expect(request.request.params.get('customerId')).toBe('7');
    const csv = '﻿RowType,BusinessDate\nOpening,2026-03-01\nLine,a\nLine,b\nLine,c\nClosing,2026-03-31\n';
    request.flush(new Blob([csv]), { headers: { 'X-Export-Row-Count': '3', 'X-Statement-Manifest-Id': '41' } });
    await vi.waitFor(() => expect(view.notice()).toEqual({ count: 3 }));
    render();
    expect(create).toHaveBeenCalledTimes(1);
    expect(text('bi-stmt-notice')).toContain('Exported 3 lines');

    view.exportCsv();
    http.expectOne(r => r.url === `${API}/export`).flush(new Blob([csv]),
      { headers: { 'X-Export-Row-Count': '2', 'X-Statement-Manifest-Id': '41' } });
    await vi.waitFor(() => expect(view.failure()?.key).toBe('layout.statement.exportInvalid'));
    expect(create).toHaveBeenCalledTimes(1);
  });

  it('BI-STMT-UI-010 export 422 too large and 409 expired name the reason and download nothing', async () => {
    const create = vi.spyOn(URL, 'createObjectURL');
    const { view, http, choose } = open();
    choose(); view.load();
    first(http).flush(page());
    view.exportCsv();
    http.expectOne(r => r.url === `${API}/export`).flush(new Blob(['{"errorCode":"BI.STATEMENT.EXPORT_TOO_LARGE"}']),
      { status: 422, statusText: 'x' });
    await vi.waitFor(() => expect(view.failure()?.key).toBe('layout.statement.tooLarge'));
    view.exportCsv();
    http.expectOne(r => r.url === `${API}/export`).flush(new Blob(['{"errorCode":"FI.STATEMENT.MANIFEST_INVALID"}']),
      { status: 409, statusText: 'x' });
    await vi.waitFor(() => expect(view.failure()?.expired).toBe(true));
    expect(view.statement()).toBeNull();
    expect(create).not.toHaveBeenCalled();
  });

  it('BI-STMT-UI-011 renders translated labels in Traditional Chinese', () => {
    const { view, http, text, render, choose, element } = open('zh-Hant');
    choose(); view.load();
    first(http).flush(page());
    render();
    expect(element.querySelector('h1')?.textContent).toBe('客戶對帳單');
    expect(text('bi-stmt-line-3')).toContain('收款核銷');
  });

  it('BI-STMT-UI-012 helpers keep exact decimals, server offsets and check manifest/row count', async () => {
    const parsed = parseStatementPage(page());
    expect(parsed.opening).toBe('999999999999999.9999');
    expect(parsed.lines[0].runningBalance).toBe('1000000000000100.4999');
    expect(statementCutoff('2026-12-10T11:53:00Z')).toBe('2026-12-10 11:53:00 UTC');
    // FI totals credits/allocations as positive magnitudes; the summary shows their signed effect on the balance.
    expect(statementReduction('1000000000000000.0001')).toBe('-1000000000000000.0001');
    expect(statementReduction('-5')).toBe('5');
    expect(statementReduction('0.0000')).toBe('0');
    const response = (count: string, manifest: string, body: string) => new HttpResponse<Blob>({ body: new Blob([body]),
      headers: new HttpHeaders({ 'X-Export-Row-Count': count, 'X-Statement-Manifest-Id': manifest }) });
    const empty = 'RowType\nOpening\nClosing\n';
    expect((await checkStatementExport(response('0', '41', empty), 41, 'client-statement')).kind).toBe('saved');
    expect((await checkStatementExport(response('0', '40', empty), 41, 'client-statement')).kind).toBe('invalid');
    expect((await checkStatementExport(response('x', '41', empty), 41, 'client-statement')).kind).toBe('invalid');
  });

  it('BI-STMT-UI-013 export check counts rows the same whatever language the server wrote', async () => {
    const response = (body: string) => new HttpResponse<Blob>({ body: new Blob([body]),
      headers: new HttpHeaders({ 'X-Export-Row-Count': '2', 'X-Statement-Manifest-Id': '41' }) });
    const files = [
      '﻿列類型,日期\r\n期初餘額,2026-12-01\r\n異動,2026-12-02\r\n異動,2026-12-03\r\n期末餘額,2026-12-31\r\n',
      '﻿行类型,日期\r\n期初余额,2026-12-01\r\n变动,2026-12-02\r\n变动,2026-12-03\r\n期末余额,2026-12-31\r\n',
      '﻿Row type,Date\r\nOpening balance,2026-12-01\r\nMovement,2026-12-02\r\nMovement,2026-12-03\r\n'
        + 'Closing balance,2026-12-31\r\n'
    ];
    for (const file of files) {
      const outcome = await checkStatementExport(response(file), 41, 'supplier-statement');
      expect(outcome).toMatchObject({ kind: 'saved', count: 2, fileName: 'supplier-statement-41.csv' });
    }
    // A localized file missing its closing row is still rejected.
    expect((await checkStatementExport(response(files[0].replace('期末餘額,2026-12-31\r\n', '')), 41,
      'supplier-statement')).kind).toBe('invalid');
  });
});
