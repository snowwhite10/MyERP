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
import { PurchaseReceiptForm, purchaseReceiptFieldErrors, sumDecimalText } from './purchase-receipt-form';
import { PurchaseReceiptDraft, PurchaseReceiptLineDraft, purchaseReceiptBody } from './purchase-receipt.service';

const API = '/api/v1/pur/purchase-receipts';
const settle = async () => { for (let i = 0; i < 5; i++) await new Promise(resolve => setTimeout(resolve, 0)); };
const row = (patch: Partial<PurchaseReceiptLineDraft> = {}): PurchaseReceiptLineDraft => ({ lineNumber: null, purchaseOrderLineId: 301,
  trackingMode: 'None', quantity: '1', warehouseId: 8, lots: [], serials: '', ...patch });
const draft = (lines: PurchaseReceiptLineDraft[], patch: Partial<PurchaseReceiptDraft> = {}): PurchaseReceiptDraft =>
  ({ purchaseOrderId: 40, businessDate: '2028-02-29', lines, ...patch });
const order = { id: 40, documentNo: 'PO-0040', businessDate: '2028-02-01', supplierId: 5, supplierCode: 'SUP5', supplierName: 'Acme',
  currency: 'USD', receivableLineCount: 3 };
/** Raw JSON text so exact decimals (13+6 digits) survive parsing. */
const linesJson = `{"order":${JSON.stringify(order)},"lines":[
  {"id":301,"lineNo":1,"materialId":7,"materialCode":"ITM7","materialName":"Bolt","trackingMode":"None","orderedQuantity":10.000000,
   "postedReceived":3,"pendingReserved":2.5,"availableQuantity":4.500000,"unitCost":3.100000},
  {"id":302,"lineNo":2,"materialId":8,"materialCode":"ITM8","materialName":"Resin","trackingMode":"Lot","orderedQuantity":5,
   "postedReceived":0,"pendingReserved":0,"availableQuantity":5,"unitCost":null},
  {"id":303,"lineNo":3,"materialId":9,"materialCode":"ITM9","materialName":"Scanner","trackingMode":"Serial","orderedQuantity":2,
   "postedReceived":0,"pendingReserved":0,"availableQuantity":2,"unitCost":120},
  {"id":304,"lineNo":4,"materialId":10,"materialCode":"ITM10","materialName":"Cable","trackingMode":"None","orderedQuantity":4,
   "postedReceived":4,"pendingReserved":0,"availableQuantity":0,"unitCost":1}]}`;
const warehouse = { id: 8, code: 'WH-A', name: 'Main' };
const savedJson = (status = 'Draft') => JSON.stringify({ id: 77, documentNo: 'GR-0077', status, version: 4, purchaseOrderId: 40,
  supplierId: 5, currency: 'USD', businessDate: '2028-02-29', lines: [{ id: 1 }, { id: 2 }] });

describe('PUR-RECV-UI 介面 4.5 rules (WU-PUR-007e3b)', () => {
  it('PUR-RECV-UI-018 reports every invalid header, row and lot / serial field without sending anything; blank rows are skipped', () => {
    expect(purchaseReceiptFieldErrors(draft([], { purchaseOrderId: null, businessDate: '2027-02-29' })))
      .toEqual(['purchaseOrderId', 'businessDate']);
    expect(purchaseReceiptFieldErrors(draft([row({ quantity: '' })]))).toEqual(['lines']);
    expect(purchaseReceiptFieldErrors(draft([
      row({ quantity: '0', warehouseId: null }),
      row({ quantity: '1.1234567' }),
      row({ quantity: '10000000000000' }),
      row({ trackingMode: 'Serial', quantity: '1.5', serials: 'A' }),
      row({ trackingMode: 'Lot', quantity: '3', lots: [{ lotNo: ' ', quantity: '0', manufactureDate: '2028-03-02', expiryDate: '2028-03-01' },
        { lotNo: 'x'.repeat(51), quantity: '1', manufactureDate: '', expiryDate: '2027-02-29' }] }),
      row({ trackingMode: 'Lot', quantity: '3', lots: [{ lotNo: 'L1', quantity: '1', manufactureDate: '', expiryDate: '' },
        { lotNo: 'l1 ', quantity: '1', manufactureDate: '', expiryDate: '' }] }),
      row({ trackingMode: 'Lot', quantity: '1.5', lots: [{ lotNo: 'L1', quantity: '1.000001', manufactureDate: '', expiryDate: '' },
        { lotNo: 'L2', quantity: '0.5', manufactureDate: '', expiryDate: '' }] }),
      row({ trackingMode: 'Serial', quantity: '2', serials: 'S1\ns1' }),
      row({ trackingMode: 'Serial', quantity: '1', serials: `S1\nS2\n${'y'.repeat(101)}` }),
      row({ quantity: '', warehouseId: null }),
    ]))).toEqual(['lines.0.quantity', 'lines.0.warehouseId', 'lines.1.quantity', 'lines.2.quantity', 'lines.3.serialWhole',
      'lines.4.lots.0.lotNo', 'lines.4.lots.0.quantity', 'lines.4.lots.0.expiryDate', 'lines.4.lots.1.lotNo', 'lines.4.lots.1.expiryDate',
      'lines.5.trackingDuplicate', 'lines.6.trackingOver', 'lines.7.trackingDuplicate', 'lines.8.serials', 'lines.8.trackingOver']);
  });

  it('PUR-RECV-UI-018 accepts the 13+6 digit maximum, 50 / 100-character lot and serial numbers, leap days and incomplete capture', () => {
    expect(purchaseReceiptFieldErrors(draft([
      row({ quantity: '9999999999999.999999' }),
      row({ trackingMode: 'Lot', quantity: '0.000002', lots: [{ lotNo: 'x'.repeat(50), quantity: '0.000001', manufactureDate: '2028-02-29', expiryDate: '2028-02-29' }] }),
      row({ trackingMode: 'Serial', quantity: '3.000000', serials: `${'y'.repeat(100)}\n\n  ` }),
      row({ trackingMode: 'Lot', quantity: '2', lots: [] }),
    ]))).toEqual([]);
    expect(sumDecimalText(['1.000001', '0.5', '12'])).toBe('13.500001');
    expect(sumDecimalText([])).toBe('0');
  });

  it('PUR-RECV-UI-017 body: only received rows, saved numbers kept, new rows numbered above every saved number, exact text, tracking per mode', () => {
    const body = purchaseReceiptBody(draft([
      row({ lineNumber: 2, purchaseOrderLineId: 302, trackingMode: 'Lot', quantity: ' 2.500000 ',
        lots: [{ lotNo: ' L-1 ', quantity: '2.5', manufactureDate: '2028-01-01', expiryDate: '' }] }),
      row({ purchaseOrderLineId: 301, quantity: '' }),
      row({ purchaseOrderLineId: 303, trackingMode: 'Serial', quantity: '2', serials: ' S-1 \n\nS-2' }),
      row({ purchaseOrderLineId: 301, quantity: '9999999999999.999999' }),
    ]), 4) as { lines: { lineNumber: number }[] };
    expect(body).toEqual({ purchaseOrderId: 40, businessDate: '2028-02-29', lines: [
      { lineNumber: 2, purchaseOrderLineId: 302, quantity: '2.500000', warehouseId: 8,
        tracking: [{ lotNo: 'L-1', quantity: '2.5', manufactureDate: '2028-01-01', expiryDate: null }] },
      { lineNumber: 4, purchaseOrderLineId: 303, quantity: '2', warehouseId: 8,
        tracking: [{ serialNo: 'S-1', quantity: '1' }, { serialNo: 'S-2', quantity: '1' }] },
      { lineNumber: 5, purchaseOrderLineId: 301, quantity: '9999999999999.999999', warehouseId: 8, tracking: [] }] });
  });
});

describe('PUR-RECV-UI 介面 4.5 create form (WU-PUR-007e3b)', () => {
  let granted: string[];
  let select: ReturnType<typeof vi.fn>;
  let success: ReturnType<typeof vi.fn>;
  let confirm: ReturnType<typeof vi.fn>;
  let picks: unknown[][];
  let company: ReturnType<typeof signal<{ id: number }>>;
  beforeEach(() => {
    granted = ['PUR.RECEIPT.CREATE', 'PUR.RECEIPT.VIEW'];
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
    const fixture = TestBed.createComponent(PurchaseReceiptForm);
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
    expect(ctx.text('pur-gr-form-lines-loading')).toBe('Loading purchase order lines…');
    ctx.http.expectOne(isLines).flush(linesJson);
    await ctx.refresh();
    return ctx;
  }

  it('PUR-RECV-UI-017 choose an order, see open quantities exactly, fill and save; success names the number and opens the detail', async () => {
    const ctx = await open();
    expect(ctx.text('pur-gr-form-order-hint')).toBe('Choose an approved purchase order first to load its open lines.');
    expect((ctx.by('pur-gr-form-save') as HTMLButtonElement).disabled).toBe(true);
    picks.push([order]); ctx.form.chooseOrder();
    const options = select.mock.calls[0][0];
    expect(options.columns.map((c: { key: string }) => c.key)).toEqual(['documentNo', 'businessDate', 'supplier', 'currency', 'receivableLineCount']);
    options.load({ page: 2, pageSize: 10, keyword: ' PO-4 ' }).subscribe();
    const optionReq = ctx.http.expectOne(r => r.url === `${API}/order-options`);
    expect(optionReq.request.params.toString()).toBe('page=2&pageSize=10&keyword=PO-4');
    optionReq.flush('{"items":[],"totalCount":0,"page":2,"pageSize":10}');
    ctx.http.expectOne(isLines).flush(linesJson);
    await ctx.refresh();
    expect(ctx.text('pur-gr-form-supplier')).toBe('SUP5 · Acme · USD');
    // The fully received order line 4 is not offered on a new receipt.
    expect(ctx.form.draft.lines.map(l => l.purchaseOrderLineId)).toEqual([301, 302, 303]);
    expect(ctx.text('pur-gr-form-open-0')).toBe('Ordered 10 · received 3 · pending 2.5 · open 4.5');
    expect(ctx.text('pur-gr-form-cost-0')).toBe('Unit cost (base currency) 3.1');
    expect(ctx.text('pur-gr-form-cost-1')).toBe('No base-currency unit cost: saving this line will be refused.');
    expect(ctx.text('pur-gr-form-material-2')).toBe('ITM9 · Scanner');
    expect(ctx.by('pur-gr-form-lots-1')).not.toBeNull();
    expect(ctx.by('pur-gr-form-serials-2')).not.toBeNull();

    ctx.form.fillAvailable();
    expect(ctx.form.draft.lines.map(l => l.quantity)).toEqual(['4.5', '5', '2']);
    ctx.form.draft.lines[1].quantity = ''; ctx.form.draft.lines[2].quantity = '';
    ctx.form.draft.lines[0].warehouseId = 9;
    picks.push([warehouse]); ctx.form.applyWarehouse();
    expect(ctx.form.draft.lines.map(l => l.warehouseId)).toEqual([9, 8, 8]);
    ctx.form.draft.businessDate = '2028-02-29';
    expect(ctx.form.hasUnsavedChanges()).toBe(true);
    ctx.form.save();
    await ctx.refresh();
    expect(ctx.text('pur-gr-form-save')).toBe('Saving… please wait.');
    const post = ctx.http.expectOne(isPost);
    expect(post.request.body).toEqual({ purchaseOrderId: 40, businessDate: '2028-02-29',
      lines: [{ lineNumber: 1, purchaseOrderLineId: 301, quantity: '4.5', warehouseId: 9, tracking: [] }] });
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigateByUrl').mockResolvedValue(true);
    post.flush(savedJson());
    await ctx.refresh();
    expect(success).toHaveBeenCalledWith('pur.receipt.form.saved', { number: 'GR-0077', count: 2 });
    expect(navigate).toHaveBeenCalledWith('/pur/purchase-receipts?id=77');
    expect(ctx.form.hasUnsavedChanges()).toBe(false);
  });

  it('PUR-RECV-UI-018 invalid input shows every reason beside its field and sends nothing; over-open and short capture only warn', async () => {
    const ctx = await withOrder();
    ctx.form.draft.businessDate = '2028-02-30';
    Object.assign(ctx.form.draft.lines[0], { quantity: '4.500001', warehouseId: 8 });
    Object.assign(ctx.form.draft.lines[1], { quantity: '5', warehouseId: null, lots: [
      { lotNo: 'L1', quantity: '2', manufactureDate: '2028-03-02', expiryDate: '2028-03-01' }] });
    Object.assign(ctx.form.draft.lines[2], { quantity: '1.5', warehouseId: 8, serials: 'S1' });
    ctx.form.save();
    await ctx.refresh();
    ctx.http.expectNone(isPost);
    expect(ctx.text('pur-gr-form-error')).toContain('Some fields need attention. The purchase receipt was not saved.');
    expect(ctx.text('pur-gr-form-date-error')).toBe('Enter a valid business date.');
    expect(ctx.text('pur-gr-form-warehouse-error-1')).toBe('Choose a warehouse.');
    expect(ctx.text('pur-gr-form-lot-date-error-1-0')).toBe('Enter valid dates; the expiry date cannot be earlier than the manufacture date.');
    expect(ctx.text('pur-gr-form-serial-whole-2')).toBe('A serial-tracked item is received in whole units.');
    expect(ctx.text('pur-gr-form-over-0')).toBe('Above the open quantity 4.5. The draft can be saved, but submission will be refused.');
    expect(ctx.text('pur-gr-form-capture-1')).toBe('Lot / serial numbers total 2 of 5. The draft can be saved, but submission needs them to equal the quantity.');
    expect(ctx.by('pur-gr-form-quantity-error-0')).toBeNull();

    // No received row at all is its own reason.
    ctx.form.draft.lines.forEach(l => { l.quantity = ''; });
    ctx.form.draft.businessDate = '2028-02-29';
    ctx.form.save();
    await ctx.refresh();
    ctx.http.expectNone(isPost);
    expect(ctx.text('pur-gr-form-lines-issue')).toBe('Enter a received quantity on 1 to 1000 lines.');
  });

  it('PUR-RECV-UI-019 lots are added / removed with dates; serials one per line; both travel in the body and short capture still saves', async () => {
    const ctx = await withOrder();
    ctx.form.draft.businessDate = '2028-02-29';
    const lot = ctx.form.draft.lines[1]; const serial = ctx.form.draft.lines[2];
    ctx.form.addLot(lot); ctx.form.addLot(lot);
    Object.assign(lot.lots[0], { lotNo: 'L-1', quantity: '1.5', manufactureDate: '2028-01-01', expiryDate: '2029-01-01' });
    ctx.form.removeLot(lot, 1);
    Object.assign(lot, { quantity: '5', warehouseId: 8 });
    Object.assign(serial, { quantity: '2', warehouseId: 8, serials: 'SN-1\n' });
    await ctx.refresh();
    expect(ctx.element.querySelectorAll('[data-testid^="pur-gr-form-lot-1-"]').length).toBe(1);
    expect(ctx.text('pur-gr-form-capture-2')).toBe('Lot / serial numbers total 1 of 2. The draft can be saved, but submission needs them to equal the quantity.');
    ctx.form.save();
    const post = ctx.http.expectOne(isPost);
    expect((post.request.body as { lines: unknown[] }).lines).toEqual([
      { lineNumber: 1, purchaseOrderLineId: 302, quantity: '5', warehouseId: 8,
        tracking: [{ lotNo: 'L-1', quantity: '1.5', manufactureDate: '2028-01-01', expiryDate: '2029-01-01' }] },
      { lineNumber: 2, purchaseOrderLineId: 303, quantity: '2', warehouseId: 8, tracking: [{ serialNo: 'SN-1', quantity: '1' }] }]);
    vi.spyOn(TestBed.inject(Router), 'navigateByUrl').mockResolvedValue(true);
    post.flush(savedJson());
  });

  it('PUR-RECV-UI-020 refusals: 422 with lineNo marks the sent row, 400 tracking paths map to the screen row, 500 keeps the trace ID', async () => {
    granted = ['PUR.RECEIPT.CREATE'];
    const ctx = await withOrder();
    ctx.form.draft.businessDate = '2028-02-29';
    Object.assign(ctx.form.draft.lines[1], { quantity: '1', warehouseId: 8, lots: [{ lotNo: 'L1', quantity: '1', manufactureDate: '', expiryDate: '' }] });
    Object.assign(ctx.form.draft.lines[2], { quantity: '1', warehouseId: 8, serials: 'S1' });
    ctx.form.save();
    ctx.http.expectOne(isPost).flush(JSON.stringify({ errorCode: 'PUR.RECEIPT.SERIAL_DUPLICATE', lineNo: 2 }), { status: 422, statusText: 'Unprocessable' });
    await ctx.refresh();
    expect(ctx.text('pur-gr-form-error')).toContain('A serial number is used on more than one line of this receipt. Nothing was saved.');
    expect(ctx.text('pur-gr-form-error')).toContain('Problem on order line 3 (highlighted below).');
    expect(ctx.text('pur-gr-form-error')).toContain('The purchase receipt was not saved; nothing changed.');
    expect(ctx.by('pur-gr-form-line-refusal-2')).not.toBeNull();
    expect(ctx.by('pur-gr-form-line-refusal-1')).toBeNull();
    expect(success).not.toHaveBeenCalled();

    ctx.form.save();
    ctx.http.expectOne(isPost).flush(JSON.stringify({ errors: { 'lines[0].tracking[0].lotNo': ['bad'], 'lines[1].quantity': ['bad'] } }),
      { status: 400, statusText: 'Bad Request' });
    await ctx.refresh();
    expect(ctx.text('pur-gr-form-lots-1')).toContain('Order line 2 · Lot number: The server rejected this value. Check it and save again.');
    expect(ctx.text('pur-gr-form-server-quantity-2')).toBe('Order line 3 · Received quantity: The server rejected this value. Check it and save again.');

    // QUANTITY_EXCEEDED re-reads the open quantities but keeps every typed value.
    ctx.form.save();
    ctx.http.expectOne(isPost).flush(JSON.stringify({ errorCode: 'PUR.RECEIPT.QUANTITY_EXCEEDED' }), { status: 422, statusText: 'Unprocessable' });
    ctx.http.expectOne(isLines).flush(linesJson.replace('"availableQuantity":5,', '"availableQuantity":0.5,'));
    await ctx.refresh();
    expect(ctx.text('pur-gr-form-open-1')).toBe('Ordered 5 · received 0 · pending 0 · open 0.5');
    expect(ctx.text('pur-gr-form-over-1')).toContain('0.5');
    expect(ctx.form.draft.lines[1].quantity).toBe('1');

    ctx.form.save();
    ctx.http.expectOne(isPost).flush(JSON.stringify({ errorCode: 'MD.WAREHOUSE.INACTIVE' }), { status: 422, statusText: 'Unprocessable' });
    await ctx.refresh();
    expect(ctx.text('pur-gr-form-error')).toContain('A chosen warehouse is inactive.');
    ctx.form.save();
    ctx.http.expectOne(isPost).flush(JSON.stringify({ traceId: 'gr-500' }), { status: 500, statusText: 'Error' });
    await ctx.refresh();
    expect(ctx.text('pur-gr-form-error')).toContain('gr-500');
    // Without VIEW a saved draft stays on the form, cleared, with the result in words.
    ctx.form.save();
    ctx.http.expectOne(isPost).flush(savedJson());
    await ctx.refresh();
    expect(ctx.text('pur-gr-form-success')).toBe('Purchase receipt GR-0077 saved as a draft (lines: 2). Stock is unchanged until it is submitted and approved.');
    expect(ctx.form.draft.purchaseOrderId).toBeNull();
  });

  it('PUR-RECV-UI-023 a 500 or a lost connection never claims nothing changed: the result is unknown, check the list before saving again', async () => {
    granted = ['PUR.RECEIPT.CREATE'];
    const ctx = await withOrder();
    ctx.form.draft.businessDate = '2028-02-29';
    Object.assign(ctx.form.draft.lines[0], { quantity: '1', warehouseId: 8 });
    const unknown = 'Could not confirm whether the purchase receipt was saved. Check the purchase receipt list before saving again.';
    ctx.form.save();
    ctx.http.expectOne(isPost).flush(JSON.stringify({ traceId: 'gr-500' }), { status: 500, statusText: 'Error' });
    await ctx.refresh();
    expect(ctx.text('pur-gr-form-error')).toContain('gr-500');
    expect(ctx.text('pur-gr-form-error')).toContain(unknown);
    expect(ctx.text('pur-gr-form-error')).not.toContain('nothing changed');
    ctx.form.save();
    ctx.http.expectOne(isPost).error(new ProgressEvent('timeout'), { status: 0, statusText: 'Unknown Error' });
    await ctx.refresh();
    expect(ctx.text('pur-gr-form-error')).toContain('Unable to reach the server');
    expect(ctx.text('pur-gr-form-error')).toContain(unknown);
    expect(ctx.text('pur-gr-form-error')).not.toContain('nothing changed');
    expect(ctx.form.draft.lines[0].quantity).toBe('1');
    expect(success).not.toHaveBeenCalled();
  });

  it('PUR-RECV-UI-022 changing the order after typing asks first; cancel keeps everything; a lines 422 explains; company switch clears', async () => {
    const ctx = await withOrder();
    ctx.form.draft.lines[0].quantity = '1';
    confirm.mockReturnValueOnce(of(false));
    picks.push([{ ...order, id: 41, documentNo: 'PO-0041' }]); ctx.form.chooseOrder();
    expect(confirm).toHaveBeenCalledWith(expect.objectContaining({ titleKey: 'pur.receipt.form.changeOrderConfirm' }));
    ctx.http.expectNone(r => r.url.includes('/order-options/41/lines'));
    expect(ctx.form.draft.lines[0].quantity).toBe('1');
    picks.push([{ ...order, id: 41, documentNo: 'PO-0041' }]); ctx.form.chooseOrder();
    ctx.http.expectOne(r => r.url === `${API}/order-options/41/lines`).flush(JSON.stringify({ errorCode: 'PUR.RECEIPT.INVALID_SOURCE' }),
      { status: 422, statusText: 'Unprocessable' });
    await ctx.refresh();
    expect(ctx.text('pur-gr-form-lines-error')).toContain('This purchase order can no longer be received');
    expect(ctx.form.draft.purchaseOrderId).toBeNull();

    picks.push([order]); ctx.form.chooseOrder();
    ctx.http.expectOne(isLines).flush(linesJson);
    ctx.form.draft.lines[0].quantity = '2';
    company.set({ id: 2 });
    await ctx.refresh();
    expect(ctx.form.draft).toEqual({ purchaseOrderId: null, businessDate: '', lines: [] });
    expect(ctx.form.hasUnsavedChanges()).toBe(false);
  });
});

describe('PUR-RECV-UI 介面 4.6 revision form (WU-PUR-007e3b)', () => {
  let granted: string[];
  let success: ReturnType<typeof vi.fn>;
  let confirm: ReturnType<typeof vi.fn>;
  beforeEach(() => {
    granted = ['PUR.RECEIPT.EDIT', 'PUR.RECEIPT.VIEW'];
    success = vi.fn(); confirm = vi.fn(() => of(true));
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting(),
      provideRouter([{ path: 'pur/purchase-receipts/:id/edit', component: PurchaseReceiptForm }]),
      ...provideTestTranslations('en'), provideNzIcons(APP_ICONS), { provide: ANIMATION_MODULE_TYPE, useValue: 'NoopAnimations' },
      { provide: ErpDialogService, useValue: { select: vi.fn(() => of(null)), success, confirm } },
      { provide: CompanyContextService, useValue: { current: signal({ id: 1 }) } },
      { provide: PermissionService, useValue: { has: (c: string) => granted.includes(c), hasAny: (c: string[]) => c.some(x => granted.includes(x)) } }] });
  });
  afterEach(() => TestBed.inject(HttpTestingController).verify());

  const detail = (status = 'Rejected', version = 3) => `{"id":77,"documentNo":"GR-0077","status":"${status}","version":${version},
    "purchaseOrderId":40,"supplierId":5,"currency":"USD","businessDate":"2028-02-29","lines":[
    {"id":11,"lineNumber":3,"purchaseOrderLineId":304,"materialId":10,"quantity":1.000000,"warehouseId":8,"unitCost":1,"tracking":[]},
    {"id":12,"lineNumber":1,"purchaseOrderLineId":302,"materialId":8,"quantity":2.500000,"warehouseId":12,"unitCost":0,
     "tracking":[{"seqNo":1,"lotNo":"L-9","serialNo":null,"quantity":2.500000,"manufactureDate":"2028-01-01","expiryDate":null}]}]}`;
  const isEdit = (r: HttpRequest<unknown>) => r.url === `${API}/77/edit` && r.method === 'GET';
  const isLines = (r: HttpRequest<unknown>) => r.url === `${API}/order-options/40/lines`;
  const isPut = (r: HttpRequest<unknown>) => r.url === `${API}/77` && r.method === 'PUT';
  const isWarehouses = (r: HttpRequest<unknown>) => r.url === `${API}/warehouse-options`;
  const warehouses = JSON.stringify({ items: [{ id: 8, code: 'WH-A', name: 'Main' }], totalCount: 1, page: 1, pageSize: 200 });
  async function open(body = detail(), lines: string | null = linesJson) {
    const harness = await RouterTestingHarness.create('/pur/purchase-receipts/77/edit');
    const http = TestBed.inject(HttpTestingController);
    const form = harness.routeDebugElement!.componentInstance as PurchaseReceiptForm;
    const element = harness.routeNativeElement as HTMLElement;
    const by = (id: string) => element.querySelector<HTMLElement>(`[data-testid="${id}"]`);
    const text = (id: string) => by(id)?.textContent?.replace(/\s+/g, ' ').trim() ?? null;
    const refresh = async () => { harness.detectChanges(); await settle(); harness.detectChanges(); };
    await refresh();
    expect(text('pur-gr-form-loading')).toBe('Loading the saved purchase receipt…');
    http.expectOne(isEdit).flush(body);
    if (lines !== null) http.expectOne(isLines).flush(lines);
    await refresh();
    for (const req of http.match(isWarehouses)) { expect(req.request.params.toString()).toBe('page=1&pageSize=200&sort=code'); req.flush(warehouses); }
    await refresh();
    return { harness, http, form, by, text, refresh };
  }

  it('PUR-RECV-UI-021 saved rows first (also a fully received line), order read-only, PUT keeps saved numbers and numbers new rows above them', async () => {
    const ctx = await open();
    expect(ctx.text('pur-gr-form-title')).toBe('Revise purchase receipt GR-0077');
    expect(ctx.text('pur-gr-form-rejected')).toBe('This receipt was rejected. Saving the revision returns it to Draft; submit it again for approval.');
    expect(ctx.text('pur-gr-form-order-locked')).toBe('PO-0040 · 2028-02-01');
    expect(ctx.by('pur-gr-form-order')).toBeNull();
    expect(ctx.form.draft.lines.map(l => [l.lineNumber, l.purchaseOrderLineId, l.quantity, l.warehouseId])).toEqual([
      [1, 302, '2.5', 12], [3, 304, '1', 8], [null, 301, '', null], [null, 303, '', null]]);
    expect(ctx.form.draft.lines[0].lots).toEqual([{ lotNo: 'L-9', quantity: '2.5', manufactureDate: '2028-01-01', expiryDate: '' }]);
    expect(ctx.text('pur-gr-form-open-1')).toBe('Ordered 4 · received 4 · pending 0 · open 0');
    // Saved warehouse 12 is not among the active options (inactive): it keeps its #ID; warehouse 8 is named.
    expect(ctx.text('pur-gr-form-warehouse-0')).toBe('#12');
    expect(ctx.text('pur-gr-form-warehouse-1')).toBe('WH-A · Main');
    expect(ctx.form.hasUnsavedChanges()).toBe(false);

    ctx.form.draft.lines[1].quantity = '';
    Object.assign(ctx.form.draft.lines[2], { quantity: '1', warehouseId: 8 });
    ctx.form.save();
    const put = ctx.http.expectOne(isPut);
    expect(put.request.params.get('version')).toBe('3');
    expect((put.request.body as { lines: { lineNumber: number; purchaseOrderLineId: number }[] }).lines
      .map(l => [l.lineNumber, l.purchaseOrderLineId])).toEqual([[1, 302], [4, 301]]);
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigateByUrl').mockResolvedValue(true);
    put.flush(savedJson());
    await ctx.refresh();
    expect(success).toHaveBeenCalledWith('pur.receipt.form.updatedFromRejected', { number: 'GR-0077', count: 2 });
    expect(navigate).toHaveBeenCalledWith('/pur/purchase-receipts?id=77');
  });

  it('PUR-RECV-UI-021 409 keeps the input and offers a confirmed reload; STATUS_NOT_EDITABLE re-reads and hides the form', async () => {
    const ctx = await open(detail('Draft', 3));
    ctx.form.draft.lines[0].quantity = '3';
    ctx.form.save();
    ctx.http.expectOne(isPut).flush(JSON.stringify({ errorCode: 'COMMON.CONCURRENCY.CONFLICT' }), { status: 409, statusText: 'Conflict' });
    await ctx.refresh();
    expect(ctx.text('pur-gr-form-error')).toContain('Someone else changed this record.');
    expect(ctx.form.draft.lines[0].quantity).toBe('3');
    (ctx.by('pur-gr-form-reload') as HTMLButtonElement).click();
    expect(confirm).toHaveBeenCalledWith(expect.objectContaining({ titleKey: 'pur.receipt.form.reloadConfirm' }));
    ctx.http.expectOne(isEdit).flush(detail('Draft', 5));
    ctx.http.expectOne(isLines).flush(linesJson);
    ctx.http.expectOne(isWarehouses).flush(warehouses);
    await ctx.refresh();
    expect(ctx.form.draft.lines[0].quantity).toBe('2.5');

    ctx.form.save();
    ctx.http.expectOne(isPut).flush(JSON.stringify({ errorCode: 'PUR.RECEIPT.STATUS_NOT_EDITABLE' }), { status: 422, statusText: 'Unprocessable' });
    ctx.http.expectOne(isEdit).flush(detail('PendingApproval', 6));
    await ctx.refresh();
    expect(ctx.text('pur-gr-form-error')).toContain('It was reloaded.');
    expect(ctx.text('pur-gr-form-not-editable')).toBe('This receipt is Pending approval. Only a draft or rejected receipt can be revised, so nothing can be edited here.');
    expect(ctx.by('pur-gr-form-save')).toBeNull();
  });

  it('PUR-RECV-UI-021 a Posted receipt shows no form; a source order no longer approved explains; 404 says not found', async () => {
    const ctx = await open(detail('Posted'), null);
    expect(ctx.text('pur-gr-form-not-editable')).toContain('Posted');
    expect(ctx.by('pur-gr-form-save')).toBeNull();

    ctx.form.confirmReload();
    ctx.http.expectOne(isEdit).flush(detail('Draft'));
    ctx.http.expectOne(isLines).flush(JSON.stringify({ errorCode: 'PUR.RECEIPT.INVALID_SOURCE', traceId: 'src-1' }),
      { status: 422, statusText: 'Unprocessable' });
    await ctx.refresh();
    expect(ctx.text('pur-gr-form-load-error')).toContain('This purchase order can no longer be received');
    expect(ctx.by('pur-gr-form-save')).toBeNull();

    ctx.form.confirmReload();
    ctx.http.expectOne(isEdit).flush(JSON.stringify({ errorCode: 'PUR.RECEIPT.NOT_FOUND' }), { status: 404, statusText: 'Not Found' });
    await ctx.refresh();
    expect(ctx.text('pur-gr-form-load-error')).toContain('This purchase receipt was not found.');
  });
});
