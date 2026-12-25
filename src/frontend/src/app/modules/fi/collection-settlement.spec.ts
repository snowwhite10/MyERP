import { HttpErrorResponse, HttpRequest, provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ANIMATION_MODULE_TYPE, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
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
import { ErpDialogService } from '../../shared/dialogs/dialog.service';
import { CollectionSettlementPage } from './collection-settlement-page';
import {
  COLLECTION_SETTLEMENT_ERROR_CODES, SETTLEMENT_LINE_REASONS, settlementLineErrors, settlementLineReasonKey,
} from './collection-settlement.service';

const API = '/api/v1/ar/collection-settlements';
const row = (id: number, status: string, over: object = {}) => ({ id, documentNo: `ST2026110${id}`, customerId: 7, businessDate: '2026-11-14',
  currency: 'TWD', receiptId: 30 + id, receiptDocumentNo: `RC2026110${id}`, totalAmount: 500.25, lineCount: 2, status, version: 1,
  customerCode: 'C001', customerName: 'Acme', ...over });
const page = (...rows: object[]) => JSON.stringify({ items: rows, totalCount: rows.length, page: 1, pageSize: 20 });
const lineError = (status: number, lineErrors: unknown) => new HttpErrorResponse({ status,
  error: { status, errorCode: 'FI.COLLECTION_WRITEOFF.ALLOCATION_INVALID', lineErrors } });

describe('FI-SETL-UI collection settlement rules', () => {
  it('FI-SETL-UI-U01 422 lineErrors are read in line order; malformed entries, other statuses and missing arrays give none', () => {
    expect(settlementLineErrors(lineError(422, [
      { line: 3, receivableId: 12, reason: 'FI.COLLECTION_WRITEOFF.LINE.EXCEEDS_OPEN' },
      { line: 1, receivableId: 10, reason: 'FI.COLLECTION_WRITEOFF.LINE.RECEIVABLE_NOT_FOUND' },
      { line: 'x', receivableId: 11, reason: 'A' }, null, { line: 2, receivableId: 11 },
    ]))).toEqual([
      { line: 1, receivableId: 10, reason: 'FI.COLLECTION_WRITEOFF.LINE.RECEIVABLE_NOT_FOUND' },
      { line: 3, receivableId: 12, reason: 'FI.COLLECTION_WRITEOFF.LINE.EXCEEDS_OPEN' },
    ]);
    expect(settlementLineErrors(lineError(409, [{ line: 1, receivableId: 1, reason: 'r' }]))).toEqual([]);
    expect(settlementLineErrors(lineError(422, 'nope'))).toEqual([]);
    expect(settlementLineErrors(new Error('x'))).toEqual([]);
  });

  it('FI-SETL-UI-U02 known line reasons use their error text; an unknown reason falls back to the generic line text', () => {
    expect(settlementLineReasonKey('FI.COLLECTION_WRITEOFF.LINE.EXCEEDS_OPEN')).toBe('errors.FI.COLLECTION_WRITEOFF.LINE.EXCEEDS_OPEN');
    expect(settlementLineReasonKey('FI.COLLECTION_WRITEOFF.LINE.SOMETHING_NEW')).toBe('fi.collectionSettlement.lineReasonUnknown');
  });

  it('FI-SETL-UI-U03 every whitelisted code, line reason, menu label and screen text exists in all three languages', () => {
    const at = (tree: unknown, path: string) => path.split('.').reduce<unknown>((node, key) => (node as Record<string, unknown>)?.[key], tree);
    for (const errors of [enErrors, hantErrors, hansErrors]) {
      for (const code of [...COLLECTION_SETTLEMENT_ERROR_CODES, ...SETTLEMENT_LINE_REASONS]) expect(typeof at(errors, code), code).toBe('string');
    }
    for (const layout of [enLayout, hantLayout, hansLayout]) expect(typeof layout.menu.collectionSettlements).toBe('string');
    const keys = (node: object, prefix = ''): string[] => Object.entries(node).flatMap(([k, v]) =>
      typeof v === 'object' ? keys(v, `${prefix}${k}.`) : [`${prefix}${k}`]);
    const en = keys(enFi.collectionSettlement).sort();
    expect(keys(hantFi.collectionSettlement).sort()).toEqual(en);
    expect(keys(hansFi.collectionSettlement).sort()).toEqual(en);
  });
});

describe('FI-SETL-UI collection settlement list', () => {
  let granted: Set<string>;
  const company = signal<{ id: number } | null>({ id: 1 });
  let confirm: ReturnType<typeof vi.fn>;
  beforeEach(() => {
    granted = new Set(['AR.SETTLEMENT.VIEW', 'AR.SETTLEMENT.CREATE', 'AR.SETTLEMENT.EDIT', 'AR.SETTLEMENT.DELETE', 'AR.SETTLEMENT.SUBMIT']);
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
  const seeded = () => page(row(1, 'Draft'), row(2, 'Pending'), row(3, 'Posted', { totalAmount: 'BIG', receiptDocumentNo: null }), row(4, 'Rejected'))
    .replace('"totalAmount":"BIG"', '"totalAmount":999999999999999.9999');
  function create(body = seeded()) {
    const fixture = TestBed.createComponent(CollectionSettlementPage);
    TestBed.tick();
    const http = TestBed.inject(HttpTestingController);
    http.expectOne(isList).flush(body);
    fixture.detectChanges();
    const element = fixture.nativeElement as HTMLElement;
    const by = (id: string) => element.querySelector<HTMLElement>(`[data-testid="${id}"]`);
    const text = (id: string) => by(id)?.textContent?.replace(/\s+/g, ' ').trim() ?? null;
    return { fixture, http, element, by, text, view: fixture.componentInstance };
  }

  it('FI-SETL-UI-001 rows show exact totals, the collection number (or ID) and only the actions each state allows', () => {
    const { by, text } = create();
    expect(text('fi-settle-total-3')).toBe('999,999,999,999,999.9999 TWD');
    expect(text('fi-settle-receipt-1')).toBe('RC20261101');
    expect(text('fi-settle-receipt-3')).toBe('#33');
    expect(text('fi-settle-status-2')).toBe('Pending approval');
    for (const id of ['fi-settle-submit-1', 'fi-settle-delete-1', 'fi-settle-withdraw-2', 'fi-settle-delete-4'])
      expect(by(id), id).not.toBeNull();
    for (const id of ['fi-settle-submit-2', 'fi-settle-delete-2', 'fi-settle-submit-3', 'fi-settle-withdraw-3', 'fi-settle-delete-3',
      'fi-settle-submit-4', 'fi-settle-withdraw-4'])
      expect(by(id), id).toBeNull();
  });

  it('FI-SETL-UI-002 view-only users see no row actions; receipt permissions grant nothing here', () => {
    granted = new Set(['AR.SETTLEMENT.VIEW', 'AR.COLLECTION.SUBMIT', 'AR.COLLECTION.DELETE']);
    const { element } = create();
    expect(element.querySelectorAll('td.actions button, td.actions a').length).toBe(0);
  });

  it('FI-SETL-UI-003 filters go to the server; empty and search-empty differ; a reversed range is refused without a request', () => {
    const { element, view, fixture, http } = create(page());
    expect(element.textContent).toContain('No settlements yet.');
    view.keyword = ' ST01 '; view.status = 'Posted'; view.from = '2026-11-01'; view.to = '2026-11-30'; view.search();
    const request = http.expectOne(isList);
    expect(['keyword', 'status', 'from', 'to'].map(k => request.request.params.get(k))).toEqual(['ST01', 'Posted', '2026-11-01', '2026-11-30']);
    request.flush(page());
    fixture.detectChanges();
    expect(element.textContent).toContain('No settlements match these filters.');
    view.from = '2026-11-30'; view.to = '2026-11-01'; view.search(); fixture.detectChanges();
    expect(element.querySelector('[data-testid="fi-settle-range-error"]')).not.toBeNull();
    http.expectNone(isList);
  });

  it('FI-SETL-UI-004 submit that posts at once states what was applied and what is left unapplied', () => {
    const { by, text, http, fixture } = create();
    by('fi-settle-submit-1')!.click();
    const submit = http.expectOne(r => r.url === `${API}/1/submit`);
    expect(submit.request.body).toEqual({ version: 1 });
    submit.flush('{"id":1,"documentNo":"ST20261101","status":"Posted","version":3,'
      + '"approval":{"instanceId":9,"status":"Approved","currentStepNo":null,"stepCount":0},'
      + '"posting":{"companyId":1,"settlementId":1,"baseCurrency":"TWD","totalAmount":123456789012345.6789,"receiptUnappliedAmount":0.0001,'
      + '"journalId":77,"allocations":[{"receivableId":10,"amount":1,"receivableOpenAmount":0},{"receivableId":11,"amount":2,"receivableOpenAmount":0}]}}');
    http.expectOne(isList).flush(page(row(1, 'Posted', { version: 3 })));
    fixture.detectChanges();
    expect(by('fi-settle-notice')!.getAttribute('data-type')).toBe('success');
    expect(text('fi-settle-notice')).toBe('Settlement ST20261101 was approved and posted: 123,456,789,012,345.6789 TWD applied to 2 receivable(s). '
      + 'Collection RC20261101 has 0.0001 TWD unapplied left.');
  });

  it('FI-SETL-UI-005 submit to a pending approval, withdraw and delete each name the document; delete asks first', () => {
    const { by, text, http, fixture } = create();
    by('fi-settle-submit-1')!.click();
    http.expectOne(`${API}/1/submit`).flush(JSON.stringify({ id: 1, documentNo: 'ST20261101', status: 'Pending', version: 2,
      approval: { instanceId: 9, status: 'Pending', currentStepNo: 1, stepCount: 1 }, posting: null }));
    http.expectOne(isList).flush(page(row(1, 'Pending', { version: 2 })));
    fixture.detectChanges();
    expect(text('fi-settle-notice')).toBe('Settlement ST20261101 was submitted and is waiting for approval. No receivable has been reduced yet.');
    by('fi-settle-withdraw-1')!.click();
    const withdraw = http.expectOne(`${API}/1/withdraw`);
    expect(withdraw.request.body).toEqual({ version: 2 });
    withdraw.flush(JSON.stringify({ id: 1, documentNo: 'ST20261101', status: 'Draft', version: 3,
      approval: { instanceId: 9, status: 'Cancelled', currentStepNo: null, stepCount: 1 }, posting: null }));
    http.expectOne(isList).flush(page(row(1, 'Draft', { version: 3 })));
    fixture.detectChanges();
    expect(text('fi-settle-notice')).toBe('Settlement ST20261101 was withdrawn and is a draft again.');
    by('fi-settle-delete-1')!.click();
    expect(confirm).toHaveBeenCalledWith(expect.objectContaining({ danger: true, params: { no: 'ST20261101' } }));
    const remove = http.expectOne(r => r.url === `${API}/1` && r.method === 'DELETE');
    expect(remove.request.params.get('version')).toBe('3');
    remove.flush(null, { status: 204, statusText: 'No Content' });
    http.expectOne(isList).flush(page());
    fixture.detectChanges();
    expect(text('fi-settle-notice')).toBe('Settlement ST20261101 was deleted.');
  });

  it('FI-SETL-UI-006 a cancelled delete sends nothing', () => {
    confirm.mockReturnValue(of(false));
    const { by, http } = create();
    by('fi-settle-delete-4')!.click();
    http.expectNone(r => r.method === 'DELETE');
  });

  it('FI-SETL-UI-007 a refused submit names every bad line and its reason, shows no success and re-reads the list', () => {
    const { by, text, http, fixture } = create();
    by('fi-settle-submit-1')!.click();
    http.expectOne(`${API}/1/submit`).flush(JSON.stringify({ status: 422, errorCode: 'FI.COLLECTION_WRITEOFF.ALLOCATION_INVALID', lineErrors: [
      { line: 2, receivableId: 11, reason: 'FI.COLLECTION_WRITEOFF.LINE.EXCEEDS_OPEN' },
      { line: 1, receivableId: 10, reason: 'FI.COLLECTION_WRITEOFF.LINE.RECEIVABLE_AFTER_SETTLEMENT' }] }),
    { status: 422, statusText: 'Unprocessable' });
    http.expectOne(isList).flush(seeded());
    fixture.detectChanges();
    expect(by('fi-settle-notice')).toBeNull();
    expect(text('fi-settle-error')).toContain('Some lines cannot be settled. Nothing was settled');
    expect(text('fi-settle-line-error-1')).toBe('Line 1 (receivable #10): the receivable was posted after the settlement date.');
    expect(text('fi-settle-line-error-2')).toContain('more than the receivable\'s current open amount');
    // The refused lines are then labelled by their invoice number from a detail read (receivable #id until it returns).
    http.expectOne(r => r.url === `${API}/1` && r.method === 'GET')
      .flush(JSON.stringify({ lines: [{ receivableId: 10, sourceDocumentNo: 'SI2026120010' }, { receivableId: 11, sourceDocumentNo: null }] }));
    fixture.detectChanges();
    expect(text('fi-settle-line-error-1')).toBe('Line 1 (receivable SI2026120010): the receivable was posted after the settlement date.');
    expect(text('fi-settle-line-error-2')).toContain('#11');
    // The next action clears the old line reasons.
    by('fi-settle-submit-1')!.click();
    http.expectOne(`${API}/1/submit`).flush(JSON.stringify({ status: 422, errorCode: 'FI.COLLECTION_WRITEOFF.RECEIPT_INSUFFICIENT' }),
      { status: 422, statusText: 'Unprocessable' });
    http.expectOne(isList).flush(seeded());
    fixture.detectChanges();
    expect(text('fi-settle-error')).toContain('does not have enough unapplied cash');
    expect(by('fi-settle-line-errors')).toBeNull();
  });

  it('FI-SETL-UI-008 a stale row (409) and a status change (422) show the reason and the current list', () => {
    const { by, text, http, fixture } = create();
    by('fi-settle-delete-4')!.click();
    http.expectOne(r => r.url === `${API}/4` && r.method === 'DELETE')
      .flush({ status: 409, errorCode: 'COMMON.CONCURRENCY.CONFLICT' }, { status: 409, statusText: 'Conflict' });
    http.expectOne(isList).flush(seeded());
    fixture.detectChanges();
    expect(text('fi-settle-error')).toContain('Someone else changed this record');
    by('fi-settle-submit-1')!.click();
    http.expectOne(`${API}/1/submit`).flush(JSON.stringify({ status: 422, errorCode: 'FI.COLLECTION.SETTLEMENT_INVALID_STATUS' }),
      { status: 422, statusText: 'Unprocessable' });
    http.expectOne(isList).flush(page(row(1, 'Pending', { version: 2 })));
    fixture.detectChanges();
    expect(text('fi-settle-error')).toContain('Only draft or rejected settlements can be changed or deleted');
    expect(text('fi-settle-status-1')).toBe('Pending approval');
  });

  it('FI-SETL-UI-009 a 500 on read shows the trace ID; the detail shows lines, open amounts and the receipt balance', () => {
    const { by, text, http, fixture, view } = create();
    view.search();
    http.expectOne(isList).flush(JSON.stringify({ traceId: 'trace-settle-500' }), { status: 500, statusText: 'Server Error' });
    fixture.detectChanges();
    expect(text('fi-settle-error')).toContain('trace-settle-500');
    expect(text('fi-settle-table')).toContain('The list could not be loaded');
    expect(text('fi-settle-table')).not.toContain('No settlements yet.');
    view.search();
    http.expectOne(isList).flush(page(row(3, 'Posted')));
    fixture.detectChanges();
    expect(by('fi-settle-error')).toBeNull();
    by('fi-settle-view-3')!.click();
    http.expectOne(`${API}/3`).flush('{"id":3,"documentNo":"ST20261103","customerId":7,"businessDate":"2026-11-14","currency":"TWD",'
      + '"receiptId":33,"receiptDocumentNo":"RC20261103","receiptUnappliedAmount":0.5,"totalAmount":999999999999999.9999,"remark":null,'
      + '"status":"Posted","version":3,"createdAt":"2026-11-14T09:00:00","createdBy":1,"updatedAt":null,"updatedBy":null,'
      + '"customerCode":"C001","customerName":"Acme","lines":[{"lineNo":1,"receivableId":10,"amount":999999999999999.9998,"receivableOpenAmount":0},'
      + '{"lineNo":2,"receivableId":11,"amount":0.0001,"receivableOpenAmount":12.3}]}');
    fixture.detectChanges();
    expect(text('fi-settle-state-hint')).toContain('applied to the receivables');
    expect(text('fi-settle-detail-total')).toBe('999,999,999,999,999.9999 TWD');
    expect(text('fi-settle-detail-unapplied')).toBe('0.5 TWD');
    expect(text('fi-settle-line-amount-1')).toBe('999,999,999,999,999.9998');
    expect(text('fi-settle-line-open-1')).toBe('0');
    expect(text('fi-settle-line-open-2')).toBe('12.3');
    by('fi-settle-detail-close')!.click(); fixture.detectChanges();
    expect(by('fi-settle-detail')).toBeNull();
  });

  it('FI-SETL-UI-010 a detail for a deleted settlement (404) shows the reason and re-reads the list', () => {
    const { by, text, http, fixture } = create();
    by('fi-settle-view-1')!.click();
    http.expectOne(`${API}/1`).flush(JSON.stringify({ status: 404, errorCode: 'FI.COLLECTION.SETTLEMENT_NOT_FOUND' }), { status: 404, statusText: 'Not Found' });
    http.expectOne(isList).flush(page());
    fixture.detectChanges();
    expect(text('fi-settle-error')).toContain('This settlement no longer exists');
    expect(by('fi-settle-detail')).toBeNull();
  });

  it('FI-SETL-UI-011 a receipt not yet posted shows so in the detail; company switch reloads the list and drops the detail', () => {
    const { by, text, http, fixture, view } = create();
    by('fi-settle-view-1')!.click();
    http.expectOne(`${API}/1`).flush(JSON.stringify({ ...row(1, 'Draft'), receiptUnappliedAmount: null, remark: 'r', createdAt: '2026-11-14T09:00:00',
      createdBy: 1, updatedAt: null, updatedBy: null, lines: [] }));
    fixture.detectChanges();
    expect(text('fi-settle-detail-unapplied')).toBe('Collection not posted');
    company.set({ id: 2 });
    TestBed.tick();
    http.expectOne(isList).flush(page());
    fixture.detectChanges();
    expect(view.detail()).toBeNull();
  });

  describe('FI-SETBNR the pending notice after SYS decides', () => {
    const PENDING = 'Settlement ST20261101 was submitted and is waiting for approval. No receivable has been reduced yet.';
    const POSTED = 'Settlement ST20261101 has now been approved and posted (journal #161): 500.25 TWD applied. '
      + 'Collection RC20261101 has 9,999.0001 TWD unapplied left.';
    const detailOf = (status: string, over: object = {}) => JSON.stringify({ ...row(1, status, { version: 4 }), remark: null,
      receiptUnappliedAmount: 'U', journalId: status === 'Posted' ? 161 : null, createdAt: '2026-11-14T09:00:00', createdBy: 1,
      updatedAt: null, updatedBy: null, lines: [{ lineNo: 1, receivableId: 10, amount: 500.25, receivableOpenAmount: 0,
        sourceDocumentNo: 'SI2026120010' }, { lineNo: 2, receivableId: 11, amount: 1, receivableOpenAmount: 0, sourceDocumentNo: null }],
      ...over }).replace('"U"', '9999.0001');
    function pending() {
      const page1 = create();
      page1.by('fi-settle-submit-1')!.click();
      page1.http.expectOne(`${API}/1/submit`).flush(JSON.stringify({ id: 1, documentNo: 'ST20261101', status: 'Pending', version: 2,
        approval: { instanceId: 9, status: 'Pending', currentStepNo: 1, stepCount: 1 }, posting: null }));
      const reread = (status: string) => { page1.http.expectOne(isList).flush(page(row(1, status, { version: 4 }))); page1.fixture.detectChanges(); };
      reread('Pending');
      const type = () => page1.by('fi-settle-notice')?.getAttribute('data-type') ?? null;
      const readDetail = () => page1.http.expectOne(r => r.url === `${API}/1` && r.method === 'GET');
      expect([type(), page1.text('fi-settle-notice')]).toEqual(['info', PENDING]);
      return { ...page1, reread, type, readDetail };
    }

    it('FI-SETBNR-005 still Pending on a later read (or the row is not on the page): the waiting notice stays', () => {
      const { view, reread, text, http, fixture } = pending();
      view.search(); reread('Pending');
      expect(text('fi-settle-notice')).toBe(PENDING);
      view.search(); http.expectOne(isList).flush(page(row(3, 'Posted'))); fixture.detectChanges();
      expect(text('fi-settle-notice')).toBe(PENDING);
    });

    it('FI-SETBNR-006 list shows Posted: the waiting text goes at once, then journal, amount and unapplied cash are named', () => {
      const { view, reread, text, type, by, readDetail, fixture, http } = pending();
      view.search(); reread('Posted');
      expect(by('fi-settle-notice')).toBeNull();
      readDetail().flush(detailOf('Posted')); fixture.detectChanges();
      expect([type(), text('fi-settle-notice')]).toEqual(['success', POSTED]);
      // Told once: another read asks for no more details and keeps the message.
      view.search(); reread('Posted');
      http.expectNone(`${API}/1`);
      expect(text('fi-settle-notice')).toBe(POSTED);
    });

    it('FI-SETBNR-007 opening the detail also reveals Posted; it shows the journal and invoice numbers, with #id as fallback', () => {
      const { by, text, type, readDetail, fixture } = pending();
      by('fi-settle-view-1')!.click();
      readDetail().flush(detailOf('Posted')); fixture.detectChanges();
      expect([type(), text('fi-settle-notice')]).toEqual(['success', POSTED]);
      expect(text('fi-settle-detail-journal')).toBe('#161');
      expect(text('fi-settle-detail')).toContain('SI2026120010');
      expect(text('fi-settle-detail')).toContain('#11');
    });

    it('FI-SETBNR-008 posted without a known journal does not print an empty journal number', () => {
      const { view, reread, text, readDetail, fixture } = pending();
      view.search(); reread('Posted');
      readDetail().flush(detailOf('Posted', { journalId: null })); fixture.detectChanges();
      expect(text('fi-settle-notice')).toBe(POSTED.replace(' (journal #161)', ''));
    });

    it.each([
      ['Rejected', 'warning', 'Settlement ST20261101 was rejected: nothing was applied. Edit it and submit again, or delete it.'],
      ['Draft', 'info', 'Settlement ST20261101 was withdrawn and is a draft again.'],
    ])('FI-SETBNR-009 %s in the list or the detail replaces the waiting notice', (status, tone, message) => {
      const fromList = pending();
      fromList.view.search(); fromList.reread(status);
      expect([fromList.type(), fromList.text('fi-settle-notice')]).toEqual([tone, message]);
      fromList.fixture.destroy();
      const fromDetail = pending();
      fromDetail.by('fi-settle-view-1')!.click();
      fromDetail.readDetail().flush(detailOf(status)); fromDetail.fixture.detectChanges();
      expect([fromDetail.type(), fromDetail.text('fi-settle-notice')]).toEqual([tone, message]);
      expect(fromDetail.by('fi-settle-detail-journal')).toBeNull();
    });

    it('FI-SETBNR-010 searching again before the posting details return does not lose the posted notice', () => {
      const { view, reread, text, http, fixture } = pending();
      view.search(); reread('Posted');
      view.search(); reread('Posted');
      const reads = http.match(r => r.url === `${API}/1` && r.method === 'GET');
      reads.forEach(r => r.flush(detailOf('Posted'))); fixture.detectChanges();
      expect(text('fi-settle-notice')).toBe(POSTED);
    });

    it('FI-SETBNR-011 a failed details read claims nothing; the next read tells the outcome', () => {
      const { view, reread, text, by, readDetail, fixture } = pending();
      view.search(); reread('Posted');
      readDetail().flush(null, { status: 500, statusText: 'Server Error' }); fixture.detectChanges();
      expect(by('fi-settle-notice')).toBeNull();
      view.search(); reread('Posted');
      readDetail().flush(detailOf('Posted')); fixture.detectChanges();
      expect(text('fi-settle-notice')).toBe(POSTED);
    });

    it('FI-SETBNR-012 a company switch or another action stops the tracking, even with a details read under way', () => {
      const switched = pending();
      switched.view.search(); switched.reread('Posted');
      const late = switched.readDetail();
      company.set({ id: 2 }); TestBed.tick();
      switched.reread('Posted');
      late.flush(detailOf('Posted')); switched.fixture.detectChanges();
      expect(switched.by('fi-settle-notice')).toBeNull();
      switched.fixture.destroy(); company.set({ id: 1 });

      const other = pending();
      other.view.search();
      other.http.expectOne(isList).flush(page(row(1, 'Posted', { version: 4 }), row(4, 'Rejected'))); other.fixture.detectChanges();
      const stale = other.readDetail();
      other.by('fi-settle-delete-4')!.click();
      stale.flush(detailOf('Posted')); other.fixture.detectChanges();
      expect(other.by('fi-settle-notice')).toBeNull();
      other.http.expectOne(r => r.url === `${API}/4` && r.method === 'DELETE').flush(null, { status: 204, statusText: 'No Content' });
      other.reread('Posted');
      expect(other.text('fi-settle-notice')).toBe('Settlement ST20261104 was deleted.');
    });
  });

  it('FI-SETL-UI-019 New needs CREATE; Edit shows on Draft and Rejected rows only and needs EDIT; the hints say they can be edited', () => {
    const { by, text, http, fixture } = create();
    expect(by('fi-settle-new')?.getAttribute('href')).toBe('/new');
    expect(by('fi-settle-edit-1')?.getAttribute('href')).toBe('/1/edit');
    expect(by('fi-settle-edit-4')).not.toBeNull();
    for (const id of ['fi-settle-edit-2', 'fi-settle-edit-3']) expect(by(id), id).toBeNull();
    by('fi-settle-view-4')!.click();
    http.expectOne(`${API}/4`).flush(JSON.stringify({ ...row(4, 'Rejected'), receiptUnappliedAmount: '1', remark: null, createdAt: '2026-11-14T09:00:00',
      createdBy: 1, updatedAt: null, updatedBy: null, lines: [] }));
    fixture.detectChanges();
    expect(text('fi-settle-state-hint')).toContain('can be edited and submitted again');
  });

  it('FI-SETL-UI-020 without CREATE / EDIT there is no New button and no Edit link', () => {
    granted = new Set(['AR.SETTLEMENT.VIEW', 'AR.SETTLEMENT.SUBMIT', 'AR.SETTLEMENT.DELETE']);
    const { by } = create();
    expect(by('fi-settle-new')).toBeNull();
    expect(by('fi-settle-edit-1')).toBeNull();
    expect(by('fi-settle-edit-4')).toBeNull();
  });

  it('FI-SETLBL-005/008 refusal labels: an unknown ID stays #id; a new search or a company switch ignores a late label read', () => {
    const { by, text, http, fixture, view } = create();
    const refused = () => {
      by('fi-settle-submit-1')!.click();
      http.expectOne(`${API}/1/submit`).flush(JSON.stringify({ status: 422, errorCode: 'FI.COLLECTION_WRITEOFF.ALLOCATION_INVALID', lineErrors: [
        { line: 1, receivableId: 10, reason: 'FI.COLLECTION_WRITEOFF.LINE.EXCEEDS_OPEN' }, { line: 2, receivableId: 99, reason: 'FI.COLLECTION_WRITEOFF.LINE.EXCEEDS_OPEN' }] }),
      { status: 422, statusText: 'x' });
      http.expectOne(isList).flush(seeded()); fixture.detectChanges();
      return http.expectOne(r => r.url === `${API}/1` && r.method === 'GET');
    };
    const labels = JSON.stringify({ lines: [{ receivableId: 10, sourceDocumentNo: 'NO-10' }] });
    refused().flush(labels); fixture.detectChanges();
    expect(text('fi-settle-line-error-1')).toContain('NO-10');
    expect(text('fi-settle-line-error-2')).toContain('#99');

    const beforeSearch = refused();
    view.search(); http.expectOne(isList).flush(seeded());
    beforeSearch.flush(labels); fixture.detectChanges();
    expect(by('fi-settle-line-errors')).toBeNull();
    expect(view.errorLineLabels()).toEqual({});

    const beforeSwitch = refused();
    company.set({ id: 2 }); TestBed.tick();
    http.expectOne(isList).flush(page(row(1, 'Draft')));
    beforeSwitch.flush(labels); fixture.detectChanges();
    expect(by('fi-settle-line-errors')).toBeNull();
    // The same line ID refused in the other company is not given the former company's number.
    refused().flush(JSON.stringify({ lines: [{ receivableId: 10, sourceDocumentNo: null }] })); fixture.detectChanges();
    expect(text('fi-settle-line-error-1')).toContain('#10');
    expect(fixture.nativeElement.textContent).not.toContain('NO-10');
  });
});
