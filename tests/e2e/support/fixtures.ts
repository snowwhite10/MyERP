import { expect, Locator, Page, test as base } from '@playwright/test';

/**
 * 共用 fixture：
 * - pageErrors（自動）：收集 console error、未捕捉例外、API 5xx，並檢查可見的未翻譯 key。
 *   預期故障須分別以 allow / allowApi5xx 明確登記。
 */
export interface PageErrors {
  readonly messages: string[];
  allow(pattern: RegExp): void;
  allowApi5xx(path: RegExp, status: number): void;
}

/** 與前端 AuthService 相同的 localStorage 鍵（PreferenceStorage 前綴 `myerp.`）。 */
export const AUTH_STORAGE_KEY = 'myerp.auth.session';

/** E2E 用的假 Session：只有前端檢查到期時間，靜態站台不會驗證 Token。 */
export const E2E_SESSION = {
  accessToken: 'e2e-access',
  accessTokenExpiresAt: '2099-12-31T00:00:00+08:00',
  refreshToken: 'e2e-refresh',
  refreshTokenExpiresAt: '2099-12-31T00:00:00+08:00',
  tokenType: 'Bearer',
  username: 'admin',
};

/** 假授權回應：admin 全權，兩間公司（台北為預設）。靜態站台沒有 API，由 context.route 提供（ADR-013）。 */
export const E2E_AUTHORIZATION = {
  companies: [
    { id: 1, code: 'TW01', name: 'Taipei', isDefault: true },
    { id: 2, code: 'HK01', name: 'Hong Kong', isDefault: false },
  ],
  companyId: 1,
  isFullAccess: true,
  permissions: [] as { code: string; dataScope: string }[],
};

export const test = base.extend<{ signedIn: boolean; session: void; authorization: typeof E2E_AUTHORIZATION; authorizationApi: string[]; pageErrors: PageErrors }>({
  /** 預設以已登入狀態開啟頁面；登入流程測試用 `test.use({ signedIn: false })`。 */
  signedIn: [true, { option: true }],

  // 每個分頁只在第一次載入前寫入 Session；新分頁也會初始化，登出後重新整理不會重新寫入（ADR-013）
  session: [
    async ({ page, signedIn }, use) => {
      if (signedIn) {
        await page.context().addInitScript(
          ({ key, value }) => {
            if (!sessionStorage.getItem('e2e.seeded')) {
              localStorage.setItem(key, value);
              sessionStorage.setItem('e2e.seeded', '1');
            }
          },
          { key: AUTH_STORAGE_KEY, value: JSON.stringify(E2E_SESSION) },
        );
      }
      await use();
    },
    { auto: true },
  ],

  /** 測試可用 `test.use({ authorization: {...} })` 換成受限權限。 */
  authorization: [E2E_AUTHORIZATION, { option: true }],

  /** 整個瀏覽器 context 模擬授權 API；回傳每次請求帶的 X-Company-Id（未帶為空字串）。 */
  authorizationApi: [
    async ({ page, authorization }, use) => {
      const companyHeaders: string[] = [];
      await page.context().route('**/api/v1/sys/notifications/unread-count', (route) => route.fulfill({ json: { count: 0 } }));
      // 客戶／供應商頁載入的付款條件與結算方式選項（ADR-047）預設為空；測試後註冊的 route 優先。
      await page.context().route(/\/api\/v1\/md\/(payment-terms|settlement-methods)\?/, (route) => route.request().method() === 'GET'
        ? route.fulfill({ json: { items: [], page: 1, pageSize: 100, totalCount: 0 } }) : route.fallback());
      // 訂單新增／修改保存後的唯讀信用預覽（ADR-174）預設額度內；需要其他結果的測試自行註冊 route。
      await page.context().route(/\/api\/v1\/sal\/credit-checks\/\d+\?orderId=\d+$/, (route) => {
        const url = new URL(route.request().url());
        return route.fulfill({ json: { customerId: Number(url.pathname.split('/').pop()), orderId: Number(url.searchParams.get('orderId')),
          status: 'WithinLimit', reasonCode: null, evaluationDate: '2028-02-29', baseCurrency: 'TWD', limit: 100000,
          postedOpenAr: 0, otherCommitments: 0, candidate: 0, headroom: 100000, excess: null, limitVersion: 1, requiresRecheck: true } });
      });
      // 單據列印的公司抬頭（ADR-310）：預設只有公司名稱；需要 Logo、頁尾或錯誤的測試自行註冊 route。
      await page.context().route('**/api/v1/sys/print-header', (route) => route.fulfill({ json: { companyName: 'Taipei', address: '',
        postalCode: '', phone: '', fax: '', purchaseOrderFooter: '', salesDeliveryFooter: '', logo: null, stamp: null } }));
      await page.context().route('**/api/v1/sys/auth/authorization', async (route) => {
        const requested = route.request().headers()['x-company-id'] ?? '';
        companyHeaders.push(requested);
        const companyId = requested ? Number(requested) : authorization.companyId;
        await route.fulfill({ json: { ...authorization, companyId } });
      });
      await use(companyHeaders);
    },
    { auto: true },
  ],

  pageErrors: [
    async ({ page }, use) => {
      const messages: string[] = [];
      const allowed: RegExp[] = [];
      const allowedApi5xx: { path: RegExp; status: number }[] = [];
      page.on('console', (message) => {
        if (message.type() === 'error') {
          messages.push(`console: ${message.text()}`);
        }
      });
      page.on('pageerror', (error) => messages.push(`pageerror: ${error.message}`));
      page.on('response', (response) => {
        const status = response.status();
        const url = new URL(response.url());
        if (status >= 500 && status <= 599 && url.pathname.startsWith('/api/')) {
          messages.push(`api5xx: ${status} ${url.pathname}${url.search}`);
        }
      });

      await use({ messages, allow: (pattern) => allowed.push(pattern),
        allowApi5xx: (path, status) => allowedApi5xx.push({ path, status }) });

      if (!page.isClosed()) {
        const untranslated = await page.evaluate(() => {
          const key = /(?:^|\s)((?:common|layout|errors|sys|md|inv|pur|sd|fi|co|bi|pp|qm|pm|crm|hr|ps|scm)(?:\.[a-zA-Z][\w-]*)+)(?=$|\s)/g;
          const found = new Set<string>();
          const visible = (element: Element): boolean => {
            if (!element.getClientRects().length) return false;
            for (let current: Element | null = element; current; current = current.parentElement) {
              const style = getComputedStyle(current);
              if (style.visibility === 'hidden' || style.display === 'none') return false;
            }
            return true;
          };
          const inspect = (value: string) => {
            for (const match of value.matchAll(key)) found.add(match[1]);
          };
          const walker = document.createTreeWalker(document.body, NodeFilter.SHOW_TEXT);
          while (walker.nextNode()) {
            const parent = walker.currentNode.parentElement;
            if (parent && !parent.closest('script,style,template') && visible(parent)) {
              inspect(walker.currentNode.textContent ?? '');
            }
          }
          for (const element of document.querySelectorAll('[placeholder],[title],[aria-label]')) {
            if (visible(element)) {
              for (const name of ['placeholder', 'title', 'aria-label']) inspect(element.getAttribute(name) ?? '');
            }
          }
          return [...found];
        });
        messages.push(...untranslated.map(key => `i18n: ${key}`));
      }

      const unexpected = messages.filter((message) => {
        if (message.startsWith('api5xx: ')) {
          const match = /^api5xx: (\d{3}) (.+)$/.exec(message);
          return !match || !allowedApi5xx.some(({ path, status }) =>
            status === Number(match[1]) && path.test(match[2]));
        }
        if (message.startsWith('i18n: ')) return true;
        return !allowed.some((pattern) => pattern.test(message));
      });
      expect(unexpected, '瀏覽器不應有意外 console error、未處理 Promise rejection、API 5xx 或未翻譯 key').toEqual([]);
    },
    { auto: true },
  ],
});

export { expect };

/** 開啟首頁並等待框架與標題出現。 */
export async function openHome(page: Page): Promise<void> {
  await page.goto('/');
  await expect(page.getByTestId('home-title')).toBeVisible();
}

/**
 * 展開左側選單群組並等待展開動畫結束，之後才可點選子項目。動畫期間點擊會先捲動未展開完的子選單，
 * 容器長高後項目隨即移走；主機忙碌時按下與放開滑鼠落在不同項目，頁面不會跳轉。ng-zorro 在動畫完成後把子選單高度設為 auto。
 */
export async function openMenuGroup(page: Page, testId: string): Promise<void> {
  const group = page.getByTestId(testId);
  await group.click();
  await expect(group.locator('> .ant-menu-sub')).toHaveAttribute('style', /height:\s*auto/);
}

/** 由下拉選單選擇主題模式（light / dark / system）。 */
export async function chooseTheme(page: Page, mode: 'light' | 'dark' | 'system'): Promise<void> {
  await page.getByTestId('layout-theme').click();
  await pickDropdownItem(page, `layout-theme-${mode}`);
}

/** 由下拉選單選擇介面語言。 */
export async function chooseLanguage(page: Page, code: 'zh-Hant' | 'zh-Hans' | 'en'): Promise<void> {
  await page.getByTestId('layout-language').click();
  await pickDropdownItem(page, `layout-language-${code}`);
}

/**
 * 點選下拉選單項目並等待選單關閉。ng-zorro 下拉有開關動畫，
 * 不等關閉就再次開啟時，可能點到正在移除的舊選單項目。
 */
async function pickDropdownItem(page: Page, testId: string): Promise<void> {
  const item = page.getByTestId(testId);
  await expect(item).toBeVisible();
  // Locator.click() scrollIntoView can scroll the long form after CDK has positioned
  // this overlay. The item then moves above the viewport and the click misses it.
  const box = await item.boundingBox();
  if (!box) throw new Error(`Dropdown ${testId} has no visible bounding box`);
  await page.mouse.click(box.x + box.width / 2, box.y + box.height / 2);
  try {
    await expect(item).toBeHidden();
  } catch (error) {
    const state = await page.evaluate((id) => {
      const option = document.querySelector<HTMLElement>(`[data-testid="${id}"]`);
      const dropdown = option?.closest<HTMLElement>('.ant-dropdown');
      const triggerId = id.startsWith('layout-language-') ? 'layout-language' : 'layout-theme';
      const trigger = document.querySelector<HTMLElement>(`[data-testid="${triggerId}"]`);
      return {
        htmlLang: document.documentElement.lang,
        darkMode: document.documentElement.classList.contains('erp-dark'),
        optionPresent: !!option,
        optionClass: option?.className ?? null,
        optionSelected: option?.classList.contains('ant-dropdown-menu-item-selected') ?? null,
        dropdownClass: dropdown?.className ?? null,
        triggerClass: trigger?.className ?? null,
        triggerExpanded: trigger?.getAttribute('aria-expanded') ?? null,
        overlayCount: document.querySelectorAll('.ant-dropdown').length,
        animations: dropdown?.getAnimations().map(animation => animation.playState) ?? [],
      };
    }, testId);
    throw new Error(`Dropdown ${testId} stayed visible after click: ${JSON.stringify(state)}`, { cause: error });
  }
}

/**
 * 圖表容器內的 canvas 已有實際繪製內容：尺寸大於 0，且至少有一個不透明像素。
 * 只檢查 DOM 有 canvas 不夠，G2 渲染失敗時仍會留下空白 canvas。
 */
export async function expectCanvasPainted(chart: Locator): Promise<void> {
  const canvas = chart.locator('canvas').first();
  await expect(canvas).toBeVisible();
  await expect
    .poll(
      () =>
        canvas.evaluate((element: HTMLCanvasElement) => {
          if (element.width === 0 || element.height === 0) {
            return 0;
          }
          const context = element.getContext('2d');
          if (!context) {
            return 0;
          }
          const pixels = context.getImageData(0, 0, element.width, element.height).data;
          let painted = 0;
          for (let i = 3; i < pixels.length; i += 4) {
            if (pixels[i] > 0) {
              painted++;
            }
          }
          return painted;
        }),
      { message: '圖表 canvas 應有繪製內容' },
    )
    .toBeGreaterThan(0);
}
