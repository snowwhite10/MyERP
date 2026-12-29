import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ANIMATION_MODULE_TYPE, signal, Type } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { provideNzIcons } from 'ng-zorro-antd/icon';
import { of, Subject } from 'rxjs';
import { provideTestTranslations } from '../../../testing/i18n-fixtures';
import { PermissionService } from '../../core/auth/permission.service';
import { CompanyContextService } from '../../core/company/company-context.service';
import { APP_ICONS } from '../../core/icons';
import { ErpDialogService } from '../../shared/dialogs/dialog.service';
import { SalesOrderPage } from './order-page';
import { SalesQuotationPage } from './quotation-page';

/** WU-SD-DOC-ACTIONS-UI (ADR-309): quotation submit / void / delete (2.1) and order cancel / delete (2.4). */
const CASES = {
  quotation: { api: '/api/v1/sal/quotations', page: SalesQuotationPage as Type<unknown>, prefix: 'SAL.QUOTATION', notice: 'sd-quote-action-notice', row: 'sd-quote-row-5' },
  order: { api: '/api/v1/sal/orders', page: SalesOrderPage as Type<unknown>, prefix: 'SAL.ORDER', notice: 'sd-order-submit-notice', row: 'sd-order-row-5' },
};
type Kind = keyof typeof CASES;
const saved = (status: string, version = 2, extra: object = {}) => ({ id: 5, documentNo: 'DOC-5', customerId: 3, customerCode: 'C1',
  customerName: 'Acme', businessDate: '2028-02-29', expiryDate: '2028-03-31', isExpired: false, status, originalGross: 150, version,
  currencyCode: 'TWD', baseCurrencyCode: 'TWD', exchangeRate: 1, sourceQuotationId: null, originalNet: 150, originalTax: 0, baseNet: 150,
  baseTax: 0, baseGross: 150, remark: null, approvalInstanceId: null, approvalHistory: [], lines: [], ...extra });

describe('SD-DOC-ACT-UI quotation and order lifecycle buttons', () => {
  let granted: Set<string>;
  let confirm: ReturnType<typeof vi.fn>;
  const company = signal<{ id: number } | null>({ id: 1 });
  beforeEach(() => {
    granted = new Set(['VIEW', 'SUBMIT', 'VOID', 'DELETE', 'CANCEL'].flatMap(x => [`SAL.QUOTATION.${x}`, `SAL.ORDER.${x}`]));
    confirm = vi.fn(() => of(true));
    company.set({ id: 1 });
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter([]),
      ...provideTestTranslations('en'), provideNzIcons(APP_ICONS),
      { provide: ANIMATION_MODULE_TYPE, useValue: 'NoopAnimations' },
      { provide: ErpDialogService, useValue: { confirm } },
      { provide: CompanyContextService, useValue: { current: company } },
      { provide: PermissionService, useValue: { has: (code: string) => granted.has(code),
        hasAny: (codes: string[]) => codes.some(code => granted.has(code)) } }] });
  });
  afterEach(() => TestBed.inject(HttpTestingController).verify());

  function open(kind: Kind, status: string, extra: object = {}) {
    const target = CASES[kind], fixture = TestBed.createComponent(target.page), http = TestBed.inject(HttpTestingController);
    TestBed.tick();
    const list = (rows: object[]) => { http.expectOne(r => r.url === target.api && r.method === 'GET')
      .flush({ items: rows, totalCount: rows.length, page: 1, pageSize: 20 }); fixture.detectChanges(); };
    const detail = (body: object) => { http.expectOne(r => r.url === `${target.api}/5` && r.method === 'GET').flush(body); fixture.detectChanges(); };
    const element = fixture.nativeElement as HTMLElement;
    const by = <T extends HTMLElement = HTMLButtonElement>(id: string) => element.querySelector<T>(`[data-testid="${id}"]`);
    const text = (id: string) => by(id)?.textContent?.replace(/\s+/g, ' ').trim() ?? null;
    list([saved(status, 2, extra)]);
    by(target.row)!.querySelector('button')!.click();
    detail(saved(status, 2, extra));
    const press = (action: string) => { by(`sd-${kind}-${action}`)!.click(); fixture.detectChanges(); };
    return { target, fixture, http, list, detail, by, text, press, render: () => fixture.detectChanges() };
  }
  const actionsShown = (t: ReturnType<typeof open>, kind: Kind) =>
    ['submit', 'void', 'cancel', 'delete'].filter(action => t.by(`sd-${kind}-${action}`) && !(kind === 'order' && action === 'submit'));

  it.each<[Kind, string, string[]]>([
    ['quotation', 'Draft', ['submit', 'delete']], ['quotation', 'Pending', []], ['quotation', 'Rejected', []],
    ['quotation', 'Approved', ['void']], ['quotation', 'Voided', []],
    ['order', 'Draft', ['delete']], ['order', 'Pending', []], ['order', 'Rejected', []],
    ['order', 'Approved', ['cancel']], ['order', 'Cancelled', []],
  ])('SD-DOC-ACT-UI-001 %s %s offers only the actions of its saved status', (kind, status, expected) => {
    expect(actionsShown(open(kind, status), kind)).toEqual(expected);
  });

  it.each<[Kind, string, string, string]>([['quotation', 'Draft', 'submit', 'SUBMIT'], ['quotation', 'Draft', 'delete', 'DELETE'],
    ['quotation', 'Approved', 'void', 'VOID'], ['order', 'Draft', 'delete', 'DELETE'], ['order', 'Approved', 'cancel', 'CANCEL']])(
    'SD-DOC-ACT-UI-002 %s %s hides %s without its own permission', (kind, status, action, permission) => {
      granted.delete(`${CASES[kind].prefix}.${permission}`);
      expect(open(kind, status).by(`sd-${kind}-${action}`)).toBeNull();
    });

  it.each<[Kind, string, string, string, string]>([
    ['quotation', 'Draft', 'submit', 'Pending', 'Quotation DOC-5 was submitted and is pending approval (version 3).'],
    ['quotation', 'Draft', 'submit', 'Approved', 'Quotation DOC-5 needed no approval step and is Approved (version 3).'],
    ['quotation', 'Approved', 'void', 'Voided', 'Quotation DOC-5 was voided (version 3).'],
    ['order', 'Approved', 'cancel', 'Cancelled', 'Order DOC-5 was cancelled (version 3).'],
  ])('SD-DOC-ACT-UI-003 %s %s %s sends the loaded version, then re-reads the %s document', (kind, status, action, after, message) => {
    const t = open(kind, status);
    t.press(action);
    const request = t.http.expectOne(`${t.target.api}/5/${action}`);
    expect(request.request.method).toBe('POST');
    expect(request.request.body).toEqual({ version: 2 });
    request.flush(saved(after, 3));
    t.detail(saved(after, 3));
    expect(t.text(t.target.notice)).toContain(message);
    expect(t.text(t.target.row)).toContain(after === 'Pending' ? 'Pending' : after);
    expect(confirm).toHaveBeenCalledWith(expect.objectContaining({ params: { number: 'DOC-5' }, danger: action !== 'submit',
      cancelKey: action === 'cancel' ? 'sd.documentAction.order.keep' : undefined }));
  });

  it.each<Kind>(['quotation', 'order'])('SD-DOC-ACT-UI-004 %s delete sends the version and reloads the list', kind => {
    const t = open(kind, 'Draft');
    t.press('delete');
    const request = t.http.expectOne(r => r.url === `${t.target.api}/5` && r.method === 'DELETE');
    expect(request.request.params.get('version')).toBe('2');
    request.flush(null, { status: 204, statusText: 'No Content' });
    t.list([]);
    expect(t.by(t.target.row)).toBeNull();
    expect(t.text(t.target.notice)).toContain('DOC-5 was deleted.');
  });

  it('SD-DOC-ACT-UI-005 sends nothing when the confirmation is dismissed or answered for a company already left', () => {
    confirm.mockReturnValueOnce(of(false));
    const t = open('order', 'Approved');
    t.press('cancel');
    t.http.expectNone(`${t.target.api}/5/cancel`);
    const answer = new Subject<boolean>();
    confirm.mockReturnValueOnce(answer);
    t.press('cancel');
    company.set({ id: 2 }); TestBed.tick();
    t.list([]);
    answer.next(true); t.render();
    t.http.expectNone(`${t.target.api}/5/cancel`);
  });

  it('SD-DOC-ACT-UI-006 blocks submitting an expired draft and says why; delete stays available', () => {
    const t = open('quotation', 'Draft', { isExpired: true });
    expect(t.by('sd-quotation-submit')!.disabled).toBe(true);
    expect(t.text('sd-document-action-expired')).toBe('This quotation has expired. Edit the expiry date before submitting it.');
    expect(t.by('sd-quotation-delete')!.disabled).toBe(false);
  });

  it.each<[Kind, string, string, number, string, string, string]>([
    ['quotation', 'Draft', 'submit', 422, 'SAL.QUOTATION.EXPIRED', 'This quotation has expired', 'the quotation is still Draft'],
    ['quotation', 'Draft', 'submit', 404, 'MD.CUSTOMER.NOT_FOUND', 'Customer not found', 'the quotation is still Draft'],
    ['quotation', 'Draft', 'submit', 422, 'MD.CUSTOMER.NOT_APPROVED', 'active and approved', 'the quotation is still Draft'],
    ['quotation', 'Approved', 'void', 422, 'SAL.QUOTATION.ALREADY_CONVERTED', 'cannot be voided', 'the quotation is still Approved'],
    ['order', 'Approved', 'cancel', 422, 'SAL.ORDER.HAS_DELIVERY', 'cannot be cancelled', 'the order is still Approved'],
  ])('SD-DOC-ACT-UI-007 %s %s %s refusal %s %s names the cause and that nothing changed', (kind, status, action, http, code, cause, state) => {
    const t = open(kind, status);
    t.press(action);
    t.http.expectOne(`${t.target.api}/5/${action}`).flush({ errorCode: code }, { status: http, statusText: 'Refused' });
    t.render();
    expect(t.text('sd-document-action-error')).toContain(cause);
    expect(t.text('sd-document-action-unchanged')).toContain(state);
    expect(t.by(`sd-${kind}-${action}`)!.disabled).toBe(false);
    expect(t.by(t.target.notice)).toBeNull();
  });

  it.each<[number, string, string]>([[409, 'COMMON.CONCURRENCY.CONFLICT', 'Someone else changed this document'],
    [404, 'SAL.ORDER.NOT_FOUND', 'no longer exists'], [422, 'SAL.ORDER.INVALID_STATUS', 'status has changed'],
    [500, '', 'could not confirm the result'], [0, '', 'could not confirm the result']])(
    'SD-DOC-ACT-UI-008 outcome %i %s pauses the buttons until the document is reloaded', (status, errorCode, message) => {
      const t = open('order', 'Approved');
      t.press('cancel');
      const request = t.http.expectOne(`${t.target.api}/5/cancel`);
      if (status === 0) request.error(new ProgressEvent('error')); else request.flush({ errorCode, traceId: 't-1' }, { status, statusText: 'x' });
      t.render();
      expect(t.text('sd-document-action-stale')).toContain(message);
      expect(t.by('sd-order-cancel')!.disabled).toBe(true);
      t.by('sd-document-action-refresh')!.click();
      t.detail(saved('Cancelled', 3));
      expect(t.by('sd-document-action-stale')).toBeNull();
      expect(t.by('sd-order-cancel')).toBeNull();
      expect(t.text(t.target.row)).toContain('Cancelled');
    });

  it('SD-DOC-ACT-UI-009 does not report success for a reply without a newer version', () => {
    const t = open('quotation', 'Approved');
    t.press('void');
    t.http.expectOne(`${t.target.api}/5/void`).flush(saved('Voided', 2));
    t.render();
    expect(t.by(t.target.notice)).toBeNull();
    expect(t.text('sd-document-action-stale')).toContain('could not confirm the result');
  });
});
