import { expect, type Locator } from '@playwright/test';

/**
 * WCAG 2.1 contrast of an element's rendered text color against the first opaque ancestor background
 * (https://www.w3.org/TR/WCAG21/#dfn-contrast-ratio). Used by E2E to keep error text readable in light and dark themes
 * (WU-UI-ERRCOLOR: `--erp-status-error` is a tag background, not a text color).
 */
export async function textContrast(locator: Locator): Promise<number> {
  return locator.evaluate((element) => {
    const rgb = (value: string): number[] | null => {
      const match = /rgba?\(([^)]+)\)/.exec(value);
      if (!match) return null;
      const parts = match[1].split(/[\s,/]+/).filter(Boolean).map(Number);
      return parts.length > 3 && parts[3] === 0 ? null : parts.slice(0, 3);
    };
    const luminance = ([r, g, b]: number[]): number => {
      const linear = (c: number) => { const s = c / 255; return s <= 0.04045 ? s / 12.92 : Math.pow((s + 0.055) / 1.055, 2.4); };
      return 0.2126 * linear(r) + 0.7152 * linear(g) + 0.0722 * linear(b);
    };
    const text = rgb(getComputedStyle(element).color) ?? [0, 0, 0];
    let background: number[] | null = null;
    for (let node: Element | null = element; node && !background; node = node.parentElement) {
      background = rgb(getComputedStyle(node).backgroundColor);
    }
    const [a, b] = [luminance(text), luminance(background ?? [255, 255, 255])];
    return (Math.max(a, b) + 0.05) / (Math.min(a, b) + 0.05);
  });
}

/** Asserts every matched element is readable text (AA 4.5:1 by default). */
export async function expectReadableText(locator: Locator, minimum = 4.5): Promise<void> {
  const count = await locator.count();
  expect(count, 'no element to check').toBeGreaterThan(0);
  for (let index = 0; index < count; index++) {
    const item = locator.nth(index);
    const ratio = await textContrast(item);
    expect(ratio, `contrast of "${(await item.textContent())?.trim()}"`).toBeGreaterThanOrEqual(minimum);
  }
}

/**
 * Asserts the visible border of an input (or of its ng-zorro affix wrapper) is red when invalid, or not red otherwise.
 * "Red" means the red channel clearly dominates, so both ng-zorro's nzStatus="error" and `--erp-color-error-text` pass.
 */
export async function expectErrorBorder(input: Locator, invalid = true): Promise<void> {
  await expect.poll(() => input.evaluate((element) => {
    const box = element.closest('.ant-input-affix-wrapper') ?? element;
    const [r, g, b] = (/rgba?\(([^)]+)\)/.exec(getComputedStyle(box).borderTopColor)?.[1] ?? '0,0,0')
      .split(/[\s,/]+/).filter(Boolean).map(Number);
    return r - Math.max(g, b) > 60;
  }), `${invalid ? 'red' : 'normal'} border`).toBe(invalid);
}

/**
 * Asserts a focused invalid field keeps its red border and shows a red (not the primary blue) focus ring
 * (WU-P0-INVALID-FOCUS): border, any visible outline and every box-shadow color must be red-dominant, and some
 * focus indicator (outline or box-shadow) must be present.
 */
export async function expectErrorFocus(input: Locator): Promise<void> {
  await expect.poll(() => input.evaluate((element) => {
    const box = element.closest('.ant-input-affix-wrapper') ?? element;
    const style = getComputedStyle(box);
    const own = getComputedStyle(element);
    const red = (color: string) => {
      const [r, g, b] = (/rgba?\(([^)]+)\)/.exec(color)?.[1] ?? '0,0,0').split(/[\s,/]+/).filter(Boolean).map(Number);
      return r - Math.max(g, b) > 60;
    };
    const problems: string[] = [];
    if (document.activeElement !== element) problems.push('not focused');
    if (!red(style.borderTopColor)) problems.push(`border ${style.borderTopColor}`);
    const outline = own.outlineStyle !== 'none' && parseFloat(own.outlineWidth) > 0;
    if (outline && !red(own.outlineColor)) problems.push(`outline ${own.outlineColor}`);
    const shadows = style.boxShadow === 'none' ? [] : style.boxShadow.match(/rgba?\([^)]+\)/g) ?? [];
    for (const shadow of shadows) if (!red(shadow)) problems.push(`shadow ${shadow}`);
    if (!outline && !shadows.length) problems.push('no focus indicator');
    return problems.join('; ');
  }), 'focused invalid field keeps a red border and red focus ring').toBe('');
}

/**
 * Asserts an ng-zorro alert in the light theme has a clearly tinted light background in its own hue, a tinted border and
 * readable text (WU-P0-ALERT-LIGHT): the derived `colorPalette(@success-color, 1)` of the dark macaron green was a grey
 * green (#afbab1) that read as a disabled panel. "Light" means every channel is at least 225; "tinted" means the expected
 * channel leads (success: green, info: blue, warning: red over blue, error: red) by a visible margin.
 */
export async function expectClearLightAlert(alert: Locator, type: 'success' | 'info' | 'warning' | 'error'): Promise<void> {
  await expect.poll(() => alert.evaluate((element, kind) => {
    const box = element.classList.contains('ant-alert') ? element : element.querySelector('.ant-alert');
    if (!box) return 'no .ant-alert';
    const channels = (color: string) => (/rgba?\(([^)]+)\)/.exec(color)?.[1] ?? '0,0,0').split(/[\s,/]+/).filter(Boolean).map(Number);
    const leads = ([r, g, b]: number[], margin: number) => kind === 'success' ? g - Math.max(r, b) >= margin
      : kind === 'info' ? b - Math.max(r, g) >= margin : kind === 'warning' ? r - b >= margin * 2 : r - Math.max(g, b) >= margin;
    const style = getComputedStyle(box);
    const background = channels(style.backgroundColor);
    const border = channels(style.borderTopColor);
    const problems: string[] = [];
    if (Math.min(...background) < 225) problems.push(`background not light ${style.backgroundColor}`);
    if (!leads(background, 6)) problems.push(`background not ${kind} tinted ${style.backgroundColor}`);
    if (!leads(border, 20)) problems.push(`border not ${kind} tinted ${style.borderTopColor}`);
    return problems.join('; ');
  }, type), `${type} alert has a clear light ${type} background`).toBe('');
  await expectReadableText(alert.locator('.ant-alert-message'));
}
