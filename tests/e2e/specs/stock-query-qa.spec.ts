import { E2E_AUTHORIZATION, chooseLanguage, chooseTheme, expect, test } from '../support/fixtures';

const OUT = '../../tests/qa/INV/screenshots';
const balance = { itemId: 3, warehouseId: 4, locationId: null, quantity: 12.5 };

for (const theme of ['light', 'dark'] as const) {
  test(`INV-QRY-QA-001 inventory view ${theme}`, async ({ page, pageErrors }) => {
    pageErrors.allow(/Failed to load resource: the server responded with a status of 500/);
    pageErrors.allowApi5xx(/\/api\/v1\/inv\/balances\?/, 500);
    let mode: 'normal' | 'empty' | 'filtered' | 'server' = 'normal';
    await page.route('**/api/v1/md/items?**', route => route.fulfill({ json: { items: [
      { id: 3, code: 'ITEM', name: 'Bolt', isActive: true },
      { id: 6, code: 'SPARE', name: 'Spare', isActive: true }], totalCount: 2 } }));
    await page.route('**/api/v1/md/warehouses?**', route => route.fulfill({ json: { items: [
      { id: 4, code: 'WH', name: 'Main', isActive: true }], totalCount: 1 } }));
    await page.route('**/api/v1/inv/balances?**', route => mode === 'server'
      ? route.fulfill({ status: 500, json: { errorCode: 'COMMON.SERVER.ERROR', traceId: '00-qa-stock-01' } })
      : route.fulfill({ json: { items: mode === 'normal' ? [balance] : [], totalCount: mode === 'normal' ? 1 : 0 } }));
    await page.route('**/api/v1/inv/movements?**', route => route.fulfill({ json: { items: [], totalCount: 0 } }));
    await page.goto('/inv/stock-query');
    if (theme === 'dark') await chooseTheme(page, 'dark');
    const table = page.getByTestId('inv-query-table');
    await expect(table).toContainText('ITEM · Bolt');
    await page.screenshot({ path: `${OUT}/5.1-normal-${theme}-zh-Hant.png`, fullPage: true });
    mode = 'empty'; await page.getByTestId('inv-query-search').click();
    await expect(table).toContainText('沒有庫存記錄');
    await page.screenshot({ path: `${OUT}/5.1-empty-${theme}-zh-Hant.png`, fullPage: true });
    mode = 'filtered'; await page.getByTestId('inv-query-item').selectOption({ label: 'SPARE · Spare' });
    await page.getByTestId('inv-query-search').click();
    await expect(table).toContainText('沒有符合條件的庫存記錄');
    await page.screenshot({ path: `${OUT}/5.1-no-results-${theme}-zh-Hant.png`, fullPage: true });
    mode = 'server'; await page.getByTestId('inv-query-search').click();
    await expect(page.locator('nz-alert')).toContainText('00-qa-stock-01');
    await page.screenshot({ path: `${OUT}/5.1-error500-${theme}-zh-Hant.png`, fullPage: true });
    mode = 'normal'; await page.getByTestId('inv-query-item').selectOption({ label: '全部物料' });
    await page.getByTestId('inv-query-search').click();
    await expect(table).toContainText('ITEM · Bolt');
    await page.getByTestId('inv-query-movements').click();
    await page.getByLabel('起始日').fill('2026-10-13');
    await page.getByLabel('截止日').fill('2026-10-01');
    await page.getByTestId('inv-query-search').click();
    await expect(page.locator('nz-alert')).toContainText('截止日不可早於起始日');
    await expect(page.locator('#inv-query-date-error')).toContainText('截止日不可早於起始日');
    await expect(page.getByLabel('截止日')).toBeFocused();
    await expect(table).not.toContainText('讀取庫存失敗');
    await page.screenshot({ path: `${OUT}/5.1-validation-${theme}-zh-Hant.png`, fullPage: true });
    if (theme === 'light') {
      await page.goto('/inv/stock-query'); await expect(table).toContainText('ITEM · Bolt');
      await chooseLanguage(page, 'zh-Hans');
      await page.screenshot({ path: `${OUT}/5.1-normal-light-zh-Hans.png`, fullPage: true });
      await chooseLanguage(page, 'en');
      await page.screenshot({ path: `${OUT}/5.1-normal-light-en.png`, fullPage: true });
    }
  });
}

test.describe('INV-QRY-QA-002 unauthorized inventory view', () => {
  test.use({ authorization: { ...E2E_AUTHORIZATION, isFullAccess: false, permissions: [] } });
  test('shows access denied in both themes', async ({ page }) => {
    await page.goto('/inv/stock-query');
    await expect(page.getByTestId('error-page-403')).toBeVisible();
    await page.screenshot({ path: `${OUT}/5.1-forbidden-light-zh-Hant.png`, fullPage: true });
    await chooseTheme(page, 'dark');
    await page.screenshot({ path: `${OUT}/5.1-forbidden-dark-zh-Hant.png`, fullPage: true });
  });
});

test('INV-QRY-QA-003 MD reference failure retains traceId', async ({ page, pageErrors }) => {
  pageErrors.allow(/Failed to load resource: the server responded with a status of 500/);
  pageErrors.allowApi5xx(/\/api\/v1\/md\/items\?/, 500);
  await page.route('**/api/v1/md/items?**', route => route.fulfill({ status: 500,
    json: { errorCode: 'COMMON.SERVER.ERROR', traceId: '00-qa-stock-md-01' } }));
  await page.route('**/api/v1/md/warehouses?**', route => route.fulfill({ json: { items: [], totalCount: 0 } }));
  await page.route('**/api/v1/inv/balances?**', route => route.fulfill({ json: { items: [], totalCount: 0 } }));
  await page.goto('/inv/stock-query');
  await expect(page.locator('nz-alert')).toContainText('00-qa-stock-md-01');
});
