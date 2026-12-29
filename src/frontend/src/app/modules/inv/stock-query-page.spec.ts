import { Location } from '@angular/common';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting, TestRequest } from '@angular/common/http/testing';
import { ANIMATION_MODULE_TYPE } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { provideNzIcons } from 'ng-zorro-antd/icon';
import { provideTestTranslations } from '../../../testing/i18n-fixtures';
import { PermissionService } from '../../core/auth/permission.service';
import { COMPANY_STORAGE_KEY, CompanyContextService } from '../../core/company/company-context.service';
import { APP_ICONS } from '../../core/icons';
import { PreferenceStorage } from '../../core/storage/preference-storage';
import { StockQueryPage } from './stock-query-page';

const BALANCES = '/api/v1/inv/balances';
const MOVEMENTS = '/api/v1/inv/movements';
const BOTH = ['INV.INVENTORY.VIEW', 'INV.MOVEMENT.VIEW'];

describe('INV-QRY-URL stock query URL state', () => {
  let http: HttpTestingController;
  let harness: RouterTestingHarness;
  let page: StockQueryPage;

  async function open(query = '', permissions = BOTH): Promise<void> {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting(),
      provideRouter([{ path: 'stock', component: StockQueryPage }]),
      ...provideTestTranslations('en'), provideNzIcons(APP_ICONS), { provide: ANIMATION_MODULE_TYPE, useValue: 'NoopAnimations' },
      { provide: PermissionService, useValue: { has: (code: string) => permissions.includes(code), hasAny: () => true } }] });
    TestBed.inject(CompanyContextService).setCompanies([{ id: 1, code: 'A', name: 'A' }, { id: 2, code: 'B', name: 'B' }]);
    // 單元測試檔案間不隔離（isolate: false），先跑的測試切換公司後會在 localStorage 留下公司 2；
    // 固定從公司 1 開始，INV-QRY-URL-005 切換到 2 才是真的變更。
    TestBed.inject(CompanyContextService).select(1);
    http = TestBed.inject(HttpTestingController);
    harness = await RouterTestingHarness.create();
    TestBed.inject(Router).setUpLocationChangeListener(); // 讓上一頁／下一頁觸發導覽
    page = await harness.navigateByUrl(`/stock${query}`, StockQueryPage);
    await settle();
  }
  /** 等待導覽完成，並回應主檔請求；庫存請求留給測試核對。 */
  async function settle(): Promise<void> {
    for (let round = 0; round < 3; round++) {
      await new Promise(resolve => setTimeout(resolve)); // Router 以 setTimeout 處理 popstate
      await harness.fixture.whenStable();
      for (const request of http.match(r => r.url.startsWith('/api/v1/md/'))) {
        if (!request.cancelled) request.flush({ items: [], totalCount: 0 });
      }
      harness.detectChanges();
    }
  }
  const stock = (): TestRequest[] => http.match(r => r.url === BALANCES || r.url === MOVEMENTS);
  /** 只應有一次庫存請求；核對端點與全部參數後回應。 */
  async function expectQuery(url: string, params: Record<string, string>, totalCount = 0): Promise<void> {
    const requests = stock();
    expect(requests.map(r => ({ url: r.request.url,
      params: Object.fromEntries(r.request.params.keys().map(key => [key, r.request.params.get(key)])) }))).toEqual([{ url, params }]);
    requests[0].flush({ items: [], totalCount });
    await settle();
    expect(stock()).toEqual([]);
  }
  const url = () => TestBed.inject(Router).url;
  afterEach(() => { http.verify(); TestBed.inject(PreferenceStorage).remove(COMPANY_STORAGE_KEY); });

  it('INV-QRY-URL-001 applies every movement filter from a deep link in one query', async () => {
    const link = '?tab=movements&itemId=3&warehouseId=4&locationId=5&from=2026-10-01&to=2026-10-13&direction=Out&page=2&pageSize=50';
    await open(link);
    await expectQuery(MOVEMENTS, { page: '2', pageSize: '50', itemId: '3', warehouseId: '4', locationId: '5',
      from: '2026-10-01', to: '2026-10-13', direction: 'Out' }, 120);
    expect(url()).toBe(`/stock${link}`);
    expect(page.page()).toBe(2);
  });

  it('INV-QRY-URL-001 drops movement-only filters on the balance tab', async () => {
    await open('?itemId=3&from=2026-10-01&to=2026-10-13&direction=Out');
    await expectQuery(BALANCES, { page: '1', pageSize: '20', itemId: '3' });
    expect(url()).toBe('/stock?itemId=3');
    expect([page.from, page.to, page.direction]).toEqual(['', '', '']);
  });

  it.each([
    ['itemId=0'], ['itemId=-3'], ['itemId=1.5'], ['itemId=abc'], ['itemId='], ['itemId=9007199254740993'],
    ['warehouseId=x&locationId=5'], ['locationId=5'], ['page=0'], ['page=abc'], ['pageSize=7'], ['pageSize=1000'],
    ['from=2026-1-1'], ['from=2026-13-01'], ['from=2026-02-30'], ['to=2026-02-29'], ['to=2026-04-31'], ['to=yesterday'],
    ['from=2026-10-13&to=2026-10-01'], ['direction=Both'], ['direction=out'],
  ])('INV-QRY-URL-002 falls back to the default for %s and cleans the URL', async query => {
    await open(`?tab=movements&${query}`);
    await expectQuery(MOVEMENTS, { page: '1', pageSize: '20' });
    expect(url()).toBe('/stock?tab=movements');
  });

  it('INV-QRY-URL-002 keeps valid filters next to an invalid one, including a leap day', async () => {
    await open('?tab=movements&itemId=3&warehouseId=bad&from=2028-02-29&direction=In');
    await expectQuery(MOVEMENTS, { page: '1', pageSize: '20', itemId: '3', from: '2028-02-29', direction: 'In' });
    expect(url()).toBe('/stock?tab=movements&itemId=3&from=2028-02-29&direction=In');
  });

  it.each([
    ['tab=unknown', BOTH, BALANCES, '/stock'],
    ['tab=balances', BOTH, BALANCES, '/stock'],
    ['tab=movements', ['INV.INVENTORY.VIEW'], BALANCES, '/stock'],
    ['tab=balances', ['INV.MOVEMENT.VIEW'], MOVEMENTS, '/stock?tab=movements'],
  ])('INV-QRY-URL-003 opens only a permitted tab for %s with %j', async (query, permissions, endpoint, expected) => {
    await open(`?${query}`, permissions);
    await expectQuery(endpoint, { page: '1', pageSize: '20' });
    expect(url()).toBe(expected);
  });

  it('INV-QRY-URL-004 restores each earlier query on back and forward', async () => {
    await open('?itemId=3');
    const location = TestBed.inject(Location);
    await expectQuery(BALANCES, { page: '1', pageSize: '20', itemId: '3' });
    page.selectTab('movements'); await settle();
    await expectQuery(MOVEMENTS, { page: '1', pageSize: '20', itemId: '3' });
    page.from = '2026-10-01'; page.direction = 'Out'; page.search(); await settle();
    const filtered = { page: '1', pageSize: '20', itemId: '3', from: '2026-10-01', direction: 'Out' };
    await expectQuery(MOVEMENTS, filtered);
    expect(url()).toBe('/stock?itemId=3&tab=movements&from=2026-10-01&direction=Out');

    location.back(); await settle();
    await expectQuery(MOVEMENTS, { page: '1', pageSize: '20', itemId: '3' });
    expect([page.from, page.direction]).toEqual(['', '']);
    location.back(); await settle();
    await expectQuery(BALANCES, { page: '1', pageSize: '20', itemId: '3' });
    expect(page.tab()).toBe('balances');
    location.forward(); await settle();
    await expectQuery(MOVEMENTS, { page: '1', pageSize: '20', itemId: '3' });
    location.forward(); await settle();
    await expectQuery(MOVEMENTS, filtered);
  });

  it('INV-QRY-URL-004 ignores a slow answer from the query that back has replaced', async () => {
    await open('?itemId=3');
    await expectQuery(BALANCES, { page: '1', pageSize: '20', itemId: '3' });
    page.itemId = 8; page.search(); await settle();
    const [slow] = stock();
    TestBed.inject(Location).back(); await settle();
    await expectQuery(BALANCES, { page: '1', pageSize: '20', itemId: '3' });
    slow.flush({ items: [{ itemId: 8, warehouseId: 4, locationId: null, quantity: 1 }], totalCount: 1 });
    await settle();
    expect(page.rows()).toEqual([]);
    expect(page.itemId).toBe(3);
  });

  it('INV-QRY-URL-005 clears company-specific filters and replaces the URL when the company changes', async () => {
    await open('?tab=movements&itemId=3&warehouseId=4&locationId=5&from=2026-10-01&page=2');
    await expectQuery(MOVEMENTS, { page: '2', pageSize: '20', itemId: '3', warehouseId: '4', locationId: '5', from: '2026-10-01' }, 30);
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigate');
    TestBed.inject(CompanyContextService).select(2);
    await settle();
    await expectQuery(MOVEMENTS, { page: '1', pageSize: '20', from: '2026-10-01' });
    expect(url()).toBe('/stock?tab=movements&from=2026-10-01');
    expect(navigate).toHaveBeenCalledTimes(1);
    expect(navigate.mock.calls[0][1]).toMatchObject({ replaceUrl: true });
  });

  it.each([['changing page'], ['reselecting the tab']])('INV-QRY-URL-010 refuses unsearched inverted dates when %s', async action => {
    await open('?tab=movements');
    await expectQuery(MOVEMENTS, { page: '1', pageSize: '20' }, 60);
    page.from = '2026-10-13'; page.to = '2026-10-01';
    if (action === 'changing page') page.onQuery({ pageIndex: 2, pageSize: 20, sort: [], filter: [] });
    else page.selectTab('movements');
    await settle();
    expect(stock().map(r => r.request.urlWithParams)).toEqual([]);
    expect(url()).toBe('/stock?tab=movements');
    expect(page.error()).toBe('inv.query.invalidDates');
    expect([page.page(), page.from, page.to]).toEqual([1, '2026-10-13', '2026-10-01']);
    page.to = '2026-10-20'; page.search(); await settle();
    await expectQuery(MOVEMENTS, { page: '1', pageSize: '20', from: '2026-10-13', to: '2026-10-20' });
    expect(page.error()).toBeNull();
  });

  it('INV-QRY-URL-010 does not show the trace ID of an earlier failure with the date error', async () => {
    await open('?tab=movements');
    stock()[0].flush({ traceId: 'trace-500' }, { status: 500, statusText: 'Server Error' });
    await settle();
    expect(page.errorTraceId()).toBe('trace-500');
    page.from = '2026-10-13'; page.to = '2026-10-01'; page.search(); await settle();
    expect([page.error(), page.errorTraceId()]).toEqual(['inv.query.invalidDates', null]);
  });
});
