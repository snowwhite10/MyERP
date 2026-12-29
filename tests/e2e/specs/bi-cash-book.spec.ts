import type { Page, Route } from '@playwright/test';
import { readFile } from 'node:fs/promises';
import { chooseLanguage, chooseTheme, E2E_AUTHORIZATION, expect, test } from '../support/fixtures';

// REQ_F4116.4.1 interface 6.12 Cash & Bank Report; API responses are mocked (page.route), so every message is checked
// against the requests and rows behind it. Screenshots are for UX review.
const SHOTS = '../qa/BI/screenshots';
const API = '**/api/v1/bi/reports/cash-book**';
const BASE = '/api/v1/bi/reports/cash-book';
const RANGE = 'fundAccountId=7&from=2026-12-01&through=2026-12-31';
type Lang = 'zh-Hant' | 'zh-Hans' | 'en';

test.setTimeout(120_000); // each state is captured in two or three languages and both themes

const ids = (from: number, count: number) => Array.from({ length: count }, (_, i) => from + i);
const line = (id: number) => `{"journalLineId":${id},"journalId":${500 + id},"businessDate":"2026-12-02","postedAt":"2026-12-02T10:00:00",`
  + `"sourceModule":"FI","sourceType":"${id % 2 ? 'OtherCollection' : 'OtherPayment'}","sourceId":${id},"documentNo":"${id % 2 ? 'OC' : 'OP'}20261200${id}",`
  + `"accountCode":"1102","debit":${id % 2 ? '1250.5000' : '0.0000'},"credit":${id % 2 ? '0.0000' : '1300.7500'},"runningBalance":${id === 2 ? '-49.7500' : '1500.2500'}}`;
const book = (list: number[], o: { page?: number; total?: number; next?: string; closing?: string } = {}) =>
  `{"companyId":1,"fundAccountId":7,"fundAccountCode":"BANK01","fundAccountName":"Operating Account","fundAccountActive":true,"baseCurrency":"TWD",`
  + `"from":"2026-12-01","through":"2026-12-31","openingEffectiveDate":"2026-11-01","opening":1000.2500,"debits":${list.length ? '32513.0000' : '0'},`
  + `"credits":${list.length ? '33819.5000' : '0'},"closing":${o.closing ?? (list.length ? '-306.2500' : '1000.2500')},"pageNumber":${o.page ?? 1},"pageSize":50,`
  + `"totalRows":${o.total ?? list.length},"lines":[${list.map(line).join(',')}],"nextToken":${o.next ? `"${o.next}"` : 'null'},"expiresAt":"2026-12-29T09:30:14+08:00"}`;
const json = (route: Route, body: string) => route.fulfill({ body, contentType: 'application/json' });
const csv = (route: Route, rows: number, closing = '-306.25') => route.fulfill({
  body: '\uFEFF' + ids(0, rows + 3).map(i => `line ${i}`).join('\r\n') + '\r\n', contentType: 'text/csv',
  headers: { 'X-Export-Row-Count': String(rows), 'X-Cash-Book-Closing': closing, 'Access-Control-Expose-Headers': '*' } });

/** Light and dark screenshots in each language, ending in Traditional Chinese light. */
async function shots(page: Page, name: string, languages: Lang[] = ['zh-Hans', 'zh-Hant']): Promise<void> {
  for (const language of languages) {
    await chooseLanguage(page, language);
    for (const theme of ['dark', 'light'] as const) {
      await chooseTheme(page, theme);
      await page.screenshot({ path: `${SHOTS}/${name}-${theme}-${language}.png`, fullPage: true, animations: 'disabled' });
    }
  }
}

const rows = (page: Page) => page.locator('[data-testid^="bi-cb-line-"]');

/** Opens the page, picks the mocked fund account in the dialog and enters December 2026. */
async function prepare(page: Page): Promise<void> {
  await page.route('**/api/v1/md/fund-accounts?**', route => route.fulfill({ json: { items: [
    { id: 7, code: 'BANK01', name: 'Operating Account', fundType: 'Bank', isActive: true, currencyId: 1, version: 1 }],
  page: 1, pageSize: 20, total: 1, totalCount: 1 } }));
  await page.goto('/bi/cash-book');
  await page.getByTestId('bi-cb-account-pick').click();
  await page.getByTestId('erp-select-row-7').click();
  if (await page.getByTestId('erp-select-dialog').isVisible()) await page.getByTestId('erp-select-confirm').click();
  await expect(page.getByTestId('bi-cb-account')).toHaveText('BANK01 · Operating Account');
  await page.getByTestId('bi-cb-from').fill('2026-12-01');
  await page.getByTestId('bi-cb-through').fill('2026-12-31');
}

test('BI-CB-UI-E2E-001 the book, its pages and an export of the same figures', async ({ page }) => {
  const reads: string[] = [];
  await page.route(API, route => {
    const url = new URL(route.request().url());
    reads.push(url.pathname + url.search);
    if (url.pathname.endsWith('/export')) return csv(route, 52);
    return json(route, url.searchParams.has('continuationToken') ? book([51, 52], { page: 2, total: 52 }) : book(ids(1, 50), { total: 52, next: 'N2' }));
  });
  await page.goto('/bi/cash-book');
  await page.getByTestId('bi-cb-load').click();
  await expect(page.getByTestId('bi-cb-input-error')).toHaveText('請先選擇資金帳戶。');
  await prepare(page);
  await page.getByTestId('bi-cb-through').fill('2027-12-31');
  await page.getByTestId('bi-cb-load').click();
  await expect(page.getByTestId('bi-cb-input-error')).toContainText('366');
  expect(reads).toEqual([]);
  await page.getByTestId('bi-cb-through').fill('2026-12-31');
  await page.getByTestId('bi-cb-load').click();
  await expect(rows(page)).toHaveCount(50);
  await expect(page.getByTestId('bi-cb-opening')).toHaveText('1,000.25 TWD');
  await expect(page.getByTestId('bi-cb-debits')).toHaveText('32,513 TWD');
  await expect(page.getByTestId('bi-cb-credits')).toHaveText('33,819.5 TWD');
  await expect(page.getByTestId('bi-cb-closing')).toHaveText('-306.25 TWD');
  await expect(page.getByTestId('bi-cb-total')).toHaveText('52');
  await expect(page.getByTestId('bi-cb-book-note')).toContainText('不是銀行對帳單結餘');
  await expect(page.getByTestId('bi-cb-source-1')).toHaveText('OC202612001其他收款');
  expect(await page.evaluate(() => document.documentElement.scrollWidth - document.documentElement.clientWidth)).toBe(0);
  await page.getByTestId('bi-cb-next').click();
  await expect(rows(page)).toHaveCount(2);
  await expect(page.getByTestId('bi-cb-page')).toHaveText('第 2 頁，共 2 頁');
  await shots(page, '6.12-normal', ['en', 'zh-Hans', 'zh-Hant']);
  const download = page.waitForEvent('download');
  await page.getByTestId('bi-cb-export').click();
  const file = await download;
  expect(file.suggestedFilename()).toBe('cash-book-7-20261201-20261231.csv');
  expect((await readFile(await file.path(), 'utf8')).trim().split('\r\n')).toHaveLength(55);
  await expect(page.getByTestId('bi-cb-notice')).toHaveText('已匯出 52 筆異動，連同期初與期末列。');
  await page.getByTestId('bi-cb-previous').click();
  await expect(rows(page)).toHaveCount(50);
  await page.getByTestId('bi-cb-next').click();
  await expect(rows(page)).toHaveCount(2);
  expect(reads).toEqual([`${BASE}?${RANGE}&pageSize=50`, `${BASE}?${RANGE}&pageSize=50&continuationToken=N2`, `${BASE}/export?${RANGE}`]);
});

test('BI-CB-UI-E2E-002 turning the page during a slow export still delivers the file; a newer cutoff is a warning', async ({ page }) => {
  let release!: () => void;
  const held = new Promise<void>(resolve => { release = resolve; });
  await page.route(API, async route => {
    const url = new URL(route.request().url());
    if (url.pathname.endsWith('/export')) { await held; return csv(route, 53, '900'); }
    return json(route, url.searchParams.has('continuationToken') ? book([51, 52], { page: 2, total: 52 }) : book(ids(1, 50), { total: 52, next: 'N2' }));
  });
  await prepare(page);
  await page.getByTestId('bi-cb-load').click();
  await expect(rows(page)).toHaveCount(50);
  await page.getByTestId('bi-cb-export').click();
  await expect(page.getByTestId('bi-cb-export')).toHaveText('匯出中…');
  await page.getByTestId('bi-cb-next').click();
  await expect(rows(page)).toHaveCount(2);
  const download = page.waitForEvent('download');
  release();
  expect((await download).suggestedFilename()).toBe('cash-book-7-20261201-20261231.csv');
  await expect(page.getByTestId('bi-cb-notice')).toContainText('已匯出 53 筆異動。檔案使用比畫面較新的截點');
  await expect(page.getByTestId('bi-cb-notice').locator('.ant-alert-warning')).toHaveCount(1);
  await expect(page.getByTestId('bi-cb-export')).toBeEnabled();
  await shots(page, '6.12-export-newer');
});

test('BI-CB-UI-E2E-003 an empty period, 409, 404, 422 and 500 show the cause and no balance', async ({ page, pageErrors }) => {
  pageErrors.allow(/status of (404|409|422|500)/);
  pageErrors.allowApi5xx(/\/api\/v1\/bi\/reports\/cash-book/, 500);
  let answer: { status: number; body: object } | null = null;
  await page.route(API, route => answer ? route.fulfill({ status: answer.status, json: answer.body }) : json(route, book([])));
  await prepare(page);
  const load = page.getByTestId('bi-cb-load');
  await load.click();
  await expect(page.getByTestId('bi-cb-total')).toHaveText('0');
  await expect(page.getByTestId('bi-cb-closing')).toHaveText('1,000.25 TWD');
  await expect(page.getByTestId('bi-cb-table')).toContainText('期末結餘等於期初結餘');
  await shots(page, '6.12-empty');
  const cases: [number, object, string, string | null][] = [
    [409, { errorCode: 'FI.CASH_BOOK.MANIFEST_EXPIRED' }, '凍結的報表已過期', '6.12-409'],
    [404, { errorCode: 'FI.CASH_BOOK.FUND_ACCOUNT_NOT_FOUND' }, '找不到此資金帳戶', null],
    [422, { errorCode: 'FI.CASH_BOOK.OPENING_MISSING' }, '沒有已過帳的期初結餘', '6.12-422'],
    [500, { errorCode: 'COMMON.INTERNAL', traceId: 'bi-cb-trace-500' }, 'bi-cb-trace-500', '6.12-500'],
  ];
  for (const [status, body, message, shot] of cases) {
    answer = { status, body };
    await load.click();
    await expect(page.getByTestId('bi-cb-error')).toContainText(message);
    await expect(page.getByTestId('bi-cb-summary')).toHaveCount(0);
    await expect(rows(page)).toHaveCount(0);
    await expect(page.getByTestId('bi-cb-export')).toBeDisabled();
    if (shot) await shots(page, shot);
    if (status === 409) {
      answer = null;
      await page.getByTestId('bi-cb-reopen').click();
      await expect(page.getByTestId('bi-cb-error')).toHaveCount(0);
      await expect(page.getByTestId('bi-cb-total')).toHaveText('0');
    }
  }
});

test.describe('BI-CB-UI-E2E-004 view without the export grant', () => {
  test.use({ authorization: { ...E2E_AUTHORIZATION, isFullAccess: false, permissions: [
    { code: 'BI.CASH_BOOK.VIEW', dataScope: 'Company' }, { code: 'CM.CASH_BOOK.VIEW', dataScope: 'Company' },
    { code: 'MD.FUND_ACCOUNT.VIEW', dataScope: 'Company' }] } });
  test('export is disabled with its reason; a grant revoked before page 2 hides the rows', async ({ page, pageErrors }) => {
    pageErrors.allow(/status of 403/);
    const reads: string[] = [];
    await page.route(API, route => {
      const url = new URL(route.request().url());
      reads.push(url.pathname);
      return url.searchParams.has('continuationToken') ? route.fulfill({ status: 403, json: { errorCode: 'COMMON.PERMISSION.DENIED' } })
        : json(route, book([1, 2], { total: 52, next: 'N2' }));
    });
    await prepare(page);
    await page.getByTestId('bi-cb-load').click();
    await expect(rows(page)).toHaveCount(2);
    await expect(page.getByTestId('bi-cb-export')).toBeDisabled();
    await expect(page.getByTestId('bi-cb-export-reason')).toHaveText('匯出需要現金銀行報表匯出權限。');
    await shots(page, '6.12-export-denied');
    await page.getByTestId('bi-cb-next').click();
    await expect(page.getByTestId('bi-cb-error')).toBeVisible();
    await expect(rows(page)).toHaveCount(0);
    await expect(page.getByTestId('bi-cb-summary')).toHaveCount(0);
    expect(reads).toEqual([BASE, BASE]);
  });
});
