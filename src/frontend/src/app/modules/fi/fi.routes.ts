import { Routes } from '@angular/router';
import { permissionGuard } from '../../core/auth/permission.service';
import { unsavedChangesGuard } from '../../shared/document-page/unsaved-changes.guard';

/** FI 應收（`/ar`）路由；API 前綴同為 `/api/v1/ar`。 */
export const FI_ROUTES: Routes = [
  { path: 'sales-sources', canActivate: [permissionGuard('AR.SALES_SOURCE.VIEW')],
    loadComponent: () => import('./sales-source-page').then(m => m.SalesSourcePage) },
  { path: 'credit-limits', canActivate: [permissionGuard('AR.CREDIT.VIEW')], canDeactivate: [unsavedChangesGuard],
    loadComponent: () => import('./credit-limit-page').then(m => m.CreditLimitPage) },
  { path: 'sales-collections', canActivate: [permissionGuard('AR.COLLECTION.VIEW')],
    loadComponent: () => import('./collection-receipt-page').then(m => m.CollectionReceiptPage) },
  { path: 'sales-collections/new', canActivate: [permissionGuard('AR.COLLECTION.CREATE')], canDeactivate: [unsavedChangesGuard],
    loadComponent: () => import('./collection-receipt-form').then(m => m.CollectionReceiptForm) },
  { path: 'sales-collections/:id/edit', canActivate: [permissionGuard('AR.COLLECTION.EDIT')], canDeactivate: [unsavedChangesGuard],
    loadComponent: () => import('./collection-receipt-form').then(m => m.CollectionReceiptForm) },
  { path: 'other-collections', canActivate: [permissionGuard('AR.OTHER_COLLECTION.VIEW')], canDeactivate: [unsavedChangesGuard],
    loadComponent: () => import('./other-collection-page').then(m => m.OtherCollectionPage) },
  { path: 'collection-settlements', canActivate: [permissionGuard('AR.SETTLEMENT.VIEW')],
    loadComponent: () => import('./collection-settlement-page').then(m => m.CollectionSettlementPage) },
  { path: 'collection-settlements/new', canActivate: [permissionGuard('AR.SETTLEMENT.CREATE')], canDeactivate: [unsavedChangesGuard],
    loadComponent: () => import('./collection-settlement-form').then(m => m.CollectionSettlementForm) },
  { path: 'collection-settlements/:id/edit', canActivate: [permissionGuard('AR.SETTLEMENT.EDIT')], canDeactivate: [unsavedChangesGuard],
    loadComponent: () => import('./collection-settlement-form').then(m => m.CollectionSettlementForm) },
];
