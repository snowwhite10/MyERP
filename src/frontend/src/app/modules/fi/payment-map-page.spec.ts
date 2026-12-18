import { HttpErrorResponse, HttpRequest, provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ANIMATION_MODULE_TYPE, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideNzIcons } from 'ng-zorro-antd/icon';
import { provideTestTranslations } from '../../../testing/i18n-fixtures';
import { PermissionService } from '../../core/auth/permission.service';
import { CompanyContextService } from '../../core/company/company-context.service';
import { APP_ICONS } from '../../core/icons';
import { PaymentMapPage } from './payment-map-page';
import { paymentAccountUnusable, paymentMapAccountErrors, PaymentMapService, payableDiffersFromPurchaseMap } from './payment-map.service';

const API = '/api/v1/gl/purchase-payment-account-map';
const DIFFERS = 'FI.PAYMENT_MAP.PAYABLE_DIFFERS_FROM_PURCHASE_MAP';
const account = (code: string, name: string | null, isActive = true, isPostable = true) => ({ code, name, isActive, isPostable });
const unconfigured = { configured: false, version: 0, unappliedPaymentAccount: null, payableAccount: null,
  purchaseInvoicePayableAccountCode: '1131', warnings: [], createdAt: null, createdBy: null, updatedAt: null, updatedBy: null };
const saved = (version = 2, over: object = {}) => ({ configured: true, version,
  unappliedPaymentAccount: account('2181', 'Unapplied cash'), payableAccount: account('1131', 'Accounts payable'),
  purchaseInvoicePayableAccountCode: '1131', warnings: [], createdAt: '2026-11-10T09:15:00', createdBy: 1,
  updatedAt: '2026-11-13T18:05:44', updatedBy: 2, ...over });

describe('FI-PAY-MAP-UI purchase payment account map page (6.34)', () => {
  let granted: Set<string>;
  const company = signal<{ id: number } | null>({ id: 1 });
  const configure = () => TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting(),
    ...provideTestTranslations('en'), provideNzIcons(APP_ICONS),
    { provide: ANIMATION_MODULE_TYPE, useValue: 'NoopAnimations' },
    { provide: CompanyContextService, useValue: { current: company } },
    { provide: PermissionService, useValue: { has: (code: string) => granted.has(code),
      hasAny: (codes: string[]) => codes.some(code => granted.has(code)) } }] });
  beforeEach(() => {
    granted = new Set(['GL.PAYMENT_MAP.VIEW', 'GL.PAYMENT_MAP.EDIT']);
    company.set({ id: 1 });
    configure();
  });
  afterEach(() => TestBed.inject(HttpTestingController).verify());

  const isGet = (r: HttpRequest<unknown>) => r.url === API && r.method === 'GET';
  const isPut = (r: HttpRequest<unknown>) => r.url === API && r.method === 'PUT';

  function create(body: object = saved()) {
    const fixture = TestBed.createComponent(PaymentMapPage);
    TestBed.tick();
    const http = TestBed.inject(HttpTestingController);
    http.expectOne(isGet).flush(body);
    fixture.detectChanges();
    const element = fixture.nativeElement as HTMLElement;
    const by = (id: string) => element.querySelector<HTMLElement>(`[data-testid="${id}"]`);
    const text = (id: string) => by(id)?.textContent?.trim() ?? null;
    const input = (field: string) => by(`fi-payment-map-input-${field}`) as HTMLInputElement;
    const type = (field: string, value: string) => {
      const target = input(field);
      target.value = value; target.dispatchEvent(new Event('input')); target.dispatchEvent(new Event('blur'));
      fixture.detectChanges();
    };
    const submit = () => { by('fi-payment-map-save')!.click(); fixture.detectChanges(); };
    return { view: fixture.componentInstance, http, element, by, text, input, type, submit, fixture };
  }

  it('FI-PAY-MAP-UI-001 shows the saved accounts with MD names, version and last change; the form holds the saved codes', () => {
    const { text, by, input } = create();
    expect(text('fi-payment-map-code-unappliedPaymentAccountCode')).toBe('2181');
    expect(text('fi-payment-map-name-unappliedPaymentAccountCode')).toBe('Unapplied cash');
    expect(text('fi-payment-map-code-payableAccountCode')).toBe('1131');
    expect(text('fi-payment-map-version')).toContain('Version 2');
    expect(text('fi-payment-map-version')).toContain('2026-11-13 18:05');
    expect(by('fi-payment-map-unusable')).toBeNull();
    expect(by('fi-payment-map-unconfigured')).toBeNull();
    expect(by('fi-payment-map-payable-differs')).toBeNull();
    expect(input('payableAccountCode').value).toBe('1131');
    expect(text('fi-payment-map-form')).toContain('Change accounts');
    expect((by('fi-payment-map-undo') as HTMLButtonElement).disabled).toBe(true);
    expect(by('fi-payment-map-undo')!.getAttribute('title')).toBe('Nothing to undo');
  });

  it('FI-PAY-MAP-UI-002 an unconfigured company says payments cannot be posted; editor sees an empty create form', () => {
    const { text, by, input } = create(unconfigured);
    expect(text('fi-payment-map-unconfigured')).toContain('cannot be posted');
    expect(text('fi-payment-map-unconfigured')).toContain('Enter the two accounts');
    expect(by('fi-payment-map-saved')).toBeNull();
    expect(by('fi-payment-map-payable-differs')).toBeNull();
    expect(text('fi-payment-map-form')).toContain('Set up accounts');
    expect(input('unappliedPaymentAccountCode').value).toBe('');
  });

  it('FI-PAY-MAP-UI-003 a view-only role sees the map but no form, and an unconfigured map asks to contact finance', () => {
    granted = new Set(['GL.PAYMENT_MAP.VIEW']);
    const first = create();
    expect(first.by('fi-payment-map-form')).toBeNull();
    expect(first.element.querySelectorAll('input')).toHaveLength(0);
    TestBed.resetTestingModule();
    configure();
    const second = create(unconfigured);
    expect(second.text('fi-payment-map-unconfigured')).toContain('Ask a finance user');
    expect(second.by('fi-payment-map-form')).toBeNull();
  });

  it('FI-PAY-MAP-UI-004 saved accounts that MD no longer allows are flagged per field with a posting warning', () => {
    const { text, by } = create(saved(3, { unappliedPaymentAccount: account('2181', null, false, false),
      payableAccount: account('1131', 'Accounts payable', false, false) }));
    expect(text('fi-payment-map-unusable')).toContain('will fail');
    expect(text('fi-payment-map-missing-unappliedPaymentAccountCode')).toBe('Not found in master data');
    expect(by('fi-payment-map-inactive-unappliedPaymentAccountCode')).toBeNull();
    expect(text('fi-payment-map-inactive-payableAccountCode')).toBe('Inactive');
    const notPostable = create(saved(3, { payableAccount: account('1130', 'Payables', true, false) }));
    expect(notPostable.text('fi-payment-map-not-postable-payableAccountCode')).toContain('child accounts');
  });

  it('FI-PAY-MAP-UI-005 create sends version 0 with trimmed codes and shows a green notice only for a real change', () => {
    const { http, type, submit, text, by, fixture } = create(unconfigured);
    type('unappliedPaymentAccountCode', ' 2181 '); type('payableAccountCode', '1131');
    expect((by('fi-payment-map-undo') as HTMLButtonElement).disabled).toBe(false);
    submit();
    const put = http.expectOne(isPut);
    expect(put.request.body).toEqual({ version: 0, unappliedPaymentAccountCode: '2181', payableAccountCode: '1131' });
    put.flush({ map: saved(1), changed: true });
    fixture.detectChanges();
    expect(by('fi-payment-map-notice')!.getAttribute('data-type')).toBe('success');
    expect(text('fi-payment-map-notice')).toContain('version 1');
    expect(text('fi-payment-map-notice')).toContain('Purchase payments can now be posted');
    expect(text('fi-payment-map-version')).toContain('Version 1');
    expect((by('fi-payment-map-undo') as HTMLButtonElement).disabled).toBe(true);
  });

  it('FI-PAY-MAP-UI-006 update sends the saved version; changed=false is a warning that keeps the version', () => {
    const { http, type, submit, text, by, fixture } = create();
    type('unappliedPaymentAccountCode', '2182'); submit();
    const changed = http.expectOne(isPut);
    expect(changed.request.body).toMatchObject({ version: 2, unappliedPaymentAccountCode: '2182' });
    changed.flush({ map: saved(3, { unappliedPaymentAccount: account('2182', 'Customer deposits') }), changed: true });
    fixture.detectChanges();
    expect(text('fi-payment-map-notice')).toContain('Accounts changed (version 3)');
    submit();
    const same = http.expectOne(isPut);
    expect(same.request.body).toMatchObject({ version: 3 });
    same.flush({ map: saved(3, { unappliedPaymentAccount: account('2182', 'Customer deposits') }), changed: false });
    fixture.detectChanges();
    expect(by('fi-payment-map-notice')!.getAttribute('data-type')).toBe('warning');
    expect(text('fi-payment-map-notice')).toContain('Nothing changed');
    expect(text('fi-payment-map-name-unappliedPaymentAccountCode')).toBe('Customer deposits');
  });

  it('FI-PAY-MAP-UI-007 blank, over-long and identical codes are refused on screen without a request', () => {
    const { http, type, submit, text, by, element } = create(unconfigured);
    type('unappliedPaymentAccountCode', '   '); type('payableAccountCode', 'X'.repeat(31));
    submit();
    http.expectNone(isPut);
    expect(text('fi-payment-map-field-error-unappliedPaymentAccountCode')).toBe('Enter an account code.');
    expect(text('fi-payment-map-field-error-payableAccountCode')).toBe('An account code has at most 30 characters.');
    // Same code after trimming and ignoring case (BR-FI-154) is named on the AR field.
    type('unappliedPaymentAccountCode', '2181a'); type('payableAccountCode', ' 2181A ');
    submit();
    http.expectNone(isPut);
    expect(by('fi-payment-map-field-error-unappliedPaymentAccountCode')).toBeNull();
    expect(text('fi-payment-map-field-error-payableAccountCode')).toBe('The payable control account must differ from the unapplied payment account.');
    expect(element.querySelector('#fi-payment-map-input-payableAccountCode')!.getAttribute('aria-invalid')).toBe('true');
  });

  it('FI-PAY-MAP-UI-008 a 422 names the reason under each refused field (incl. same account) and clears it when the field is edited', () => {
    const { http, type, submit, text, by } = create();
    type('unappliedPaymentAccountCode', '9999'); type('payableAccountCode', '1130');
    submit();
    http.expectOne(isPut).flush({ status: 422, errorCode: 'FI.PAYMENT_MAP.ACCOUNT_INVALID', accountErrors: {
      unappliedPaymentAccountCode: 'MD.ACCOUNT.NOT_FOUND', payableAccountCode: 'MD.ACCOUNT.NOT_POSTABLE' } },
      { status: 422, statusText: 'Unprocessable' });
    TestBed.tick();
    expect(text('fi-payment-map-save-error')).toContain('Nothing was saved');
    expect(text('fi-payment-map-field-error-unappliedPaymentAccountCode')).toContain('No account with this code');
    expect(text('fi-payment-map-field-error-payableAccountCode')).toContain('lowest-level');
    expect(text('fi-payment-map-code-unappliedPaymentAccountCode')).toBe('2181');
    type('unappliedPaymentAccountCode', '2181');
    expect(by('fi-payment-map-field-error-unappliedPaymentAccountCode')).toBeNull();
    expect(by('fi-payment-map-field-error-payableAccountCode')).not.toBeNull();
    // The server's same-account reason (e.g. codes equal ignoring case the client did not catch) uses the shared error text.
    type('payableAccountCode', '1132'); submit();
    http.expectOne(isPut).flush({ status: 422, errorCode: 'FI.PAYMENT_MAP.ACCOUNT_INVALID', accountErrors: {
      payableAccountCode: 'FI.PAYMENT_MAP.SAME_ACCOUNT' } }, { status: 422, statusText: 'Unprocessable' });
    TestBed.tick();
    expect(text('fi-payment-map-field-error-payableAccountCode')).toBe('The payable control account must differ from the unapplied payment account.');
  });

  it('FI-PAY-MAP-UI-009 a 409 re-reads the latest map, replaces the input and keeps the conflict message', () => {
    const { http, type, submit, text, input, fixture } = create();
    type('unappliedPaymentAccountCode', '2182'); submit();
    http.expectOne(isPut).flush({ status: 409, errorCode: 'FI.PAYMENT_MAP.VERSION_CONFLICT' }, { status: 409, statusText: 'Conflict' });
    http.expectOne(isGet).flush(saved(5, { payableAccount: account('1132', 'Notes payable') }));
    fixture.detectChanges();
    expect(text('fi-payment-map-save-error')).toContain('Another user changed these accounts first');
    expect(text('fi-payment-map-version')).toContain('Version 5');
    expect(input('unappliedPaymentAccountCode').value).toBe('2181');
    expect(input('payableAccountCode').value).toBe('1132');
    submit();
    expect(http.expectOne(isPut).request.body).toMatchObject({ version: 5 });
  });

  it('FI-PAY-MAP-UI-010 400 lists field details, 500 shows the trace ID, 403 is named; nothing changes on screen', () => {
    const { http, type, submit, text, by, input, fixture } = create();
    type('unappliedPaymentAccountCode', '2182');
    submit();
    http.expectOne(isPut).flush({ status: 400, errorCode: 'COMMON.REQUEST.VALIDATION_FAILED',
      errors: { version: ['Version must be 0 (not configured) or the saved version.'] } }, { status: 400, statusText: 'Bad' });
    fixture.detectChanges();
    expect(text('fi-payment-map-save-error')).toContain('version: Version must be 0');
    submit();
    http.expectOne(isPut).flush({ status: 500, traceId: 'trace-77' }, { status: 500, statusText: 'Server' });
    fixture.detectChanges();
    expect(text('fi-payment-map-save-error')).toContain('trace-77');
    submit();
    http.expectOne(isPut).flush({ status: 403, errorCode: 'COMMON.PERMISSION.DENIED' }, { status: 403, statusText: 'Forbidden' });
    fixture.detectChanges();
    expect(by('fi-payment-map-save-error')).not.toBeNull();
    expect(text('fi-payment-map-save-error')).not.toContain('COMMON.');
    expect(text('fi-payment-map-code-unappliedPaymentAccountCode')).toBe('2181');
    expect(input('unappliedPaymentAccountCode').value).toBe('2182');
  });

  it('FI-PAY-MAP-UI-011 a failed read shows the error with retry; network and 500 are distinguished', () => {
    const fixture = TestBed.createComponent(PaymentMapPage);
    TestBed.tick();
    const http = TestBed.inject(HttpTestingController);
    http.expectOne(isGet).flush({ status: 500, traceId: 'trace-9' }, { status: 500, statusText: 'Server' });
    fixture.detectChanges();
    const element = fixture.nativeElement as HTMLElement;
    expect(element.querySelector('[data-testid="fi-payment-map-error"]')!.textContent).toContain('trace-9');
    expect(element.querySelector('[data-testid="fi-payment-map-form"]')).toBeNull();
    (element.querySelector('[data-testid="fi-payment-map-retry"]') as HTMLButtonElement).click();
    http.expectOne(isGet).error(new ProgressEvent('error'), { status: 0 });
    fixture.detectChanges();
    expect(element.querySelector('[data-testid="fi-payment-map-error"]')!.textContent).not.toContain('trace-9');
    (element.querySelector('[data-testid="fi-payment-map-retry"]') as HTMLButtonElement).click();
    http.expectOne(isGet).flush(saved());
    fixture.detectChanges();
    expect(element.querySelector('[data-testid="fi-payment-map-error"]')).toBeNull();
  });

  it('FI-PAY-MAP-UI-012 a company switch drops input and feedback and reads the new company map; a late save result is ignored', () => {
    const { http, type, submit, text, by, fixture, view } = create();
    type('unappliedPaymentAccountCode', '2182');
    expect(view.hasUnsavedChanges()).toBe(true);
    submit();
    const pending = http.expectOne(isPut);
    company.set({ id: 2 });
    TestBed.tick();
    http.expectOne(isGet).flush(unconfigured);
    pending.flush({ map: saved(3), changed: true });
    fixture.detectChanges();
    expect(by('fi-payment-map-notice')).toBeNull();
    expect(text('fi-payment-map-unconfigured')).toContain('cannot be posted');
    expect(view.hasUnsavedChanges()).toBe(false);
  });

  it('FI-PAY-MAP-UI-013 undo restores the saved codes and clears field errors', () => {
    const { type, by, view } = create();
    type('unappliedPaymentAccountCode', '');
    expect(by('fi-payment-map-field-error-unappliedPaymentAccountCode')).not.toBeNull();
    by('fi-payment-map-undo')!.click();
    TestBed.tick();
    expect(view.form.getRawValue().unappliedPaymentAccountCode).toBe('2181');
    expect(view.hasUnsavedChanges()).toBe(false);
  });

  it('FI-PAY-MAP-UI-014 helpers: account errors keep only known fields and reasons; unusable and differs detection', () => {
    const error = (body: object, status = 422) => new HttpErrorResponse({ status, error: body });
    expect(paymentMapAccountErrors(error({ errorCode: 'FI.PAYMENT_MAP.ACCOUNT_INVALID',
      accountErrors: { unappliedPaymentAccountCode: 'X', payableAccountCode: 'FI.PAYMENT_MAP.SAME_ACCOUNT', receivableAccountCode: 'MD.ACCOUNT.NOT_FOUND' } })))
      .toEqual({ unappliedPaymentAccountCode: 'other', payableAccountCode: 'FI.PAYMENT_MAP.SAME_ACCOUNT' });
    expect(paymentMapAccountErrors(error({ errorCode: 'FI.COLLECTION_MAP.ACCOUNT_INVALID', accountErrors: { payableAccountCode: 'MD.ACCOUNT.INACTIVE' } }))).toEqual({});
    expect(paymentMapAccountErrors(error({ errorCode: 'FI.PAYMENT_MAP.ACCOUNT_INVALID' }, 400))).toEqual({});
    expect(paymentMapAccountErrors(new Error('x'))).toEqual({});
    expect(paymentAccountUnusable(null)).toBe(false);
    expect(paymentAccountUnusable(account('1', null))).toBe(true);
    expect(payableDiffersFromPurchaseMap(saved(1, { warnings: [DIFFERS] }) as never)).toBe(true);
    expect(payableDiffersFromPurchaseMap(saved(1) as never)).toBe(false);
    expect(payableDiffersFromPurchaseMap({ ...unconfigured, warnings: [DIFFERS] } as never)).toBe(false);
    expect(TestBed.inject(PaymentMapService).errorKey(error({ errorCode: 'FI.PAYMENT_MAP.VERSION_CONFLICT' }, 409)))
      .toBe('errors.FI.PAYMENT_MAP.VERSION_CONFLICT');
  });

  it('FI-PAY-MAP-UI-015 payment wording: title, labels and hints name purchase payments and write-offs, never receipts or receivables', () => {
    const { element, by } = create();
    const page = element.textContent ?? '';
    expect(element.querySelector('h1')!.textContent).toBe('Payment accounts');
    expect(by('fi-payment-map-saved-unappliedPaymentAccountCode')!.textContent).toContain('Unapplied payment account');
    expect(by('fi-payment-map-saved-payableAccountCode')!.textContent).toContain('Payable control account');
    expect(page).toContain('purchase payment');
    expect(page).not.toMatch(/receipt|receivable/i);
    expect(page).toContain('fund account');
  });

  it('FI-PAY-MAP-UI-016 an AP account that differs from the purchase invoice map shows a yellow warning naming both codes', () => {
    const { text, by } = create(saved(4, { payableAccount: account('1132', 'Notes payable'), warnings: [DIFFERS] }));
    const warning = by('fi-payment-map-payable-differs')!;
    expect(warning.querySelector('.ant-alert-warning')).not.toBeNull();
    expect(text('fi-payment-map-payable-differs')).toContain('1132');
    expect(text('fi-payment-map-payable-differs')).toContain('1131');
    expect(text('fi-payment-map-payable-differs')).toContain('Purchase invoice accounts');
    expect(text('fi-payment-map-payable-differs')).not.toContain('{{');
  });
});
