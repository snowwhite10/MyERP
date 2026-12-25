import type { Page, Route } from '@playwright/test';
import { readFile } from 'node:fs/promises';
import { chooseLanguage, chooseTheme, E2E_AUTHORIZATION, expect, test } from '../support/fixtures';

// WU-BI-001c-T interfaces 7.13 AP detail, 7.14 AR detail and 7.17 other income／expense; API responses are mocked
// (page.route), so every message is checked against the requests and rows behind it. Screenshots are for UX review.
const SHOTS = '../qa/BI/screenshots';
const API = '**/api/v1/fi/reports/**';
type Lang = 'zh-Hant' | 'zh-Hans' | 'en';

test.setTimeout(120_000); // each state is captured in two or three languages and both themes

const row = (id: number, ap = false) =>
  `{"partnerId":7,"partnerLabel":"P007 Harbor Trading","principalId":${id},"sourceModule":"${ap ? 'PUR' : 'SD'}",`
  + `"sourceType":"${ap ? 'PurchaseInvoice' : 'Invoice'}","sourceId":${id},"documentReference":"${ap ? 'PUR/PurchaseInvoice' : 'SD/Invoice'}/${id}",`
  + `"journalId":${500 + id},"businessDate":"2026-12-01","postingTime":"2026-12-01T10:00:00+08:00","baseCurrency":"TWD","documentCurrency":"USD",`
  + `"originalBase":420.5000,"creditBase":20.0000,"settlementBase":100,"openBase":300.5000,"allocationCount":2,"isOutstanding":true}`;
const ids = (from: number, count: number) => Array.from({ length: count }, (_, i) => from + i);
const detail = (list: number[], o: { page?: number; total?: number; next?: string; token?: string | null; ap?: boolean } = {}) => {
  const total = o.total ?? list.length;
  return `{"page":{"pageNumber":${o.page ?? 1},"pageSize":50,"hasNext":${!!o.next},"cutoffSequence":12,"asOf":"2026-12-25",`
    + `"rows":[${list.map(id => row(id, o.ap)).join(',')}],"totals":${total ? '{"original":21866.0000,"credit":1040,"settled":5200,"open":15626.0000' : '{"original":0,"credit":0,"settled":0,"open":0'},`
    + `"rowCount":${total},"outstandingCount":${total}}},"includeZeroOpen":false,"nextToken":${o.next ? `"${o.next}"` : 'null'},`
    + `"exportToken":${o.token === null ? 'null' : `"${o.token ?? 'EXP1'}"`}}`;
};
const otherRow = (kind: string, id: number, signed: string) =>
  `{"businessDate":"2026-12-02","postingTime":"2026-12-02T09:00:00+08:00","kind":"${kind}","sourceId":${id},"documentReference":"${kind === 'OtherPayment' ? 'OP' : 'OC'}2026120001",`
  + `"categoryId":3,"categoryLabel":"Rent","accountCode":"6102","accountName":"Rent expense","journalId":${700 + id},"baseCurrency":"TWD",`
  + `"grossBase":${signed.replace('-', '')},"signedBase":${signed}}`;
const OTHER = `{"page":{"pageNumber":1,"pageSize":50,"hasNext":false,"cutoffSequence":9,"from":"2026-12-01","through":"2026-12-31","totalRows":2,`
  + `"rows":[${otherRow('OtherCollection', 1, '500.25')},${otherRow('OtherPayment', 1, '-800')}],"totals":{"income":500.25,"expense":800,"net":-299.75,`
  + `"rowCount":2,"incomeCount":1,"expenseCount":1}},"nextToken":null,"exportToken":"EXPO"}`;
const json = (route: Route, body: string) => route.fulfill({ body, contentType: 'application/json' });
const csv = (route: Route, rows: number, extra: number) => route.fulfill({
  body: '\uFEFF' + ids(0, 1 + rows + extra).map(i => `line ${i}`).join('\r\n') + '\r\n', contentType: 'text/csv',
  headers: { 'X-Export-Row-Count': String(rows), 'Access-Control-Expose-Headers': '*' } });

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

const rows = (page: Page) => page.locator('[data-testid^="bi-fin-row-"]');

test('BI-FIN-UI-E2E-001 AR pages, cached previous page and an export of the same set', async ({ page }) => {
  const reads: string[] = [];
  await page.route(API, route => {
    const url = new URL(route.request().url());
    reads.push(url.pathname + url.search);
    if (url.pathname.endsWith('/export')) return csv(route, 52, 10);
    return json(route, url.searchParams.get('continuationToken') === 'N2'
      ? detail([51, 52], { page: 2, total: 52, token: null }) : detail(ids(1, 50), { total: 52, next: 'N2' }));
  });
  await page.goto('/bi/ar-detail');
  await expect(page.getByTestId('bi-fin-table')).toContainText('請輸入截至日期');
  await shots(page, '7.14-prompt');
  await page.getByTestId('bi-fin-load').click();
  await expect(page.getByTestId('bi-fin-input-error')).toHaveText('請輸入有效的截至日期。');
  expect(reads).toEqual([]);
  await shots(page, '7.14-invalid');
  await page.getByTestId('bi-fin-as-of').fill('2026-12-25');
  await page.getByTestId('bi-fin-load').click();
  await expect(rows(page)).toHaveCount(50);
  await expect(page.getByTestId('bi-fin-total')).toHaveText('52');
  await expect(page.getByTestId('bi-fin-totals')).toContainText('未結 15,626');
  await expect(page.getByTestId('bi-fin-source-1')).toHaveText('銷售發票');
  // The wide table scrolls inside itself; it must not push the page past the window.
  expect(await page.evaluate(() => document.documentElement.scrollWidth - document.documentElement.clientWidth)).toBe(0);
  await page.getByTestId('bi-fin-next').click();
  await expect(rows(page)).toHaveCount(2);
  await expect(page.getByTestId('bi-fin-page')).toHaveText('第 2 頁，共 2 頁');
  await shots(page, '7.14-normal', ['en', 'zh-Hans', 'zh-Hant']);
  const download = page.waitForEvent('download');
  await page.getByTestId('bi-fin-export').click();
  const file = await download;
  expect(file.suggestedFilename()).toBe('ar-detail-20261225.csv');
  expect((await readFile(await file.path(), 'utf8')).trim().split('\r\n')).toHaveLength(63);
  await expect(page.getByTestId('bi-fin-notice')).toContainText('已匯出 52 筆');
  await shots(page, '7.14-exported');
  await page.getByTestId('bi-fin-prev').click();
  await expect(rows(page)).toHaveCount(50);
  await page.getByTestId('bi-fin-next').click();
  await expect(rows(page)).toHaveCount(2);
  const base = '/api/v1/fi/reports/ar-details';
  expect(reads).toEqual([
    `${base}?asOf=2026-12-25&includeZeroOpen=false&pageSize=50`,
    `${base}?asOf=2026-12-25&includeZeroOpen=false&pageSize=50&continuationToken=N2`,
    `${base}/export?asOf=2026-12-25&includeZeroOpen=false&pageSize=50&continuationToken=EXP1`,
  ]);
});

test('BI-FIN-UI-E2E-002 turning the page during a slow export still delivers the file', async ({ page }) => {
  let release!: () => void;
  const held = new Promise<void>(resolve => { release = resolve; });
  await page.route(API, async route => {
    const url = new URL(route.request().url());
    if (url.pathname.endsWith('/export')) { await held; return csv(route, 52, 10); }
    return json(route, url.searchParams.has('continuationToken')
      ? detail([51, 52], { page: 2, total: 52, token: null }) : detail(ids(1, 50), { total: 52, next: 'N2' }));
  });
  await page.goto('/bi/ar-detail');
  await page.getByTestId('bi-fin-as-of').fill('2026-12-25');
  await page.getByTestId('bi-fin-load').click();
  await expect(rows(page)).toHaveCount(50);
  await page.getByTestId('bi-fin-export').click();
  await expect(page.getByTestId('bi-fin-export')).toHaveText('匯出中…');
  await page.getByTestId('bi-fin-next').click();
  await expect(rows(page)).toHaveCount(2);
  const download = page.waitForEvent('download');
  release();
  expect((await download).suggestedFilename()).toBe('ar-detail-20261225.csv');
  await expect(page.getByTestId('bi-fin-notice')).toContainText('已匯出 52 筆');
  await expect(page.getByTestId('bi-fin-export')).toBeEnabled();
});

test('BI-FIN-UI-E2E-003 empty, 409, 400, 404, 422 and 500 show the cause, no rows and no file', async ({ page, pageErrors }) => {
  pageErrors.allow(/status of (400|404|409|422|500)/);
  pageErrors.allowApi5xx(/\/api\/v1\/fi\/reports\/ar-details/, 500);
  let answer: { status: number; body: object } | null = null;
  let downloads = 0;
  page.on('download', () => { downloads++; });
  await page.route(API, route => answer ? route.fulfill({ status: answer.status, json: answer.body }) : json(route, detail([])));
  await page.goto('/bi/ar-detail');
  await page.getByTestId('bi-fin-as-of').fill('2026-12-25');
  const load = page.getByTestId('bi-fin-load');
  await load.click();
  await expect(page.getByTestId('bi-fin-total')).toHaveText('0');
  await expect(page.getByTestId('bi-fin-table')).toContainText('沒有符合篩選條件的已過帳項目');
  await expect(page.getByTestId('bi-fin-export')).toBeDisabled();
  await shots(page, '7.14-empty');
  const cases: [number, object, string, string | null][] = [
    [409, { errorCode: 'FI.REPORT.MANIFEST_INVALID' }, '已過期', '7.14-409'],
    [400, { errorCode: 'COMMON.REQUEST.VALIDATION_FAILED' }, '已不相符', null],
    [404, { errorCode: 'FI.AR_DETAIL.CUSTOMER_NOT_FOUND' }, '所選客戶已不存在', null],
    [422, { errorCode: 'FI.AR_DETAIL.SOURCE_INCOMPLETE' }, '財務來源資料不完整', '7.14-422'],
    [500, { errorCode: 'COMMON.INTERNAL', traceId: 'bi-fin-trace-500' }, 'bi-fin-trace-500', '7.14-500'],
  ];
  for (const [status, body, message, shot] of cases) {
    answer = { status, body };
    await load.click();
    await expect(page.getByTestId('bi-fin-error')).toContainText(message);
    await expect(page.getByTestId('bi-fin-summary')).toHaveCount(0);
    await expect(rows(page)).toHaveCount(0);
    await expect(page.getByTestId('bi-fin-table')).toContainText('沒有可顯示的報表');
    if (shot) await shots(page, shot);
    if (status === 409) {
      answer = null;
      await page.getByTestId('bi-fin-rerun').click();
      await expect(page.getByTestId('bi-fin-error')).toHaveCount(0);
      await expect(page.getByTestId('bi-fin-total')).toHaveText('0');
    }
  }
  expect(downloads).toBe(0);
});

test.describe('BI-FIN-UI-E2E-004 AP view without the export grant', () => {
  test.use({ authorization: { ...E2E_AUTHORIZATION, isFullAccess: false, permissions: [{ code: 'AP.DETAIL.VIEW', dataScope: 'Company' }] } });
  test('export is disabled with its reason; a grant revoked before page 2 hides the rows', async ({ page, pageErrors }) => {
    pageErrors.allow(/status of 403/);
    const reads: string[] = [];
    await page.route(API, route => {
      const url = new URL(route.request().url());
      reads.push(url.pathname);
      return url.searchParams.has('continuationToken') ? route.fulfill({ status: 403, json: { errorCode: 'COMMON.PERMISSION.DENIED' } })
        : json(route, detail([1, 2], { total: 52, next: 'N2', ap: true }));
    });
    await page.goto('/bi/ap-detail');
    await page.getByTestId('bi-fin-as-of').fill('2026-12-25');
    await page.getByTestId('bi-fin-load').click();
    await expect(page.getByTestId('bi-fin-source-1')).toHaveText('採購發票');
    await expect(page.getByTestId('bi-fin-export')).toBeDisabled();
    await expect(page.getByTestId('bi-fin-export-reason')).toHaveText('匯出需要此報表的匯出權限。');
    await shots(page, '7.13-normal-export-denied', ['en', 'zh-Hans', 'zh-Hant']);
    await page.getByTestId('bi-fin-next').click();
    await expect(page.getByTestId('bi-fin-error')).toBeVisible();
    await expect(rows(page)).toHaveCount(0);
    await expect(page.getByTestId('bi-fin-summary')).toHaveCount(0);
    expect(reads).toEqual(['/api/v1/fi/reports/ap-details', '/api/v1/fi/reports/ap-details']);
  });

  test('the other two reports are forbidden and send nothing', async ({ page }) => {
    let reads = 0;
    await page.route(API, route => { reads++; return route.abort(); });
    for (const path of ['/bi/ar-detail', '/bi/other-income-expense']) {
      await page.goto(path);
      await expect(page).toHaveURL(/\/forbidden/);
    }
    expect(reads).toBe(0);
  });
});

test('BI-FIN-UI-E2E-005 other income and expense: range check, direction filter, signed rows and export', async ({ page }) => {
  const reads: string[] = [];
  await page.route(API, route => {
    const url = new URL(route.request().url());
    reads.push(url.pathname + url.search);
    return url.pathname.endsWith('/export') ? csv(route, 2, 7) : json(route, OTHER);
  });
  await page.goto('/bi/other-income-expense');
  await page.getByTestId('bi-fin-from').fill('2026-12-31');
  await page.getByTestId('bi-fin-through').fill('2026-12-01');
  await page.getByTestId('bi-fin-load').click();
  await expect(page.getByTestId('bi-fin-input-error')).toHaveText('請輸入 1 至 366 天的有效日期範圍。');
  expect(reads).toEqual([]);
  await shots(page, '7.17-invalid');
  await page.getByTestId('bi-fin-from').fill('2026-12-01');
  await page.getByTestId('bi-fin-through').fill('2026-12-31');
  await page.getByTestId('bi-fin-load').click();
  await expect(page.getByTestId('bi-fin-row-OtherCollection-1')).toContainText('其他收入');
  await expect(page.getByTestId('bi-fin-row-OtherPayment-1')).toContainText('-800');
  await expect(page.getByTestId('bi-fin-totals')).toContainText('淨額 -299.75');
  await shots(page, '7.17-normal');
  const download = page.waitForEvent('download');
  await page.getByTestId('bi-fin-export').click();
  expect((await download).suggestedFilename()).toBe('other-income-expense-20261201-20261231.csv');
  await expect(page.getByTestId('bi-fin-notice')).toContainText('已匯出 2 筆');
  await page.getByTestId('bi-fin-direction').selectOption({ label: '其他支出' });
  await expect(page.getByTestId('bi-fin-summary')).toHaveCount(0);
  await page.getByTestId('bi-fin-load').click();
  await expect(page.getByTestId('bi-fin-summary')).toBeVisible();
  const base = '/api/v1/fi/reports/other-income-expenses';
  expect(reads).toEqual([
    `${base}?from=2026-12-01&through=2026-12-31&pageSize=50`,
    `${base}/export?from=2026-12-01&through=2026-12-31&pageSize=50&continuationToken=EXPO`,
    `${base}?from=2026-12-01&through=2026-12-31&kind=OtherPayment&pageSize=50`,
  ]);
});
