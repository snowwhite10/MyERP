import { HttpRequest, provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ANIMATION_MODULE_TYPE, ChangeDetectorRef, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { provideNzIcons } from 'ng-zorro-antd/icon';
import { of } from 'rxjs';
import { vi } from 'vitest';
import { provideTestTranslations } from '../../../testing/i18n-fixtures';
import { PermissionService } from '../../core/auth/permission.service';
import { CompanyContextService } from '../../core/company/company-context.service';
import { APP_ICONS } from '../../core/icons';
import { ErpDialogService } from '../../shared/dialogs/dialog.service';
import { PurchaseReturnForm, purchaseReturnFieldErrors } from './purchase-return-form';
import { PurchaseReturnDraft, PurchaseReturnLineDraft, purchaseReturnBody } from './purchase-return.service';

const API = '/api/v1/pur/purchase-returns';
const settle = async () => { for (let i = 0; i < 5; i++) await new Promise(resolve => setTimeout(resolve, 0)); };
const row = (patch: Partial<PurchaseReturnLineDraft> = {}): PurchaseReturnLineDraft => ({ lineNumber: null, receiptLineId: 501,
  trackingMode: 'None', quantity: '1', warehouseId: null, lots: [], serials: [], ...patch });
const draft = (lines: PurchaseReturnLineDraft[], patch: Partial<PurchaseReturnDraft> = {}): PurchaseReturnDraft =>
  ({ purchaseOrderId: 40, businessDate: '2028-02-29', lines, ...patch });
const order = { id: 40, documentNo: 'PO-0040', businessDate: '2028-02-01', supplierId: 5, supplierCode: 'SUP5', supplierName: 'Acme',
  currency: 'USD', returnableLineCount: 3 };
const line = (id: number, no: number, patch: string) => `{"receiptId":90,"receiptDocumentNo":"GR-0090","receiptDate":"2028-02-10",
  "receiptLineId":${id},"receiptLineNumber":${no},"warehouseId":8,"warehouseCode":"WH-A","warehouseName":"Main",${patch}}`;
/** Raw JSON text so exact decimals (13+6 digits) survive parsing. */
const linesJson = `{"order":${JSON.stringify(order)},"lines":[
  ${line(501, 1, `"materialId":7,"materialCode":"ITM7","materialName":"Bolt","trackingMode":"None","receivedQuantity":10.000000,
   "postedReturned":2,"pendingReturnReserved":1.5,"invoicedOrMatched":3.5,"returnableQuantity":6.500000,"uninvoicedReturnable":3.000000,
   "unitCost":3.100000,"tracking":[]`)},
  ${line(502, 2, `"materialId":8,"materialCode":"ITM8","materialName":"Resin","trackingMode":"Lot","receivedQuantity":5,
   "postedReturned":0,"pendingReturnReserved":0,"invoicedOrMatched":0,"returnableQuantity":5,"uninvoicedReturnable":5,"unitCost":2,
   "tracking":[{"seqNo":1,"lotNo":"L-1","serialNo":null,"quantity":3.000000},{"seqNo":2,"lotNo":"L-2","serialNo":null,"quantity":2}]`)},
  ${line(503, 3, `"materialId":9,"materialCode":"ITM9","materialName":"Scanner","trackingMode":"Serial","receivedQuantity":2,
   "postedReturned":0,"pendingReturnReserved":0,"invoicedOrMatched":0,"returnableQuantity":2,"uninvoicedReturnable":2,"unitCost":120,
   "tracking":[{"seqNo":1,"lotNo":null,"serialNo":"SN-1","quantity":1},{"seqNo":2,"lotNo":null,"serialNo":"SN-2","quantity":1}]`)},
  ${line(504, 4, `"materialId":10,"materialCode":"ITM10","materialName":"Cable","trackingMode":"None","receivedQuantity":4,
   "postedReturned":4,"pendingReturnReserved":0,"invoicedOrMatched":0,"returnableQuantity":0,"uninvoicedReturnable":0,"unitCost":1,"tracking":[]`)}]}`;
const savedJson = (status = 'Draft') => JSON.stringify({ id: 77, documentNo: 'PRT-0077', status, version: 4, purchaseOrderId: 40,
  purchaseOrderNo: 'PO-0040', supplierId: 5, currency: 'USD', businessDate: '2028-02-29', lines: [{ id: 1 }, { id: 2 }] });
const unprocessable = { status: 422, statusText: 'Unprocessable' };

describe('PUR-RET-UI 介面 4.17 rules (WU-PUR-007e5b)', () => {
  it('PUR-RET-UI-017 reports every invalid header, row and lot / serial pick without sending; blank rows and blank lots are skipped', () => {
    expect(purchaseReturnFieldErrors(draft([], { purchaseOrderId: null, businessDate: '2027-02-29' }))).toEqual(['purchaseOrderId', 'businessDate']);
    expect(purchaseReturnFieldErrors(draft([row({ quantity: '' })]))).toEqual(['lines']);
    const lot = (lotNo: string, captured: string, quantity: string) => ({ lotNo, captured, quantity });
    expect(purchaseReturnFieldErrors(draft([
      row({ quantity: '0' }),
      row({ quantity: '1.1234567' }),
      row({ quantity: '10000000000000' }),
      row({ trackingMode: 'Serial', quantity: '1.5', serials: ['SN-1'] }),
      row({ trackingMode: 'Lot', quantity: '3', lots: [lot('L-1', '3', '0'), lot('L-2', '2', '2.000001'), lot('L-3', '1', '')] }),
      row({ trackingMode: 'Lot', quantity: '1.5', lots: [lot('L-1', '3', '1'), lot('L-2', '2', '0.500001')] }),
      row({ trackingMode: 'Serial', quantity: '1', serials: ['SN-1', 'SN-2'] }),
      row({ quantity: '' }),
    ]))).toEqual(['lines.0.quantity', 'lines.1.quantity', 'lines.2.quantity', 'lines.3.serialWhole',
      'lines.4.lots.0.quantity', 'lines.4.lots.1.over', 'lines.5.trackingOver', 'lines.6.trackingOver']);
  });

  it('PUR-RET-UI-017 accepts the 13+6 digit maximum, a lot taken in full, incomplete picks and leap days', () => {
    expect(purchaseReturnFieldErrors(draft([
      row({ quantity: '9999999999999.999999' }),
      row({ trackingMode: 'Lot', quantity: '3.000000', lots: [{ lotNo: 'L-1', captured: '3', quantity: '3.000000' }] }),
      row({ trackingMode: 'Serial', quantity: '3.000000', serials: ['SN-1'] }),
      row({ trackingMode: 'Lot', quantity: '2', lots: [] }),
    ]))).toEqual([]);
  });

  it('PUR-RET-UI-016 body: only returned rows, saved numbers kept, new rows above them, null warehouse = receipt warehouse, picks per mode', () => {
    const body = purchaseReturnBody(draft([
      row({ lineNumber: 2, receiptLineId: 502, trackingMode: 'Lot', quantity: ' 2.500000 ',
        lots: [{ lotNo: 'L-1', captured: '3', quantity: ' 2.5 ' }, { lotNo: 'L-2', captured: '2', quantity: '' }] }),
      row({ receiptLineId: 501, quantity: '' }),
      row({ receiptLineId: 503, trackingMode: 'Serial', quantity: '2', warehouseId: 12, serials: ['SN-2', 'SN-1'] }),
      row({ receiptLineId: 501, quantity: '9999999999999.999999' }),
    ]), 4);
    expect(body).toEqual({ purchaseOrderId: 40, businessDate: '2028-02-29', lines: [
      { lineNumber: 2, receiptLineId: 502, quantity: '2.500000', warehouseId: null, tracking: [{ lotNo: 'L-1', quantity: '2.5' }] },
      { lineNumber: 4, receiptLineId: 503, quantity: '2', warehouseId: 12,
        tracking: [{ serialNo: 'SN-2', quantity: '1' }, { serialNo: 'SN-1', quantity: '1' }] },
      { lineNumber: 5, receiptLineId: 501, quantity: '9999999999999.999999', warehouseId: null, tracking: [] }] });
  });
});

describe('PUR-RET-UI 介面 4.17 create form (WU-PUR-007e5b)', () => {
  let granted: string[];
  let select: ReturnType<typeof vi.fn>;
  let success: ReturnType<typeof vi.fn>;
  let confirm: ReturnType<typeof vi.fn>;
  let picks: unknown[][];
  let company: ReturnType<typeof signal<{ id: number }>>;
  beforeEach(() => {
    granted = ['PUR.RETURN.CREATE', 'PUR.RETURN.VIEW'];
    picks = [];
    select = vi.fn(() => of(picks.shift() ?? null)); success = vi.fn(); confirm = vi.fn(() => of(true));
    company = signal({ id: 1 });
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter([]),
      ...provideTestTranslations('en'), provideNzIcons(APP_ICONS), { provide: ANIMATION_MODULE_TYPE, useValue: 'NoopAnimations' },
      { provide: ErpDialogService, useValue: { select, success, confirm } },
      { provide: CompanyContextService, useValue: { current: company } },
      { provide: PermissionService, useValue: { has: (c: string) => granted.includes(c), hasAny: (c: string[]) => c.some(x => granted.includes(x)) } }] });
  });
  afterEach(() => TestBed.inject(HttpTestingController).verify());

  const isLines = (r: HttpRequest<unknown>) => r.url === `${API}/order-options/40/lines` && r.method === 'GET';
  const isPost = (r: HttpRequest<unknown>) => r.url === API && r.method === 'POST';
  async function open() {
    const fixture = TestBed.createComponent(PurchaseReturnForm);
    fixture.detectChanges(); await settle(); fixture.detectChanges();
    const http = TestBed.inject(HttpTestingController);
    const element = fixture.nativeElement as HTMLElement;
    const by = (id: string) => element.querySelector<HTMLElement>(`[data-testid="${id}"]`);
    const text = (id: string) => by(id)?.textContent?.replace(/\s+/g, ' ').trim() ?? null;
    const view = fixture.componentRef.injector.get(ChangeDetectorRef);
    const refresh = async () => { view.markForCheck(); fixture.detectChanges(); await settle(); view.markForCheck(); fixture.detectChanges(); };
    return { fixture, http, by, text, element, refresh, form: fixture.componentInstance };
  }
  async function withOrder() {
    const ctx = await open();
    picks.push([order]); ctx.form.chooseOrder();
    await ctx.refresh();
    expect(ctx.text('pur-rt-form-lines-loading')).toBe('Loading posted receipt lines…');
    ctx.http.expectOne(isLines).flush(linesJson);
    await ctx.refresh();
    return ctx;
  }

  it('PUR-RET-UI-016 choose an order, see returnable / uninvoiced quantities exactly, pick lots and serials, save; success opens the detail', async () => {
    const ctx = await open();
    expect(ctx.text('pur-rt-form-order-hint')).toBe('Choose a purchase order with posted receipts first to load the receipt lines you can return.');
    expect((ctx.by('pur-rt-form-save') as HTMLButtonElement).disabled).toBe(true);
    picks.push([order]); ctx.form.chooseOrder();
    const options = select.mock.calls[0][0];
    expect(options.columns.map((c: { key: string }) => c.key)).toEqual(['documentNo', 'businessDate', 'supplier', 'currency', 'returnableLineCount']);
    options.load({ page: 2, pageSize: 10, keyword: ' PO-4 ' }).subscribe();
    const optionReq = ctx.http.expectOne(r => r.url === `${API}/order-options`);
    expect(optionReq.request.params.toString()).toBe('page=2&pageSize=10&keyword=PO-4');
    optionReq.flush('{"items":[],"totalCount":0,"page":2,"pageSize":10}');
    ctx.http.expectOne(isLines).flush(linesJson);
    await ctx.refresh();
    expect(ctx.text('pur-rt-form-supplier')).toBe('SUP5 · Acme · USD');
    // The fully returned receipt line 4 is not offered on a new return.
    expect(ctx.form.draft.lines.map(l => l.receiptLineId)).toEqual([501, 502, 503]);
    expect(ctx.text('pur-rt-form-line-0')).toContain('Receipt GR-0090 (2028-02-10) · line 1');
    expect(ctx.text('pur-rt-form-open-0')).toBe('Received 10 · returned 2 · pending 1.5 · returnable 6.5');
    expect(ctx.text('pur-rt-form-uninvoiced-0')).toBe('Invoiced or matched 3.5 · returnable before invoicing 3');
    expect(ctx.text('pur-rt-form-cost-0')).toContain('3.1');
    expect(ctx.text('pur-rt-form-warehouse-0')).toBe('Receipt warehouse: WH-A · Main');
    expect(ctx.text('pur-rt-form-lot-1-0')).toBe('L-1');
    // UX review: the lot list has visible column labels, so a filled lot quantity is still labelled.
    expect(ctx.text('pur-rt-form-lots-1')).toContain('Lot numberReceivedReturn quantity');
    expect(ctx.text('pur-rt-form-lot-captured-1-0')).toBe('3');
    expect(ctx.by('pur-rt-form-warehouse-0')?.getAttribute('title')).toBe('Receipt warehouse: WH-A · Main');
    expect(ctx.text('pur-rt-form-serials-2')).toContain('SN-2');

    ctx.form.draft.businessDate = '2028-02-29';
    ctx.form.draft.lines[0].quantity = '1.25';
    picks.push([{ id: 12, code: 'WH-B', name: 'Overflow' }]); ctx.form.chooseWarehouse(ctx.form.draft.lines[0]);
    await ctx.refresh();
    expect(ctx.text('pur-rt-form-warehouse-0')).toBe('WH-B · Overflow');
    // Choosing the receipt warehouse itself keeps the default.
    picks.push([{ id: 8, code: 'WH-A', name: 'Main' }]); ctx.form.chooseWarehouse(ctx.form.draft.lines[1]);
    expect(ctx.form.draft.lines[1].warehouseId).toBeNull();
    Object.assign(ctx.form.draft.lines[1], { quantity: '2' }); ctx.form.draft.lines[1].lots[1].quantity = '2';
    ctx.form.draft.lines[2].quantity = '1';
    await ctx.refresh();
    (ctx.by('pur-rt-form-serial-2-1') as HTMLInputElement).click();
    expect(ctx.form.hasUnsavedChanges()).toBe(true);
    ctx.form.save();
    await ctx.refresh();
    expect(ctx.text('pur-rt-form-save')).toBe('Saving… please wait.');
    const post = ctx.http.expectOne(isPost);
    expect(post.request.body).toEqual({ purchaseOrderId: 40, businessDate: '2028-02-29', lines: [
      { lineNumber: 1, receiptLineId: 501, quantity: '1.25', warehouseId: 12, tracking: [] },
      { lineNumber: 2, receiptLineId: 502, quantity: '2', warehouseId: null, tracking: [{ lotNo: 'L-2', quantity: '2' }] },
      { lineNumber: 3, receiptLineId: 503, quantity: '1', warehouseId: null, tracking: [{ serialNo: 'SN-2', quantity: '1' }] }] });
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigateByUrl').mockResolvedValue(true);
    post.flush(savedJson());
    await ctx.refresh();
    expect(success).toHaveBeenCalledWith('pur.return.form.saved', { number: 'PRT-0077', count: 2 });
    expect(navigate).toHaveBeenCalledWith('/pur/purchase-returns?id=77');
    expect(ctx.form.hasUnsavedChanges()).toBe(false);
  });

  it('PUR-RET-UI-017 invalid input explains each field and sends nothing; over returnable / uninvoiced and short picks only warn', async () => {
    const ctx = await withOrder();
    ctx.form.draft.businessDate = '2028-02-30';
    ctx.form.draft.lines[0].quantity = '6.500001';
    Object.assign(ctx.form.draft.lines[1], { quantity: '5' }); ctx.form.draft.lines[1].lots[0].quantity = '3.5';
    ctx.form.draft.lines[2].quantity = '1.5';
    ctx.form.save();
    await ctx.refresh();
    ctx.http.expectNone(isPost);
    expect(ctx.text('pur-rt-form-error')).toContain('Some fields need attention. The purchase return was not saved.');
    expect(ctx.text('pur-rt-form-date-error')).toBe('Enter a valid business date.');
    expect(ctx.text('pur-rt-form-lot-over-1-0')).toBe('More than the 3 received in this lot.');
    expect(ctx.text('pur-rt-form-serial-whole-2')).toBe('A serial-tracked item is returned in whole units.');
    expect(ctx.text('pur-rt-form-over-0')).toBe('Above the returnable quantity 6.5. Saving will be refused; reduce the quantity.');
    expect(ctx.by('pur-rt-form-over-invoiced-0')).toBeNull();

    ctx.form.draft.lines[0].quantity = '3.000001';
    ctx.form.draft.lines[1].lots[0].quantity = '1';
    await ctx.refresh();
    expect(ctx.by('pur-rt-form-over-0')).toBeNull();
    expect(ctx.text('pur-rt-form-over-invoiced-0')).toBe(
      'Above the quantity not yet invoiced (3). The draft can be saved, but submission will be refused until the invoice is adjusted.');
    expect(ctx.text('pur-rt-form-capture-1')).toBe(
      'Lot / serial numbers total 1 of 5. The draft can be saved, but submission needs them to equal the quantity.');

    ctx.form.draft.lines.forEach(l => { l.quantity = ''; });
    ctx.form.draft.businessDate = '2028-02-29';
    ctx.form.save();
    await ctx.refresh();
    ctx.http.expectNone(isPost);
    expect(ctx.text('pur-rt-form-lines-issue')).toBe('Enter a return quantity on 1 to 1000 lines.');
  });

  it('PUR-RET-UI-018 refusals: QUANTITY_EXCEEDED marks the rows with exact shortages and refreshes; 400 tracking paths; warehouse 404; 500 trace', async () => {
    granted = ['PUR.RETURN.CREATE'];
    const ctx = await withOrder();
    ctx.form.draft.businessDate = '2028-02-29';
    ctx.form.draft.lines[0].quantity = '6';
    Object.assign(ctx.form.draft.lines[2], { quantity: '1', serials: ['SN-1'] });
    ctx.form.save();
    ctx.http.expectOne(isPost).flush(`{"errorCode":"PUR.RETURN.QUANTITY_EXCEEDED","lineNos":[1],
      "receiptLines":[{"receiptLineId":501,"requested":6.000000,"returnable":5.999999}]}`, unprocessable);
    ctx.http.expectOne(isLines).flush(linesJson.replace('"returnableQuantity":6.500000', '"returnableQuantity":5.999999'));
    await ctx.refresh();
    expect(ctx.text('pur-rt-form-error')).toContain('A line returns more than its receipt line can still return.');
    expect(ctx.text('pur-rt-form-error')).toContain('Problem on receipt lines GR-0090-1 (highlighted below).');
    expect(ctx.text('pur-rt-form-error')).toContain('The purchase return was not saved; nothing changed.');
    expect(ctx.text('pur-rt-form-shortage-0')).toBe('Requested 6, but only 5.999999 can still be returned.');
    expect(ctx.by('pur-rt-form-line-refusal-0')).not.toBeNull();
    expect(ctx.by('pur-rt-form-line-refusal-2')).toBeNull();
    expect(ctx.text('pur-rt-form-open-0')).toContain('returnable 5.999999');
    expect(ctx.form.draft.lines[0].quantity).toBe('6');
    expect(success).not.toHaveBeenCalled();

    ctx.form.save();
    ctx.http.expectOne(isPost).flush(JSON.stringify({ errors: { 'lines[1].tracking[0].serialNo': ['bad'], 'lines[0].quantity': ['bad'] } }),
      { status: 400, statusText: 'Bad Request' });
    await ctx.refresh();
    expect(ctx.by('pur-rt-form-shortage-0')).toBeNull();
    expect(ctx.text('pur-rt-form-serials-2')).toContain('Receipt line GR-0090-3 · Serial number: The server rejected this value.');
    expect(ctx.text('pur-rt-form-server-quantity-0')).toBe('Receipt line GR-0090-1 · Return quantity: The server rejected this value. Check it and save again.');

    ctx.form.save();
    ctx.http.expectOne(isPost).flush(JSON.stringify({ errorCode: 'PUR.RETURN.TRACKING_NOT_FROM_RECEIPT', lineNo: 2 }), unprocessable);
    ctx.http.expectOne(isLines).flush(linesJson);
    await ctx.refresh();
    expect(ctx.text('pur-rt-form-error')).toContain('A lot or serial number was not received on its receipt line');
    expect(ctx.by('pur-rt-form-line-refusal-2')).not.toBeNull();

    ctx.form.save();
    ctx.http.expectOne(isPost).flush(JSON.stringify({ errorCode: 'MD.WAREHOUSE.NOT_FOUND' }), { status: 404, statusText: 'Not Found' });
    await ctx.refresh();
    expect(ctx.text('pur-rt-form-error')).toContain('A chosen warehouse no longer exists in this company.');
    ctx.form.save();
    ctx.http.expectOne(isPost).flush(JSON.stringify({ traceId: 'rt-500' }), { status: 500, statusText: 'Error' });
    await ctx.refresh();
    expect(ctx.text('pur-rt-form-error')).toContain('rt-500');
    // Without VIEW a saved draft stays on the form, cleared, with the result in words.
    ctx.form.save();
    ctx.http.expectOne(isPost).flush(savedJson());
    await ctx.refresh();
    expect(ctx.text('pur-rt-form-success')).toBe('Purchase return PRT-0077 saved as a draft (lines: 2). Stock is unchanged until it is submitted and approved.');
    expect(ctx.form.draft.purchaseOrderId).toBeNull();
  });

  it('PUR-RET-UI-021 a 500 or a lost connection never claims nothing changed: the result is unknown, check the list before saving again', async () => {
    granted = ['PUR.RETURN.CREATE'];
    const ctx = await withOrder();
    ctx.form.draft.businessDate = '2028-02-29';
    ctx.form.draft.lines[0].quantity = '1';
    const unknown = 'Could not confirm whether the purchase return was saved. Check the purchase return list before saving again.';
    ctx.form.save();
    ctx.http.expectOne(isPost).flush(JSON.stringify({ traceId: 'rt-500' }), { status: 500, statusText: 'Error' });
    await ctx.refresh();
    expect(ctx.text('pur-rt-form-error')).toContain('rt-500');
    expect(ctx.text('pur-rt-form-error')).toContain(unknown);
    expect(ctx.text('pur-rt-form-error')).not.toContain('nothing changed');
    ctx.form.save();
    ctx.http.expectOne(isPost).error(new ProgressEvent('timeout'), { status: 0, statusText: 'Unknown Error' });
    await ctx.refresh();
    expect(ctx.text('pur-rt-form-error')).toContain('Unable to reach the server');
    expect(ctx.text('pur-rt-form-error')).toContain(unknown);
    expect(ctx.text('pur-rt-form-error')).not.toContain('nothing changed');
    expect(ctx.form.draft.lines[0].quantity).toBe('1');
    expect(success).not.toHaveBeenCalled();
  });

  it('PUR-RET-UI-020 changing the order after typing asks first; cancel keeps everything; an order 422 explains; company switch clears', async () => {
    const ctx = await withOrder();
    ctx.form.draft.lines[1].lots[0].quantity = '1';
    confirm.mockReturnValueOnce(of(false));
    picks.push([{ ...order, id: 41, documentNo: 'PO-0041' }]); ctx.form.chooseOrder();
    expect(confirm).toHaveBeenCalledWith(expect.objectContaining({ titleKey: 'pur.return.form.changeOrderConfirm' }));
    ctx.http.expectNone(r => r.url.includes('/order-options/41/lines'));
    expect(ctx.form.draft.lines[1].lots[0].quantity).toBe('1');
    picks.push([{ ...order, id: 41, documentNo: 'PO-0041' }]); ctx.form.chooseOrder();
    ctx.http.expectOne(r => r.url === `${API}/order-options/41/lines`).flush(JSON.stringify({ errorCode: 'PUR.RETURN.INVALID_SOURCE' }), unprocessable);
    await ctx.refresh();
    expect(ctx.text('pur-rt-form-lines-error')).toContain('The receipt lines of this purchase order cannot be read');
    expect(ctx.form.draft.purchaseOrderId).toBeNull();

    picks.push([order]); ctx.form.chooseOrder();
    ctx.http.expectOne(isLines).flush(linesJson.replace(/"returnableQuantity":[0-9.]+/g, '"returnableQuantity":0'));
    await ctx.refresh();
    expect(ctx.text('pur-rt-form-no-open')).toContain('Nothing is left to return.');
    company.set({ id: 2 });
    await ctx.refresh();
    expect(ctx.form.draft).toEqual({ purchaseOrderId: null, businessDate: '', lines: [] });
    expect(ctx.form.hasUnsavedChanges()).toBe(false);
  });
});

describe('PUR-RET-UI 介面 4.18 revision form (WU-PUR-007e5b)', () => {
  let granted: string[];
  let success: ReturnType<typeof vi.fn>;
  let confirm: ReturnType<typeof vi.fn>;
  beforeEach(() => {
    granted = ['PUR.RETURN.EDIT', 'PUR.RETURN.VIEW'];
    success = vi.fn(); confirm = vi.fn(() => of(true));
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting(),
      provideRouter([{ path: 'pur/purchase-returns/:id/edit', component: PurchaseReturnForm }]),
      ...provideTestTranslations('en'), provideNzIcons(APP_ICONS), { provide: ANIMATION_MODULE_TYPE, useValue: 'NoopAnimations' },
      { provide: ErpDialogService, useValue: { select: vi.fn(() => of(null)), success, confirm } },
      { provide: CompanyContextService, useValue: { current: signal({ id: 1 }) } },
      { provide: PermissionService, useValue: { has: (c: string) => granted.includes(c), hasAny: (c: string[]) => c.some(x => granted.includes(x)) } }] });
  });
  afterEach(() => TestBed.inject(HttpTestingController).verify());

  const detail = (status = 'Rejected', version = 3) => `{"id":77,"documentNo":"PRT-0077","status":"${status}","version":${version},
    "purchaseOrderId":40,"purchaseOrderNo":"PO-0040","supplierId":5,"currency":"USD","businessDate":"2028-02-29","lines":[
    {"id":11,"lineNumber":3,"receiptId":90,"receiptDocumentNo":"GR-0090","receiptLineId":504,"receiptLineNumber":4,"materialId":10,
     "warehouseId":8,"locationId":null,"quantity":1.000000,"receiptUnitCost":1,"originalUnitCost":null,"returnableQuantity":0,"tracking":[]},
    {"id":12,"lineNumber":1,"receiptId":90,"receiptDocumentNo":"GR-0090","receiptLineId":502,"receiptLineNumber":2,"materialId":8,
     "warehouseId":12,"locationId":null,"quantity":2.500000,"receiptUnitCost":2,"originalUnitCost":null,"returnableQuantity":5,
     "tracking":[{"seqNo":1,"lotNo":"l-2","serialNo":null,"quantity":1.500000}]}]}`;
  const isEdit = (r: HttpRequest<unknown>) => r.url === `${API}/77/edit` && r.method === 'GET';
  const isLines = (r: HttpRequest<unknown>) => r.url === `${API}/order-options/40/lines`;
  const isPut = (r: HttpRequest<unknown>) => r.url === `${API}/77` && r.method === 'PUT';
  const isWarehouses = (r: HttpRequest<unknown>) => r.url === `${API}/warehouse-options`;
  const warehouses = JSON.stringify({ items: [{ id: 8, code: 'WH-A', name: 'Main' }], totalCount: 1, page: 1, pageSize: 200 });
  async function open(body = detail(), lines: string | null = linesJson) {
    const harness = await RouterTestingHarness.create('/pur/purchase-returns/77/edit');
    const http = TestBed.inject(HttpTestingController);
    const form = harness.routeDebugElement!.componentInstance as PurchaseReturnForm;
    const element = harness.routeNativeElement as HTMLElement;
    const by = (id: string) => element.querySelector<HTMLElement>(`[data-testid="${id}"]`);
    const text = (id: string) => by(id)?.textContent?.replace(/\s+/g, ' ').trim() ?? null;
    const refresh = async () => { harness.detectChanges(); await settle(); harness.detectChanges(); };
    await refresh();
    expect(text('pur-rt-form-loading')).toBe('Loading the saved purchase return…');
    http.expectOne(isEdit).flush(body);
    if (lines !== null) http.expectOne(isLines).flush(lines);
    await refresh();
    for (const req of http.match(isWarehouses)) { expect(req.request.params.toString()).toBe('page=1&pageSize=200&sort=code'); req.flush(warehouses); }
    await refresh();
    return { harness, http, form, by, text, refresh };
  }

  it('PUR-RET-UI-019 saved rows first (also a fully returned line), saved lot picks restored, PUT keeps numbers and numbers new rows above', async () => {
    const ctx = await open();
    expect(ctx.text('pur-rt-form-title')).toBe('Revise purchase return PRT-0077');
    expect(ctx.text('pur-rt-form-rejected')).toBe('This return was rejected. Saving the revision returns it to Draft; submit it again for approval.');
    expect(ctx.text('pur-rt-form-order-locked')).toBe('PO-0040 · 2028-02-01');
    expect(ctx.by('pur-rt-form-order')).toBeNull();
    expect(ctx.form.draft.lines.map(l => [l.lineNumber, l.receiptLineId, l.quantity, l.warehouseId])).toEqual([
      [1, 502, '2.5', 12], [3, 504, '1', null], [null, 501, '', null], [null, 503, '', null]]);
    // Saved lot "l-2" matches the captured "L-2" (case-insensitive); the other captured lot stays blank.
    expect(ctx.form.draft.lines[0].lots).toEqual([{ lotNo: 'L-1', captured: '3', quantity: '' }, { lotNo: 'L-2', captured: '2', quantity: '1.5' }]);
    expect(ctx.text('pur-rt-form-open-1')).toBe('Received 4 · returned 4 · pending 0 · returnable 0');
    // Saved warehouse 12 is not among the active options (inactive): it keeps its #ID.
    expect(ctx.text('pur-rt-form-warehouse-0')).toBe('#12');
    expect(ctx.text('pur-rt-form-warehouse-1')).toBe('Receipt warehouse: WH-A · Main');
    expect(ctx.form.hasUnsavedChanges()).toBe(false);

    ctx.form.draft.lines[1].quantity = '';
    (ctx.by('pur-rt-form-warehouse-reset-0') as HTMLButtonElement).click();
    ctx.form.draft.lines[2].quantity = '1';
    ctx.form.save();
    const put = ctx.http.expectOne(isPut);
    expect(put.request.params.get('version')).toBe('3');
    expect((put.request.body as { lines: { lineNumber: number; receiptLineId: number; warehouseId: number | null }[] }).lines
      .map(l => [l.lineNumber, l.receiptLineId, l.warehouseId])).toEqual([[1, 502, null], [4, 501, null]]);
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigateByUrl').mockResolvedValue(true);
    put.flush(savedJson());
    await ctx.refresh();
    expect(success).toHaveBeenCalledWith('pur.return.form.updatedFromRejected', { number: 'PRT-0077', count: 2 });
    expect(navigate).toHaveBeenCalledWith('/pur/purchase-returns?id=77');
  });

  it('PUR-RET-UI-019 409 keeps the input and offers a confirmed reload; STATUS_NOT_EDITABLE re-reads and hides the form', async () => {
    const ctx = await open(detail('Draft', 3));
    ctx.form.draft.lines[0].quantity = '3';
    ctx.form.save();
    ctx.http.expectOne(isPut).flush(JSON.stringify({ errorCode: 'COMMON.CONCURRENCY.CONFLICT' }), { status: 409, statusText: 'Conflict' });
    await ctx.refresh();
    expect(ctx.text('pur-rt-form-error')).toContain('Someone else changed this record.');
    expect(ctx.form.draft.lines[0].quantity).toBe('3');
    (ctx.by('pur-rt-form-reload') as HTMLButtonElement).click();
    expect(confirm).toHaveBeenCalledWith(expect.objectContaining({ titleKey: 'pur.return.form.reloadConfirm' }));
    ctx.http.expectOne(isEdit).flush(detail('Draft', 5));
    ctx.http.expectOne(isLines).flush(linesJson);
    ctx.http.expectOne(isWarehouses).flush(warehouses);
    await ctx.refresh();
    expect(ctx.form.draft.lines[0].quantity).toBe('2.5');

    ctx.form.save();
    ctx.http.expectOne(isPut).flush(JSON.stringify({ errorCode: 'PUR.RETURN.STATUS_NOT_EDITABLE' }), unprocessable);
    ctx.http.expectOne(isEdit).flush(detail('PendingApproval', 6));
    await ctx.refresh();
    expect(ctx.text('pur-rt-form-error')).toContain('It was reloaded.');
    expect(ctx.text('pur-rt-form-not-editable')).toBe('This return is Pending approval. Only a draft or rejected return can be revised, so nothing can be edited here.');
    expect(ctx.by('pur-rt-form-save')).toBeNull();
  });

  it('PUR-RET-UI-019 a Posted return shows no form; an unreadable order explains; 404 says not found', async () => {
    const ctx = await open(detail('Posted'), null);
    expect(ctx.text('pur-rt-form-not-editable')).toContain('Posted');
    expect(ctx.by('pur-rt-form-save')).toBeNull();

    ctx.form.confirmReload();
    ctx.http.expectOne(isEdit).flush(detail('Draft'));
    ctx.http.expectOne(isLines).flush(JSON.stringify({ errorCode: 'PUR.RETURN.INVALID_SOURCE', traceId: 'src-1' }), unprocessable);
    await ctx.refresh();
    expect(ctx.text('pur-rt-form-load-error')).toContain('The receipt lines of this purchase order cannot be read');
    expect(ctx.by('pur-rt-form-save')).toBeNull();

    ctx.form.confirmReload();
    ctx.http.expectOne(isEdit).flush(JSON.stringify({ errorCode: 'PUR.RETURN.NOT_FOUND' }), { status: 404, statusText: 'Not Found' });
    await ctx.refresh();
    expect(ctx.text('pur-rt-form-load-error')).toContain('This purchase return was not found.');
  });
});
