import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting, TestRequest } from '@angular/common/http/testing';
import { ANIMATION_MODULE_TYPE } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideNzIcons } from 'ng-zorro-antd/icon';
import { of } from 'rxjs';
import { provideTestTranslations } from '../../../testing/i18n-fixtures';
import { PermissionService } from '../../core/auth/permission.service';
import { CompanyContextService } from '../../core/company/company-context.service';
import { APP_ICONS } from '../../core/icons';
import { ErpDialogService } from '../../shared/dialogs/dialog.service';
import { CashBookPage } from './cash-book.page';

const API = '/api/v1/bi/reports/cash-book';
const account = { id: 7, code: 'BANK01', name: 'Operating Account', fundType: 'Bank', isActive: true };
const line = (id: number, module: string, type: string, source: number, documentNo: string | null) =>
  `{"journalLineId":${id},"journalId":${60 + id},"businessDate":"2026-11-0${id}","postedAt":"2026-12-24T01:25:48",`
  + `"sourceModule":"${module}","sourceType":"${type}","sourceId":${source},"accountCode":"1102","debit":10,"credit":0,`
  + `"runningBalance":${10 * id},"documentNo":${documentNo === null ? 'null' : `"${documentNo}"`}}`;
const page = (lines: string[]) =>
  `{"companyId":1,"fundAccountId":7,"fundAccountCode":"BANK01","fundAccountName":"Operating Account","fundAccountActive":true,`
  + `"baseCurrency":"MYR","from":"2026-11-01","through":"2026-12-31","openingEffectiveDate":"2026-11-01","opening":0,`
  + `"debits":40,"credits":0,"closing":40,"pageNumber":1,"pageSize":50,"totalRows":${lines.length},"lines":[${lines.join(',')}],`
  + `"nextToken":null,"expiresAt":"2026-12-28T09:30:14+08:00"}`;

describe('BI-CB-UI cash & bank report page', () => {
  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting(),
      ...provideTestTranslations('en'), provideNzIcons(APP_ICONS),
      { provide: ANIMATION_MODULE_TYPE, useValue: 'NoopAnimations' },
      { provide: ErpDialogService, useValue: { select: () => of([account]) } },
      { provide: PermissionService, useValue: { has: () => true, hasAny: () => true } }] });
  });
  afterEach(() => TestBed.inject(HttpTestingController).verify());

  it('BI-CB-UI-020 the source column shows the document number with its type, or the translated type without one', () => {
    const fixture = TestBed.createComponent(CashBookPage);
    fixture.detectChanges();
    const view = fixture.componentInstance;
    view.pickAccount(); view.from = '2026-11-01'; view.through = '2026-12-31'; view.load();
    TestBed.inject(HttpTestingController).expectOne(r => r.url === API).flush(page([
      line(1, 'FI', 'CashOpening', 1, null), line(2, 'FI', 'OtherPayment', 1, 'OP2026110001'),
      line(3, 'FI', 'SalesCollection', 6, 'CR2026120006'), line(4, 'GL', 'Manual', 9, null)]));
    fixture.detectChanges();
    const element = fixture.nativeElement as HTMLElement;
    const source = (id: number) => element.querySelector(`[data-testid="bi-cb-source-${id}"]`);
    expect(source(1)?.textContent?.trim()).toBe('Fund account opening');
    expect(source(2)?.querySelector('[translate="no"]')?.textContent).toBe('OP2026110001');
    expect(source(2)?.querySelector('.source-type')?.textContent).toBe('Other payment');
    expect(source(3)?.textContent).toContain('CR2026120006');
    expect(source(3)?.textContent).toContain('Sales collection');
    expect(source(4)?.textContent?.trim()).toBe('GL Manual #9');
    expect(element.textContent).not.toContain('FI OtherPayment #1');
  });
});

type BookOptions = { page?: number; total?: number; ids?: number[]; next?: string; opening?: string; debits?: string; closing?: string; active?: boolean };

/** One page of a book; amounts are raw JSON numbers so that precision beyond a double is exercised. */
const book = (o: BookOptions = {}) => {
  const ids = o.ids ?? [1, 2];
  return `{"companyId":1,"fundAccountId":7,"fundAccountCode":"BANK01","fundAccountName":"Operating Account","fundAccountActive":${o.active ?? true},`
    + `"baseCurrency":"MYR","from":"2026-11-01","through":"2026-12-31","openingEffectiveDate":"2026-10-01","opening":${o.opening ?? '100.5000'},`
    + `"debits":${o.debits ?? '20.0000'},"credits":0,"closing":${o.closing ?? '120.5000'},"pageNumber":${o.page ?? 1},"pageSize":50,"totalRows":${o.total ?? ids.length},`
    + `"lines":[${ids.map(id => `{"journalLineId":${id},"journalId":${60 + id},"businessDate":"2026-11-02","postedAt":"2026-12-24T01:25:48",`
      + `"sourceModule":"FI","sourceType":"OtherPayment","sourceId":${id},"accountCode":"1102","debit":0.0000,"credit":12.3400,"runningBalance":-${id}.5000,"documentNo":null}`).join(',')}],`
    + `"nextToken":${o.next ? `"${o.next}"` : 'null'},"expiresAt":"2026-12-28T09:30:14+08:00"}`;
};
/** Header, opening, `count` movements and closing. */
const file = (count: number) => new Blob(['\uFEFF' + Array.from({ length: count + 3 }, (_, i) => `r${i}`).join('\r\n') + '\r\n']);
const fileHeaders = (count: string, closing = '120.5') => ({ headers: { 'X-Export-Row-Count': count, 'X-Cash-Book-Closing': closing } });

describe('BI-CB-UI cash & bank report behavior (REQ_F4116.4.1)', () => {
  let granted: Set<string>;
  beforeEach(() => { granted = new Set(['BI.CASH_BOOK.VIEW', 'BI.CASH_BOOK.EXPORT', 'CM.CASH_BOOK.VIEW']); });
  afterEach(() => { TestBed.inject(HttpTestingController).verify(); vi.restoreAllMocks(); });

  function open() {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting(),
      ...provideTestTranslations('en'), provideNzIcons(APP_ICONS),
      { provide: ANIMATION_MODULE_TYPE, useValue: 'NoopAnimations' },
      { provide: ErpDialogService, useValue: { select: () => of([account]) } },
      { provide: PermissionService, useValue: { has: (code: string) => granted.has(code), hasAny: (codes: string[]) => codes.some(c => granted.has(c)) } }] });
    const fixture = TestBed.createComponent(CashBookPage);
    fixture.detectChanges();
    const http = TestBed.inject(HttpTestingController);
    const element = fixture.nativeElement as HTMLElement;
    const view = fixture.componentInstance;
    const find = (id: string) => element.querySelector<HTMLElement>(`[data-testid="bi-cb-${id}"]`);
    const text = (id: string) => find(id)?.textContent?.trim().replace(/\s+/g, ' ') ?? null;
    const button = (id: string) => find(id) as HTMLButtonElement;
    const render = () => fixture.detectChanges();
    const read = () => http.expectOne(r => r.url === API);
    const exported = () => http.expectOne(r => r.url === `${API}/export`);
    const rowIds = () => [...element.querySelectorAll('[data-testid^="bi-cb-line-"]')].map(r => r.getAttribute('data-testid')!.slice('bi-cb-line-'.length));
    const run = (body = book()) => {
      view.pickAccount(); view.from = '2026-11-01'; view.through = '2026-12-31'; view.load(); read().flush(body); render();
    };
    return { view, element, find, text, button, render, read, exported, rowIds, run };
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

  it('BI-CB-UI-001 a load freezes a new book and shows the exact opening, totals, closing and movements', () => {
    const { view, read, render, text, find, rowIds, element } = open();
    expect(text('table')).toContain('Choose a fund account and dates');
    view.pickAccount(); view.from = '2026-11-01'; view.through = '2026-12-31'; view.load();
    const req = read();
    expect(query(req)).toBe('fundAccountId=7&from=2026-11-01&through=2026-12-31&pageSize=50');
    req.flush(book({ opening: '999999999999999.9999', debits: '0.0001', closing: '-1000000000000000.0000', active: false })); render();
    expect(text('summary-account')).toBe('BANK01 · Operating Account (Inactive)');
    expect(text('period')).toBe('2026-11-01 – 2026-12-31');
    expect(text('opening-date')).toBe('2026-10-01');
    expect(text('opening')).toBe('999,999,999,999,999.9999 MYR');
    expect(text('debits')).toBe('0.0001 MYR');
    expect(text('closing')).toBe('-1,000,000,000,000,000 MYR');
    expect(find('closing')!.classList).toContain('negative');
    expect(text('total')).toBe('2');
    expect(text('book-note')).toContain('not bank statement balances');
    expect(rowIds()).toEqual(['1', '2']);
    const cells = [...element.querySelectorAll('[data-testid="bi-cb-line-1"] td')].map(c => c.textContent!.trim());
    expect(cells.slice(3)).toEqual(['#61', '1102', '', '12.34', '-1.5 MYR']);
  });

  it('BI-CB-UI-002 a missing account or an invalid range names the reason, clears the old book and sends nothing', () => {
    const { view, run, read, render, text } = open();
    view.from = '2026-11-01'; view.through = '2026-12-31'; view.load(); render();
    expect(text('input-error')).toBe('Choose a fund account first.');
    for (const [from, through] of [['', '2026-12-31'], ['2026-11-01', ''], ['2026-12-31', '2026-12-01'], ['2026-01-01', '2027-01-02'],
      ['2026-02-30', '2026-03-01']]) {
      run();
      view.from = from; view.through = through; view.load(); render();
      expect(text('input-error'), `${from}..${through}`).toBe('Enter a valid date range of 1 to 366 days.');
      expect(text('summary')).toBeNull();
    }
    // 366 days inclusive across a leap day is the longest range accepted.
    view.from = '2028-01-01'; view.through = '2028-12-31'; view.load();
    read().flush(book()); render();
    expect(text('input-error')).toBeNull();
  });

  it('BI-CB-UI-003 next follows the token; previous and an already read page send nothing', () => {
    const { view, run, read, render, text, button, rowIds } = open();
    run(book({ total: 52, next: 'N2' }));
    expect(text('page')).toBe('Page 1 of 2');
    expect(button('previous').disabled).toBe(true);
    view.next();
    const req = read();
    expect(query(req)).toBe('fundAccountId=7&from=2026-11-01&through=2026-12-31&pageSize=50&continuationToken=N2');
    req.flush(book({ page: 2, total: 52, ids: [51, 52] })); render();
    expect(text('page')).toBe('Page 2 of 2');
    expect(rowIds()).toEqual(['51', '52']);
    expect(button('next').disabled).toBe(true);
    view.previous(); render();
    expect(rowIds()).toEqual(['1', '2']);
    view.next(); render();
    expect(rowIds()).toEqual(['51', '52']);
  });

  it('BI-CB-UI-004 an empty period says closing equals opening and shows no pager', () => {
    const { run, text, rowIds } = open();
    run(book({ ids: [], debits: '0', opening: '100.5', closing: '100.5' }));
    expect(text('opening')).toBe(text('closing'));
    expect(text('total')).toBe('0');
    expect(rowIds()).toEqual([]);
    expect(text('table')).toContain('No Posted cash movements in this period');
    expect(text('pager')).toBeNull();
  });

  it('BI-CB-UI-005 each refusal names its cause, never a balance; 500 shows the trace ID', () => {
    const { view, run, read, render, text } = open();
    const cases: [number, object, string][] = [
      [400, {}, ''], [403, {}, ''], [404, {}, 'was not found in the current company'],
      [422, { errorCode: 'FI.CASH_BOOK.OPENING_MISSING' }, 'no Posted opening balance'],
      [422, { errorCode: 'FI.CASH_BOOK.BEFORE_OPENING' }, 'starts before the account'],
      [422, { errorCode: 'FI.CASH_BOOK.UNSUPPORTED_CURRENCY' }, 'not in the company base currency'],
      [422, { errorCode: 'FI.CASH_BOOK.BASE_CURRENCY_MISSING' }, 'base currency is not set up'],
      [422, { errorCode: 'FI.CASH_BOOK.TOO_MANY_ROWS' }, 'too many movements'],
      [422, { errorCode: 'FI.CASH_BOOK.OVERFLOW' }, 'too large to total safely'],
      [422, { errorCode: 'FI.CASH_BOOK.SOURCE_INCOMPLETE' }, 'incomplete or does not match the ledger'],
      [422, { errorCode: 'FI.NEW_REASON' }, 'incomplete or does not match the ledger'],
      [500, { errorCode: 'COMMON.INTERNAL', traceId: 'cb-trace-500' }, 'cb-trace-500']];
    run();
    for (const [status, body, message] of cases) {
      view.load(); fail(read(), status, body); render();
      expect(text('error'), JSON.stringify(body)).toBeTruthy();
      expect(text('error')).toContain(message);
      expect(text('error')).not.toMatch(/layout\.|common\.|errors\./);
      expect(text('summary')).toBeNull();
      expect(text('table')).toContain('No report is shown');
    }
    view.load(); read().error(new ProgressEvent('error')); render();
    expect(text('error')).toBeTruthy();
    expect(view.loading()).toBe(false);
  });

  it('BI-CB-UI-006 an expired set hides every page; load again freezes a new book without a token', () => {
    const { view, run, read, render, text, rowIds } = open();
    run(book({ total: 52, next: 'N2' }));
    view.next(); fail(read(), 409); render();
    expect(text('error')).toContain('The frozen report has expired');
    expect(text('summary')).toBeNull();
    expect(rowIds()).toEqual([]);
    view.reopen();
    const req = read();
    expect(query(req)).toBe('fundAccountId=7&from=2026-11-01&through=2026-12-31&pageSize=50');
    req.flush(book()); render();
    expect(text('error')).toBeNull();
    expect(rowIds()).toEqual(['1', '2']);
  });

  it('BI-CB-UI-007 a next page refused for access or source reasons hides the rows already shown; a 500 keeps them', () => {
    const { view, run, read, render, text, rowIds } = open();
    for (const status of [400, 403, 404, 422]) {
      run(book({ total: 52, next: 'N2' }));
      view.next(); fail(read(), status); render();
      expect(text('error'), String(status)).toBeTruthy();
      expect(rowIds(), String(status)).toEqual([]);
      expect(text('summary'), String(status)).toBeNull();
    }
    run(book({ total: 52, next: 'N2' }));
    view.next(); fail(read(), 500); render();
    expect(text('error')).toBeTruthy();
    expect(rowIds()).toEqual(['1', '2']);
  });

  it('BI-CB-UI-008 export downloads only a complete file and warns when its cutoff is newer', async () => {
    const saved = downloads();
    const { view, run, exported, render, text } = open();
    run();
    view.exportCsv();
    const req = exported();
    expect(query(req)).toBe('fundAccountId=7&from=2026-11-01&through=2026-12-31');
    req.flush(file(2), fileHeaders('2', '120.5000'));
    await vi.waitFor(() => expect(saved).toEqual(['cash-book-7-20261101-20261231.csv']));
    render();
    expect(text('notice')).toBe('Exported 2 movements with opening and closing rows.');
    view.exportCsv(); exported().flush(file(3), fileHeaders('3', '130'));
    await vi.waitFor(() => expect(saved).toHaveLength(2));
    render();
    expect(text('notice')).toContain('newer cutoff than the screen');
    for (const headers of [fileHeaders('3'), fileHeaders('-1'), fileHeaders('2', 'x'), { headers: {} }]) {
      view.exportCsv(); exported().flush(file(2), headers);
      await vi.waitFor(() => expect(view.exporting()).toBe(false));
      render();
      expect(text('error')).toContain('The export file was incomplete');
      expect(text('notice')).toBeNull();
    }
    expect(saved).toHaveLength(2);
  });

  it('BI-CB-UI-009 turning the page during an export still delivers the file and frees the button', async () => {
    const saved = downloads();
    const { view, run, read, exported, render, button, text } = open();
    run(book({ total: 52, next: 'N2' }));
    view.exportCsv();
    const req = exported();
    view.next(); read().flush(book({ page: 2, total: 52, ids: [51, 52] }));
    req.flush(file(52), fileHeaders('52'));
    await vi.waitFor(() => expect(view.exporting()).toBe(false));
    render();
    expect(saved).toEqual(['cash-book-7-20261101-20261231.csv']);
    expect(text('notice')).toContain('Exported 52 movements');
    expect(button('export').disabled).toBe(false);
  });

  it('BI-CB-UI-010 a set that expires during an export drops the late file and frees the button', async () => {
    const saved = downloads();
    const { view, run, read, exported, render, button, text } = open();
    run(book({ total: 52, next: 'N2' }));
    view.exportCsv();
    const late = exported();
    view.next(); fail(read(), 409);
    view.reopen(); read().flush(book());
    if (!late.cancelled) late.flush(file(52), fileHeaders('52'));
    await new Promise(resolve => setTimeout(resolve, 20));
    render();
    expect(saved).toEqual([]);
    expect(text('notice')).toBeNull();
    expect(button('export').disabled).toBe(false);
  });

  it('BI-CB-UI-011 a refused export keeps the book on screen and downloads nothing', async () => {
    const saved = downloads();
    const { view, run, exported, render, text, rowIds } = open();
    run();
    for (const [status, code, message] of [[409, 'FI.CASH_BOOK.MANIFEST_EXPIRED', 'did not add up'], [422, 'BI.REPORT.EXPORT_TOO_LARGE', 'more than 10,000'],
      [422, 'BI.REPORT.SOURCE_INCONSISTENT', 'did not add up'], [403, 'COMMON.PERMISSION.DENIED', '']] as const) {
      view.exportCsv(); fail(exported(), status, { errorCode: code });
      await vi.waitFor(() => expect(view.exporting()).toBe(false));
      render();
      expect(text('error')).toBeTruthy();
      expect(text('error')).toContain(message);
      expect(text('reopen')).toBeNull();
      expect(rowIds()).toEqual(['1', '2']);
    }
    expect(saved).toEqual([]);
  });

  it('BI-CB-UI-012 without the export grant the button is disabled with a reason and nothing is sent', () => {
    granted.delete('BI.CASH_BOOK.EXPORT');
    const { view, run, button, text } = open();
    run();
    expect(button('export').disabled).toBe(true);
    expect(button('export').getAttribute('aria-describedby')).toBe('bi-cb-export-reason');
    expect(text('export-reason')).toBe('Export needs the cash & bank report export permission.');
    view.exportCsv();
  });

  it('BI-CB-UI-013 a criteria or company change cancels the read and clears the account and rows', () => {
    const { view, run, read, render, rowIds, text } = open();
    const company = TestBed.inject(CompanyContextService);
    company.setCompanies([{ id: 1, code: 'TW01', name: 'Taipei' }, { id: 2, code: 'HK01', name: 'Hong Kong' }]);
    company.select(1); render();
    run();
    view.load();
    const late = read();
    view.clear(); render();
    expect(late.cancelled).toBe(true);
    expect(view.loading()).toBe(false);
    run();
    company.select(2); render();
    expect(view.account()).toBeNull();
    expect(rowIds()).toEqual([]);
    expect(text('summary')).toBeNull();
  });
});
