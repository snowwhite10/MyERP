import { Page } from '@playwright/test';
import { chooseTheme, expect, openHome, test } from '../support/fixtures';

const DARK_LINK = 'link#erp-theme-dark';

/** 暗色 ng-zorro 樣式表已實際載入（不只是插入了 <link>）：CSSOM 中有規則。 */
function darkStylesheetRuleCount(page: Page): Promise<number> {
  return page.evaluate(() => {
    const link = document.getElementById('erp-theme-dark') as HTMLLinkElement | null;
    const sheet = link?.sheet;
    if (!sheet) {
      return 0;
    }
    try {
      return sheet.cssRules.length;
    } catch {
      return 0;
    }
  });
}

function bodyBackground(page: Page): Promise<string> {
  return page.evaluate(() => getComputedStyle(document.body).backgroundColor);
}

test.describe('主題切換', () => {
  test('亮色為預設，不載入暗色樣式', async ({ page }) => {
    await openHome(page);

    await expect(page.locator('html')).not.toHaveClass(/erp-dark/);
    await expect(page.locator(DARK_LINK)).toHaveCount(0);
    expect(await bodyBackground(page)).toBe('rgb(245, 247, 250)');
  });

  test('切換暗色：載入 theme-dark.css、套用暗色變數，重新整理後保留', async ({ page }) => {
    await openHome(page);

    const cssResponse = page.waitForResponse((response) => response.url().endsWith('/theme-dark.css'));
    await chooseTheme(page, 'dark');
    expect((await cssResponse).status()).toBe(200);

    await expect(page.locator('html')).toHaveClass(/erp-dark/);
    await expect(page.locator(DARK_LINK)).toHaveAttribute('href', 'theme-dark.css');
    await expect.poll(() => darkStylesheetRuleCount(page)).toBeGreaterThan(100);
    await expect.poll(() => bodyBackground(page)).toBe('rgb(20, 20, 20)');
    expect(await page.evaluate(() => getComputedStyle(document.body).color)).toBe('rgb(230, 230, 230)');
    await expect(page.getByTestId('home-title')).toHaveCSS('color', 'rgb(230, 230, 230)');

    await page.reload();
    await expect(page.getByTestId('home-title')).toBeVisible();
    await expect(page.locator('html')).toHaveClass(/erp-dark/);
    await expect.poll(() => darkStylesheetRuleCount(page)).toBeGreaterThan(100);
    expect(await page.evaluate(() => localStorage.getItem('myerp.theme'))).toBe('dark');
  });

  test('切回亮色時移除暗色樣式', async ({ page }) => {
    await openHome(page);
    await chooseTheme(page, 'dark');
    await expect(page.locator(DARK_LINK)).toHaveCount(1);

    await chooseTheme(page, 'light');

    await expect(page.locator('html')).not.toHaveClass(/erp-dark/);
    await expect(page.locator(DARK_LINK)).toHaveCount(0);
    await expect.poll(() => bodyBackground(page)).toBe('rgb(245, 247, 250)');
  });

  test('跟隨系統：作業系統為暗色時套用暗色', async ({ page }) => {
    await page.emulateMedia({ colorScheme: 'dark' });
    await openHome(page);

    await expect(page.locator('html')).toHaveClass(/erp-dark/);
    await expect(page.locator(DARK_LINK)).toHaveCount(1);

    await page.emulateMedia({ colorScheme: 'light' });
    await expect(page.locator('html')).not.toHaveClass(/erp-dark/);
  });

  test('原生控制項與側欄在亮暗主題都對齊設計 token（WU-UI-NATIVE-CONTROLS、WU-UI-SIDER-HEIGHT）', async ({ page }) => {
    await openHome(page);
    for (const theme of ['light', 'dark'] as const) {
      await chooseTheme(page, theme);
      await expect.poll(() => bodyBackground(page)).toBe(theme === 'dark' ? 'rgb(20, 20, 20)' : 'rgb(245, 247, 250)');
      const result = await page.evaluate(() => {
        const host = document.createElement('div');
        host.innerHTML = '<label><input type="checkbox"> Active</label><select><option>None</option></select>'
          + '<input type="date"><input type="file">';
        document.body.append(host);
        const token = (name: string) => {
          const probe = document.createElement('i');
          probe.style.color = `var(${name})`;
          document.body.append(probe);
          const value = getComputedStyle(probe).color;
          probe.remove();
          return value;
        };
        const [checkbox, select, date, file] = [...host.querySelectorAll('input[type=checkbox], select, input[type=date], input[type=file]')];
        const selectStyle = getComputedStyle(select);
        const button = getComputedStyle(file, '::file-selector-button');
        const menu = getComputedStyle(document.querySelector('[data-testid="layout-menu"]')!);
        const sider = document.querySelector('[data-testid="layout-sider"]')!;
        const out = {
          border: token('--erp-color-border'), container: token('--erp-color-bg-container'),
          selectBorder: selectStyle.borderTopColor, selectBackground: selectStyle.backgroundColor, selectHeight: selectStyle.height,
          selectRadius: selectStyle.borderTopLeftRadius, selectArrow: selectStyle.backgroundImage, selectAppearance: selectStyle.appearance,
          dateBorder: getComputedStyle(date).borderTopColor, dateHeight: getComputedStyle(date).height,
          fileButtonBorder: button.borderTopColor, fileButtonHeight: button.height,
          checkboxGap: getComputedStyle(checkbox).marginInlineEnd,
          menuBackground: menu.backgroundColor, menuBorder: menu.borderInlineEndWidth,
          siderBackground: getComputedStyle(sider).backgroundColor,
        };
        host.remove();
        return out;
      });
      expect(result.selectBorder).toBe(result.border);
      expect(result.selectBackground).toBe(result.container);
      expect(result.selectHeight).toBe('32px');
      expect(result.selectRadius).toBe('6px');
      expect(result.selectAppearance).toBe('none');
      expect(result.selectArrow).toContain('data:image/svg+xml');
      expect(result.dateBorder).toBe(result.border);
      expect(Number.parseFloat(result.dateHeight)).toBeGreaterThanOrEqual(32);
      expect(result.fileButtonBorder).toBe(result.border);
      expect(result.fileButtonHeight).toBe('32px');
      expect(result.checkboxGap).toBe('8px');
      // 側欄底色由 sider 畫到頁底，根選單透明且沒有自己的右框
      expect(result.menuBackground).toBe('rgba(0, 0, 0, 0)');
      expect(result.menuBorder).toBe('0px');
      expect(result.siderBackground).toBe(result.container);
    }
  });
});
