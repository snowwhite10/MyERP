import { HttpRequest, provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ANIMATION_MODULE_TYPE, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { By } from '@angular/platform-browser';
import { provideRouter } from '@angular/router';
import { provideNzIcons } from 'ng-zorro-antd/icon';
import { provideTestTranslations } from '../../../testing/i18n-fixtures';
import { PermissionService } from '../../core/auth/permission.service';
import { CompanyContextService } from '../../core/company/company-context.service';
import { APP_ICONS } from '../../core/icons';
import { PurchasePaymentEditor } from './purchase-payment-editor';
import { PurchasePaymentPage } from './purchase-payment-page';

const API = '/api/v1/ap/purchase-payments';
const MAP = '/api/v1/gl/purchase-payment-account-map';
const SUPPLIERS = '/api/v1/md/suppliers';
const FUNDS = '/api/v1/md/fund-accounts';
const row = (status = 'Draft', over: object = {}) => ({ id: 7, documentNo: 'PP2026120007', supplierId: 3, supplierCode: 'SUP1',
  supplierName: 'Acme Parts', businessDate: '2026-12-10', currency: 'TWD', amount: 'EXACT_AMOUNT', unappliedAmount: null,
  bankAccountId: 9, bankAccountCode: 'BANK', bankAccountName: 'Main bank', bankReference: 'WD-7', status, version: 1, journalId: null, ...over });
const list = (rows: object[] = [row()]) => JSON.stringify({ items: rows, totalCount: rows.length, page: 1, pageSize: 20 })
  .replace('"EXACT_AMOUNT"', '999999999999999.9999');
const detail = (status = 'Draft', version = 1, over: object = {}) => ({ ...row(status, over), amount: '1200.5000', version, remark: null });
const account = (code: string, name: string | null = 'x') => ({ code, name, isActive: true, isPostable: true });
const configuredMap = { configured: true, version: 1, unappliedPaymentAccount: account('1191'), payableAccount: account('2101'),
  purchaseInvoicePayableAccountCode: '2101', warnings: [] };
const isList = (r: HttpRequest<unknown>) => r.url === API && r.method === 'GET';

describe('FI-PP-UI purchase payment list and editor (6.7–6.9)', () => {
  let granted: Set<string>;
  const company = signal<{ id: number } | null>({ id: 1 });
  beforeEach(() => {
    granted = new Set(['AP.PAYMENT.VIEW', 'GL.PAYMENT_MAP.VIEW']);
    company.set({ id: 1 });
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter([]),
      ...provideTestTranslations('en'), provideNzIcons(APP_ICONS), { provide: ANIMATION_MODULE_TYPE, useValue: 'NoopAnimations' },
      { provide: CompanyContextService, useValue: { current: company } },
      { provide: PermissionService, useValue: { has: (code: string) => granted.has(code) } }] });
  });
  afterEach(() => TestBed.inject(HttpTestingController).verify());
  function create(body = list(), map: object = configuredMap) {
    const fixture = TestBed.createComponent(PurchasePaymentPage);
    TestBed.tick();
    const http = TestBed.inject(HttpTestingController);
    http.expectOne(isList).flush(body);
    if (granted.has('GL.PAYMENT_MAP.VIEW')) http.expectOne(MAP).flush(map);
    fixture.detectChanges();
    const element = fixture.nativeElement as HTMLElement;
    const by = (id: string) => element.querySelector<HTMLElement>(`[data-testid="${id}"]`);
    const refresh = (body2 = list()) => { http.expectOne(isList).flush(body2);
      if (granted.has('GL.PAYMENT_MAP.VIEW')) http.expectOne(MAP).flush(configuredMap); fixture.detectChanges(); };
    const openEditor = (id: number | null, saved: object | null = null) => {
      if (id === null) fixture.componentInstance.openCreate(); else fixture.componentInstance.openDetail(id);
      fixture.detectChanges();
      http.expectOne(r => r.url === SUPPLIERS).flush({ items: [
        { id: 3, code: 'SUP1', name: 'Acme Parts', categoryId: null, isActive: true, version: 1, reviewStatus: 'Approved' },
        { id: 4, code: 'SUP2', name: 'Pending Co', categoryId: null, isActive: true, version: 1, reviewStatus: 'Pending' }], totalCount: 2 });
      http.expectOne(r => r.url === FUNDS).flush({ items: [{ id: 9, code: 'BANK', name: 'Main bank', isActive: true }], totalCount: 1 });
      if (saved) http.expectOne(`${API}/${id}`).flush(saved);
      fixture.detectChanges();
      return fixture.debugElement.query(By.directive(PurchasePaymentEditor)).componentInstance as PurchasePaymentEditor;
    };
    return { fixture, http, element, by, view: fixture.componentInstance, refresh, openEditor };
  }

  it('FI-PP-UI-005 shows supplier, exact amount, "Not posted" before posting and the committed unapplied amount after', () => {
    const { element, by } = create(list([row(), row('Posted', { id: 8, documentNo: 'PP2026120008', unappliedAmount: 0.0001, journalId: 55 })])
      );
    expect(element.textContent).toContain('Accounts payable is reduced only when a payment write-off is approved');
    expect(element.textContent).toContain('SUP1 · Acme Parts');
    expect(element.textContent).toContain('999,999,999,999,999.9999 TWD');
    expect(by('fi-pp-unapplied-7')?.textContent).toContain('Not posted');
    expect(by('fi-pp-unapplied-8')?.textContent).toContain('0.0001 TWD');
    expect(by('fi-pp-row-8')?.textContent).toContain('#55');
    expect(by('fi-pp-map-warning')).toBeNull();
    expect(by('fi-pp-create')).toBeNull();
    expect(by('fi-pp-scroll-hint')?.textContent).toContain('Scroll the table sideways');
  });

  it('FI-PP-UI-006 distinguishes empty, filtered empty (incl. unapplied only) and a reversed range without a request', () => {
    const { fixture, http, element, view, by, refresh } = create(list([]));
    expect(element.textContent).toContain('No purchase payments yet.');
    expect(by('fi-pp-scroll-hint')).toBeNull();
    view.unappliedOnly = true; view.search();
    http.expectOne(r => isList(r) && r.params.get('unappliedOnly') === 'true').flush(list([]));
    http.expectOne(MAP).flush(configuredMap); fixture.detectChanges();
    expect(element.textContent).toContain('No purchase payments match these filters.');
    expect(by('fi-pp-scroll-hint')).toBeNull();
    view.from = '2026-12-31'; view.to = '2026-12-01'; view.search(); fixture.detectChanges();
    expect(by('fi-pp-range-error')?.textContent).toContain('End date');
    http.expectNone(isList);
    view.from = ''; view.to = ''; view.reset(); refresh(list([]));
    expect(view.unappliedOnly).toBe(false);
  });

  it('FI-PP-UI-007 a 500 shows the trace ID with retry; retry reads again', () => {
    const { fixture, http, element, by, view } = create();
    view.load();
    http.expectOne(isList).flush({ errorCode: 'UNKNOWN', traceId: 'trace-77' }, { status: 500, statusText: 'Server Error' });
    http.expectOne(MAP).flush(configuredMap); fixture.detectChanges();
    expect(element.textContent).toContain('trace-77');
    expect(element.textContent).toContain('Payments could not be loaded');
    expect(by('fi-pp-scroll-hint')).toBeNull();
    by('fi-pp-retry')!.click();
    http.expectOne(isList).flush(list()); http.expectOne(MAP).flush(configuredMap); fixture.detectChanges();
    expect(by('fi-pp-row-7')).not.toBeNull();
  });

  it('FI-PP-UI-008 warns when payment accounts are missing, unusable or unreadable; no map request without permission', () => {
    const missing = create(list(), { configured: false, version: 0, unappliedPaymentAccount: null, payableAccount: null, warnings: [] });
    expect(missing.by('fi-pp-map-warning')?.getAttribute('data-state')).toBe('missing');
    expect(missing.by('fi-pp-map-warning')?.textContent).toContain('approval cannot post them');
    expect(missing.by('fi-pp-map-link')?.getAttribute('href')).toBe('/gl/purchase-payment-account-map');
    missing.view.load();
    missing.http.expectOne(isList).flush(list());
    missing.http.expectOne(MAP).flush({ ...configuredMap, payableAccount: account('2101', null) }); missing.fixture.detectChanges();
    expect(missing.by('fi-pp-map-warning')?.getAttribute('data-state')).toBe('unusable');
    missing.view.load();
    missing.http.expectOne(isList).flush(list());
    missing.http.expectOne(MAP).flush('x', { status: 500, statusText: 'Server Error' }); missing.fixture.detectChanges();
    expect(missing.by('fi-pp-map-warning')?.getAttribute('data-state')).toBe('unavailable');
  });

  it('FI-PP-UI-008b without GL.PAYMENT_MAP.VIEW the page neither reads nor guesses the map', () => {
    granted.delete('GL.PAYMENT_MAP.VIEW');
    const { by } = create();
    expect(by('fi-pp-map-warning')).toBeNull();
    expect(by('fi-pp-map-link')).toBeNull();
  });

  it('FI-PP-UI-009 create: client errors send nothing; only approved suppliers are offered; save sends decimal text and refreshes', () => {
    granted.add('AP.PAYMENT.CREATE');
    const { fixture, http, element, by, openEditor, refresh } = create();
    const editor = openEditor(null);
    const options = Array.from(element.querySelectorAll<HTMLOptionElement>('[data-testid="fi-pp-supplier"] option')).map(o => o.textContent?.trim());
    expect(options).toContain('SUP1 · Acme Parts');
    expect(options).not.toContain('SUP2 · Pending Co');
    by('fi-pp-save')!.click(); fixture.detectChanges();
    expect(element.textContent).toContain('Choose an approved supplier.');
    expect(element.textContent).toContain('Enter a positive amount');
    http.expectNone(r => r.method === 'POST');
    editor.draft = { supplierId: 3, bankAccountId: 9, bankReference: ' WD-9 ', businessDate: '2026-12-10', amount: '1200.5000', remark: ' ' };
    editor.save();
    const post = http.expectOne(r => r.url === API && r.method === 'POST');
    expect(post.request.body).toEqual({ supplierId: 3, bankAccountId: 9, bankReference: 'WD-9', businessDate: '2026-12-10',
      amount: '1200.5000', remark: null });
    post.flush({ id: 7 });
    refresh();
    http.expectOne(`${API}/7`).flush(detail()); fixture.detectChanges();
    expect(by('fi-pp-notice')?.textContent).toContain('Payment saved');
    expect(by('fi-pp-saved-amount')?.textContent).toContain('1,200.5 TWD');
    expect(by('fi-pp-saved-status')?.textContent).toContain('Draft');
  });

  it('FI-PP-UI-010 Pending submit says nothing is posted; withdraw returns to Draft and the next submit holds the new version', () => {
    granted.add('AP.PAYMENT.SUBMIT');
    const { fixture, http, by, openEditor, refresh } = create();
    openEditor(7, detail());
    by('fi-pp-submit')!.click();
    http.expectOne(`${API}/7/submit`).flush({ id: 7, documentNo: 'PP2026120007', status: 'Pending', version: 2 });
    refresh(); http.expectOne(`${API}/7`).flush(detail('Pending', 2)); fixture.detectChanges();
    expect(by('fi-pp-notice')?.textContent).toContain('waiting for approval. Nothing has been posted yet.');
    expect(by('fi-pp-submit')).toBeNull();
    by('fi-pp-withdraw')!.click();
    http.expectOne(`${API}/7/withdraw`).flush({ id: 7, documentNo: 'PP2026120007', status: 'Draft', version: 3 });
    refresh(); http.expectOne(`${API}/7`).flush(detail('Draft', 3)); fixture.detectChanges();
    expect(by('fi-pp-notice')?.textContent).toContain('withdrawn and is a draft again');
    by('fi-pp-submit')!.click();
    const again = http.expectOne(`${API}/7/submit`);
    expect(again.request.body).toEqual({ version: 3 });
    again.flush({ errorCode: 'FI.PURCHASE_PAYMENT.INVALID_STATUS' }, { status: 422, statusText: 'x' });
    refresh(); fixture.detectChanges();
    expect(by('fi-pp-write-error')?.textContent).toContain('status changed');
  });

  it('FI-PP-UI-011 zero-step Posted result says unapplied payment and AP unchanged; posting rejection names the reason', () => {
    granted.add('AP.PAYMENT.SUBMIT');
    const { fixture, http, by, openEditor, refresh } = create();
    openEditor(7, detail());
    by('fi-pp-submit')!.click();
    http.expectOne(`${API}/7/submit`).flush({ errorCode: 'FI.PURCHASE_PAYMENT_POSTING.MAPPING_MISSING', traceId: 't-1' },
      { status: 422, statusText: 'Unprocessable' });
    fixture.detectChanges();
    expect(by('fi-pp-write-error')?.textContent).toContain('Payment accounts are not set up. Nothing was posted');
    expect(by('fi-pp-notice')).toBeNull();
    by('fi-pp-submit')!.click();
    http.expectOne(`${API}/7/submit`).flush({ id: 7, documentNo: 'PP2026120007', status: 'Posted', version: 3 });
    refresh(); http.expectOne(`${API}/7`).flush(detail('Posted', 3)); fixture.detectChanges();
    const text = by('fi-pp-notice')?.textContent ?? '';
    expect(text).toContain('posted as an unapplied payment');
    expect(text).toContain('Accounts payable is unchanged');
    expect(by('fi-pp-edit')).toBeNull();
    expect(by('fi-pp-withdraw')).toBeNull();
  });

  it('FI-PP-UI-015 detail shows "Not posted" and no journal before posting; once Posted, the committed unapplied amount and journal', () => {
    granted.add('AP.PAYMENT.SUBMIT');
    const { fixture, http, by, openEditor, refresh } = create();
    openEditor(7, detail());
    expect(by('fi-pp-saved-unapplied')?.textContent).toContain('Not posted');
    expect(by('fi-pp-saved-journal')?.textContent?.trim()).toBe('—');
    by('fi-pp-submit')!.click();
    http.expectOne(`${API}/7/submit`).flush({ id: 7, documentNo: 'PP2026120007', status: 'Posted', version: 3 });
    refresh();
    http.expectOne(`${API}/7`).flush(JSON.stringify(detail('Posted', 3, { unappliedAmount: 'EXACT', journalId: 55 }))
      .replace('"EXACT"', '300.0001'));
    fixture.detectChanges();
    expect(by('fi-pp-saved-unapplied')?.textContent).toContain('300.0001 TWD');
    expect(by('fi-pp-saved-unapplied')?.textContent).not.toContain('Not posted');
    expect(by('fi-pp-saved-journal')?.textContent).toContain('#55');
  });

  it('FI-PP-UI-012 409 on update keeps input, names the conflict and offers reload; duplicate reference marks the field', () => {
    granted.add('AP.PAYMENT.EDIT');
    const { fixture, http, by, openEditor } = create();
    const editor = openEditor(7, detail());
    by('fi-pp-edit')!.click(); fixture.detectChanges();
    editor.draft.bankReference = 'WD-DUP'; editor.save();
    http.expectOne(r => r.url === `${API}/7` && r.method === 'PUT')
      .flush({ errorCode: 'FI.PURCHASE_PAYMENT.BANK_REFERENCE_DUPLICATE' }, { status: 409, statusText: 'Conflict' });
    fixture.detectChanges();
    expect(by('fi-pp-reference-error')?.textContent).toContain('already used');
    expect(editor.draft.bankReference).toBe('WD-DUP');
    editor.save();
    http.expectOne(r => r.url === `${API}/7` && r.method === 'PUT')
      .flush({ errorCode: 'COMMON.CONCURRENCY.CONFLICT' }, { status: 409, statusText: 'Conflict' });
    fixture.detectChanges();
    expect(by('fi-pp-write-error')?.textContent).toContain('Another user changed this payment');
    expect(by('fi-pp-reload')).not.toBeNull();
    expect(editor.dirty()).toBe(true);
    expect(fixture.componentInstance.hasUnsavedChanges()).toBe(true);
  });

  it('FI-PP-UI-013 400 field errors focus the named field; a supplier 422 is named', () => {
    granted.add('AP.PAYMENT.CREATE');
    const { fixture, http, by, openEditor } = create();
    const editor = openEditor(null);
    editor.draft = { supplierId: 3, bankAccountId: 9, bankReference: 'WD-9', businessDate: '2026-12-10', amount: '1', remark: '' };
    editor.save();
    http.expectOne(r => r.method === 'POST').flush({ errors: { amount: ['bad'] } }, { status: 400, statusText: 'Bad Request' });
    fixture.detectChanges();
    expect(by('fi-pp-amount')?.getAttribute('aria-invalid')).toBe('true');
    editor.save();
    http.expectOne(r => r.method === 'POST').flush({ errorCode: 'MD.SUPPLIER.NOT_APPROVED' }, { status: 422, statusText: 'x' });
    fixture.detectChanges();
    expect(by('fi-pp-write-error')?.textContent).toContain('supplier is not approved');
  });

  it('FI-PP-UI-014 delete confirms by number and the refreshed list no longer has it; Pending hides edit and delete', () => {
    granted.add('AP.PAYMENT.DELETE'); granted.add('AP.PAYMENT.EDIT');
    const { fixture, http, by, openEditor, refresh } = create();
    openEditor(7, detail());
    vi.spyOn(window, 'confirm').mockReturnValue(true);
    by('fi-pp-delete')!.click();
    const del = http.expectOne(r => r.method === 'DELETE');
    expect(del.request.params.get('version')).toBe('1');
    del.flush(null, { status: 204, statusText: 'No Content' });
    refresh(list([]));
    expect(by('fi-pp-editor')).toBeNull();
    expect(by('fi-pp-deleted')?.textContent).toContain('Draft payment PP2026120007 was deleted');
    expect(by('fi-pp-row-7')).toBeNull();
    openEditor(7, detail('Pending'));
    expect(by('fi-pp-edit')).toBeNull();
    expect(by('fi-pp-delete')).toBeNull();
    expect(by('fi-pp-editor')?.textContent).toContain('cannot be edited or deleted');
  });
});
