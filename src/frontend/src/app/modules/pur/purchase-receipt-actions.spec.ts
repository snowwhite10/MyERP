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
import { PurchaseReceiptPage } from './purchase-receipt-page';
import { purchaseReceiptActionFailure } from './purchase-receipt.service';

const API = '/api/v1/pur/purchase-receipts';
const ALL = ['PUR.RECEIPT.VIEW', 'PUR.RECEIPT.SUBMIT', 'PUR.RECEIPT.DELETE'];
const row = (id: number, status = 'Draft', version = 3) => ({ id, documentNo: `GR-${id}`, businessDate: '2026-11-20', purchaseOrderId: 41,
  purchaseOrderDocumentNo: 'PO-41', supplierId: 5, status, currency: 'USD', lineCount: 1, totalQuantity: '4', version });
const list = (...rows: object[]) => JSON.stringify({ items: rows, totalCount: rows.length, page: 1, pageSize: 20 });
const detail = (status = 'Draft', version = 3, lines = 1) => `{"id":1,"documentNo":"GR-1","status":"${status}","version":${version},
  "purchaseOrderId":41,"supplierId":5,"currency":"USD","businessDate":"2026-11-20","lines":[${Array.from({ length: lines }, (_, i) =>
  `{"id":${11 + i},"lineNumber":${i + 1},"purchaseOrderLineId":71,"materialId":77,"quantity":4,"warehouseId":3,"unitCost":10.5,"tracking":[]}`).join(',')}]}`;
const settle = async () => { for (let i = 0; i < 5; i++) await new Promise(resolve => setTimeout(resolve, 0)); };

describe('PUR-RECV-ACT rules', () => {
  const http = (status: number, error: unknown) => new HttpErrorResponse({ status, error });

  it('PUR-RECV-UI-010 action failures name the reason, keep the lot / serial line, field reasons and trace IDs, and say what to reload', () => {
    expect(purchaseReceiptActionFailure(http(409, { errorCode: 'COMMON.CONCURRENCY.CONFLICT' })))
      .toEqual({ key: 'errors.COMMON.CONCURRENCY.CONFLICT_RELOADED', traceId: null, lineNo: null, fields: [], reload: 'detail' });
    for (const code of ['NOT_SUBMITTABLE', 'NOT_DELETABLE', 'APPROVAL_STATE_CHANGED'])
      expect(purchaseReceiptActionFailure(http(422, { errorCode: `PUR.RECEIPT.${code}` })))
        .toMatchObject({ key: `errors.PUR.RECEIPT.${code}`, reload: 'detail' });
    for (const code of ['QUANTITY_EXCEEDED', 'INVALID_SOURCE', 'INVALID_LINES', 'COST_UNAVAILABLE'])
      expect(purchaseReceiptActionFailure(http(422, { errorCode: `PUR.RECEIPT.${code}` })))
        .toMatchObject({ key: `errors.PUR.RECEIPT.${code}`, lineNo: null, reload: 'none' });
    expect(purchaseReceiptActionFailure(http(409, { errorCode: 'PUR.RECEIPT.POSTING_CONFLICT' })))
      .toMatchObject({ key: 'errors.PUR.RECEIPT.POSTING_CONFLICT', reload: 'none' });
    for (const code of ['TRACKING_REQUIRED', 'TRACKING_MODE_MISMATCH', 'SERIAL_DUPLICATE'])
      expect(purchaseReceiptActionFailure(http(422, { errorCode: `PUR.RECEIPT.${code}`, lineNo: 2 })))
        .toMatchObject({ key: `errors.PUR.RECEIPT.${code}`, lineNo: 2, reload: 'none' });
    // Malformed line numbers are dropped instead of rendering junk.
    expect(purchaseReceiptActionFailure(http(422, { errorCode: 'PUR.RECEIPT.TRACKING_REQUIRED', lineNo: 0 })).lineNo).toBeNull();
    expect(purchaseReceiptActionFailure(http(422, { errorCode: 'PUR.RECEIPT.TRACKING_REQUIRED', lineNo: '2' })).lineNo).toBeNull();
    expect(purchaseReceiptActionFailure(http(404, { errorCode: 'PUR.RECEIPT.NOT_FOUND' })))
      .toMatchObject({ key: 'errors.PUR.RECEIPT.NOT_FOUND', reload: 'list' });
    expect(purchaseReceiptActionFailure(http(400, { errors: { version: ['Version is required.'] } })))
      .toMatchObject({ key: 'errors.COMMON.REQUEST.VALIDATION_FAILED', fields: ['version: Version is required.'], reload: 'none' });
    expect(purchaseReceiptActionFailure(http(403, {})).key).toBe('errors.COMMON.PERMISSION.DENIED');
    expect(purchaseReceiptActionFailure(http(500, { traceId: 'gr-500' }))).toMatchObject({ key: 'errors.http.unknown', traceId: 'gr-500' });
    expect(purchaseReceiptActionFailure(http(0, null)).key).toBe('errors.http.network');
  });
});

describe('PUR-RECV-UI 介面 4.4 SUBMIT / DELETE (WU-PUR-007e2)', () => {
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
  async function open(status = 'Draft', version = 3, lines = 1) {
    const fixture = TestBed.createComponent(PurchaseReceiptPage);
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
  const anyAction = '[data-testid="pur-receipt-submit"],[data-testid="pur-receipt-delete"]';

  it('PUR-RECV-UI-011 only the actions allowed by status and permission are shown; disabled and absent actions explain why', async () => {
    let ctx = await open('Draft');
    expect((ctx.by('pur-receipt-submit') as HTMLButtonElement).disabled).toBe(false);
    expect((ctx.by('pur-receipt-delete') as HTMLButtonElement).disabled).toBe(false);
    expect(ctx.by('pur-receipt-action-hint')).toBeNull();
    ctx.fixture.destroy();

    ctx = await open('Draft', 3, 0);
    expect((ctx.by('pur-receipt-submit') as HTMLButtonElement).disabled).toBe(true);
    expect(ctx.by('pur-receipt-submit')!.getAttribute('aria-describedby')).toBe('pur-receipt-action-hint');
    expect(ctx.text('pur-receipt-action-hint')).toBe('Add at least one line before submitting.');
    expect((ctx.by('pur-receipt-delete') as HTMLButtonElement).disabled).toBe(false);
    ctx.fixture.destroy();

    ctx = await open('Rejected');
    expect((ctx.by('pur-receipt-submit') as HTMLButtonElement).disabled).toBe(true);
    expect(ctx.by('pur-receipt-delete')).toBeNull();
    expect(ctx.text('pur-receipt-action-hint')).toBe(
      'A rejected receipt must be revised and saved (it returns to draft) before it can be submitted again or deleted.');
    ctx.fixture.destroy();

    ctx = await open('PendingApproval');
    expect(ctx.element.querySelector(anyAction)).toBeNull();
    expect(ctx.text('pur-receipt-action-hint')).toBe(
      'Waiting for approval. The approver decides in the approval inbox; no other action is available now.');
    ctx.fixture.destroy();

    ctx = await open('Posted');
    expect(ctx.element.querySelector(anyAction)).toBeNull();
    expect(ctx.text('pur-receipt-action-hint')).toBe('This receipt is posted to stock. It can no longer be changed or deleted.');
    ctx.fixture.destroy();

    granted = ['PUR.RECEIPT.VIEW', 'PUR.RECEIPT.DELETE'];
    ctx = await open('Draft');
    expect(ctx.by('pur-receipt-submit')).toBeNull();
    expect(ctx.by('pur-receipt-delete')).not.toBeNull();
    ctx.fixture.destroy();
    granted = ['PUR.RECEIPT.VIEW'];
    ctx = await open('Draft');
    expect(ctx.element.querySelector(anyAction)).toBeNull();
  });

  it('PUR-RECV-UI-012 SUBMIT confirms that only final approval adds stock, posts the version and reports the saved outcome', async () => {
    const ctx = await open('Draft');
    confirm.mockReturnValueOnce(of(false));
    ctx.by('pur-receipt-submit')!.click();
    ctx.http.expectNone(`${API}/1/submit`);
    expect(confirm).toHaveBeenLastCalledWith(expect.objectContaining({ titleKey: 'pur.receipt.confirmSubmit',
      contentKey: 'pur.receipt.submitExplanation', okKey: 'pur.receipt.submit', params: { number: 'GR-1' } }));

    ctx.by('pur-receipt-submit')!.click(); ctx.fixture.detectChanges();
    expect((ctx.by('pur-receipt-submit') as HTMLButtonElement).disabled).toBe(true);
    expect((ctx.by('pur-receipt-delete') as HTMLButtonElement).disabled).toBe(true);
    expect(ctx.text('pur-receipt-action-hint')).toBe('Saving… please wait.');
    const request = ctx.http.expectOne(`${API}/1/submit`);
    expect(request.request.method).toBe('POST');
    expect(request.request.body).toEqual({ version: 3 });
    request.flush(JSON.stringify({ id: 1, documentNo: 'GR-1', status: 'PendingApproval', version: 4, approval: { status: 'Pending' } }));
    ctx.http.expectOne(isDetail).flush(detail('PendingApproval', 4));
    await ctx.refresh();
    expect(success).toHaveBeenCalledWith('pur.receipt.submittedPending', { number: 'GR-1' });
    expect(ctx.text('pur-receipt-detail-status')).toBe('Pending approval');
    expect(ctx.element.querySelector('[data-testid="pur-receipt-row-1"] .erp-status-tag')?.textContent?.trim()).toBe('Pending approval');
    expect(ctx.text('pur-receipt-stock-hint')).toContain('Stock is added only after final approval');
    expect(ctx.element.querySelector(anyAction)).toBeNull();
    ctx.fixture.destroy();

    const zeroStep = await open('Draft');
    zeroStep.by('pur-receipt-submit')!.click();
    zeroStep.http.expectOne(`${API}/1/submit`).flush(JSON.stringify({ id: 1, documentNo: 'GR-1', status: 'Posted', version: 5,
      approval: { status: 'Approved' } }));
    zeroStep.http.expectOne(isDetail).flush(detail('Posted', 5));
    await zeroStep.refresh();
    expect(success).toHaveBeenLastCalledWith('pur.receipt.submittedPosted', { number: 'GR-1' });
    expect(zeroStep.text('pur-receipt-stock-hint')).toContain('added to stock');
  });

  it('PUR-RECV-UI-013 a refused SUBMIT names the reason (and the lot / serial line), changes nothing and keeps the receipt', async () => {
    const ctx = await open('Draft');
    ctx.by('pur-receipt-submit')!.click();
    ctx.http.expectOne(`${API}/1/submit`).flush(JSON.stringify({ errorCode: 'PUR.RECEIPT.QUANTITY_EXCEEDED' }), { status: 422, statusText: 'x' });
    await ctx.refresh();
    expect(success).not.toHaveBeenCalled();
    expect(ctx.text('pur-receipt-action-error')).toContain('more than the purchase order line still has open');
    expect(ctx.by('pur-receipt-action-line')).toBeNull();
    expect(ctx.text('pur-receipt-detail-status')).toBe('Draft');
    expect((ctx.by('pur-receipt-submit') as HTMLButtonElement).disabled).toBe(false);

    ctx.by('pur-receipt-submit')!.click();
    ctx.http.expectOne(`${API}/1/submit`).flush(JSON.stringify({ errorCode: 'PUR.RECEIPT.TRACKING_REQUIRED', lineNo: 2 }),
      { status: 422, statusText: 'x' });
    await ctx.refresh();
    expect(ctx.text('pur-receipt-action-error')).toContain('lot or serial numbers');
    expect(ctx.text('pur-receipt-action-line')).toBe('Receipt line 2');

    ctx.by('pur-receipt-submit')!.click();
    ctx.http.expectOne(`${API}/1/submit`).flush(JSON.stringify({ traceId: 'gr-sub-500' }), { status: 500, statusText: 'x' });
    await ctx.refresh();
    expect(ctx.text('pur-receipt-action-error')).toContain('gr-sub-500');
    expect(ctx.by('pur-receipt-action-line')).toBeNull();
    expect(success).not.toHaveBeenCalled();
  });

  it('PUR-RECV-UI-014 a version conflict re-reads the saved receipt; a vanished receipt closes and reloads the list', async () => {
    const ctx = await open('Draft');
    ctx.by('pur-receipt-submit')!.click();
    ctx.http.expectOne(`${API}/1/submit`).flush(JSON.stringify({ errorCode: 'COMMON.CONCURRENCY.CONFLICT' }), { status: 409, statusText: 'x' });
    ctx.http.expectOne(isDetail).flush(detail('PendingApproval', 6));
    await ctx.refresh();
    expect(ctx.text('pur-receipt-action-error')).toContain('Someone else changed this record');
    expect(ctx.text('pur-receipt-detail')).toContain('6');
    expect(ctx.text('pur-receipt-detail-status')).toBe('Pending approval');
    // The list row follows the re-read saved receipt, so list and detail never disagree.
    expect(ctx.element.querySelector('[data-testid="pur-receipt-row-1"] .erp-status-tag')?.textContent?.trim()).toBe('Pending approval');
    expect(ctx.element.querySelector(anyAction)).toBeNull();
    ctx.fixture.destroy();

    const gone = await open('Draft');
    gone.by('pur-receipt-delete')!.click();
    gone.http.expectOne(isDelete).flush(JSON.stringify({ errorCode: 'PUR.RECEIPT.NOT_FOUND' }), { status: 404, statusText: 'x' });
    await gone.refresh();
    gone.http.expectOne(isList).flush(list());
    await gone.refresh();
    expect(gone.by('pur-receipt-detail')).toBeNull();
    expect(gone.text('pur-receipt-error')).toContain('This purchase receipt was not found');
    expect(success).not.toHaveBeenCalled();
  });

  it('PUR-RECV-UI-015 DELETE confirms as a danger action, sends the version, closes the detail and reloads the list', async () => {
    const ctx = await open('Draft', 7);
    confirm.mockReturnValueOnce(of(false));
    ctx.by('pur-receipt-delete')!.click();
    ctx.http.expectNone(isDelete);
    expect(confirm).toHaveBeenLastCalledWith(expect.objectContaining({ titleKey: 'pur.receipt.confirmDelete',
      contentKey: 'pur.receipt.deleteExplanation', okKey: 'pur.receipt.delete', danger: true, params: { number: 'GR-1' } }));
    ctx.by('pur-receipt-delete')!.click();
    const request = ctx.http.expectOne(isDelete);
    expect(request.request.params.get('version')).toBe('7');
    request.flush(null, { status: 204, statusText: 'No Content' });
    await ctx.refresh();
    ctx.http.expectOne(isList).flush(list());
    await ctx.refresh();
    expect(success).toHaveBeenCalledWith('pur.receipt.deleted', { number: 'GR-1' });
    expect(ctx.by('pur-receipt-detail')).toBeNull();
    expect(ctx.by('pur-receipt-row-1')).toBeNull();
    ctx.fixture.destroy();

    const refused = await open('Draft');
    refused.by('pur-receipt-delete')!.click();
    refused.http.expectOne(isDelete).flush(JSON.stringify({ errorCode: 'PUR.RECEIPT.NOT_DELETABLE' }), { status: 422, statusText: 'x' });
    refused.http.expectOne(isDetail).flush(detail('PendingApproval', 4));
    await refused.refresh();
    expect(refused.text('pur-receipt-action-error')).toContain('Only a draft receipt can be deleted');
    expect(refused.text('pur-receipt-detail-status')).toBe('Pending approval');
    expect(success).toHaveBeenCalledTimes(1);
  });
});

describe('PUR-RECV-UI 介面 4.4 entry to 4.5／4.6 (WU-PUR-007e3b)', () => {
  let granted: string[];
  beforeEach(() => {
    granted = ['PUR.RECEIPT.VIEW', 'PUR.RECEIPT.CREATE', 'PUR.RECEIPT.EDIT'];
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter([]),
      ...provideTestTranslations('en'), provideNzIcons(APP_ICONS), { provide: ANIMATION_MODULE_TYPE, useValue: 'NoopAnimations' },
      { provide: ErpDialogService, useValue: { confirm: vi.fn(() => of(true)), success: vi.fn() } },
      { provide: CompanyContextService, useValue: { current: signal({ id: 1 }) } },
      { provide: PermissionService, useValue: { has: (c: string) => granted.includes(c), hasAny: (c: string[]) => c.some(x => granted.includes(x)) } }] });
  });
  afterEach(() => TestBed.inject(HttpTestingController).verify());

  async function open(status: string) {
    const fixture = TestBed.createComponent(PurchaseReceiptPage);
    TestBed.tick();
    const http = TestBed.inject(HttpTestingController);
    const body = list(row(1, status));
    http.expectOne(r => r.url === API && r.method === 'GET').flush(body);
    fixture.detectChanges(); await settle();
    for (const reload of http.match(r => r.url === API && r.method === 'GET')) reload.flush(body);
    fixture.componentInstance.view(row(1, status) as never);
    http.expectOne(`${API}/1`).flush(detail(status));
    fixture.detectChanges(); await settle(); fixture.detectChanges();
    const by = (id: string) => (fixture.nativeElement as HTMLElement).querySelector<HTMLAnchorElement>(`[data-testid="${id}"]`);
    return { fixture, by };
  }

  it('PUR-RECV-UI-023 "New receipt" needs CREATE; "Revise" shows only for Draft / Rejected receipts with EDIT', async () => {
    for (const status of ['Draft', 'Rejected']) {
      const ctx = await open(status);
      expect(ctx.by('pur-receipt-new')?.getAttribute('href')).toBe('/pur/purchase-receipts/new');
      expect(ctx.by('pur-receipt-edit')?.getAttribute('href')).toBe('/pur/purchase-receipts/1/edit');
      expect(ctx.by('pur-receipt-edit')?.textContent?.trim()).toBe('Revise');
      ctx.fixture.destroy();
    }
    for (const status of ['PendingApproval', 'Posted']) {
      const ctx = await open(status);
      expect(ctx.by('pur-receipt-edit')).toBeNull();
      ctx.fixture.destroy();
    }
    granted = ['PUR.RECEIPT.VIEW'];
    const ctx = await open('Draft');
    expect(ctx.by('pur-receipt-new')).toBeNull();
    expect(ctx.by('pur-receipt-edit')).toBeNull();
  });
});
