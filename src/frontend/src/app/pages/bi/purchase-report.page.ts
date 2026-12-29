import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { TranslatePipe } from '@ngx-translate/core';
import { NzAlertModule } from 'ng-zorro-antd/alert';
import { NzButtonModule } from 'ng-zorro-antd/button';
import { NzTableModule } from 'ng-zorro-antd/table';
import { saveBlob } from '../../shared/export/csv-export';
import { Item, ItemService } from '../../modules/md/item.service';
import { BusinessPartner } from '../../modules/md/business-partner.service';
import { SupplierService } from '../../modules/md/supplier.service';
import { BiPicked, BiSavedSetReportPageBase } from './bi-report-page.base';
import {
  checkPurchaseExport, PURCHASE_REPORT_PAGE_SIZE, PURCHASE_REPORT_VIEWS, PurchaseDetailRow, PurchaseProductRow,
  purchaseExportFileName, PurchaseReportCriteria, PurchaseReportCursor, PurchaseReportResult, PurchaseReportService,
  PurchaseReportView, PurchaseSupplierRow,
} from './purchase-report.service';

const K = 'layout.purchaseReport';
export const PURCHASE_REPORT_VIEW_PERMISSIONS = ['BI.PURCHASE_REPORT.VIEW', 'PUR.REPORT.VIEW'] as const;
export const PURCHASE_REPORT_EXPORT_PERMISSION = 'BI.PURCHASE_REPORT.EXPORT';
const SOURCE_TYPES: Readonly<Record<string, string>> = { Order: `${K}.sourceTypes.order`, Receipt: `${K}.sourceTypes.receipt`, Return: `${K}.sourceTypes.return` };
const STATUSES: Readonly<Record<string, string>> = { Approved: `${K}.statuses.approved`, Posted: `${K}.statuses.posted` };

/**
 * BI Purchase Report (interfaces 4.4.1.6.2–6.4, REQ_F4116.1.2–4, WU-BI-002c7a). The first read captures one PUR saved
 * set; the other views reopen it with `sourceSetToken`, later pages follow the view's `nextToken`, and the export sends
 * the viewed `sourceSetToken` with the same filters so the file equals what was viewed (ADR-267). Read-only.
 */
@Component({
  selector: 'erp-purchase-report',
  imports: [FormsModule, TranslatePipe, NzAlertModule, NzButtonModule, NzTableModule],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <section class="report" data-testid="bi-purchase-report">
      <h1>{{ '${K}.title' | translate }}</h1>
      <p class="muted">{{ '${K}.readOnly' | translate }}</p>
      <div class="filters">
        <label>{{ '${K}.from' | translate }} *<input type="date" name="from" autocomplete="off" [(ngModel)]="from" (ngModelChange)="clear()" data-testid="bi-pur-from" /></label>
        <label>{{ '${K}.through' | translate }} *<input type="date" name="through" autocomplete="off" [(ngModel)]="through" (ngModelChange)="clear()" data-testid="bi-pur-through" /></label>
        <div class="field"><span id="bi-pur-supplier-label">{{ '${K}.supplier' | translate }}</span>
          <div class="picker" role="group" aria-labelledby="bi-pur-supplier-label">
            <span [attr.translate]="supplier() ? 'no' : null" data-testid="bi-pur-supplier">{{ supplier() ? supplier()!.code + ' · ' + supplier()!.name : ('${K}.allSuppliers' | translate) }}</span>
            <button nz-button type="button" (click)="pickSupplier()" data-testid="bi-pur-supplier-pick">{{ '${K}.choose' | translate }}</button>
            @if (supplier()) { <button nz-button nzType="link" type="button" (click)="supplier.set(null); clear()" data-testid="bi-pur-supplier-clear">{{ '${K}.clearPick' | translate }}</button> }
          </div>
        </div>
        <div class="field"><span id="bi-pur-material-label">{{ '${K}.material' | translate }}</span>
          <div class="picker" role="group" aria-labelledby="bi-pur-material-label">
            <span [attr.translate]="material() ? 'no' : null" data-testid="bi-pur-material">{{ material() ? material()!.code + ' · ' + material()!.name : ('${K}.allMaterials' | translate) }}</span>
            <button nz-button type="button" (click)="pickMaterial()" data-testid="bi-pur-material-pick">{{ '${K}.choose' | translate }}</button>
            @if (material()) { <button nz-button nzType="link" type="button" (click)="material.set(null); clear()" data-testid="bi-pur-material-clear">{{ '${K}.clearPick' | translate }}</button> }
          </div>
        </div>
        <button nz-button nzType="primary" type="button" [disabled]="loading()" (click)="load()" data-testid="bi-pur-load">{{ (loading() ? '${K}.loading' : '${K}.load') | translate }}</button>
        @if (canExport()) {
          <button nz-button type="button" [disabled]="!report() || report()!.totalCount === 0 || exporting() || loading()" (click)="exportCsv()" data-testid="bi-pur-export">{{ (exporting() ? '${K}.exporting' : '${K}.export') | translate }}</button>
        } @else {
          <button nz-button type="button" disabled aria-describedby="bi-pur-export-reason" data-testid="bi-pur-export">{{ '${K}.export' | translate }}</button>
          <span id="bi-pur-export-reason" class="muted" data-testid="bi-pur-export-reason">{{ '${K}.exportDenied' | translate }}</span>
        }
      </div>
      <div class="views" role="group" [attr.aria-label]="'${K}.view' | translate">
        @for (v of views; track v) {
          <button nz-button type="button" [nzType]="view() === v ? 'primary' : 'default'" [attr.aria-pressed]="view() === v"
            [disabled]="loading() || exporting()" (click)="switchView(v)" [attr.data-testid]="'bi-pur-view-' + v">{{ viewKeys[v] | translate }}</button>
        }
      </div>
      @if (inputKey()) { <p class="field-error" role="alert" data-testid="bi-pur-input-error">{{ inputKey()! | translate }}</p> }
      @if (failure(); as f) {
        <nz-alert nzType="error" nzShowIcon aria-live="polite" [nzMessage]="message(f)" data-testid="bi-pur-error" />
        @if (f.rerun) { <button nz-button type="button" (click)="rerun()" [disabled]="loading()" class="rerun" data-testid="bi-pur-rerun">{{ '${K}.rerun' | translate }}</button> }
      }
      @if (notice(); as n) { <nz-alert nzType="success" nzShowIcon aria-live="polite" [nzMessage]="'${K}.exported' | translate: { count: n.count, currencies: n.currencies }" data-testid="bi-pur-notice" /> }
      @if (report(); as r) {
        <dl class="summary" data-testid="bi-pur-summary">
          <div><dt>{{ '${K}.period' | translate }}</dt><dd data-testid="bi-pur-period">{{ r.from }} – {{ r.through }}</dd></div>
          <div><dt>{{ '${K}.generatedAt' | translate }}</dt><dd data-testid="bi-pur-generated">{{ displayTime(r.generatedAt, true) }}</dd></div>
          <div><dt>{{ '${K}.sources' | translate }}</dt><dd data-testid="bi-pur-sources">{{ '${K}.sourceCounts' | translate: { orders: r.totals.orderLineCount, receipts: r.totals.receiptLineCount, returns: r.totals.returnLineCount } }}</dd></div>
          <div><dt>{{ (view() === 'purchase-detail' ? '${K}.rowCount' : '${K}.groupCount') | translate }}</dt><dd data-testid="bi-pur-total">{{ r.totalCount }}</dd></div>
          <div class="wide"><dt>{{ '${K}.orderedTotals' | translate }}</dt>
            @for (c of r.totals.currencies; track c.currency) {
              <dd class="number" [attr.data-testid]="'bi-pur-currency-' + c.currency"><span translate="no">{{ c.currency }}</span> · {{ '${K}.net' | translate }} {{ amount(c.orderedNet) }} · {{ '${K}.tax' | translate }} {{ amount(c.orderedTax) }} · {{ '${K}.gross' | translate }} {{ amount(c.orderedGross) }}</dd>
            } @empty { <dd data-testid="bi-pur-currency-none">{{ '${K}.noOrderAmounts' | translate }}</dd> }
          </div>
        </dl>
        @if (r.totalCount === 0) { <p role="status" class="erp-sr-only" data-testid="bi-pur-empty">{{ '${K}.empty' | translate }}</p> }
      }
      <nz-table #table [nzData]="rows()" [nzLoading]="loading()" [nzFrontPagination]="false" [nzShowPagination]="false"
        [nzNoResult]="(report() ? '${K}.empty' : failure() ? '${K}.unavailable' : '${K}.prompt') | translate"
        nzSize="small" [nzScroll]="{ x: view() === 'purchase-detail' ? '1610px' : '1200px' }" data-testid="bi-pur-table">
        @switch (view()) {
          @case ('purchase-detail') {
            <thead><tr>
              <th nzWidth="110px">{{ '${K}.businessDate' | translate }}</th><th nzWidth="130px">{{ '${K}.sourceType' | translate }}</th><th nzWidth="180px">{{ '${K}.documentNo' | translate }}</th>
              <th nzWidth="110px">{{ '${K}.status' | translate }}</th><th nzWidth="190px">{{ '${K}.supplier' | translate }}</th><th nzWidth="190px">{{ '${K}.material' | translate }}</th>
              <th class="number" nzWidth="110px">{{ '${K}.quantity' | translate }}</th><th class="number" nzWidth="120px">{{ '${K}.unitPrice' | translate }}</th><th nzWidth="80px">{{ '${K}.currency' | translate }}</th>
              <th class="number" nzWidth="130px">{{ '${K}.net' | translate }}</th><th class="number" nzWidth="120px">{{ '${K}.tax' | translate }}</th><th class="number" nzWidth="140px">{{ '${K}.gross' | translate }}</th>
            </tr></thead>
            <tbody>@for (row of detailRows(); track row.sourceType + '-' + row.lineId) {
              <tr [attr.data-testid]="'bi-pur-row-' + row.sourceType + '-' + row.lineId">
                <td>{{ row.businessDate }}</td><td>{{ label(sourceTypes, row.sourceType) }}</td>
                <td class="nowrap" translate="no">{{ row.documentNo ?? '#' + row.documentId }} / {{ row.lineNo }}</td><td>{{ label(statuses, row.status) }}</td>
                <td translate="no">{{ party(row.supplierCode, row.supplierName, row.supplierId) }}</td>
                <td translate="no">{{ party(row.materialCode, row.materialName, row.materialId) }}</td>
                <td class="number">{{ amount(row.quantity) }}</td><td class="number">{{ amount(row.unitPrice) }}</td><td translate="no">{{ row.currency }}</td>
                <td class="number">{{ optional(row.originalNet) }}</td><td class="number">{{ optional(row.originalTax) }}</td><td class="number">{{ optional(row.originalGross) }}</td>
              </tr>
            }</tbody>
          }
          @case ('purchase-by-product') {
            <thead><tr>
              <th>{{ '${K}.material' | translate }}</th><th>{{ '${K}.currency' | translate }}</th>
              <th class="number">{{ '${K}.orderLines' | translate }}</th><th class="number">{{ '${K}.receiptLines' | translate }}</th><th class="number">{{ '${K}.returnLines' | translate }}</th>
              <th class="number">{{ '${K}.orderedQty' | translate }}</th><th class="number">{{ '${K}.receivedQty' | translate }}</th><th class="number">{{ '${K}.returnedQty' | translate }}</th>
              <th class="number">{{ '${K}.net' | translate }}</th><th class="number">{{ '${K}.tax' | translate }}</th><th class="number">{{ '${K}.gross' | translate }}</th>
            </tr></thead>
            <tbody>@for (row of productRows(); track row.materialId + '-' + row.currency) {
              <tr [attr.data-testid]="'bi-pur-row-' + row.materialId + '-' + row.currency">
                <td translate="no">{{ party(row.materialCode, row.materialName, row.materialId) }}</td><td translate="no">{{ row.currency }}</td>
                <td class="number">{{ row.orderLineCount }}</td><td class="number">{{ row.receiptLineCount }}</td><td class="number">{{ row.returnLineCount }}</td>
                <td class="number">{{ amount(row.orderedQuantity) }}</td><td class="number">{{ amount(row.postedReceivedQuantity) }}</td><td class="number">{{ amount(row.postedReturnedQuantity) }}</td>
                <td class="number">{{ amount(row.orderedNet) }}</td><td class="number">{{ amount(row.orderedTax) }}</td><td class="number">{{ amount(row.orderedGross) }}</td>
              </tr>
            }</tbody>
          }
          @case ('purchase-by-supplier') {
            <thead><tr>
              <th>{{ '${K}.supplier' | translate }}</th><th>{{ '${K}.currency' | translate }}</th>
              <th class="number">{{ '${K}.orderLines' | translate }}</th><th class="number">{{ '${K}.receiptLines' | translate }}</th><th class="number">{{ '${K}.returnLines' | translate }}</th>
              <th class="number">{{ '${K}.net' | translate }}</th><th class="number">{{ '${K}.tax' | translate }}</th><th class="number">{{ '${K}.gross' | translate }}</th>
            </tr></thead>
            <tbody>@for (row of supplierRows(); track row.supplierId + '-' + row.currency) {
              <tr [attr.data-testid]="'bi-pur-row-' + row.supplierId + '-' + row.currency">
                <td translate="no">{{ party(row.supplierCode, row.supplierName, row.supplierId) }}</td><td translate="no">{{ row.currency }}</td>
                <td class="number">{{ row.orderLineCount }}</td><td class="number">{{ row.receiptLineCount }}</td><td class="number">{{ row.returnLineCount }}</td>
                <td class="number">{{ amount(row.orderedNet) }}</td><td class="number">{{ amount(row.orderedTax) }}</td><td class="number">{{ amount(row.orderedGross) }}</td>
              </tr>
            }</tbody>
          }
        }
      </nz-table>
      @if (report(); as r) {
        <nav class="pager" [attr.aria-label]="'${K}.pager' | translate">
          <button nz-button type="button" [disabled]="loading() || r.page <= 1" (click)="previous()" data-testid="bi-pur-prev">{{ '${K}.previous' | translate }}</button>
          <span data-testid="bi-pur-page">{{ '${K}.pageOf' | translate: { page: r.page, pages: pages() } }}</span>
          <button nz-button type="button" [disabled]="loading() || !r.nextToken" (click)="next()" data-testid="bi-pur-next">{{ '${K}.next' | translate }}</button>
        </nav>
      }
    </section>
  `,
  styles: `
    .report { display: grid; gap: 16px; color: var(--erp-color-text); }
    h1 { font-size: 20px; margin: 0; text-wrap: balance; }
    p { margin: 0; overflow-wrap: anywhere; }
    .muted { color: var(--erp-color-text-secondary); }
    .filters, .views, .pager { display: flex; flex-wrap: wrap; align-items: end; gap: 12px; }
    .views, .pager { align-items: center; gap: 8px; }
    .filters label, .field { display: grid; gap: 4px; }
    .picker { display: flex; align-items: center; gap: 8px; flex-wrap: wrap; }
    input { min-width: 140px; padding: 6px; border: 1px solid var(--erp-color-border); border-radius: 4px;
      background: var(--erp-color-bg-container); color: var(--erp-color-text); }
    input:focus-visible { outline: 2px solid var(--erp-color-primary); }
    .field-error { color: var(--erp-color-error-text); }
    .summary { display: grid; grid-template-columns: repeat(auto-fit, minmax(min(100%, 200px), 1fr)); gap: 8px 16px; margin: 0; }
    .summary div { display: grid; gap: 2px; align-content: start; }
    .summary .wide { grid-column: 1 / -1; }
    dt { color: var(--erp-color-text-secondary); }
    dd { margin: 0; overflow-wrap: anywhere; }
    .number { font-variant-numeric: tabular-nums; text-align: end; }
    .summary .number { text-align: start; }
    .nowrap { white-space: nowrap; }
    .rerun { justify-self: start; }
  `,
})
export class PurchaseReportPage extends BiSavedSetReportPageBase<PurchaseReportView, PurchaseReportCriteria, PurchaseReportResult,
  { count: number; currencies: number }> {
  private readonly api = inject(PurchaseReportService);
  private readonly suppliers = inject(SupplierService);
  private readonly items = inject(ItemService);
  protected readonly sourceTypes = SOURCE_TYPES;
  protected readonly statuses = STATUSES;
  protected readonly pageSize = PURCHASE_REPORT_PAGE_SIZE;
  protected readonly keyPrefix = K;
  protected readonly failureKeys = { expired: `${K}.expired`, stale: `${K}.stale`, tooLarge: `${K}.tooLarge`,
    inconsistent: `${K}.inconsistent`, incomplete: `${K}.incomplete` };
  protected readonly watchedPermissions = PURCHASE_REPORT_VIEW_PERMISSIONS;
  protected readonly exportPermission = PURCHASE_REPORT_EXPORT_PERMISSION;
  readonly views = PURCHASE_REPORT_VIEWS;
  readonly viewKeys: Readonly<Record<PurchaseReportView, string>> = { 'purchase-detail': `${K}.views.detail`,
    'purchase-by-product': `${K}.views.byProduct`, 'purchase-by-supplier': `${K}.views.bySupplier` };
  readonly view = signal<PurchaseReportView>('purchase-detail');
  readonly supplier = signal<BiPicked | null>(null);
  readonly material = signal<BiPicked | null>(null);
  readonly detailRows = computed(() => this.rows() as PurchaseDetailRow[]);
  readonly productRows = computed(() => this.rows() as PurchaseProductRow[]);
  readonly supplierRows = computed(() => this.rows() as PurchaseSupplierRow[]);

  protected reset(): void { this.supplier.set(null); this.material.set(null); this.clear(); }

  protected criteria(): PurchaseReportCriteria {
    return { from: this.from, through: this.through, supplierId: this.supplier()?.id ?? null, materialId: this.material()?.id ?? null };
  }

  protected read(criteria: PurchaseReportCriteria, cursor: PurchaseReportCursor) { return this.api.read(this.view(), criteria, cursor); }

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
    if (!shown || shown.totalCount === 0 || !this.applied || !this.sourceSetToken || !this.canExport()) return;
    const generation = this.generation;
    const view = this.view();
    const currencies = shown.totals.currencies.length;
    const fileName = purchaseExportFileName(view, this.applied);
    this.exporting.set(true); this.failure.set(null); this.notice.set(null);
    this.api.export(view, this.applied, this.sourceSetToken).subscribe({
      next: response => void checkPurchaseExport(response, currencies, fileName).then(outcome => {
        if (generation !== this.generation) return;
        this.exporting.set(false);
        if (outcome.kind === 'invalid') { this.failure.set({ key: `${K}.exportInvalid`, trace: null, rerun: false }); return; }
        saveBlob(outcome.blob, outcome.fileName);
        this.notice.set({ count: outcome.count, currencies });
      }),
      error: (error: unknown) => { if (generation !== this.generation) return;
        this.exporting.set(false); this.fail(error); },
    });
  }

  /** Known PUR values are translated; an unknown value is shown as sent rather than hidden. */
  label(keys: Readonly<Record<string, string>>, value: string): string {
    const key = keys[value];
    return key ? this.translate.instant(key) as string : value;
  }
}
