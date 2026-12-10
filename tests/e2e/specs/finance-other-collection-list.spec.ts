import { mkdir } from 'node:fs/promises';
import type { Page } from '@playwright/test';
import { chooseLanguage, chooseTheme, expect, test } from '../support/fixtures';

const PATH = '/ar/other-collections';
const collection = { id: 7, documentNo: 'OC2026120007', payerDescription: 'Scrap buyer', businessDate: '2026-12-10',
  currency: 'TWD', amount: 'AMOUNT', incomeCategoryId: 3, incomeCategoryCode: 'MISCINC', incomeCategoryName: 'Misc income',
  bankAccountId: 9, bankAccountCode: 'BANK', bankAccountName: 'Cash', bankReference: 'DEP-7', status: 'Draft', version: 1,
  journalId: null };
const rowJson = JSON.stringify(collection).replace('"AMOUNT"', '999999999999999.9999');
const map = { incomeCategoryId: 3, incomeCategoryCode: 'MISCINC', incomeCategoryName: 'Misc income',
  incomeCategoryActive: true, configured: false, version: 0, incomeAccount: null };
async function capture(page: Page, name: string): Promise<void> {
  const directory = '../../tests/qa/FI/screenshots';
  await mkdir(directory, { recursive: true });
  await page.screenshot({ path: `${directory}/6.4-${name}.png`, fullPage: true, animations: 'disabled' });
}

test('FI-OC-UI-101 list, mapping reason and exact saved amount in three languages and both themes', async ({ page }) => {
  const reads: string[] = [];
  await page.route('**/api/v1/ar/other-collections**', route => {
    reads.push(route.request().method());
    return route.fulfill({ contentType: 'application/json', body: `{"items":[${rowJson}],"totalCount":1,"page":1,"pageSize":20}` });
  });
  await page.route('**/api/v1/gl/other-collection-account-map', route => route.fulfill({ json: { items: [map] } }));
  await page.goto(PATH);
  await expect(page.getByTestId('fi-oc-row-7')).toBeVisible();
  await expect(page.getByTestId('fi-oc-row-7')).toContainText('999,999,999,999,999.9999 TWD');
  await expect(page.getByTestId('fi-oc-map-7')).toContainText('缺少收入科目對照');
  await expect(page.locator('erp-other-collection-page .hint')).toContainText('不核銷銷售發票');
  await capture(page, 'normal-light-zh-Hant');
  await chooseTheme(page, 'dark'); await capture(page, 'normal-dark-zh-Hant');
  await chooseLanguage(page, 'en');
  await expect(page.getByTestId('fi-oc-map-7')).toContainText('Missing income account');
  await capture(page, 'normal-dark-en');
  await chooseTheme(page, 'light'); await capture(page, 'normal-light-en');
  await chooseLanguage(page, 'zh-Hans');
  await expect(page.getByTestId('fi-oc-map-7')).toContainText('缺少收入科目对照');
  await capture(page, 'normal-light-zh-Hans');
  await chooseTheme(page, 'dark'); await capture(page, 'normal-dark-zh-Hans');
  expect(reads.every(method => method === 'GET')).toBe(true);
  expect(await page.evaluate(() => document.documentElement.scrollWidth <= document.documentElement.clientWidth)).toBe(true);
});

test('FI-OC-UI-102 empty, search-empty, error and retry keep read feedback honest', async ({ page, pageErrors }) => {
  let fail = false;
  let reads = 0;
  pageErrors.allowApi5xx(/\/api\/v1\/ar\/other-collections/, 500);
  pageErrors.allow(/^console: Failed to load resource: the server responded with a status of 500/);
  await page.route('**/api/v1/ar/other-collections**', route => {
    reads++;
    if (fail) return route.fulfill({ status: 500, json: { status: 500, traceId: 'oc-trace-1' } });
    return route.fulfill({ json: { items: [], totalCount: 0, page: 1, pageSize: 20 } });
  });
  await page.route('**/api/v1/gl/other-collection-account-map', route => route.fulfill({ json: { items: [] } }));
  await page.goto(PATH);
  await expect(page.getByTestId('fi-oc-table')).toContainText('尚無其他收款');
  await capture(page, 'empty-light-zh-Hant');
  await chooseTheme(page, 'dark'); await capture(page, 'empty-dark-zh-Hant');
  await page.getByTestId('fi-oc-keyword').fill('none'); await page.getByTestId('fi-oc-search').click();
  await expect(page.getByTestId('fi-oc-table')).toContainText('沒有符合條件');
  await capture(page, 'search-empty-dark-zh-Hant');
  await chooseTheme(page, 'light'); await capture(page, 'search-empty-light-zh-Hant');
  await page.getByTestId('fi-oc-from').fill('2026-11-30'); await page.getByTestId('fi-oc-to').fill('2026-11-01');
  const before = reads;
  await page.getByTestId('fi-oc-search').click();
  await expect(page.getByTestId('fi-oc-range-error')).toBeVisible();
  expect(reads).toBe(before);
  await capture(page, 'range-error-light-zh-Hant');
  await chooseTheme(page, 'dark'); await capture(page, 'range-error-dark-zh-Hant');
  await page.getByTestId('fi-oc-reset').click();
  fail = true;
  await page.getByTestId('fi-oc-search').click();
  await expect(page.getByTestId('fi-oc-error')).toContainText('oc-trace-1');
  await capture(page, 'server-error-dark-zh-Hant');
  await chooseTheme(page, 'light'); await capture(page, 'server-error-light-zh-Hant');
  fail = false;
  await page.getByTestId('fi-oc-retry').click();
  await expect(page.getByTestId('fi-oc-table')).toContainText('尚無其他收款');
  await expect(page.getByTestId('fi-oc-error')).toHaveCount(0);
});
