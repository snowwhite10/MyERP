import { mkdir } from 'node:fs/promises';
import type { Page } from '@playwright/test';
import { chooseLanguage, chooseTheme, expect, test } from '../support/fixtures';
import { solidPng } from '../support/png';

// SYS-PRINT-008–010 (ADR-310): printed documents carry the company header, the logo and stamp, and the footer of their kind.
const image = (width: number, height: number, color: [number, number, number]) =>
  ({ contentType: 'image/png', width, height, content: solidPng(width, height, color) });
const header = { companyName: 'Acme Trading Ltd', address: '88 Harbour Road', postalCode: '999077', phone: '+852 2345 6789', fax: '+852 2345 6780',
  purchaseOrderFooter: 'Quote our order number on every invoice.\nDeliveries: weekdays only.',
  salesDeliveryFooter: 'Goods received in good condition.\nSigned:', logo: image(160, 60, [20, 90, 200]), stamp: image(90, 90, [200, 30, 40]) };
const delivery = { id: 61, documentNo: 'DH-0061', orderId: 81, orderDocumentNo: 'SO-0081', customerId: 7, customerCode: 'C-7',
  customerName: 'Saved customer', businessDate: '2026-11-20', status: 'Posted', remark: 'Dock 3', approvalInstanceId: 52,
  postedAt: '2026-11-20T15:42:10', version: 3,
  lines: [{ id: 71, lineNo: 1, orderLineId: 91, orderLineNo: 1, itemId: 9, itemCode: 'ITEM-9', itemName: 'Lot item', warehouseId: 4,
    warehouseCode: 'WH-MAIN', warehouseName: 'Main warehouse', warehouseActive: true, locationId: null, quantity: 10, invMovementId: 501,
    tracking: [{ seqNo: 1, lotNo: 'LOT-A', serialNo: null, quantity: 10 }] }],
  approvalHistory: [{ instanceId: 52, status: 'Approved', submittedAt: '2026-11-20T09:30:00',
    steps: [{ stepNo: 1, name: 'Warehouse manager', status: 'Approved', actedBy: 2, actedAt: '2026-11-20T15:42:00', comment: 'Internal note' }] }] };
const order = { id: 1, documentNo: 'PO-2026-1', status: 'Approved', version: 3, supplierId: 5, supplierCode: 'S-5', supplierName: 'Supplier', rfqId: 9,
  rfqDocumentNo: 'RFQ-0009', businessDate: '2026-11-20', currency: 'TWD', baseCurrencyCode: 'TWD', exchangeRate: 1, baseNet: 100, baseTax: 5,
  baseGross: 105, remark: 'Keep terms', ownerId: 1, branchId: null, departmentId: null,
  approvalHistory: [{ instanceId: 8, status: 'Approved', submittedAt: '2026-11-21T09:00:00', steps: [{ stepNo: 1, name: 'Manager', status: 'Approved',
    actedBy: 2, actedAt: '2026-11-21T10:30:00', comment: 'Too expensive' }] }],
  lines: [{ id: 11, lineNo: 1, itemId: 77, itemCode: 'M-77', itemName: 'Hex bolt', awardRfqLineNo: 1, requisitionLineId: 44, awardId: 21,
    quantity: 10, unitPrice: 10, taxRateId: 3, taxRatePercent: 5, originalNet: 100, originalTax: 5, originalGross: 105, baseNet: 100, baseTax: 5,
    baseGross: 105, requisitionId: 4, requisitionDocumentNo: 'PR-0004', requisitionLineNo: 2, requisitionQuantity: 10,
    requisitionOrderedQuantity: 10, requisitionRemainingQuantity: 0 }] };

async function countPrints(page: Page): Promise<() => Promise<number>> {
  await page.addInitScript(() => { const w = window as unknown as { printed: number }; w.printed = 0; window.print = () => { w.printed++; }; });
  return () => page.evaluate(() => (window as unknown as { printed: number }).printed);
}
async function mockDeliveries(page: Page): Promise<void> {
  await page.route('**/api/v1/sal/deliveries**', route => route.fulfill({ json: new URL(route.request().url()).pathname.endsWith('/61') ? delivery
    : { items: [{ ...delivery, lineCount: 1, totalQuantity: 10 }], totalCount: 1, page: 1, pageSize: 20 } }));
}
async function capture(page: Page, name: string): Promise<void> {
  await mkdir('../../tests/qa/SYS/screenshots', { recursive: true });
  await page.screenshot({ path: `../../tests/qa/SYS/screenshots/print-${name}.png`, fullPage: true, animations: 'disabled' });
}

test('SYS-PRINT-008 a printed sales delivery carries the header, logo, stamp and delivery footer without internal details', async ({ page }) => {
  const printed = await countPrints(page);
  await mockDeliveries(page);
  await page.route('**/api/v1/sys/print-header', route => route.fulfill({ json: header }));
  await page.setViewportSize({ width: 1024, height: 900 });
  await page.goto('/sal/deliveries');
  await page.getByTestId('sd-delivery-open-61').click();
  await capture(page, 'delivery-screen-light-zh-Hant');
  await page.getByTestId('sd-delivery-print').click();
  await expect.poll(printed).toBe(1);
  await expect(page.getByTestId('print-header')).toBeHidden(); // paper only
  await page.emulateMedia({ media: 'print' });
  await expect(page.getByTestId('print-header-name')).toHaveText('Acme Trading Ltd');
  await expect(page.getByTestId('print-header-address')).toHaveText('999077 88 Harbour Road');
  await expect(page.getByTestId('print-header-contact')).toContainText('電話 +852 2345 6789');
  for (const id of ['print-header-logo', 'print-header-stamp']) {
    await expect(page.getByTestId(id)).toBeVisible();
    expect(await page.getByTestId(id).evaluate((img: HTMLImageElement) => img.naturalWidth)).toBeGreaterThan(1);
  }
  await expect(page.getByTestId('print-title')).toHaveText('銷售出貨單');
  await expect(page.getByTestId('print-footer')).toHaveText(header.salesDeliveryFooter);
  await expect(page.getByTestId('sd-delivery-detail')).toContainText('LOT-A');
  for (const id of ['sd-delivery-table', 'sd-delivery-print', 'sd-delivery-state', 'sd-delivery-approval-history', 'sd-delivery-movement-71', 'sd-delivery-posted-at'])
    await expect(page.getByTestId(id)).toBeHidden();
  await capture(page, 'delivery-paper-zh-Hant');
  await page.emulateMedia({ media: 'screen' });
  await chooseTheme(page, 'dark'); await capture(page, 'delivery-screen-dark-zh-Hant');
  await page.emulateMedia({ media: 'print' }); await capture(page, 'delivery-paper-dark-theme-zh-Hant'); await page.emulateMedia({ media: 'screen' });
  for (const language of ['en', 'zh-Hans'] as const) {
    await chooseLanguage(page, language);
    await page.emulateMedia({ media: 'print' }); await capture(page, `delivery-paper-${language}`); await page.emulateMedia({ media: 'screen' });
  }
});

test('SYS-PRINT-009 a printed purchase order uses its own footer; the header is gone after printing', async ({ page }) => {
  const printed = await countPrints(page);
  await page.route('**/api/v1/pur/purchase-orders**', route => route.fulfill({ json: /\/\d+$/.test(new URL(route.request().url()).pathname) ? order
    : { items: [{ id: 1, documentNo: 'PO-2026-1', businessDate: '2026-11-20', supplierId: 5, status: 'Approved', currency: 'TWD', baseGross: 105, lineCount: 1, version: 3 }],
      totalCount: 1, page: 1, pageSize: 20 } }));
  await page.route('**/api/v1/sys/print-header', route => route.fulfill({ json: { ...header, stamp: null } }));
  await page.setViewportSize({ width: 1024, height: 900 });
  await page.goto('/pur/purchase-orders');
  await page.getByRole('button', { name: 'PO-2026-1' }).click();
  await page.getByTestId('pur-order-print').click();
  await expect.poll(printed).toBe(1);
  await page.emulateMedia({ media: 'print' });
  await expect(page.getByTestId('print-title')).toHaveText('採購單');
  await expect(page.getByTestId('print-footer')).toHaveText(header.purchaseOrderFooter);
  await expect(page.getByTestId('pur-order-line-item-1')).toBeVisible();
  // The paper goes to the supplier: no approval comments and no requisition balances.
  await expect(page.getByTestId('pur-order-round-8')).toBeHidden();
  await expect(page.getByTestId('pur-order-line-award-1')).toBeHidden();
  await expect(page.getByTestId('pur-order-detail')).toContainText('Too expensive'); // still on the page, only hidden on paper
  await expect(page.getByTestId('print-header-stamp')).toHaveCount(0);
  await capture(page, 'purchase-order-paper-zh-Hant');
  await page.evaluate(() => window.dispatchEvent(new Event('afterprint')));
  await expect(page.getByTestId('print-header')).toHaveCount(0);
  await expect(page.getByTestId('print-footer')).toHaveCount(0);
});

test('SYS-PRINT-010 when the header cannot be loaded nothing is printed and the reason is shown', async ({ page, pageErrors }) => {
  pageErrors.allow(/Failed to load resource: the server responded with a status of 500/);
  pageErrors.allowApi5xx(/\/api\/v1\/sys\/print-header$/, 500);
  const printed = await countPrints(page);
  await mockDeliveries(page);
  await page.route('**/api/v1/sys/print-header', route => route.fulfill({ status: 500, json: { traceId: 'print-header-trace' } }));
  await page.goto('/sal/deliveries');
  await page.getByTestId('sd-delivery-open-61').click();
  await page.getByTestId('sd-delivery-print').click();
  await expect(page.getByRole('dialog')).toContainText('無法載入列印抬頭');
  await capture(page, 'header-failed-light-zh-Hant');
  expect(await printed()).toBe(0);
  await expect(page.getByTestId('sd-delivery-print')).toBeEnabled();
});
