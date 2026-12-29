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
import { SafetyStockPage } from './safety-stock-page';

const LIST = '/api/v1/inv/safety-stock-thresholds';
const WAREHOUSES = '/api/v1/inv/selection-options/warehouses';
const DEFAULTS = { page: '1', pageSize: '20', lowOnly: 'false', sort: 'itemCode' };
const row = { id: 7, itemId: 11, itemCode: 'BOLT', itemName: 'Bolt', itemActive: true, warehouseId: 3, warehouseCode: 'WH',
  warehouseName: 'Main', warehouseActive: true, minimumQuantity: 5, onHand: 3, isLow: true, shortage: 2, version: 1 };

describe('INV-SAF-URL safety stock URL state', () => {
  let http: HttpTestingController;
  let harness: RouterTestingHarness;
  let page: SafetyStockPage;

  async function open(query = ''): Promise<void> {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting(),
      provideRouter([{ path: 'safety', component: SafetyStockPage }]),
      ...provideTestTranslations('en'), provideNzIcons(APP_ICONS), { provide: ANIMATION_MODULE_TYPE, useValue: 'NoopAnimations' },
      { provide: PermissionService, useValue: { has: () => true, hasAny: () => true } }] });
    TestBed.inject(CompanyContextService).setCompanies([{ id: 1, code: 'A', name: 'A' }, { id: 2, code: 'B', name: 'B' }]);
    // 單元測試檔案間不隔離（isolate: false），先跑的測試切換公司後會在 localStorage 留下公司 2；固定從公司 1 開始。
    TestBed.inject(CompanyContextService).select(1);
    http = TestBed.inject(HttpTestingController);
    harness = await RouterTestingHarness.create();
    TestBed.inject(Router).setUpLocationChangeListener(); // 讓上一頁／下一頁觸發導覽
    page = await harness.navigateByUrl(`/safety${query}`, SafetyStockPage);
    await settle();
  }
  async function settle(): Promise<void> {
    for (let round = 0; round < 3; round++) {
      await new Promise(resolve => setTimeout(resolve)); // Router 以 setTimeout 處理 popstate
      await harness.fixture.whenStable();
      harness.detectChanges();
    }
  }
  const lists = (): TestRequest[] => http.match(r => r.url === LIST);
  /** 只應有一次門檻查詢；核對全部參數後回應。 */
  async function expectQuery(params: Record<string, string>, items: unknown[] = [], totalCount = items.length): Promise<void> {
    const requests = lists();
    expect(requests.map(r => Object.fromEntries(r.request.params.keys().map(key => [key, r.request.params.get(key)]))))
      .toEqual([{ ...DEFAULTS, ...params }]);
    requests[0].flush({ items, totalCount, queriedAt: '2026-10-16T20:00:00' });
    await settle();
    expect(lists().map(r => r.request.urlWithParams)).toEqual([]);
  }
  async function answerWarehouses(items: unknown[]): Promise<void> {
    http.expectOne(r => r.url === WAREHOUSES).flush({ items, totalCount: items.length });
    await settle();
  }
  const url = () => TestBed.inject(Router).url;
  const element = (id: string) => (harness.routeNativeElement as HTMLElement).querySelector<HTMLInputElement>(`[data-testid="${id}"]`)!;
  const warehouseText = () => element('inv-safety-warehouse').textContent!.trim();
  afterEach(() => { http.verify(); TestBed.inject(PreferenceStorage).remove(COMPANY_STORAGE_KEY); });

  it('INV-SAF-URL-001 applies every filter from a deep link in one query', async () => {
    const link = '?keyword=BO&warehouseId=3&lowOnly=true&sort=-shortage&page=2&pageSize=50';
    await open(link);
    expect(warehouseText()).toBe('#3');
    await expectQuery({ keyword: 'BO', warehouseId: '3', lowOnly: 'true', sort: '-shortage', page: '2', pageSize: '50' }, [], 120);
    await answerWarehouses([{ id: 9, code: 'X', name: 'Other' }, { id: 3, code: 'WH', name: 'Main' }]);
    expect(warehouseText()).toBe('WH · Main');
    expect(element('inv-safety-keyword').value).toBe('BO');
    expect(element('inv-safety-low-only').checked).toBe(true);
    expect(element('inv-safety-sort').value).toBe('-shortage');
    expect([page.page(), page.pageSize()]).toEqual([2, 50]);
    expect(url()).toBe(`/safety${link}`);
  });

  it.each(['itemCode', '-itemCode', 'shortage', '-shortage'])('INV-SAF-URL-001 accepts the sort %s', async sort => {
    await open(`?sort=${sort}`);
    await expectQuery({ sort });
    expect(url()).toBe(sort === 'itemCode' ? '/safety' : `/safety?sort=${sort}`);
  });

  it.each([
    ['warehouseId=0'], ['warehouseId=-3'], ['warehouseId=1.5'], ['warehouseId=abc'], ['warehouseId='], ['warehouseId=9007199254740993'],
    ['lowOnly=1'], ['lowOnly=TRUE'], ['lowOnly=false'], ['sort=minimum'], ['sort=-'], ['sort='],
    ['page=0'], ['page=-1'], ['page=abc'], ['pageSize=7'], ['pageSize=1000'], ['keyword='], ['keyword=%20%20'],
  ])('INV-SAF-URL-002 falls back to the default for %s and cleans the URL', async query => {
    await open(`?${query}`);
    await expectQuery({});
    expect(url()).toBe('/safety');
    expect(warehouseText()).toBe('All warehouses');
  });

  it('INV-SAF-URL-002 keeps valid filters next to invalid ones', async () => {
    await open('?keyword=%20BOLT%20&warehouseId=bad&lowOnly=true&sort=nope&pageSize=10');
    await expectQuery({ keyword: 'BOLT', lowOnly: 'true', pageSize: '10' });
    expect(url()).toBe('/safety?keyword=BOLT&lowOnly=true&pageSize=10');
  });

  it('INV-SAF-URL-002 keeps the first 100 characters of a long keyword', async () => {
    await open(`?keyword=${'K'.repeat(101)}`);
    await expectQuery({ keyword: 'K'.repeat(100) });
    expect(url()).toBe(`/safety?keyword=${'K'.repeat(100)}`);
  });

  it('INV-SAF-URL-003 names an inactive warehouse from the rows', async () => {
    await open('?warehouseId=3');
    await answerWarehouses([]);
    expect(warehouseText()).toBe('#3');
    await expectQuery({ warehouseId: '3' }, [{ ...row, warehouseActive: false }]);
    expect(warehouseText()).toBe('WH · Main');
  });

  it('INV-SAF-URL-003 keeps the ID and the rows when the warehouse name cannot be loaded', async () => {
    await open('?warehouseId=3');
    http.expectOne(r => r.url === WAREHOUSES).flush({}, { status: 500, statusText: 'Server Error' });
    await expectQuery({ warehouseId: '3' });
    expect(warehouseText()).toBe('#3');
    expect(page.error()).toBeNull();
    expect(url()).toBe('/safety?warehouseId=3');
  });

  it('INV-SAF-URL-003 ignores a late warehouse name after the filter was cleared', async () => {
    await open('?warehouseId=3');
    await expectQuery({ warehouseId: '3' });
    page.warehouseFilter.set(null); page.search(); await settle();
    await expectQuery({});
    await answerWarehouses([{ id: 3, code: 'WH', name: 'Main' }]);
    expect(page.warehouseFilter()).toBeNull();
    expect(url()).toBe('/safety');
  });

  it('INV-SAF-URL-004 restores each earlier query on back and forward', async () => {
    await open();
    const location = TestBed.inject(Location);
    await expectQuery({}, [], 60);
    page.onQuery({ pageIndex: 2, pageSize: 20, sort: [], filter: [] }); await settle();
    await expectQuery({ page: '2' }, [], 60);
    page.keyword = ' BO '; page.sort = 'shortage'; page.lowOnly = true; page.search(); await settle();
    const filtered = { keyword: 'BO', sort: 'shortage', lowOnly: 'true' };
    await expectQuery(filtered);
    expect(url()).toBe('/safety?keyword=BO&lowOnly=true&sort=shortage');

    location.back(); await settle();
    await expectQuery({ page: '2' }, [], 60);
    expect([page.keyword, page.sort, page.lowOnly, page.page()]).toEqual(['', 'itemCode', false, 2]);
    location.back(); await settle();
    await expectQuery({}, [], 60);
    expect(url()).toBe('/safety');
    location.forward(); await settle();
    await expectQuery({ page: '2' }, [], 60);
    location.forward(); await settle();
    await expectQuery(filtered);
    expect(page.keyword).toBe('BO');
  });

  it('INV-SAF-URL-004 ignores a slow answer from the query that back has replaced', async () => {
    await open();
    await expectQuery({});
    page.keyword = 'BOLT'; page.search(); await settle();
    const [slow] = lists();
    TestBed.inject(Location).back(); await settle();
    await expectQuery({});
    slow.flush({ items: [row], totalCount: 1, queriedAt: '2026-10-16T21:00:00' }); await settle();
    expect(page.rows()).toEqual([]);
    expect(page.keyword).toBe('');
  });

  it('INV-SAF-URL-004 repeating the same search adds no history entry', async () => {
    await open('?keyword=BO');
    await expectQuery({ keyword: 'BO' });
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigate');
    page.search(); await settle();
    await expectQuery({ keyword: 'BO' });
    expect(navigate).not.toHaveBeenCalled();
  });

  it('INV-SAF-URL-005 clears company filters and replaces the URL when the company changes', async () => {
    await open('?keyword=BO&warehouseId=3&lowOnly=true&sort=-shortage&page=2');
    await answerWarehouses([{ id: 3, code: 'WH', name: 'Main' }]);
    await expectQuery({ keyword: 'BO', warehouseId: '3', lowOnly: 'true', sort: '-shortage', page: '2' }, [], 30);
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigate');
    TestBed.inject(CompanyContextService).select(2); await settle();
    await expectQuery({ sort: '-shortage' });
    expect(url()).toBe('/safety?sort=-shortage');
    expect(warehouseText()).toBe('All warehouses');
    expect(navigate).toHaveBeenCalledTimes(1);
    expect(navigate.mock.calls[0][1]).toMatchObject({ replaceUrl: true });
  });

  it('INV-SAF-URL-006 a failed later page keeps its page, error and URL until retry', async () => {
    await open('?page=2');
    lists()[0].flush({ traceId: 'trace-500' }, { status: 500, statusText: 'Server Error' }); await settle();
    expect(lists().map(r => r.request.urlWithParams)).toEqual([]);
    expect([page.page(), page.traceId()]).toEqual([2, 'trace-500']);
    expect(url()).toBe('/safety?page=2');
    page.load(); await settle();
    await expectQuery({ page: '2' }, [row], 21);
    expect(page.error()).toBeNull();
  });

  it('INV-SAF-URL-007 limits the typed keyword to what the URL can restore and marks the placeholder', async () => {
    await open();
    await expectQuery({});
    expect(element('inv-safety-keyword').maxLength).toBe(100);
    expect(element('inv-safety-keyword').placeholder).toMatch(/[^….]…$/);
  });

  it('INV-SAF-URL-013 opens the last page when the requested page no longer exists', async () => {
    await open('?keyword=BO&page=9');
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigate');
    lists()[0].flush({ items: [], totalCount: 21, queriedAt: '2026-10-16T20:00:00' }); await settle();
    await expectQuery({ keyword: 'BO', page: '2' }, [row], 21);
    expect(url()).toBe('/safety?keyword=BO&page=2');
    expect(navigate.mock.calls.map(call => call[1]?.replaceUrl)).toEqual([true]);
    expect(page.rows()).toHaveLength(1);
  });

  it.each([[0], [170]])('INV-SAF-URL-013 does not query again for an empty page with total %i', async total => {
    await open('?page=9');
    await expectQuery({ page: '9' }, [], total);
    expect(url()).toBe('/safety?page=9');
  });
});
