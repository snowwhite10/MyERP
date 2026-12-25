import { HttpErrorResponse, provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ANIMATION_MODULE_TYPE, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { ActivatedRoute, convertToParamMap, provideRouter, Router } from '@angular/router';
import { provideNzIcons } from 'ng-zorro-antd/icon';
import { of } from 'rxjs';
import { provideTestTranslations } from '../../../testing/i18n-fixtures';
import { PermissionService } from '../../core/auth/permission.service';
import { CompanyContextService } from '../../core/company/company-context.service';
import { APP_ICONS } from '../../core/icons';
import { SelectDialogOptions } from '../../shared/dialogs/select-dialog';
import { ErpDialogService } from '../../shared/dialogs/dialog.service';
import { PaymentSettlementForm } from './payment-settlement-form';
import {
  PaymentSettlementDraft, paymentSettlementFieldErrors, paymentSettlementIssues, paymentSettlementJson, paymentSettlementTotalText,
} from './payment-settlement.service';

const API = '/api/v1/ap/payment-settlements';
const SOURCES = '/api/v1/ap/purchase-sources';
const line = (payableId: number, amount: string, openAmount: string | null = null) =>
  ({ payableId, amount, openAmount, invoiceId: null, postingDate: null });
const draft = (over: Partial<PaymentSettlementDraft> = {}): PaymentSettlementDraft =>
  ({ paymentId: 41, supplierId: 7, businessDate: '2026-12-09', remark: '', lines: [line(10, '100')], ...over });
const bad400 = (errors: Record<string, string[]>) => new HttpErrorResponse({ status: 400, error: { status: 400, errors } });

describe('FI-PSET-UI write-off form rules', () => {
  it('FI-PSET-UI-U05 issues: required payment / date / lines, date before payment, amount format, zero, over open, total over unapplied', () => {
    expect(paymentSettlementIssues(draft({ paymentId: null, businessDate: '', lines: [] }), null, null))
      .toEqual({ header: { paymentId: 'paymentRequired', businessDate: 'required', lines: 'noLines' }, lines: {} });
    expect(paymentSettlementIssues(draft({ businessDate: '2026-12-08' }), null, '2026-12-09').header.businessDate).toBe('beforePayment');
    expect(paymentSettlementIssues(draft({ businessDate: '2026-12-09' }), null, '2026-12-09').header.businessDate).toBeUndefined();
    expect(paymentSettlementIssues(draft({ businessDate: '2024-02-29' }), null, null).header.businessDate).toBeUndefined();
    const issues = paymentSettlementIssues(draft({ lines: [line(1, ''), line(2, '1.23456'), line(3, '0.0000'), line(4, '100.0001', '100'),
      line(5, '100', '100'), line(6, '1234567890123456'), line(7, '1e3')] }), null, null);
    expect(issues.lines).toEqual({ 0: 'required', 1: 'amountFormat', 2: 'amountPositive', 3: 'exceedsOpen', 5: 'amountFormat', 6: 'amountFormat' });
    expect(paymentSettlementIssues(draft({ lines: [line(1, '60'), line(2, '40.0001')] }), '100', null).header.lines).toBe('exceedsUnapplied');
    expect(paymentSettlementIssues(draft({ lines: [line(1, '60'), line(2, '40')] }), '100', null)).toEqual({ header: {}, lines: {} });
    expect(paymentSettlementIssues(draft({ lines: Array.from({ length: 1001 }, (_, i) => line(i + 1, '1')) }), null, null).header.lines)
      .toBe('tooManyLines');
    expect(paymentSettlementIssues(draft({ lines: Array.from({ length: 1000 }, (_, i) => line(i + 1, '1')) }), null, null).header.lines)
      .toBeUndefined();
    expect(paymentSettlementIssues(draft({ remark: 'x'.repeat(501) }), null, null).header.remark).toBe('tooLong');
    expect(paymentSettlementIssues(draft({ remark: 'x'.repeat(500) }), null, null).header.remark).toBeUndefined();
    expect(paymentSettlementTotalText(draft({ lines: [line(1, '999999999999999.9999'), line(2, '0.0001'), line(3, 'x')] }))).toBe('1000000000000000');
  });

  it('FI-PSET-UI-U06 request JSON keeps every digit in screen order, adds the version, sends a blank remark as null and no supplier', () => {
    const json = paymentSettlementJson(draft({ remark: '  ', lines: [line(12, '999999999999999.9999'), line(10, '1,000.5')] }), 4);
    expect(json).toBe('{"version":4,"paymentId":41,"businessDate":"2026-12-09","remark":null,'
      + '"lines":[{"payableId":12,"amount":999999999999999.9999},{"payableId":10,"amount":1000.5}]}');
    expect(() => paymentSettlementJson(draft({ lines: [line(1, 'abc')] }))).toThrow();
  });

  it('FI-PSET-UI-U07 400 field names map to header fields and line indexes; other statuses map to none', () => {
    expect(paymentSettlementFieldErrors(bad400({ PaymentId: ['x'], 'lines[1].amount': ['x'], '$.lines[0].PayableId': ['x'], lines: ['x'] })))
      .toEqual({ header: ['paymentId', 'lines'], lines: { 1: 'amount', 0: 'payableId' } });
    expect(paymentSettlementFieldErrors(new HttpErrorResponse({ status: 422, error: { errors: { paymentId: ['x'] } } })))
      .toEqual({ header: [], lines: {} });
  });
});

describe('FI-PSET-UI write-off form', () => {
  const company = signal<{ id: number } | null>({ id: 1 });
  let select: ReturnType<typeof vi.fn>;
  function setup(id: string | null, granted = ['AP.SETTLEMENT.CREATE', 'AP.SETTLEMENT.EDIT', 'AP.PURCHASE_SOURCE.VIEW']) {
    company.set({ id: 1 });
    select = vi.fn();
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter([]),
      ...provideTestTranslations('en'), provideNzIcons(APP_ICONS), { provide: ANIMATION_MODULE_TYPE, useValue: 'NoopAnimations' },
      { provide: CompanyContextService, useValue: { current: company } },
      { provide: ErpDialogService, useValue: { select } },
      { provide: PermissionService, useValue: { has: (code: string) => granted.includes(code) } },
      { provide: ActivatedRoute, useValue: { snapshot: { paramMap: convertToParamMap(id ? { id } : {}) } } }] });
    const router = TestBed.inject(Router);
    const navigate = vi.spyOn(router, 'navigateByUrl').mockResolvedValue(true);
    const fixture = TestBed.createComponent(PaymentSettlementForm);
    TestBed.tick();
    const http = TestBed.inject(HttpTestingController);
    const element = fixture.nativeElement as HTMLElement;
    const by = (testId: string) => element.querySelector<HTMLElement>(`[data-testid="${testId}"]`);
    const text = (testId: string) => by(testId)?.textContent?.replace(/\s+/g, ' ').trim() ?? null;
    return { fixture, http, element, by, text, view: fixture.componentInstance, navigate };
  }
  afterEach(() => TestBed.inject(HttpTestingController).verify());
  const payment = (over: object = {}) => ({ id: 41, documentNo: 'PP202612041', supplierId: 7, supplierCode: 'S001', supplierName: 'Supply Co',
    businessDate: '2026-12-05', currency: 'TWD', amount: '500', unappliedAmount: '250.5', bankAccountId: 3, bankAccountCode: null,
    bankAccountName: null, bankReference: 'TT', status: 'Posted', version: 3, journalId: 88, ...over });
  const open = (payableId: number, openBaseAmount: string, businessDate = '2026-12-01') =>
    ({ id: 500 + payableId, supplierId: 7, sourceType: 'PurchaseInvoice', sourceId: 900 + payableId, sourceVersion: 1, businessDate,
      currency: 'USD', baseCurrency: 'TWD', grossAmount: '1', baseGrossAmount: openBaseAmount, glJournalId: 1, payableId,
      openAmount: '1', openBaseAmount });
  const detail = (status: string, over: object = {}) => JSON.stringify({ id: 5, documentNo: 'PS202612005', supplierId: 7, supplierCode: 'S001',
    supplierName: 'Supply Co', businessDate: '2026-12-09', currency: 'TWD', paymentId: 41, paymentDocumentNo: 'PP202612041',
    paymentUnappliedAmount: '250.5', totalAmount: '150', remark: 'r', status, version: 2,
    lines: [{ lineNo: 1, payableId: 10, amount: '100', payableOpenAmount: '100', postingDate: '2026-11-30', purchaseInvoiceId: 910 },
      { lineNo: 2, payableId: 12, amount: '50', payableOpenAmount: '80', postingDate: '2026-12-02', purchaseInvoiceId: 912 }],
    ...over });

  it('FI-PSET-UI-011 create: empty save names the payment and lines; payables need a payment first; no request', () => {
    const { fixture, http, view, text, by } = setup(null);
    fixture.detectChanges();
    expect((by('fi-pset-add-lines') as HTMLButtonElement).disabled).toBe(true);
    expect(text('fi-pset-add-hint')).toContain('Choose a payment first');
    expect(by('fi-pset-add-lines')!.getAttribute('title')).toContain('Choose a payment first');
    expect(text('fi-pset-form-no-lines')).toBe('No payables added yet.');
    view.save(); fixture.detectChanges();
    expect(text('fi-pset-issue-paymentId')).toBe('Choose a posted payment.');
    expect(text('fi-pset-issue-lines')).toBe('Add at least one payable.');
    view.pickPayables();
    expect(select).not.toHaveBeenCalled();
    http.expectNone(() => true);
  });

  it('FI-PSET-UI-012 create: posted unapplied payment, then open payables as of the date prefill capped amounts; exact save; list notice state', () => {
    const { fixture, http, view, text, navigate } = setup(null);
    fixture.detectChanges();
    view.draft.businessDate = '2026-12-01';
    select.mockImplementationOnce((options: SelectDialogOptions<unknown>) => {
      options.load({ page: 1, pageSize: 10, keyword: 'PP' }).subscribe();
      return of([payment()]);
    });
    view.pickPayment();
    const payments = http.expectOne(r => r.url === '/api/v1/ap/purchase-payments');
    expect(['status', 'unappliedOnly', 'keyword'].map(k => payments.request.params.get(k))).toEqual(['Posted', 'true', 'PP']);
    payments.flush(JSON.stringify({ items: [], totalCount: 0, page: 1, pageSize: 10 }));
    fixture.detectChanges();
    expect(text('fi-pset-form-payment')).toBe('PP202612041');
    expect(text('fi-pset-form-supplier')).toBe('Supplier: S001 · Supply Co');
    expect(view.draft.businessDate).toBe('2026-12-05');
    expect(text('fi-pset-form-unapplied')).toBe('250.5');
    let loaded: unknown[] = [];
    select.mockImplementationOnce((options: SelectDialogOptions<unknown>) => {
      expect(options.multiple).toBe(true);
      options.load({ page: 2, pageSize: 10, keyword: '' }).subscribe(r => loaded = r.items);
      // The search box takes a purchase invoice ID; other text matches nothing without asking the server.
      let typed = -1;
      options.load({ page: 1, pageSize: 10, keyword: 'abc' }).subscribe(r => typed = r.totalCount);
      expect(typed).toBe(0);
      options.load({ page: 1, pageSize: 10, keyword: ' 912 ' }).subscribe();
      return of([open(10, '200'), open(12, '80'), open(14, '30')]);
    });
    view.pickPayables();
    const byInvoice = http.expectOne(r => r.url === SOURCES && r.params.get('sourceId') === '912');
    expect(byInvoice.request.params.get('supplierId')).toBe('7');
    byInvoice.flush(JSON.stringify({ items: [], totalCount: 0, page: 1, pageSize: 10 }));
    const reads = http.expectOne(r => r.url === SOURCES);
    expect(['supplierId', 'to', 'openOnly', 'page', 'sort'].map(k => reads.request.params.get(k))).toEqual(['7', '2026-12-05', 'true', '2', 'businessDate']);
    // A source without a posted payable is never offered.
    reads.flush(JSON.stringify({ items: [open(10, '200'), { ...open(11, '1'), payableId: null, openBaseAmount: null }], totalCount: 2, page: 2, pageSize: 10 }));
    expect(loaded.length).toBe(1);
    fixture.detectChanges();
    expect(view.draft.lines.map(l => l.amount)).toEqual(['200', '50.5', '']);
    expect(text('fi-pset-form-open-12')).toBe('80');
    expect(text('fi-pset-form-line-12')).toContain('Purchase invoice #912');
    view.removeLine(2);
    view.draft.lines[0].amount = '199.9999';
    fixture.detectChanges();
    expect(text('fi-pset-form-total')).toBe('250.4999');
    expect(text('fi-pset-form-remaining')).toBe('0.0001');
    expect(view.hasUnsavedChanges()).toBe(true);
    view.save();
    const post = http.expectOne(r => r.url === API && r.method === 'POST');
    expect(post.request.body).toBe('{"paymentId":41,"businessDate":"2026-12-05","remark":null,'
      + '"lines":[{"payableId":10,"amount":199.9999},{"payableId":12,"amount":50.5}]}');
    post.flush(detail('Draft').replace('"totalAmount":"150"', '"totalAmount":250.4999'));
    expect(navigate).toHaveBeenCalledWith('/ap/payment-settlements', { state: { paymentSettlementSaved:
      { no: 'PS202612005', created: true, total: '250.4999', currency: 'TWD', count: 2 } } });
    expect(view.hasUnsavedChanges()).toBe(false);
  });

  it('FI-PSET-UI-013 line over its open amount and total over unapplied are refused on screen without a request; corrections clear them', () => {
    const { fixture, http, view, text } = setup(null);
    fixture.detectChanges();
    select.mockReturnValueOnce(of([payment({ unappliedAmount: '100' })])).mockReturnValueOnce(of([open(10, '80'), open(12, '80')]));
    view.pickPayment(); view.pickPayables();
    view.draft.lines[0].amount = '80.0001'; view.draft.lines[1].amount = '20';
    view.save(); fixture.detectChanges();
    expect(text('fi-pset-line-issue-10')).toBe("The amount is more than the payable's open amount.");
    expect(text('fi-pset-line-issue-12')).toBeNull();
    view.draft.lines[0].amount = '80'; view.draft.lines[1].amount = '20.0001';
    view.save(); fixture.detectChanges();
    expect(text('fi-pset-issue-lines')).toBe("The total (100.0001) is more than the payment's unapplied amount (100).");
    expect(text('fi-pset-form-remaining')).toBe('-0.0001');
    view.amountChanged(0, '79'); fixture.detectChanges();
    expect(text('fi-pset-issue-lines')).toBeNull();
    view.draft.businessDate = '2026-12-04';
    view.save(); fixture.detectChanges();
    expect(text('fi-pset-issue-businessDate')).toBe('The write-off date must not be earlier than the payment date (2026-12-05).');
    view.dateChanged('2026-12-05'); fixture.detectChanges();
    expect(text('fi-pset-issue-businessDate')).toBeNull();
    http.expectNone(API);
  });

  it('FI-PSET-UI-014 another supplier\'s payment drops the chosen lines; the same supplier keeps them', () => {
    const { fixture, view } = setup(null);
    fixture.detectChanges();
    select.mockReturnValueOnce(of([payment()])).mockReturnValueOnce(of([open(10, '80')]))
      .mockReturnValueOnce(of([payment({ id: 42, documentNo: 'PP2' })])).mockReturnValueOnce(of([payment({ id: 43, supplierId: 8 })]));
    view.pickPayment(); view.pickPayables(); view.pickPayment();
    expect(view.draft.lines.length).toBe(1);
    expect(view.draft.paymentId).toBe(42);
    view.pickPayment();
    expect(view.draft.lines.length).toBe(0);
    expect(view.draft.supplierId).toBe(8);
  });

  it('FI-PSET-UI-015 without purchase payable view permission "Add payables" stays disabled and says why', () => {
    const { fixture, view, by, text } = setup(null, ['AP.SETTLEMENT.CREATE']);
    select.mockReturnValueOnce(of([payment()]));
    view.pickPayment(); fixture.detectChanges();
    expect((by('fi-pset-add-lines') as HTMLButtonElement).disabled).toBe(true);
    expect(text('fi-pset-add-hint')).toContain('permission to view purchase payables');
    view.pickPayables();
    expect(select).toHaveBeenCalledTimes(1);
  });

  it('FI-PSET-UI-016 edit loads saved lines; 400 line fields and 422 lineErrors show on their line; open amounts are re-read', () => {
    const { fixture, http, view, text, by } = setup('5');
    http.expectOne(`${API}/5`).flush(detail('Rejected'));
    fixture.detectChanges();
    expect(text('fi-pset-form-no')).toBe('PS202612005');
    expect(by('fi-pset-form-rejected')).not.toBeNull();
    expect(text('fi-pset-form-total')).toBe('150');
    expect(text('fi-pset-form-remaining')).toBe('100.5');
    // Saved lines show their payable's posting date and purchase invoice (WU-FI-006c5), not "—".
    expect(text('fi-pset-form-line-10')).toContain('Purchase invoice #910');
    expect(text('fi-pset-form-line-10')).toContain('2026-11-30');
    expect(text('fi-pset-form-line-12')).toContain('Purchase invoice #912');
    expect(text('fi-pset-form-line-12')).toContain('2026-12-02');
    expect(text('fi-pset-form-line-12')).not.toContain('—');
    view.save();
    const put = http.expectOne(r => r.url === `${API}/5` && r.method === 'PUT');
    expect(JSON.parse(put.request.body as string).version).toBe(2);
    put.flush(JSON.stringify({ status: 400, errors: { 'lines[1].amount': ['bad'] } }), { status: 400, statusText: 'Bad' });
    fixture.detectChanges();
    expect(text('fi-pset-line-issue-12')).toContain('was refused');
    expect(text('fi-pset-line-issue-10')).toBeNull();
    view.save();
    http.expectOne(r => r.method === 'PUT').flush(JSON.stringify({ status: 422, errorCode: 'FI.PAYMENT_SETTLEMENT.ALLOCATION_INVALID',
      lineErrors: [{ line: 1, payableId: 10, reason: 'FI.PAYMENT_SETTLEMENT.LINE.EXCEEDS_OPEN' },
        { line: 2, payableId: 12, reason: 'FI.PAYMENT_SETTLEMENT.LINE.SOMETHING_NEW' }] }), { status: 422, statusText: 'x' });
    const refresh = http.expectOne(r => r.url === SOURCES);
    expect(['supplierId', 'to', 'openOnly', 'pageSize'].map(k => refresh.request.params.get(k))).toEqual(['7', null, 'true', '200']);
    refresh.flush(JSON.stringify({ items: [open(10, '30.5')], totalCount: 1, page: 1, pageSize: 200 }));
    fixture.detectChanges();
    expect(text('fi-pset-form-open-10')).toBe('30.5');
    expect(text('fi-pset-form-open-12')).toBe('0');
    expect(view.draft.lines.map(l => l.amount)).toEqual(['100', '50']);
    expect(text('fi-pset-form-error')).toContain('Some lines cannot be written off');
    expect(text('fi-pset-line-issue-10')).toContain("more than the payable's current open amount");
    expect(text('fi-pset-line-issue-12')).toBe('this line cannot be written off.');
    expect(by('fi-pset-form-reload')).toBeNull();
    view.amountChanged(0, '30.5'); view.removeLine(1);
    view.save();
    http.expectOne(r => r.method === 'PUT').flush(JSON.stringify({ status: 422, errorCode: 'FI.PAYMENT_SETTLEMENT.PAYMENT_INSUFFICIENT' }),
      { status: 422, statusText: 'x' });
    fixture.detectChanges();
    expect(text('fi-pset-issue-paymentId')).toContain("unapplied amount is less than the write-off total");
    expect(text('fi-pset-line-issue-10')).toBeNull();
  });

  it('FI-PSET-UI-017 a pending write-off opens read-only with the reason; a stale save (409) offers reload', async () => {
    const { fixture, http, view, by, text } = setup('5');
    http.expectOne(`${API}/5`).flush(detail('Pending'));
    fixture.detectChanges();
    expect(text('fi-pset-form-locked')).toContain('waiting for approval');
    expect((by('fi-pset-save') as HTMLButtonElement).disabled).toBe(true);
    await fixture.whenStable(); fixture.detectChanges();
    expect((by('fi-pset-form-amount-10') as HTMLInputElement).disabled).toBe(true);
    expect(view.hasUnsavedChanges()).toBe(false);
    view.save(); http.expectNone(`${API}/5`);
    view.lockedKey.set(null);
    view.save();
    http.expectOne(r => r.method === 'PUT').flush(JSON.stringify({ status: 409, errorCode: 'COMMON.CONCURRENCY.CONFLICT' }), { status: 409, statusText: 'x' });
    fixture.detectChanges();
    by('fi-pset-form-reload')!.click();
    http.expectOne(`${API}/5`).flush(detail('Draft', { version: 3 }));
    fixture.detectChanges();
    expect(by('fi-pset-form-error')).toBeNull();
    expect(by('fi-pset-form-locked')).toBeNull();
  });

  it('FI-PSET-UI-018 a 500 on read shows the trace ID and no form; a company switch leaves for the list without asking', () => {
    const { fixture, http, by, text, view, navigate } = setup('5');
    http.expectOne(`${API}/5`).flush(JSON.stringify({ status: 500, traceId: 'trace-77' }), { status: 500, statusText: 'x' });
    fixture.detectChanges();
    expect(text('fi-pset-form-error')).toContain('trace-77');
    expect(by('fi-pset-form')).toBeNull();
    company.set({ id: 2 });
    TestBed.tick();
    expect(view.hasUnsavedChanges()).toBe(false);
    expect(navigate).toHaveBeenCalledWith('/ap/payment-settlements');
  });

  it('FI-SETLBL-001/004 picker, lines and button names show the invoice number, #id without one; the request carries only IDs', () => {
    const { fixture, http, view, text, by } = setup(null);
    fixture.detectChanges();
    select.mockReturnValueOnce(of([payment()]));
    view.pickPayment();
    let shown: string[] = [];
    select.mockImplementationOnce((options: SelectDialogOptions<unknown>) => {
      const rows = [{ ...open(10, '20'), sourceDocumentNo: 'INV-10' }, { ...open(12, '30'), sourceDocumentNo: null }, open(14, '40')];
      const column = options.columns.find(c => c.key === 'payableId')!;
      shown = rows.map(row => String(column.value(row)));
      return of(rows);
    });
    view.pickPayables(); fixture.detectChanges();
    expect(shown).toEqual(['INV-10', '#12', '#14']);
    expect(text('fi-pset-form-line-10')).toContain('INV-10');
    expect(text('fi-pset-form-line-10')).not.toContain('#');
    // Without a number the internal ID and the source invoice ID identify the line.
    expect(text('fi-pset-form-line-12')).toContain('#12');
    expect(text('fi-pset-form-line-12')).toContain('nvoice #912');
    expect(by('fi-pset-form-amount-10')!.getAttribute('aria-label')).toContain('INV-10');
    expect(by('fi-pset-form-remove-12')!.getAttribute('aria-label')).toContain('#12');
    view.save();
    const post = http.expectOne(r => r.url === API && r.method === 'POST');
    expect(JSON.parse(post.request.body as string).lines).toEqual([{ payableId: 10, amount: 20 }, { payableId: 12, amount: 30 },
      { payableId: 14, amount: 40 }]);
    post.flush(detail('Draft'));
  });

  it('FI-SETLBL-008 400, 409, 422, 500 and a lost connection keep the saved line labels beside their message', () => {
    const { fixture, http, view, text } = setup('5');
    http.expectOne(`${API}/5`).flush(detail('Draft', { lines: [{ lineNo: 1, payableId: 10, amount: '20', payableOpenAmount: '100', sourceDocumentNo: 'INV-10' },
      { lineNo: 2, payableId: 12, amount: '30', payableOpenAmount: '80', sourceDocumentNo: null }] }));
    fixture.detectChanges();
    const labels = () => {
      fixture.detectChanges();
      expect(text('fi-pset-form-line-10')).toContain('INV-10');
      expect(text('fi-pset-form-line-12')).toContain('#12');
      expect(view.draft.lines.map(l => [l.payableId, l.amount])).toEqual([[10, '20'], [12, '30']]);
    };
    const refuse = (status: number, body: object) => {
      view.save();
      http.expectOne(r => r.method === 'PUT').flush(JSON.stringify({ status, ...body }), { status, statusText: 'x' });
    };
    labels();
    refuse(400, { errors: { 'lines[0].amount': ['bad'] } }); labels();
    expect(text('fi-pset-line-issue-10')).toContain('was refused');
    refuse(409, { errorCode: 'COMMON.CONCURRENCY.CONFLICT' }); labels();
    expect(text('fi-pset-form-error')).toContain('Reload');
    refuse(500, { traceId: 'trace-lbl-500' }); labels();
    expect(text('fi-pset-form-error')).toContain('trace-lbl-500');
    view.save();
    http.expectOne(r => r.method === 'PUT').error(new ProgressEvent('timeout')); labels();
    expect(text('fi-pset-form-error')).not.toBeNull();
    refuse(422, { errorCode: 'FI.PAYMENT_SETTLEMENT.ALLOCATION_INVALID', lineErrors: [{ line: 1, payableId: 10, reason: 'FI.PAYMENT_SETTLEMENT.LINE.EXCEEDS_OPEN' }] });
    // The re-read of the open amounts has no number this time (SD/PUR could not label it): the saved label stays.
    http.expectOne(r => r.url === SOURCES).flush(JSON.stringify({ items: [open(10, '15'), open(12, '80')], totalCount: 2, page: 1, pageSize: 200 }));
    labels();
    expect(text('fi-pset-line-issue-10')).toContain('open amount');
    expect(text('fi-pset-form-open-10')).toBe('15');
  });
});
