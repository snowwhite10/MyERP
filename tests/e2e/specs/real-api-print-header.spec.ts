import { expect, request, test } from '@playwright/test';
import { realApiLogin } from '../support/real-api';
import { companyId } from '../support/real-api-sql';
import { solidPng } from '../support/png';

// SYS-PRINT-011 (ADR-310): saved print settings and an uploaded logo reach the printed page through the running API.
// The TW01 settings are put back afterwards; a logo is only added when the company has none, and then removed again.
const apiUrl = process.env['E2E_API_URL'];
type Parameter = { key: string; value: string; version: number };

test('SYS-PRINT-011 真實 API：列印設定與 Logo 印在單據抬頭', async ({ page }) => {
  test.skip(!apiUrl, '需要 E2E_API_URL：請用 tools/scripts/Invoke-RealApiE2E.ps1 執行');
  test.setTimeout(180_000);
  const tokens = await realApiLogin(apiUrl!, 'admin', 'az5911');
  const api = await request.newContext({ baseURL: apiUrl, extraHTTPHeaders: {
    Authorization: `Bearer ${tokens.accessToken}`, 'X-Company-Id': String(companyId('TW01')) } });
  const read = async (): Promise<Parameter[]> => (await api.get('/api/v1/sys/parameters?module=SYS')).json();
  const save = async (values: Record<string, string>) => {
    const items = (await read()).filter(p => p.key in values && p.value !== values[p.key]).map(p => ({ key: p.key, value: values[p.key], version: p.version }));
    if (items.length) { const saved = await api.put('/api/v1/sys/parameters', { data: { items } }); expect(saved.status(), await saved.text()).toBe(200); }
  };
  const wanted = { 'SYS.PRINT_COMPANY_NAME': 'E2E Print Company', 'SYS.PRINT_PHONE': '02-5555-0101', 'SYS.PRINT_SHOW_LOGO': 'true' };
  const original = Object.fromEntries((await read()).filter(p => p.key in wanted).map(p => [p.key, p.value]));
  const images = '/api/v1/sys/company-images';
  let uploaded = false;
  try {
    await save(wanted);
    if (!(await (await api.get(images)).json()).some((x: { kind: string }) => x.kind === 'Logo')) {
      const reply = await api.put(`${images}/logo`, { multipart: { version: '0',
        file: { name: 'logo.png', mimeType: 'image/png', buffer: Buffer.from(solidPng(120, 40, [20, 90, 200]), 'base64') } } });
      expect(reply.status(), await reply.text()).toBe(200);
      uploaded = true;
    }
    await page.addInitScript(([key, value]) => {
      localStorage.setItem(key, value);
      window.print = () => { document.body.dataset['printed'] = 'yes'; };
    }, ['myerp.auth.session', JSON.stringify({ ...tokens, username: 'admin' })]);
    await page.goto('/inv/stock-query');
    await page.getByRole('button', { name: '列印' }).click();
    await expect(page.locator('body')).toHaveAttribute('data-printed', 'yes', { timeout: 60_000 });
    await page.emulateMedia({ media: 'print' });
    await expect(page.getByTestId('print-header-name')).toHaveText('E2E Print Company');
    await expect(page.getByTestId('print-header-contact')).toContainText('02-5555-0101');
    await expect(page.getByTestId('print-header-logo')).toBeVisible();
    await expect(page.getByTestId('print-footer')).toHaveCount(0);
  } finally {
    await save(original);
    if (uploaded) {
      const logo = (await (await api.get(images)).json()).find((x: { kind: string }) => x.kind === 'Logo');
      await api.delete(`${images}/logo?version=${logo.version}`);
    }
    await api.dispose();
  }
});
