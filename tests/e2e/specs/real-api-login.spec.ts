import { expect, Page, Response, test } from '@playwright/test';
import { MASTER_CODE, waitRetryAfter } from '../support/real-api';

// SYS-AUTH-017（WU-SYS-013、ADR-023）：以種子帳號連真實後端登入。不使用共用 fixture（不寫假 Session、不模擬 API）。
// 只在設定 E2E_API_URL 時執行：& ./tools/scripts/Invoke-RealApiE2E.ps1（建置、套用 migration、載入種子、啟動 API）。
const apiUrl = process.env['E2E_API_URL'];
let consoleErrors: string[];

test.describe('真實 API 登入（種子帳號）', () => {
  test.skip(!apiUrl, '需要 E2E_API_URL：請用 tools/scripts/Invoke-RealApiE2E.ps1 執行');
  // 限流視窗是 60 秒；遇 429 時要等 Retry-After（最多 65 秒）再取驗證碼或重送。
  test.describe.configure({ timeout: 240_000 });

  test.beforeEach(({ page }) => {
    consoleErrors = [];
    page.on('console', (message) => {
      // 驗證碼／登入被限流時瀏覽器會記一筆 429 載入失敗：額度與其他規格共用，openLogin／fillLogin 會等待後重取，
      // 登出後重新顯示的登入頁也會取驗證碼；只有這兩個端點的 429 不算頁面錯誤。
      const rateLimited = /status of 429/.test(message.text())
        && /^\/api\/v1\/sys\/auth\/(captcha|login)$/.test(new URL(message.location().url || 'about:blank').pathname);
      if (message.type() === 'error' && !rateLimited) {
        consoleErrors.push(message.text());
      }
    });
    page.on('pageerror', (error) => consoleErrors.push(error.message));
  });

  test('admin 登入後可在兩間示範公司查看各自分店，並可登出', async ({ page }) => {
    await login(page, 'admin', 'az5911');
    await expect(page.getByTestId('layout-username')).toHaveText('admin');
    await expect(page.getByTestId('layout-company-select')).toContainText('TW01');

    await page.goto('/sys/branches');
    for (const code of ['TPE', 'TXG', 'KHH']) {
      await expect(page.getByTestId(`sys-organization-row-${code}`)).toBeVisible();
    }
    await expect(page.getByTestId('sys-organization-create')).toBeVisible();

    await page.getByTestId('layout-company-select').click();
    await page.locator('nz-option-item', { hasText: 'HK01' }).click();
    await expect(page.getByTestId('layout-company-select')).toContainText('HK01');
    await expect(page.getByTestId('sys-organization-row-HKG')).toBeVisible();
    await expect(page.getByTestId('sys-organization-row-KLN')).toBeVisible();
    await expect(page.getByTestId('sys-organization-row-TPE')).toHaveCount(0);

    await page.getByTestId('layout-logout').click();
    await expect(page).toHaveURL(/\/login$/);
    await page.goto('/');
    await expect(page).toHaveURL(/\/login$/);
    expect(consoleErrors).toEqual([]);
  });

  test('viewer 唯讀：可查看分店但沒有新增按鈕', async ({ page }) => {
    await login(page, 'viewer', 'Demo@2026');

    await page.goto('/sys/branches');
    await expect(page.getByTestId('sys-organization-row-TPE')).toBeVisible();
    await expect(page.getByTestId('sys-organization-create')).toHaveCount(0);
    expect(consoleErrors).toEqual([]);
  });

  test('不存在的帳號顯示帳號或密碼錯誤', async ({ page }) => {
    await openLogin(page, '/login');
    await fillLogin(page, 'e2e-nobody', 'Wrong@2026');

    await expect(page.getByTestId('login-error')).toContainText('帳號或密碼錯誤');
    await expect(page).toHaveURL(/\/login$/);
    expect(consoleErrors.filter((m) => !/status of 401/.test(m))).toEqual([]);
  });
});

async function login(page: Page, username: string, password: string): Promise<void> {
  await openLogin(page, '/');
  await expect(page).toHaveURL(/\/login$/);
  await fillLogin(page, username, password);
  await expect(page.getByTestId('home-title')).toBeVisible();
}

/*
 * 驗證碼（每 IP 每分鐘 10 次）與登入（5 次）都有限流，並與前面規格的 API 登入共用額度。遇 429 時與 realApiLogin
 * 相同：依 Retry-After 等待後重新取得驗證碼或重送，最多 4 次，不關閉限流。其他狀態（含 401）照實交給測試斷言。
 */
const path = (response: Response) => new URL(response.url()).pathname;

/** 開啟會轉到登入頁的網址，並確認驗證碼已取得。 */
async function openLogin(page: Page, url: string): Promise<void> {
  for (let attempt = 1; ; attempt++) {
    const captcha = page.waitForResponse(response => path(response) === '/api/v1/sys/auth/captcha');
    await page.goto(url);
    const response = await captcha;
    if (response.status() !== 429 || attempt >= 4) break;
    await waitRetryAfter(response.headers()['retry-after']);
  }
  await expect(page.getByTestId('captcha-image')).toBeVisible();
}

/** 在登入頁輸入並送出；被限流時等待後重新開啟登入頁再送。 */
async function fillLogin(page: Page, username: string, password: string): Promise<void> {
  for (let attempt = 1; ; attempt++) {
    await page.getByTestId('login-username').fill(username);
    await page.getByTestId('login-password').fill(password);
    await page.getByTestId('captcha-input').fill(MASTER_CODE);
    const answer = page.waitForResponse(response => response.request().method() === 'POST'
      && path(response) === '/api/v1/sys/auth/login');
    await page.getByTestId('login-submit').click();
    const response = await answer;
    if (response.status() !== 429 || attempt >= 4) return;
    await waitRetryAfter(response.headers()['retry-after']);
    await openLogin(page, '/login');
  }
}
