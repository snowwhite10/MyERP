import { ChangeDetectionStrategy, Component, computed, DestroyRef, effect, inject, signal, untracked } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, Router } from '@angular/router';
import { RouterLink } from '@angular/router';
import { TranslatePipe } from '@ngx-translate/core';
import { Subscription, TimeoutError } from 'rxjs';
import { NzAlertModule } from 'ng-zorro-antd/alert';
import { NzButtonModule } from 'ng-zorro-antd/button';
import { NzTableModule, NzTableQueryParams } from 'ng-zorro-antd/table';
import { NzTagModule } from 'ng-zorro-antd/tag';
import { CompanyContextService } from '../../core/company/company-context.service';
import { apiErrorKey, apiErrorTraceId } from '../../core/http/api-error';
import { ApiErrorDisplay } from '../../shared/api-error-display';
import { nextTableState, PAGE_SIZE_OPTIONS, sortOrderOf } from '../../shared/list-page/table-query';
import { SalesOrderDetail, SalesOrderQuery, SalesOrderService, SalesOrderStatus, SalesOrderSummary } from './order.service';
import { HasPermissionDirective } from '../../core/auth/has-permission.directive';
import { saveBlob } from '../../shared/export/csv-export';
import { formatDecimalText } from '../../shared/decimal-text';
import { pricingSourceOf } from './document-pricing';
import { checkOrderExport, OrderExportFailure, orderExportFailure } from './order-export';
import { PermissionService } from '../../core/auth/permission.service';
import { SalesDocumentActionResult, SalesDocumentActions } from './document-actions';
import { SalesOrderSubmitPanel } from './order-submit-panel';
import { SalesOrderSubmitResult } from './order.service';

const STATUSES: SalesOrderStatus[] = ['Draft', 'Pending', 'Rejected', 'Approved', 'Cancelled'];
const SORTS = ['documentNo', 'businessDate', 'customerId'];
function validDate(value: string): boolean {
  if (!/^\d{4}-\d{2}-\d{2}$/.test(value)) return false;
  const [year, month, day] = value.split('-').map(Number);
  return year >= 1 && month >= 1 && month <= 12 && day >= 1 &&
    day <= new Date(Date.UTC(year, month, 0)).getUTCDate();
}

@Component({
  selector: 'erp-sales-order-page',
  imports: [FormsModule, RouterLink, HasPermissionDirective, TranslatePipe, NzButtonModule, NzTableModule, NzTagModule, NzAlertModule, ApiErrorDisplay, SalesDocumentActions, SalesOrderSubmitPanel],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <section class="order-page">
      <header class="head"><h1>{{ 'sd.order.title' | translate }}</h1>
      <a nz-button nzType="primary" routerLink="/sal/orders/new" *erpHasPermission="'SAL.ORDER.CREATE'">{{ 'sd.orderCreate.title' | translate }}</a></header>
      <form class="filters" (ngSubmit)="search()">
        <label>{{ 'sd.order.keyword' | translate }} <input name="keyword" autocomplete="off" maxlength="100" [(ngModel)]="keyword" data-testid="sd-order-keyword" /></label>
        <label>{{ 'sd.order.from' | translate }} <input type="date" name="from" [(ngModel)]="from" /></label>
        <label>{{ 'sd.order.to' | translate }} <input type="date" name="to" [(ngModel)]="to" /></label>
        <label>{{ 'sd.order.status' | translate }} <select name="status" [(ngModel)]="status" data-testid="sd-order-status">
          <option value="">{{ 'sd.order.all' | translate }}</option>
          @for (value of statuses; track value) { <option [value]="value">{{ statusKey(value) | translate }}</option> }
        </select></label>
        <button nz-button nzType="primary" type="submit" data-testid="sd-order-search">{{ 'sd.order.search' | translate }}</button>
        <button nz-button type="button" (click)="reset()">{{ 'sd.order.reset' | translate }}</button>
      </form>
      <div class="export" *erpHasPermission="'SAL.ORDER.EXPORT'">
        <button nz-button type="button" [disabled]="!!exportBlockedKey()" [nzLoading]="exporting()" (click)="exportCsv()"
          aria-describedby="sd-order-export-hint" data-testid="sd-order-export">{{ (exporting() ? 'sd.order.exporting' : 'sd.order.export') | translate }}</button>
        <span id="sd-order-export-hint" class="hint" data-testid="sd-order-export-hint">{{ (exportBlockedKey() ?? 'sd.order.exportScope') | translate }}</span>
      </div>
      <div class="export-result" aria-live="polite" *erpHasPermission="'SAL.ORDER.EXPORT'">
        @if (exportNotice(); as notice) { <nz-alert [nzType]="notice.type" nzShowIcon
          [nzMessage]="notice.key | translate: { count: notice.count.toLocaleString() }" data-testid="sd-order-export-notice" /> }
        @if (exportFailure(); as failure) { <erp-api-error-display [messageKey]="failure.key" [traceId]="failure.traceId"
          [details]="failure.details" data-testid="sd-order-export-error" /> }
      </div>
      @if (validation()) { <p role="alert">{{ validation()! | translate }}</p> }
      @if (error()) { <erp-api-error-display [messageKey]="error()!" [traceId]="traceId()" data-testid="sd-order-error" />
        <button nz-button type="button" (click)="load()">{{ 'sd.order.retry' | translate }}</button> }
      <div class="scroll"><nz-table #table [nzData]="rows()" [nzLoading]="loading()" [nzFrontPagination]="false"
        [nzTotal]="total()" [nzPageIndex]="page()" [nzPageSize]="pageSize()" nzShowSizeChanger
        [nzPageSizeOptions]="pageSizeOptions" (nzQueryParams)="onQuery($event)"
        [nzNoResult]="(error() ? 'sd.order.loadFailed' : filtered() ? 'sd.order.noResults' : 'sd.order.empty') | translate"
        data-testid="sd-order-table">
        <thead><tr><th nzColumnKey="documentNo" [nzSortFn]="true" [nzSortOrder]="sortOrderOf(sort(), 'documentNo')">{{ 'sd.order.number' | translate }}</th>
          <th>{{ 'sd.order.customer' | translate }}</th>
          <th nzColumnKey="businessDate" [nzSortFn]="true" [nzSortOrder]="sortOrderOf(sort(), 'businessDate')">{{ 'sd.order.date' | translate }}</th>
          <th>{{ 'sd.order.status' | translate }}</th><th>{{ 'sd.order.amount' | translate }}</th><th>{{ 'sd.orderEdit.action' | translate }}</th></tr></thead>
        <tbody>@for (row of table.data; track row.id) { <tr [attr.data-testid]="'sd-order-row-' + row.id">
          <td><button nz-button nzType="link" type="button" (click)="openRow(row.id)" [attr.data-testid]="'sd-order-open-' + row.id">{{ row.documentNo }}</button></td>
          <td>{{ row.customerName }}</td><td>{{ row.businessDate }}</td>
          <td><nz-tag [attr.data-testid]="'sd-order-row-status-' + row.id">{{ statusKey(row.status) | translate }}</nz-tag></td>
          <td class="number">{{ amount(row.originalGross) }}</td>
          <td>@if (row.status === 'Draft' || row.status === 'Rejected') {
            <a nz-button nzType="link" [routerLink]="['/sal/orders', row.id, 'edit']" *erpHasPermission="'SAL.ORDER.EDIT'"
              [attr.data-testid]="'sd-order-edit-' + row.id">{{ 'sd.orderEdit.action' | translate }}</a>
          }</td>
        </tr> }</tbody>
      </nz-table></div>
      @if (submitNotice(); as notice) { <div class="notice" role="status" data-testid="sd-order-submit-notice">
        <nz-alert nzType="success" nzShowIcon [nzMessage]="notice.key | translate: notice.params" />
        @if (notice.override; as saved) { <p data-testid="sd-order-submit-override">{{ 'sd.order.submit.overrideSaved' | translate: saved }}</p> }
      </div> }
      @if (detailLoading()) { <p role="status">{{ 'sd.order.loadingDetail' | translate }}</p> }
      @if (detailError()) { <erp-api-error-display [messageKey]="detailError()!" [traceId]="detailTraceId()" data-testid="sd-order-detail-error" />
        <button nz-button type="button" (click)="retryDetail()" data-testid="sd-order-detail-retry">{{ 'sd.order.retry' | translate }}</button> }
      @if (detail(); as saved) { <section class="detail" data-testid="sd-order-detail">
        <header><h2>{{ saved.documentNo }}</h2><button nz-button type="button" (click)="close()">{{ 'sd.order.close' | translate }}</button></header>
        <p><strong>{{ 'sd.order.status' | translate }}{{ 'sd.order.labelSeparator' | translate }}</strong>&ngsp;<span data-testid="sd-order-detail-status">{{ statusKey(saved.status) | translate }}</span></p>
        @if (saved.status === 'Draft' && permissions.has('SAL.ORDER.SUBMIT')) { <erp-sales-order-submit-panel [order]="saved"
          (submitted)="onSubmitted($event)" (refreshRequested)="retryDetail()" /> }
        <erp-sales-document-actions kind="order" [document]="saved" (completed)="onAction($event)" (refreshRequested)="retryDetail()" />
        @if (saved.status === 'Rejected' && permissions.has('SAL.ORDER.SUBMIT')) { <p class="hint" role="status" data-testid="sd-order-rejected-hint">{{ 'sd.order.submit.rejectedHint' | translate }}</p> }
        <p>{{ 'sd.order.customer' | translate }}{{ 'sd.order.labelSeparator' | translate }} {{ saved.customerCode }} · {{ saved.customerName }}</p>
        <p>{{ 'sd.order.date' | translate }}{{ 'sd.order.labelSeparator' | translate }} {{ saved.businessDate }} · {{ 'sd.order.currency' | translate }}{{ 'sd.order.labelSeparator' | translate }} {{ saved.currencyCode }}</p>
        <p>{{ 'sd.order.amount' | translate }}{{ 'sd.order.labelSeparator' | translate }} {{ amount(saved.originalGross) }} · {{ 'sd.order.version' | translate }}{{ 'sd.order.labelSeparator' | translate }} {{ saved.version }}</p>
        @if (saved.sourceQuotationId) { <p>{{ 'sd.order.sourceQuotation' | translate }}{{ 'sd.order.labelSeparator' | translate }} {{ saved.sourceQuotationId }}</p> }
        @if (saved.remark) { <p>{{ 'sd.order.remark' | translate }}{{ 'sd.order.labelSeparator' | translate }} {{ saved.remark }}</p> }
        <h3>{{ 'sd.order.lines' | translate }}</h3>
        <div class="scroll"><table><thead><tr><th>#</th><th>{{ 'sd.order.item' | translate }}</th>
          <th>{{ 'sd.order.quantity' | translate }}</th><th>{{ 'sd.order.deliveredQuantity' | translate }}</th>
          <th>{{ 'sd.order.pendingQuantity' | translate }}</th><th>{{ 'sd.order.remainingQuantity' | translate }}</th>
          <th>{{ 'sd.order.unitPrice' | translate }}</th>
          <th>{{ 'sd.order.amount' | translate }}</th><th>{{ 'sd.pricing.source' | translate }}</th></tr></thead><tbody>
          @for (line of saved.lines; track line.id) { <tr [attr.data-testid]="'sd-order-line-' + line.id"><td>{{ line.lineNo }}</td><td>{{ line.itemCode }} · {{ line.itemName }}</td>
            <td class="number">{{ decimal(line.quantity) }}</td><td class="number">{{ decimal(line.deliveredQuantity) }}</td>
            <td class="number">{{ decimal(line.pendingQuantity) }}</td><td class="number">{{ decimal(line.remainingQuantity) }}</td>
            <td class="number">{{ decimal(line.unitPrice) }}</td><td class="number">{{ amount(line.originalGross) }}</td>
            <td [attr.data-testid]="'sd-order-detail-pricing-' + line.lineNo">{{ pricingSource(line).key | translate: pricingSource(line).params }}</td></tr> }
        </tbody></table></div>
        @if (saved.creditOverrides?.length) { <section class="history" data-testid="sd-order-credit-overrides">
          <h3>{{ 'sd.order.overrides.title' | translate }}</h3>
          @for (record of saved.creditOverrides; track record.id) { <section class="round" [attr.data-testid]="'sd-order-credit-override-' + record.id">
            <h4>{{ overrideStageKey(record.stage) | translate }} · {{ 'sd.order.round' | translate }} {{ record.approvalInstanceId }}</h4>
            <p>{{ 'sd.order.overrides.excess' | translate }}{{ 'sd.order.labelSeparator' | translate }} <span class="number">{{ amount(record.excess) }}</span> {{ record.baseCurrency }}
              · {{ 'sd.order.version' | translate }}{{ 'sd.order.labelSeparator' | translate }} {{ record.orderVersion }}</p>
            <p>{{ 'sd.order.overrides.by' | translate }}{{ 'sd.order.labelSeparator' | translate }} {{ record.overrideByName ?? ('sd.order.overrides.unknownUser' | translate: { id: record.overrideBy }) }}
              · {{ 'sd.order.overrides.at' | translate }}{{ 'sd.order.labelSeparator' | translate }} {{ record.overrideAt.replace('T', ' ').slice(0, 16) }}</p>
            <p>{{ 'sd.order.overrides.reason' | translate }}{{ 'sd.order.labelSeparator' | translate }} {{ record.reason }}</p>
          </section> }
        </section> }
        <section class="history" data-testid="sd-order-approval-history">
          <h3>{{ 'sd.order.history' | translate }}</h3>
          @for (round of saved.approvalHistory ?? []; track round.instanceId) { <section class="round">
            <h4>{{ 'sd.order.round' | translate }} {{ round.instanceId }} · {{ statusKey(round.status) | translate }}</h4>
            <p>{{ 'sd.order.submittedAt' | translate }}: {{ round.submittedAt.replace('T', ' ').slice(0, 16) }}</p>
            @for (step of round.steps; track step.stepNo) { <p>{{ step.stepNo }}. {{ step.name }} · {{ statusKey(step.status) | translate }}@if (step.actedByName) { · {{ step.actedByName }} }
              @if (step.comment) { — {{ step.comment }} }</p> }
          </section> } @empty { <p>{{ 'sd.order.noHistory' | translate }}</p> }
        </section>
      </section> }
    </section>`,
  styles: `.head{display:flex;justify-content:space-between;gap:12px;align-items:center;flex-wrap:wrap}.order-page{display:grid;gap:16px;color:var(--erp-color-text);min-width:0}h1,h2,h3,h4{margin:0}.filters,.detail header{display:flex;gap:12px;flex-wrap:wrap;align-items:end}.filters label{display:grid;gap:4px}.export{display:flex;gap:12px;flex-wrap:wrap;align-items:center}.export-result:empty{display:none}.export .hint{color:var(--erp-color-text-secondary);overflow-wrap:anywhere}.filters input,.filters select{min-height:32px;padding:4px;background:var(--erp-color-bg-container);color:var(--erp-color-text);border:1px solid var(--erp-color-border);border-radius:4px}.scroll{overflow-x:auto;min-width:0}.scroll nz-table{display:block;min-width:700px}.detail{border:1px solid var(--erp-color-border);padding:16px;display:grid;gap:12px;min-width:0}.detail p,.detail td{overflow-wrap:break-word}.detail table{width:100%;min-width:800px;border-collapse:collapse}.detail th,.detail td{padding:8px;border-bottom:1px solid var(--erp-color-border);text-align:left}.detail th{white-space:nowrap}.history{display:grid;gap:8px}.round{border-top:1px solid var(--erp-color-border);padding-top:8px}.notice{display:grid;gap:4px}.notice p{margin:0;overflow-wrap:anywhere}.hint{color:var(--erp-color-text-secondary)}.number{text-align:right!important;font-variant-numeric:tabular-nums}button:focus-visible,input:focus-visible,select:focus-visible{outline:2px solid var(--erp-color-primary);outline-offset:2px}`,
})
export class SalesOrderPage {
  private readonly api = inject(SalesOrderService);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly company = inject(CompanyContextService);
  private readonly destroy = inject(DestroyRef);
  readonly permissions = inject(PermissionService);
  /** Success feedback only after a submit reply for this order with a newer version (WU-SD-006c1). */
  readonly submitNotice = signal<{ key: string; params: Record<string, unknown>;
    override: { amount: string; currency: string; reason: string } | null } | null>(null);
  readonly statuses = STATUSES;
  readonly pricingSource = pricingSourceOf;
  readonly pageSizeOptions = [...PAGE_SIZE_OPTIONS];
  readonly sortOrderOf = sortOrderOf;
  readonly rows = signal<SalesOrderSummary[]>([]);
  readonly detail = signal<SalesOrderDetail | null>(null);
  readonly loading = signal(false); readonly detailLoading = signal(false);
  readonly total = signal(0); readonly page = signal(1); readonly pageSize = signal(20);
  readonly sort = signal('-businessDate'); readonly filtered = signal(false);
  readonly validation = signal<string | null>(null); readonly error = signal<string | null>(null);
  readonly traceId = signal<string | null>(null); readonly detailError = signal<string | null>(null);
  readonly detailTraceId = signal<string | null>(null);
  readonly exporting = signal(false);
  readonly exportNotice = signal<{ type: 'success' | 'warning'; key: string; count: number } | null>(null);
  readonly exportFailure = signal<OrderExportFailure | null>(null);
  /** 停用匯出時顯示的原因（MASTER_PROMPT 20.1）；null 表示可匯出。 */
  readonly exportBlockedKey = computed(() => this.exporting() ? 'sd.order.exportBusy' : this.loading() ? 'sd.order.exportWaitLoad' :
    this.error() ? 'sd.order.exportNeedsList' : this.total() === 0 ? (this.filtered() ? 'sd.order.exportNoRows' : 'sd.order.exportNoOrders') : null);
  keyword = ''; from = ''; to = ''; status = '';
  private applied: Partial<SalesOrderQuery> = {};
  private exportRequest?: Subscription; private exportEpoch = 0;
  private listEpoch = 0; private detailEpoch = 0; private selectedDetailId: number | null = null; private first = true;
  constructor() {
    const params = this.route.snapshot.queryParamMap;
    this.keyword = params.get('keyword') ?? ''; this.from = params.get('from') ?? ''; this.to = params.get('to') ?? '';
    const state = params.get('status') ?? '';
    this.status = STATUSES.includes(state as SalesOrderStatus) ? state : '';
    const page = Number(params.get('page'));
    if (Number.isSafeInteger(page) && page > 0) this.page.set(page);
    const pageSize = Number(params.get('pageSize'));
    if (PAGE_SIZE_OPTIONS.some(value => value === pageSize)) this.pageSize.set(pageSize);
    const sort = params.get('sort') ?? '';
    if (SORTS.includes(sort.replace(/^-/, ''))) this.sort.set(sort);
    this.destroy.onDestroy(() => { this.listEpoch++; this.detailEpoch++; this.stopExport(); });
    effect(() => { this.company.current(); untracked(() => {
      this.listEpoch++; this.detailEpoch++; this.close(); this.rows.set([]); this.total.set(0);
      if (!this.first) this.page.set(1);
      this.first = false; this.search(false);
    }); });
  }
  statusKey(status: string): string { return `sd.order.${status.toLowerCase()}`; }
  /** Submit／FinalApproval 覆核階段標籤；未知階段顯示通用標籤，不顯示原始代碼。 */
  overrideStageKey(stage: string): string {
    return stage === 'Submit' ? 'sd.order.overrides.stageSubmit'
      : stage === 'FinalApproval' ? 'sd.order.overrides.stageFinal' : 'sd.order.overrides.stageOther';
  }
  /** 金額：千分位、2–4 位小數；列表與明細同一格式（ui-conventions 金額千分位）。 */
  amount(value: number): string { return value.toLocaleString(undefined, { minimumFractionDigits: 2, maximumFractionDigits: 4 }); }
  /** 數量／單價：千分位，保留伺服器小數位並去尾零，不經四捨五入。 */
  decimal(value: number): string { return formatDecimalText(String(value)); }
  search(resetPage = true): void {
    if ((this.from && !validDate(this.from)) || (this.to && !validDate(this.to)) ||
        (this.from && this.to && this.from > this.to)) {
      this.validation.set('sd.order.invalidDates'); return;
    }
    this.validation.set(null);
    this.applied = { keyword: this.keyword.trim() || undefined, from: this.from || undefined,
      to: this.to || undefined, status: this.status as SalesOrderStatus || undefined };
    this.filtered.set(!!(this.applied.keyword || this.applied.from || this.applied.to || this.applied.status));
    if (resetPage) this.page.set(1);
    this.updateUrl(); this.load();
  }
  reset(): void { this.keyword = ''; this.from = ''; this.to = ''; this.status = ''; this.search(); }
  onQuery(params: NzTableQueryParams): void {
    const next = nextTableState(params, { page: this.page(), pageSize: this.pageSize(), sort: this.sort() }, SORTS, '-businessDate');
    if (!next) return;
    this.page.set(next.page); this.pageSize.set(next.pageSize); this.sort.set(next.sort);
    this.updateUrl(); this.load();
  }
  load(): void {
    const epoch = ++this.listEpoch;
    this.stopExport(); this.exportNotice.set(null); this.exportFailure.set(null); this.submitNotice.set(null);
    this.close(); this.loading.set(true); this.error.set(null); this.traceId.set(null);
    this.rows.set([]); this.total.set(0);
    this.api.list({ ...this.applied, page: this.page(), pageSize: this.pageSize(), sort: this.sort() }).subscribe({
      next: result => { if (epoch !== this.listEpoch) return;
        this.rows.set(result.items); this.total.set(result.totalCount); this.loading.set(false); },
      error: failure => { if (epoch !== this.listEpoch) return;
        this.error.set(failure instanceof TimeoutError ? 'sd.order.timeout' :
          apiErrorKey(failure, ['SAL.ORDER.NOT_FOUND', 'COMMON.REQUEST.VALIDATION_FAILED']));
        this.traceId.set(apiErrorTraceId(failure)); this.loading.set(false); },
    });
  }
  /** ADR-141：匯出目前已套用的篩選與排序；行數核對通過才下載，0 行只警告。 */
  exportCsv(): void {
    if (this.exportBlockedKey()) return;
    const epoch = ++this.exportEpoch;
    this.exporting.set(true); this.exportNotice.set(null); this.exportFailure.set(null);
    this.exportRequest = this.api.export({ ...this.applied, sort: this.sort() }).subscribe({
      next: response => void checkOrderExport(response).then(outcome => {
        if (epoch !== this.exportEpoch) return;
        this.exporting.set(false);
        if (outcome.kind === 'invalid') { this.exportFailure.set({ key: 'sd.order.exportIncomplete', traceId: null, details: [] }); return; }
        if (outcome.kind === 'empty') { this.exportNotice.set({ type: 'warning', key: 'sd.order.exportEmpty', count: 0 }); return; }
        saveBlob(outcome.blob, 'sales-orders.csv');
        this.exportNotice.set({ type: 'success', key: 'sd.order.exported', count: outcome.count });
      }),
      error: failure => { if (epoch !== this.exportEpoch) return;
        this.exporting.set(false); this.exportFailure.set(orderExportFailure(failure)); },
    });
  }
  private stopExport(): void { this.exportEpoch++; this.exportRequest?.unsubscribe(); this.exporting.set(false); }
  open(id: number): void {
    const epoch = ++this.detailEpoch;
    this.selectedDetailId = id;
    this.detail.set(null); this.detailError.set(null); this.detailTraceId.set(null); this.detailLoading.set(true);
    this.api.get(id).subscribe({ next: saved => { if (epoch !== this.detailEpoch) return;
      this.detail.set(saved); this.detailLoading.set(false);
      this.rows.update(rows => rows.map(row => row.id === saved.id ? { ...row, status: saved.status, version: saved.version } : row)); },
    error: failure => { if (epoch !== this.detailEpoch) return;
      this.detailError.set(failure instanceof TimeoutError ? 'sd.order.timeout' :
        apiErrorKey(failure, ['SAL.ORDER.NOT_FOUND']));
      this.detailTraceId.set(apiErrorTraceId(failure)); this.detailLoading.set(false); } });
  }
  /** A user-chosen row: any earlier submit result is cleared. */
  openRow(id: number): void { this.submitNotice.set(null); this.open(id); }
  /** Pending (approval needed) or Approved (no applicable step); a saved override is restated with its reason. */
  onSubmitted(reply: SalesOrderSubmitResult): void {
    const order = reply.order, saved = reply.creditOverride;
    this.submitNotice.set({ key: order.status === 'Approved' ? 'sd.order.submit.approved' : 'sd.order.submit.submitted',
      params: { number: order.documentNo, version: order.version },
      override: saved ? { amount: this.amount(saved.excess), currency: saved.baseCurrency, reason: saved.reason } : null });
    this.rows.update(rows => rows.map(row => row.id === order.id ? { ...row, status: order.status, version: order.version } : row));
    this.open(order.id);
  }
  /** A deleted draft leaves the list; a cancelled order is read again from the server. */
  onAction(result: SalesDocumentActionResult): void {
    if (result.document) this.open(result.document.id); else {
      if (this.rows().length === 1 && this.page() > 1) { this.page.update(page => page - 1); this.updateUrl(); }
      this.load();
    }
    this.submitNotice.set({ key: result.key, params: result.params, override: null });
  }
  retryDetail(): void { if (this.selectedDetailId !== null) this.open(this.selectedDetailId); }
  close(): void { this.detailEpoch++; this.selectedDetailId = null; this.detail.set(null); this.detailError.set(null); this.detailLoading.set(false); }
  private updateUrl(): void {
    void this.router.navigate([], { relativeTo: this.route, replaceUrl: true, queryParams: {
      keyword: this.applied.keyword ?? null, from: this.applied.from ?? null, to: this.applied.to ?? null,
      status: this.applied.status ?? null, page: this.page() > 1 ? this.page() : null,
      pageSize: this.pageSize() !== 20 ? this.pageSize() : null,
      sort: this.sort() !== '-businessDate' ? this.sort() : null,
    } });
  }
}
