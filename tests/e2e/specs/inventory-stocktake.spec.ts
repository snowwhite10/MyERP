import type { Page } from '@playwright/test';
import { mkdir, readFile } from 'node:fs/promises';
import { resolve } from 'node:path';
import { fileURLToPath } from 'node:url';
import { E2E_AUTHORIZATION, chooseLanguage, chooseTheme, expect, test } from '../support/fixtures';
import { mockInventoryOptions, pickInventoryOption } from '../support/inventory-selection';

const line = { id: 19, lineNo: 1, itemId: 3, warehouseId: 4, locationId: null, trackingMode: 'None',
  bookQuantity: 2, countedQuantity: null, isAdded: false, recountRequired: false, tracking: [] };
const detail = { id: 7, documentNo: 'ST-0007', businessDate: '2026-10-14', status: 'Draft', remark: null,
  scope: { warehouseIds: [4], categoryIds: [], itemIds: [] }, snapshotAt: '2026-10-14T04:00:00', postedAt: null,
  version: 1, lines: [line], approval: null };
const screenshots = resolve(fileURLToPath(new URL('.', import.meta.url)), '../../qa/INV/screenshots');
async function capture(page: Page, name: string): Promise<void> {
  await mkdir(screenshots, { recursive: true });
  await page.screenshot({ path: resolve(screenshots, `5.20-stocktake-${name}.png`), fullPage: true, animations: 'disabled' });
}
async function captureQaPair(page: Page, interfaceNo: string, state: string): Promise<void> {
  await mkdir(screenshots, { recursive: true });
  for (const theme of ['light', 'dark'] as const) {
    await chooseTheme(page, theme);
    await page.screenshot({ path: resolve(screenshots, `${interfaceNo}-${state}-${theme}-en.png`), fullPage: true, animations: 'disabled' });
  }
  await chooseTheme(page, 'light');
}

async function masterData(page: Page): Promise<void> {
  await mockInventoryOptions(page, { items: [
    { id: 3, code: 'ITEM', name: 'Bolt', trackingMode: 'None' },
    { id: 5, code: 'FOUND', name: 'Found item', trackingMode: 'None' },
  ], warehouses: [{ id: 4, code: 'WH', name: 'Main' }], locations: [{ id: 10, code: 'A1', name: 'Shelf' }] });
  await reportMasters(page);
}

async function savedReferences(page: Page): Promise<void> {
  await page.route('**/api/v1/inv/stocktakes/*/saved-references', route => route.fulfill({ json: {
    items: [{ id: 3, code: 'ITEM', name: 'Bolt' }, { id: 5, code: 'FOUND', name: 'Found item' }],
    warehouses: [{ id: 4, code: 'WH', name: 'Main' }], locations: [{ id: 10, code: 'A1', name: 'Shelf' }],
  } }));
}

async function reportMasters(page: Page): Promise<void> {
  await page.route('**/api/v1/md/items?**', route => route.fulfill({ json: { items: [
    { id: 3, code: 'ITEM', name: 'Bolt', isActive: true, trackingMode: 'None' },
    { id: 5, code: 'FOUND', name: 'Found item', isActive: true, trackingMode: 'None' }], totalCount: 2 } }));
  await page.route('**/api/v1/md/warehouses?**', route => route.fulfill({ json: { items: [
    { id: 4, code: 'WH', name: 'Main', isActive: true }], totalCount: 1 } }));
  await page.route('**/api/v1/md/item-categories', route => route.fulfill({ json: [] }));
  await page.route('**/api/v1/md/warehouses/4/locations?**', route => route.fulfill({ json: { items: [], totalCount: 0 } }));
}

test('INV-STK-011 creates a scope and saves a zero count', async ({ page }) => {
  await masterData(page);
  let created: Record<string, unknown> | null = null;
  let saved: Record<string, unknown> | null = null;
  await page.route('**/api/v1/inv/stocktakes**', route => {
    const request = route.request(); const path = new URL(request.url()).pathname;
    if (request.method() === 'POST' && path.endsWith('/stocktakes')) {
      created = request.postDataJSON() as Record<string, unknown>;
      return route.fulfill({ status: 201, json: detail });
    }
    if (request.method() === 'PUT') { saved = request.postDataJSON() as Record<string, unknown>;
      return route.fulfill({ json: { ...detail, version: 2, lines: [{ ...line, countedQuantity: 0 }] } }); }
    if (path.endsWith('/7')) return route.fulfill({ json: detail });
    return route.fulfill({ json: { items: [], totalCount: 0 } });
  });
  await savedReferences(page);
  await page.goto('/inv/stocktakes/new');
  await page.getByTestId('inv-stocktake-date').fill('2026-10-14');
  await page.getByRole('button', { name: '選擇倉庫' }).click();
  await page.getByTestId('erp-select-keyword').fill(' WH ');
  await page.getByTestId('erp-select-search').click();
  await expect(page.getByTestId('erp-select-row-4')).toBeVisible();
  await page.keyboard.press('Escape');
  await expect(page.getByTestId('erp-select-dialog')).toHaveCount(0);
  await expect(page.getByText('WH · Main')).toHaveCount(0);
  await page.getByRole('button', { name: '選擇倉庫' }).click();
  await page.getByTestId('erp-select-row-4').click();
  await page.getByTestId('erp-select-confirm').click();
  await page.getByRole('button', { name: '選擇倉庫' }).click();
  await expect(page.getByTestId('erp-select-count')).toContainText('1');
  await page.getByTestId('erp-select-row-4').click();
  await expect(page.getByTestId('erp-select-count')).toContainText('0');
  await page.getByTestId('erp-select-confirm').click();
  await expect(page.getByText('WH · Main')).toHaveCount(0);
  await page.getByRole('button', { name: '選擇倉庫' }).click();
  await page.getByTestId('erp-select-row-4').click();
  await page.getByTestId('erp-select-confirm').click();
  await chooseLanguage(page, 'en');
  await captureQaPair(page, '5.18', 'normal');
  await chooseLanguage(page, 'zh-Hant');
  await page.getByTestId('inv-stocktake-create').click();
  await expect.poll(() => created).toMatchObject({ businessDate: '2026-10-14', scope: { warehouseIds: [4] } });
  await expect(page.getByTestId('inv-stocktake-line-0')).toBeVisible();
  await page.getByTestId('inv-stocktake-line-0').getByRole('textbox', { name: '實盤數量' }).fill('0');
  await expect(page.getByTestId('inv-stocktake-line-0')).toContainText('-2');
  await page.getByTestId('inv-stocktake-save').click();
  await expect.poll(() => saved).toMatchObject({ version: 1, lines: [{ lineId: 19, countedQuantity: '0' }] });
});

test('INV-SEL-006 shows an inactive saved item and a specific save rejection without changing stored counts', async ({ page, pageErrors }) => {
  pageErrors.allow(/status of 422/);
  await masterData(page);
  let writes = 0;
  await page.route('**/api/v1/inv/stocktakes**', route => {
    if (route.request().method() === 'PUT') { writes++; return route.fulfill({ status: 422,
      json: { errorCode: 'MD.ITEM.INACTIVE' } }); }
    return route.fulfill({ json: { ...detail, lines: [{ ...line, itemId: 3 }] } });
  });
  await page.route('**/api/v1/inv/stocktakes/*/saved-references', route => route.fulfill({ json: {
    items: [{ id: 3, code: 'ITEM', name: 'Bolt', isActive: false }],
    warehouses: [{ id: 4, code: 'WH', name: 'Main' }], locations: [],
  } }));
  await page.goto('/inv/stocktakes/7/count');
  await expect(page.getByTestId('inv-stocktake-line-0')).toContainText('ITEM · Bolt (已停用)');
  await page.getByTestId('inv-stocktake-line-0').getByRole('textbox', { name: '實盤數量' }).fill('1');
  await page.getByTestId('inv-stocktake-save').click();
  await expect(page.getByTestId('inv-stocktake-error')).toContainText('此物料已停用');
  expect(writes).toBe(1);
  await expect(page.getByTestId('inv-stocktake-line-0').getByRole('textbox', { name: '實盤數量' })).toHaveValue('1');
  await capture(page, 'inactive-error-light-zh-Hant');
  await chooseTheme(page, 'dark');
  await expect.poll(() => page.getByTestId('layout-brand').evaluate(el => getComputedStyle(el).backgroundColor)).not.toBe('rgb(255, 255, 255)');
  await expect.poll(() => page.getByTestId('layout-sider').evaluate(el => getComputedStyle(el).backgroundColor)).not.toBe('rgb(255, 255, 255)');
  await capture(page, 'inactive-error-dark-zh-Hant');
});

test('INV-SEL-005 stocktake selection remains readable in three languages and dark mode', async ({ page }) => {
  await masterData(page);
  await page.goto('/inv/stocktakes/new');
  await expect(page.getByText('目前沒有可用的物料分類，可直接按倉庫或物料建立盤點。')).toBeVisible();
  await page.getByRole('button', { name: '選擇物料' }).click();
  await expect(page.getByTestId('erp-select-title')).toHaveText('選擇物料');
  await capture(page, 'normal-light-zh-Hant');
  await page.getByTestId('erp-select-cancel').click();
  await chooseTheme(page, 'dark');
  await expect.poll(() => page.getByTestId('layout-brand').evaluate(el => getComputedStyle(el).backgroundColor)).not.toBe('rgb(255, 255, 255)');
  await expect.poll(() => page.getByTestId('layout-sider').evaluate(el => getComputedStyle(el).backgroundColor)).not.toBe('rgb(255, 255, 255)');
  await page.getByRole('button', { name: '選擇物料' }).click();
  await capture(page, 'normal-dark-zh-Hant');
  await page.getByTestId('erp-select-cancel').click();
  await chooseLanguage(page, 'zh-Hans');
  await page.getByRole('button', { name: '选择物料' }).click();
  await expect(page.getByTestId('erp-select-title')).toHaveText('选择物料');
  await capture(page, 'normal-dark-zh-Hans');
  await page.getByTestId('erp-select-cancel').click();
  await chooseLanguage(page, 'en');
  await page.getByRole('button', { name: 'Select item' }).click();
  await expect(page.getByTestId('erp-select-title')).toHaveText('Select item');
  await capture(page, 'normal-dark-en');
});

test('INV-STK-011 shows changed keys when submit detects a stale snapshot', async ({ page, pageErrors }) => {
  pageErrors.allow(/status of 422/);
  await masterData(page);
  await page.route('**/api/v1/inv/stocktakes**', route => {
    const request = route.request(); const path = new URL(request.url()).pathname;
    if (path.endsWith('/submit')) return route.fulfill({ status: 422,
      json: { errorCode: 'INV.STOCKTAKE.SNAPSHOT_STALE', changedKeys: [{ itemId: 3, warehouseId: 4, locationId: null }] } });
    if (request.method() === 'PUT') return route.fulfill({ json: { ...detail, version: 2, lines: [{ ...line, countedQuantity: 2 }] } });
    return route.fulfill({ json: detail });
  });
  await savedReferences(page);
  await page.goto('/inv/stocktakes/7/count');
  await page.getByTestId('inv-stocktake-line-0').getByRole('textbox', { name: '實盤數量' }).fill('2');
  await page.getByTestId('inv-stocktake-submit').click();
  await expect(page.getByText('ITEM · Bolt · WH · Main')).toBeVisible();
  await expect(page.getByTestId('inv-stocktake-error')).toBeVisible();
  await chooseLanguage(page, 'en');
  await captureQaPair(page, '5.18', 'error');
});

test('INV-STK-011 saves local counts before refreshing the snapshot', async ({ page }) => {
  await masterData(page);
  const calls: string[] = [];
  await page.route('**/api/v1/inv/stocktakes**', route => {
    const request = route.request(); const path = new URL(request.url()).pathname;
    if (request.method() === 'PUT') { calls.push(`save:${request.postDataJSON().lines[0].countedQuantity}`);
      return route.fulfill({ json: { ...detail, version: 2, lines: [{ ...line, countedQuantity: 1 }] } }); }
    if (path.endsWith('/refresh-snapshot')) { calls.push(`refresh:${request.postDataJSON().version}`);
      return route.fulfill({ json: { ...detail, version: 3, lines: [{ ...line, bookQuantity: 3, countedQuantity: 1, recountRequired: true }] } }); }
    return route.fulfill({ json: detail });
  });
  await savedReferences(page);
  await page.goto('/inv/stocktakes/7/count');
  await page.getByTestId('inv-stocktake-line-0').getByRole('textbox', { name: '實盤數量' }).fill('1');
  await page.getByTestId('inv-stocktake-refresh').click();
  await expect.poll(() => calls).toEqual(['save:1', 'refresh:2']);
  await expect(page.getByTestId('inv-stocktake-line-0')).toContainText('重新盤點');
});

test('INV-STK-011 adds and removes a found line before saving', async ({ page }) => {
  await masterData(page);
  let saved: Record<string, unknown> | null = null;
  await page.route('**/api/v1/inv/stocktakes**', route => {
    if (route.request().method() === 'PUT') { saved = route.request().postDataJSON() as Record<string, unknown>;
      return route.fulfill({ json: { ...detail, version: 2 } }); }
    return route.fulfill({ json: detail });
  });
  await savedReferences(page);
  await page.goto('/inv/stocktakes/7/count');
  await page.getByRole('button', { name: '新增實地行' }).click();
  const found = page.getByTestId('inv-stocktake-line-1');
  await found.getByRole('button', { name: '移除實地行' }).click();
  await expect(found).toHaveCount(0);
  await page.getByRole('button', { name: '新增實地行' }).click();
  const next = page.getByTestId('inv-stocktake-line-1');
  await pickInventoryOption(page, next, '物料', 5);
  await pickInventoryOption(page, next, '倉庫', 4);
  await pickInventoryOption(page, next, '儲位', 10);
  await next.getByRole('textbox', { name: '實盤數量' }).fill('1.000001');
  await page.getByTestId('inv-stocktake-save').click();
  await expect.poll(() => saved).toMatchObject({ lines: [
    { lineId: 19, countedQuantity: null }, { itemId: 5, warehouseId: 4, locationId: 10, countedQuantity: '1.000001' },
  ] });
});

test('INV-STK-011 saves lot and serial counts and preserves them across a snapshot refresh', async ({ page }) => {
  await masterData(page);
  const tracked = { ...detail, lines: [
    { ...line, trackingMode: 'Lot', tracking: [{ id: 1, lotNo: 'LOT-A', serialNo: null, bookQuantity: 2, countedQuantity: null }] },
    { ...line, id: 20, lineNo: 2, itemId: 5, trackingMode: 'Serial', bookQuantity: 1,
      tracking: [{ id: 2, lotNo: null, serialNo: 'SN-A', bookQuantity: 1, countedQuantity: null }] },
  ] };
  const calls: unknown[] = [];
  await page.route('**/api/v1/inv/stocktakes**', route => {
    const path = new URL(route.request().url()).pathname;
    if (route.request().method() === 'PUT') {
      const body = route.request().postDataJSON(); calls.push(body);
      return route.fulfill({ json: { ...tracked, version: 2, lines: tracked.lines.map((row, i) => ({ ...row,
        countedQuantity: i === 0 ? 1 : 0, tracking: row.tracking.map(t => ({ ...t, countedQuantity: i === 0 ? 1 : 0 })) })) } });
    }
    if (path.endsWith('/refresh-snapshot')) { calls.push(route.request().postDataJSON());
      return route.fulfill({ json: { ...tracked, version: 3, lines: tracked.lines.map((row, i) => ({ ...row,
        bookQuantity: i === 0 ? 3 : 1, countedQuantity: i === 0 ? 1 : 0, recountRequired: true,
        tracking: row.tracking.map(t => ({ ...t, countedQuantity: i === 0 ? 1 : 0 })) })) } }); }
    return route.fulfill({ json: tracked });
  });
  await savedReferences(page);
  await page.goto('/inv/stocktakes/7/count');
  const lot = page.getByTestId('inv-stocktake-line-0'); const serial = page.getByTestId('inv-stocktake-line-1');
  await lot.getByRole('textbox', { name: '實盤數量' }).first().fill('1');
  await lot.getByRole('textbox', { name: '實盤數量' }).last().fill('1');
  await serial.getByRole('textbox', { name: '實盤數量' }).first().fill('0');
  await serial.getByRole('textbox', { name: '實盤數量' }).last().fill('0');
  await page.getByTestId('inv-stocktake-refresh').click();
  await expect.poll(() => calls).toMatchObject([{ version: 1, lines: [
    { lineId: 19, countedQuantity: '1', tracking: [{ lotNo: 'LOT-A', countedQuantity: '1' }] },
    { lineId: 20, countedQuantity: '0', tracking: [{ serialNo: 'SN-A', countedQuantity: '0' }] },
  ] }, { version: 2 }]);
  await expect(lot).toContainText('重新盤點');
  await expect(lot).toContainText('3');
});

test('INV-STK-011 shows saved variance, tracked gains and losses, and exports every filtered page safely', async ({ page, pageErrors }) => {
  pageErrors.allow(/status of 500|api5xx: 500/);
  pageErrors.allowApi5xx(/^\/api\/v1\/inv\/stocktakes\?/, 500);
  await masterData(page);
  const summaries = [
    { id: 7, documentNo: '=ST-0007', businessDate: '2026-10-14', status: 'Draft', remark: '=HYPERLINK("x")', warehouseCount: 1, lineCount: 1, countedLineCount: 1, version: 1 },
    { id: 8, documentNo: 'ST-0008', businessDate: '2026-10-15', status: 'Posted', remark: 'checked', warehouseCount: 1, lineCount: 1, countedLineCount: 1, version: 2 },
  ];
  const tracked = { ...line, trackingMode: 'Lot', locationId: 5, bookQuantity: 2, countedQuantity: 2,
    tracking: [{ id: 1, lotNo: 'LOT-A', serialNo: null, bookQuantity: 2, countedQuantity: 1 }] };
  const report = (id: number) => ({ id, documentNo: summaries[id - 7].documentNo, businessDate: '2026-10-14', status: 'Draft',
    gainQuantity: 1, lossQuantity: 1, gainLineCount: 1, lossLineCount: 1, matchLineCount: 0, uncountedLineCount: 0,
    lines: [{ lineId: 19, lineNo: 1, itemId: 3, warehouseId: 4, locationId: 5, trackingMode: 'Lot', bookQuantity: 2,
      countedQuantity: 2, difference: 0, gainQuantity: 1, lossQuantity: 1, type: 'Match', isAdded: false,
      tracking: [{ lotNo: 'LOT-A', serialNo: null, bookQuantity: 2, countedQuantity: 1, difference: -1 },
        { lotNo: 'LOT-B', serialNo: null, bookQuantity: 0, countedQuantity: 1, difference: 1 }] }] });
  await page.route('**/api/v1/md/warehouses/4/locations?**', route => route.fulfill({ json: { items: [
    { id: 5, code: 'A1', name: 'Shelf', isActive: true }], totalCount: 1 } }));
  const pages: number[] = []; const varianceQueries: string[] = [];
  await page.route('**/api/v1/inv/stocktakes**', route => {
    const url = new URL(route.request().url());
    if (url.pathname.endsWith('/variance')) { varianceQueries.push(url.searchParams.get('differenceOnly') ?? '');
      return route.fulfill({ json: report(Number(url.pathname.split('/').at(-2))) }); }
    if (url.pathname.endsWith('/7')) return route.fulfill({ json: { ...detail, documentNo: '=ST-0007', lines: [tracked] } });
    const pageNo = Number(url.searchParams.get('page') ?? 1); pages.push(pageNo);
    const size = Number(url.searchParams.get('pageSize') ?? 20);
    return route.fulfill({ json: { items: size === 200 ? (pageNo === 1 ? [summaries[0]] : [summaries[1]]) : summaries,
      totalCount: size === 200 ? 201 : 2, page: pageNo, pageSize: size } });
  });
  await page.goto('/inv/stocktakes');
  await page.getByTestId('inv-stocktake-search').fill('ST');
  await page.getByRole('button', { name: '搜尋' }).click();
  await page.getByTestId('inv-stocktake-row-7').getByRole('button', { name: '=ST-0007' }).click();
  await expect(page.getByTestId('inv-stocktake-detail')).toContainText('ITEM · Bolt');
  await expect(page.getByTestId('inv-stocktake-detail')).toContainText('A1 · Shelf');
  await expect(page.getByTestId('inv-stocktake-detail')).toContainText('LOT-B');
  await expect(page.getByTestId('inv-stocktake-detail')).toContainText('盤盈: 1');
  await page.getByRole('checkbox', { name: '只列差異' }).check();
  await expect.poll(() => varianceQueries).toEqual(['false', 'true']);
  await chooseLanguage(page, 'en');
  await captureQaPair(page, '5.24', 'normal');
  await chooseLanguage(page, 'zh-Hant');
  await chooseTheme(page, 'dark');
  await expect(page.getByTestId('inv-stocktake-detail')).toBeVisible();
  const download = page.waitForEvent('download');
  await page.getByTestId('inv-stocktake-export').click();
  const file = await download; const contents = await readFile(await file.path(), 'utf8');
  expect(contents).toContain("'=ST-0007"); expect(contents).toContain("'=HYPERLINK");
  expect(contents).toContain('LOT-B'); expect(pages).toContain(2);
  await page.route('**/api/v1/inv/stocktakes?**', route => route.fulfill({ status: 500,
    json: { errorCode: 'COMMON.UNEXPECTED', traceId: 'inv-stk-qa-500' } }));
  await chooseLanguage(page, 'en');
  await page.getByRole('button', { name: 'Search' }).click();
  await page.getByTestId('inv-stocktake-error').waitFor();
  await captureQaPair(page, '5.24', 'error');
});

test.describe('INV-STK-011 read-only access', () => {
  test.use({ authorization: { ...E2E_AUTHORIZATION, isFullAccess: false,
    permissions: [{ code: 'INV.STOCKTAKE.VIEW', dataScope: 'Company' }] } });
  test('keeps the report and export but guards changes', async ({ page }) => {
    await page.route('**/api/v1/inv/stocktakes**', route => route.fulfill({ json: { items: [
      { id: 7, documentNo: 'ST-0007', businessDate: '2026-10-14', status: 'Draft', remark: null,
        lineCount: 1, countedLineCount: 0, warehouseCount: 1, version: 1 }], totalCount: 1 } }));
    await page.goto('/inv/stocktakes');
    const row = page.getByTestId('inv-stocktake-row-7'); await expect(row).toBeVisible();
    await expect(row.getByRole('button', { name: '送審' })).toHaveCount(0);
    await expect(row.getByRole('button', { name: '刪除' })).toHaveCount(0);
    await expect(row.getByRole('link', { name: '輸入實盤' })).toHaveCount(0);
    await expect(page.getByTestId('inv-stocktake-export')).toBeVisible();
    await page.goto('/inv/stocktakes/7/count'); await expect(page).toHaveURL(/\/forbidden/);
  });
});
