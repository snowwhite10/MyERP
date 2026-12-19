import { Routes } from '@angular/router';
import { permissionGuard } from '../../core/auth/permission.service';
import { unsavedChangesGuard } from '../../shared/document-page/unsaved-changes.guard';

/** FI cash management (`/cm`) routes; the API prefix is also `/api/v1/cm` (WU-FI-010a3b1d). */
export const CM_ROUTES: Routes = [
  { path: 'cash-openings', canActivate: [permissionGuard('CM.CASH_OPENING.VIEW')], canDeactivate: [unsavedChangesGuard],
    loadComponent: () => import('./cash-opening-page').then(m => m.CashOpeningPage) },
];
