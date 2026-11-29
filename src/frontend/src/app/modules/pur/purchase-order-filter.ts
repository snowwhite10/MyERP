import { map, Observable } from 'rxjs';
import { ErpDialogService } from '../../shared/dialogs/dialog.service';
import { PURCHASE_ORDER_ERROR_CODES, PURCHASE_ORDER_SORTS, PurchaseOrderService, PurchaseOrderSummary } from './purchase-order.service';

/** Permission the purchase order chooser of the receipt / return list filters needs (it reads 介面 4.1's list, ADR-234). */
export const PURCHASE_ORDER_FILTER_PERMISSION = 'PUR.ORDER.VIEW';

/**
 * Select dialog for the "purchase order" filter of 介面 4.4 / 4.16 (WU-PUR-007e7b): purchase order number search over the saved
 * purchase orders of the current company, newest first. Emits the chosen order, or null when cancelled. `prefix` is the page's
 * i18n section (`pur.receipt` or `pur.return`), which holds the `orderFilter.*` texts.
 */
export function choosePurchaseOrderFilter(dialogs: ErpDialogService, orders: PurchaseOrderService, prefix: 'pur.receipt' | 'pur.return',
  selected: number | null): Observable<PurchaseOrderSummary | null> {
  return dialogs.select<PurchaseOrderSummary>({
    titleKey: `${prefix}.orderFilter.title`,
    columns: [
      { key: 'documentNo', labelKey: `${prefix}.orderFilter.orderNo`, value: row => row.documentNo ?? `#${row.id}` },
      { key: 'businessDate', labelKey: `${prefix}.businessDate`, value: row => row.businessDate ?? '—' },
      { key: 'currency', labelKey: `${prefix}.currency`, value: row => row.currency },
    ],
    load: query => orders.list({ keyword: query.keyword, from: '', to: '', status: '', supplierId: null, requisitionLineId: null,
      page: query.page, pageSize: query.pageSize, sort: PURCHASE_ORDER_SORTS[0] }),
    rowKey: row => row.id,
    selected: selected === null ? [] : [{ id: selected } as PurchaseOrderSummary],
    searchPlaceholderKey: `${prefix}.orderFilter.search`,
    errorCodes: PURCHASE_ORDER_ERROR_CODES,
  }).pipe(map(rows => rows?.[0] ?? null));
}
