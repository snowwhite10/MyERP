import { Routes } from '@angular/router';
import { authGuard, changePasswordGuard, guestGuard } from './core/auth/auth.guard';
import { authorizationGuard, permissionGuard } from './core/auth/permission.service';
import { i18nScopeGuard } from './core/i18n/i18n-scope.service';
import { MainLayout } from './layout/main-layout/main-layout';

/**
 * 路由：登入頁在主框架之外；主框架須登入（authGuard），其下放各頁面；業務模組以 loadChildren lazy-load，
 * 並以 i18nScopeGuard 載入模組語言檔，例如
 * `{ path: 'sal', canActivate: [i18nScopeGuard('sal')], loadChildren: () => import('./modules/sal/sal.routes') }`。
 */
export const routes: Routes = [
  {
    path: 'login',
    title: 'MyERP',
    canActivate: [guestGuard, i18nScopeGuard('sys')],
    loadComponent: () => import('./pages/login/login.page').then((m) => m.LoginPage),
  },
  {
    path: 'change-password',
    title: 'MyERP',
    canActivate: [changePasswordGuard, i18nScopeGuard('sys')],
    loadComponent: () => import('./pages/change-password/change-password.page').then((m) => m.ChangePasswordPage),
  },
  {
    path: '',
    component: MainLayout,
    // 先確認登入，再載入權限與可存取公司（WU-SYS-004）；模組路由可再加 permissionGuard('XX.YY.VIEW')
    canActivate: [authGuard, authorizationGuard],
    children: [
      {
        path: 'personal-settings',
        canActivate: [i18nScopeGuard('sys')],
        title: 'MyERP',
        loadComponent: () => import('./pages/personal-settings/personal-settings.page').then((m) => m.PersonalSettingsPage),
      },
      {
        path: '',
        pathMatch: 'full',
        title: 'MyERP',
        loadComponent: () => import('./pages/home/home.page').then((m) => m.HomePage),
      },
      {
        path: 'bi/dashboard',
        title: 'MyERP',
        canActivate: [permissionGuard('BI.DASHBOARD.VIEW')],
        loadComponent: () => import('./pages/home/finance-dashboard.page').then((m) => m.FinanceDashboardPage),
      },
      {
        // WU-FI-009b2：BI 客戶對帳單需 BI VIEW 與 FI AR.STATEMENT.VIEW 兩者（後端每次重查）
        path: 'bi/client-statement',
        title: 'MyERP',
        canActivate: [permissionGuard('BI.CLIENT_STATEMENT.VIEW'), permissionGuard('AR.STATEMENT.VIEW')],
        loadComponent: () => import('./pages/bi/client-statement.page').then((m) => m.ClientStatementPage),
      },
      {
        path: 'bi/supplier-statement',
        title: 'MyERP',
        canActivate: [permissionGuard('BI.SUPPLIER_STATEMENT.VIEW'), permissionGuard('AP.STATEMENT.VIEW')],
        loadComponent: () => import('./pages/bi/supplier-statement.page').then((m) => m.SupplierStatementPage),
      },
      {
        // WU-FI-010b1：BI 現金銀行報表需 BI VIEW 與 FI CM.CASH_BOOK.VIEW 兩者（FI 每頁重查）
        path: 'bi/cash-book',
        title: 'MyERP',
        canActivate: [permissionGuard('BI.CASH_BOOK.VIEW'), permissionGuard('CM.CASH_BOOK.VIEW')],
        loadComponent: () => import('./pages/bi/cash-book.page').then((m) => m.CashBookPage),
      },
      {
        // WU-BI-002c7a：採購報表需 BI VIEW 與 PUR.REPORT.VIEW 兩者（後端每頁重查）
        path: 'bi/purchase-report',
        title: 'MyERP',
        canActivate: [permissionGuard('BI.PURCHASE_REPORT.VIEW'), permissionGuard('PUR.REPORT.VIEW')],
        loadComponent: () => import('./pages/bi/purchase-report.page').then((m) => m.PurchaseReportPage),
      },
      {
        // WU-BI-002c7b：銷售報表需 BI VIEW 與 SAL.REPORT.VIEW 兩者（後端每頁重查）
        path: 'bi/sales-report',
        title: 'MyERP',
        canActivate: [permissionGuard('BI.SALES_REPORT.VIEW'), permissionGuard('SAL.REPORT.VIEW')],
        loadComponent: () => import('./pages/bi/sales-report.page').then((m) => m.SalesReportPage),
      },
      {
        // WU-BI-002c7e2：銷售訂單追蹤需 BI VIEW 與 SAL.REPORT.VIEW 兩者（後端每頁重查）
        path: 'bi/sales-order-tracking',
        title: 'MyERP',
        canActivate: [permissionGuard('BI.SALES_REPORT.VIEW'), permissionGuard('SAL.REPORT.VIEW')],
        loadComponent: () => import('./pages/bi/sales-order-tracking.page').then((m) => m.SalesOrderTrackingPage),
      },
      {
        // WU-BI-002c7e1：採購訂單追蹤需 BI VIEW 與 PUR.REPORT.VIEW 兩者（後端每頁重查）
        path: 'bi/purchase-order-tracking',
        title: 'MyERP',
        canActivate: [permissionGuard('BI.PURCHASE_REPORT.VIEW'), permissionGuard('PUR.REPORT.VIEW')],
        loadComponent: () => import('./pages/bi/purchase-order-tracking.page').then((m) => m.PurchaseOrderTrackingPage),
      },
      {
        // WU-BI-002c7c：庫存報表需 BI VIEW 與 INV.REPORT.VIEW 兩者（後端每頁重查）
        path: 'bi/inventory-report',
        title: 'MyERP',
        canActivate: [permissionGuard('BI.INVENTORY_REPORT.VIEW'), permissionGuard('INV.REPORT.VIEW')],
        loadComponent: () => import('./pages/bi/inventory-report.page').then((m) => m.InventoryReportPage),
      },
      {
        // WU-BI-001c：應收明細（後端每頁重查 VIEW；匯出另需 EXPORT）
        path: 'bi/ar-detail',
        title: 'MyERP',
        canActivate: [permissionGuard('AR.DETAIL.VIEW')],
        data: { report: 'ar-details' },
        loadComponent: () => import('./pages/bi/finance-report.page').then((m) => m.FinanceReportPage),
      },
      {
        // WU-BI-001c：應付明細（後端每頁重查 VIEW；匯出另需 EXPORT）
        path: 'bi/ap-detail',
        title: 'MyERP',
        canActivate: [permissionGuard('AP.DETAIL.VIEW')],
        data: { report: 'ap-details' },
        loadComponent: () => import('./pages/bi/finance-report.page').then((m) => m.FinanceReportPage),
      },
      {
        // WU-BI-001c：其他收支明細（後端每頁重查 VIEW；匯出另需 EXPORT）
        path: 'bi/other-income-expense',
        title: 'MyERP',
        canActivate: [permissionGuard('GL.OTHER_REPORT.VIEW')],
        data: { report: 'other-income-expenses' },
        loadComponent: () => import('./pages/bi/finance-report.page').then((m) => m.FinanceReportPage),
      },
      {
        path: 'sys',
        canActivate: [i18nScopeGuard('sys')],
        loadChildren: () => import('./modules/sys/sys.routes'),
      },
      {
        path: 'md',
        canActivate: [i18nScopeGuard('md')],
        loadChildren: () => import('./modules/md/md.routes'),
      },
      {
        path: 'inv',
        canActivate: [i18nScopeGuard('inv')],
        loadChildren: () => import('./modules/inv/inv.routes').then(m => m.INV_ROUTES),
      },
      {
        path: 'pur',
        canActivate: [i18nScopeGuard('pur')],
        loadChildren: () => import('./modules/pur/pur.routes').then(m => m.PUR_ROUTES),
      },
      {
        path: 'sal',
        canActivate: [i18nScopeGuard('sd')],
        loadChildren: () => import('./modules/sd/sd.routes').then(m => m.SD_ROUTES),
      },
      {
        path: 'ar',
        canActivate: [i18nScopeGuard('fi')],
        loadChildren: () => import('./modules/fi/fi.routes').then(m => m.FI_ROUTES),
      },
      {
        path: 'ap',
        canActivate: [i18nScopeGuard('fi')],
        loadChildren: () => import('./modules/fi/ap.routes').then(m => m.AP_ROUTES),
      },
      {
        path: 'gl',
        canActivate: [i18nScopeGuard('fi')],
        loadChildren: () => import('./modules/fi/gl.routes').then(m => m.GL_ROUTES),
      },
      {
        path: 'cm',
        canActivate: [i18nScopeGuard('fi')],
        loadChildren: () => import('./modules/fi/cm.routes').then(m => m.CM_ROUTES),
      },
      {
        path: 'forbidden',
        data: { status: 403 },
        loadComponent: () => import('./pages/errors/error-page').then((m) => m.ErrorPage),
      },
      {
        path: '**',
        data: { status: 404 },
        loadComponent: () => import('./pages/errors/error-page').then((m) => m.ErrorPage),
      },
    ],
  },
];
