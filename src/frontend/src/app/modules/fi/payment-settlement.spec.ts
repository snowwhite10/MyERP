import { HttpErrorResponse, HttpRequest, provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ANIMATION_MODULE_TYPE, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { LocationStrategy } from '@angular/common';
import { ActivatedRoute, convertToParamMap, provideRouter, Router } from '@angular/router';
import { provideNzIcons } from 'ng-zorro-antd/icon';
import { of } from 'rxjs';
import enErrors from '../../../../public/i18n/en/errors.json';
import enFi from '../../../../public/i18n/en/fi.json';
import enLayout from '../../../../public/i18n/en/layout.json';
import hansErrors from '../../../../public/i18n/zh-Hans/errors.json';
import hansFi from '../../../../public/i18n/zh-Hans/fi.json';
import hansLayout from '../../../../public/i18n/zh-Hans/layout.json';
import hantErrors from '../../../../public/i18n/zh-Hant/errors.json';
import hantFi from '../../../../public/i18n/zh-Hant/fi.json';
import hantLayout from '../../../../public/i18n/zh-Hant/layout.json';
import { provideTestTranslations } from '../../../testing/i18n-fixtures';
import { PermissionService } from '../../core/auth/permission.service';
import { CompanyContextService } from '../../core/company/company-context.service';
import { APP_ICONS } from '../../core/icons';
import { MAIN_MENU } from '../../layout/menu';
import { ErpDialogService } from '../../shared/dialogs/dialog.service';
import { AP_ROUTES } from './ap.routes';
import { PaymentSettlementPage } from './payment-settlement-page';
import {
  PAYMENT_SETTLEMENT_ERROR_CODES, PAYMENT_SETTLEMENT_LINE_REASONS, paymentSettlementLineErrors, paymentSettlementLineReasonKey,
  PaymentSettlementService,
} from './payment-settlement.service';

const API = '/api/v1/ap/payment-settlements';
const row = (id: number, status: string, over: object = {}) => ({ id, documentNo: `PS2026120${id}`, supplierId: 7, supplierCode: 'S001',
  supplierName: 'Supply Co', businessDate: '2026-12-09', currency: 'TWD', paymentId: 40 + id, paymentDocumentNo: `PP2026120${id}`,
  totalAmount: 500.25, lineCount: 2, status, version: 1, journalId: status === 'Posted' ? 900 + id : null, ...over });
const page = (...rows: object[]) => JSON.stringify({ items: rows, totalCount: rows.length, page: 1, pageSize: 20 });
const lineError = (status: number, lineErrors: unknown) => new HttpErrorResponse({ status,
  error: { status, errorCode: 'FI.PAYMENT_SETTLEMENT.ALLOCATION_INVALID', lineErrors } });

describe('FI-PSET-UI payment write-off rules', () => {
  it('FI-PSET-UI-U01 422 lineErrors are read in line order; malformed entries, other statuses and missing arrays give none', () => {
    expect(paymentSettlementLineErrors(lineError(422, [
      { line: 2, payableId: 12, reason: 'FI.PAYMENT_SETTLEMENT.LINE.EXCEEDS_OPEN' },
      { line: 1, payableId: 10, reason: 'FI.PAYMENT_SETTLEMENT.LINE.PAYABLE_NOT_FOUND' },
      { line: 'x', payableId: 11, reason: 'A' }, null, { line: 3, receivableId: 11, reason: 'A' },
    ]))).toEqual([
      { line: 1, payableId: 10, reason: 'FI.PAYMENT_SETTLEMENT.LINE.PAYABLE_NOT_FOUND' },
      { line: 2, payableId: 12, reason: 'FI.PAYMENT_SETTLEMENT.LINE.EXCEEDS_OPEN' },
    ]);
    expect(paymentSettlementLineErrors(lineError(409, [{ line: 1, payableId: 1, reason: 'r' }]))).toEqual([]);
    expect(paymentSettlementLineErrors(lineError(422, 'nope'))).toEqual([]);
    expect(paymentSettlementLineErrors(new Error('x'))).toEqual([]);
    expect(paymentSettlementLineReasonKey('FI.PAYMENT_SETTLEMENT.LINE.EXCEEDS_OPEN')).toBe('errors.FI.PAYMENT_SETTLEMENT.LINE.EXCEEDS_OPEN');
    expect(paymentSettlementLineReasonKey('FI.PAYMENT_SETTLEMENT.LINE.NEW')).toBe('fi.paymentSettlement.lineReasonUnknown');
  });

  it('FI-PSET-UI-U02 every whitelisted code, line reason, menu label and screen text exists in all three languages', () => {
    const at = (tree: unknown, path: string) => path.split('.').reduce<unknown>((node, key) => (node as Record<string, unknown>)?.[key], tree);
    for (const errors of [enErrors, hantErrors, hansErrors])
      for (const code of [...PAYMENT_SETTLEMENT_ERROR_CODES, ...PAYMENT_SETTLEMENT_LINE_REASONS]) expect(typeof at(errors, code), code).toBe('string');
    for (const layout of [enLayout, hantLayout, hansLayout]) expect(typeof layout.menu.paymentSettlements).toBe('string');
    const keys = (node: object, prefix = ''): string[] => Object.entries(node).flatMap(([k, v]) =>
      typeof v === 'object' ? keys(v, `${prefix}${k}.`) : [`${prefix}${k}`]);
    const en = keys(enFi.paymentSettlement).sort();
    expect(keys(hantFi.paymentSettlement).sort()).toEqual(en);
    expect(keys(hansFi.paymentSettlement).sort()).toEqual(en);
  });

  it('FI-PSET-UI-U03 routes: list needs VIEW, create CREATE, edit EDIT (both guard unsaved changes); the menu entry needs VIEW', () => {
    const routes = AP_ROUTES.filter(r => r.path?.startsWith('payment-settlements'));
    expect(routes.map(r => r.path)).toEqual(['payment-settlements', 'payment-settlements/new', 'payment-settlements/:id/edit']);
    expect(routes[0].canDeactivate).toBeUndefined();
    for (const route of routes.slice(1)) expect(route.canDeactivate?.length).toBe(1);
    const entry = MAIN_MENU.flatMap(m => m.children ?? []).find(m => m.route === '/ap/payment-settlements');
    expect(entry?.permission).toBe('AP.SETTLEMENT.VIEW');
  });

  it('FI-PSET-UI-U04 list parameters are trimmed and only sent when set; amounts stay exact text', () => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    const api = TestBed.inject(PaymentSettlementService);
    const http = TestBed.inject(HttpTestingController);
    let total = '';
    api.list({ page: 2, pageSize: 50, keyword: ' PS1 ', status: '', from: '2026-12-01', supplierId: 7, paymentId: null })
      .subscribe(r => total = r.items[0].totalAmount);
    const request = http.expectOne(r => r.url === API);
    expect(request.request.params.keys().sort()).toEqual(['from', 'keyword', 'page', 'pageSize', 'supplierId']);
    expect(request.request.params.get('keyword')).toBe('PS1');
    request.flush('{"items":[{"totalAmount":999999999999999.9999}],"totalCount":1,"page":2,"pageSize":50}');
    expect(total).toBe('999999999999999.9999');
    http.verify();
  });
});

describe('FI-PSET-UI payment write-off list', () => {
  let granted: Set<string>;
  const company = signal<{ id: number } | null>({ id: 1 });
  let confirm: ReturnType<typeof vi.fn>;
  beforeEach(() => {
    granted = new Set(['AP.SETTLEMENT.VIEW', 'AP.SETTLEMENT.CREATE', 'AP.SETTLEMENT.EDIT', 'AP.SETTLEMENT.DELETE', 'AP.SETTLEMENT.SUBMIT']);
    company.set({ id: 1 });
    confirm = vi.fn().mockReturnValue(of(true));
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter([]),
      ...provideTestTranslations('en'), provideNzIcons(APP_ICONS), { provide: ANIMATION_MODULE_TYPE, useValue: 'NoopAnimations' },
      { provide: CompanyContextService, useValue: { current: company } },
      { provide: ErpDialogService, useValue: { confirm } },
      { provide: PermissionService, useValue: { has: (code: string) => granted.has(code), hasAny: (codes: string[]) => codes.some(c => granted.has(c)) } }] });
  });
  afterEach(() => TestBed.inject(HttpTestingController).verify());

  const isList = (r: HttpRequest<unknown>) => r.url === API && r.method === 'GET';
  const seeded = () => page(row(1, 'Draft'), row(2, 'Pending'), row(3, 'Posted', { totalAmount: 'BIG', paymentDocumentNo: null }), row(4, 'Rejected'))
    .replace('"totalAmount":"BIG"', '"totalAmount":999999999999999.9999');
  function create(body = seeded()) {
    const fixture = TestBed.createComponent(PaymentSettlementPage);
    TestBed.tick();
    const http = TestBed.inject(HttpTestingController);
    http.expectOne(isList).flush(body);
    fixture.detectChanges();
    const element = fixture.nativeElement as HTMLElement;
    const by = (id: string) => element.querySelector<HTMLElement>(`[data-testid="${id}"]`);
    const text = (id: string) => by(id)?.textContent?.replace(/\s+/g, ' ').trim() ?? null;
    return { fixture, http, element, by, text, view: fixture.componentInstance };
  }

  it('FI-PSET-UI-001 rows show exact totals, payment number (or ID), journal or "not posted" and only the actions each state allows', () => {
    const { by, text } = create();
    expect(text('fi-pset-total-3')).toBe('999,999,999,999,999.9999 TWD');
    expect(text('fi-pset-payment-1')).toBe('PP20261201');
    expect(text('fi-pset-payment-3')).toBe('#43');
    expect(text('fi-pset-journal-3')).toBe('#903');
    expect(text('fi-pset-journal-1')).toBe('Not posted yet');
    expect(text('fi-pset-status-2')).toBe('Pending approval');
    expect(text('fi-pset-row-1')).toContain('S001 · Supply Co');
    for (const id of ['fi-pset-submit-1', 'fi-pset-edit-1', 'fi-pset-delete-1', 'fi-pset-withdraw-2', 'fi-pset-submit-4', 'fi-pset-edit-4', 'fi-pset-delete-4'])
      expect(by(id), id).not.toBeNull();
    for (const id of ['fi-pset-submit-2', 'fi-pset-edit-2', 'fi-pset-delete-2', 'fi-pset-submit-3', 'fi-pset-withdraw-3', 'fi-pset-delete-3',
      'fi-pset-edit-3', 'fi-pset-withdraw-1', 'fi-pset-withdraw-4'])
      expect(by(id), id).toBeNull();
    expect(by('fi-pset-new')?.getAttribute('href')).toBe('/new');
    expect(by('fi-pset-edit-1')?.getAttribute('href')).toBe('/1/edit');
  });

  it('FI-PSET-UI-002 view-only users see no New button and no row actions; payment permissions grant nothing here', () => {
    granted = new Set(['AP.SETTLEMENT.VIEW', 'AP.PAYMENT.SUBMIT', 'AP.PAYMENT.DELETE', 'AP.PAYMENT.CREATE']);
    const { element, by } = create();
    expect(by('fi-pset-new')).toBeNull();
    expect(element.querySelectorAll('td.actions button, td.actions a').length).toBe(0);
  });

  it('FI-PSET-UI-003 filters go to the server; empty and search-empty differ; a reversed range is refused without a request', () => {
    const { element, view, fixture, http } = create(page());
    expect(element.textContent).toContain('No payment write-offs yet.');
    view.keyword = ' PS01 '; view.status = 'Posted'; view.from = '2026-12-01'; view.to = '2026-12-31'; view.search();
    const request = http.expectOne(isList);
    expect(['keyword', 'status', 'from', 'to'].map(k => request.request.params.get(k))).toEqual(['PS01', 'Posted', '2026-12-01', '2026-12-31']);
    request.flush(page());
    fixture.detectChanges();
    expect(element.textContent).toContain('No write-offs match these filters.');
    view.from = '2026-12-31'; view.to = '2026-12-01'; view.search(); fixture.detectChanges();
    expect(element.querySelector('[data-testid="fi-pset-range-error"]')).not.toBeNull();
    http.expectNone(isList);
    view.reset();
    const cleared = http.expectOne(isList).request.params;
    expect(cleared.keys().sort()).toEqual(['page', 'pageSize', 'sort']);
    expect(cleared.get('sort')).toBe('-businessDate');
  });

  it('FI-PSET-UI-004 submit that posts at once states the journal, each payable reduction and the payment unapplied left', () => {
    const { by, text, http, fixture } = create();
    by('fi-pset-submit-1')!.click();
    const submit = http.expectOne(r => r.url === `${API}/1/submit`);
    expect(submit.request.body).toEqual({ version: 1 });
    submit.flush('{"id":1,"documentNo":"PS20261201","status":"Posted","version":3,'
      + '"approval":{"instanceId":9,"status":"Approved","currentStepNo":null,"stepCount":0},'
      + '"posting":{"companyId":1,"settlementId":1,"baseCurrency":"TWD","totalAmount":123456789012345.6789,"paymentUnappliedAmount":0.0001,'
      + '"journalId":77,"allocations":[{"payableId":10,"amount":123456789012344.6789,"payableOpenBaseAmount":0},'
      + '{"payableId":11,"amount":1,"payableOpenBaseAmount":2.5}]}}');
    http.expectOne(isList).flush(page(row(1, 'Posted', { version: 3, journalId: 77 })));
    fixture.detectChanges();
    expect(by('fi-pset-notice')!.getAttribute('data-type')).toBe('success');
    expect(text('fi-pset-notice')).toBe('Write-off PS20261201 was approved and posted (journal #77): 123,456,789,012,345.6789 TWD applied to 2 payable(s). '
      + 'Payment PP20261201 has 0.0001 TWD unapplied left.');
    expect(text('fi-pset-reduction-10')).toBe('Payable #10: reduced by 123,456,789,012,344.6789, open now 0');
    expect(text('fi-pset-reduction-11')).toBe('Payable #11: reduced by 1, open now 2.5');
    expect(text('fi-pset-journal-1')).toBe('#77');
    // Closing the notice also closes the reductions so they never outlive the message they belong to.
    by('fi-pset-notice')!.querySelector<HTMLElement>('.ant-alert-close-icon')!.click(); fixture.detectChanges();
    expect(by('fi-pset-reductions')).toBeNull();
  });

  it('FI-PSET-UI-005 submit to a pending approval says no payable was reduced; withdraw and delete name the document; delete asks first', () => {
    const { by, text, http, fixture } = create();
    by('fi-pset-submit-1')!.click();
    http.expectOne(`${API}/1/submit`).flush(JSON.stringify({ id: 1, documentNo: 'PS20261201', status: 'Pending', version: 2,
      approval: { instanceId: 9, status: 'Pending', currentStepNo: 1, stepCount: 1 }, posting: null }));
    http.expectOne(isList).flush(page(row(1, 'Pending', { version: 2 })));
    fixture.detectChanges();
    expect(text('fi-pset-notice')).toBe('Write-off PS20261201 was submitted and is waiting for approval. No payable has been reduced yet.');
    expect(by('fi-pset-reductions')).toBeNull();
    by('fi-pset-withdraw-1')!.click();
    const withdraw = http.expectOne(`${API}/1/withdraw`);
    expect(withdraw.request.body).toEqual({ version: 2 });
    withdraw.flush(JSON.stringify({ id: 1, documentNo: 'PS20261201', status: 'Draft', version: 3,
      approval: { instanceId: 9, status: 'Cancelled', currentStepNo: null, stepCount: 1 }, posting: null }));
    http.expectOne(isList).flush(page(row(1, 'Draft', { version: 3 })));
    fixture.detectChanges();
    expect(text('fi-pset-notice')).toBe('Write-off PS20261201 was withdrawn and is a draft again.');
    by('fi-pset-delete-1')!.click();
    expect(confirm).toHaveBeenCalledWith(expect.objectContaining({ danger: true, params: { no: 'PS20261201' } }));
    const remove = http.expectOne(r => r.url === `${API}/1` && r.method === 'DELETE');
    expect(remove.request.params.get('version')).toBe('3');
    remove.flush(null, { status: 204, statusText: 'No Content' });
    http.expectOne(isList).flush(page());
    fixture.detectChanges();
    expect(text('fi-pset-notice')).toBe('Write-off PS20261201 was deleted.');
  });

  it('FI-PSET-UI-006 a cancelled delete sends nothing', () => {
    confirm.mockReturnValue(of(false));
    const { by, http } = create();
    by('fi-pset-delete-4')!.click();
    http.expectNone(r => r.method === 'DELETE');
  });

  it('FI-PSET-UI-007 a refused submit names every bad line and its reason, shows no success and re-reads the list', () => {
    const { by, text, http, fixture } = create();
    by('fi-pset-submit-1')!.click();
    http.expectOne(`${API}/1/submit`).flush(JSON.stringify({ status: 422, errorCode: 'FI.PAYMENT_SETTLEMENT.ALLOCATION_INVALID', lineErrors: [
      { line: 2, payableId: 11, reason: 'FI.PAYMENT_SETTLEMENT.LINE.EXCEEDS_OPEN' },
      { line: 1, payableId: 10, reason: 'FI.PAYMENT_SETTLEMENT.LINE.PAYABLE_AFTER_SETTLEMENT' }] }),
    { status: 422, statusText: 'Unprocessable' });
    http.expectOne(isList).flush(seeded());
    fixture.detectChanges();
    expect(by('fi-pset-notice')).toBeNull();
    expect(text('fi-pset-error')).toContain('Some lines cannot be written off. Nothing was saved or applied');
    expect(text('fi-pset-line-error-1')).toBe('Line 1 (payable #10): the payable was posted after the write-off date.');
    expect(text('fi-pset-line-error-2')).toContain("more than the payable's current open amount");
    // A failed detail read for the invoice labels keeps the payable IDs and adds no error.
    http.expectOne(r => r.url === `${API}/1` && r.method === 'GET').flush('gone', { status: 404, statusText: 'Not Found' });
    fixture.detectChanges();
    expect(text('fi-pset-line-error-1')).toContain('(payable #10)');
    expect(text('fi-pset-error')).toContain('Some lines cannot be written off');
    // An immediate approval refused by posting (balances used meanwhile) keeps its posting code and line reasons.
    by('fi-pset-submit-1')!.click();
    http.expectOne(`${API}/1/submit`).flush(JSON.stringify({ status: 422, errorCode: 'FI.PAYMENT_WRITEOFF_POSTING.ALLOCATION_INVALID',
      lineErrors: [{ line: 1, payableId: 10, reason: 'FI.PAYMENT_SETTLEMENT.LINE.EXCEEDS_OPEN' }] }), { status: 422, statusText: 'x' });
    http.expectOne(isList).flush(seeded());
    fixture.detectChanges();
    expect(text('fi-pset-error')).toContain('No payable was reduced');
    expect(by('fi-pset-line-error-2')).toBeNull();
    http.expectOne(r => r.url === `${API}/1` && r.method === 'GET')
      .flush(JSON.stringify({ lines: [{ payableId: 10, sourceDocumentNo: 'PI2026120010' }] }));
    fixture.detectChanges();
    expect(text('fi-pset-line-error-1')).toContain('(payable PI2026120010)');
    by('fi-pset-submit-1')!.click();
    http.expectOne(`${API}/1/submit`).flush(JSON.stringify({ status: 422, errorCode: 'FI.PAYMENT_WRITEOFF_POSTING.MAPPING_MISSING' }),
      { status: 422, statusText: 'Unprocessable' });
    http.expectOne(isList).flush(seeded());
    fixture.detectChanges();
    expect(text('fi-pset-error')).toContain('Payment accounts are not set up');
    expect(by('fi-pset-line-errors')).toBeNull();
  });

  it('FI-SETLBL-005/008 refusal labels: an unknown ID stays #id; a new search or a company switch ignores a late label read', () => {
    const { by, text, http, fixture, view } = create();
    const refused = () => {
      by('fi-pset-submit-1')!.click();
      http.expectOne(`${API}/1/submit`).flush(JSON.stringify({ status: 422, errorCode: 'FI.PAYMENT_SETTLEMENT.ALLOCATION_INVALID', lineErrors: [
        { line: 1, payableId: 10, reason: 'FI.PAYMENT_SETTLEMENT.LINE.EXCEEDS_OPEN' }, { line: 2, payableId: 99, reason: 'FI.PAYMENT_SETTLEMENT.LINE.EXCEEDS_OPEN' }] }),
      { status: 422, statusText: 'x' });
      http.expectOne(isList).flush(seeded()); fixture.detectChanges();
      return http.expectOne(r => r.url === `${API}/1` && r.method === 'GET');
    };
    const labels = JSON.stringify({ lines: [{ payableId: 10, sourceDocumentNo: 'NO-10' }] });
    refused().flush(labels); fixture.detectChanges();
    expect(text('fi-pset-line-error-1')).toContain('NO-10');
    expect(text('fi-pset-line-error-2')).toContain('#99');

    const beforeSearch = refused();
    view.search(); http.expectOne(isList).flush(seeded());
    beforeSearch.flush(labels); fixture.detectChanges();
    expect(by('fi-pset-line-errors')).toBeNull();
    expect(view.errorLineLabels()).toEqual({});

    const beforeSwitch = refused();
    company.set({ id: 2 }); TestBed.tick();
    http.expectOne(isList).flush(page(row(1, 'Draft')));
    beforeSwitch.flush(labels); fixture.detectChanges();
    expect(by('fi-pset-line-errors')).toBeNull();
    // The same line ID refused in the other company is not given the former company's number.
    refused().flush(JSON.stringify({ lines: [{ payableId: 10, sourceDocumentNo: null }] })); fixture.detectChanges();
    expect(text('fi-pset-line-error-1')).toContain('#10');
    expect(fixture.nativeElement.textContent).not.toContain('NO-10');
  });

  it('FI-PSET-UI-008 a stale row (409) and a status change (422) show the reason and the current list', () => {
    const { by, text, http, fixture } = create();
    by('fi-pset-delete-4')!.click();
    http.expectOne(r => r.url === `${API}/4` && r.method === 'DELETE')
      .flush({ status: 409, errorCode: 'COMMON.CONCURRENCY.CONFLICT' }, { status: 409, statusText: 'Conflict' });
    http.expectOne(isList).flush(seeded());
    fixture.detectChanges();
    expect(text('fi-pset-error')).toContain('Someone else changed this record');
    by('fi-pset-submit-1')!.click();
    http.expectOne(`${API}/1/submit`).flush(JSON.stringify({ status: 422, errorCode: 'FI.PAYMENT_SETTLEMENT.INVALID_STATUS' }),
      { status: 422, statusText: 'Unprocessable' });
    http.expectOne(isList).flush(page(row(1, 'Pending', { version: 2 })));
    fixture.detectChanges();
    expect(text('fi-pset-error')).toContain('its status has changed');
    expect(text('fi-pset-status-1')).toBe('Pending approval');
  });

  it('FI-PSET-UI-009 a 500 on read shows the trace ID; the posted detail shows lines, open amounts, journal and payment balance', () => {
    const { by, text, http, fixture, view } = create();
    view.search();
    http.expectOne(isList).flush(JSON.stringify({ traceId: 'trace-pset-500' }), { status: 500, statusText: 'Server Error' });
    fixture.detectChanges();
    expect(text('fi-pset-error')).toContain('trace-pset-500');
    expect(text('fi-pset-table')).toContain('The list could not be loaded');
    expect(text('fi-pset-table')).not.toContain('No payment write-offs yet.');
    view.search();
    http.expectOne(isList).flush(page(row(3, 'Posted')));
    fixture.detectChanges();
    expect(by('fi-pset-error')).toBeNull();
    by('fi-pset-view-3')!.click();
    http.expectOne(`${API}/3`).flush('{"id":3,"documentNo":"PS20261203","supplierId":7,"supplierCode":"S001","supplierName":"Supply Co",'
      + '"businessDate":"2026-12-09","currency":"TWD","paymentId":43,"paymentDocumentNo":"PP20261203","paymentUnappliedAmount":0.5,'
      + '"totalAmount":999999999999999.9999,"remark":null,"status":"Posted","version":3,'
      + '"lines":[{"lineNo":1,"payableId":10,"amount":999999999999999.9998,"payableOpenAmount":0},'
      + '{"lineNo":2,"payableId":11,"amount":0.0001,"payableOpenAmount":12.3}]}');
    fixture.detectChanges();
    expect(text('fi-pset-state-hint')).toContain('applied to the payables');
    expect(text('fi-pset-detail-total')).toBe('999,999,999,999,999.9999 TWD');
    expect(text('fi-pset-detail-unapplied')).toBe('0.5 TWD');
    expect(text('fi-pset-detail-journal')).toBe('#903');
    expect(text('fi-pset-line-amount-1')).toBe('999,999,999,999,999.9998');
    expect(text('fi-pset-line-open-1')).toBe('0');
    expect(text('fi-pset-line-open-2')).toBe('12.3');
    expect(text('fi-pset-detail')).toContain('after this write-off');
    by('fi-pset-detail-close')!.click(); fixture.detectChanges();
    expect(by('fi-pset-detail')).toBeNull();
  });

  it('FI-PSET-UI-010 a draft detail says nothing is applied and its payment may be unposted; company switch reloads and drops the detail', () => {
    const { text, by, http, fixture, view } = create();
    by('fi-pset-view-1')!.click();
    http.expectOne(`${API}/1`).flush(JSON.stringify({ ...row(1, 'Draft'), paymentUnappliedAmount: null, remark: 'r', lines: [] }));
    fixture.detectChanges();
    expect(text('fi-pset-detail-unapplied')).toBe('Payment not posted');
    expect(text('fi-pset-detail-journal')).toBe('Not posted yet');
    expect(text('fi-pset-state-hint')).toContain('Nothing has been applied yet');
    company.set({ id: 2 });
    TestBed.tick();
    http.expectOne(isList).flush(page());
    fixture.detectChanges();
    expect(view.detail()).toBeNull();
  });
});

describe('FI-PSET-UI payment write-off list URL state (WU-FI-006c5b)', () => {
  let query: Record<string, string>;
  const navigate = vi.fn((_commands: unknown[], _extras: { queryParams: Record<string, unknown> }) => Promise.resolve(true));
  const company = signal<{ id: number } | null>({ id: 1 });
  beforeEach(() => {
    query = {}; navigate.mockClear(); company.set({ id: 1 });
    const granted = new Set(['AP.SETTLEMENT.VIEW', 'AP.SETTLEMENT.EDIT']);
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting(),
      ...provideTestTranslations('en'), provideNzIcons(APP_ICONS), { provide: ANIMATION_MODULE_TYPE, useValue: 'NoopAnimations' },
      { provide: ActivatedRoute, useFactory: () => ({ snapshot: { queryParamMap: convertToParamMap(query) } }) },
      { provide: Router, useValue: { navigate, currentNavigation: () => null,
        createUrlTree: (commands: unknown[], options?: { queryParams?: Record<string, unknown> }) => options?.queryParams ?? { commands },
        serializeUrl: (params: Record<string, unknown>) => '/ap/payment-settlements?' + new URLSearchParams(Object.entries(params)
          .filter(([, value]) => value !== null && typeof value !== 'object').map(([key, value]) => [key, String(value)])).toString(),
        events: of(), isActive: () => false } },
      { provide: LocationStrategy, useValue: { prepareExternalUrl: (url: string) => url } },
      { provide: CompanyContextService, useValue: { current: company } },
      { provide: ErpDialogService, useValue: { confirm: vi.fn() } },
      { provide: PermissionService, useValue: { has: (code: string) => granted.has(code), hasAny: (codes: string[]) => codes.some(c => granted.has(c)) } }] });
  });
  afterEach(() => TestBed.inject(HttpTestingController).verify());
  const isList = (r: HttpRequest<unknown>) => r.url === API && r.method === 'GET';
  const lastQuery = () => navigate.mock.calls.at(-1)![1].queryParams;
  const params = (r: HttpRequest<unknown>) => ['keyword', 'status', 'from', 'to', 'page', 'pageSize', 'sort'].map(key => r.params.get(key));
  const detailOf = (id: number, status: string) => JSON.stringify({ ...row(id, status), paymentUnappliedAmount: null, remark: null, lines: [] });
  function start() {
    const fixture = TestBed.createComponent(PaymentSettlementPage);
    TestBed.tick();
    const http = TestBed.inject(HttpTestingController);
    return { fixture, http, view: fixture.componentInstance, first: http.expectOne(isList) };
  }

  it('FI-PSET-UI-020 restores keyword, status, dates, page, size and sort from a shared link into the first request', async () => {
    query = { keyword: ' PS-7 ', status: 'Posted', from: '2026-12-01', to: '2026-12-31', page: '3', pageSize: '50', sort: 'totalAmount' };
    const { fixture, first, view } = start();
    expect(params(first.request)).toEqual(['PS-7', 'Posted', '2026-12-01', '2026-12-31', '3', '50', 'totalAmount']);
    first.flush(page(row(1, 'Posted')).replace('"totalCount":1', '"totalCount":120'));
    fixture.detectChanges(); await fixture.whenStable();
    const element = fixture.nativeElement as HTMLElement;
    expect(element.querySelector<HTMLInputElement>('[data-testid="fi-pset-keyword"]')!.value).toBe('PS-7');
    expect(element.querySelector<HTMLSelectElement>('[data-testid="fi-pset-status-filter"]')!.value).toBe('Posted');
    expect(element.querySelector('th[nzcolumnkey="totalAmount"]')?.className).toContain('ant-table-column-sort');
    expect(element.querySelector('th[nzcolumnkey="businessDate"]')?.className).not.toContain('ant-table-column-sort');
    expect([view.keyword, view.status, view.from, view.to, view.page(), view.pageSize(), view.sort()])
      .toEqual(['PS-7', 'Posted', '2026-12-01', '2026-12-31', 3, 50, 'totalAmount']);
    expect(view.filtered()).toBe(true);
  });

  it('FI-PSET-UI-021 invalid URL values (incl. the transient Approved state) fall back to defaults without an error', () => {
    query = { keyword: 'x'.repeat(51), status: 'Approved', from: '2026-02-30', to: 'bad', page: '-2', pageSize: '33', sort: 'supplier' };
    const { first, view } = start();
    expect(params(first.request)).toEqual([null, null, null, null, '1', '20', '-businessDate']);
    first.flush(page());
    expect([view.error(), view.rangeInvalid(), view.filtered()]).toEqual([null, false, false]);
  });

  it('FI-PSET-UI-021 a reversed date range in the URL is dropped instead of blocking the list', () => {
    query = { from: '2026-12-31', to: '2026-12-01', status: 'Draft' };
    const { first, view } = start();
    expect(params(first.request).slice(0, 4)).toEqual([null, 'Draft', null, null]);
    first.flush(page());
    expect(view.rangeInvalid()).toBe(false);
  });

  it('FI-PSET-UI-022 search writes the submitted filters to the URL, omits defaults and resets to page 1', () => {
    query = { page: '2' };
    const { first, http, view } = start();
    first.flush(page());
    view.keyword = '  PS01 '; view.status = 'Pending'; view.from = '2026-12-01'; view.search();
    const request = http.expectOne(isList);
    expect(params(request.request)).toEqual(['PS01', 'Pending', '2026-12-01', null, '1', '20', '-businessDate']);
    request.flush(page());
    expect(lastQuery()).toEqual({ keyword: 'PS01', status: 'Pending', from: '2026-12-01', to: null, page: null, pageSize: null, sort: null,
      settlement: null });
    expect(navigate.mock.calls.at(-1)![1]).toMatchObject({ replaceUrl: true });
  });

  it('FI-PSET-UI-023 paging and sort use the submitted filters, not unsent typing, and are written to the URL', () => {
    query = { status: 'Posted' };
    const { first, http, view } = start();
    first.flush(page());
    view.keyword = 'typed but not searched';
    view.onQuery({ pageIndex: 2, pageSize: 100, sort: [{ key: 'totalAmount', value: 'descend' }], filter: [] });
    const request = http.expectOne(isList);
    expect(params(request.request)).toEqual([null, 'Posted', null, null, '2', '100', '-totalAmount']);
    request.flush(page());
    expect(lastQuery()).toMatchObject({ keyword: null, status: 'Posted', page: 2, pageSize: 100, sort: '-totalAmount' });
  });

  it('FI-PSET-UI-024 an invalid typed range keeps the URL; a deep link past the last page re-reads page 1 and corrects the URL', () => {
    query = { page: '9' };
    const { first, http, view } = start();
    first.flush(JSON.stringify({ items: [], totalCount: 3, page: 9, pageSize: 20 }));
    const retry = http.expectOne(isList);
    expect(retry.request.params.get('page')).toBe('1');
    retry.flush(page(row(1, 'Draft')));
    expect(view.page()).toBe(1);
    expect(lastQuery()['page']).toBeNull();
    navigate.mockClear();
    view.from = '2026-12-31'; view.to = '2026-12-01'; view.search();
    http.expectNone(isList);
    expect(navigate).not.toHaveBeenCalled();
    expect(view.rangeInvalid()).toBe(true);
  });

  it('FI-PSET-UI-025 a company switch drops the restored query and open write-off, reads page 1 and clears the URL', () => {
    query = { keyword: 'PS', page: '2', sort: 'documentNo', settlement: '3' };
    const { first, http, view } = start();
    first.flush(page(row(3, 'Posted')));
    http.expectOne(`${API}/3`).flush(detailOf(3, 'Posted'));
    expect(view.detail()?.id).toBe(3);
    company.set({ id: 2 }); TestBed.tick();
    const request = http.expectOne(isList);
    expect(params(request.request)).toEqual([null, null, null, null, '1', '20', 'documentNo']);
    request.flush(page());
    expect([view.keyword, view.detail()]).toEqual(['', null]);
    expect(lastQuery()).toEqual({ keyword: null, status: null, from: null, to: null, page: null, pageSize: null, sort: 'documentNo',
      settlement: null });
  });

  it('FI-PSET-UI-026 a shared link opens the write-off detail with its journal; closing clears the ID and keeps the filters', () => {
    query = { settlement: '3', status: 'Posted', page: '2' };
    const { fixture, first, http, view } = start();
    expect(first.request.params.get('status')).toBe('Posted');
    first.flush(page(row(3, 'Posted')));
    http.expectOne(`${API}/3`).flush(detailOf(3, 'Posted'));
    fixture.detectChanges();
    const element = fixture.nativeElement as HTMLElement;
    const text = (id: string) => element.querySelector(`[data-testid="${id}"]`)?.textContent?.replace(/\s+/g, ' ').trim() ?? null;
    expect(text('fi-pset-detail-journal')).toBe('#903');
    expect(lastQuery()).toMatchObject({ settlement: 3, status: 'Posted', page: 2 });
    element.querySelector<HTMLElement>('[data-testid="fi-pset-detail-close"]')!.click();
    expect(view.detail()).toBeNull();
    expect(lastQuery()).toMatchObject({ settlement: null, status: 'Posted', page: 2 });
  });

  it('FI-PSET-UI-027 a posted write-off opened by link that is not on this page never claims "not posted"', () => {
    query = { settlement: '8' };
    const { fixture, first, http } = start();
    first.flush(page(row(1, 'Pending')));
    http.expectOne(`${API}/8`).flush(detailOf(8, 'Posted'));
    fixture.detectChanges();
    const journal = (fixture.nativeElement as HTMLElement).querySelector('[data-testid="fi-pset-detail-journal"]')!.textContent!.trim();
    expect(journal).toBe('—');
  });

  it('FI-PSET-UI-028 the document number is a real link; modified clicks keep browser navigation, a plain click opens and writes the ID', () => {
    query = { status: 'Posted' };
    const { fixture, first, http, view } = start();
    first.flush(page(row(3, 'Posted'))); fixture.detectChanges();
    const link = (fixture.nativeElement as HTMLElement).querySelector<HTMLAnchorElement>('[data-testid="fi-pset-view-3"]')!;
    expect(link.tagName).toBe('A');
    expect(link.getAttribute('href')).toBe('/ap/payment-settlements?status=Posted&settlement=3');
    const modified = new MouseEvent('click', { button: 0, ctrlKey: true, cancelable: true });
    view.onOpenClick(modified, 3);
    expect(modified.defaultPrevented).toBe(false);
    http.expectNone(`${API}/3`);
    const plain = new MouseEvent('click', { button: 0, cancelable: true });
    view.onOpenClick(plain, 3);
    expect(plain.defaultPrevented).toBe(true);
    http.expectOne(`${API}/3`).flush(detailOf(3, 'Posted'));
    expect(view.detail()?.id).toBe(3);
    expect(lastQuery()).toMatchObject({ status: 'Posted', settlement: 3 });
  });

  it.each(['0', '-1', '9007199254740992', '7.5', 'abc'])('FI-PSET-UI-029 rejects invalid write-off ID %s without a request', value => {
    query = { settlement: value };
    const { first, http, view } = start();
    first.flush(page());
    http.expectNone(r => r.url.startsWith(`${API}/`));
    expect(view.detail()).toBeNull();
    expect(lastQuery()['settlement']).toBeNull();
  });

  it('FI-PSET-UI-029 a linked write-off that no longer exists (404) names the reason, keeps the list and drops the ID', () => {
    query = { settlement: '5', status: 'Draft' };
    const { fixture, first, http, view } = start();
    first.flush(page(row(1, 'Pending')));
    http.expectOne(`${API}/5`).flush(JSON.stringify({ status: 404, errorCode: 'FI.PAYMENT_SETTLEMENT.NOT_FOUND' }),
      { status: 404, statusText: 'Not Found' });
    fixture.detectChanges();
    http.expectNone(isList);
    expect(view.detail()).toBeNull();
    expect(view.error()).not.toBeNull();
    expect(view.rows().length).toBe(1);
    expect(lastQuery()).toMatchObject({ settlement: null, status: 'Draft' });
  });

  it('FI-PSET-UI-030 narrow column headers do not wrap one character per line', () => {
    const { fixture, first } = start();
    first.flush(page(row(1, 'Pending'))); fixture.detectChanges();
    const styles = (PaymentSettlementPage as unknown as { ɵcmp: { styles: string[] } }).ɵcmp.styles.join('');
    expect(styles).toMatch(/\.table-scroll[^{\s]*\s+th[^{]*\{[^}]*white-space: ?nowrap/);
    expect((fixture.nativeElement as HTMLElement).querySelector('.table-scroll nz-table')).not.toBeNull();
  });
});
