import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ANIMATION_MODULE_TYPE } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideNzIcons } from 'ng-zorro-antd/icon';
import { provideTestTranslations } from '../../../testing/i18n-fixtures';
import { PermissionService } from '../../core/auth/permission.service';
import { APP_ICONS } from '../../core/icons';
import { currencyDecimals, FinanceDashboardPage, formatSavedMoney, toCurrencyPrecision } from './finance-dashboard.page';

const value = (key: string, amount: string, capturedAt: string) => ({ key, amount, currency: 'MYR', manifestId: 1,
  capturedAt, expiresAt: '2026-12-28T09:30:00+08:00', sourceCount: 7 });

describe('BI-KPI-FI-UI finance dashboard page', () => {
  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting(),
      ...provideTestTranslations('en'), provideNzIcons(APP_ICONS),
      { provide: ANIMATION_MODULE_TYPE, useValue: 'NoopAnimations' },
      { provide: PermissionService, useValue: { has: (code: string) => code.startsWith('AR.'), scopeOf: () => 'Company' } }] });
  });
  afterEach(() => TestBed.inject(HttpTestingController).verify());

  it('BI-KPI-FI-UI-009 amounts use the currency precision without dropping saved non-zero digits', () => {
    expect(currencyDecimals('MYR')).toBe(2);
    expect(currencyDecimals('JPY')).toBe(0);
    expect(toCurrencyPrecision('18002.1500', 2)).toBe('18002.15');
    expect(toCurrencyPrecision('77', 2)).toBe('77.00');
    expect(toCurrencyPrecision('0.0000', 2)).toBe('0.00');
    expect(toCurrencyPrecision('-0.0001', 2)).toBe('-0.0001');
    expect(toCurrencyPrecision('-23.4567', 2)).toBe('-23.4567');
    expect(toCurrencyPrecision('5.0000', 0)).toBe('5');
    expect(formatSavedMoney('18002.1500', 'MYR', 'en')).toBe('MYR 18,002.15');
    expect(formatSavedMoney('-1234567.0001', 'MYR', 'en')).toBe('-MYR 1,234,567.0001');
  });

  it('BI-KPI-FI-UI-010 styled filters, one cutoff per card when the prior cutoff is the same, both when they differ', () => {
    const fixture = TestBed.createComponent(FinanceDashboardPage);
    fixture.detectChanges();
    const element = fixture.nativeElement as HTMLElement;
    const http = TestBed.inject(HttpTestingController);
    expect(element.querySelector('[data-testid="dashboard-load"]')?.hasAttribute('nz-button')).toBe(true);
    fixture.componentInstance.from.set('2026-11-01');
    fixture.componentInstance.through.set('2026-12-31');
    fixture.componentInstance.load();
    const same = '2026-12-28T09:20:34+08:00';
    http.expectOne('/api/v1/bi/dashboard/revenue?from=2026-11-01&through=2026-12-31').flush(value('revenue', '18002.1500', same));
    http.expectOne('/api/v1/bi/dashboard/revenue?from=2026-09-01&through=2026-10-31').flush(value('revenue', '0.0000', same));
    http.expectOne('/api/v1/bi/dashboard/open-ar?asOf=2026-12-31').flush(value('openAr', '10434.8500', same));
    http.expectOne('/api/v1/bi/dashboard/open-ar?asOf=2026-10-31').flush(value('openAr', '0', '2026-12-28T09:21:00+08:00'));
    fixture.detectChanges();
    const card = (id: string) => element.querySelector(`[data-testid="${id}"]`)?.textContent ?? '';
    expect(element.querySelector('[data-testid="revenue-value"]')?.textContent).toBe('MYR 18,002.15');
    expect(element.querySelector('[data-testid="open-ar-value"]')?.textContent).toBe('MYR 10,434.85');
    expect(card('dashboard-revenue').match(/cutoff/gi)).toHaveLength(1);
    expect(element.querySelector('[data-testid="revenue-prior-cutoff"]')).toBeNull();
    expect(card('dashboard-revenue')).toContain('Prior amount: MYR 0.00');
    expect(element.querySelector('[data-testid="open-ar-prior-cutoff"]')?.textContent).toContain('Prior source cutoff');
  });
});

describe('BI-KPI-CNT-UI dashboard count cards (REQ_F4116.5.3–4)', () => {
  const count = (key: string, n: number, capturedAt: string, sourceCount = 3) => ({ key, count: n, manifestId: 2,
    capturedAt, expiresAt: '2026-12-28T09:30:00+08:00', sourceCount });
  const granted = new Set<string>();

  beforeEach(() => {
    granted.clear();
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting(),
      ...provideTestTranslations('en'), provideNzIcons(APP_ICONS),
      { provide: ANIMATION_MODULE_TYPE, useValue: 'NoopAnimations' },
      { provide: PermissionService, useValue: { has: (code: string) => granted.has(code), scopeOf: () => 'Company' } }] });
  });
  afterEach(() => TestBed.inject(HttpTestingController).verify());

  function open(codes: string[]) {
    codes.forEach(code => granted.add(code));
    const fixture = TestBed.createComponent(FinanceDashboardPage);
    fixture.detectChanges();
    fixture.componentInstance.from.set('2026-12-01');
    fixture.componentInstance.through.set('2026-12-31');
    return { fixture, element: fixture.nativeElement as HTMLElement, http: TestBed.inject(HttpTestingController) };
  }

  it('BI-KPI-CNT-UI-001 approved orders use the interval and low stock the as-of date, each with its own prior value', () => {
    const { fixture, element, http } = open(['SAL.ORDER.VIEW', 'INV.SAFETY_STOCK.VIEW']);
    expect(element.querySelector('[data-testid="dashboard-revenue"]')).toBeNull();
    fixture.componentInstance.load();
    const same = '2026-12-28T09:20:34+08:00';
    http.expectOne('/api/v1/bi/dashboard/approved-orders?from=2026-12-01&through=2026-12-31').flush(count('approvedOrders', 1234, same, 1300));
    http.expectOne('/api/v1/bi/dashboard/approved-orders?from=2026-10-31&through=2026-11-30').flush(count('approvedOrders', 0, same, 0));
    http.expectOne('/api/v1/bi/dashboard/low-stock?asOf=2026-12-31').flush(count('lowStock', 2, same, 5));
    http.expectOne('/api/v1/bi/dashboard/low-stock?asOf=2026-11-30').flush(count('lowStock', 4, '2026-12-28T09:21:00+08:00', 5));
    fixture.detectChanges();
    const text = (id: string) => element.querySelector(`[data-testid="${id}"]`)?.textContent ?? '';
    expect(text('approved-orders-value')).toBe('1,234');
    expect(text('dashboard-approved-orders')).toContain('Current interval: 2026-12-01 – 2026-12-31');
    expect(text('dashboard-approved-orders')).toContain('Prior interval: 2026-10-31 – 2026-11-30');
    expect(text('dashboard-approved-orders')).toContain('Prior count: 0');
    expect(text('dashboard-approved-orders')).toContain('Source rows: 1300');
    expect(element.querySelector('[data-testid="approved-orders-prior-cutoff"]')).toBeNull();
    expect(text('low-stock-value')).toBe('2');
    expect(text('dashboard-low-stock')).toContain('As of: 2026-12-31');
    expect(text('dashboard-low-stock')).toContain('Prior as of: 2026-11-30');
    expect(text('dashboard-low-stock')).toContain('Items with a safety threshold: 5');
    expect(text('dashboard-low-stock')).toContain('Items without a positive safety threshold are not counted.');
    expect(text('low-stock-prior-cutoff')).toContain('Prior source cutoff');
    expect(text('dashboard-low-stock')).not.toContain('MYR');
  });

  it('BI-KPI-CNT-UI-002 one unavailable card keeps the other, expired and incomplete are named, no grant shows denied', () => {
    const { fixture, element, http } = open(['SAL.ORDER.VIEW', 'INV.SAFETY_STOCK.VIEW']);
    fixture.componentInstance.load();
    expect(fixture.componentInstance.approvedOrders().loading).toBe(true);
    http.expectOne(r => r.url.startsWith('/api/v1/bi/dashboard/approved-orders') && r.url.includes('through=2026-12-31'))
      .flush({}, { status: 409, statusText: 'Conflict' });
    http.expectOne(r => r.url.includes('approved-orders') && r.url.includes('through=2026-11-30')).flush(count('approvedOrders', 3, '2026-12-28T09:20:00+08:00'));
    http.expectOne('/api/v1/bi/dashboard/low-stock?asOf=2026-12-31').flush(count('lowStock', 7, '2026-12-28T09:20:00+08:00'));
    http.expectOne('/api/v1/bi/dashboard/low-stock?asOf=2026-11-30').flush({}, { status: 422, statusText: 'Unprocessable' });
    fixture.detectChanges();
    const text = (id: string) => element.querySelector(`[data-testid="${id}"]`)?.textContent ?? '';
    expect(text('dashboard-approved-orders')).toContain('The saved source has expired');
    expect(element.querySelector('[data-testid="approved-orders-value"]')).toBeNull();
    expect(text('low-stock-value')).toBe('7');
    expect(text('dashboard-low-stock')).toContain('Prior source unavailable: Committed source data is incomplete');
    // 改日期即清除已顯示的值
    fixture.componentInstance.clear();
    fixture.detectChanges();
    expect(element.querySelector('[data-testid="low-stock-value"]')).toBeNull();
  });

  it('BI-KPI-CNT-UI-003 without any owner grant the page shows the denied message and sends nothing', () => {
    const { fixture, element } = open([]);
    fixture.componentInstance.load();
    fixture.detectChanges();
    expect(element.textContent).toContain('You do not have permission to view any dashboard source.');
    expect(element.querySelector('nz-card')).toBeNull();
  });
});
