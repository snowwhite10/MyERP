import { HttpErrorResponse } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, computed, effect, inject, signal, untracked } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { NzAlertModule } from 'ng-zorro-antd/alert';
import { NzButtonModule } from 'ng-zorro-antd/button';
import { NzTableModule } from 'ng-zorro-antd/table';
import { Subscription } from 'rxjs';
import { PermissionService } from '../../core/auth/permission.service';
import { CompanyContextService } from '../../core/company/company-context.service';
import { apiErrorKey, apiErrorTraceId, PERMISSION_DENIED_ERROR_KEY } from '../../core/http/api-error';
import { LanguageService } from '../../core/i18n/language.service';
import { displayTime } from '../../shared/date';
import { formatDecimalText } from '../../shared/decimal-text';
import { checkCsvExport, saveBlob } from '../../shared/export/csv-export';
import { ErpDialogService } from '../../shared/dialogs/dialog.service';
import { Item, ItemService } from '../../modules/md/item.service';
import { BusinessPartner } from '../../modules/md/business-partner.service';
import { CustomerService } from '../../modules/md/customer.service';
import { statementRangeDays } from './statement-page.base';
import {
  SALES_ORDER_TRACKING_PAGE_SIZE, SalesOrderTrackingCriteria, SalesOrderTrackingCursor,
  SalesOrderTrackingResult, SalesOrderTrackingService,
} from './sales-order-tracking.service';

type Picked = { id: number; code: string; name: string };
type Failure = { key: string; trace: string | null; rerun: boolean };

const K = 'layout.salesOrderTracking';
export const SALES_ORDER_TRACKING_VIEW_PERMISSIONS = ['BI.SALES_REPORT.VIEW', 'SAL.REPORT.VIEW'] as const;
const STATUSES: Readonly<Record<string, string>> = { Approved: `${K}.statuses.approved`, Cancelled: `${K}.statuses.cancelled` };

/**
 * BI Sales Order Tracking (interface 4.4.1.7.5, REQ_F4117.2.1, WU-BI-002c7e2). "Run report" captures one SD saved
 * tracking set; later pages follow its `nextToken`. Export reopens the same saved set with its sourceSetToken.
 */
@Component({
  selector: 'erp-sales-order-tracking',
  imports: [FormsModule, TranslatePipe, NzAlertModule, NzButtonModule, NzTableModule],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <section class="report" data-testid="bi-sales-order-tracking">
      <h1>{{ '${K}.title' | translate }}</h1>
      <p class="muted">{{ '${K}.readOnly' | translate }}</p>
      <div class="filters">
        <label>{{ '${K}.from' | translate }} *<input type="date" name="from" autocomplete="off" [(ngModel)]="from" (ngModelChange)="clear()" data-testid="bi-sot-from" /></label>
        <label>{{ '${K}.through' | translate }} *<input type="date" name="through" autocomplete="off" [(ngModel)]="through" (ngModelChange)="clear()" data-testid="bi-sot-through" /></label>
        <div class="field"><span id="bi-sot-customer-label">{{ '${K}.customer' | translate }}</span>
          <div class="picker" role="group" aria-labelledby="bi-sot-customer-label">
            <span [attr.translate]="customer() ? 'no' : null" data-testid="bi-sot-customer">{{ customer() ? customer()!.code + ' · ' + customer()!.name : ('${K}.allCustomers' | translate) }}</span>
            <button nz-button type="button" (click)="pickCustomer()" data-testid="bi-sot-customer-pick">{{ '${K}.choose' | translate }}</button>
            @if (customer()) { <button nz-button nzType="link" type="button" (click)="customer.set(null); clear()" data-testid="bi-sot-customer-clear">{{ '${K}.clearPick' | translate }}</button> }
          </div>
        </div>
        <div class="field"><span id="bi-sot-item-label">{{ '${K}.item' | translate }}</span>
          <div class="picker" role="group" aria-labelledby="bi-sot-item-label">
            <span [attr.translate]="item() ? 'no' : null" data-testid="bi-sot-item">{{ item() ? item()!.code + ' · ' + item()!.name : ('${K}.allItems' | translate) }}</span>
            <button nz-button type="button" (click)="pickItem()" data-testid="bi-sot-item-pick">{{ '${K}.choose' | translate }}</button>
            @if (item()) { <button nz-button nzType="link" type="button" (click)="item.set(null); clear()" data-testid="bi-sot-item-clear">{{ '${K}.clearPick' | translate }}</button> }
          </div>
        </div>
        <label class="check"><input type="checkbox" name="openOnly" [(ngModel)]="openOnly" (ngModelChange)="clear()" data-testid="bi-sot-open-only" />{{ '${K}.openOnly' | translate }}</label>
        <button nz-button nzType="primary" type="button" [disabled]="loading()" (click)="load()" data-testid="bi-sot-load">{{ (loading() ? '${K}.loading' : '${K}.load') | translate }}</button>
        <button nz-button type="button" [disabled]="!canExport() || !report()?.totalCount || !firstPage?.sourceSetToken || loading() || exporting()" aria-describedby="bi-sot-export-reason" (click)="exportCsv()" data-testid="bi-sot-export">{{ (exporting() ? '${K}.exporting' : '${K}.export') | translate }}</button>
        @if (!canExport() || !report()?.totalCount || !firstPage?.sourceSetToken) { <span id="bi-sot-export-reason" class="muted" data-testid="bi-sot-export-reason">{{ (!canExport() ? '${K}.exportDenied' : !report()?.totalCount ? '${K}.exportEmpty' : '${K}.exportUnavailable') | translate }}</span> }
      </div>
      @if (inputKey()) { <p class="field-error" role="alert" data-testid="bi-sot-input-error">{{ inputKey()! | translate }}</p> }
      @if (failure(); as f) {
        <nz-alert nzType="error" nzShowIcon aria-live="polite" [nzMessage]="message(f)" data-testid="bi-sot-error" />
        @if (f.rerun) { <button nz-button type="button" (click)="rerun()" [disabled]="loading()" class="rerun" data-testid="bi-sot-rerun">{{ '${K}.rerun' | translate }}</button> }
      }
      @if (notice(); as count) { <nz-alert nzType="info" nzShowIcon aria-live="polite" [nzMessage]="'${K}.exported' | translate: { count }" data-testid="bi-sot-exported" /> }
      @if (report(); as r) {
        <dl class="summary" data-testid="bi-sot-summary">
          <div><dt>{{ '${K}.period' | translate }}</dt><dd data-testid="bi-sot-period">{{ r.from }} – {{ r.through }}</dd></div>
          <div><dt>{{ '${K}.generatedAt' | translate }}</dt><dd data-testid="bi-sot-generated">{{ displayTime(r.generatedAt, true) }}</dd></div>
          <div><dt>{{ '${K}.lineCount' | translate }}</dt><dd data-testid="bi-sot-lines">{{ r.totals.lineCount }}</dd></div>
          <div><dt>{{ '${K}.openLineCount' | translate }}</dt><dd data-testid="bi-sot-open-lines">{{ r.totals.openLineCount }}</dd></div>
          <div><dt>{{ '${K}.cancelledLineCount' | translate }}</dt><dd data-testid="bi-sot-cancelled-lines">{{ r.totals.cancelledLineCount }}</dd></div>
        </dl>
        <p class="muted" data-testid="bi-sot-qty-note">{{ '${K}.qtyNote' | translate }}</p>
        @if (r.totalCount === 0) { <p role="status" data-testid="bi-sot-empty">{{ (applied?.openOnly ? '${K}.emptyOpen' : '${K}.empty') | translate }}</p> }
      }
      <nz-table [nzData]="rows()" [nzLoading]="loading()" [nzFrontPagination]="false" [nzShowPagination]="false"
        [nzNoResult]="(report() ? (applied?.openOnly ? '${K}.emptyOpen' : '${K}.empty') : failure() ? '${K}.unavailable' : '${K}.prompt') | translate"
        nzSize="small" [nzScroll]="{ x: '1400px' }" data-testid="bi-sot-table">
        <thead><tr>
          <th>{{ '${K}.businessDate' | translate }}</th><th>{{ '${K}.documentNo' | translate }}</th><th>{{ '${K}.status' | translate }}</th>
          <th>{{ '${K}.customer' | translate }}</th><th>{{ '${K}.item' | translate }}</th>
          <th class="number">{{ '${K}.ordered' | translate }}</th><th class="number">{{ '${K}.delivered' | translate }}</th>
          <th class="number">{{ '${K}.returned' | translate }}</th><th class="number">{{ '${K}.pending' | translate }}</th><th class="number">{{ '${K}.invoiced' | translate }}</th>
          <th class="number">{{ '${K}.open' | translate }}</th><th>{{ '${K}.currency' | translate }}</th><th class="number">{{ '${K}.gross' | translate }}</th>
        </tr></thead>
        <tbody>@for (row of rows(); track row.lineId) {
          <tr [attr.data-testid]="'bi-sot-row-' + row.lineId" [class.cancelled]="row.status === 'Cancelled'">
            <td>{{ row.businessDate }}</td>
            <td class="nowrap" translate="no">{{ row.documentNo ?? '#' + row.orderId }} / {{ row.lineNo }}</td>
            <td>{{ label(row.status) }}</td>
            <td translate="no">{{ party(row.customerCode, row.customerName, row.customerId) }}</td>
            <td translate="no">{{ party(row.itemCode, row.itemName, row.itemId) }}</td>
            <td class="number">{{ amount(row.orderedQuantity) }}</td><td class="number">{{ amount(row.postedDelivered) }}</td>
            <td class="number">{{ amount(row.postedReturned) }}</td><td class="number">{{ amount(row.pendingDelivery) }}</td><td class="number">{{ amount(row.postedInvoiced) }}</td>
            <td class="number" [class.open]="isOpen(row.openQuantity)">{{ amount(row.openQuantity) }}</td>
            <td translate="no">{{ row.currency }}</td><td class="number">{{ optional(row.originalGross) }}</td>
          </tr>
        }</tbody>
      </nz-table>
      @if (report(); as r) {
        <nav class="pager" [attr.aria-label]="'${K}.pager' | translate">
          <button nz-button type="button" [disabled]="loading() || r.page <= 1" (click)="previous()" data-testid="bi-sot-prev">{{ '${K}.previous' | translate }}</button>
          <span data-testid="bi-sot-page">{{ '${K}.pageOf' | translate: { page: r.page, pages: pages() } }}</span>
          <button nz-button type="button" [disabled]="loading() || !r.nextToken" (click)="next()" data-testid="bi-sot-next">{{ '${K}.next' | translate }}</button>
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
    .number { font-variant-numeric: tabular-nums; text-align: end; }
    td.open { font-weight: 600; }
    .nowrap { white-space: nowrap; }
    tr.cancelled td { color: var(--erp-color-text-secondary); }
    .rerun { justify-self: start; }
  `,
})
export class SalesOrderTrackingPage {
  private readonly api = inject(SalesOrderTrackingService);
  private readonly customers = inject(CustomerService);
  private readonly items = inject(ItemService);
  private readonly dialogs = inject(ErpDialogService);
  private readonly company = inject(CompanyContextService);
  private readonly language = inject(LanguageService);
  private readonly translate = inject(TranslateService);
  private readonly permissions = inject(PermissionService);
  protected readonly displayTime = displayTime;
  readonly customer = signal<Picked | null>(null);
  readonly item = signal<Picked | null>(null);
  readonly report = signal<SalesOrderTrackingResult | null>(null);
  readonly loading = signal(false);
  readonly exporting = signal(false);
  readonly notice = signal<number | null>(null);
  readonly inputKey = signal<string | null>(null);
  readonly failure = signal<Failure | null>(null);
  readonly rows = computed(() => this.report()?.items ?? []);
  readonly pages = computed(() => Math.max(1, Math.ceil((this.report()?.totalCount ?? 0) / SALES_ORDER_TRACKING_PAGE_SIZE)));
  from = '';
  through = '';
  openOnly = false;
  /** Criteria of the shown set; the template reads it for the open-only empty message. */
  applied: SalesOrderTrackingCriteria | null = null;
  /** Page 1 of the captured set: it has no token, so it is kept rather than recaptured. */
  firstPage: SalesOrderTrackingResult | null = null;
  /** Continuation token of each page > 1, so earlier pages reread the same saved set. */
  private pageTokens = new Map<number, string>();
  private request?: Subscription;
  private exportRequest?: Subscription;
  private generation = 0;

  canExport(): boolean { return this.permissions.has('BI.SALES_REPORT.EXPORT'); }

  constructor() {
    // A company or grant change invalidates the saved set binding; never keep showing it.
    effect(() => {
      this.company.current();
      for (const code of SALES_ORDER_TRACKING_VIEW_PERMISSIONS) this.permissions.has(code);
      this.permissions.has('BI.SALES_REPORT.EXPORT');
      untracked(() => { this.customer.set(null); this.item.set(null); this.clear(); });
    });
  }

  /** Criteria changed: the shown report no longer matches them. */
  clear(): void {
    this.generation++; this.request?.unsubscribe(); this.exportRequest?.unsubscribe(); this.loading.set(false);
    this.report.set(null); this.applied = null; this.firstPage = null; this.pageTokens.clear();
    this.failure.set(null); this.inputKey.set(null); this.exporting.set(false); this.notice.set(null);
  }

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

  /** Captures a new committed SD tracking set for the entered criteria. */
  load(): void {
    const days = statementRangeDays(this.from, this.through);
    if (!Number.isFinite(days) || days < 1 || days > 366) { this.clear(); this.inputKey.set(`${K}.invalidDates`); return; }
    this.clear();
    this.applied = { from: this.from, through: this.through, customerId: this.customer()?.id ?? null,
      itemId: this.item()?.id ?? null, openOnly: this.openOnly };
    this.fetch({ kind: 'fresh' });
  }

  /** After 409 or a rejected token the old set is unusable; capture again with the same criteria. */
  rerun(): void {
    if (!this.applied) return;
    this.firstPage = null; this.pageTokens.clear(); this.failure.set(null); this.report.set(null);
    this.fetch({ kind: 'fresh' });
  }

  next(): void {
    const shown = this.report();
    if (!shown?.nextToken || !this.applied) return;
    this.pageTokens.set(shown.page + 1, shown.nextToken);
    this.fetch({ kind: 'next', token: shown.nextToken, page: shown.page + 1 });
  }

  previous(): void {
    const shown = this.report();
    if (!shown || shown.page <= 1 || !this.applied) return;
    const page = shown.page - 1;
    if (page === 1) {
      // Page 1 cannot be reread without a new capture; show the kept page of the same set.
      if (!this.firstPage) return;
      this.generation++; this.request?.unsubscribe(); this.loading.set(false); this.failure.set(null);
      this.report.set(this.firstPage);
      return;
    }
    const token = this.pageTokens.get(page);
    if (token) this.fetch({ kind: 'next', token, page });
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
        saveBlob(outcome.blob, `sales-order-tracking-${criteria.from.replaceAll('-', '')}-${criteria.through.replaceAll('-', '')}.csv`);
        this.notice.set(outcome.count);
      }),
      error: (error: unknown) => { if (generation !== this.generation) return;
        this.exporting.set(false); this.fail(error); },
    });
  }

  amount(value: string): string { return formatDecimalText(value, this.language.current()); }

  /** A line saved without a gross amount shows a dash rather than a fabricated zero. */
  optional(value: string | null): string { return value === null ? '—' : this.amount(value); }

  isOpen(value: string): boolean { return /[1-9]/.test(value) && !value.trim().startsWith('-'); }

  /** Saved MD code · name; a deleted reference (null) still shows its immutable ID. */
  party(code: string | null, name: string | null, id: number): string {
    return code || name ? [code, name].filter(Boolean).join(' · ') : `#${id}`;
  }

  /** Known SD statuses are translated; an unknown value is shown as sent rather than hidden. */
  label(value: string): string {
    const key = STATUSES[value];
    return key ? this.translate.instant(key) as string : value;
  }

  message(failure: Failure): string {
    const text = this.translate.instant(failure.key) as string;
    return failure.trace ? `${text} (${this.translate.instant(`${K}.trace`)}: ${failure.trace})` : text;
  }

  private columns<T extends { code: string; name: string }>() {
    return [{ key: 'code', labelKey: `${K}.code`, value: (row: T) => row.code },
      { key: 'name', labelKey: `${K}.name`, value: (row: T) => row.name }];
  }

  private fetch(cursor: SalesOrderTrackingCursor): void {
    const criteria = this.applied!;
    const generation = ++this.generation;
    this.request?.unsubscribe();
    this.loading.set(true); this.failure.set(null);
    this.request = this.api.read(criteria, cursor).subscribe({
      next: result => { if (generation !== this.generation) return;
        if (cursor.kind === 'fresh') this.firstPage = result;
        this.report.set(result); this.loading.set(false); },
      error: (error: unknown) => { if (generation !== this.generation) return;
        this.loading.set(false); this.fail(error); },
    });
  }

  private fail(error: unknown): void {
    const trace = apiErrorTraceId(error);
    if (!(error instanceof HttpErrorResponse)) { this.failure.set({ key: apiErrorKey(error, []), trace, rerun: false }); return; }
    const code = (error.error as { errorCode?: unknown } | null)?.errorCode;
    // An expired set or a rejected token must not leave an older page looking current.
    if (error.status === 409 || error.status === 400) { this.report.set(null); this.firstPage = null; this.pageTokens.clear(); }
    switch (error.status) {
      case 409: this.failure.set({ key: `${K}.expired`, trace, rerun: true }); return;
      case 400: this.failure.set({ key: `${K}.stale`, trace, rerun: true }); return;
      case 403: this.failure.set({ key: PERMISSION_DENIED_ERROR_KEY, trace, rerun: false }); return;
      case 422: this.failure.set({ key: code === 'BI.REPORT.EXPORT_TOO_LARGE' ? 'layout.salesReport.tooLarge'
        : code === 'BI.REPORT.SOURCE_INCONSISTENT' ? 'layout.salesReport.inconsistent'
          : 'layout.salesReport.incomplete', trace, rerun: code === 'BI.REPORT.SOURCE_INCONSISTENT' }); return;
      default: this.failure.set({ key: apiErrorKey(error, []), trace, rerun: false });
    }
  }
}
