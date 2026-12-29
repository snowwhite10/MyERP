import type { Page } from '@playwright/test';
import { chooseLanguage, chooseTheme, expect, test } from '../support/fixtures';
import { mockInventoryOptions } from '../support/inventory-selection';

const LINK = '?keyword=BOLT&warehouseId=3&lowOnly=true&sort=-shortage';
/** 26 筆門檻：奇數為 WH 的 BOLT，偶數為 W2 的 NUT；編號 13 起為低量，短缺量等於編號。 */
const thresholds = Array.from({ length: 26 }, (_, index) => {
  const id = index + 1; const bolt = id % 2 === 1; const isLow = id >= 13; const code = String(id).padStart(2, '0');
  return { id, itemId: id, itemCode: `${bolt ? 'BOLT' : 'NUT'}${code}`, itemName: `Part ${code}`, itemActive: true,
    warehouseId: bolt ? 3 : 6, warehouseCode: bolt ? 'WH' : 'W2', warehouseName: bolt ? 'Main' : 'Second', warehouseActive: true,
    minimumQuantity: 50, onHand: isLow ? 50 - id : 60, isLow, shortage: isLow ? id : 0, version: 1 };
});

/** 按請求參數真正篩選、排序及分頁；回傳收到的門檻查詢。 */
async function mockThresholds(page: Page): Promise<string[]> {
  const calls: string[] = [];
  await mockInventoryOptions(page, { items: [], warehouses: [{ id: 3, code: 'WH', name: 'Main' }, { id: 6, code: 'W2', name: 'Second' }] });
  await page.route('**/api/v1/inv/safety-stock-thresholds?**', route => {
    const query = new URL(route.request().url()).searchParams; calls.push(String(query));
    const sort = query.get('sort')!; const sign = sort.startsWith('-') ? -1 : 1;
    const found = thresholds.filter(row => row.itemCode.includes(query.get('keyword') ?? '')
      && (!query.get('warehouseId') || row.warehouseId === Number(query.get('warehouseId'))) && (query.get('lowOnly') !== 'true' || row.isLow))
      .sort((a, b) => sign * (sort.endsWith('shortage') ? a.shortage - b.shortage : a.itemCode.localeCompare(b.itemCode)));
    const size = Number(query.get('pageSize')); const start = (Number(query.get('page')) - 1) * size;
    return route.fulfill({ json: { items: found.slice(start, start + size), totalCount: found.length, page: Number(query.get('page')),
      pageSize: size, queriedAt: '2026-10-16T20:00:00' } });
  });
  return calls;
}
const rows = (page: Page) => page.getByTestId('inv-safety-table').locator('tbody tr.ant-table-row');
const activePage = (page: Page) => page.locator('nz-table .ant-pagination-item-active');
const pageTwo = (page: Page) => page.locator('nz-table .ant-pagination-item').filter({ hasText: /^2$/ });
const search = (page: Page) => new URL(page.url()).search;
async function expectFilters(page: Page, keyword: string, warehouse: string, lowOnly: boolean, sort: string): Promise<void> {
  await expect(page.getByTestId('inv-safety-keyword')).toHaveValue(keyword);
  await expect(page.getByTestId('inv-safety-warehouse')).toHaveText(warehouse);
  await expect(page.getByTestId('inv-safety-low-only')).toBeChecked({ checked: lowOnly });
  await expect(page.getByTestId('inv-safety-sort')).toHaveValue(sort);
}

test('INV-SAF-URL-008 a shared link shows the same filters, warehouse name and rows', async ({ page }) => {
  const calls = await mockThresholds(page);
  await page.goto(`/inv/safety-stock${LINK}`);
  await expect(rows(page)).toHaveCount(7);
  await expect(rows(page)).toContainText(['BOLT25', 'BOLT23', 'BOLT21', 'BOLT19', 'BOLT17', 'BOLT15', 'BOLT13']);
  await expectFilters(page, 'BOLT', 'WH · Main', true, '-shortage');
  expect(calls).toEqual(['page=1&pageSize=20&lowOnly=true&keyword=BOLT&warehouseId=3&sort=-shortage']);
  expect(search(page)).toBe(LINK);

  await chooseLanguage(page, 'en');
  await chooseTheme(page, 'dark');
  expect(search(page)).toBe(LINK);
  await page.reload();
  await expect(page.getByRole('heading', { level: 1 })).toHaveText('Safety stock');
  await expect(rows(page)).toHaveCount(7);
  await expectFilters(page, 'BOLT', 'WH · Main', true, '-shortage');
  expect(calls).toHaveLength(2);
});

test('INV-SAF-URL-008 a link to a later page opens that page', async ({ page }) => {
  const calls = await mockThresholds(page);
  await page.goto('/inv/safety-stock?page=3&pageSize=10');
  await expect(activePage(page)).toHaveText('3');
  await expect(rows(page)).toContainText(['NUT16', 'NUT18', 'NUT20', 'NUT22', 'NUT24', 'NUT26']);
  await expect(rows(page)).toHaveCount(6);
  expect(calls).toEqual(['page=3&pageSize=10&lowOnly=false&sort=itemCode']);
  expect(search(page)).toBe('?page=3&pageSize=10');
});

test('INV-SAF-URL-009 invalid values open the default query without an error', async ({ page }) => {
  const calls = await mockThresholds(page);
  await page.goto('/inv/safety-stock?keyword=%20&warehouseId=abc&lowOnly=yes&sort=price&page=-1&pageSize=7');
  await expect(rows(page)).toHaveCount(20);
  await expectFilters(page, '', '全部倉庫', false, 'itemCode');
  await expect(page.getByTestId('inv-safety-error')).toHaveCount(0);
  await expect.poll(() => search(page)).toBe('');
  expect(calls).toEqual(['page=1&pageSize=20&lowOnly=false&sort=itemCode']);
});

test('INV-SAF-URL-010 back and forward restore filters, pages and rows', async ({ page }) => {
  const calls = await mockThresholds(page);
  await page.goto('/inv/safety-stock');
  await expect(rows(page)).toHaveCount(20);
  await pageTwo(page).click();
  await expect(rows(page)).toHaveCount(6);
  await page.getByTestId('inv-safety-keyword').fill('BOLT');
  await page.getByTestId('inv-safety-keyword').press('Enter');
  await expect(rows(page)).toHaveCount(13);
  await page.getByTestId('inv-safety-warehouse').click();
  await page.getByTestId('erp-select-row-3').click();
  await page.getByTestId('erp-select-confirm').click();
  await expect.poll(() => search(page)).toBe('?keyword=BOLT&warehouseId=3');
  await page.getByTestId('inv-safety-low-only').check();
  await expect(rows(page)).toHaveCount(7);
  expect(calls).toHaveLength(5);

  await page.goBack();
  await expect(rows(page)).toHaveCount(13);
  await expectFilters(page, 'BOLT', 'WH · Main', false, 'itemCode');
  await page.goBack();
  await expectFilters(page, 'BOLT', '全部倉庫', false, 'itemCode');
  await page.goBack();
  await expect(rows(page)).toHaveCount(6);
  await expect(activePage(page)).toHaveText('2');
  await expectFilters(page, '', '全部倉庫', false, 'itemCode');
  await page.goBack();
  await expect(rows(page)).toHaveCount(20);
  await expect(activePage(page)).toHaveText('1');
  expect(search(page)).toBe('');
  expect(calls).toHaveLength(9);
  for (const [step, query] of ['?page=2', '?keyword=BOLT', '?keyword=BOLT&warehouseId=3', '?keyword=BOLT&warehouseId=3&lowOnly=true'].entries()) {
    await page.goForward();
    await expect.poll(() => search(page)).toBe(query);
    // 瀏覽器網址在 Router 以 setTimeout 處理 popstate 之前就已改變；等頁面送出這一步的查詢再前進，負載高時才不會疊在一起。
    await expect.poll(() => calls.length).toBe(10 + step);
  }
  await expect(rows(page)).toHaveCount(7);
  await expectFilters(page, 'BOLT', 'WH · Main', true, 'itemCode');
  // 每一步只查一次，還原的查詢與原來相同
  expect(calls).toEqual([0, 1, 2, 3, 4, 3, 2, 1, 0, 1, 2, 3, 4].map(index => calls[index]));
});

test('INV-SAF-URL-011 switching company clears its filters without adding a history entry', async ({ page }) => {
  const calls = await mockThresholds(page);
  await page.goto(`/inv/safety-stock${LINK}`);
  await expect(rows(page)).toHaveCount(7);
  const entries = await page.evaluate(() => history.length);
  await page.getByTestId('layout-company-select').click();
  await page.locator('nz-option-item', { hasText: 'HK01 Hong Kong' }).click();
  await expect.poll(() => search(page)).toBe('?sort=-shortage');
  await expect(rows(page)).toHaveCount(20);
  await expectFilters(page, '', '全部倉庫', false, '-shortage');
  expect(calls.at(-1)).toBe('page=1&pageSize=20&lowOnly=false&sort=-shortage');
  expect(await page.evaluate(() => history.length)).toBe(entries);
});

test('INV-SAF-URL-012 a server error on a later page stays visible and retries that page', async ({ page, pageErrors }) => {
  pageErrors.allow(/Failed to load resource: the server responded with a status of 500/);
  pageErrors.allowApi5xx(/\/api\/v1\/inv\/safety-stock-thresholds(?:\?.*)?$/, 500);
  const calls = await mockThresholds(page);
  await page.goto('/inv/safety-stock');
  await expect(rows(page)).toHaveCount(20);
  let failures = 0;
  await page.route('**/api/v1/inv/safety-stock-thresholds?**', route => {
    if (failures++) return route.fallback();
    return route.fulfill({ status: 500, json: { errorCode: 'COMMON.SERVER.ERROR', traceId: 'trace-page-2' } });
  });
  await pageTwo(page).click();
  await expect(page.getByTestId('inv-safety-error')).toBeVisible();
  await expect(page.getByTestId('inv-safety-page')).toContainText('trace-page-2');
  expect(search(page)).toBe('?page=2');
  await page.getByRole('button', { name: '重試' }).click();
  await expect(rows(page)).toHaveCount(6);
  await expect(activePage(page)).toHaveText('2');
  await expect(page.getByTestId('inv-safety-error')).toHaveCount(0);
  expect(calls.at(-1)).toBe('page=2&pageSize=20&lowOnly=false&sort=itemCode');
  expect(failures).toBe(2);
});

test('INV-SAF-URL-007 a long pasted keyword is searched once and stays restorable', async ({ page }) => {
  const calls = await mockThresholds(page);
  await page.goto('/inv/safety-stock');
  await expect(rows(page)).toHaveCount(20);
  await page.getByTestId('inv-safety-keyword').focus();
  await page.keyboard.insertText('K'.repeat(101));
  await page.keyboard.press('Enter');
  await expect(page.getByTestId('inv-safety-table')).toContainText('目前條件沒有符合的門檻');
  await expect.poll(() => search(page)).toBe(`?keyword=${'K'.repeat(100)}`);
  await expect(page.getByTestId('inv-safety-keyword')).toHaveValue('K'.repeat(100));
  expect(calls).toEqual([calls[0], `page=1&pageSize=20&lowOnly=false&keyword=${'K'.repeat(100)}&sort=itemCode`]);
});

test('INV-SAF-URL-013 a page beyond the results opens the last page instead of claiming no results', async ({ page }) => {
  const calls = await mockThresholds(page);
  await page.goto('/inv/safety-stock?page=9');
  await expect(rows(page)).toHaveCount(6);
  await expect(activePage(page)).toHaveText('2');
  await expect.poll(() => search(page)).toBe('?page=2');
  expect(calls).toHaveLength(2);

  // 輸入關鍵字未按查詢就換頁：結果只有一頁，須顯示該頁而不是「沒有符合」
  await page.goto('/inv/safety-stock');
  await expect(rows(page)).toHaveCount(20);
  await page.getByTestId('inv-safety-keyword').fill('BOLT');
  await pageTwo(page).click();
  await expect(rows(page)).toHaveCount(13);
  await expect(activePage(page)).toHaveText('1');
  await expect.poll(() => search(page)).toBe('?keyword=BOLT');
  await expect(page.getByTestId('inv-safety-table')).not.toContainText('目前條件沒有符合的門檻');
  await page.goBack();
  await expect(rows(page)).toHaveCount(20);
  await expectFilters(page, '', '全部倉庫', false, 'itemCode');
});
