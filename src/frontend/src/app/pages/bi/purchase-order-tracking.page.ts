import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { TranslatePipe } from '@ngx-translate/core';
import { NzAlertModule } from 'ng-zorro-antd/alert';
import { NzButtonModule } from 'ng-zorro-antd/button';
import { NzTableModule } from 'ng-zorro-antd/table';
import { checkCsvExport, saveBlob } from '../../shared/export/csv-export';
import { Item, ItemService } from '../../modules/md/item.service';
import { BusinessPartner } from '../../modules/md/business-partner.service';
import { SupplierService } from '../../modules/md/supplier.service';
import { BiPicked, BiTrackingPageBase } from './bi-report-page.base';
import {
  PURCHASE_ORDER_TRACKING_PAGE_SIZE, PurchaseOrderTrackingCriteria, PurchaseOrderTrackingCursor,
  PurchaseOrderTrackingResult, PurchaseOrderTrackingService,
} from './purchase-order-tracking.service';

const K = 'layout.purchaseOrderTracking';
export const PURCHASE_ORDER_TRACKING_VIEW_PERMISSIONS = ['BI.PURCHASE_REPORT.VIEW', 'PUR.REPORT.VIEW'] as const;
const STATUSES: Readonly<Record<string, string>> = { Approved: `${K}.statuses.approved`, Cancelled: `${K}.statuses.cancelled` };

/**
 * BI Purchase Order Tracking (interface 4.4.1.6.1, REQ_F4116.1.1, WU-BI-002c7e1). "Run report" captures one PUR saved
 * tracking set; later pages follow its `nextToken`. Export reopens the same saved set with its sourceSetToken.
 */
@Component({
  selector: 'erp-purchase-order-tracking',
  imports: [FormsModule, TranslatePipe, NzAlertModule, NzButtonModule, NzTableModule],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <section class="report" data-testid="bi-purchase-order-tracking">
      <h1>{{ '${K}.title' | translate }}</h1>
      <p class="muted">{{ '${K}.readOnly' | translate }}</p>
      <div class="filters">
        <label>{{ '${K}.from' | translate }} *<input type="date" name="from" autocomplete="off" [(ngModel)]="from" (ngModelChange)="clear()" data-testid="bi-pot-from" /></label>
        <label>{{ '${K}.through' | translate }} *<input type="date" name="through" autocomplete="off" [(ngModel)]="through" (ngModelChange)="clear()" data-testid="bi-pot-through" /></label>
        <div class="field"><span id="bi-pot-supplier-label">{{ '${K}.supplier' | translate }}</span>
          <div class="picker" role="group" aria-labelledby="bi-pot-supplier-label">
            <span [attr.translate]="supplier() ? 'no' : null" data-testid="bi-pot-supplier">{{ supplier() ? supplier()!.code + ' · ' + supplier()!.name : ('${K}.allSuppliers' | translate) }}</span>
            <button nz-button type="button" (click)="pickSupplier()" data-testid="bi-pot-supplier-pick">{{ '${K}.choose' | translate }}</button>
            @if (supplier()) { <button nz-button nzType="link" type="button" (click)="supplier.set(null); clear()" data-testid="bi-pot-supplier-clear">{{ '${K}.clearPick' | translate }}</button> }
          </div>
        </div>
        <div class="field"><span id="bi-pot-material-label">{{ '${K}.material' | translate }}</span>
          <div class="picker" role="group" aria-labelledby="bi-pot-material-label">
            <span [attr.translate]="material() ? 'no' : null" data-testid="bi-pot-material">{{ material() ? material()!.code + ' · ' + material()!.name : ('${K}.allMaterials' | translate) }}</span>
            <button nz-button type="button" (click)="pickMaterial()" data-testid="bi-pot-material-pick">{{ '${K}.choose' | translate }}</button>
            @if (material()) { <button nz-button nzType="link" type="button" (click)="material.set(null); clear()" data-testid="bi-pot-material-clear">{{ '${K}.clearPick' | translate }}</button> }
          </div>
        </div>
        <label class="check"><input type="checkbox" name="openOnly" [(ngModel)]="openOnly" (ngModelChange)="clear()" data-testid="bi-pot-open-only" />{{ '${K}.openOnly' | translate }}</label>
        <button nz-button nzType="primary" type="button" [disabled]="loading()" (click)="load()" data-testid="bi-pot-load">{{ (loading() ? '${K}.loading' : '${K}.load') | translate }}</button>
        <button nz-button type="button" [disabled]="!canExport() || !report()?.totalCount || !firstPage?.sourceSetToken || loading() || exporting()" aria-describedby="bi-pot-export-reason" (click)="exportCsv()" data-testid="bi-pot-export">{{ (exporting() ? '${K}.exporting' : '${K}.export') | translate }}</button>
        @if (!canExport() || !report()?.totalCount || !firstPage?.sourceSetToken) { <span id="bi-pot-export-reason" class="muted" data-testid="bi-pot-export-reason">{{ (!canExport() ? '${K}.exportDenied' : !report()?.totalCount ? '${K}.exportEmpty' : '${K}.exportUnavailable') | translate }}</span> }
      </div>
      @if (inputKey()) { <p class="field-error" role="alert" data-testid="bi-pot-input-error">{{ inputKey()! | translate }}</p> }
      @if (failure(); as f) {
        <nz-alert nzType="error" nzShowIcon aria-live="polite" [nzMessage]="message(f)" data-testid="bi-pot-error" />
        @if (f.rerun) { <button nz-button type="button" (click)="rerun()" [disabled]="loading()" class="rerun" data-testid="bi-pot-rerun">{{ '${K}.rerun' | translate }}</button> }
      }
      @if (notice(); as count) { <nz-alert nzType="info" nzShowIcon aria-live="polite" [nzMessage]="'${K}.exported' | translate: { count }" data-testid="bi-pot-exported" /> }
      @if (report(); as r) {
        <dl class="summary" data-testid="bi-pot-summary">
          <div><dt>{{ '${K}.period' | translate }}</dt><dd data-testid="bi-pot-period">{{ r.from }} – {{ r.through }}</dd></div>
          <div><dt>{{ '${K}.generatedAt' | translate }}</dt><dd data-testid="bi-pot-generated">{{ displayTime(r.generatedAt, true) }}</dd></div>
          <div><dt>{{ '${K}.lineCount' | translate }}</dt><dd data-testid="bi-pot-lines">{{ r.totals.lineCount }}</dd></div>
          <div><dt>{{ '${K}.openLineCount' | translate }}</dt><dd data-testid="bi-pot-open-lines">{{ r.totals.openLineCount }}</dd></div>
          <div><dt>{{ '${K}.cancelledLineCount' | translate }}</dt><dd data-testid="bi-pot-cancelled-lines">{{ r.totals.cancelledLineCount }}</dd></div>
        </dl>
        <p class="muted" data-testid="bi-pot-qty-note">{{ '${K}.qtyNote' | translate }}</p>
        @if (r.totalCount === 0) { <p role="status" class="erp-sr-only" data-testid="bi-pot-empty">{{ (applied?.openOnly ? '${K}.emptyOpen' : '${K}.empty') | translate }}</p> }
      }
      <nz-table [nzData]="rows()" [nzLoading]="loading()" [nzFrontPagination]="false" [nzShowPagination]="false"
        [nzNoResult]="(report() ? (applied?.openOnly ? '${K}.emptyOpen' : '${K}.empty') : failure() ? '${K}.unavailable' : '${K}.prompt') | translate"
        nzSize="small" [nzScroll]="{ x: '1590px' }" data-testid="bi-pot-table">
        <thead><tr>
          <th nzWidth="110px">{{ '${K}.businessDate' | translate }}</th><th nzWidth="180px">{{ '${K}.documentNo' | translate }}</th><th nzWidth="110px">{{ '${K}.status' | translate }}</th>
          <th nzWidth="190px">{{ '${K}.supplier' | translate }}</th><th nzWidth="190px">{{ '${K}.material' | translate }}</th>
          <th class="number" nzWidth="100px">{{ '${K}.ordered' | translate }}</th><th class="number" nzWidth="130px">{{ '${K}.received' | translate }}</th>
          <th class="number" nzWidth="130px">{{ '${K}.returned' | translate }}</th><th class="number" nzWidth="130px">{{ '${K}.pending' | translate }}</th>
          <th class="number" nzWidth="90px">{{ '${K}.open' | translate }}</th><th nzWidth="90px">{{ '${K}.currency' | translate }}</th><th class="number" nzWidth="140px">{{ '${K}.gross' | translate }}</th>
        </tr></thead>
        <tbody>@for (row of rows(); track row.lineId) {
          <tr [attr.data-testid]="'bi-pot-row-' + row.lineId" [class.cancelled]="row.status === 'Cancelled'">
            <td>{{ row.businessDate }}</td>
            <td class="nowrap" translate="no">{{ row.documentNo ?? '#' + row.orderId }} / {{ row.lineNo }}</td>
            <td>{{ label(row.status) }}</td>
            <td translate="no">{{ party(row.supplierCode, row.supplierName, row.supplierId) }}</td>
            <td translate="no">{{ party(row.materialCode, row.materialName, row.materialId) }}</td>
            <td class="number">{{ amount(row.orderedQuantity) }}</td><td class="number">{{ amount(row.postedReceived) }}</td>
            <td class="number">{{ amount(row.postedReturned) }}</td><td class="number">{{ amount(row.pendingReceipt) }}</td>
            <td class="number" [class.open]="isOpen(row.openQuantity)">{{ amount(row.openQuantity) }}</td>
            <td translate="no">{{ row.currency }}</td><td class="number">{{ optional(row.originalGross) }}</td>
          </tr>
        }</tbody>
      </nz-table>
      @if (report(); as r) {
        <nav class="pager" [attr.aria-label]="'${K}.pager' | translate">
          <button nz-button type="button" [disabled]="loading() || r.page <= 1" (click)="previous()" data-testid="bi-pot-prev">{{ '${K}.previous' | translate }}</button>
          <span data-testid="bi-pot-page">{{ '${K}.pageOf' | translate: { page: r.page, pages: pages() } }}</span>
          <button nz-button type="button" [disabled]="loading() || !r.nextToken" (click)="next()" data-testid="bi-pot-next">{{ '${K}.next' | translate }}</button>
        </nav>
      }
    </section>
  `,
  styles: `
    .report { display: grid; gap: 16px; color: var(--erp-color-text); }
    h1 { font-size: 20px; margin: 0; text-wrap: balance; }
    p { margin: 0; overflow-wrap: anywhere; }
    .muted { color: var(--erp-color-text-secondary); }
    .filters, .pager { display: flex; flex-wrap: wrap; align-items: end; gap: 12px; }
    .pager { align-items: center; gap: 8px; }
    .filters label, .field { display: grid; gap: 4px; }
    .filters label.check { display: flex; align-items: center; gap: 6px; min-height: 32px; }
    .picker { display: flex; align-items: center; gap: 8px; flex-wrap: wrap; }
    input[type='date'] { min-width: 140px; padding: 6px; border: 1px solid var(--erp-color-border); border-radius: 4px;
      background: var(--erp-color-bg-container); color: var(--erp-color-text); }
    input:focus-visible { outline: 2px solid var(--erp-color-primary); }
    .field-error { color: var(--erp-color-error-text); }
    .summary { display: grid; grid-template-columns: repeat(auto-fit, minmax(min(100%, 180px), 1fr)); gap: 8px 16px; margin: 0; }
    .summary div { display: grid; gap: 2px; align-content: start; }
    dt { color: var(--erp-color-text-secondary); }
    dd { margin: 0; overflow-wrap: anywhere; }
    .number { font-variant-numeric: tabular-nums; text-align: end; white-space: nowrap; }
    td.open { font-weight: 600; }
    .nowrap { white-space: nowrap; }
    tr.cancelled td { color: var(--erp-color-text-secondary); }
    .rerun { justify-self: start; }
  `,
})
export class PurchaseOrderTrackingPage extends BiTrackingPageBase<PurchaseOrderTrackingCriteria, PurchaseOrderTrackingResult, number> {
  private readonly api = inject(PurchaseOrderTrackingService);
  private readonly suppliers = inject(SupplierService);
  private readonly items = inject(ItemService);
  protected readonly pageSize = PURCHASE_ORDER_TRACKING_PAGE_SIZE;
  protected readonly keyPrefix = K;
  protected readonly failureKeys = { expired: `${K}.expired`, stale: `${K}.stale`, tooLarge: 'layout.purchaseReport.tooLarge',
    inconsistent: 'layout.purchaseReport.inconsistent', incomplete: 'layout.purchaseReport.incomplete' };
  protected readonly watchedPermissions = [...PURCHASE_ORDER_TRACKING_VIEW_PERMISSIONS, 'BI.PURCHASE_REPORT.EXPORT'];
  protected readonly exportPermission = 'BI.PURCHASE_REPORT.EXPORT';
  readonly supplier = signal<BiPicked | null>(null);
  readonly material = signal<BiPicked | null>(null);
  openOnly = false;

  protected reset(): void { this.supplier.set(null); this.material.set(null); this.clear(); }

  protected criteria(): PurchaseOrderTrackingCriteria {
    return { from: this.from, through: this.through, supplierId: this.supplier()?.id ?? null,
      materialId: this.material()?.id ?? null, openOnly: this.openOnly };
  }

  protected read(criteria: PurchaseOrderTrackingCriteria, cursor: PurchaseOrderTrackingCursor) { return this.api.read(criteria, cursor); }

  pickSupplier(): void {
    this.dialogs.select<BusinessPartner>({ titleKey: `${K}.chooseSupplier`, columns: this.columns<BusinessPartner>(),
      load: query => this.suppliers.list({ page: query.page, pageSize: query.pageSize, keyword: query.keyword, sort: 'code' }),
      rowKey: row => row.id, errorCodes: ['COMMON.PERMISSION.DENIED'] }).subscribe(rows => {
      const picked = rows?.[0];
      if (picked) { this.supplier.set({ id: picked.id, code: picked.code, name: picked.name }); this.clear(); }
    });
  }

  pickMaterial(): void {
    this.dialogs.select<Item>({ titleKey: `${K}.chooseMaterial`, columns: this.columns<Item>(),
      load: query => this.items.list({ page: query.page, pageSize: query.pageSize, keyword: query.keyword, sort: 'code' }),
      rowKey: row => row.id, errorCodes: ['COMMON.PERMISSION.DENIED'] }).subscribe(rows => {
      const picked = rows?.[0];
      if (picked) { this.material.set({ id: picked.id, code: picked.code, name: picked.name }); this.clear(); }
    });
  }

  exportCsv(): void {
    const shown = this.report();
    const sourceSetToken = this.firstPage?.sourceSetToken;
    if (!shown?.totalCount || !this.applied || !sourceSetToken || !this.canExport() || this.exporting()) return;
    const generation = this.generation;
    const criteria = this.applied;
    this.exporting.set(true); this.notice.set(null); this.failure.set(null);
    this.exportRequest = this.api.export(criteria, sourceSetToken).subscribe({
      next: response => void checkCsvExport(response).then(outcome => {
        if (generation !== this.generation) return;
        this.exporting.set(false);
        if (outcome.kind !== 'saved' || outcome.count !== shown.totalCount) {
          this.failure.set({ key: `${K}.exportInvalid`, trace: null, rerun: false }); return;
        }
        saveBlob(outcome.blob, `purchase-order-tracking-${criteria.from.replaceAll('-', '')}-${criteria.through.replaceAll('-', '')}.csv`);
        this.notice.set(outcome.count);
      }),
      error: (error: unknown) => { if (generation !== this.generation) return;
        this.exporting.set(false); this.fail(error); },
    });
  }

  isOpen(value: string): boolean { return /[1-9]/.test(value) && !value.trim().startsWith('-'); }

  /** Known PUR statuses are translated; an unknown value is shown as sent rather than hidden. */
  label(value: string): string {
    const key = STATUSES[value];
    return key ? this.translate.instant(key) as string : value;
  }
}
