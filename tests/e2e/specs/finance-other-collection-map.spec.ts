import { mkdir } from 'node:fs/promises';
import type { Page } from '@playwright/test';
import { chooseLanguage, chooseTheme, expect, test } from '../support/fixtures';

// WU-FI-007c3 Other Collection Income Account Maintenance (6.35) against a stateful mock of
// /api/v1/gl/other-collection-account-map: every screen message is checked against the mock's saved rows.
const PATH = '/ar/other-collections';
type Account = { id: number; code: string; name: string; isActive: boolean; isPostable: boolean; isUsable: boolean };
type MapRow = { incomeCategoryId: number; incomeCategoryCode: string; incomeCategoryName: string; incomeCategoryActive: boolean;
  configured: boolean; version: number; incomeAccount: Account | null };
const ACCOUNTS: Record<string, Account> = {
  '4101': { id: 41, code: '4101', name: 'Other income', isActive: true, isPostable: true, isUsable: true },
  '4102': { id: 42, code: '4102', name: 'Rent income', isActive: true, isPostable: true, isUsable: true },
};
const collection = { id: 7, documentNo: 'OC2026120007', payerDescription: 'Scrap buyer', businessDate: '2026-12-10',
  currency: 'TWD', amount: '1250.5', incomeCategoryId: 3, incomeCategoryCode: 'MISCINC', incomeCategoryName: 'Misc income',
  bankAccountId: 9, bankAccountCode: 'BANK', bankAccountName: 'Cash', bankReference: 'DEP-7', status: 'Draft', version: 1,
  journalId: null };
const initialRows = (): MapRow[] => [
  { incomeCategoryId: 3, incomeCategoryCode: 'MISCINC', incomeCategoryName: 'Misc income', incomeCategoryActive: true,
    configured: false, version: 0, incomeAccount: null },
  { incomeCategoryId: 4, incomeCategoryCode: 'RENT', incomeCategoryName: 'Rent income', incomeCategoryActive: true,
    configured: true, version: 2, incomeAccount: ACCOUNTS['4102'] },
  { incomeCategoryId: 5, incomeCategoryCode: 'OLD', incomeCategoryName: 'Old income', incomeCategoryActive: false,
    configured: true, version: 1, incomeAccount: ACCOUNTS['4101'] },
];
async function capture(page: Page, name: string): Promise<void> {
  const directory = '../../tests/qa/FI/screenshots';
  await mkdir(directory, { recursive: true });
  await page.screenshot({ path: `${directory}/6.35-${name}.png`, fullPage: true, animations: 'disabled' });
}
async function mockApi(page: Page, rows: MapRow[], options: { failNextPut?: boolean; failRead?: () => boolean } = {}) {
  const puts: { id: number; body: { version: number; incomeAccountCode: string } }[] = [];
  await page.route('**/api/v1/ar/other-collections**', route => route.fulfill({ json: { items: [collection], totalCount: 1, page: 1, pageSize: 20 } }));
  await page.route('**/api/v1/gl/other-collection-account-map**', route => {
    const request = route.request();
    if (request.method() === 'GET') {
      if (options.failRead?.()) return route.fulfill({ status: 500, json: { status: 500, traceId: 'oc-map-read' } });
      return route.fulfill({ json: { items: rows } });
    }
    const id = Number(request.url().split('/').pop());
    const body = request.postDataJSON() as { version: number; incomeAccountCode: string };
    puts.push({ id, body });
    if (options.failNextPut) { options.failNextPut = false; return route.fulfill({ status: 500, json: { status: 500, traceId: 'oc-map-trace' } }); }
    const row = rows.find(item => item.incomeCategoryId === id)!;
    if (body.version !== row.version) return route.fulfill({ status: 409, json: { errorCode: 'FI.OTHER_COLLECTION_MAP.VERSION_CONFLICT' } });
    const account = ACCOUNTS[body.incomeAccountCode];
    if (!account) return route.fulfill({ status: 422, json: { errorCode: 'FI.OTHER_COLLECTION_MAP.ACCOUNT_INVALID',
      reason: body.incomeAccountCode === '1131' ? 'FI.OTHER_COLLECTION_MAP.NOT_REVENUE_ACCOUNT' : 'MD.ACCOUNT.NOT_FOUND', field: 'incomeAccountCode' } });
    if (row.incomeAccount?.id === account.id) return route.fulfill({ json: { changed: false, row } });
    Object.assign(row, { configured: true, version: row.version + 1, incomeAccount: account });
    return route.fulfill({ json: { changed: true, row } });
  });
  return puts;
}

test('FI-OC-MAP-UI-101 sets up, rejects a non-revenue account, reports unchanged and conflict, matching the saved rows', async ({ page, pageErrors }) => {
  pageErrors.allowApi5xx(/\/api\/v1\/gl\/other-collection-account-map/, 500);
  pageErrors.allow(/^console: Failed to load resource: the server responded with a status of (409|422|500)/);
  const rows = initialRows();
  const options = { failNextPut: false };
  const puts = await mockApi(page, rows, options);
  await page.goto(PATH);
  await expect(page.getByTestId('fi-oc-map-7')).toContainText('缺少收入科目對照');
  await page.getByTestId('fi-oc-manage-map').click();
  const panel = page.getByTestId('fi-oc-map-panel');
  await expect(panel).toContainText('其他收款收入科目對照');
  await expect(page.getByTestId('fi-oc-map-row-4')).toContainText('4102 · Rent income');
  await expect(page.getByTestId('fi-oc-map-row-5')).toContainText('收入類別已停用');
  await capture(page, 'normal-light-zh-Hant');
  await chooseTheme(page, 'dark'); await capture(page, 'normal-dark-zh-Hant');

  // 422: a receivable account is refused next to the field, input kept, nothing saved.
  await page.getByTestId('fi-oc-map-edit-3').click();
  await expect(page.getByTestId('fi-oc-map-code')).toBeFocused();
  await page.getByTestId('fi-oc-map-code').fill('1131');
  await page.getByTestId('fi-oc-map-save').click();
  await expect(page.getByTestId('fi-oc-map-code-error')).toContainText('不是收入科目');
  await expect(page.getByTestId('fi-oc-map-code')).toHaveValue('1131');
  expect(rows[0].configured).toBe(false);
  await capture(page, 'account-invalid-dark-zh-Hant');
  await chooseTheme(page, 'light'); await capture(page, 'account-invalid-light-zh-Hant');

  // 500 keeps input and shows the trace ID; retry succeeds and the list column follows the saved account.
  options.failNextPut = true;
  await page.getByTestId('fi-oc-map-code').fill(' 4101 ');
  await page.getByTestId('fi-oc-map-save').click();
  await expect(page.getByTestId('fi-oc-map-error')).toContainText('oc-map-trace');
  await expect(page.getByTestId('fi-oc-map-code')).toHaveValue(' 4101 ');
  await capture(page, 'server-error-light-zh-Hant');
  await chooseTheme(page, 'dark'); await capture(page, 'server-error-dark-zh-Hant');
  await chooseTheme(page, 'light');
  await page.getByTestId('fi-oc-map-save').click();
  await expect(page.getByTestId('fi-oc-map-notice')).toContainText('MISCINC · Misc income 的收入科目已儲存為 4101');
  await expect(page.locator('[data-testid="fi-oc-map-notice"] .ant-alert-success')).toBeVisible();
  expect(rows[0]).toMatchObject({ configured: true, version: 1, incomeAccount: { code: '4101' } });
  expect(puts.at(-1)).toEqual({ id: 3, body: { version: 0, incomeAccountCode: '4101' } });
  await expect(page.getByTestId('fi-oc-map-row-3')).toContainText('4101 · Other income');
  await expect(page.getByTestId('fi-oc-map-row-3')).toContainText('可供過帳');
  await expect(page.getByTestId('fi-oc-map-7')).toContainText('可供過帳');
  await capture(page, 'saved-light-zh-Hant');
  await chooseTheme(page, 'dark'); await capture(page, 'saved-dark-zh-Hant');

  // Same account again: warning, version kept.
  await page.getByTestId('fi-oc-map-edit-4').click();
  await page.getByTestId('fi-oc-map-save').click();
  await expect(page.getByTestId('fi-oc-map-notice')).toContainText('沒有變更：RENT · Rent income 已使用 4102');
  await expect(page.locator('[data-testid="fi-oc-map-notice"] .ant-alert-warning')).toBeVisible();
  expect(rows[1].version).toBe(2);
  await capture(page, 'unchanged-dark-zh-Hant');

  // Another user saves first: 409 closes the form and the re-read shows their account.
  await page.getByTestId('fi-oc-map-edit-4').click();
  Object.assign(rows[1], { version: 3, incomeAccount: ACCOUNTS['4101'] });
  await page.getByTestId('fi-oc-map-code').fill('4102');
  await page.getByTestId('fi-oc-map-save').click();
  await expect(page.getByTestId('fi-oc-map-error')).toContainText('其他人已修改這個科目對照');
  await expect(page.getByTestId('fi-oc-map-code')).toHaveCount(0);
  await expect(page.getByTestId('fi-oc-map-row-4')).toContainText('4101 · Other income');
  await capture(page, 'conflict-dark-zh-Hant');

  await chooseLanguage(page, 'en');
  await expect(panel).toContainText('Other collection income accounts');
  await expect(page.getByTestId('fi-oc-map-error')).toContainText('Another user changed this account mapping');
  await capture(page, 'conflict-dark-en');
  await chooseTheme(page, 'light'); await capture(page, 'conflict-light-en');
  await chooseLanguage(page, 'zh-Hans');
  await expect(panel).toContainText('其他收款收入科目对照');
  await capture(page, 'conflict-light-zh-Hans');
  await chooseTheme(page, 'dark'); await capture(page, 'conflict-dark-zh-Hans');
  expect(await page.evaluate(() => document.documentElement.scrollWidth <= document.documentElement.clientWidth)).toBe(true);
});

test('FI-OC-MAP-UI-102 empty and failed map reads are distinct; failed offers a working reload', async ({ page, pageErrors }) => {
  pageErrors.allowApi5xx(/\/api\/v1\/gl\/other-collection-account-map/, 500);
  pageErrors.allow(/^console: Failed to load resource: the server responded with a status of 500/);
  let fail = true;
  await mockApi(page, [], { failRead: () => fail });
  await page.goto(PATH);
  await page.getByTestId('fi-oc-manage-map').click();
  await expect(page.getByTestId('fi-oc-map-failed')).toContainText('無法載入收入類別');
  await expect(page.getByTestId('fi-oc-map-failed')).toContainText('oc-map-read');
  await expect(page.getByTestId('fi-oc-map-empty')).toHaveCount(0);
  await capture(page, 'load-failed-light-zh-Hant');
  await chooseTheme(page, 'dark'); await capture(page, 'load-failed-dark-zh-Hant');
  fail = false;
  await page.getByTestId('fi-oc-map-reload').click();
  await expect(page.getByTestId('fi-oc-map-empty')).toContainText('找不到收入類別');
  await expect(page.getByTestId('fi-oc-map-failed')).toHaveCount(0);
  await capture(page, 'empty-dark-zh-Hant');
  await chooseTheme(page, 'light'); await capture(page, 'empty-light-zh-Hant');
});
