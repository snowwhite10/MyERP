// Screen layout extraction for the SRS 4.5 wireframes (WU-DOC-P1-SRS-PROTO-ONLY, ADR-295). Runs in the page and
// returns the visible blocks of a screen (texts, controls, buttons, tables, boxes, charts) with their positions, so
// DocGen can draw a wireframe with the same sections and field order. Tables keep at most MAX_ROWS body rows.
const MAX_ROWS = 5;

function extract(maxRows) {
  document.activeElement?.blur?.();
  window.scrollTo(0, 0);
  for (const body of document.querySelectorAll('tbody')) {
    [...body.children].filter(row => !row.classList.contains('ant-table-measure-row')).slice(maxRows).forEach(row => row.remove());
  }

  const round = Math.round;
  const clean = text => (text ?? '').replace(/\s+/g, ' ').trim();
  const modalWrap = [...document.querySelectorAll('.ant-modal-content')].find(e => e.getBoundingClientRect().width > 0) ?? null;
  const sider = document.querySelector('.erp-layout__sider');
  const header = document.querySelector('.erp-layout__header');
  const frame = !!sider && !!header;
  const originX = frame ? round(sider.getBoundingClientRect().right) : 0;
  const originY = frame ? round(header.getBoundingClientRect().bottom) : 0;

  // Visible rectangle after ancestor clipping, or null.
  function visible(element, rect) {
    if (rect.width < 2 || rect.height < 2) return null;
    let { left, top, right, bottom } = rect;
    for (let e = element; e && e !== document.documentElement; e = e.parentElement) {
      const style = getComputedStyle(e);
      if (style.display === 'none' || style.visibility === 'hidden' || Number(style.opacity) === 0) return null;
      if (e === document.body) break;
      if (style.overflowX !== 'visible' || style.overflowY !== 'visible' || style.clip !== 'auto') {
        const r = e.getBoundingClientRect();
        left = Math.max(left, r.left); top = Math.max(top, r.top); right = Math.min(right, r.right); bottom = Math.min(bottom, r.bottom);
      }
    }
    return right - left < 2 || bottom - top < 2 ? null : { left, top, right, bottom };
  }
  const colour = value => (value.match(/[\d.]+/g) ?? []).map(Number);
  const opaque = value => { const c = colour(value); return c.length === 3 || (c.length === 4 && c[3] > 0.05); };
  const luminance = value => { const c = colour(value); return (0.3 * c[0] + 0.59 * c[1] + 0.11 * c[2]) / 255; };
  const words = value => (value ?? '').replace(/[-_]/g, ' ');
  function names(e) {
    const ids = (e.getAttribute('aria-labelledby') ?? '').split(' ').filter(Boolean).map(id => document.getElementById(id)?.textContent);
    const inner = e.querySelector?.('input, select, textarea');
    const own = [e, inner].filter(Boolean).flatMap(x => [x.getAttribute('aria-label'), ...[...(x.labels ?? [])].map(l => l.childElementCount ? [...l.childNodes].filter(n => n.nodeType === 3 || n.matches?.('span')).map(n => n.textContent).join(' ') : l.textContent),
      x.getAttribute('placeholder'), words(x.getAttribute('data-testid')), words(x.getAttribute('name')), words(x.getAttribute('formcontrolname'))]);
    const item = e.closest('.ant-form-item')?.querySelector('label')?.textContent;
    return clean([...new Set([...own, item, ...ids].map(clean).filter(Boolean))].join(' | ')).slice(0, 160);
  }

  // Fixed table columns lie on top of the scrolled columns: text under them is not visible.
  const fixedCells = [...document.querySelectorAll('th, td')].filter(cell => getComputedStyle(cell).position === 'sticky').map(cell => ({ cell, r: cell.getBoundingClientRect() }));
  const covered = (e, r) => !fixedCells.some(f => f.cell.contains(e)) &&
    fixedCells.some(f => (r.left + r.right) / 2 > f.r.left && (r.left + r.right) / 2 < f.r.right && (r.top + r.bottom) / 2 > f.r.top && (r.top + r.bottom) / 2 < f.r.bottom);

  const out = [];
  const isControl = e => e.matches('input:not([type=hidden]), select, textarea, .ant-select, .ant-input-number, .ant-switch, .ant-picker');
  // `e` is a text node, or an element that holds nothing but text nodes (the framework splits one phrase into several).
  function addText(e, layer) {
    const text = clean(e.textContent);
    if (!text) return;
    const range = document.createRange();
    range.selectNodeContents(e);
    const rect = range.getBoundingClientRect();
    const owner = e.nodeType === 3 ? e.parentElement : e;
    const shown = visible(owner, rect);
    if (!shown || covered(owner, shown) || shown.right - shown.left < Math.min(rect.width, 12) * 0.5) return;
    const style = getComputedStyle(owner);
    // A phrase that starts in the middle of a line and wraps: the first line is indented.
    const indent = round((range.getClientRects()[0]?.left ?? rect.left) - rect.left);
    add('text', shown, layer, { t: text, i: indent > 2 ? indent : undefined, s: round(parseFloat(style.fontSize)), b: Number(style.fontWeight) >= 600 ? 1 : undefined, a: style.textAlign === 'right' || style.textAlign === 'end' ? 'r' : undefined });
  }
  function walk(e, layer) {
    if (e.nodeType === 3) { addText(e, layer); return; }
    if (e.nodeType !== 1 || (layer === 0 && e === modalWrap) || e.matches('script, style, option, .ant-modal-container, .erp-layout__sider, .erp-layout__header, .cdk-visually-hidden, .sr-only')) return;
    const style = getComputedStyle(e);
    if (style.display === 'none') return;
    const shown = visible(e, e.getBoundingClientRect());
    if (isControl(e)) {
      const type = (e.getAttribute('type') ?? '').toLowerCase();
      if (type === 'checkbox' || type === 'radio') {
        // The library hides the native box (opacity 0) behind a styled one: use the wrapper.
        const box = e.closest('.ant-checkbox, .ant-radio') ?? e;
        const rect = visible(box, box.getBoundingClientRect());
        if (rect) add(type === 'radio' ? 'radio' : 'check', rect, layer, { v: e.checked ? 1 : undefined, n: names(e) || clean(e.closest('label')?.textContent) });
        return;
      }
      if (!shown) return;
      if (e.matches('.ant-switch')) { add('switch', shown, layer, { v: e.classList.contains('ant-switch-checked') ? 1 : undefined, n: names(e) }); return; }
      const field = e.matches('.ant-input-number, .ant-picker') ? e.querySelector('input') : e;
      const date = type.startsWith('date') || type === 'month' || e.matches('.ant-picker');
      const select = e.matches('select, .ant-select');
      const value = e.matches('select') ? clean(e.selectedOptions[0]?.textContent)
        : e.matches('.ant-select') ? clean([...e.querySelectorAll('.ant-select-selection-item')].map(i => i.textContent).join(', '))
          : type === 'password' ? '' : clean(field?.value);
      const hint = clean(field?.getAttribute?.('placeholder') ?? e.querySelector('.ant-select-selection-placeholder')?.textContent) || (date ? 'yyyy/mm/dd' : '');
      add(type === 'file' ? 'file' : select ? 'select' : date ? 'date' : e.matches('textarea') ? 'area' : 'input', shown, layer,
        { t: value || undefined, h: value ? undefined : hint || undefined, d: (field?.disabled || e.matches('.ant-select-disabled')) ? 1 : undefined, n: names(e) });
      return;
    }
    if (e.matches('button, a.ant-btn')) {
      if (!shown) return;
      const framed = opaque(style.backgroundColor) || (parseFloat(style.borderTopWidth) > 0 && opaque(style.borderTopColor));
      const text = clean(e.innerText);
      add(framed ? 'button' : 'link', shown, layer, { t: text || undefined, s: round(parseFloat(style.fontSize)), n: names(e),
        p: framed && opaque(style.backgroundColor) && luminance(style.backgroundColor) < 0.6 ? 1 : undefined, d: e.disabled ? 1 : undefined });
      return;
    }
    if (e.matches('a') && shown && !e.querySelector('table, h1, h2')) {
      add('link', shown, layer, { t: clean(e.innerText), s: round(parseFloat(style.fontSize)), n: names(e) });
      return;
    }
    if (e.matches('canvas, img, svg')) {
      if (!shown) return;
      const size = Math.min(shown.right - shown.left, shown.bottom - shown.top);
      add(size < 40 ? 'icon' : e.matches('img') ? 'image' : 'chart', shown, layer, { n: names(e) || names(e.parentElement) });
      return;
    }
    if (e.matches('.ant-tag')) {
      if (shown) add('tag', shown, layer, { t: clean(e.innerText), s: round(parseFloat(style.fontSize)) });
      return;
    }
    if (shown && e.matches('table')) add('table', shown, layer, { n: names(e) || names(e.closest('[data-testid], [aria-label]') ?? e) });
    if (shown && e.matches('thead')) add('head', shown, layer, {});
    if (shown && e.matches('tbody > tr') && shown.bottom - shown.top > 6) add('rule', { ...shown, top: shown.bottom - 1 }, layer, {});
    const inTable = e.matches('table, thead, tbody, tr, th, td');
    if (shown && !inTable && shown.right - shown.left > 30 && shown.bottom - shown.top > 16) {
      const border = ['Top', 'Right', 'Bottom', 'Left'].filter(s => parseFloat(style[`border${s}Width`]) > 0 && style[`border${s}Style`] !== 'none' && opaque(style[`border${s}Color`])).length;
      const parent = e.parentElement ? getComputedStyle(e.parentElement).backgroundColor : '';
      const filled = opaque(style.backgroundColor) && style.backgroundColor !== parent;
      const alert = e.matches('.ant-alert, [role=alert], [role=status]');
      if (alert || border === 4 || (filled && layer + Number(!!modalWrap) !== 2 && e.parentElement !== document.body && !e.matches('.ant-layout, .erp-layout, .erp-layout *:is(.ant-layout, .ant-layout-content)'))) {
        add(alert && (border || filled) ? 'alert' : 'box', shown, layer, { n: names(e) });
      } else if (border === 1 && parseFloat(style.borderTopWidth) > 0) {
        add('rule', { ...shown, bottom: shown.top + 1 }, layer, {});
      } else if (border === 1 && parseFloat(style.borderBottomWidth) > 0) {
        add('rule', { ...shown, top: shown.bottom - 1 }, layer, {});
      }
    }
    if (e.matches('svg *')) return;
    if (e.childNodes.length > 1 && [...e.childNodes].every(n => n.nodeType === 3 || n.nodeType === 8)) { addText(e, layer); return; }
    for (const child of e.childNodes) walk(child, layer);
  }
  function add(k, r, layer, rest) {
    const item = { k, x: round(r.left - originX), y: round(r.top - originY), w: round(r.right - r.left), h: Math.max(1, round(r.bottom - r.top)) };
    if (rest.h !== undefined) { rest = { ...rest, ph: rest.h }; delete rest.h; }
    if (layer) item.l = layer;
    for (const [key, value] of Object.entries(rest)) if (value !== undefined && value !== '') item[key] = value;
    out.push(item);
  }

  const app = document.querySelector('app-root') ?? document.body;
  walk(app, 0);
  let modal;
  if (modalWrap) {
    const r = modalWrap.getBoundingClientRect();
    modal = { x: round(r.left - originX), y: round(r.top - originY), w: round(r.width), h: round(r.height) };
    for (const child of modalWrap.childNodes) walk(child, 1);
  }
  const active = clean(document.querySelector('.ant-menu-item-selected')?.textContent);
  return { frame, width: window.innerWidth - originX, active, modal, items: out };
}

// The login page names its languages natively; the English documents show short codes that fit the same space.
const NATIVE = [['\u7e41\u9ad4\u4e2d\u6587', 'ZH-TW'], ['\u7b80\u4f53\u4e2d\u6587', 'ZH-CN']];

/** One screen as JSON text: header properties, then one item per line. */
export async function extractLayout(page) {
  const screen = await page.evaluate(extract, MAX_ROWS);
  const { items, ...head } = screen;
  let json = `${JSON.stringify(head).slice(0, -1)},"items":[\n${items.map(item => JSON.stringify(item)).join(',\n')}\n]}\n`;
  for (const [native, english] of NATIVE) json = json.replaceAll(native, english);
  if (/[\u2e80-\u9fff\uf900-\ufaff\uff00-\uffef]/.test(json)) throw new Error('the screen shows CJK text; layouts must be English');
  return json;
}
