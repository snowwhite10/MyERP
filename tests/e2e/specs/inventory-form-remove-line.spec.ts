import type { Locator, Page } from '@playwright/test';
import { mockInventoryOptions, pickInventoryOption } from '../support/inventory-selection';
import { chooseLanguage, chooseTheme, expect, test } from '../support/fixtures';

const languages = ['zh-Hant', 'zh-Hans', 'en'] as const;
const removeName = { 'zh-Hant': '刪除明細', 'zh-Hans': '删除明细', en: 'Remove line' };
const references = {
  items: [{ id: 3, code: 'ITEM', name: 'Bolt', trackingMode: 'None' }],
  warehouses: [{ id: 4, code: 'WH', name: 'Main' }, { id: 6, code: 'WH2', name: 'Spare' }],
  locations: [],
};

/** scrollWidth 會取整，剛好貼邊時看不出截斷，所以另外比較字形寬度與按鈕內容區。 */
async function expectGlyphFits(button: Locator): Promise<void> {
  await expect(button).toBeVisible();
  await expect(button).toHaveText('×');
  const box = await button.evaluate(element => {
    const style = getComputedStyle(element);
    const range = document.createRange();
    range.selectNodeContents(element);
    return { scroll: element.scrollWidth, client: element.clientWidth, glyph: range.getBoundingClientRect().width,
      content: element.getBoundingClientRect().width - parseFloat(style.paddingLeft) - parseFloat(style.paddingRight)
        - parseFloat(style.borderLeftWidth) - parseFloat(style.borderRightWidth) };
  });
  expect(box.scroll).toBeLessThanOrEqual(box.client);
  expect(box.glyph).toBeGreaterThan(0);
  expect(box.glyph).toBeLessThanOrEqual(box.content);
}

async function expectRemoveButtonsFit(page: Page, lines: number): Promise<void> {
  for (const language of languages) {
    await chooseLanguage(page, language);
    const buttons = page.getByRole('button', { name: removeName[language], exact: true });
    await expect(buttons).toHaveCount(lines);
    for (const theme of ['light', 'dark'] as const) {
      await chooseTheme(page, theme);
      for (let index = 0; index < lines; index++) await expectGlyphFits(buttons.nth(index));
    }
  }
  // 窄版面改為兩欄，按鈕寬度不同
  await page.setViewportSize({ width: 800, height: 900 });
  await expectGlyphFits(page.getByRole('button', { name: removeName.en, exact: true }).first());
  await page.setViewportSize({ width: 1280, height: 720 });
}

test('INV-FORM-REMOVE-001 new transfer shows the whole remove sign on every line', async ({ page }) => {
  await mockInventoryOptions(page, references);
  await page.goto('/inv/transfers/new');
  await page.getByTestId('inv-transfer-add-line').click();
  await expectRemoveButtonsFit(page, 2);
});

test('INV-FORM-REMOVE-002 edited transfer shows the whole remove sign and saves without the removed line', async ({ page }) => {
  await mockInventoryOptions(page, references);
  let stored = [1, 2, 3].map(quantity => ({ itemId: 3, sourceWarehouseId: 4, sourceLocationId: null,
    destinationWarehouseId: 6, destinationLocationId: null, quantity: String(quantity), tracking: [] as unknown[] }));
  const versions: number[] = [];
  await page.route('**/api/v1/inv/transfers**', route => {
    const request = route.request();
    const path = new URL(request.url()).pathname;
    const header = { id: 7, documentNo: 'TR-0007', businessDate: '2026-10-14', status: 'Draft', remark: '', version: 1 };
    if (path.endsWith('/saved-references')) return route.fulfill({ json: references });
    if (request.method() === 'PUT') {
      const body = request.postDataJSON() as { version: number; lines: typeof stored };
      versions.push(body.version);
      stored = body.lines;
      return route.fulfill({ json: { ...header, version: 2, lines: stored } });
    }
    if (path.endsWith('/7')) return route.fulfill({ json: { ...header, lines: stored } });
    return route.fulfill({ json: { items: [{ ...header, lineCount: stored.length,
      totalQuantity: stored.reduce((sum, line) => sum + Number(line.quantity), 0) }], totalCount: 1 } });
  });
  await page.goto('/inv/transfers/7/edit');
  await expect(page.getByTestId('inv-transfer-line-2')).toBeVisible();
  await expectRemoveButtonsFit(page, 3);
  await page.getByTestId('inv-transfer-line-1').getByRole('button', { name: 'Remove line', exact: true }).click();
  await expect(page.getByTestId('inv-transfer-line-2')).toHaveCount(0);
  const quantity = (index: number) => page.getByTestId(`inv-transfer-line-${index}`).getByRole('textbox', { name: 'Quantity', exact: true });
  await expect(quantity(0)).toHaveValue('1');
  await expect(quantity(1)).toHaveValue('3');
  await page.getByTestId('inv-transfer-save').click();
  await expect(page.getByTestId('inv-transfer-row-7')).toBeVisible();
  expect(versions).toEqual([1]);
  expect(stored.map(line => line.quantity)).toEqual(['1', '3']);
  // 重新開啟單據，畫面與保存內容一致
  await page.goto('/inv/transfers/7/edit');
  await expect(quantity(1)).toHaveValue('3');
  await expect(page.getByTestId('inv-transfer-line-2')).toHaveCount(0);
});

test('INV-FORM-REMOVE-003 opening batch shows the whole remove sign and drops only the chosen line', async ({ page }) => {
  await mockInventoryOptions(page, references);
  const previewed: string[][] = [];
  await page.route('**/api/v1/inv/opening-stocks/preview', route => {
    const body = route.request().postDataJSON() as { lines: { quantity: string }[] };
    previewed.push(body.lines.map(line => line.quantity));
    return route.fulfill({ json: { lines: body.lines.map((_, index) => ({ lineNo: index + 1, amount: 80, errors: [] })),
      errorCount: 0, totalQuantity: 8, totalAmount: 80 } });
  });
  await page.goto('/inv/opening-stocks/new');
  await page.getByRole('button', { name: '新增明細', exact: true }).click();
  await expectRemoveButtonsFit(page, 2);
  const quantity = (index: number) => page.getByTestId(`inv-opening-line-${index}`).getByRole('textbox', { name: 'Quantity', exact: true });
  await quantity(0).fill('5');
  await quantity(1).fill('8');
  await page.getByTestId('inv-opening-line-0').getByRole('button', { name: 'Remove line', exact: true }).click();
  await expect(page.getByTestId('inv-opening-line-1')).toHaveCount(0);
  await expect(quantity(0)).toHaveValue('8');
  const line = page.getByTestId('inv-opening-line-0');
  await pickInventoryOption(page, line, 'Item', 3);
  await pickInventoryOption(page, line, 'Warehouse', 4);
  await line.getByRole('textbox', { name: 'Unit cost', exact: true }).fill('10');
  await page.getByTestId('inv-opening-date').fill('2026-10-01');
  await page.getByTestId('inv-opening-preview-button').click();
  await expect(page.getByTestId('inv-opening-submit')).toBeEnabled();
  expect(previewed).toEqual([['8']]);
});
