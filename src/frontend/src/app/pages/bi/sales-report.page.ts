import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { TranslatePipe } from '@ngx-translate/core';
import { NzAlertModule } from 'ng-zorro-antd/alert';
import { NzButtonModule } from 'ng-zorro-antd/button';
import { NzTableModule } from 'ng-zorro-antd/table';
import { saveBlob } from '../../shared/export/csv-export';
import { Item, ItemService } from '../../modules/md/item.service';
import { BusinessPartner } from '../../modules/md/business-partner.service';
import { CustomerService } from '../../modules/md/customer.service';
import { BiPicked, BiSavedSetReportPageBase } from './bi-report-page.base';
import {
  checkSalesExport, SALES_REPORT_PAGE_SIZE, SALES_REPORT_VIEWS, SalesAmounts, SalesClientRow, SalesDetailRow,
  salesExportFileName, SalesProductRow, SalesReportCriteria, SalesReportCursor, SalesReportResult, SalesReportService,
  SalesReportView, salesTotalRowsPerCurrency,
} from './sales-report.service';

const K = 'layout.salesReport';
export const SALES_REPORT_VIEW_PERMISSIONS = ['BI.SALES_REPORT.VIEW', 'SAL.REPORT.VIEW'] as const;
export const SALES_REPORT_EXPORT_PERMISSION = 'BI.SALES_REPORT.EXPORT';
const SOURCE_TYPES: Readonly<Record<string, string>> = { Order: `${K}.sourceTypes.order`, Delivery: `${K}.sourceTypes.delivery`,
  Return: `${K}.sourceTypes.return`, Invoice: `${K}.sourceTypes.invoice` };
/** Ordered, returned and invoiced amount triples, in the server's column order. */
const AMOUNT_GROUPS = [
  { key: `${K}.ordered`, net: 'orderedNet', tax: 'orderedTax', gross: 'orderedGross' },
  { key: `${K}.returned`, net: 'returnedNet', tax: 'returnedTax', gross: 'returnedGross' },
  { key: `${K}.invoiced`, net: 'invoicedNet', tax: 'invoicedTax', gross: 'invoicedGross' },
] as const satisfies readonly { key: string; net: keyof SalesAmounts; tax: keyof SalesAmounts; gross: keyof SalesAmounts }[];

/**
 * BI Sales Report (interfaces 4.4.1.6.6–6.8, REQ_F4116.2.2–4, WU-BI-002c7b). The first read captures one SD saved set;
 * the other views reopen it with `sourceSetToken`, later pages follow the view's `nextToken`, and the export sends the
 * viewed `sourceSetToken` with the same filters so the file equals what was viewed (ADR-268). Read-only.
 */
@Component({
  selector: 'erp-sales-report',
  imports: [FormsModule, TranslatePipe, NzAlertModule, NzButtonModule, NzTableModule],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <section class="report" data-testid="bi-sales-report">
      <h1>{{ '${K}.title' | translate }}</h1>
      <p class="muted">{{ '${K}.readOnly' | translate }}</p>
      <div class="filters">
        <label>{{ '${K}.from' | translate }} *<input type="date" name="from" autocomplete="off" [(ngModel)]="from" (ngModelChange)="clear()" data-testid="bi-sal-from" /></label>
        <label>{{ '${K}.through' | translate }} *<input type="date" name="through" autocomplete="off" [(ngModel)]="through" (ngModelChange)="clear()" data-testid="bi-sal-through" /></label>
        <div class="field"><span id="bi-sal-customer-label">{{ '${K}.customer' | translate }}</span>
          <div class="picker" role="group" aria-labelledby="bi-sal-customer-label">
            <span [attr.translate]="customer() ? 'no' : null" data-testid="bi-sal-customer">{{ customer() ? customer()!.code + ' · ' + customer()!.name : ('${K}.allCustomers' | translate) }}</span>
            <button nz-button type="button" (click)="pickCustomer()" data-testid="bi-sal-customer-pick">{{ '${K}.choose' | translate }}</button>
            @if (customer()) { <button nz-button nzType="link" type="button" (click)="customer.set(null); clear()" data-testid="bi-sal-customer-clear">{{ '${K}.clearPick' | translate }}</button> }
          </div>
        </div>
        <div class="field"><span id="bi-sal-item-label">{{ '${K}.item' | translate }}</span>
          <div class="picker" role="group" aria-labelledby="bi-sal-item-label">
            <span [attr.translate]="item() ? 'no' : null" data-testid="bi-sal-item">{{ item() ? item()!.code + ' · ' + item()!.name : ('${K}.allItems' | translate) }}</span>
            <button nz-button type="button" (click)="pickItem()" data-testid="bi-sal-item-pick">{{ '${K}.choose' | translate }}</button>
            @if (item()) { <button nz-button nzType="link" type="button" (click)="item.set(null); clear()" data-testid="bi-sal-item-clear">{{ '${K}.clearPick' | translate }}</button> }
          </div>
        </div>
        <button nz-button nzType="primary" type="button" [disabled]="loading()" (click)="load()" data-testid="bi-sal-load">{{ (loading() ? '${K}.loading' : '${K}.load') | translate }}</button>
        @if (canExport()) {
          <button nz-button type="button" [disabled]="!report() || report()!.totalCount === 0 || exporting() || loading()" (click)="exportCsv()" data-testid="bi-sal-export">{{ (exporting() ? '${K}.exporting' : '${K}.export') | translate }}</button>
        } @else {
          <button nz-button type="button" disabled aria-describedby="bi-sal-export-reason" data-testid="bi-sal-export">{{ '${K}.export' | translate }}</button>
          <span id="bi-sal-export-reason" class="muted" data-testid="bi-sal-export-reason">{{ '${K}.exportDenied' | translate }}</span>
        }
      </div>
      <div class="views" role="group" [attr.aria-label]="'${K}.view' | translate">
        @for (v of views; track v) {
          <button nz-button type="button" [nzType]="view() === v ? 'primary' : 'default'" [attr.aria-pressed]="view() === v"
            [disabled]="loading() || exporting()" (click)="switchView(v)" [attr.data-testid]="'bi-sal-view-' + v">{{ viewKeys[v] | translate }}</button>
        }
      </div>
      @if (inputKey()) { <p class="field-error" role="alert" data-testid="bi-sal-input-error">{{ inputKey()! | translate }}</p> }
      @if (failure(); as f) {
        <nz-alert nzType="error" nzShowIcon aria-live="polite" [nzMessage]="message(f)" data-testid="bi-sal-error" />
        @if (f.rerun) { <button nz-button type="button" (click)="rerun()" [disabled]="loading()" class="rerun" data-testid="bi-sal-rerun">{{ '${K}.rerun' | translate }}</button> }
      }
      @if (notice(); as n) { <nz-alert nzType="success" nzShowIcon aria-live="polite" [nzMessage]="'${K}.exported' | translate: n" data-testid="bi-sal-notice" /> }
      @if (report(); as r) {
        <dl class="summary" data-testid="bi-sal-summary">
          <div><dt>{{ '${K}.period' | translate }}</dt><dd data-testid="bi-sal-period">{{ r.from }} – {{ r.through }}</dd></div>
          <div><dt>{{ '${K}.generatedAt' | translate }}</dt><dd data-testid="bi-sal-generated">{{ displayTime(r.generatedAt, true) }}</dd></div>
          <div><dt>{{ '${K}.sources' | translate }}</dt><dd data-testid="bi-sal-sources">{{ '${K}.sourceCounts' | translate: { orders: r.totals.orderLineCount, deliveries: r.totals.deliveryLineCount, returns: r.totals.returnLineCount, invoices: r.totals.invoiceLineCount } }}</dd></div>
          <div><dt>{{ (view() === 'sales-detail' ? '${K}.rowCount' : '${K}.groupCount') | translate }}</dt><dd data-testid="bi-sal-total">{{ r.totalCount }}</dd></div>
          <div class="wide"><dt>{{ '${K}.amountTotals' | translate }}</dt>
            @for (c of r.totals.currencies; track c.currency) {
              <dd class="number" [attr.data-testid]="'bi-sal-currency-' + c.currency">
                <span class="currency" translate="no">{{ c.currency }}</span>
                @for (g of groups; track g.key) {
                  <span class="triple">{{ g.key | translate }} · {{ '${K}.net' | translate }} {{ amount(c[g.net]) }} · {{ '${K}.tax' | translate }} {{ amount(c[g.tax]) }} · {{ '${K}.gross' | translate }} {{ amount(c[g.gross]) }}</span>
                }
              </dd>
            } @empty { <dd data-testid="bi-sal-currency-none">{{ '${K}.noAmounts' | translate }}</dd> }
          </div>
        </dl>
        @if (r.totalCount === 0) { <p role="status" class="erp-sr-only" data-testid="bi-sal-empty">{{ '${K}.empty' | translate }}</p> }
      }
      <nz-table #table [nzData]="rows()" [nzLoading]="loading()" [nzFrontPagination]="false" [nzShowPagination]="false"
        [nzNoResult]="(report() ? '${K}.empty' : failure() ? '${K}.unavailable' : '${K}.prompt') | translate"
        nzSize="small" [nzScroll]="{ x: view() === 'sales-detail' ? '1460px' : '2200px' }" data-testid="bi-sal-table">
        @switch (view()) {
          @case ('sales-detail') {
            <thead><tr>
              <th nzWidth="110px">{{ '${K}.businessDate' | translate }}</th><th nzWidth="130px">{{ '${K}.sourceType' | translate }}</th><th nzWidth="180px">{{ '${K}.documentNo' | translate }}</th>
              <th nzWidth="200px">{{ '${K}.customer' | translate }}</th><th nzWidth="200px">{{ '${K}.item' | translate }}</th>
              <th class="number" nzWidth="110px">{{ '${K}.quantity' | translate }}</th><th nzWidth="80px">{{ '${K}.currency' | translate }}</th>
              <th class="number" nzWidth="150px">{{ '${K}.net' | translate }}</th><th class="number" nzWidth="140px">{{ '${K}.tax' | translate }}</th><th class="number" nzWidth="160px">{{ '${K}.gross' | translate }}</th>
            </tr></thead>
            <tbody>@for (row of detailRows(); track row.sourceType + '-' + row.lineId) {
              <tr [attr.data-testid]="'bi-sal-row-' + row.sourceType + '-' + row.lineId">
                <td>{{ row.businessDate }}</td><td>{{ label(row.sourceType) }}</td>
                <td class="nowrap" translate="no">{{ row.documentNo ?? '#' + row.documentId }} / {{ row.lineNo }}</td>
                <td translate="no">{{ party(row.customerCode, row.customerName, row.customerId) }}</td>
                <td translate="no">{{ party(row.itemCode, row.itemName, row.itemId) }}</td>
                <td class="number">{{ amount(row.quantity) }}</td><td translate="no">{{ row.currency }}</td>
                <td class="number">{{ optional(row.originalNet) }}</td><td class="number">{{ optional(row.originalTax) }}</td><td class="number">{{ optional(row.originalGross) }}</td>
              </tr>
            }</tbody>
          }
          @case ('sales-by-product') {
            <thead>
              <tr>
                <th rowspan="2">{{ '${K}.item' | translate }}</th><th rowspan="2">{{ '${K}.currency' | translate }}</th>
                <th colspan="4" class="group">{{ '${K}.lineCounts' | translate }}</th><th colspan="4" class="group">{{ '${K}.quantities' | translate }}</th>
                @for (g of groups; track g.key) { <th colspan="3" class="group">{{ g.key | translate }}</th> }
              </tr>
              <tr>
                <th class="number">{{ '${K}.orders' | translate }}</th><th class="number">{{ '${K}.deliveries' | translate }}</th><th class="number">{{ '${K}.returns' | translate }}</th><th class="number">{{ '${K}.invoices' | translate }}</th>
                <th class="number">{{ '${K}.orders' | translate }}</th><th class="number">{{ '${K}.deliveries' | translate }}</th><th class="number">{{ '${K}.returns' | translate }}</th><th class="number">{{ '${K}.invoices' | translate }}</th>
                @for (g of groups; track g.key) { <th class="number">{{ '${K}.net' | translate }}</th><th class="number">{{ '${K}.tax' | translate }}</th><th class="number">{{ '${K}.gross' | translate }}</th> }
              </tr>
            </thead>
            <tbody>@for (row of productRows(); track row.itemId + '-' + row.currency) {
              <tr [attr.data-testid]="'bi-sal-row-' + row.itemId + '-' + row.currency">
                <td translate="no">{{ party(row.itemCode, row.itemName, row.itemId) }}</td><td translate="no">{{ row.currency }}</td>
                <td class="number">{{ row.orderLineCount }}</td><td class="number">{{ row.deliveryLineCount }}</td><td class="number">{{ row.returnLineCount }}</td><td class="number">{{ row.invoiceLineCount }}</td>
                <td class="number">{{ amount(row.orderedQuantity) }}</td><td class="number">{{ amount(row.deliveredQuantity) }}</td><td class="number">{{ amount(row.returnedQuantity) }}</td><td class="number">{{ amount(row.invoicedQuantity) }}</td>
                @for (g of groups; track g.key) { <td class="number">{{ amount(row[g.net]) }}</td><td class="number">{{ amount(row[g.tax]) }}</td><td class="number">{{ amount(row[g.gross]) }}</td> }
              </tr>
            }</tbody>
          }
          @case ('sales-by-client') {
            <thead>
              <tr>
                <th rowspan="2">{{ '${K}.customer' | translate }}</th><th rowspan="2">{{ '${K}.currency' | translate }}</th>
                <th colspan="4" class="group">{{ '${K}.lineCounts' | translate }}</th>
                @for (g of groups; track g.key) { <th colspan="3" class="group">{{ g.key | translate }}</th> }
              </tr>
              <tr>
                <th class="number">{{ '${K}.orders' | translate }}</th><th class="number">{{ '${K}.deliveries' | translate }}</th><th class="number">{{ '${K}.returns' | translate }}</th><th class="number">{{ '${K}.invoices' | translate }}</th>
                @for (g of groups; track g.key) { <th class="number">{{ '${K}.net' | translate }}</th><th class="number">{{ '${K}.tax' | translate }}</th><th class="number">{{ '${K}.gross' | translate }}</th> }
              </tr>
            </thead>
            <tbody>@for (row of clientRows(); track row.customerId + '-' + row.currency) {
              <tr [attr.data-testid]="'bi-sal-row-' + row.customerId + '-' + row.currency">
                <td translate="no">{{ party(row.customerCode, row.customerName, row.customerId) }}</td><td translate="no">{{ row.currency }}</td>
                <td class="number">{{ row.orderLineCount }}</td><td class="number">{{ row.deliveryLineCount }}</td><td class="number">{{ row.returnLineCount }}</td><td class="number">{{ row.invoiceLineCount }}</td>
                @for (g of groups; track g.key) { <td class="number">{{ amount(row[g.net]) }}</td><td class="number">{{ amount(row[g.tax]) }}</td><td class="number">{{ amount(row[g.gross]) }}</td> }
              </tr>
            }</tbody>
          }
        }
      </nz-table>
      @if (report(); as r) {
        <nav class="pager" [attr.aria-label]="'${K}.pager' | translate">
          <button nz-button type="button" [disabled]="loading() || r.page <= 1" (click)="previous()" data-testid="bi-sal-prev">{{ '${K}.previous' | translate }}</button>
          <span data-testid="bi-sal-page">{{ '${K}.pageOf' | translate: { page: r.page, pages: pages() } }}</span>
          <button nz-button type="button" [disabled]="loading() || !r.nextToken" (click)="next()" data-testid="bi-sal-next">{{ '${K}.next' | translate }}</button>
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
    .summary dd.number { display: grid; gap: 2px; }
    .currency { font-weight: 600; }
    .number { font-variant-numeric: tabular-nums; text-align: end; }
    .summary .number { text-align: start; }
    .nowrap { white-space: nowrap; }
    th.group { text-align: center; }
    .rerun { justify-self: start; }
  `,
})
export class SalesReportPage extends BiSavedSetReportPageBase<SalesReportView, SalesReportCriteria, SalesReportResult,
  { count: number; totals: number; currencies: number }> {
  private readonly api = inject(SalesReportService);
  private readonly customers = inject(CustomerService);
  private readonly items = inject(ItemService);
  protected readonly groups = AMOUNT_GROUPS;
  protected readonly pageSize = SALES_REPORT_PAGE_SIZE;
  protected readonly keyPrefix = K;
  protected readonly failureKeys = { expired: `${K}.expired`, stale: `${K}.stale`, tooLarge: `${K}.tooLarge`,
    inconsistent: `${K}.inconsistent`, incomplete: `${K}.incomplete` };
  protected readonly watchedPermissions = SALES_REPORT_VIEW_PERMISSIONS;
  protected readonly exportPermission = SALES_REPORT_EXPORT_PERMISSION;
  readonly views = SALES_REPORT_VIEWS;
  readonly viewKeys: Readonly<Record<SalesReportView, string>> = { 'sales-detail': `${K}.views.detail`,
    'sales-by-product': `${K}.views.byProduct`, 'sales-by-client': `${K}.views.byClient` };
  readonly view = signal<SalesReportView>('sales-detail');
  readonly customer = signal<BiPicked | null>(null);
  readonly item = signal<BiPicked | null>(null);
  readonly detailRows = computed(() => this.rows() as SalesDetailRow[]);
  readonly productRows = computed(() => this.rows() as SalesProductRow[]);
  readonly clientRows = computed(() => this.rows() as SalesClientRow[]);

  protected reset(): void { this.customer.set(null); this.item.set(null); this.clear(); }

  protected criteria(): SalesReportCriteria {
    return { from: this.from, through: this.through, customerId: this.customer()?.id ?? null, itemId: this.item()?.id ?? null };
  }

  protected read(criteria: SalesReportCriteria, cursor: SalesReportCursor) { return this.api.read(this.view(), criteria, cursor); }

  pickCustomer(): void {
    this.dialogs.select<BusinessPartner>({ titleKey: `${K}.chooseCustomer`, columns: this.columns<BusinessPartner>(),
      load: query => this.customers.list({ page: query.page, pageSize: query.pageSize, keyword: query.keyword, sort: 'code' }),
      rowKey: row => row.id, errorCodes: ['COMMON.PERMISSION.DENIED'] }).subscribe(rows => {
      const picked = rows?.[0];
      if (picked) { this.customer.set({ id: picked.id, code: picked.code, name: picked.name }); this.clear(); }
    });
  }

  pickItem(): void {
    this.dialogs.select<Item>({ titleKey: `${K}.chooseItem`, columns: this.columns<Item>(),
      load: query => this.items.list({ page: query.page, pageSize: query.pageSize, keyword: query.keyword, sort: 'code' }),
      rowKey: row => row.id, errorCodes: ['COMMON.PERMISSION.DENIED'] }).subscribe(rows => {
      const picked = rows?.[0];
      if (picked) { this.item.set({ id: picked.id, code: picked.code, name: picked.name }); this.clear(); }
    });
  }

  exportCsv(): void {
    const shown = this.report();
    if (!shown || shown.totalCount === 0 || !this.applied || !this.sourceSetToken || !this.canExport()) return;
    const generation = this.generation;
    const view = this.view();
    const currencies = shown.totals.currencies.length;
    const totals = currencies * salesTotalRowsPerCurrency(view);
    const fileName = salesExportFileName(view, this.applied);
    this.exporting.set(true); this.failure.set(null); this.notice.set(null);
    this.api.export(view, this.applied, this.sourceSetToken).subscribe({
      next: response => void checkSalesExport(response, totals, fileName).then(outcome => {
        if (generation !== this.generation) return;
        this.exporting.set(false);
        if (outcome.kind === 'invalid') { this.failure.set({ key: `${K}.exportInvalid`, trace: null, rerun: false }); return; }
        saveBlob(outcome.blob, outcome.fileName);
        this.notice.set({ count: outcome.count, totals, currencies });
      }),
      error: (error: unknown) => { if (generation !== this.generation) return;
        this.exporting.set(false); this.fail(error); },
    });
  }

  /** Known SD source types are translated; an unknown value is shown as sent rather than hidden. */
  label(value: string): string {
    const key = SOURCE_TYPES[value];
    return key ? this.translate.instant(key) as string : value;
  }
}
