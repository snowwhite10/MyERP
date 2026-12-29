import { chooseLanguage, chooseTheme, E2E_AUTHORIZATION, expect, test } from '../support/fixtures';

// 介面 6.18：既有 FI 卡測試只授予 FI 權限（SD／INV 數量卡另見檔尾 BI-KPI-CNT 測試，REQ_F4116.5.3–4）。
const grant = (...codes: string[]) => ({ ...E2E_AUTHORIZATION, isFullAccess: false,
  permissions: codes.map(code => ({ code, dataScope: 'Company' })) });
test.use({ authorization: grant('BI.DASHBOARD.VIEW', 'AR.REVENUE.VIEW', 'AR.OPEN_REPORT.VIEW') });

test('BI-KPI-FI-UI-001 two FI cards show saved source values and independent cutoffs in three languages and themes', async ({ page }) => {
  const requests: string[] = [];
  await page.route('**/api/v1/bi/dashboard/**', async route => {
    const url = new URL(route.request().url());
    requests.push(`${url.pathname}${url.search}`);
    const isRevenue = url.pathname.endsWith('/revenue');
    const isPrior = isRevenue ? url.searchParams.get('from') === '2026-11-28'
      : url.searchParams.get('asOf') === '2026-11-30';
    await route.fulfill({ json: {
      key: isRevenue ? 'revenue' : 'openAr', amount: isRevenue ? (isPrior ? '120.34' : '123.45') : (isPrior ? '55' : '77'),
      currency: 'TWD', manifestId: isRevenue ? (isPrior ? 11 : 12) : (isPrior ? 21 : 22),
      capturedAt: isRevenue ? '2026-12-03T09:00:00+08:00' : '2026-12-03T09:01:00+08:00',
      expiresAt: '2026-12-03T09:10:00+08:00', sourceCount: isRevenue ? 2 : 1,
    } });
  });
  await page.goto('/bi/dashboard');
  await page.locator('input[name="from"]').fill('2026-12-01');
  await page.locator('input[name="through"]').fill('2026-12-03');
  await page.getByRole('button', { name: '查詢指標' }).click();
  await expect(page.getByTestId('revenue-value')).toHaveText('TWD 123.45');
  await expect(page.getByTestId('open-ar-value')).toHaveText('TWD 77.00');
  await expect(page.getByTestId('dashboard-revenue')).toContainText('2026-12-03 09:00:00 (UTC+8)');
  await expect(page.getByTestId('dashboard-open-ar')).toContainText('2026-12-03 09:01:00 (UTC+8)');
  expect(requests).toEqual(expect.arrayContaining([
    '/api/v1/bi/dashboard/revenue?from=2026-12-01&through=2026-12-03',
    '/api/v1/bi/dashboard/revenue?from=2026-11-28&through=2026-11-30',
    '/api/v1/bi/dashboard/open-ar?asOf=2026-12-03',
    '/api/v1/bi/dashboard/open-ar?asOf=2026-11-30',
  ]));
  await page.screenshot({ path: '../qa/BI/screenshots/6.18-ready-light-zh-Hant.png', fullPage: true });
  await chooseTheme(page, 'dark');
  await page.screenshot({ path: '../qa/BI/screenshots/6.18-ready-dark-zh-Hant.png', fullPage: true });
  await chooseLanguage(page, 'zh-Hans');
  await expect(page.getByTestId('dashboard-revenue')).toContainText('已过账销售收入');
  await page.screenshot({ path: '../qa/BI/screenshots/6.18-ready-dark-zh-Hans.png', fullPage: true });
  await chooseLanguage(page, 'en');
  await expect(page.getByTestId('dashboard-revenue')).toContainText('Posted sales revenue');
  await page.screenshot({ path: '../qa/BI/screenshots/6.18-ready-dark-en.png', fullPage: true });
});

test('BI-KPI-FI-UI-002 one source failure does not erase the other saved card', async ({ page, pageErrors }) => {
  pageErrors.allow(/status of 422/);
  await page.route('**/api/v1/bi/dashboard/**', route => route.request().url().includes('/revenue?')
    ? route.fulfill({ status: 422, json: { errorCode: 'FI.REVENUE.SOURCE_INCOMPLETE' } })
    : route.fulfill({ json: { key: 'openAr', amount: '0', currency: 'TWD', manifestId: 2,
      capturedAt: '2026-12-03T09:01:00+08:00', expiresAt: '2026-12-03T09:10:00+08:00', sourceCount: 0 } }));
  await page.goto('/bi/dashboard');
  await page.locator('input[name="from"]').fill('2026-12-01');
  await page.locator('input[name="through"]').fill('2026-12-03');
  await page.getByRole('button', { name: '查詢指標' }).click();
  await expect(page.getByTestId('dashboard-revenue')).toContainText('已過帳來源資料不完整');
  await expect(page.getByTestId('open-ar-value')).toHaveText('TWD 0.00');
  await page.screenshot({ path: '../qa/BI/screenshots/6.18-partial-light-zh-Hant.png', fullPage: true });
  await chooseTheme(page, 'dark');
  await page.screenshot({ path: '../qa/BI/screenshots/6.18-partial-dark-zh-Hant.png', fullPage: true });
});

test('BI-KPI-FI-UI-006 HTTP errors keep the other card and show a server trace', async ({ page, pageErrors }) => {
  pageErrors.allow(/status of (400|409|500)/);
  pageErrors.allowApi5xx(/\/api\/v1\/bi\/dashboard\/revenue/, 500);
  let status = 400;
  await page.route('**/api/v1/bi/dashboard/**', route => route.request().url().includes('/revenue?')
    ? route.fulfill({ status, json: status === 500
      ? { errorCode: 'COMMON.INTERNAL', traceId: 'bi-fi-trace-500' }
      : { errorCode: status === 409 ? 'FI.REVENUE.MANIFEST_EXPIRED' : 'COMMON.REQUEST.VALIDATION_FAILED' } })
    : route.fulfill({ json: { key: 'openAr', amount: '10.25', currency: 'TWD', manifestId: 4,
      capturedAt: '2026-12-03T09:01:00+08:00', expiresAt: '2026-12-03T09:10:00+08:00', sourceCount: 1 } }));
  await page.goto('/bi/dashboard');
  await page.locator('input[name="from"]').fill('2026-12-01');
  await page.locator('input[name="through"]').fill('2026-12-03');
  for (const [code, expected] of [[400, '輸入資料不正確'], [409, '來源截點已過期'], [500, 'bi-fi-trace-500']] as const) {
    status = code;
    await page.getByRole('button', { name: '查詢指標' }).click();
    await expect(page.getByTestId('dashboard-revenue').getByRole('alert').first()).toContainText(expected);
    await expect(page.getByTestId('open-ar-value')).toHaveText('TWD 10.25');
  }
  await page.screenshot({ path: '../qa/BI/screenshots/6.18-server-error-light-zh-Hant.png', fullPage: true });
  await chooseTheme(page, 'dark');
  await page.screenshot({ path: '../qa/BI/screenshots/6.18-server-error-dark-zh-Hant.png', fullPage: true });
});

test('BI-KPI-FI-UI-005 date change discards late replies and invalid ranges make no request', async ({ page }) => {
  let release: (() => void) | undefined;
  const pending = new Promise<void>(resolve => { release = resolve; });
  let requested = 0;
  await page.route('**/api/v1/bi/dashboard/**', async route => {
    requested++;
    await pending;
    await route.fulfill({ json: { key: 'revenue', amount: '99', currency: 'TWD', manifestId: 7,
      capturedAt: '2026-12-03T09:00:00+08:00', expiresAt: '2026-12-03T09:10:00+08:00', sourceCount: 1 } });
  });
  await page.goto('/bi/dashboard');
  await page.locator('input[name="from"]').fill('2026-12-01');
  await page.locator('input[name="through"]').fill('2026-12-03');
  await page.getByRole('button', { name: '查詢指標' }).click();
  await expect.poll(() => requested).toBe(4);
  await page.locator('input[name="from"]').fill('2026-12-02');
  release?.();
  await expect(page.getByTestId('revenue-value')).toHaveCount(0);
  await expect(page.getByTestId('open-ar-value')).toHaveCount(0);
  await page.locator('input[name="through"]').fill('2025-01-01');
  await page.getByRole('button', { name: '查詢指標' }).click();
  await expect(page.getByRole('alert')).toContainText('請輸入 1 至 366 日');
  expect(requested).toBe(4);
});

test('BI-KPI-FI-UI-005 company switch discards previous company replies', async ({ page }) => {
  let release: (() => void) | undefined;
  const pending = new Promise<void>(resolve => { release = resolve; });
  let requested = 0;
  await page.route('**/api/v1/bi/dashboard/**', async route => {
    requested++;
    await pending;
    await route.fulfill({ json: { key: 'revenue', amount: '99', currency: 'TWD', manifestId: 7,
      capturedAt: '2026-12-03T09:00:00+08:00', expiresAt: '2026-12-03T09:10:00+08:00', sourceCount: 1 } });
  });
  await page.goto('/bi/dashboard');
  await page.locator('input[name="from"]').fill('2026-12-01');
  await page.locator('input[name="through"]').fill('2026-12-03');
  await page.getByRole('button', { name: '查詢指標' }).click();
  await expect.poll(() => requested).toBe(4);
  await page.getByTestId('layout-company-select').click();
  await page.locator('nz-option-item', { hasText: 'HK01 Hong Kong' }).click();
  release?.();
  await expect(page.getByTestId('revenue-value')).toHaveCount(0);
  await expect(page.getByTestId('open-ar-value')).toHaveCount(0);
});

test('BI-KPI-FI-UI-005 FI grant removal and scope change discard late values', async ({ page }) => {
  const grants = (scope: string) => ['BI.DASHBOARD.VIEW', 'AR.REVENUE.VIEW', 'AR.OPEN_REPORT.VIEW']
    .map(code => ({ code, dataScope: scope }));
  const companies = E2E_AUTHORIZATION.companies;
  let nextAuthorization: { permissions: ReturnType<typeof grants> } = { permissions: grants('Company') };
  await page.context().route('**/api/v1/sys/auth/authorization', route => route.fulfill({ json: {
    companies, companyId: Number(route.request().headers()['x-company-id'] || 1),
    isFullAccess: false, ...nextAuthorization,
  } }));
  let release: (() => void) | undefined;
  const pending = new Promise<void>(resolve => { release = resolve; });
  let requested = 0;
  await page.route('**/api/v1/bi/dashboard/**', async route => {
    requested++;
    await pending;
    await route.fulfill({ json: { key: 'revenue', amount: '99', currency: 'TWD', manifestId: 7,
      capturedAt: '2026-12-03T09:00:00+08:00', expiresAt: '2026-12-03T09:10:00+08:00', sourceCount: 1 } });
  });
  await page.goto('/bi/dashboard');
  await page.locator('input[name="from"]').fill('2026-12-01');
  await page.locator('input[name="through"]').fill('2026-12-03');
  await page.getByRole('button', { name: '查詢指標' }).click();
  await expect.poll(() => requested).toBe(4);
  nextAuthorization = { permissions: grants('Self') };
  await page.getByTestId('layout-company-select').click();
  await page.locator('nz-option-item', { hasText: 'HK01 Hong Kong' }).click();
  await expect(page.getByTestId('dashboard-revenue')).toBeVisible();
  release?.();
  await expect(page.getByTestId('revenue-value')).toHaveCount(0);
  await expect(page.getByTestId('open-ar-value')).toHaveCount(0);
  nextAuthorization = { permissions: [grants('Company')[0]] };
  await page.getByTestId('layout-company-select').click();
  await page.locator('nz-option-item', { hasText: 'TW01 Taipei' }).click();
  await expect(page.getByTestId('dashboard-revenue')).toHaveCount(0);
  await expect(page.getByTestId('dashboard-open-ar')).toHaveCount(0);
});

test('BI-KPI-FI-UI-002 two genuine empty FI manifests show zero and independent cutoffs', async ({ page }) => {
  const reads: string[] = [];
  await page.route('**/api/v1/bi/dashboard/**', route => {
    const url = new URL(route.request().url());
    reads.push(`${url.pathname}${url.search}`);
    const revenue = url.pathname.endsWith('/revenue');
    return route.fulfill({ json: {
      key: revenue ? 'revenue' : 'openAr', amount: '0.0000', currency: 'TWD',
      manifestId: revenue ? 101 : 202, sourceCount: 0,
      capturedAt: revenue ? '2026-12-03T09:00:00+08:00' : '2026-12-03T09:01:00+08:00',
      expiresAt: '2026-12-03T09:10:00+08:00',
    } });
  });
  await page.goto('/bi/dashboard');
  await page.locator('input[name="from"]').fill('2026-12-01');
  await page.locator('input[name="through"]').fill('2026-12-03');
  await page.getByRole('button', { name: '查詢指標' }).click();
  await expect(page.getByTestId('revenue-value')).toHaveText('TWD 0.00');
  await expect(page.getByTestId('open-ar-value')).toHaveText('TWD 0.00');
  await expect(page.getByTestId('dashboard-revenue')).toContainText('來源筆數: 0');
  await expect(page.getByTestId('dashboard-open-ar')).toContainText('來源筆數: 0');
  expect(reads).toHaveLength(4);
  await page.screenshot({ path: '../qa/BI/screenshots/6.18-empty-light-zh-Hant.png', fullPage: true });
  await chooseTheme(page, 'dark');
  await page.screenshot({ path: '../qa/BI/screenshots/6.18-empty-dark-zh-Hant.png', fullPage: true });
});

test('BI-KPI-FI-UI-003 leap and year boundaries preserve saved negative decimals', async ({ page }) => {
  const reads: string[] = [];
  const saved = new Map<string, { amount: string; manifestId: number; sourceCount: number }>([
    ['revenue?from=2024-02-28&through=2024-03-01', { amount: '-1234567.0001', manifestId: 301, sourceCount: 2 }],
    ['revenue?from=2024-02-25&through=2024-02-27', { amount: '-0.0001', manifestId: 302, sourceCount: 1 }],
    ['open-ar?asOf=2024-03-01', { amount: '-23.4567', manifestId: 303, sourceCount: 2 }],
    ['open-ar?asOf=2024-02-27', { amount: '8.0000', manifestId: 304, sourceCount: 1 }],
    ['revenue?from=2024-12-31&through=2025-01-02', { amount: '-9.0001', manifestId: 305, sourceCount: 1 }],
    ['revenue?from=2024-12-28&through=2024-12-30', { amount: '7.0000', manifestId: 306, sourceCount: 1 }],
    ['open-ar?asOf=2025-01-02', { amount: '-1.0001', manifestId: 307, sourceCount: 1 }],
    ['open-ar?asOf=2024-12-30', { amount: '2.0000', manifestId: 308, sourceCount: 1 }],
  ]);
  await page.route('**/api/v1/bi/dashboard/**', route => {
    const url = new URL(route.request().url());
    const key = `${url.pathname.split('/').pop()}${url.search}`;
    reads.push(key);
    const row = saved.get(key);
    expect(row, `unexpected source request ${key}`).toBeDefined();
    return route.fulfill({ json: {
      key: key.startsWith('revenue') ? 'revenue' : 'openAr', ...row, currency: 'TWD',
      capturedAt: '2025-01-02T09:00:00+08:00', expiresAt: '2025-01-02T09:10:00+08:00',
    } });
  });
  await page.goto('/bi/dashboard');
  await page.locator('input[name="from"]').fill('2024-02-28');
  await page.locator('input[name="through"]').fill('2024-03-01');
  await page.getByRole('button', { name: '查詢指標' }).click();
  await expect(page.getByTestId('revenue-value')).toHaveText('-TWD 1,234,567.0001');
  await expect(page.getByTestId('open-ar-value')).toHaveText('-TWD 23.4567');
  await expect(page.getByTestId('dashboard-revenue')).toContainText('2024-02-25 – 2024-02-27');
  await expect(page.getByTestId('dashboard-open-ar')).toContainText('2024-02-27');
  await expect(page.getByTestId('dashboard-revenue')).toContainText('-TWD 0.0001');
  await expect(page.getByTestId('dashboard-open-ar')).toContainText('TWD 8.00');
  await expect(page.getByTestId('dashboard-revenue')).toContainText('來源筆數: 2');
  await page.screenshot({ path: '../qa/BI/screenshots/6.18-negative-leap-light-zh-Hant.png', fullPage: true });
  await chooseTheme(page, 'dark');
  await page.screenshot({ path: '../qa/BI/screenshots/6.18-negative-leap-dark-zh-Hant.png', fullPage: true });

  await page.locator('input[name="from"]').fill('2024-12-31');
  await page.locator('input[name="through"]').fill('2025-01-02');
  await page.getByRole('button', { name: '查詢指標' }).click();
  await expect(page.getByTestId('revenue-value')).toHaveText('-TWD 9.0001');
  await expect(page.getByTestId('open-ar-value')).toHaveText('-TWD 1.0001');
  await expect(page.getByTestId('dashboard-revenue')).toContainText('2024-12-28 – 2024-12-30');
  await expect(page.getByTestId('dashboard-open-ar')).toContainText('2024-12-30');
  expect(reads.sort()).toEqual([...saved.keys()].sort());
});

test('BI-KPI-FI-UI-006 network failure leaves dates and a retry path', async ({ page, pageErrors }) => {
  pageErrors.allow(/ERR_CONNECTION|ERR_TIMED_OUT/);
  let fail = true;
  await page.route('**/api/v1/bi/dashboard/**', route => fail && route.request().url().includes('/revenue?')
    ? route.abort('timedout')
    : route.fulfill({ json: { key: 'openAr', amount: '0', currency: 'TWD', manifestId: 8,
      capturedAt: '2026-12-03T09:00:00+08:00', expiresAt: '2026-12-03T09:10:00+08:00', sourceCount: 0 } }));
  await page.goto('/bi/dashboard');
  await page.locator('input[name="from"]').fill('2026-12-01');
  await page.locator('input[name="through"]').fill('2026-12-03');
  await page.getByRole('button', { name: '查詢指標' }).click();
  await expect(page.getByTestId('dashboard-revenue').getByRole('alert').first()).toBeVisible();
  await expect(page.locator('input[name="from"]')).toHaveValue('2026-12-01');
  await expect(page.getByTestId('open-ar-value')).toHaveText('TWD 0.00');
  fail = false;
  await page.getByRole('button', { name: '查詢指標' }).click();
  await expect(page.getByTestId('revenue-value')).toHaveText('TWD 0.00');
});

test.describe('BI-KPI-FI-UI-005 denied dashboard', () => {
  test.use({ authorization: { ...E2E_AUTHORIZATION, isFullAccess: false, permissions: [] } });
  test('shows a distinct forbidden state without requesting FI values', async ({ page }) => {
    let reads = 0;
    await page.route('**/api/v1/bi/dashboard/**', route => { reads++; return route.abort(); });
    await page.goto('/bi/dashboard');
    await expect(page).toHaveURL(/\/forbidden/);
    expect(reads).toBe(0);
    await page.screenshot({ path: '../qa/BI/screenshots/6.18-denied-light-zh-Hant.png', fullPage: true });
    await chooseTheme(page, 'dark');
    await page.screenshot({ path: '../qa/BI/screenshots/6.18-denied-dark-zh-Hant.png', fullPage: true });
  });
});

test.describe('BI-KPI-CNT dashboard count cards', () => {
  test.use({ authorization: { ...E2E_AUTHORIZATION, isFullAccess: true } });
  const count = (key: string, value: number, manifestId: number, capturedAt: string, sourceCount: number) => ({
    key, count: value, manifestId, capturedAt, expiresAt: '2026-12-03T09:10:00+08:00', sourceCount });
  const money = (key: string, amount: string) => ({ key, amount, currency: 'TWD', manifestId: 1,
    capturedAt: '2026-12-03T09:00:00+08:00', expiresAt: '2026-12-03T09:10:00+08:00', sourceCount: 1 });

  test('BI-KPI-CNT-E2E-001 approved orders and low stock show saved counts next to the FI cards in three languages and themes', async ({ page }) => {
    const requests: string[] = [];
    await page.route('**/api/v1/bi/dashboard/**', route => {
      const url = new URL(route.request().url());
      requests.push(`${url.pathname}${url.search}`);
      const kind = url.pathname.split('/').pop();
      const prior = url.searchParams.get('from') === '2026-11-28' || url.searchParams.get('asOf') === '2026-11-30';
      if (kind === 'approved-orders') return route.fulfill({ json: count('approvedOrders', prior ? 3 : 1204, prior ? 31 : 32, '2026-12-03T09:02:00+08:00', prior ? 4 : 1300) });
      if (kind === 'low-stock') return route.fulfill({ json: count('lowStock', prior ? 5 : 2, prior ? 41 : 42, prior ? '2026-12-03T09:04:00+08:00' : '2026-12-03T09:03:00+08:00', 6) });
      return route.fulfill({ json: money(kind === 'revenue' ? 'revenue' : 'openAr', '10') });
    });
    await page.goto('/bi/dashboard');
    await page.locator('input[name="from"]').fill('2026-12-01');
    await page.locator('input[name="through"]').fill('2026-12-03');
    await page.getByRole('button', { name: '查詢指標' }).click();
    await expect(page.getByTestId('approved-orders-value')).toHaveText('1,204');
    await expect(page.getByTestId('low-stock-value')).toHaveText('2');
    const orders = page.getByTestId('dashboard-approved-orders');
    const stock = page.getByTestId('dashboard-low-stock');
    await expect(orders).toContainText('已核准銷售訂單');
    await expect(orders).toContainText('本期: 2026-12-01 – 2026-12-03');
    await expect(orders).toContainText('前期: 2026-11-28 – 2026-11-30');
    await expect(orders).toContainText('前期數量: 3');
    await expect(orders).toContainText('來源筆數: 1300');
    await expect(orders).toContainText('2026-12-03 09:02:00 (UTC+8)');
    await expect(stock).toContainText('截至: 2026-12-03');
    await expect(stock).toContainText('前期截至: 2026-11-30');
    await expect(stock).toContainText('已設安全庫存的品項: 6');
    await expect(stock).toContainText('沒有設定大於零安全庫存的品項不計算');
    await expect(page.getByTestId('low-stock-prior-cutoff')).toContainText('2026-12-03 09:04:00');
    await expect(page.getByTestId('revenue-value')).toHaveText('TWD 10.00');
    expect(requests).toEqual(expect.arrayContaining([
      '/api/v1/bi/dashboard/approved-orders?from=2026-12-01&through=2026-12-03',
      '/api/v1/bi/dashboard/approved-orders?from=2026-11-28&through=2026-11-30',
      '/api/v1/bi/dashboard/low-stock?asOf=2026-12-03',
      '/api/v1/bi/dashboard/low-stock?asOf=2026-11-30',
    ]));
    expect(requests).toHaveLength(8);
    await page.screenshot({ path: '../qa/BI/screenshots/6.18-counts-light-zh-Hant.png', fullPage: true });
    await chooseTheme(page, 'dark');
    await page.screenshot({ path: '../qa/BI/screenshots/6.18-counts-dark-zh-Hant.png', fullPage: true });
    await chooseLanguage(page, 'zh-Hans');
    await expect(orders).toContainText('已核准销售订单');
    await chooseLanguage(page, 'en');
    await expect(stock).toContainText('Low stock items');
    await expect(stock).toContainText('Items without a positive safety threshold are not counted.');
    await page.screenshot({ path: '../qa/BI/screenshots/6.18-counts-dark-en.png', fullPage: true });
  });

  test.describe('owner grants only', () => {
    test.use({ authorization: grant('BI.DASHBOARD.VIEW', 'SAL.ORDER.VIEW', 'INV.SAFETY_STOCK.VIEW') });

    test('BI-KPI-CNT-E2E-002 an incomplete low-stock source keeps the approved order count and FI cards are not requested', async ({ page, pageErrors }) => {
      pageErrors.allow(/status of 422/);
      const requests: string[] = [];
      await page.route('**/api/v1/bi/dashboard/**', route => {
        const url = new URL(route.request().url());
        requests.push(url.pathname);
        return url.pathname.endsWith('/low-stock')
          ? route.fulfill({ status: 422, json: { errorCode: 'INV.LOW_STOCK.SOURCE_INCOMPLETE' } })
          : route.fulfill({ json: count('approvedOrders', 0, 9, '2026-12-03T09:02:00+08:00', 0) });
      });
      await page.goto('/bi/dashboard');
      await page.locator('input[name="from"]').fill('2026-12-01');
      await page.locator('input[name="through"]').fill('2026-12-03');
      await page.getByRole('button', { name: '查詢指標' }).click();
      await expect(page.getByTestId('approved-orders-value')).toHaveText('0');
      await expect(page.getByTestId('dashboard-low-stock').getByRole('alert').first()).toContainText('已過帳來源資料不完整');
      await expect(page.getByTestId('low-stock-value')).toHaveCount(0);
      await expect(page.getByTestId('dashboard-revenue')).toHaveCount(0);
      await expect(page.getByTestId('dashboard-open-ar')).toHaveCount(0);
      expect(requests.every(path => path.endsWith('/approved-orders') || path.endsWith('/low-stock'))).toBe(true);
      expect(requests).toHaveLength(4);
      await page.screenshot({ path: '../qa/BI/screenshots/6.18-counts-partial-light-zh-Hant.png', fullPage: true });
    });
  });
});
