import { HttpRequest, provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ANIMATION_MODULE_TYPE, ChangeDetectorRef, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { ActivatedRoute, convertToParamMap, provideRouter, Router } from '@angular/router';
import { provideNzIcons } from 'ng-zorro-antd/icon';
import { of } from 'rxjs';
import { vi } from 'vitest';
import { provideTestTranslations } from '../../../testing/i18n-fixtures';
import { PermissionService } from '../../core/auth/permission.service';
import { CompanyContextService } from '../../core/company/company-context.service';
import { APP_ICONS } from '../../core/icons';
import { ErpDialogService } from '../../shared/dialogs/dialog.service';
import { PurchaseInvoiceForm, purchaseInvoiceFieldErrors, supplierInvoiceNumberIssue } from './purchase-invoice-form';
import { PurchaseInvoicePage } from './purchase-invoice-page';
import { PurchaseInvoiceDraft, PurchaseInvoiceLineDraft, purchaseInvoiceBody, purchaseInvoiceLineAmounts,
  sumAmountText } from './purchase-invoice.service';

const API = '/api/v1/pur/invoices';
const settle = async () => { for (let i = 0; i < 5; i++) await new Promise(resolve => setTimeout(resolve, 0)); };
const row = (patch: Partial<PurchaseInvoiceLineDraft> = {}): PurchaseInvoiceLineDraft => ({ lineNo: null, receiptLineId: 501,
  quantity: '1', unitPrice: '2', taxRatePercent: '5', ...patch });
const draft = (lines: PurchaseInvoiceLineDraft[], patch: Partial<PurchaseInvoiceDraft> = {}): PurchaseInvoiceDraft =>
  ({ purchaseOrderId: 40, supplierId: 5, currency: 'USD', supplierInvoiceNumber: 'INV-1', businessDate: '2028-02-29', lines, ...patch });
const order = { id: 40, documentNo: 'PO-0040', businessDate: '2028-02-01', supplierId: 5, supplierCode: 'SUP5', supplierName: 'Acme',
  currency: 'USD', invoiceableLineCount: 2 };
const line = (id: number, no: number, patch: string) => `{"receiptId":90,"receiptDocumentNo":"GR-0090","receiptDate":"2028-02-10",
  "receiptLineId":${id},"receiptLineNumber":${no},"purchaseOrderLineId":${id - 400},"orderLineNumber":${no},${patch}}`;
/** Raw JSON text so exact decimals survive parsing. */
const linesJson = (invoiceable1 = '6.500000') => `{"order":${JSON.stringify(order)},"lines":[
  ${line(501, 1, `"materialId":7,"materialCode":"ITM7","materialName":"Bolt","unitPrice":1.005000,"taxRatePercent":5.0000,
   "receivedQuantity":10.000000,"postedReturned":2,"pendingReturnReserved":0.5,"postedInvoiced":1,"matchedReserved":0,
   "invoiceableQuantity":${invoiceable1}`)},
  ${line(502, 2, `"materialId":8,"materialCode":"ITM8","materialName":"Resin","unitPrice":12.345678,"taxRatePercent":0,
   "receivedQuantity":5,"postedReturned":0,"pendingReturnReserved":0,"postedInvoiced":0,"matchedReserved":0,"invoiceableQuantity":5`)},
  ${line(503, 3, `"materialId":9,"materialCode":"ITM9","materialName":"Cable","unitPrice":1,"taxRatePercent":5,
   "receivedQuantity":4,"postedReturned":0,"pendingReturnReserved":0,"postedInvoiced":4,"matchedReserved":0,"invoiceableQuantity":0`)}]}`;
const detailJson = (status = 'Draft') => `{"id":77,"supplierId":5,"purchaseOrderId":40,"supplierInvoiceNumber":"INV-77",
  "businessDate":"2028-02-20","currency":"USD","status":"${status}","totalNet":3.0150,"totalTax":0.1508,"totalGross":3.1658,"version":4,
  "createdAt":"2028-02-20T01:00:00Z","createdBy":1,"updatedAt":null,"resolutions":[],
  "lines":[{"id":1,"lineNo":3,"receiptLineId":503,"quantity":2.000000,"unitPrice":1.100000,"taxRatePercent":5.0000,"net":2.2000,
  "tax":0.1100,"gross":2.3100,"differences":[]}]}`;
const unprocessable = { status: 422, statusText: 'Unprocessable' };

describe('PUR-INV-UI 介面 4.20 rules (WU-PUR-008c2b)', () => {
  it('PUR-INV-UI-020 line amounts mirror BR-PUR-036e: round to 4 decimals half away from zero, exact beyond double precision', () => {
    expect(purchaseInvoiceLineAmounts('3', '1.005', '5')).toEqual({ net: '3.0150', tax: '0.1508', gross: '3.1658' });
    expect(purchaseInvoiceLineAmounts('1', '0.00005', '12.5')).toEqual({ net: '0.0001', tax: '0.0000', gross: '0.0001' });
    expect(purchaseInvoiceLineAmounts('0.333333', '0.00015', '0')).toEqual({ net: '0.0000', tax: '0.0000', gross: '0.0000' });
    expect(purchaseInvoiceLineAmounts('9999999999999.999999', '99.999999', '0').net).toBe('999999989999999.9999');
    expect(purchaseInvoiceLineAmounts('7', '0.15', '100')).toEqual({ net: '1.0500', tax: '1.0500', gross: '2.1000' });
    expect(sumAmountText(['0.1', '0.2', '999999999999999.7'])).toBe('1000000000000000.0000');
  });

  it('PUR-INV-UI-021 reports every invalid header and invoiced row without sending; blank rows are skipped', () => {
    expect(supplierInvoiceNumberIssue('   ')).toBe('required');
    expect(supplierInvoiceNumberIssue(' ' + 'A'.repeat(80) + ' ')).toBeNull();
    expect(supplierInvoiceNumberIssue('A'.repeat(81))).toBe('tooLong');
    expect(supplierInvoiceNumberIssue('INV​1')).toBe('invalid');
    expect(supplierInvoiceNumberIssue('INV\uD800')).toBe('invalid');
    expect(supplierInvoiceNumberIssue('發票😀-1')).toBeNull();
    expect(purchaseInvoiceFieldErrors(draft([], { purchaseOrderId: null, supplierInvoiceNumber: '', businessDate: '2027-02-29' })))
      .toEqual(['purchaseOrderId', 'supplierInvoiceNumber.required', 'businessDate']);
    expect(purchaseInvoiceFieldErrors(draft([row({ quantity: ' ' })]))).toEqual(['lines']);
    expect(purchaseInvoiceFieldErrors(draft([
      row({ quantity: '0' }),
      row({ quantity: '1.1234567' }),
      row({ unitPrice: '-1' }),
      row({ unitPrice: '10000000000000' }),
      row({ taxRatePercent: '100.0001' }),
      row({ taxRatePercent: '5.12345' }),
      row({ quantity: '9999999999999.999999', unitPrice: '99.999999', taxRatePercent: '1' }),
      row({ quantity: '' , unitPrice: 'x' }),
    ]))).toEqual(['lines.0.quantity', 'lines.1.quantity', 'lines.2.unitPrice', 'lines.3.unitPrice', 'lines.4.taxRatePercent',
      'lines.5.taxRatePercent', 'lines.6.amount']);
    // Two lines each below the limit but together at 10^15 exceed the invoice total.
    expect(purchaseInvoiceFieldErrors(draft([row({ quantity: '5000000000000', unitPrice: '100', taxRatePercent: '0' }),
      row({ quantity: '5000000000000', unitPrice: '100', taxRatePercent: '0' })]))).toEqual(['totals']);
    expect(purchaseInvoiceFieldErrors(draft([row({ quantity: '9999999999999.999999', unitPrice: '0', taxRatePercent: '100' })]))).toEqual([]);
  });

  it('PUR-INV-UI-020 body: only invoiced rows, trimmed number, exact decimal text, saved numbers kept and new rows above them', () => {
    expect(purchaseInvoiceBody(draft([
      row({ lineNo: 2, receiptLineId: 502, quantity: ' 2.500000 ', unitPrice: '12.345678', taxRatePercent: '0' }),
      row({ receiptLineId: 501, quantity: '' }),
      row({ receiptLineId: 503, quantity: '3', unitPrice: '1.005', taxRatePercent: ' 5 ' }),
    ], { supplierInvoiceNumber: '  INV-9  ' }), 4)).toEqual({ supplierId: 5, purchaseOrderId: 40, currency: 'USD',
      businessDate: '2028-02-29', supplierInvoiceNumber: 'INV-9', lines: [
        { lineNumber: 2, receiptLineId: 502, quantity: '2.500000', unitPrice: '12.345678', taxRatePercent: '0',
          net: '30.8642', tax: '0.0000', gross: '30.8642' },
        { lineNumber: 4, receiptLineId: 503, quantity: '3', unitPrice: '1.005', taxRatePercent: '5',
          net: '3.0150', tax: '0.1508', gross: '3.1658' }] });
  });
});

describe('PUR-INV-UI 介面 4.20／4.21 form (WU-PUR-008c2b)', () => {
  let granted: string[];
  let select: ReturnType<typeof vi.fn>;
  let success: ReturnType<typeof vi.fn>;
  let confirm: ReturnType<typeof vi.fn>;
  let picks: unknown[][];
  let company: ReturnType<typeof signal<{ id: number }>>;
  let routeId: string | null;
  beforeEach(() => {
    granted = ['PUR.INVOICE.CREATE', 'PUR.INVOICE.EDIT', 'PUR.INVOICE.VIEW'];
    picks = []; routeId = null;
    select = vi.fn(() => of(picks.shift() ?? null)); success = vi.fn(); confirm = vi.fn(() => of(true));
    company = signal({ id: 1 });
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter([]),
      ...provideTestTranslations('en'), provideNzIcons(APP_ICONS), { provide: ANIMATION_MODULE_TYPE, useValue: 'NoopAnimations' },
      { provide: ErpDialogService, useValue: { select, success, confirm } },
      { provide: CompanyContextService, useValue: { current: company } },
      { provide: ActivatedRoute, useFactory: () => ({ snapshot: { paramMap: convertToParamMap(routeId ? { id: routeId } : {}),
        queryParamMap: convertToParamMap({}) } }) },
      { provide: PermissionService, useValue: { has: (c: string) => granted.includes(c), hasAny: (c: string[]) => c.some(x => granted.includes(x)) } }] });
  });
  afterEach(() => TestBed.inject(HttpTestingController).verify());

  const isLines = (r: HttpRequest<unknown>) => r.url === `${API}/order-options/40/lines` && r.method === 'GET';
  const isPost = (r: HttpRequest<unknown>) => r.url === API && r.method === 'POST';
  const isPut = (r: HttpRequest<unknown>) => r.url === `${API}/77` && r.method === 'PUT';
  const isEdit = (r: HttpRequest<unknown>) => r.url === `${API}/77/edit` && r.method === 'GET';
  async function open() {
    const fixture = TestBed.createComponent(PurchaseInvoiceForm);
    fixture.detectChanges(); await settle(); fixture.detectChanges();
    const http = TestBed.inject(HttpTestingController);
    const element = fixture.nativeElement as HTMLElement;
    const by = (id: string) => element.querySelector<HTMLElement>(`[data-testid="${id}"]`);
    const text = (id: string) => by(id)?.textContent?.replace(/\s+/g, ' ').trim() ?? null;
    const view = fixture.componentRef.injector.get(ChangeDetectorRef);
    const refresh = async () => { view.markForCheck(); fixture.detectChanges(); await settle(); view.markForCheck(); fixture.detectChanges(); };
    return { fixture, http, by, text, refresh, form: fixture.componentInstance };
  }
  async function withOrder() {
    const ctx = await open();
    picks.push([order]); ctx.form.chooseOrder();
    await ctx.refresh();
    expect(ctx.text('pur-iv-form-lines-loading')).toBe('Loading posted receipt lines…');
    ctx.http.expectOne(isLines).flush(linesJson());
    await ctx.refresh();
    return ctx;
  }
  async function editing(status = 'Draft') {
    routeId = '77';
    const ctx = await open();
    ctx.http.expectOne(isEdit).flush(detailJson(status));
    await ctx.refresh();
    if (status === 'Draft') { ctx.http.expectOne(isLines).flush(linesJson()); await ctx.refresh(); }
    return ctx;
  }

  it('PUR-INV-UI-020 choose an order, prices / tax prefilled from the order, live exact amounts and totals, save opens the saved detail', async () => {
    const ctx = await open();
    expect(ctx.text('pur-iv-form-order-hint')).toContain('Choose an approved purchase order with invoiceable receipts first');
    expect((ctx.by('pur-iv-form-save') as HTMLButtonElement).disabled).toBe(true);
    picks.push([order]); ctx.form.chooseOrder();
    const options = select.mock.calls[0][0];
    expect(options.columns.map((c: { key: string }) => c.key)).toEqual(['documentNo', 'businessDate', 'supplier', 'currency', 'invoiceableLineCount']);
    options.load({ page: 2, pageSize: 10, keyword: ' PO-4 ' }).subscribe();
    const optionReq = ctx.http.expectOne(r => r.url === `${API}/order-options`);
    expect(optionReq.request.params.toString()).toBe('page=2&pageSize=10&keyword=PO-4');
    optionReq.flush('{"items":[],"totalCount":0,"page":2,"pageSize":10}');
    ctx.http.expectOne(isLines).flush(linesJson());
    await ctx.refresh();
    expect(ctx.text('pur-iv-form-supplier')).toBe('SUP5 · Acme · USD');
    // The fully invoiced receipt line 503 is not offered on a new invoice.
    expect(ctx.form.draft.lines.map(l => [l.receiptLineId, l.unitPrice, l.taxRatePercent])).toEqual([[501, '1.005', '5'], [502, '12.345678', '0']]);
    expect(ctx.text('pur-iv-form-line-0')).toContain('Receipt GR-0090 (2028-02-10) · line 1 · order line 1');
    expect(ctx.text('pur-iv-form-material-0')).toBe('ITM7 · Bolt');
    expect(ctx.text('pur-iv-form-open-0')).toBe(
      'Received 10 · returned 2 · pending return 0.5 · invoiced 1 · reserved by matching 0 · invoiceable 6.5');
    expect(ctx.text('pur-iv-form-baseline-0')).toBe('Order unit price 1.005 · tax rate 5%');
    expect(ctx.text('pur-iv-form-total-gross')).toBe('0 USD');

    ctx.form.draft.supplierInvoiceNumber = '  INV-2028-001 ';
    ctx.form.draft.businessDate = '2028-02-29';
    ctx.form.draft.lines[0].quantity = '3';
    ctx.form.draft.lines[1].quantity = '2.5';
    ctx.form.draft.lines[1].unitPrice = '12.5';
    await ctx.refresh();
    expect(ctx.text('pur-iv-form-amounts-0')).toBe('Net 3.015 · tax 0.1508 · gross 3.1658 USD');
    expect(ctx.text('pur-iv-form-amounts-1')).toBe('Net 31.25 · tax 0 · gross 31.25 USD');
    expect(ctx.text('pur-iv-form-total-net')).toBe('34.265 USD');
    expect(ctx.text('pur-iv-form-total-gross')).toBe('34.4158 USD');
    expect(ctx.by('pur-iv-form-price-diff-0')).toBeNull();
    expect(ctx.text('pur-iv-form-price-diff-1')).toBe('Differs from the order unit price 12.345678; matching will report a difference to accept or reject.');
    expect(ctx.form.hasUnsavedChanges()).toBe(true);
    ctx.form.save();
    await ctx.refresh();
    expect(ctx.text('pur-iv-form-save')).toBe('Processing…');
    expect((ctx.by('pur-iv-form-save') as HTMLButtonElement).disabled).toBe(true);
    const post = ctx.http.expectOne(isPost);
    expect(post.request.body).toEqual({ supplierId: 5, purchaseOrderId: 40, currency: 'USD', businessDate: '2028-02-29',
      supplierInvoiceNumber: 'INV-2028-001', lines: [
        { lineNumber: 1, receiptLineId: 501, quantity: '3', unitPrice: '1.005', taxRatePercent: '5', net: '3.0150', tax: '0.1508', gross: '3.1658' },
        { lineNumber: 2, receiptLineId: 502, quantity: '2.5', unitPrice: '12.5', taxRatePercent: '0', net: '31.2500', tax: '0.0000', gross: '31.2500' }] });
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigateByUrl').mockResolvedValue(true);
    post.flush('{"id":88,"version":1}', { status: 201, statusText: 'Created' });
    await ctx.refresh();
    expect(success).toHaveBeenCalledWith('pur.invoice.form.saved', { number: 'INV-2028-001', count: 2 });
    expect(navigate).toHaveBeenCalledWith('/pur/purchase-invoices?id=88');
    expect(ctx.form.hasUnsavedChanges()).toBe(false);
  });

  it('PUR-INV-UI-021 invalid input explains each field and sends nothing; above invoiceable and a changed tax rate only warn', async () => {
    const ctx = await withOrder();
    ctx.form.draft.supplierInvoiceNumber = 'A'.repeat(81);
    ctx.form.draft.businessDate = '2028-02-30';
    ctx.form.draft.lines[0].quantity = '6.500001';
    ctx.form.draft.lines[0].taxRatePercent = '6';
    ctx.form.draft.lines[1].quantity = '1';
    ctx.form.draft.lines[1].taxRatePercent = '101';
    ctx.form.save();
    await ctx.refresh();
    ctx.http.expectNone(isPost);
    expect(ctx.text('pur-iv-form-error')).toContain('Some fields need attention. The purchase invoice was not saved.');
    expect(ctx.text('pur-iv-form-number-error')).toBe('The supplier invoice number can have at most 80 characters.');
    expect(ctx.text('pur-iv-form-date-error')).toBe('Enter a valid invoice date.');
    expect(ctx.text('pur-iv-form-rate-error-1')).toBe('Enter a tax rate from 0 to 100 with at most 4 decimals.');
    expect(ctx.text('pur-iv-form-amounts-1')).toBe('Amounts are calculated once quantity, unit price and tax rate are all valid.');
    expect(ctx.text('pur-iv-form-over-0')).toBe('Above the invoiceable quantity 6.5. The draft can be saved, but matching will refuse it.');
    expect(ctx.text('pur-iv-form-rate-diff-0')).toBe('Differs from the order tax rate 5%; matching will report a difference to accept or reject.');

    ctx.form.draft.lines.forEach(l => { l.quantity = ''; });
    ctx.form.draft.supplierInvoiceNumber = 'INV-1'; ctx.form.draft.businessDate = '2028-02-29';
    ctx.form.save();
    await ctx.refresh();
    ctx.http.expectNone(isPost);
    expect(ctx.text('pur-iv-form-lines-issue')).toBe('Enter an invoice quantity on 1 to 1000 lines.');
  });

  it('PUR-INV-UI-022 refusals: 409 duplicate number beside the field, 422 source refreshes the lines, 400 row paths, lock keeps input', async () => {
    const ctx = await withOrder();
    Object.assign(ctx.form.draft, { supplierInvoiceNumber: 'INV-1', businessDate: '2028-02-29' });
    ctx.form.draft.lines[1].quantity = '2';
    ctx.form.save();
    ctx.http.expectOne(isPost).flush('{"errorCode":"PUR.INVOICE.NUMBER_EXISTS"}', { status: 409, statusText: 'Conflict' });
    await ctx.refresh();
    expect(ctx.text('pur-iv-form-error')).toContain('This supplier already has an invoice with this number');
    expect(ctx.text('pur-iv-form-error')).toContain('The purchase invoice was not saved; nothing changed.');
    expect(ctx.text('pur-iv-form-number-error')).toContain('This supplier already has an invoice with this number');
    expect(ctx.by('pur-iv-form-reload')).toBeNull();

    ctx.form.save();
    ctx.http.expectOne(isPost).flush('{"errorCode":"PUR.INVOICE.INVALID_SOURCE_IDENTITY"}', unprocessable);
    ctx.http.expectOne(isLines).flush(linesJson('0.5'));
    await ctx.refresh();
    expect(ctx.text('pur-iv-form-error')).toContain('The receipt lines were refreshed; nothing was saved.');
    expect(ctx.text('pur-iv-form-open-0')).toContain('invoiceable 0.5');
    expect(ctx.form.draft.lines[1].quantity).toBe('2');
    expect(ctx.by('pur-iv-form-number-error')).toBeNull();

    ctx.form.save();
    ctx.http.expectOne(isPost).flush(JSON.stringify({ errors: { 'lines[0].unitPrice': ['bad'], supplierInvoiceNumber: ['bad'] } }),
      { status: 400, statusText: 'Bad Request' });
    await ctx.refresh();
    expect(ctx.text('pur-iv-form-server-1')).toBe('Receipt line GR-0090-2 · Unit price: The server rejected this value. Check it and save again.');
    expect(ctx.text('pur-iv-form-number-error')).toBe('Supplier invoice number: The server rejected this value. Check it and save again.');

    ctx.form.save();
    ctx.http.expectOne(isPost).flush('{"errorCode":"PUR.INVOICE.DRAFT_LOCK_UNAVAILABLE"}', { status: 409, statusText: 'Conflict' });
    await ctx.refresh();
    expect(ctx.text('pur-iv-form-error')).toContain('your input is kept');
    expect(ctx.form.draft.lines[1].quantity).toBe('2');
    expect(success).not.toHaveBeenCalled();
  });

  it('PUR-INV-UI-023 a 500 or a lost connection never claims nothing changed; 500 shows the trace ID', async () => {
    const ctx = await withOrder();
    Object.assign(ctx.form.draft, { supplierInvoiceNumber: 'INV-1', businessDate: '2028-02-29' });
    ctx.form.draft.lines[0].quantity = '1';
    ctx.form.save();
    ctx.http.expectOne(isPost).flush('{"errorCode":"COMMON.INTERNAL","traceId":"trace-iv-1"}', { status: 500, statusText: 'Server Error' });
    await ctx.refresh();
    expect(ctx.text('pur-iv-form-error')).toContain('It cannot be confirmed whether the purchase invoice was saved.');
    expect(ctx.text('pur-iv-form-error')).not.toContain('nothing changed');
    expect(ctx.text('pur-iv-form-error')).toContain('trace-iv-1');
    ctx.form.save();
    ctx.http.expectOne(isPost).error(new ProgressEvent('timeout'), { status: 0, statusText: 'Unknown Error' });
    await ctx.refresh();
    expect(ctx.text('pur-iv-form-error')).toContain('Check the purchase invoice list before saving again.');
  });

  it('PUR-INV-UI-024 changing the order after typing asks first; an unreadable order explains; company switch clears', async () => {
    const ctx = await withOrder();
    ctx.form.draft.lines[0].unitPrice = '9';
    confirm.mockReturnValueOnce(of(false));
    picks.push([{ ...order, id: 41, documentNo: 'PO-0041' }]); ctx.form.chooseOrder();
    expect(confirm).toHaveBeenCalledWith(expect.objectContaining({ titleKey: 'pur.invoice.form.changeOrderConfirm' }));
    expect(ctx.form.draft.purchaseOrderId).toBe(40);
    picks.push([{ ...order, id: 41, documentNo: 'PO-0041' }]); ctx.form.chooseOrder();
    ctx.http.expectOne(r => r.url === `${API}/order-options/41/lines`).flush('{"errorCode":"PUR.INVOICE.INVALID_SOURCE_IDENTITY"}', unprocessable);
    await ctx.refresh();
    expect(ctx.text('pur-iv-form-lines-error')).toContain('cannot be read (not approved, deleted or in another company)');
    expect(ctx.form.draft.purchaseOrderId).toBeNull();
    company.set({ id: 2 });
    await ctx.refresh();
    expect(ctx.by('pur-iv-form-lines-error')).toBeNull();
    expect(ctx.text('pur-iv-form-order')).toBe('Choose purchase order');
  });

  it('PUR-INV-UI-025 revision: saved rows first (also a fully invoiced line), saved price kept, PUT keeps numbers and numbers new rows above', async () => {
    const ctx = await editing();
    expect(ctx.text('pur-iv-form-title')).toBe('Edit purchase invoice INV-77');
    expect(ctx.text('pur-iv-form-order-locked')).toBe('PO-0040 · 2028-02-01');
    expect(ctx.form.draft.lines.map(l => [l.lineNo, l.receiptLineId, l.quantity, l.unitPrice])).toEqual([
      [3, 503, '2', '1.1'], [null, 501, '', '1.005'], [null, 502, '', '12.345678']]);
    expect(ctx.text('pur-iv-form-price-diff-0')).toContain('Differs from the order unit price 1');
    expect(ctx.form.hasUnsavedChanges()).toBe(false);
    ctx.form.draft.lines[1].quantity = '1';
    ctx.form.save();
    const put = ctx.http.expectOne(isPut);
    expect(put.request.params.get('version')).toBe('4');
    expect((put.request.body as { lines: { lineNumber: number; receiptLineId: number }[] }).lines
      .map(l => [l.lineNumber, l.receiptLineId])).toEqual([[3, 503], [4, 501]]);
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigateByUrl').mockResolvedValue(true);
    put.flush('{"id":77,"version":5}');
    await ctx.refresh();
    expect(success).toHaveBeenCalledWith('pur.invoice.form.updated', { number: 'INV-77', count: 2 });
    expect(navigate).toHaveBeenCalledWith('/pur/purchase-invoices?id=77');
  });

  it('PUR-INV-UI-025 revision 409 keeps the input and offers a confirmed reload; NOT_DRAFT re-reads and hides the form', async () => {
    const ctx = await editing();
    ctx.form.draft.lines[0].quantity = '1.5';
    ctx.form.save();
    ctx.http.expectOne(isPut).flush('{"errorCode":"COMMON.CONCURRENCY.CONFLICT"}', { status: 409, statusText: 'Conflict' });
    await ctx.refresh();
    expect(ctx.form.draft.lines[0].quantity).toBe('1.5');
    (ctx.by('pur-iv-form-reload') as HTMLButtonElement).click();
    expect(confirm).toHaveBeenCalledWith(expect.objectContaining({ titleKey: 'pur.invoice.form.reloadConfirm' }));
    ctx.http.expectOne(isEdit).flush(detailJson());
    ctx.http.expectOne(isLines).flush(linesJson());
    await ctx.refresh();
    expect(ctx.form.draft.lines[0].quantity).toBe('2');

    ctx.form.save();
    ctx.http.expectOne(isPut).flush('{"errorCode":"PUR.INVOICE.NOT_DRAFT"}', unprocessable);
    ctx.http.expectOne(isEdit).flush(detailJson('Matched'));
    await ctx.refresh();
    expect(ctx.text('pur-iv-form-error')).toContain('no longer a draft');
    expect(ctx.text('pur-iv-form-not-editable')).toContain('"Matched"');
    expect(ctx.by('pur-iv-form-save')).toBeNull();
  });

  it('PUR-INV-UI-025 a Disputed invoice shows no form', async () => {
    const ctx = await editing('Disputed');
    expect(ctx.text('pur-iv-form-not-editable')).toContain('Only a draft invoice can be edited');
    expect(ctx.by('pur-iv-form-save')).toBeNull();
  });

  it('PUR-INV-UI-025 a missing invoice says not found', async () => {
    routeId = '78';
    const other = await open();
    other.http.expectOne(`${API}/78/edit`).flush('{"errorCode":"PUR.INVOICE.NOT_FOUND"}', { status: 404, statusText: 'Not Found' });
    await other.refresh();
    expect(other.text('pur-iv-form-load-error')).toContain('This purchase invoice cannot be found.');
  });

  it('PUR-INV-UI-026 4.19 shows "New invoice" only with CREATE, "Edit" only on a Draft with EDIT, and opens ?id= after saving', async () => {
    TestBed.overrideProvider(ActivatedRoute, { useValue: { snapshot: { paramMap: convertToParamMap({}), queryParamMap: convertToParamMap({ id: '77' }) } } });
    const fixture = TestBed.createComponent(PurchaseInvoicePage);
    fixture.detectChanges(); await settle();
    const http = TestBed.inject(HttpTestingController);
    http.match(r => r.url === API && r.method === 'GET').forEach(r => r.flush('{"items":[],"totalCount":0,"page":1,"pageSize":20}'));
    http.expectOne(`${API}/77`).flush(detailJson());
    fixture.detectChanges(); await settle(); fixture.detectChanges();
    const el = fixture.nativeElement as HTMLElement;
    expect(el.querySelector('[data-testid="pur-invoice-new"]')?.getAttribute('href')).toBe('/pur/purchase-invoices/new');
    expect(el.querySelector('[data-testid="pur-invoice-edit"]')?.getAttribute('href')).toBe('/pur/purchase-invoices/77/edit');
    granted = ['PUR.INVOICE.VIEW'];
    fixture.componentInstance.view({ id: 77 } as never);
    fixture.detectChanges();
    http.expectOne(`${API}/77`).flush(detailJson());
    fixture.detectChanges(); await settle(); fixture.detectChanges();
    expect(el.querySelector('[data-testid="pur-invoice-edit"]')).toBeNull();
  });
});
