import type { Page } from '@playwright/test';
import { mockInventoryOptions, pickInventoryOption } from '../support/inventory-selection';
import { chooseLanguage, chooseTheme, expect, test } from '../support/fixtures';

const languages = ['zh-Hant', 'zh-Hans', 'en'] as const;
const references = {
  items: [{ id: 3, code: 'ITEM', name: 'Bolt', trackingMode: 'None' }],
  warehouses: [{ id: 4, code: 'WH', name: 'Main' }],
  locations: [],
};
type Line = { itemId: number; warehouseId: number; locationId: number | null; quantity: string; unitCost: string; tracking?: unknown[] };
type Draft = { businessDate: string; remark: string; version?: number; lines: Line[] };

const line = (page: Page, index: number) => page.getByTestId(`inv-issue-line-${index}`);
const quantity = (page: Page, index: number) => line(page, index).getByRole('textbox', { name: 'Quantity', exact: true });
const unitCost = (page: Page, index: number) => line(page, index).getByRole('textbox', { name: 'Estimated unit cost', exact: true });

/** 讀出表單內全部輸入欄，漏了屬性、名稱重複或多出沒有名稱的欄位都會失敗。 */
async function expectInputAttributes(page: Page, lines: number): Promise<void> {
  const numeric = (name: string) => ({ name, autocomplete: 'off', spellcheck: 'false', inputmode: 'decimal' });
  const expected = [
    { name: 'businessDate', autocomplete: 'off', spellcheck: null, inputmode: null },
    { name: 'remark', autocomplete: 'off', spellcheck: null, inputmode: null },
    ...Array.from({ length: lines }, (_, index) => [numeric(`quantity-${index}`), numeric(`unitCost-${index}`)]).flat(),
  ];
  await expect.poll(() => page.locator('.issue-form input').evaluateAll(inputs => inputs.map(input => ({
    name: input.getAttribute('name'), autocomplete: input.getAttribute('autocomplete'),
    spellcheck: input.getAttribute('spellcheck'), inputmode: input.getAttribute('inputmode') })))).toEqual(expected);
  // 名稱要落在對應的欄位，不只是出現在頁面上
  await expect(page.getByTestId('inv-issue-date')).toHaveAttribute('name', 'businessDate');
  await expect(page.getByTestId('inv-issue-remark')).toHaveAttribute('name', 'remark');
}

async function expectLineNames(page: Page, lines: number): Promise<void> {
  for (let index = 0; index < lines; index++) {
    await expect(quantity(page, index)).toHaveAttribute('name', `quantity-${index}`);
    await expect(unitCost(page, index)).toHaveAttribute('name', `unitCost-${index}`);
  }
}

test('INV-ISS-ATTR-001 new issue names every input and keeps the names unique as lines change', async ({ page }) => {
  await mockInventoryOptions(page, references);
  let created: Draft | null = null;
  const header = { id: 7, documentNo: 'II-0007', status: 'Draft', version: 1 };
  await page.route('**/api/v1/inv/other-issues**', route => {
    if (route.request().method() === 'POST') {
      created = route.request().postDataJSON() as Draft;
      return route.fulfill({ status: 201, json: { ...header, ...created } });
    }
    return route.fulfill({ json: { items: created ? [{ ...header, businessDate: created.businessDate, remark: created.remark,
      lineCount: created.lines.length, totalQuantity: 4, totalAmount: 46 }] : [], totalCount: created ? 1 : 0 } });
  });
  await page.goto('/inv/other-issues/new');
  await expectInputAttributes(page, 1);
  // 屬性是固定值，不隨語言與主題改變
  for (const language of languages) {
    await chooseLanguage(page, language);
    for (const theme of ['dark', 'light'] as const) {
      await chooseTheme(page, theme);
      await expectInputAttributes(page, 1);
    }
  }
  // 顯示欄位錯誤時屬性仍在
  await page.getByTestId('inv-issue-save').click();
  await expect(line(page, 0).locator('.field-error')).toHaveCount(3);
  await expectInputAttributes(page, 1);

  const add = page.getByRole('button', { name: 'Add line', exact: true });
  await add.click();
  await add.click();
  // 估算單價預設為 0
  await expect(unitCost(page, 2)).toHaveValue('0');
  await expectInputAttributes(page, 3);
  await expectLineNames(page, 3);
  for (const [index, values] of [['1', '10'], ['2', '11'], ['3', '12']].entries()) {
    await quantity(page, index).fill(values[0]);
    await unitCost(page, index).fill(values[1]);
  }
  // 移除中間一行後序號重排，欄值跟著原來的行
  await line(page, 1).getByRole('button', { name: 'Remove line', exact: true }).click();
  await expect(line(page, 2)).toHaveCount(0);
  await expectInputAttributes(page, 2);
  await expectLineNames(page, 2);
  await expect(quantity(page, 1)).toHaveValue('3');
  await expect(unitCost(page, 1)).toHaveValue('12');

  await page.getByTestId('inv-issue-date').fill('2026-10-13');
  await page.getByTestId('inv-issue-remark').fill('Damaged stock');
  for (const index of [0, 1]) {
    await pickInventoryOption(page, line(page, index), 'Item', 3);
    await pickInventoryOption(page, line(page, index), 'Warehouse', 4);
  }
  await page.getByTestId('inv-issue-save').click();
  await expect(page.getByTestId('inv-issue-row-7')).toContainText('II-0007');
  expect(created).toMatchObject({ businessDate: '2026-10-13', remark: 'Damaged stock', lines: [
    { itemId: 3, warehouseId: 4, quantity: '1', unitCost: '10' }, { itemId: 3, warehouseId: 4, quantity: '3', unitCost: '12' }] });
  expect(created!.lines).toHaveLength(2);
});

test('INV-ISS-ATTR-002 edited issue names the loaded inputs and saves them to the right fields', async ({ page }) => {
  await mockInventoryOptions(page, references);
  let stored: Draft = { businessDate: '2026-10-13', remark: 'Opening', lines: [
    { itemId: 3, warehouseId: 4, locationId: null, quantity: '1', unitCost: '2', tracking: [] },
    { itemId: 3, warehouseId: 4, locationId: null, quantity: '5', unitCost: '6', tracking: [] }] };
  const versions: (number | undefined)[] = [];
  await page.route('**/api/v1/inv/other-issues**', route => {
    const request = route.request();
    const path = new URL(request.url()).pathname;
    const header = { id: 7, documentNo: 'II-0007', status: versions.length ? 'Draft' : 'Rejected', version: 1 + versions.length };
    if (path.endsWith('/saved-references')) return route.fulfill({ json: references });
    if (request.method() === 'PUT') {
      const { version, ...draft } = request.postDataJSON() as Draft;
      versions.push(version);
      stored = draft;
      return route.fulfill({ json: { ...header, ...stored, version: 2 } });
    }
    if (path.endsWith('/7')) return route.fulfill({ json: { ...header, ...stored } });
    return route.fulfill({ json: { items: [{ ...header, businessDate: stored.businessDate, remark: stored.remark,
      lineCount: stored.lines.length, totalQuantity: 6, totalAmount: 32 }], totalCount: 1 } });
  });
  await page.goto('/inv/other-issues/7/edit');
  await chooseLanguage(page, 'en');
  await expect(quantity(page, 1)).toHaveValue('5');
  await expectInputAttributes(page, 2);
  await expectLineNames(page, 2);
  // 按名稱填寫，與瀏覽器及輔助工具的對應方式相同
  const byName = (name: string) => page.locator(`.issue-form input[name="${name}"]`);
  await byName('businessDate').fill('2026-10-14');
  await byName('remark').fill('Recounted');
  await byName('quantity-1').fill('5.000001');
  await byName('unitCost-1').fill('6.5');
  await page.getByTestId('inv-issue-save').click();
  await expect(page.getByTestId('inv-issue-row-7')).toBeVisible();
  expect(versions).toEqual([1]);
  expect(stored).toMatchObject({ businessDate: '2026-10-14', remark: 'Recounted',
    lines: [{ quantity: '1', unitCost: '2' }, { quantity: '5.000001', unitCost: '6.5' }] });
  // 重新開啟單據，畫面與保存內容一致
  await page.goto('/inv/other-issues/7/edit');
  await expect(byName('quantity-1')).toHaveValue('5.000001');
  await expect(byName('remark')).toHaveValue('Recounted');
  await expectInputAttributes(page, 2);
});
