import { Routes } from '@angular/router';
import { ASSET_CLASS_PAGE } from './asset-class.service';
import { permissionGuard } from '../../core/auth/permission.service';
import { PARTNER_PAGE } from './business-partner.service';
import { CUSTOMER_CATEGORY_PAGE } from './customer-category.service';
import { CUSTOMER_PAGE } from './customer.service';
import { ITEM_BRAND_PAGE } from './item-brand.service';
import { SETTLEMENT_METHOD_PAGE } from './settlement-method.service';
import { CATEGORY_PAGE } from './master-category.service';
import { FUND_SETUP_KIND } from './fund-setup-page';
import { PROCESS_PAGE_KIND } from './process-page';
import { SUPPLIER_CATEGORY_PAGE } from './supplier-category.service';
import { SUPPLIER_PAGE } from './supplier.service';

/** MD 主檔模組；子頁面由各主檔工作單元加入。 */
export const MD_ROUTES: Routes = [
  {
    path: 'asset-classes',
    title: 'MyERP',
    canActivate: [permissionGuard('MD.ASSET_CLASS.VIEW')],
    providers: [{ provide: CATEGORY_PAGE, useValue: ASSET_CLASS_PAGE }],
    loadComponent: () => import('./category-list').then((m) => m.CategoryList),
  },
  {
    path: 'customers',
    title: 'MyERP',
    canActivate: [permissionGuard('MD.CUSTOMER.VIEW')],
    providers: [{ provide: PARTNER_PAGE, useValue: CUSTOMER_PAGE }],
    loadComponent: () => import('./partner-list').then((m) => m.PartnerList),
  },
  {
    path: 'suppliers',
    title: 'MyERP',
    canActivate: [permissionGuard('MD.SUPPLIER.VIEW')],
    providers: [{ provide: PARTNER_PAGE, useValue: SUPPLIER_PAGE }],
    loadComponent: () => import('./partner-list').then((m) => m.PartnerList),
  },
  {
    path: 'customer-categories',
    title: 'MyERP',
    canActivate: [permissionGuard('MD.CUSTOMER_CATEGORY.VIEW')],
    providers: [{ provide: CATEGORY_PAGE, useValue: CUSTOMER_CATEGORY_PAGE }],
    loadComponent: () => import('./category-list').then((m) => m.CategoryList),
  },
  {
    path: 'supplier-categories',
    title: 'MyERP',
    canActivate: [permissionGuard('MD.SUPPLIER_CATEGORY.VIEW')],
    providers: [{ provide: CATEGORY_PAGE, useValue: SUPPLIER_CATEGORY_PAGE }],
    loadComponent: () => import('./category-list').then((m) => m.CategoryList),
  },
  {
    path: 'uoms',
    title: 'MyERP',
    canActivate: [permissionGuard('MD.UOM.VIEW')],
    loadComponent: () => import('./uom-page').then((m) => m.UomPage),
  },
  {
    path: 'item-brands',
    title: 'MyERP',
    canActivate: [permissionGuard('MD.ITEM_BRAND.VIEW')],
    providers: [{ provide: CATEGORY_PAGE, useValue: ITEM_BRAND_PAGE }],
    loadComponent: () => import('./category-list').then((m) => m.CategoryList),
  },
  {
    path: 'items',
    title: 'MyERP',
    canActivate: [permissionGuard('MD.ITEM.VIEW')],
    loadComponent: () => import('./item-page').then((m) => m.ItemPage),
  },
  {
    path: 'item-categories',
    title: 'MyERP',
    canActivate: [permissionGuard('MD.ITEM_CATEGORY.VIEW')],
    loadComponent: () => import('./item-category-page').then((m) => m.ItemCategoryPage),
  },
  {
    path: 'item-attributes', title: 'MyERP',
    canActivate: [permissionGuard('MD.ITEM_ATTRIBUTE.VIEW')],
    providers: [{ provide: PROCESS_PAGE_KIND, useValue: 'attribute' }],
    loadComponent: () => import('./process-page').then(m => m.ProcessPage),
  },
  {
    path: 'warehouses',
    title: 'MyERP',
    canActivate: [permissionGuard('MD.WAREHOUSE.VIEW')],
    loadComponent: () => import('./warehouse-page').then((m) => m.WarehousePage),
  },
  {
    path: 'currencies',
    title: 'MyERP',
    canActivate: [permissionGuard('MD.CURRENCY.VIEW')],
    loadComponent: () => import('./currency-page').then((m) => m.CurrencyPage),
  },
  {
    path: 'tax-codes',
    title: 'MyERP',
    canActivate: [permissionGuard('MD.TAX_CODE.VIEW')],
    loadComponent: () => import('./tax-code-page').then((m) => m.TaxCodePage),
  },
  {
    path: 'accounts',
    title: 'MyERP',
    canActivate: [permissionGuard('MD.ACCOUNT.VIEW')],
    loadComponent: () => import('./account-page').then((m) => m.AccountPage),
  },
  {
    path: 'settlement-methods', title: 'MyERP',
    canActivate: [permissionGuard('MD.SETTLEMENT_METHOD.VIEW')],
    providers: [{ provide: CATEGORY_PAGE, useValue: SETTLEMENT_METHOD_PAGE }],
    loadComponent: () => import('./category-list').then((m) => m.CategoryList),
  },
  {
    path: 'payment-terms', title: 'MyERP',
    canActivate: [permissionGuard('MD.PAYMENT_TERM.VIEW')],
    loadComponent: () => import('./payment-term-page').then((m) => m.PaymentTermPage),
  },
  {
    path: 'fund-accounts', title: 'MyERP',
    canActivate: [permissionGuard('MD.FUND_ACCOUNT.VIEW')],
    providers: [{ provide: FUND_SETUP_KIND, useValue: 'fund' }],
    loadComponent: () => import('./fund-setup-page').then(m => m.FundSetupPage),
  },
  {
    path: 'income-expense-categories', title: 'MyERP',
    canActivate: [permissionGuard('MD.INCOME_EXPENSE_CATEGORY.VIEW')],
    providers: [{ provide: FUND_SETUP_KIND, useValue: 'category' }],
    loadComponent: () => import('./fund-setup-page').then(m => m.FundSetupPage),
  },
  {
    path: 'process-categories', title: 'MyERP',
    canActivate: [permissionGuard('MD.PROCESS_CATEGORY.VIEW')],
    providers: [{ provide: PROCESS_PAGE_KIND, useValue: 'category' }],
    loadComponent: () => import('./process-page').then(m => m.ProcessPage),
  },
  {
    path: 'processes', title: 'MyERP',
    canActivate: [permissionGuard('MD.PROCESS.VIEW')],
    providers: [{ provide: PROCESS_PAGE_KIND, useValue: 'process' }],
    loadComponent: () => import('./process-page').then(m => m.ProcessPage),
  },
  {
    path: '',
    pathMatch: 'full',
    title: 'MyERP',
    canActivate: [permissionGuard('MD.MASTER.VIEW')],
    loadComponent: () => import('./master-data-home').then((m) => m.MasterDataHome),
  },
];

export default MD_ROUTES;
