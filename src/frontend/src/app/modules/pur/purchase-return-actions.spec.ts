import { HttpErrorResponse, HttpRequest, provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ANIMATION_MODULE_TYPE, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { provideNzIcons } from 'ng-zorro-antd/icon';
import { of } from 'rxjs';
import { vi } from 'vitest';
import { provideTestTranslations } from '../../../testing/i18n-fixtures';
import { PermissionService } from '../../core/auth/permission.service';
import { CompanyContextService } from '../../core/company/company-context.service';
import { APP_ICONS } from '../../core/icons';
import { ErpDialogService } from '../../shared/dialogs/dialog.service';
import { PurchaseReturnPage } from './purchase-return-page';
import { purchaseReturnActionFailure } from './purchase-return.service';

const API = '/api/v1/pur/purchase-returns';
const ALL = ['PUR.RETURN.VIEW', 'PUR.RETURN.SUBMIT', 'PUR.RETURN.DELETE'];
const row = (id: number, status = 'Draft', version = 3) => ({ id, documentNo: `PRT-${id}`, businessDate: '2026-11-20', purchaseOrderId: 41,
  purchaseOrderDocumentNo: 'PO-41', supplierId: 5, currency: 'USD', status, lineCount: 2, totalQuantity: '5', returnAmount: '52.5',
  amountEstimated: status !== 'Posted', version });
const list = (...rows: object[]) => JSON.stringify({ items: rows, totalCount: rows.length, page: 1, pageSize: 20 });
const line = (n: number, receiptLineId: number) => `{"id":${10 + n},"lineNumber":${n},"receiptId":7,"receiptDocumentNo":"GR-7",
  "receiptLineId":${receiptLineId},"receiptLineNumber":${n},"originalMovementId":${900 + n},"materialId":77,"warehouseId":3,"locationId":null,
  "quantity":2.5,"receiptUnitCost":10.5,"originalUnitCost":null,"returnableQuantity":4,"tracking":[]}`;
const detail = (status = 'Draft', version = 3, lines = 2) => `{"id":1,"documentNo":"PRT-1","status":"${status}","version":${version},
  "purchaseOrderId":41,"purchaseOrderNo":"PO-41","supplierId":5,"currency":"USD","businessDate":"2026-11-20",
  "lines":[${Array.from({ length: lines }, (_, i) => line(i + 1, 71 + i)).join(',')}]}`;
const settle = async () => { for (let i = 0; i < 5; i++) await new Promise(resolve => setTimeout(resolve, 0)); };

describe('PUR-RET-ACT rules', () => {
  const http = (status: number, error: unknown) => new HttpErrorResponse({ status, error });

  it('PUR-RET-UI-010 action failures name the reason, the return lines and receipt-line shortages, keep trace IDs and say what to reload', () => {
    expect(purchaseReturnActionFailure(http(409, { errorCode: 'COMMON.CONCURRENCY.CONFLICT' })))
      .toEqual({ key: 'errors.COMMON.CONCURRENCY.CONFLICT_RELOADED', traceId: null, lineNos: [], shortages: [], fields: [], reload: 'detail' });
    for (const code of ['NOT_SUBMITTABLE', 'NOT_DELETABLE', 'APPROVAL_STATE_CHANGED'])
      expect(purchaseReturnActionFailure(http(422, { errorCode: `PUR.RETURN.${code}` })))
        .toMatchObject({ key: `errors.PUR.RETURN.${code}`, reload: 'detail' });
    for (const code of ['INVALID_SOURCE', 'TRACKING_REQUIRED', 'INVALID_LINES', 'COST_UNAVAILABLE'])
      expect(purchaseReturnActionFailure(http(422, { errorCode: `PUR.RETURN.${code}`, lineNo: 2, lineNos: [3, 2] })))
        .toMatchObject({ key: `errors.PUR.RETURN.${code}`, lineNos: [2, 3], reload: 'none' });
    expect(purchaseReturnActionFailure(http(422, { errorCode: 'PUR.RETURN.QUANTITY_EXCEEDED', lineNo: 1, lineNos: [1],
      receiptLines: [{ receiptLineId: 71, requested: '2.5', returnable: '1.000001' }, { receiptLineId: 'x', requested: 1, returnable: 1 }] })))
      .toMatchObject({ lineNos: [1], shortages: [{ receiptLineId: 71, requested: '2.5', returnable: '1.000001', invoicedOrMatched: null }] });
    expect(purchaseReturnActionFailure(http(422, { errorCode: 'PUR.RETURN.INVOICED_QUANTITY_EXCEEDED', lineNos: [2],
      receiptLines: [{ receiptLineId: 72, requested: '3', returnable: '1', invoicedOrMatched: '2' }] })).shortages)
      .toEqual([{ receiptLineId: 72, requested: '3', returnable: '1', invoicedOrMatched: '2' }]);
    expect(purchaseReturnActionFailure(http(409, { errorCode: 'PUR.RETURN.POSTING_CONFLICT' })))
      .toMatchObject({ key: 'errors.PUR.RETURN.POSTING_CONFLICT', reload: 'none' });
    // A zero-step SUBMIT posts at once: INV refusals keep their own reason.
    expect(purchaseReturnActionFailure(http(422, { errorCode: 'INV.STOCK.INSUFFICIENT' })).key).toBe('errors.INV.STOCK.INSUFFICIENT');
    expect(purchaseReturnActionFailure(http(422, { errorCode: 'INV.PURCHASE_RETURN.TRACKING_NOT_FROM_ORIGINAL' })).key)
      .toBe('errors.INV.PURCHASE_RETURN.TRACKING_NOT_FROM_ORIGINAL');
    // Malformed line numbers are dropped instead of rendering junk.
    expect(purchaseReturnActionFailure(http(422, { errorCode: 'PUR.RETURN.INVALID_LINES', lineNo: 0, lineNos: ['2', 1.5] })).lineNos).toEqual([]);
    expect(purchaseReturnActionFailure(http(404, { errorCode: 'PUR.RETURN.NOT_FOUND' })))
      .toMatchObject({ key: 'errors.PUR.RETURN.NOT_FOUND', reload: 'list' });
    expect(purchaseReturnActionFailure(http(400, { errors: { version: ['Version is required.'] } })))
      .toMatchObject({ key: 'errors.COMMON.REQUEST.VALIDATION_FAILED', fields: ['version: Version is required.'], reload: 'none' });
    expect(purchaseReturnActionFailure(http(403, {})).key).toBe('errors.COMMON.PERMISSION.DENIED');
    expect(purchaseReturnActionFailure(http(500, { traceId: 'rt-500' }))).toMatchObject({ key: 'errors.http.unknown', traceId: 'rt-500' });
    expect(purchaseReturnActionFailure(http(0, null)).key).toBe('errors.http.network');
  });
});

describe('PUR-RET-UI 介面 4.16 SUBMIT / DELETE (WU-PUR-007e4)', () => {
  let granted: string[];
  let confirm: ReturnType<typeof vi.fn>;
  let success: ReturnType<typeof vi.fn>;
  beforeEach(() => {
    granted = [...ALL];
    confirm = vi.fn(() => of(true)); success = vi.fn();
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter([]),
      ...provideTestTranslations('en'), provideNzIcons(APP_ICONS), { provide: ANIMATION_MODULE_TYPE, useValue: 'NoopAnimations' },
      { provide: ErpDialogService, useValue: { confirm, success } },
      { provide: CompanyContextService, useValue: { current: signal({ id: 1 }) } },
      { provide: PermissionService, useValue: { has: (c: string) => granted.includes(c), hasAny: (c: string[]) => c.some(x => granted.includes(x)) } }] });
  });
  afterEach(() => TestBed.inject(HttpTestingController).verify());

  const isList = (r: HttpRequest<unknown>) => r.url === API && r.method === 'GET';
  const isDetail = (r: HttpRequest<unknown>) => r.url === `${API}/1` && r.method === 'GET';
  const isDelete = (r: HttpRequest<unknown>) => r.url === `${API}/1` && r.method === 'DELETE';
  async function open(status = 'Draft', version = 3, lines = 2) {
    const fixture = TestBed.createComponent(PurchaseReturnPage);
    TestBed.tick();
    const http = TestBed.inject(HttpTestingController);
    const body = list(row(1, status, version));
    http.expectOne(isList).flush(body);
    fixture.detectChanges(); await settle();
    for (const reload of http.match(isList)) reload.flush(body);
    fixture.componentInstance.view(row(1, status, version) as never);
    http.expectOne(isDetail).flush(detail(status, version, lines));
    fixture.detectChanges(); await settle(); fixture.detectChanges();
    const element = fixture.nativeElement as HTMLElement;
    const by = (id: string) => element.querySelector<HTMLElement>(`[data-testid="${id}"]`);
    const text = (id: string) => by(id)?.textContent?.replace(/\s+/g, ' ').trim() ?? null;
    const refresh = async () => { fixture.detectChanges(); await settle(); fixture.detectChanges(); };
    return { fixture, http, by, text, element, refresh };
  }
  const anyAction = '[data-testid="pur-return-submit"],[data-testid="pur-return-delete"]';

  it('PUR-RET-UI-011 only the actions allowed by status and permission are shown; disabled and absent actions explain why', async () => {
    let ctx = await open('Draft');
    expect((ctx.by('pur-return-submit') as HTMLButtonElement).disabled).toBe(false);
    expect((ctx.by('pur-return-delete') as HTMLButtonElement).disabled).toBe(false);
    expect(ctx.by('pur-return-action-hint')).toBeNull();
    ctx.fixture.destroy();

    ctx = await open('Draft', 3, 0);
    expect((ctx.by('pur-return-submit') as HTMLButtonElement).disabled).toBe(true);
    expect(ctx.by('pur-return-submit')!.getAttribute('aria-describedby')).toBe('pur-return-action-hint');
    expect(ctx.text('pur-return-action-hint')).toBe('Add at least one line before submitting.');
    expect((ctx.by('pur-return-delete') as HTMLButtonElement).disabled).toBe(false);
    ctx.fixture.destroy();

    ctx = await open('Rejected');
    expect((ctx.by('pur-return-submit') as HTMLButtonElement).disabled).toBe(true);
    expect(ctx.by('pur-return-delete')).toBeNull();
    expect(ctx.text('pur-return-action-hint')).toBe(
      'A rejected return must be revised and saved (it returns to draft) before it can be submitted again or deleted.');
    ctx.fixture.destroy();

    ctx = await open('PendingApproval');
    expect(ctx.element.querySelector(anyAction)).toBeNull();
    expect(ctx.text('pur-return-action-hint')).toContain('Waiting for approval.');
    ctx.fixture.destroy();

    ctx = await open('Posted');
    expect(ctx.element.querySelector(anyAction)).toBeNull();
    expect(ctx.text('pur-return-action-hint')).toBe('This return is posted: the goods left stock. It can no longer be changed or deleted.');
    ctx.fixture.destroy();

    granted = ['PUR.RETURN.VIEW', 'PUR.RETURN.DELETE'];
    ctx = await open('Draft');
    expect(ctx.by('pur-return-submit')).toBeNull();
    expect(ctx.by('pur-return-delete')).not.toBeNull();
    ctx.fixture.destroy();
    granted = ['PUR.RETURN.VIEW'];
    ctx = await open('Draft');
    expect(ctx.element.querySelector(anyAction)).toBeNull();
  });

  it('PUR-RET-UI-012 SUBMIT confirms that only final approval takes stock out, posts the version and reports the saved outcome', async () => {
    const ctx = await open('Draft');
    confirm.mockReturnValueOnce(of(false));
    ctx.by('pur-return-submit')!.click();
    ctx.http.expectNone(`${API}/1/submit`);
    expect(confirm).toHaveBeenLastCalledWith(expect.objectContaining({ titleKey: 'pur.return.confirmSubmit',
      contentKey: 'pur.return.submitExplanation', okKey: 'pur.return.submit', params: { number: 'PRT-1' } }));

    ctx.by('pur-return-submit')!.click(); ctx.fixture.detectChanges();
    expect((ctx.by('pur-return-submit') as HTMLButtonElement).disabled).toBe(true);
    expect((ctx.by('pur-return-delete') as HTMLButtonElement).disabled).toBe(true);
    expect(ctx.text('pur-return-action-hint')).toBe('Saving… please wait.');
    const request = ctx.http.expectOne(`${API}/1/submit`);
    expect(request.request.method).toBe('POST');
    expect(request.request.body).toEqual({ version: 3 });
    request.flush(JSON.stringify({ id: 1, documentNo: 'PRT-1', status: 'PendingApproval', version: 4, approval: { status: 'Pending' } }));
    ctx.http.expectOne(isDetail).flush(detail('PendingApproval', 4));
    await ctx.refresh();
    expect(success).toHaveBeenCalledWith('pur.return.submittedPending', { number: 'PRT-1' });
    expect(ctx.text('pur-return-detail-status')).toBe('Pending approval');
    expect(ctx.element.querySelector('[data-testid="pur-return-row-1"] .erp-status-tag')?.textContent?.trim()).toBe('Pending approval');
    // The listed amount belonged to the old version: it is not presented as current until the list reloads.
    expect(ctx.by('pur-return-amount-stale-1')).not.toBeNull();
    expect(ctx.text('pur-return-stock-hint')).toContain('Stock leaves the warehouse only after final approval');
    expect(ctx.element.querySelector(anyAction)).toBeNull();
    ctx.fixture.destroy();

    const zeroStep = await open('Draft');
    zeroStep.by('pur-return-submit')!.click();
    zeroStep.http.expectOne(`${API}/1/submit`).flush(JSON.stringify({ id: 1, documentNo: 'PRT-1', status: 'Posted', version: 5,
      approval: { status: 'Approved' } }));
    zeroStep.http.expectOne(isDetail).flush(detail('Posted', 5));
    await zeroStep.refresh();
    expect(success).toHaveBeenLastCalledWith('pur.return.submittedPosted', { number: 'PRT-1' });
    expect(zeroStep.text('pur-return-stock-hint')).toContain('left stock');
  });

  it('PUR-RET-UI-013 a refused SUBMIT names the reason, the return lines and each receipt line\'s shortage; nothing changes', async () => {
    const ctx = await open('Draft');
    ctx.by('pur-return-submit')!.click();
    // Raw text: the shortage quantities must keep the server's digits (1234567890123.123456 is not a double).
    ctx.http.expectOne(`${API}/1/submit`).flush(`{"errorCode":"PUR.RETURN.QUANTITY_EXCEEDED","lineNo":2,"lineNos":[2],
      "receiptLines":[{"receiptLineId":72,"requested":1234567890123.123456,"returnable":0.000001}]}`, { status: 422, statusText: 'x' });
    await ctx.refresh();
    expect(success).not.toHaveBeenCalled();
    expect(ctx.text('pur-return-action-error')).toContain('more than its receipt line still allows');
    expect(ctx.text('pur-return-action-lines')).toBe('Return lines affected: 2 (marked below)');
    expect(ctx.text('pur-return-action-shortages')).toBe('Receipt GR-7 #2: requested 1,234,567,890,123.123456, still returnable 0.000001');
    expect(ctx.by('pur-return-line-2')!.classList.contains('refused')).toBe(true);
    expect(ctx.by('pur-return-line-1')!.classList.contains('refused')).toBe(false);
    expect(ctx.text('pur-return-detail-status')).toBe('Draft');
    expect((ctx.by('pur-return-submit') as HTMLButtonElement).disabled).toBe(false);

    ctx.by('pur-return-submit')!.click();
    ctx.http.expectOne(`${API}/1/submit`).flush(JSON.stringify({ errorCode: 'PUR.RETURN.INVOICED_QUANTITY_EXCEEDED', lineNos: [1],
      receiptLines: [{ receiptLineId: 99, requested: 3, returnable: 1, invoicedOrMatched: 2 }] }), { status: 422, statusText: 'x' });
    await ctx.refresh();
    expect(ctx.text('pur-return-action-error')).toContain('already invoiced or matched');
    expect(ctx.text('pur-return-action-shortages')).toBe('Receipt ID 99: requested 3, returnable without invoices 1 (invoiced or matched 2)');

    ctx.by('pur-return-submit')!.click();
    ctx.http.expectOne(`${API}/1/submit`).flush(JSON.stringify({ errorCode: 'INV.STOCK.INSUFFICIENT' }), { status: 422, statusText: 'x' });
    await ctx.refresh();
    expect(ctx.text('pur-return-action-error')).toContain('Insufficient stock');
    expect(ctx.by('pur-return-action-lines')).toBeNull();
    expect(ctx.by('pur-return-action-shortages')).toBeNull();

    ctx.by('pur-return-submit')!.click();
    ctx.http.expectOne(`${API}/1/submit`).flush(JSON.stringify({ traceId: 'rt-sub-500' }), { status: 500, statusText: 'x' });
    await ctx.refresh();
    expect(ctx.text('pur-return-action-error')).toContain('rt-sub-500');
    expect(success).not.toHaveBeenCalled();
  });

  it('PUR-RET-UI-014 a version conflict re-reads the saved return; a vanished return closes and reloads the list', async () => {
    const ctx = await open('Draft');
    ctx.by('pur-return-submit')!.click();
    ctx.http.expectOne(`${API}/1/submit`).flush(JSON.stringify({ errorCode: 'COMMON.CONCURRENCY.CONFLICT' }), { status: 409, statusText: 'x' });
    ctx.http.expectOne(isDetail).flush(detail('PendingApproval', 6));
    await ctx.refresh();
    expect(ctx.text('pur-return-action-error')).toContain('Someone else changed this record');
    expect(ctx.text('pur-return-detail')).toContain('6');
    expect(ctx.text('pur-return-detail-status')).toBe('Pending approval');
    expect(ctx.element.querySelector('[data-testid="pur-return-row-1"] .erp-status-tag')?.textContent?.trim()).toBe('Pending approval');
    expect(ctx.element.querySelector(anyAction)).toBeNull();
    ctx.fixture.destroy();

    const gone = await open('Draft');
    gone.by('pur-return-delete')!.click();
    gone.http.expectOne(isDelete).flush(JSON.stringify({ errorCode: 'PUR.RETURN.NOT_FOUND' }), { status: 404, statusText: 'x' });
    await gone.refresh();
    gone.http.expectOne(isList).flush(list());
    await gone.refresh();
    expect(gone.by('pur-return-detail')).toBeNull();
    expect(gone.text('pur-return-error')).toContain('This purchase return was not found');
    expect(success).not.toHaveBeenCalled();
  });

  it('PUR-RET-UI-015 DELETE confirms as a danger action, sends the version, closes the detail and reloads the list', async () => {
    const ctx = await open('Draft', 7);
    confirm.mockReturnValueOnce(of(false));
    ctx.by('pur-return-delete')!.click();
    ctx.http.expectNone(isDelete);
    expect(confirm).toHaveBeenLastCalledWith(expect.objectContaining({ titleKey: 'pur.return.confirmDelete',
      contentKey: 'pur.return.deleteExplanation', okKey: 'pur.return.delete', danger: true, params: { number: 'PRT-1' } }));
    ctx.by('pur-return-delete')!.click();
    const request = ctx.http.expectOne(isDelete);
    expect(request.request.params.get('version')).toBe('7');
    request.flush(null, { status: 204, statusText: 'No Content' });
    await ctx.refresh();
    ctx.http.expectOne(isList).flush(list());
    await ctx.refresh();
    expect(success).toHaveBeenCalledWith('pur.return.deleted', { number: 'PRT-1' });
    expect(ctx.by('pur-return-detail')).toBeNull();
    expect(ctx.by('pur-return-row-1')).toBeNull();
    ctx.fixture.destroy();

    const refused = await open('Draft');
    refused.by('pur-return-delete')!.click();
    refused.http.expectOne(isDelete).flush(JSON.stringify({ errorCode: 'PUR.RETURN.NOT_DELETABLE' }), { status: 422, statusText: 'x' });
    refused.http.expectOne(isDetail).flush(detail('PendingApproval', 4));
    await refused.refresh();
    expect(refused.text('pur-return-action-error')).toContain('Only a draft return can be deleted');
    expect(refused.text('pur-return-detail-status')).toBe('Pending approval');
    expect(success).toHaveBeenCalledTimes(1);
  });
});

describe('PUR-RET-UI 介面 4.16 entry to 4.17／4.18 (WU-PUR-007e5b)', () => {
  let granted: string[];
  beforeEach(() => {
    granted = ['PUR.RETURN.VIEW', 'PUR.RETURN.CREATE', 'PUR.RETURN.EDIT'];
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter([]),
      ...provideTestTranslations('en'), provideNzIcons(APP_ICONS), { provide: ANIMATION_MODULE_TYPE, useValue: 'NoopAnimations' },
      { provide: ErpDialogService, useValue: { confirm: vi.fn(), success: vi.fn() } },
      { provide: CompanyContextService, useValue: { current: signal({ id: 1 }) } },
      { provide: PermissionService, useValue: { has: (c: string) => granted.includes(c), hasAny: (c: string[]) => c.some(x => granted.includes(x)) } }] });
  });
  afterEach(() => TestBed.inject(HttpTestingController).verify());

  async function open(status: string) {
    const fixture = TestBed.createComponent(PurchaseReturnPage);
    TestBed.tick();
    const http = TestBed.inject(HttpTestingController);
    const body = list(row(1, status, 3));
    http.expectOne(r => r.url === API && r.method === 'GET').flush(body);
    fixture.detectChanges(); await settle();
    for (const reload of http.match(r => r.url === API && r.method === 'GET')) reload.flush(body);
    fixture.componentInstance.view(row(1, status, 3) as never);
    http.expectOne(`${API}/1`).flush(detail(status, 3, 2));
    fixture.detectChanges(); await settle(); fixture.detectChanges();
    const by = (id: string) => (fixture.nativeElement as HTMLElement).querySelector<HTMLAnchorElement>(`[data-testid="${id}"]`);
    return { fixture, by };
  }

  it('PUR-RET-UI-023 "New return" needs CREATE; "Revise" shows only for Draft / Rejected returns with EDIT', async () => {
    for (const status of ['Draft', 'Rejected']) {
      const ctx = await open(status);
      expect(ctx.by('pur-return-new')?.getAttribute('href')).toBe('/pur/purchase-returns/new');
      expect(ctx.by('pur-return-new')?.textContent?.trim()).toBe('New return');
      expect(ctx.by('pur-return-edit')?.getAttribute('href')).toBe('/pur/purchase-returns/1/edit');
      expect(ctx.by('pur-return-edit')?.textContent?.trim()).toBe('Revise');
      ctx.fixture.destroy();
    }
    for (const status of ['PendingApproval', 'Posted']) {
      const ctx = await open(status);
      expect(ctx.by('pur-return-edit')).toBeNull();
      ctx.fixture.destroy();
    }
    granted = ['PUR.RETURN.VIEW'];
    const ctx = await open('Draft');
    expect(ctx.by('pur-return-new')).toBeNull();
    expect(ctx.by('pur-return-edit')).toBeNull();
  });
});
