import { HttpErrorResponse, HttpRequest, provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ANIMATION_MODULE_TYPE, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { provideNzIcons } from 'ng-zorro-antd/icon';
import { of, TimeoutError } from 'rxjs';
import { vi } from 'vitest';
import enPur from '../../../../public/i18n/en/pur.json';
import hansPur from '../../../../public/i18n/zh-Hans/pur.json';
import hantPur from '../../../../public/i18n/zh-Hant/pur.json';
import enErrors from '../../../../public/i18n/en/errors.json';
import hansErrors from '../../../../public/i18n/zh-Hans/errors.json';
import hantErrors from '../../../../public/i18n/zh-Hant/errors.json';
import enLayout from '../../../../public/i18n/en/layout.json';
import hansLayout from '../../../../public/i18n/zh-Hans/layout.json';
import hantLayout from '../../../../public/i18n/zh-Hant/layout.json';
import { provideTestTranslations } from '../../../testing/i18n-fixtures';
import { PermissionService } from '../../core/auth/permission.service';
import { DocumentPrintService } from '../../shared/printing/document-print.service';
import { CompanyContextService } from '../../core/company/company-context.service';
import { APP_ICONS } from '../../core/icons';
import { ErpDialogService } from '../../shared/dialogs/dialog.service';
import { MAIN_MENU } from '../../layout/menu';
import { PUR_ROUTES } from './pur.routes';
import { PurchaseReturnPage } from './purchase-return-page';
import { PURCHASE_RETURN_ERROR_CODES, purchaseReturnExportFailure, purchaseReturnFilterIssue } from './purchase-return.service';

const API = '/api/v1/pur/purchase-returns';
const row = (id: number, status = 'Posted', order: string | null = `PO-${id}`, estimated = status !== 'Posted') => `{"id":${id},
  "documentNo":"PRT-${id}","businessDate":"2026-11-20","purchaseOrderId":${40 + id},"purchaseOrderDocumentNo":${order === null ? 'null' : `"${order}"`},
  "supplierId":5,"currency":"USD","status":"${status}","lineCount":2,"totalQuantity":12345.123456,"returnAmount":1234567890123.1234,
  "amountEstimated":${estimated},"version":3}`;
const list = (...rows: string[]) => `{"items":[${rows.join(',')}],"totalCount":${rows.length},"page":1,"pageSize":20}`;
/** Raw JSON text so the decimal digits are exactly the server's (1234567890123.123456 is not representable as a double). */
const detailJson = (id = 1, status = 'Posted', lines = true, version = 3) => `{"id":${id},"documentNo":"PRT-${id}","status":"${status}",
  "version":${version},"purchaseOrderId":${40 + id},"purchaseOrderNo":"PO-${id}","supplierId":5,"currency":"USD","businessDate":"2026-11-20",
  "lines":${lines ? `[
  {"id":11,"lineNumber":1,"receiptId":7,"receiptDocumentNo":"GR-7","receiptLineId":71,"receiptLineNumber":2,"originalMovementId":900,
   "materialId":77,"warehouseId":3,"locationId":null,"quantity":1234567890123.123456,"receiptUnitCost":10.5,
   "originalUnitCost":${status === 'Posted' ? '9.25' : 'null'},"returnableQuantity":0.000001,
   "tracking":[{"seqNo":1,"lotNo":"L-01","serialNo":null,"quantity":1.5}]},
  {"id":12,"lineNumber":2,"receiptId":8,"receiptDocumentNo":"GR-8","receiptLineId":72,"receiptLineNumber":1,"originalMovementId":901,
   "materialId":78,"warehouseId":4,"locationId":null,"quantity":1,"receiptUnitCost":0.000001,"originalUnitCost":null,"returnableQuantity":3,
   "tracking":[{"seqNo":1,"lotNo":null,"serialNo":"SN-9","quantity":1}]},
  {"id":13,"lineNumber":3,"receiptId":8,"receiptDocumentNo":"GR-8","receiptLineId":73,"receiptLineNumber":2,"originalMovementId":902,
   "materialId":79,"warehouseId":4,"locationId":null,"quantity":4,"receiptUnitCost":2,"originalUnitCost":null,"returnableQuantity":0,"tracking":[]}]`
  : '[]'}}`;
const csv = (rows: number) => new Blob(['﻿Return no.,Status\r\n' + Array.from({ length: rows }, (_, i) => `"PRT-1, ""A""",Posted ${i}\r\n`).join('')]);
const settle = async () => { for (let i = 0; i < 5; i++) await new Promise(resolve => setTimeout(resolve, 0)); };

describe('PUR-RET-UI rules', () => {
  const http = (status: number, error: unknown) => new HttpErrorResponse({ status, error });
  const filter = { keyword: '', from: '', to: '', status: '', purchaseOrderId: null };

  it('PUR-RET-UI-002 filter issues mirror the server 400 rules before any request', () => {
    expect(purchaseReturnFilterIssue(filter)).toBeNull();
    expect(purchaseReturnFilterIssue({ ...filter, from: '2026-02-30' })).toBe('date');
    expect(purchaseReturnFilterIssue({ ...filter, from: '2028-02-29', to: '2028-02-28' })).toBe('range');
    expect(purchaseReturnFilterIssue({ ...filter, from: '2028-02-29', to: '2028-02-29' })).toBeNull();
    expect(purchaseReturnFilterIssue({ ...filter, purchaseOrderId: -1 })).toBe('order');
    expect(purchaseReturnFilterIssue({ ...filter, purchaseOrderId: 1.5 })).toBe('order');
    expect(purchaseReturnFilterIssue({ ...filter, purchaseOrderId: 9 })).toBeNull();
  });

  it('PUR-RET-UI-007 export failures name the limit, permission, filters, timeout, network and rate limit; 5xx keeps the trace', () => {
    expect(purchaseReturnExportFailure(http(422, { errorCode: 'PUR.RETURN.EXPORT_LIMIT' })).key).toBe('errors.PUR.RETURN.EXPORT_LIMIT');
    expect(purchaseReturnExportFailure(http(403, {})).key).toBe('pur.return.exportDenied');
    expect(purchaseReturnExportFailure(http(400, { errors: { status: ['Unknown purchase return status.'] } })))
      .toEqual({ key: 'pur.return.exportInvalid', traceId: null, details: ['status: Unknown purchase return status.'] });
    expect(purchaseReturnExportFailure(new TimeoutError()).key).toBe('pur.return.exportTimeout');
    expect(purchaseReturnExportFailure(http(0, null)).key).toBe('errors.http.network');
    expect(purchaseReturnExportFailure(http(429, null)).key).toBe('errors.COMMON.REQUEST.RATE_LIMITED');
    expect(purchaseReturnExportFailure(http(500, { traceId: 't-500' }))).toEqual({ key: 'pur.return.exportFailed', traceId: 't-500', details: [] });
  });

  it('PUR-RET-UI-008 every return text, error and the menu label exist in all three languages', () => {
    const keys = (value: unknown, prefix = ''): string[] => typeof value === 'object' && value !== null
      ? Object.entries(value).flatMap(([k, v]) => keys(v, prefix + k + '.')) : [prefix];
    const en = keys(enPur.return).sort();
    expect(en.length).toBeGreaterThan(60);
    expect(keys(hantPur.return).sort()).toEqual(en);
    expect(keys(hansPur.return).sort()).toEqual(en);
    const codes = PURCHASE_RETURN_ERROR_CODES.filter(c => c.startsWith('PUR.RETURN.')).map(c => c.slice('PUR.RETURN.'.length)).sort();
    for (const errors of [enErrors, hantErrors, hansErrors]) expect(Object.keys(errors.PUR.RETURN).sort()).toEqual(codes);
    expect([enLayout, hantLayout, hansLayout].map(l => l.menu.purchaseReturns)).toEqual(['Purchase returns', '採購退貨', '采购退货']);
    // Status wording follows the server CSV (zh-Hans Rejected = 已拒绝) so screen and file agree.
    expect([hantPur.return.state.rejected, hansPur.return.state.rejected]).toEqual(['已駁回', '已拒绝']);
  });

  it('PUR-RET-UI-005 the menu entry and the route both require PUR.RETURN.VIEW', () => {
    const entry = MAIN_MENU.flatMap(m => m.children ?? []).find(c => c.route === '/pur/purchase-returns');
    expect(entry?.permission).toBe('PUR.RETURN.VIEW');
    const route = PUR_ROUTES.find(r => r.path === 'purchase-returns');
    expect(route?.canActivate?.length).toBe(1);
  });
});

describe('PUR-RET-UI 介面 3.16 purchase return page', () => {
  let granted: string[];
  let clicks: ReturnType<typeof vi.spyOn>;
  let printSpy: ReturnType<typeof vi.spyOn>;
  let company: ReturnType<typeof signal<{ id: number }>>;
  beforeEach(() => {
    granted = ['PUR.RETURN.VIEW', 'PUR.RETURN.EXPORT'];
    company = signal({ id: 1 });
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter([]),
      ...provideTestTranslations('en'), provideNzIcons(APP_ICONS), { provide: ANIMATION_MODULE_TYPE, useValue: 'NoopAnimations' },
      { provide: CompanyContextService, useValue: { current: company } },
      { provide: PermissionService, useValue: { has: (c: string) => granted.includes(c), hasAny: (c: string[]) => c.some(x => granted.includes(x)) } }] });
    URL.createObjectURL = vi.fn(() => 'blob:return');
    URL.revokeObjectURL = vi.fn();
    clicks = vi.spyOn(HTMLAnchorElement.prototype, 'click').mockImplementation(() => undefined);
    printSpy = vi.spyOn(window, 'print').mockImplementation(() => undefined);
  });
  afterEach(() => { clicks.mockRestore(); printSpy.mockRestore(); TestBed.inject(HttpTestingController).verify(); });

  const isList = (r: HttpRequest<unknown>) => r.url === API && r.method === 'GET';
  const isExport = (r: HttpRequest<unknown>) => r.url === `${API}/export`;
  const isDetail = (id: number) => (r: HttpRequest<unknown>) => r.url === `${API}/${id}`;
  async function create(body = list(row(1), row(2, 'PendingApproval', null))) {
    const fixture = TestBed.createComponent(PurchaseReturnPage);
    TestBed.tick();
    const http = TestBed.inject(HttpTestingController);
    http.expectOne(isList).flush(body);
    fixture.detectChanges(); await settle();
    for (const reload of http.match(isList)) reload.flush(body);
    fixture.detectChanges();
    const element = fixture.nativeElement as HTMLElement;
    const by = (id: string) => element.querySelector<HTMLElement>(`[data-testid="${id}"]`);
    const text = (id: string) => by(id)?.textContent?.replace(/\s+/g, ' ').trim() ?? null;
    return { fixture, http, by, text, element, view: fixture.componentInstance };
  }
  async function open(ctx: Awaited<ReturnType<typeof create>>, body = detailJson()) {
    ctx.view.view({ id: 1 } as never);
    ctx.http.expectOne(isDetail(1)).flush(body);
    ctx.fixture.detectChanges(); await settle(); ctx.fixture.detectChanges();
  }

  it('PUR-RET-UI-001 lists saved returns with exact amounts and opens the saved detail with source receipt lines, costs and lot / serial', async () => {
    const ctx = await create();
    expect(ctx.text('pur-return-row-1')).toContain('PRT-1');
    expect(ctx.text('pur-return-row-1')).toContain('PO-1');
    expect(ctx.text('pur-return-row-1')).toContain('12,345.123456');
    expect(ctx.text('pur-return-row-1')).toContain('1,234,567,890,123.1234');
    expect(ctx.text('pur-return-row-2')).toContain('Order ID 42');
    expect(ctx.text('pur-return-row-2')).toContain('Pending approval');
    await open(ctx);
    expect(ctx.text('pur-return-detail-order')).toBe('PO-1');
    expect(ctx.text('pur-return-detail-amount')).toBe('1,234,567,890,123.1234');
    expect(ctx.text('pur-return-line-1')).toContain('GR-7 · line 2');
    expect(ctx.text('pur-return-line-1')).toContain('1,234,567,890,123.123456');
    expect(ctx.text('pur-return-line-1')).toContain('0.000001');
    expect(ctx.text('pur-return-line-1')).toContain('9.25Original receipt cost');
    expect(ctx.text('pur-return-line-1')).toContain('Lot L-01 · 1.5');
    expect(ctx.text('pur-return-line-2')).toContain('Serial SN-9');
    expect(ctx.text('pur-return-line-3')).toContain('—');
    expect(ctx.text('pur-return-stock-hint')).toBe('Posted: the goods left stock at the original inventory receipt cost.');
  });

  it('PUR-RET-UI-006 an unposted return marks its amount and each line cost as an estimate at the receipt unit cost', async () => {
    const ctx = await create(list(row(1, 'Draft'), row(2, 'Posted')));
    expect(ctx.text('pur-return-estimate-1')).toBe('Estimate');
    expect(ctx.by('pur-return-estimate-1')!.getAttribute('title')).toContain('valued at the receipt unit cost');
    expect(ctx.by('pur-return-estimate-2')).toBeNull();
    expect(ctx.text('pur-return-amount-note')).toContain('"Estimate" means the return is not posted yet');
    await open(ctx, detailJson(1, 'Draft'));
    expect(ctx.text('pur-return-detail-amount')).toBe('1,234,567,890,123.1234Estimate');
    expect(ctx.text('pur-return-line-1')).toContain('10.5Receipt cost (estimate)');
    expect(ctx.text('pur-return-stock-hint')).toContain('Stock and the returnable quantity of the receipt lines are unchanged.');
  });

  it('PUR-RET-UI-006 four statuses have their own labels and stock explanations; a changed saved return blanks its stale amount', async () => {
    const ctx = await create(list(row(1, 'Draft'), row(2, 'PendingApproval'), row(3, 'Rejected'), row(4, 'Posted')));
    expect([1, 2, 3, 4].map(id => ctx.element.querySelector(`[data-testid="pur-return-row-${id}"] .erp-status-tag`)?.textContent?.trim()))
      .toEqual(['Draft', 'Pending approval', 'Rejected', 'Posted']);
    await open(ctx, detailJson(1, 'PendingApproval', true, 4));
    expect(ctx.text('pur-return-stock-hint')).toContain('Stock leaves the warehouse only after final approval.');
    // Saved version 4 differs from the listed version 3: status follows the saved return, the old amount is not shown as current.
    expect(ctx.element.querySelector('[data-testid="pur-return-row-1"] .erp-status-tag')?.textContent?.trim()).toBe('Pending approval');
    expect(ctx.by('pur-return-amount-stale-1')!.getAttribute('title')).toContain('Search again');
    expect(ctx.text('pur-return-detail-amount')).toBe('—');
    await open(ctx, detailJson(1, 'Rejected', true, 4));
    expect(ctx.text('pur-return-stock-hint')).toContain('reserved quantity was released and stock is unchanged');
  });

  it('PUR-RET-UI-002 the three empty states, a list 500 with trace ID and an empty saved return are distinct', async () => {
    const ctx = await create(list());
    expect(ctx.text('pur-return-table')).toContain('No purchase returns yet.');
    expect(ctx.by('pur-return-amount-note')).toBeNull();
    ctx.view.filter.status = 'Rejected'; ctx.view.search();
    ctx.http.expectOne(isList).flush(list()); ctx.fixture.detectChanges();
    expect(ctx.text('pur-return-table')).toContain('No purchase returns match these filters.');
    ctx.view.search();
    ctx.http.expectOne(isList).flush(JSON.stringify({ traceId: 'list-500' }), { status: 500, statusText: 'x' }); ctx.fixture.detectChanges();
    expect(ctx.text('pur-return-table')).toContain('Could not load purchase returns.');
    expect(ctx.text('pur-return-error')).toContain('list-500');
    ctx.view.filter.from = '2026-12-01'; ctx.view.filter.to = '2026-11-01'; ctx.view.search(); ctx.fixture.detectChanges();
    expect(ctx.text('pur-return-filter-error')).toBe('The end date must not be earlier than the start date.');
    ctx.http.expectNone(isList);
    ctx.view.filter.from = ''; ctx.view.filter.to = ''; ctx.view.filter.status = ''; ctx.view.search();
    ctx.http.expectOne(isList).flush(list(row(1, 'Draft'))); ctx.fixture.detectChanges();
    expect(ctx.by('pur-return-filter-error')).toBeNull();
    await open(ctx, detailJson(1, 'Draft', false));
    expect(ctx.text('pur-return-no-lines')).toBe('This return has no lines.');
  });

  it('PUR-RET-UI-003 export sends applied filters and sort without paging, saves only a checked file and reports its line count', async () => {
    const ctx = await create();
    expect(ctx.text('pur-return-export-hint')).toContain('applied filters and sort');
    Object.assign(ctx.view.filter, { keyword: ' PO-4 ', status: 'Posted', from: '2026-11-01', to: '2026-11-30', purchaseOrderId: 41 });
    ctx.view.sort = '-documentNo';
    ctx.view.search(); ctx.http.expectOne(isList).flush(list(row(1)));
    ctx.view.filter.keyword = 'typed-not-applied'; ctx.fixture.detectChanges();
    ctx.by('pur-return-export')!.click();
    const request = ctx.http.expectOne(isExport);
    expect(Object.fromEntries(request.request.params.keys().map(k => [k, request.request.params.get(k)]))).toEqual({
      keyword: 'PO-4', status: 'Posted', from: '2026-11-01', to: '2026-11-30', purchaseOrderId: '41', sort: '-documentNo' });
    request.flush(csv(2), { headers: { 'X-Export-Row-Count': '2' } });
    await settle(); ctx.fixture.detectChanges();
    expect(clicks).toHaveBeenCalledTimes(1);
    expect((clicks.mock.contexts[0] as HTMLAnchorElement).download).toBe('purchase-returns.csv');
    expect(ctx.text('pur-return-export-notice')).toBe('Exported 2 return lines to purchase-returns.csv.');
    expect(ctx.element.querySelector('.ant-alert-success')).not.toBeNull();
  });

  it('PUR-RET-UI-003 zero lines warn without a file; a row-count mismatch is refused', async () => {
    const ctx = await create();
    ctx.by('pur-return-export')!.click();
    ctx.http.expectOne(isExport).flush(csv(0), { headers: { 'X-Export-Row-Count': '0' } });
    await settle(); ctx.fixture.detectChanges();
    expect(ctx.text('pur-return-export-notice')).toBe('No return lines match the applied filters. No file was downloaded.');
    expect(ctx.element.querySelector('.ant-alert-warning')).not.toBeNull();
    ctx.by('pur-return-export')!.click();
    ctx.http.expectOne(isExport).flush(csv(1), { headers: { 'X-Export-Row-Count': '3' } });
    await settle(); ctx.fixture.detectChanges();
    expect(ctx.by('pur-return-export-notice')).toBeNull();
    expect(ctx.text('pur-return-export-error')).toContain('row count did not match');
    expect(clicks).not.toHaveBeenCalled();
  });

  it('PUR-RET-UI-004 print re-reads the saved detail and prints the fresh version; a failed read never prints; 404 reloads the list', async () => {
    const ctx = await create();
    await open(ctx);
    ctx.by('pur-return-print')!.click(); ctx.fixture.detectChanges();
    expect(ctx.text('pur-return-print')).toBe('Loading saved return…');
    ctx.http.expectOne(isDetail(1)).flush(detailJson().replace('"lotNo":"L-01"', '"lotNo":"L-FRESH"'));
    expect(printSpy).not.toHaveBeenCalled();
    ctx.http.expectOne('/api/v1/sys/print-header').flush({ companyName: 'Acme', address: '', postalCode: '', phone: '', fax: '',
      purchaseOrderFooter: 'PO terms', salesDeliveryFooter: 'Delivery terms', logo: null, stamp: null });
    await settle(); await settle(); ctx.fixture.detectChanges();
    expect(printSpy).toHaveBeenCalledTimes(1);
    expect(TestBed.inject(DocumentPrintService).sheet()?.footer).toBe('');
    expect(ctx.by('pur-return-print')!.hasAttribute('disabled')).toBe(false);
    expect(ctx.text('pur-return-detail')).toContain('L-FRESH');
    ctx.by('pur-return-print')!.click();
    ctx.http.expectOne(isDetail(1)).flush(JSON.stringify({ traceId: 'print-500' }), { status: 500, statusText: 'x' });
    await settle(); ctx.fixture.detectChanges();
    expect(printSpy).toHaveBeenCalledTimes(1);
    expect(ctx.text('pur-return-error')).toContain('print-500');
    ctx.by('pur-return-print')!.click();
    ctx.http.expectOne(isDetail(1)).flush(JSON.stringify({ errorCode: 'PUR.RETURN.NOT_FOUND' }), { status: 404, statusText: 'x' });
    await settle();
    ctx.http.expectOne(isList).flush(list(row(2))); ctx.fixture.detectChanges();
    expect(printSpy).toHaveBeenCalledTimes(1);
    expect(ctx.text('pur-return-error')).toContain('This purchase return was not found');
    expect(ctx.by('pur-return-detail')).toBeNull();
    expect(ctx.by('pur-return-row-1')).toBeNull();
  });

  it('PUR-RET-UI-005 without PUR.RETURN.EXPORT the export button and hint are not rendered; VIEW alone shows no lifecycle buttons', async () => {
    granted = ['PUR.RETURN.VIEW'];
    const ctx = await create();
    expect(ctx.by('pur-return-export')).toBeNull();
    expect(ctx.by('pur-return-export-hint')).toBeNull();
    await open(ctx, detailJson(1, 'Draft'));
    expect(ctx.element.querySelectorAll('[data-testid="pur-return-detail"] .detail-head button').length).toBe(2);
  });

  it('PUR-RET-UI-007 export failures are shown, busy and empty states explain the disabled button, and a new search cancels the export', async () => {
    const ctx = await create();
    const button = () => ctx.by('pur-return-export') as HTMLButtonElement;
    const fail = async (status: number, body: object) => {
      button().click();
      ctx.http.expectOne(isExport).flush(new Blob([JSON.stringify(body)], { type: 'application/problem+json' }), { status, statusText: 'x' });
      await settle(); ctx.fixture.detectChanges();
      expect(button().disabled).toBe(false);
      return ctx.text('pur-return-export-error');
    };
    expect(await fail(422, { errorCode: 'PUR.RETURN.EXPORT_LIMIT' })).toContain('exceeds 10,000 purchase return lines');
    expect(await fail(403, { errorCode: 'COMMON.PERMISSION.DENIED' })).toContain('permission to export purchase returns');
    expect(await fail(500, { traceId: 'trace-rt-500' })).toContain('trace-rt-500');
    button().click(); ctx.fixture.detectChanges();
    expect(button().disabled).toBe(true);
    expect(ctx.text('pur-return-export-hint')).toBe('Export in progress. Wait for it to finish.');
    const running = ctx.http.expectOne(isExport);
    ctx.view.filter.status = 'Draft'; ctx.view.search();
    expect(running.cancelled).toBe(true);
    ctx.http.expectOne(isList).flush(list()); ctx.fixture.detectChanges();
    expect(button().disabled).toBe(true);
    expect(ctx.text('pur-return-export-hint')).toBe('No returns match the applied filters, so there is nothing to export.');
    expect(clicks).not.toHaveBeenCalled();
  });

  it('PUR-RET-UI-009 switching company re-reads the list and clears the open detail', async () => {
    const ctx = await create();
    await open(ctx);
    expect(ctx.by('pur-return-detail')).not.toBeNull();
    company.set({ id: 2 }); TestBed.tick();
    ctx.http.expectOne(isList).flush(list(row(9))); ctx.fixture.detectChanges();
    expect(ctx.by('pur-return-detail')).toBeNull();
    expect(ctx.by('pur-return-row-1')).toBeNull();
    expect(ctx.text('pur-return-row-9')).toContain('PRT-9');
  });

  it('PUR-RET-UI-024 list and detail show supplier, item and warehouse as code · name; missing labels fall back to #ID', async () => {
    const named = row(1).replace('"supplierId":5,', '"supplierId":5,"supplierCode":"SUP-01","supplierName":"Acme Metals",');
    const ctx = await create(list(named, row(2, 'Draft')));
    expect(ctx.text('pur-return-row-1')).toContain('SUP-01 · Acme Metals');
    expect(ctx.text('pur-return-row-2')).toContain('#5');
    const detail = detailJson().replace('"supplierId":5,', '"supplierId":5,"supplierCode":"SUP-01","supplierName":"Acme Metals",')
      .replace('"materialId":77,"warehouseId":3,', '"materialId":77,"materialCode":"M-77","materialName":"Steel bar","warehouseId":3,"warehouseCode":"WH-A","warehouseName":"Main store",')
      .replace('"materialId":78,', '"materialId":78,"materialCode":"M-78","materialName":null,');
    await open(ctx, detail);
    expect(ctx.text('pur-return-detail-supplier')).toBe('SUP-01 · Acme Metals');
    expect(ctx.text('pur-return-line-1')).toContain('M-77 · Steel bar');
    expect(ctx.text('pur-return-line-1')).toContain('WH-A · Main store');
    expect(ctx.text('pur-return-line-2')).toContain('M-78');
    expect(ctx.text('pur-return-line-2')).toContain('#4');
    await open(ctx, detailJson());
    expect(ctx.text('pur-return-detail-supplier')).toBe('#5');
    expect(ctx.text('pur-return-line-3')).toContain('#79');
  });

  it('PUR-RET-UI-025 the purchase order filter is chosen in a select dialog (PUR.ORDER.VIEW) and can be cleared', async () => {
    granted = ['PUR.RETURN.VIEW', 'PUR.ORDER.VIEW'];
    const ctx = await create();
    expect(ctx.by('pur-return-order-hint')).toBeNull();
    expect(ctx.text('pur-return-order')).toBe('All purchase orders');
    const select = vi.spyOn(TestBed.inject(ErpDialogService), 'select').mockReturnValue(of([{ id: 41, documentNo: 'PO-41' } as never]));
    ctx.by('pur-return-order-choose')!.click();
    select.mock.calls[0][0].load({ page: 1, pageSize: 10, keyword: 'PO-4' }).subscribe();
    const lookup = ctx.http.expectOne(r => r.url === '/api/v1/pur/purchase-orders');
    expect(lookup.request.params.get('keyword')).toBe('PO-4');
    lookup.flush('{"items":[],"totalCount":0,"page":1,"pageSize":10}');
    ctx.fixture.detectChanges();
    expect(ctx.text('pur-return-order')).toBe('PO-41');
    ctx.by('pur-return-search')!.click();
    expect(ctx.http.expectOne(isList).request.params.get('purchaseOrderId')).toBe('41');
    ctx.fixture.detectChanges();
    ctx.by('pur-return-order-clear')!.click(); ctx.fixture.detectChanges();
    expect(ctx.text('pur-return-order')).toBe('All purchase orders');
    ctx.by('pur-return-search')!.click();
    expect(ctx.http.expectOne(isList).request.params.has('purchaseOrderId')).toBe(false);
  });

  it('PUR-RET-UI-025 without PUR.ORDER.VIEW the chooser is absent and explained; an order from the link shows its number from the rows', async () => {
    TestBed.inject(Router).navigateByUrl('/?purchaseOrderId=41');
    await settle();
    const ctx = await create(list(row(1)));
    expect(ctx.by('pur-return-order-choose')).toBeNull();
    expect(ctx.text('pur-return-order-hint')).toContain('permission to view purchase orders');
    expect(ctx.text('pur-return-order')).toBe('PO-1');
    expect(ctx.by('pur-return-order-clear')).not.toBeNull();
  });
});
