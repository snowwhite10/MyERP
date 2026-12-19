/**
 * 側邊選單定義。各模組完成時在此加入項目（route 對應 /{prefix}/{resource}）。
 * permission 為 VIEW 權限代碼（模組.資源.VIEW）；WU-SYS-004 接上權限服務後，無權限的項目不顯示。
 */
export interface MenuItem {
  /** i18n key */
  labelKey: string;
  /** ng-zorro 圖示名稱 */
  icon?: string;
  route?: string;
  /** 需要的權限；陣列表示擁有任一即可 */
  permission?: string | readonly string[];
  /** 擁有其中任一權限時隱藏（例如只在有新增、沒有列表權限時才顯示的直達「新增」入口） */
  hiddenWith?: string | readonly string[];
  children?: readonly MenuItem[];
  /** data-testid（Playwright 定位） */
  testId: string;
}

export const MAIN_MENU: readonly MenuItem[] = [
  { labelKey: 'layout.menu.home', icon: 'home', route: '/', testId: 'layout-menu-home' },
  { labelKey: 'layout.menu.financeDashboard', icon: 'account-book', route: '/bi/dashboard',
    permission: 'BI.DASHBOARD.VIEW', testId: 'layout-menu-bi-dashboard' },
  { labelKey: 'layout.menu.clientStatement', icon: 'account-book', route: '/bi/client-statement',
    permission: 'BI.CLIENT_STATEMENT.VIEW', testId: 'layout-menu-bi-client-statement' },
  { labelKey: 'layout.menu.supplierStatement', icon: 'account-book', route: '/bi/supplier-statement',
    permission: 'BI.SUPPLIER_STATEMENT.VIEW', testId: 'layout-menu-bi-supplier-statement' },
  { labelKey: 'layout.menu.cashBook', icon: 'account-book', route: '/bi/cash-book',
    permission: 'BI.CASH_BOOK.VIEW', testId: 'layout-menu-bi-cash-book' },
  { labelKey: 'layout.menu.purchaseReport', icon: 'account-book', route: '/bi/purchase-report',
    permission: 'BI.PURCHASE_REPORT.VIEW', testId: 'layout-menu-bi-purchase-report' },
  { labelKey: 'layout.menu.purchaseOrderTracking', icon: 'account-book', route: '/bi/purchase-order-tracking',
    permission: 'BI.PURCHASE_REPORT.VIEW', testId: 'layout-menu-bi-purchase-order-tracking' },
  { labelKey: 'layout.menu.salesReport', icon: 'account-book', route: '/bi/sales-report',
    permission: 'BI.SALES_REPORT.VIEW', testId: 'layout-menu-bi-sales-report' },
  { labelKey: 'layout.menu.salesOrderTracking', icon: 'account-book', route: '/bi/sales-order-tracking',
    permission: 'BI.SALES_REPORT.VIEW', testId: 'layout-menu-bi-sales-order-tracking' },
  { labelKey: 'layout.menu.inventoryReport', icon: 'account-book', route: '/bi/inventory-report',
    permission: 'BI.INVENTORY_REPORT.VIEW', testId: 'layout-menu-bi-inventory-report' },
  { labelKey: 'layout.menu.arDetail', icon: 'account-book', route: '/bi/ar-detail',
    permission: 'AR.DETAIL.VIEW', testId: 'layout-menu-bi-ar-detail' },
  { labelKey: 'layout.menu.apDetail', icon: 'account-book', route: '/bi/ap-detail',
    permission: 'AP.DETAIL.VIEW', testId: 'layout-menu-bi-ap-detail' },
  { labelKey: 'layout.menu.otherIncomeExpense', icon: 'account-book', route: '/bi/other-income-expense',
    permission: 'GL.OTHER_REPORT.VIEW', testId: 'layout-menu-bi-other-income-expense' },
  { labelKey: 'layout.menu.sales', icon: 'shopping-cart', testId: 'layout-menu-sal', children: [
    { labelKey: 'layout.menu.salesQuotations', route: '/sal/quotations',
      permission: 'SAL.QUOTATION.VIEW', testId: 'layout-menu-sal-quotations' },
    { labelKey: 'layout.menu.salesOrders', route: '/sal/orders',
      permission: 'SAL.ORDER.VIEW', testId: 'layout-menu-sal-orders' },
    { labelKey: 'layout.menu.salesDeliveries', route: '/sal/deliveries',
      permission: 'SAL.DELIVERY.VIEW', testId: 'layout-menu-sal-deliveries' },
    // WU-SD-004c4a：只有 SAL.DELIVERY.CREATE（沒有 VIEW）時沒有列表入口，改顯示直達建立頁；有 VIEW 時由列表的「新增」按鈕進入。
    { labelKey: 'layout.menu.salesDeliveryCreate', route: '/sal/deliveries/new', permission: 'SAL.DELIVERY.CREATE',
      hiddenWith: 'SAL.DELIVERY.VIEW', testId: 'layout-menu-sal-delivery-create' },
    { labelKey: 'layout.menu.salesInvoices', route: '/sal/invoices',
      permission: 'SAL.INVOICE.VIEW', testId: 'layout-menu-sal-invoices' },
    { labelKey: 'layout.menu.salesReturns', route: '/sal/returns',
      permission: 'SAL.RETURN.VIEW', testId: 'layout-menu-sal-returns' },
    { labelKey: 'layout.menu.salesPriceRules', route: '/sal/price-rules',
      permission: 'SAL.PRICING.VIEW', testId: 'layout-menu-sal-price-rules' },
  ] },
  { labelKey: 'layout.menu.purchasing', icon: 'shopping-cart', testId: 'layout-menu-pur', children: [
    { labelKey: 'layout.menu.requisitions', route: '/pur/requisitions',
      permission: 'PUR.REQUISITION.VIEW', testId: 'layout-menu-pur-requisitions' },
    { labelKey: 'layout.menu.rfqs', route: '/pur/rfqs',
      permission: 'PUR.RFQ.VIEW', testId: 'layout-menu-pur-rfqs' },
    { labelKey: 'layout.menu.purchaseOrders', route: '/pur/purchase-orders',
      permission: 'PUR.ORDER.VIEW', testId: 'layout-menu-pur-orders' },
    { labelKey: 'layout.menu.purchaseReceipts', route: '/pur/purchase-receipts',
      permission: 'PUR.RECEIPT.VIEW', testId: 'layout-menu-pur-receipts' },
    { labelKey: 'layout.menu.purchaseReturns', route: '/pur/purchase-returns',
      permission: 'PUR.RETURN.VIEW', testId: 'layout-menu-pur-returns' },
    { labelKey: 'layout.menu.purchaseInvoices', route: '/pur/purchase-invoices',
      permission: 'PUR.INVOICE.VIEW', testId: 'layout-menu-pur-invoices' },
  ] },
  { labelKey: 'layout.menu.finance', icon: 'account-book', testId: 'layout-menu-fi', children: [
    { labelKey: 'layout.menu.salesSources', route: '/ar/sales-sources',
      permission: 'AR.SALES_SOURCE.VIEW', testId: 'layout-menu-fi-sales-sources' },
    { labelKey: 'layout.menu.creditLimits', route: '/ar/credit-limits',
      permission: 'AR.CREDIT.VIEW', testId: 'layout-menu-fi-credit-limits' },
    { labelKey: 'layout.menu.salesCollections', route: '/ar/sales-collections',
      permission: 'AR.COLLECTION.VIEW', testId: 'layout-menu-fi-sales-collections' },
    { labelKey: 'layout.menu.collectionSettlements', route: '/ar/collection-settlements',
      permission: 'AR.SETTLEMENT.VIEW', testId: 'layout-menu-fi-collection-settlements' },
    { labelKey: 'layout.menu.otherCollections', route: '/ar/other-collections',
      permission: 'AR.OTHER_COLLECTION.VIEW', testId: 'layout-menu-fi-other-collections' },
    { labelKey: 'layout.menu.purchaseSources', route: '/ap/purchase-sources',
      permission: 'AP.PURCHASE_SOURCE.VIEW', testId: 'layout-menu-fi-purchase-sources' },
    { labelKey: 'layout.menu.purchasePayments', route: '/ap/purchase-payments',
      permission: 'AP.PAYMENT.VIEW', testId: 'layout-menu-fi-purchase-payments' },
    { labelKey: 'layout.menu.paymentSettlements', route: '/ap/payment-settlements',
      permission: 'AP.SETTLEMENT.VIEW', testId: 'layout-menu-fi-payment-settlements' },
    { labelKey: 'layout.menu.otherPayments', route: '/ap/other-payments',
      permission: 'AP.OTHER_PAYMENT.VIEW', testId: 'layout-menu-fi-other-payments' },
    { labelKey: 'layout.menu.cashOpenings', route: '/cm/cash-openings',
      permission: 'CM.CASH_OPENING.VIEW', testId: 'layout-menu-fi-cash-openings' },
    { labelKey: 'layout.menu.glPeriods', route: '/gl/periods',
      permission: 'GL.PERIOD.VIEW', testId: 'layout-menu-fi-gl-periods' },
    { labelKey: 'layout.menu.glJournals', route: '/gl/journals',
      permission: 'GL.JOURNAL.VIEW', testId: 'layout-menu-fi-gl-journals' },
    { labelKey: 'layout.menu.salesInvoiceAccountMap', route: '/gl/sales-invoice-account-map',
      permission: 'GL.SALES_MAP.VIEW', testId: 'layout-menu-fi-sales-map' },
    { labelKey: 'layout.menu.purchaseInvoiceAccountMap', route: '/gl/purchase-invoice-account-map',
      permission: 'GL.PURCHASE_MAP.VIEW', testId: 'layout-menu-fi-purchase-map' },
    { labelKey: 'layout.menu.salesCollectionAccountMap', route: '/gl/sales-collection-account-map',
      permission: 'GL.COLLECTION_MAP.VIEW', testId: 'layout-menu-fi-collection-map' },
    { labelKey: 'layout.menu.purchasePaymentAccountMap', route: '/gl/purchase-payment-account-map',
      permission: 'GL.PAYMENT_MAP.VIEW', testId: 'layout-menu-fi-payment-map' },
  ] },
  { labelKey: 'layout.menu.inventory', icon: 'database', testId: 'layout-menu-inv', children: [
    { labelKey: 'layout.menu.stockFlow', route: '/inv/reports/stock-flow',
      permission: 'INV.REPORT.VIEW', testId: 'layout-menu-inv-stock-flow' },
    { labelKey: 'layout.menu.safetyStock', route: '/inv/safety-stock',
      permission: 'INV.SAFETY_STOCK.VIEW', testId: 'layout-menu-inv-safety-stock' },
    { labelKey: 'layout.menu.assemblies', route: '/inv/assemblies',
      permission: 'INV.ASSEMBLY.VIEW', testId: 'layout-menu-inv-assemblies' },
    { labelKey: 'layout.menu.disassemblies', route: '/inv/disassemblies',
      permission: 'INV.DISASSEMBLY.VIEW', testId: 'layout-menu-inv-disassemblies' },
    { labelKey: 'layout.menu.valuations', route: '/inv/valuations',
      permission: 'INV.VALUATION.VIEW', testId: 'layout-menu-inv-valuations' },
    { labelKey: 'layout.menu.stockQuery', route: '/inv/stock-query',
      permission: ['INV.INVENTORY.VIEW', 'INV.MOVEMENT.VIEW'], testId: 'layout-menu-inv-stock-query' },
    { labelKey: 'layout.menu.tracking', route: '/inv/tracking',
      permission: 'INV.TRACKING.VIEW', testId: 'layout-menu-inv-tracking' },
    { labelKey: 'layout.menu.otherReceipts', route: '/inv/other-receipts',
      permission: 'INV.OTHER_RECEIPT.VIEW', testId: 'layout-menu-inv-other-receipts' },
    { labelKey: 'layout.menu.otherIssues', route: '/inv/other-issues',
      permission: 'INV.OTHER_ISSUE.VIEW', testId: 'layout-menu-inv-other-issues' },
    { labelKey: 'layout.menu.transfers', route: '/inv/transfers',
      permission: 'INV.TRANSFER.VIEW', testId: 'layout-menu-inv-transfers' },
    { labelKey: 'layout.menu.stocktakes', route: '/inv/stocktakes',
      permission: 'INV.STOCKTAKE.VIEW', testId: 'layout-menu-inv-stocktakes' },
    { labelKey: 'layout.menu.openingStocks', route: '/inv/opening-stocks',
      permission: 'INV.OPENING_STOCK.VIEW', testId: 'layout-menu-inv-opening-stocks' },
  ] },
  {
    labelKey: 'layout.menu.masterData', icon: 'database', testId: 'layout-menu-md',
    children: [
      { labelKey: 'layout.menu.assetClasses', route: '/md/asset-classes',
        permission: 'MD.ASSET_CLASS.VIEW', testId: 'layout-menu-md-asset-classes' },
      { labelKey: 'layout.menu.customers', route: '/md/customers',
        permission: 'MD.CUSTOMER.VIEW', testId: 'layout-menu-md-customers' },
      { labelKey: 'layout.menu.customerCategories', route: '/md/customer-categories',
        permission: 'MD.CUSTOMER_CATEGORY.VIEW', testId: 'layout-menu-md-customer-categories' },
      { labelKey: 'layout.menu.suppliers', route: '/md/suppliers',
        permission: 'MD.SUPPLIER.VIEW', testId: 'layout-menu-md-suppliers' },
      { labelKey: 'layout.menu.supplierCategories', route: '/md/supplier-categories',
        permission: 'MD.SUPPLIER_CATEGORY.VIEW', testId: 'layout-menu-md-supplier-categories' },
      { labelKey: 'layout.menu.uoms', route: '/md/uoms', permission: 'MD.UOM.VIEW', testId: 'layout-menu-md-uoms' },
      { labelKey: 'layout.menu.items', route: '/md/items', permission: 'MD.ITEM.VIEW', testId: 'layout-menu-md-items' },
      { labelKey: 'layout.menu.itemCategories', route: '/md/item-categories',
        permission: 'MD.ITEM_CATEGORY.VIEW', testId: 'layout-menu-md-item-categories' },
      { labelKey: 'layout.menu.itemBrands', route: '/md/item-brands',
        permission: 'MD.ITEM_BRAND.VIEW', testId: 'layout-menu-md-item-brands' },
      { labelKey: 'layout.menu.itemAttributes', route: '/md/item-attributes',
        permission: 'MD.ITEM_ATTRIBUTE.VIEW', testId: 'layout-menu-md-item-attributes' },
      { labelKey: 'layout.menu.warehouses', route: '/md/warehouses',
        permission: 'MD.WAREHOUSE.VIEW', testId: 'layout-menu-md-warehouses' },
      { labelKey: 'layout.menu.currencies', route: '/md/currencies',
        permission: 'MD.CURRENCY.VIEW', testId: 'layout-menu-md-currencies' },
      { labelKey: 'layout.menu.taxCodes', route: '/md/tax-codes',
        permission: 'MD.TAX_CODE.VIEW', testId: 'layout-menu-md-tax-codes' },
      { labelKey: 'layout.menu.accounts', route: '/md/accounts',
        permission: 'MD.ACCOUNT.VIEW', testId: 'layout-menu-md-accounts' },
      { labelKey: 'layout.menu.settlementMethods', route: '/md/settlement-methods',
        permission: 'MD.SETTLEMENT_METHOD.VIEW', testId: 'layout-menu-md-settlement-methods' },
      { labelKey: 'layout.menu.paymentTerms', route: '/md/payment-terms',
        permission: 'MD.PAYMENT_TERM.VIEW', testId: 'layout-menu-md-payment-terms' },
      { labelKey: 'layout.menu.fundAccounts', route: '/md/fund-accounts',
        permission: 'MD.FUND_ACCOUNT.VIEW', testId: 'layout-menu-md-fund-accounts' },
      { labelKey: 'layout.menu.incomeExpenseCategories', route: '/md/income-expense-categories',
        permission: 'MD.INCOME_EXPENSE_CATEGORY.VIEW', testId: 'layout-menu-md-income-expense-categories' },
      { labelKey: 'layout.menu.processCategories', route: '/md/process-categories',
        permission: 'MD.PROCESS_CATEGORY.VIEW', testId: 'layout-menu-md-process-categories' },
      { labelKey: 'layout.menu.processes', route: '/md/processes', permission: 'MD.PROCESS.VIEW', testId: 'layout-menu-md-processes' },
    ],
  },
  {
    labelKey: 'layout.menu.system',
    icon: 'setting',
    testId: 'layout-menu-sys',
    children: [
      { labelKey: 'layout.menu.notifications', route: '/sys/notifications', permission: 'SYS.NOTIFICATION.VIEW', testId: 'layout-menu-sys-notifications' },
      { labelKey: 'layout.menu.companies', route: '/sys/companies', permission: 'SYS.COMPANY.VIEW', testId: 'layout-menu-sys-companies' },
      { labelKey: 'layout.menu.branches', route: '/sys/branches', permission: 'SYS.BRANCH.VIEW', testId: 'layout-menu-sys-branches' },
      { labelKey: 'layout.menu.departments', route: '/sys/departments', permission: 'SYS.DEPARTMENT.VIEW', testId: 'layout-menu-sys-departments' },
      { labelKey: 'layout.menu.users', route: '/sys/users', permission: 'SYS.USER.VIEW', testId: 'layout-menu-sys-users' },
      { labelKey: 'layout.menu.roles', route: '/sys/roles', permission: 'SYS.ROLE.VIEW', testId: 'layout-menu-sys-roles' },
      { labelKey: 'layout.menu.numberRules', route: '/sys/number-rules', permission: 'SYS.NUMBER_RULE.VIEW', testId: 'layout-menu-sys-number-rules' },
      { labelKey: 'layout.menu.approvals', route: '/sys/approvals', permission: ['SYS.APPROVAL.PROCESS', 'SYS.APPROVAL.VIEW'], testId: 'layout-menu-sys-approvals' },
      { labelKey: 'layout.menu.approvalFlows', route: '/sys/approval-flows', permission: 'SYS.APPROVAL_FLOW.VIEW', testId: 'layout-menu-sys-approval-flows' },
      {
        labelKey: 'layout.menu.approvalDelegations',
        route: '/sys/approval-delegations',
        permission: 'SYS.APPROVAL_DELEGATION.VIEW',
        testId: 'layout-menu-sys-approval-delegations',
      },
      { labelKey: 'layout.menu.auditLogs', route: '/sys/audit-logs', permission: 'SYS.AUDIT.VIEW', testId: 'layout-menu-sys-audit-logs' },
      { labelKey: 'layout.menu.ipWhitelist', route: '/sys/ip-whitelist', permission: 'SYS.IP_WHITELIST.VIEW', testId: 'layout-menu-sys-ip-whitelist' },
      { labelKey: 'layout.menu.parameters', route: '/sys/parameters', permission: 'SYS.PARAMETER.VIEW', testId: 'layout-menu-sys-parameters' },
      { labelKey: 'layout.menu.printSettings', route: '/sys/print-settings', permission: 'SYS.PARAMETER.VIEW', testId: 'layout-menu-sys-print-settings' },
      { labelKey: 'layout.menu.logoStamp', route: '/sys/logo-stamp', permission: 'SYS.PARAMETER.VIEW', testId: 'layout-menu-sys-logo-stamp' },
    ],
  },
];

/** 依權限過濾選單；沒有可見子項目的群組一併隱藏。 */
export function filterMenu(
  items: readonly MenuItem[],
  hasPermission: (code: string) => boolean,
): MenuItem[] {
  return items.flatMap((item) => {
    if (item.permission && !(typeof item.permission === 'string' ? [item.permission] : item.permission).some(hasPermission)) {
      return [];
    }
    if (item.hiddenWith && (typeof item.hiddenWith === 'string' ? [item.hiddenWith] : item.hiddenWith).some(hasPermission)) {
      return [];
    }
    if (item.children) {
      const children = filterMenu(item.children, hasPermission);
      return children.length > 0 || item.route ? [{ ...item, children }] : [];
    }
    return [item];
  });
}
