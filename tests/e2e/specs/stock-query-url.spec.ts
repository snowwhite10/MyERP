import type { Page } from '@playwright/test';
import { chooseLanguage, chooseTheme, expect, test } from '../support/fixtures';

type Movement = { id: number; itemId: number; warehouseId: number; locationId: number | null; quantity: number;
  businessDate: string; direction: 'In' | 'Out' };
/** 26 筆異動：奇數為 3 號物料出庫（A1），偶數為 8 號物料入庫；每日一筆。 */
const movements: Movement[] = Array.from({ length: 26 }, (_, index) => {
  const id = index + 1; const out = id % 2 === 1;
  return { id, itemId: out ? 3 : 8, warehouseId: out ? 4 : 6, locationId: out ? 5 : null, quantity: out ? -id : id,
    businessDate: `2026-10-${String(id).padStart(2, '0')}`, direction: out ? 'Out' : 'In' };
});
const balances = [{ itemId: 3, warehouseId: 4, locationId: 5, quantity: 12.5 }, { itemId: 8, warehouseId: 6, locationId: null, quantity: 40 }];

/** 按請求參數真正篩選及分頁，讓畫面內容可以證明用了哪個查詢；回傳收到的庫存請求。 */
async function mockStock(page: Page): Promise<string[]> {
  const calls: string[] = [];
  const list = (rows: unknown[]) => ({ json: { items: rows, totalCount: rows.length } });
  await page.route('**/api/v1/md/items?**', route => route.fulfill(list([
    { id: 3, code: 'ITEM', name: 'Bolt', isActive: true }, { id: 8, code: 'NUT', name: 'Nut', isActive: true }])));
  await page.route('**/api/v1/md/warehouses?**', route => route.fulfill(list([
    { id: 4, code: 'WH', name: 'Main', isActive: true }, { id: 6, code: 'W2', name: 'Second', isActive: true }])));
  await page.route('**/api/v1/md/warehouses/4/locations?**', route => route.fulfill(list([{ id: 5, code: 'A1', name: 'Shelf', isActive: true }])));
  await page.route('**/api/v1/md/warehouses/6/locations?**', route => route.fulfill(list([])));
  await page.route(/\/api\/v1\/inv\/(balances|movements)\?/, route => {
    const url = new URL(route.request().url()); const query = url.searchParams;
    const tab = url.pathname.split('/').pop()!;
    calls.push(`${tab}?${query}`);
    const same = (row: { itemId: number; warehouseId: number; locationId: number | null }) =>
      (['itemId', 'warehouseId', 'locationId'] as const).every(key => !query.get(key) || Number(query.get(key)) === row[key]);
    const rows = tab === 'balances' ? balances.filter(same) : movements.filter(row => same(row)
      && (!query.get('from') || row.businessDate >= query.get('from')!) && (!query.get('to') || row.businessDate <= query.get('to')!)
      && (!query.get('direction') || row.direction === query.get('direction')))
      .map(row => ({ ...row, postedAt: `${row.businessDate}T10:00:00`, sourceType: 'Doc', sourceId: row.id, sourceLineNo: 1,
        itemCode: '', warehouseCode: '', locationCode: null, unitCost: 1 }));
    const size = Number(query.get('pageSize')); const start = (Number(query.get('page')) - 1) * size;
    return route.fulfill({ json: { items: rows.slice(start, start + size), totalCount: rows.length } });
  });
  return calls;
}

const rows = (page: Page) => page.getByTestId('inv-query-table').locator('tbody tr.ant-table-row');
const activePage = (page: Page) => page.locator('nz-table .ant-pagination-item-active');
const search = (page: Page) => new URL(page.url()).search;
const selected = (page: Page, name: string) => page.getByRole('combobox', { name, exact: true }).locator('option:checked');

async function expectFilters(page: Page, expected: { item: string; warehouse: string; location: string; from: string; to: string; direction: string }): Promise<void> {
  await expect(selected(page, '物料')).toHaveText(expected.item);
  await expect(selected(page, '倉庫')).toHaveText(expected.warehouse);
  await expect(selected(page, '儲位')).toHaveText(expected.location);
  await expect(page.getByLabel('起始日')).toHaveValue(expected.from);
  await expect(page.getByLabel('截止日')).toHaveValue(expected.to);
  await expect(selected(page, '方向')).toHaveText(expected.direction);
}
const NONE = { item: '全部物料', warehouse: '全部倉庫', location: '全部儲位', from: '', to: '', direction: '全部方向' };

test('INV-QRY-URL-006 a shared link shows the same filters and rows', async ({ page }) => {
  const calls = await mockStock(page);
  const link = '?tab=movements&itemId=3&warehouseId=4&locationId=5&from=2026-10-03&to=2026-10-07&direction=Out';
  await page.goto(`/inv/stock-query${link}`);
  await expect(rows(page)).toHaveCount(3);
  await expect(rows(page).first()).toContainText('ITEM · Bolt');
  await expect(rows(page)).toContainText(['Doc #3/1', 'Doc #5/1', 'Doc #7/1']);
  await expectFilters(page, { item: 'ITEM · Bolt', warehouse: 'WH · Main', location: 'A1 · Shelf', from: '2026-10-03', to: '2026-10-07', direction: '出庫' });
  expect(calls).toEqual(['movements?page=1&pageSize=20&itemId=3&warehouseId=4&locationId=5&from=2026-10-03&to=2026-10-07&direction=Out']);
  expect(search(page)).toBe(link);

  await chooseLanguage(page, 'en');
  await chooseTheme(page, 'dark');
  await expect(rows(page)).toHaveCount(3);
  expect(search(page)).toBe(link);
  await page.reload();
  await expect(page.getByRole('heading', { level: 1 })).toHaveText('Stock query');
  await expect(rows(page)).toHaveCount(3);
  await expect(page.getByLabel('From', { exact: false }).first()).toHaveValue('2026-10-03');
  expect(calls).toHaveLength(2);
});

test('INV-QRY-URL-006 a link to a later page opens that page', async ({ page }) => {
  const calls = await mockStock(page);
  await page.goto('/inv/stock-query?tab=movements&page=3&pageSize=10');
  await expect(activePage(page)).toHaveText('3');
  await expect(rows(page)).toContainText(['Doc #21/1', 'Doc #22/1', 'Doc #23/1', 'Doc #24/1', 'Doc #25/1', 'Doc #26/1']);
  await expect(rows(page)).toHaveCount(6);
  expect(calls).toEqual(['movements?page=3&pageSize=10']);
  expect(search(page)).toBe('?tab=movements&page=3&pageSize=10');
});

test('INV-QRY-URL-007 invalid values open the default query without an error', async ({ page }) => {
  const calls = await mockStock(page);
  await page.goto('/inv/stock-query?tab=movements&itemId=abc&warehouseId=0&locationId=5&from=2026-02-30&to=2026-10-99&direction=Both&page=-1&pageSize=7');
  await expect(rows(page)).toHaveCount(20);
  await expectFilters(page, NONE);
  await expect(page.locator('.stock-query nz-alert')).toHaveCount(0);
  await expect.poll(() => search(page)).toBe('?tab=movements');
  expect(calls).toEqual(['movements?page=1&pageSize=20']);
});

test('INV-QRY-URL-008 back and forward restore tabs, filters, pages and rows', async ({ page }) => {
  const calls = await mockStock(page);
  await page.goto('/inv/stock-query');
  await expect(rows(page)).toHaveCount(2);
  await page.getByTestId('inv-query-movements').click();
  await expect(rows(page)).toHaveCount(20);
  await page.locator('nz-table .ant-pagination-item').filter({ hasText: /^2$/ }).click();
  await expect(rows(page)).toHaveCount(6);
  await page.getByTestId('inv-query-item').selectOption({ label: 'ITEM · Bolt' });
  await page.getByTestId('inv-query-warehouse').selectOption({ label: 'WH · Main' });
  await page.getByRole('combobox', { name: '儲位' }).selectOption({ label: 'A1 · Shelf' });
  await page.getByLabel('截止日').fill('2026-10-09');
  await page.getByRole('combobox', { name: '方向' }).selectOption({ label: '出庫' });
  await page.getByTestId('inv-query-search').click();
  await expect(rows(page)).toHaveCount(5);
  await expect.poll(() => search(page)).toBe('?tab=movements&itemId=3&warehouseId=4&locationId=5&to=2026-10-09&direction=Out');
  expect(calls).toHaveLength(4);

  await page.goBack();
  await expect(rows(page)).toHaveCount(6);
  await expect(activePage(page)).toHaveText('2');
  await expectFilters(page, NONE);
  expect(search(page)).toBe('?tab=movements&page=2');
  await page.goBack();
  await expect(rows(page)).toHaveCount(20);
  await expect(activePage(page)).toHaveText('1');
  await page.goBack();
  await expect(rows(page)).toHaveCount(2);
  await expect(page.getByLabel('起始日')).toHaveCount(0);
  expect(search(page)).toBe('');
  for (const count of [20, 6, 5]) {
    await page.goForward();
    await expect(rows(page)).toHaveCount(count);
  }
  await expectFilters(page, { item: 'ITEM · Bolt', warehouse: 'WH · Main', location: 'A1 · Shelf', from: '', to: '2026-10-09', direction: '出庫' });
  // 每一步只查一次，還原的查詢與原來相同
  expect(calls).toEqual([calls[0], calls[1], calls[2], calls[3], calls[2], calls[1], calls[0], calls[1], calls[2], calls[3]]);
});

test('INV-QRY-URL-009 switching company clears its filters without adding a history entry', async ({ page }) => {
  const calls = await mockStock(page);
  await page.goto('/inv/stock-query?tab=movements&itemId=3&warehouseId=4&from=2026-10-03');
  await expect(rows(page)).toHaveCount(12);
  const entries = await page.evaluate(() => history.length);
  await page.getByTestId('layout-company-select').click();
  await page.locator('nz-option-item', { hasText: 'HK01 Hong Kong' }).click();
  await expect.poll(() => search(page)).toBe('?tab=movements&from=2026-10-03');
  await expect(rows(page)).toHaveCount(20);
  await expectFilters(page, { ...NONE, from: '2026-10-03' });
  expect(calls.at(-1)).toBe('movements?page=1&pageSize=20&from=2026-10-03');
  expect(await page.evaluate(() => history.length)).toBe(entries);
});

test('INV-QRY-URL-010 paging with inverted dates keeps the page, the dates and the URL', async ({ page }) => {
  const calls = await mockStock(page);
  await page.goto('/inv/stock-query?tab=movements');
  await expect(rows(page)).toHaveCount(20);
  await page.getByLabel('起始日').fill('2026-10-13');
  await page.getByLabel('截止日').fill('2026-10-01');
  await page.locator('nz-table .ant-pagination-item').filter({ hasText: /^2$/ }).click();
  await expect(page.locator('#inv-query-date-error')).toHaveText('截止日不可早於起始日。');
  await expect(page.getByLabel('截止日')).toBeFocused();
  await expect(activePage(page)).toHaveText('1');
  await expect(rows(page)).toHaveCount(20);
  await expect(page.getByLabel('起始日')).toHaveValue('2026-10-13');
  expect(search(page)).toBe('?tab=movements');
  expect(calls).toHaveLength(1);

  await page.getByLabel('截止日').fill('');
  await page.getByLabel('起始日').fill('');
  await page.locator('nz-table .ant-pagination-item').filter({ hasText: /^2$/ }).click();
  await expect(rows(page)).toHaveCount(6);
  await expect(page.locator('#inv-query-date-error')).toHaveCount(0);
  expect(search(page)).toBe('?tab=movements&page=2');
  expect(calls.at(-1)).toBe('movements?page=2&pageSize=20');
});
