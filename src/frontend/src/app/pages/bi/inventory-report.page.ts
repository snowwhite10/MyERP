import { HttpErrorResponse } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, computed, effect, inject, signal, untracked } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { NzAlertModule } from 'ng-zorro-antd/alert';
import { NzButtonModule } from 'ng-zorro-antd/button';
import { NzTableModule } from 'ng-zorro-antd/table';
import { forkJoin, Subscription } from 'rxjs';
import { PermissionService } from '../../core/auth/permission.service';
import { CompanyContextService } from '../../core/company/company-context.service';
import { apiErrorKey, apiErrorTraceId, PERMISSION_DENIED_ERROR_KEY } from '../../core/http/api-error';
import { LanguageService } from '../../core/i18n/language.service';
import { displayTime } from '../../shared/date';
import { formatDecimalText } from '../../shared/decimal-text';
import { ErpDialogService } from '../../shared/dialogs/dialog.service';
import { SelectDialogQuery } from '../../shared/dialogs/select-dialog';
import { saveBlob } from '../../shared/export/csv-export';
import { fetchAllPages, OPTION_PAGE_SIZE } from '../../shared/list-page/fetch-all-pages';
import { InventoryOption, InventorySelectionOptionsService } from '../../modules/inv/selection-options.service';
import { statementRangeDays } from './statement-page.base';
import {
  checkInventoryExport, INVENTORY_REPORT_PAGE_SIZE, INVENTORY_REPORT_VIEWS, InventoryBalanceRow, InventoryDetailRow,
  inventoryExportFileName, InventoryReportCriteria, InventoryReportCursor, InventoryReportResult, InventoryReportRow,
  InventoryReportService, InventoryReportView, InventorySummaryRow,
} from './inventory-report.service';

type Picked = { id: number; code: string; name: string };
type Failure = { key: string; trace: string | null; rerun: boolean };

const K = 'layout.inventoryReport';
export const INVENTORY_REPORT_VIEW_PERMISSIONS = ['BI.INVENTORY_REPORT.VIEW', 'INV.REPORT.VIEW'] as const;
export const INVENTORY_REPORT_EXPORT_PERMISSION = 'BI.INVENTORY_REPORT.EXPORT';
/** INV ledger source types (same set as the server CSV wording, ADR-269). */
const SOURCE_TYPES: Readonly<Record<string, string>> = {
  PURCHASE_INBOUND: 'purchaseInbound', PURCHASE_RETURN: 'purchaseReturn', SALES_OUTBOUND: 'salesOutbound',
  SALES_RETURN: 'salesReturn', OPENING_STOCK: 'openingStock', OTHER_RECEIPT: 'otherReceipt', OTHER_ISSUE: 'otherIssue',
  TRANSFER: 'transfer', STOCKTAKE: 'stocktake', ASSEMBLY: 'assembly', DISASSEMBLY: 'disassembly',
};
const DIRECTIONS: Readonly<Record<string, string>> = { In: `${K}.directions.in`, Out: `${K}.directions.out` };

/**
 * BI Inventory Report (interfaces 4.4.1.7.14–7.16, REQ_F4117.4.1–3, WU-BI-002c7c). The first read captures one INV
 * saved set; the other views reopen it with `sourceSetToken`, later pages follow the view's `nextToken`, and the export
 * sends the viewed `sourceSetToken` with the same filters so the file equals what was viewed (ADR-269). INV rows carry
 * only IDs, so names come from the INV selection options (active MD records); anything else shows `#id`. Quantities
 * are base units of each item and are never added across items. Read-only.
 */
@Component({
  selector: 'erp-inventory-report',
  imports: [FormsModule, TranslatePipe, NzAlertModule, NzButtonModule, NzTableModule],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <section class="report" data-testid="bi-inventory-report">
      <h1>{{ '${K}.title' | translate }}</h1>
      <p class="muted">{{ '${K}.readOnly' | translate }}</p>
      <div class="filters">
        <label>{{ '${K}.from' | translate }} *<input type="date" name="from" autocomplete="off" [(ngModel)]="from" (ngModelChange)="clear()" data-testid="bi-inv-from" /></label>
        <label>{{ '${K}.through' | translate }} *<input type="date" name="through" autocomplete="off" [(ngModel)]="through" (ngModelChange)="clear()" data-testid="bi-inv-through" /></label>
        @for (f of pickers; track f.kind) {
          <div class="field"><span [id]="'bi-inv-' + f.kind + '-label'">{{ f.label | translate }}</span>
            <div class="picker" role="group" [attr.aria-labelledby]="'bi-inv-' + f.kind + '-label'">
              <span [attr.translate]="picked(f.kind) ? 'no' : null" [attr.data-testid]="'bi-inv-' + f.kind">{{ picked(f.kind) ? picked(f.kind)!.code + ' · ' + picked(f.kind)!.name : (f.all | translate) }}</span>
              <button nz-button type="button" [disabled]="f.kind === 'location' && !warehouse()" (click)="pick(f.kind)" [attr.aria-describedby]="f.kind === 'location' && !warehouse() ? 'bi-inv-location-hint' : null" [attr.data-testid]="'bi-inv-' + f.kind + '-pick'">{{ '${K}.choose' | translate }}</button>
              @if (picked(f.kind)) { <button nz-button nzType="link" type="button" (click)="unpick(f.kind)" [attr.data-testid]="'bi-inv-' + f.kind + '-clear'">{{ '${K}.clearPick' | translate }}</button> }
              @if (f.kind === 'location' && !warehouse()) { <span id="bi-inv-location-hint" class="muted" data-testid="bi-inv-location-hint">{{ '${K}.chooseWarehouseFirst' | translate }}</span> }
            </div>
          </div>
        }
        <button nz-button nzType="primary" type="button" [disabled]="loading()" (click)="load()" data-testid="bi-inv-load">{{ (loading() ? '${K}.loading' : '${K}.load') | translate }}</button>
        @if (canExport()) {
          <button nz-button type="button" [disabled]="!report() || report()!.totalCount === 0 || exporting() || loading()" (click)="exportCsv()" data-testid="bi-inv-export">{{ (exporting() ? '${K}.exporting' : '${K}.export') | translate }}</button>
        } @else {
          <button nz-button type="button" disabled aria-describedby="bi-inv-export-reason" data-testid="bi-inv-export">{{ '${K}.export' | translate }}</button>
          <span id="bi-inv-export-reason" class="muted" data-testid="bi-inv-export-reason">{{ '${K}.exportDenied' | translate }}</span>
        }
      </div>
      <div class="views" role="group" [attr.aria-label]="'${K}.view' | translate">
        @for (v of views; track v) {
          <button nz-button type="button" [nzType]="view() === v ? 'primary' : 'default'" [attr.aria-pressed]="view() === v"
            [disabled]="loading() || exporting()" (click)="switchView(v)" [attr.data-testid]="'bi-inv-view-' + v">{{ viewKeys[v] | translate }}</button>
        }
      </div>
      @if (inputKey()) { <p class="field-error" role="alert" data-testid="bi-inv-input-error">{{ inputKey()! | translate }}</p> }
      @if (failure(); as f) {
        <nz-alert nzType="error" nzShowIcon aria-live="polite" [nzMessage]="message(f)" data-testid="bi-inv-error" />
        @if (f.rerun) { <button nz-button type="button" (click)="rerun()" [disabled]="loading()" class="rerun" data-testid="bi-inv-rerun">{{ '${K}.rerun' | translate }}</button> }
      }
      @if (notice(); as n) { <nz-alert nzType="success" nzShowIcon aria-live="polite" [nzMessage]="'${K}.exported' | translate: n" data-testid="bi-inv-notice" /> }
      @if (report(); as r) {
        <dl class="summary" data-testid="bi-inv-summary">
          <div><dt>{{ '${K}.period' | translate }}</dt><dd data-testid="bi-inv-period">{{ r.from }} – {{ r.through }}</dd></div>
          <div><dt>{{ '${K}.queriedAt' | translate }}</dt><dd data-testid="bi-inv-queried">{{ displayTime(r.queriedAt, true) }}</dd></div>
          <div><dt>{{ '${K}.sources' | translate }}</dt><dd data-testid="bi-inv-sources">{{ '${K}.sourceCounts' | translate: { opening: r.totals.openingRowCount, movements: r.totals.movementCount, inbound: r.totals.inboundCount, outbound: r.totals.outboundCount } }}</dd></div>
          <div><dt>{{ '${K}.balanceKeys' | translate }}</dt><dd data-testid="bi-inv-keys">{{ '${K}.keyCounts' | translate: { keys: r.totals.balanceRowCount, negative: r.totals.negativeClosingCount } }}</dd></div>
          <div><dt>{{ rowCountKey() | translate }}</dt><dd data-testid="bi-inv-total">{{ r.totalCount }}</dd></div>
          <div class="wide"><dt>{{ '${K}.quantityNote' | translate }}</dt><dd>{{ '${K}.quantityNoteText' | translate }}</dd></div>
        </dl>
        @if (namesUnavailable()) { <p class="muted" role="status" data-testid="bi-inv-names-unavailable">{{ '${K}.namesUnavailable' | translate }}</p> }
        @if (r.totalCount === 0) { <p role="status" data-testid="bi-inv-empty">{{ emptyKey() | translate }}</p> }
      }
      <nz-table #table [nzData]="rows()" [nzLoading]="loading()" [nzFrontPagination]="false" [nzShowPagination]="false"
        [nzNoResult]="(report() ? emptyKey() : failure() ? '${K}.unavailable' : '${K}.prompt') | translate"
        nzSize="small" [nzScroll]="{ x: view() === 'inventory-flow-detail' ? '1400px' : '1100px' }" data-testid="bi-inv-table">
        @switch (view()) {
          @case ('inventory-balance') {
            <thead><tr>
              <th>{{ '${K}.item' | translate }}</th><th>{{ '${K}.warehouse' | translate }}</th><th>{{ '${K}.location' | translate }}</th>
              <th class="number">{{ '${K}.opening' | translate }}</th><th class="number">{{ '${K}.inbound' | translate }}</th>
              <th class="number">{{ '${K}.outbound' | translate }}</th><th class="number">{{ '${K}.closing' | translate }}</th>
            </tr></thead>
            <tbody>@for (row of balanceRows(); track key(row)) {
              <tr [class.negative]="row.negativeClosing" [attr.data-testid]="'bi-inv-row-' + key(row)">
                <td translate="no">{{ itemName(row.itemId) }}</td><td translate="no">{{ warehouseName(row.warehouseId) }}</td><td translate="no">{{ locationName(row.locationId) }}</td>
                <td class="number">{{ qty(row.openingQuantity) }}</td><td class="number">{{ qty(row.inboundQuantity) }}</td>
                <td class="number">{{ qty(row.outboundQuantity) }}</td>
                <td class="number">{{ qty(row.closingQuantity) }} @if (row.negativeClosing) { <strong class="flag">{{ '${K}.negative' | translate }}</strong> }</td>
              </tr>
            }</tbody>
          }
          @case ('inventory-flow-detail') {
            <thead><tr>
              <th>{{ '${K}.businessDate' | translate }}</th><th>{{ '${K}.postedAt' | translate }}</th><th>{{ '${K}.sourceType' | translate }}</th>
              <th>{{ '${K}.document' | translate }}</th><th>{{ '${K}.direction' | translate }}</th>
              <th>{{ '${K}.item' | translate }}</th><th>{{ '${K}.warehouse' | translate }}</th><th>{{ '${K}.location' | translate }}</th>
              <th class="number">{{ '${K}.quantity' | translate }}</th>
            </tr></thead>
            <tbody>@for (row of detailRows(); track row.movementId) {
              <tr [attr.data-testid]="'bi-inv-row-' + row.movementId">
                <td>{{ row.businessDate }}</td><td>{{ displayTime(row.postedAt) }}</td><td>{{ sourceLabel(row.sourceType) }}</td>
                <td translate="no">#{{ row.sourceId }} / {{ row.sourceLineNo }}</td><td>{{ directionLabel(row.direction) }}</td>
                <td translate="no">{{ itemName(row.itemId) }}</td><td translate="no">{{ warehouseName(row.warehouseId) }}</td><td translate="no">{{ locationName(row.locationId) }}</td>
                <td class="number">{{ qty(row.quantity) }}</td>
              </tr>
            }</tbody>
          }
          @case ('inventory-flow-summary') {
            <thead><tr>
              <th>{{ '${K}.item' | translate }}</th><th>{{ '${K}.warehouse' | translate }}</th><th>{{ '${K}.location' | translate }}</th>
              <th>{{ '${K}.direction' | translate }}</th><th class="number">{{ '${K}.movementCount' | translate }}</th>
              <th class="number">{{ '${K}.quantity' | translate }}</th>
            </tr></thead>
            <tbody>@for (row of summaryRows(); track key(row) + '-' + row.direction) {
              <tr [attr.data-testid]="'bi-inv-row-' + key(row) + '-' + row.direction">
                <td translate="no">{{ itemName(row.itemId) }}</td><td translate="no">{{ warehouseName(row.warehouseId) }}</td><td translate="no">{{ locationName(row.locationId) }}</td>
                <td>{{ directionLabel(row.direction) }}</td><td class="number">{{ row.movementCount }}</td>
                <td class="number">{{ qty(row.quantity) }}</td>
              </tr>
            }</tbody>
          }
        }
      </nz-table>
      @if (report(); as r) {
        <nav class="pager" [attr.aria-label]="'${K}.pager' | translate">
          <button nz-button type="button" [disabled]="loading() || r.page <= 1" (click)="previous()" data-testid="bi-inv-prev">{{ '${K}.previous' | translate }}</button>
          <span data-testid="bi-inv-page">{{ '${K}.pageOf' | translate: { page: r.page, pages: pages() } }}</span>
          <button nz-button type="button" [disabled]="loading() || !r.nextToken" (click)="next()" data-testid="bi-inv-next">{{ '${K}.next' | translate }}</button>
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
    .field-error, .negative { color: var(--erp-color-error-text); }
    .summary { display: grid; grid-template-columns: repeat(auto-fit, minmax(min(100%, 200px), 1fr)); gap: 8px 16px; margin: 0; }
    .summary div { display: grid; gap: 2px; align-content: start; }
    .summary .wide { grid-column: 1 / -1; }
    dt { color: var(--erp-color-text-secondary); }
    dd { margin: 0; overflow-wrap: anywhere; }
    .number { font-variant-numeric: tabular-nums; text-align: end; }
    .flag { white-space: nowrap; margin-inline-start: 4px; }
    .rerun { justify-self: start; }
  `,
})
export class InventoryReportPage {
  private readonly api = inject(InventoryReportService);
  private readonly options = inject(InventorySelectionOptionsService);
  private readonly dialogs = inject(ErpDialogService);
  private readonly company = inject(CompanyContextService);
  private readonly language = inject(LanguageService);
  private readonly translate = inject(TranslateService);
  private readonly permissions = inject(PermissionService);
  protected readonly displayTime = displayTime;
  readonly views = INVENTORY_REPORT_VIEWS;
  readonly viewKeys: Readonly<Record<InventoryReportView, string>> = { 'inventory-balance': `${K}.views.balance`,
    'inventory-flow-detail': `${K}.views.detail`, 'inventory-flow-summary': `${K}.views.summary` };
  readonly pickers = [
    { kind: 'item', label: `${K}.item`, all: `${K}.allItems` },
    { kind: 'warehouse', label: `${K}.warehouse`, all: `${K}.allWarehouses` },
    { kind: 'location', label: `${K}.location`, all: `${K}.allLocations` },
  ] as const;
  readonly view = signal<InventoryReportView>('inventory-balance');
  readonly item = signal<Picked | null>(null);
  readonly warehouse = signal<Picked | null>(null);
  readonly location = signal<Picked | null>(null);
  readonly report = signal<InventoryReportResult | null>(null);
  readonly loading = signal(false);
  readonly exporting = signal(false);
  readonly inputKey = signal<string | null>(null);
  readonly failure = signal<Failure | null>(null);
  readonly notice = signal<{ count: number } | null>(null);
  readonly namesUnavailable = signal(false);
  readonly rows = computed(() => this.report()?.items ?? []);
  readonly balanceRows = computed(() => this.rows() as InventoryBalanceRow[]);
  readonly detailRows = computed(() => this.rows() as InventoryDetailRow[]);
  readonly summaryRows = computed(() => this.rows() as InventorySummaryRow[]);
  readonly pages = computed(() => Math.max(1, Math.ceil((this.report()?.totalCount ?? 0) / INVENTORY_REPORT_PAGE_SIZE)));
  readonly rowCountKey = computed(() => ({ 'inventory-balance': `${K}.balanceRows`, 'inventory-flow-detail': `${K}.detailRows`,
    'inventory-flow-summary': `${K}.groupRows` })[this.view()]);
  readonly emptyKey = computed(() => this.view() === 'inventory-balance' ? `${K}.emptyBalance` : `${K}.emptyMovements`);
  /** Active MD names for the current company; inactive or deleted references are absent and show `#id`. */
  private readonly names = signal({ items: new Map<number, Picked>(), warehouses: new Map<number, Picked>(),
    locations: new Map<number, Picked>() });
  from = '';
  through = '';
  private applied: InventoryReportCriteria | null = null;
  /** The saved INV set shared by all three views (page 1 of any view). */
  private sourceSetToken: string | null = null;
  /** Continuation token of each page > 1 of the current view, so earlier pages reread the same set. */
  private pageTokens = new Map<number, string>();
  private request?: Subscription;
  private generation = 0;
  private nameGeneration = 0;
  private namesRequested = false;
  private readonly locationWarehouses = new Set<number>();

  constructor() {
    // A company or grant change invalidates the saved set binding and the name cache; never keep showing them.
    effect(() => {
      this.company.current();
      for (const code of INVENTORY_REPORT_VIEW_PERMISSIONS) this.permissions.has(code);
      untracked(() => {
        this.item.set(null); this.warehouse.set(null); this.location.set(null); this.clear();
        this.nameGeneration++; this.namesRequested = false; this.locationWarehouses.clear(); this.namesUnavailable.set(false);
        this.names.set({ items: new Map(), warehouses: new Map(), locations: new Map() });
      });
    });
  }

  canExport(): boolean { return this.permissions.has(INVENTORY_REPORT_EXPORT_PERMISSION); }

  /** Criteria changed: the shown report no longer matches them. */
  clear(): void {
    this.generation++; this.request?.unsubscribe(); this.loading.set(false); this.exporting.set(false);
    this.report.set(null); this.applied = null; this.sourceSetToken = null; this.pageTokens.clear();
    this.failure.set(null); this.notice.set(null); this.inputKey.set(null);
  }

  picked(kind: 'item' | 'warehouse' | 'location'): Picked | null {
    return kind === 'item' ? this.item() : kind === 'warehouse' ? this.warehouse() : this.location();
  }

  /** Item and warehouse are independent; a location belongs to the chosen warehouse. */
  pick(kind: 'item' | 'warehouse' | 'location'): void {
    const warehouseId = this.warehouse()?.id;
    if (kind === 'location' && !warehouseId) return;
    // INV.REPORT.VIEW may read INV's active selection options; titles use this page's (always loaded) layout keys.
    const load = kind === 'item' ? (q: SelectDialogQuery) => this.options.items(q)
      : kind === 'warehouse' ? (q: SelectDialogQuery) => this.options.warehouses(q)
        : (q: SelectDialogQuery) => this.options.locations(warehouseId!, q);
    this.dialogs.select<InventoryOption>({ titleKey: `${K}.chooseTitle.${kind}`,
      columns: [{ key: 'code', labelKey: `${K}.code`, value: row => row.code }, { key: 'name', labelKey: `${K}.name`, value: row => row.name }],
      load, rowKey: row => row.id, errorCodes: ['COMMON.PERMISSION.DENIED'] }).subscribe(rows => {
      const row = rows?.[0];
      if (!row) return;
      const picked = { id: row.id, code: row.code, name: row.name };
      if (kind === 'item') this.item.set(picked);
      if (kind === 'warehouse') { if (picked.id !== warehouseId) this.location.set(null); this.warehouse.set(picked); }
      if (kind === 'location') this.location.set(picked);
      this.clear();
    });
  }

  unpick(kind: 'item' | 'warehouse' | 'location'): void {
    if (kind === 'item') this.item.set(null);
    if (kind === 'warehouse') { this.warehouse.set(null); this.location.set(null); }
    if (kind === 'location') this.location.set(null);
    this.clear();
  }

  /** Captures a new committed INV set for the entered criteria, shown in the current view. */
  load(): void {
    const days = statementRangeDays(this.from, this.through);
    if (!Number.isFinite(days) || days < 1 || days > 366) { this.clear(); this.inputKey.set(`${K}.invalidDates`); return; }
    this.clear();
    this.applied = { from: this.from, through: this.through, itemId: this.item()?.id ?? null,
      warehouseId: this.warehouse()?.id ?? null, locationId: this.location()?.id ?? null };
    this.fetch({ kind: 'fresh' });
  }

  /** After 409 or a rejected token the old set is unusable; capture again with the same criteria. */
  rerun(): void {
    if (!this.applied) return;
    this.sourceSetToken = null; this.pageTokens.clear();
    this.failure.set(null); this.notice.set(null); this.report.set(null);
    this.fetch({ kind: 'fresh' });
  }

  /** Another view of the same saved set; before any read only the selection changes. */
  switchView(view: InventoryReportView): void {
    if (view === this.view()) return;
    this.view.set(view); this.pageTokens.clear(); this.notice.set(null);
    if (!this.applied) return;
    this.report.set(null);
    this.fetch(this.sourceSetToken ? { kind: 'set', token: this.sourceSetToken } : { kind: 'fresh' });
  }

  next(): void {
    const shown = this.report();
    if (!shown?.nextToken || !this.applied) return;
    this.pageTokens.set(shown.page + 1, shown.nextToken);
    this.fetch({ kind: 'next', token: shown.nextToken, page: shown.page + 1 });
  }

  previous(): void {
    const shown = this.report();
    if (!shown || shown.page <= 1 || !this.applied || !this.sourceSetToken) return;
    const page = shown.page - 1;
    const token = this.pageTokens.get(page);
    this.fetch(page === 1 || !token ? { kind: 'set', token: this.sourceSetToken } : { kind: 'next', token, page });
  }

  exportCsv(): void {
    const shown = this.report();
    if (!shown || shown.totalCount === 0 || !this.applied || !this.sourceSetToken || !this.canExport()) return;
    const generation = this.generation;
    const fileName = inventoryExportFileName(this.view(), this.applied);
    this.exporting.set(true); this.failure.set(null); this.notice.set(null);
    this.api.export(this.view(), this.applied, this.sourceSetToken).subscribe({
      next: response => void checkInventoryExport(response, fileName).then(outcome => {
        if (generation !== this.generation) return;
        this.exporting.set(false);
        if (outcome.kind === 'invalid') { this.failure.set({ key: `${K}.exportInvalid`, trace: null, rerun: false }); return; }
        saveBlob(outcome.blob, outcome.fileName);
        this.notice.set({ count: outcome.count });
      }),
      error: (error: unknown) => { if (generation !== this.generation) return;
        this.exporting.set(false); this.fail(error); },
    });
  }

  /** Base-unit quantity as exact decimal text, grouped per the UI language. */
  qty(value: string): string { return formatDecimalText(value, this.language.current()); }

  key(row: { itemId: number; warehouseId: number; locationId: number | null }): string {
    return `${row.itemId}-${row.warehouseId}-${row.locationId ?? 0}`;
  }

  itemName(id: number): string { return this.named(this.names().items.get(id), id); }
  warehouseName(id: number): string { return this.named(this.names().warehouses.get(id), id); }
  /** No location means the warehouse itself (no bin). */
  locationName(id: number | null): string { return id === null ? '—' : this.named(this.names().locations.get(id), id); }

  /** Known INV source types and directions are translated; an unknown value is shown as sent rather than hidden. */
  sourceLabel(value: string): string {
    const key = SOURCE_TYPES[value];
    return key ? this.translate.instant(`${K}.sourceTypes.${key}`) as string : value;
  }

  directionLabel(value: string): string {
    const key = DIRECTIONS[value];
    return key ? this.translate.instant(key) as string : value;
  }

  message(failure: Failure): string {
    const text = this.translate.instant(failure.key) as string;
    return failure.trace ? `${text} (${this.translate.instant(`${K}.trace`)}: ${failure.trace})` : text;
  }

  private named(found: Picked | undefined, id: number): string { return found ? `${found.code} · ${found.name}` : `#${id}`; }

  private fetch(cursor: InventoryReportCursor): void {
    const criteria = this.applied!;
    const generation = ++this.generation;
    this.request?.unsubscribe();
    this.loading.set(true); this.failure.set(null);
    this.request = this.api.read(this.view(), criteria, cursor).subscribe({
      next: result => { if (generation !== this.generation) return;
        if (result.sourceSetToken) this.sourceSetToken = result.sourceSetToken;
        this.report.set(result); this.loading.set(false); this.loadNames(result.items); },
      error: (error: unknown) => { if (generation !== this.generation) return;
        this.loading.set(false); this.fail(error); },
    });
  }

  /**
   * Item and warehouse names load once per company; locations load per warehouse that appears with a location. A name
   * failure never hides the report: the IDs stay visible and a note explains it.
   */
  private loadNames(rows: InventoryReportRow[]): void {
    const generation = this.nameGeneration;
    const ok = () => generation === this.nameGeneration;
    if (!this.namesRequested) {
      this.namesRequested = true;
      forkJoin({ items: this.all(page => this.options.items(page)), warehouses: this.all(page => this.options.warehouses(page)) })
        .subscribe({
          next: loaded => { if (ok()) this.names.update(n => ({ ...n, items: this.byId(loaded.items), warehouses: this.byId(loaded.warehouses) })); },
          error: () => { if (ok()) this.namesUnavailable.set(true); },
        });
    }
    const pending = new Set(rows.filter(r => r.locationId !== null && !this.locationWarehouses.has(r.warehouseId)).map(r => r.warehouseId));
    for (const warehouseId of pending) {
      this.locationWarehouses.add(warehouseId);
      this.all(page => this.options.locations(warehouseId, page)).subscribe({
        next: loaded => { if (ok()) this.names.update(n => ({ ...n, locations: new Map([...n.locations, ...this.byId(loaded)]) })); },
        error: () => { if (ok()) this.namesUnavailable.set(true); },
      });
    }
  }

  private all(load: (query: SelectDialogQuery) => ReturnType<InventorySelectionOptionsService['items']>) {
    return fetchAllPages(page => load({ page, pageSize: OPTION_PAGE_SIZE, keyword: '' }));
  }

  private byId(rows: InventoryOption[]): Map<number, Picked> {
    return new Map(rows.map(r => [r.id, { id: r.id, code: r.code, name: r.name }]));
  }

  private fail(error: unknown): void {
    const trace = apiErrorTraceId(error);
    if (!(error instanceof HttpErrorResponse)) { this.failure.set({ key: apiErrorKey(error, []), trace, rerun: false }); return; }
    const code = (error.error as { errorCode?: unknown } | null)?.errorCode;
    // An expired set or a rejected token must not leave an older page looking current.
    if (error.status === 409 || error.status === 400) { this.report.set(null); this.sourceSetToken = null; this.pageTokens.clear(); }
    switch (error.status) {
      case 409: this.failure.set({ key: `${K}.expired`, trace, rerun: true }); return;
      case 400: this.failure.set({ key: `${K}.stale`, trace, rerun: true }); return;
      case 403: this.failure.set({ key: PERMISSION_DENIED_ERROR_KEY, trace, rerun: false }); return;
      case 422: this.failure.set({ key: code === 'BI.REPORT.EXPORT_TOO_LARGE' ? `${K}.tooLarge`
        : code === 'BI.REPORT.SOURCE_INCONSISTENT' ? `${K}.inconsistent`
          : code === 'INV.REPORT.SOURCE_LIMIT' ? `${K}.sourceLimit` : `${K}.incomplete`, trace,
      rerun: code === 'BI.REPORT.SOURCE_INCONSISTENT' }); return;
      default: this.failure.set({ key: apiErrorKey(error, []), trace, rerun: false });
    }
  }
}
