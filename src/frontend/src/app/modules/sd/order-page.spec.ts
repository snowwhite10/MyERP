import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ANIMATION_MODULE_TYPE, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { provideNzIcons } from 'ng-zorro-antd/icon';
import { provideTestTranslations } from '../../../testing/i18n-fixtures';
import { PermissionService } from '../../core/auth/permission.service';
import { CompanyContextService } from '../../core/company/company-context.service';
import { ErpLanguage } from '../../core/i18n/languages';
import { APP_ICONS } from '../../core/icons';
import { SalesOrderPage } from './order-page';

/** WU-SD-006c4b-T: saved credit overrides and approval actors on the order detail (REQ_IO_A2.4.16). */
const API = '/api/v1/sal/orders';
const summary = (id: number) => ({ id, documentNo: `SO00${id}`, customerId: 3, customerName: 'Acme',
  businessDate: '2028-02-29', status: 'Approved', originalGross: 150, version: 4 });
const order = (id: number, extra: object) => ({ ...summary(id), customerCode: 'C1', currencyCode: 'USD', baseCurrencyCode: 'TWD',
  exchangeRate: 32, sourceQuotationId: null, originalNet: 150, originalTax: 0, baseNet: 4800, baseTax: 0, baseGross: 4800,
  remark: null, approvalInstanceId: 52, approvalHistory: [], lines: [], ...extra });
const submit = { id: 9, stage: 'Submit', approvalInstanceId: 52, orderVersion: 2, excess: 250, baseCurrency: 'TWD',
  reason: 'Prepaid by wire', overrideBy: 23, overrideByName: 'sales', overrideAt: '2028-02-28T23:59:59.999999' };
const final = { ...submit, id: 12, stage: 'FinalApproval', orderVersion: 3, excess: 1234567.8901,
  reason: 'CFO <b>agreed</b>', overrideBy: 24, overrideByName: null, overrideAt: '2028-02-29T00:00:00' };

describe('SD-ORDER-OVRREC-UI saved credit overrides on the order detail', () => {
  afterEach(() => TestBed.inject(HttpTestingController).verify());

  function create(extra: object, language: ErpLanguage = 'en') {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter([]),
      ...provideTestTranslations(language), provideNzIcons(APP_ICONS),
      { provide: ANIMATION_MODULE_TYPE, useValue: 'NoopAnimations' },
      { provide: CompanyContextService, useValue: { current: signal({ id: 1 }) } },
      { provide: PermissionService, useValue: { has: () => false, hasAny: () => false } }] });
    const fixture = TestBed.createComponent(SalesOrderPage);
    TestBed.tick();
    const http = TestBed.inject(HttpTestingController);
    http.expectOne(r => r.url === API).flush({ items: [summary(5), summary(6)], totalCount: 2, page: 1, pageSize: 20 });
    fixture.detectChanges();
    const element = fixture.nativeElement as HTMLElement;
    const by = (id: string) => element.querySelector<HTMLElement>(`[data-testid="${id}"]`);
    const text = (id: string) => by(id)?.textContent?.replace(/\s+/g, ' ').trim() ?? null;
    const open = (id: number, body: object) => {
      by(`sd-order-open-${id}`)!.click();
      http.expectOne(`${API}/${id}`).flush(order(id, body));
      fixture.detectChanges();
    };
    open(5, extra);
    return { element, by, text, open };
  }

  it('SD-ORDER-OVRREC-UI-001 lists each override in the server order with stage, round, version, excess, actor, minute and reason', () => {
    const { by, text } = create({ creditOverrides: [final, submit] });
    const section = by('sd-order-credit-overrides')!;
    expect(section.querySelector('h3')!.textContent).toBe('Credit overrides');
    expect([...section.querySelectorAll('.round')].map(x => x.getAttribute('data-testid')))
      .toEqual(['sd-order-credit-override-12', 'sd-order-credit-override-9']);
    const saved = text('sd-order-credit-override-9')!;
    expect(saved).toMatch(/^Override at submit · Approval round 52(?!\d)/);
    expect(saved).toContain('Exceeded by: 250.00 TWD · Version: 2');
    expect(saved).toContain('Overridden by: sales · Overridden at: 2028-02-28 23:59');
    expect(saved).toContain('Reason: Prepaid by wire');
  });

  it('SD-ORDER-OVRREC-UI-002 keeps four decimals, falls back to User #id and shows the reason as plain text', () => {
    const { by, text } = create({ creditOverrides: [final] });
    const saved = text('sd-order-credit-override-12')!;
    expect(saved).toContain('Override at final approval');
    expect(saved).toContain('Exceeded by: 1,234,567.8901 TWD');
    expect(saved).toContain('Overridden by: User #24 · Overridden at: 2028-02-29 00:00');
    expect(saved).toContain('Reason: CFO <b>agreed</b>');
    expect(by('sd-order-credit-override-12')!.querySelector('b')).toBeNull();
  });

  it('SD-ORDER-OVRREC-UI-003 uses the general label for an unknown stage, never the raw code', () => {
    const { text } = create({ creditOverrides: [{ ...submit, stage: 'Delivery' }] });
    expect(text('sd-order-credit-override-9')).toMatch(/^Credit override · /);
    expect(text('sd-order-credit-override-9')).not.toContain('Delivery');
  });

  it.each([['empty', []], ['null', null], ['missing', undefined]])(
    'SD-ORDER-OVRREC-UI-004 hides the section when the list is %s', (_, creditOverrides) => {
      const { by } = create({ creditOverrides });
      expect(by('sd-order-detail')).not.toBeNull();
      expect(by('sd-order-credit-overrides')).toBeNull();
    });

  it('SD-ORDER-OVRREC-UI-005 does not carry overrides over to the next opened order', () => {
    const { by, open } = create({ creditOverrides: [submit] });
    expect(by('sd-order-credit-overrides')).not.toBeNull();
    open(6, { creditOverrides: [] });
    expect(by('sd-order-credit-overrides')).toBeNull();
  });

  it('SD-ORDER-OVRREC-UI-006 names the step actor only when SYS reports it', () => {
    const { text } = create({ approvalHistory: [{ instanceId: 52, status: 'Pending', submittedAt: '2028-02-28T09:00:00', steps: [
      { stepNo: 1, name: 'Manager', status: 'Approved', actedBy: 24, actedAt: '2028-02-28T10:00:00', comment: 'Ship', actedByName: 'manager' },
      { stepNo: 2, name: 'Director', status: 'Pending', actedBy: null, actedAt: null, comment: null, actedByName: null }] }] });
    expect(text('sd-order-approval-history')).toMatch(/1\. Manager · Approved · manager — Ship 2\. Director · Pending( approval)?$/);
  });

  it.each<[ErpLanguage, string[]]>([
    ['zh-Hant', ['信用覆核記錄', '最終審批時覆核', '超額', '覆核人', '用戶 #24', '覆核時間', '理由']],
    ['zh-Hans', ['信用覆核记录', '最终审批时覆核', '超额', '覆核人', '用户 #24', '覆核时间', '理由']],
  ])('SD-ORDER-OVRREC-UI-007 translates every label in %s', (language, labels) => {
    const { text } = create({ creditOverrides: [final] }, language);
    for (const label of labels) expect(text('sd-order-credit-overrides')).toContain(label);
    expect(text('sd-order-credit-overrides')).not.toContain('sd.order.');
  });
});
