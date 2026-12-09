import { Routes } from '@angular/router';
import { permissionGuard } from '../../core/auth/permission.service';
import { unsavedChangesGuard } from '../../shared/document-page/unsaved-changes.guard';

/** FI accounts payable routes. */
export const AP_ROUTES: Routes = [
  { path: 'purchase-sources', canActivate: [permissionGuard('AP.PURCHASE_SOURCE.VIEW')],
    loadComponent: () => import('./purchase-source-page').then(m => m.PurchaseSourcePage) },
  { path: 'purchase-payments', canActivate: [permissionGuard('AP.PAYMENT.VIEW')], canDeactivate: [unsavedChangesGuard],
    loadComponent: () => import('./purchase-payment-page').then(m => m.PurchasePaymentPage) },
  { path: 'payment-settlements', canActivate: [permissionGuard('AP.SETTLEMENT.VIEW')],
    loadComponent: () => import('./payment-settlement-page').then(m => m.PaymentSettlementPage) },
  { path: 'payment-settlements/new', canActivate: [permissionGuard('AP.SETTLEMENT.CREATE')], canDeactivate: [unsavedChangesGuard],
    loadComponent: () => import('./payment-settlement-form').then(m => m.PaymentSettlementForm) },
  { path: 'payment-settlements/:id/edit', canActivate: [permissionGuard('AP.SETTLEMENT.EDIT')], canDeactivate: [unsavedChangesGuard],
    loadComponent: () => import('./payment-settlement-form').then(m => m.PaymentSettlementForm) },
  { path: 'other-payments', canActivate: [permissionGuard('AP.OTHER_PAYMENT.VIEW')], canDeactivate: [unsavedChangesGuard],
    loadComponent: () => import('./other-payment-page').then(m => m.OtherPaymentPage) },
];
