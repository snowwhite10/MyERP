import { chooseLanguage, chooseTheme, expect, test } from '../support/fixtures';

const OUT = '../qa/MD/screenshots';
const first = { id: 7, code: 'MACHINE', name: '機器', isActive: true, version: 1 };

test('FI-FA-CLASS-UI 維護資產類別，三語亮暗且沒有刪除入口', async ({ page }) => {
  const rows = [first];
  await page.route('**/api/v1/md/asset-classes**', async route => {
    const request = route.request();
    if (request.method() === 'GET') return route.fulfill({ json: { items: rows, page: 1, pageSize: 20, totalCount: rows.length } });
    const body = request.postDataJSON() as Record<string, unknown>;
    if (request.method() === 'POST') {
      const row = { id: 8, code: String(body['code']), name: String(body['name']), isActive: true, version: 1 };
      rows.push(row);
      return route.fulfill({ status: 201, json: row });
    }
    if (request.method() === 'PUT') {
      const row = rows.find(item => item.id === 7)!;
      Object.assign(row, body, { version: 2 });
      return route.fulfill({ json: row });
    }
    return route.fulfill({ status: 405, body: '' });
  });
  await page.goto('/md/asset-classes');
  await expect(page.getByTestId('md-category-title')).toHaveText('資產類別');
  await expect(page.getByTestId('md-category-row-MACHINE')).toBeVisible();
  await expect(page.getByTestId('md-category-delete-MACHINE')).toHaveCount(0);
  await page.screenshot({ path: `${OUT}/8.asset-class-normal-light-zh-Hant.png`, fullPage: true });
  await chooseTheme(page, 'dark');
  await page.screenshot({ path: `${OUT}/8.asset-class-normal-dark-zh-Hant.png`, fullPage: true });
  await chooseLanguage(page, 'zh-Hans');
  await expect(page.getByTestId('md-category-title')).toHaveText('资产类别');
  await page.screenshot({ path: `${OUT}/8.asset-class-normal-dark-zh-Hans.png`, fullPage: true });
  await chooseLanguage(page, 'en');
  await expect(page.getByTestId('md-category-title')).toHaveText('Asset classes');
  await page.screenshot({ path: `${OUT}/8.asset-class-normal-dark-en.png`, fullPage: true });
  await page.getByTestId('md-category-create').click();
  await page.getByTestId('md-category-code').fill('vehicle');
  await page.getByTestId('md-category-name').fill('Vehicle');
  await page.locator('.ant-modal-footer .ant-btn-primary').click();
  await expect(page.getByTestId('md-category-row-VEHICLE')).toBeVisible();
  expect(rows.find(row => row.code === 'VEHICLE')?.name).toBe('Vehicle');
  await page.getByTestId('md-category-edit-MACHINE').click();
  await page.getByTestId('md-category-active').uncheck();
  await page.locator('.ant-modal-footer .ant-btn-primary').click();
  await expect(page.getByTestId('md-category-row-MACHINE')).toContainText('Inactive');
  expect(rows.find(row => row.code === 'MACHINE')?.isActive).toBe(false);
});
