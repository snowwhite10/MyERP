import { ChangeDetectionStrategy, Component, DestroyRef, effect, inject, signal, untracked } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, Router } from '@angular/router';
import { RouterLink } from '@angular/router';
import { TranslatePipe } from '@ngx-translate/core';
import { NzAlertModule } from 'ng-zorro-antd/alert';
import { NzButtonModule } from 'ng-zorro-antd/button';
import { NzTableModule, NzTableQueryParams } from 'ng-zorro-antd/table';
import { NzTagModule } from 'ng-zorro-antd/tag';
import { CompanyContextService } from '../../core/company/company-context.service';
import { apiErrorKey, apiErrorTraceId } from '../../core/http/api-error';
import { ApiErrorDisplay } from '../../shared/api-error-display';
import { HasPermissionDirective } from '../../core/auth/has-permission.directive';
import { PermissionService } from '../../core/auth/permission.service';
import { nextTableState, PAGE_SIZE_OPTIONS, sortOrderOf } from '../../shared/list-page/table-query';
import { SalesDocumentActionResult, SalesDocumentActions } from './document-actions';
import { pricingSourceOf } from './document-pricing';
import { SalesQuotationDetail, SalesQuotationQuery, SalesQuotationService, SalesQuotationStatus, SalesQuotationSummary } from './quotation.service';

const STATUSES: SalesQuotationStatus[] = ['Draft', 'Pending', 'Rejected', 'Approved', 'Voided'];
const SORTS = ['documentNo', 'businessDate', 'customerId'];
const DATE = /^\d{4}-\d{2}-\d{2}$/;
function validDate(value: string): boolean {
  if (!DATE.test(value)) return false;
  const year = Number(value.slice(0, 4));
  const month = Number(value.slice(5, 7));
  const day = Number(value.slice(8, 10));
  if (year < 1 || month < 1 || month > 12) return false;
  return day >= 1 && day <= new Date(Date.UTC(year, month, 0)).getUTCDate();
}

@Component({
  selector: 'erp-sales-quotation-page',
  imports: [FormsModule, RouterLink, TranslatePipe, NzAlertModule, NzButtonModule, NzTableModule, NzTagModule, ApiErrorDisplay, HasPermissionDirective, SalesDocumentActions],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <section class="quotation-page">
      <header class="page-head"><h1>{{ 'sd.quotation.title' | translate }}</h1>
        <a nz-button nzType="primary" routerLink="/sal/quotations/new" *erpHasPermission="'SAL.QUOTATION.CREATE'"
          data-testid="sd-quote-create-link">{{ 'sd.quotationCreate.create' | translate }}</a></header>
      <form class="filters" (ngSubmit)="search()">
        <label>{{ 'sd.quotation.keyword' | translate }} <input name="keyword" autocomplete="off" [(ngModel)]="keyword" maxlength="100" data-testid="sd-quote-keyword" /></label>
        <label>{{ 'sd.quotation.from' | translate }} <input type="date" name="from" [(ngModel)]="from" data-testid="sd-quote-from" /></label>
        <label>{{ 'sd.quotation.to' | translate }} <input type="date" name="to" [(ngModel)]="to" data-testid="sd-quote-to" /></label>
        <label>{{ 'sd.quotation.status' | translate }} <select name="status" [(ngModel)]="status" data-testid="sd-quote-status">
          <option value="">{{ 'sd.quotation.all' | translate }}</option>
          @for (value of statuses; track value) { <option [value]="value">{{ statusKey(value) | translate }}</option> }
        </select></label>
        <button nz-button nzType="primary" type="submit" data-testid="sd-quote-search">{{ 'sd.quotation.search' | translate }}</button>
        <button nz-button type="button" (click)="reset()">{{ 'sd.quotation.reset' | translate }}</button>
      </form>
      @if (validation()) { <p role="alert" data-testid="sd-quote-validation">{{ validation()! | translate }}</p> }
      @if (error()) { <erp-api-error-display [messageKey]="error()!" [traceId]="traceId()" data-testid="sd-quote-error" />
        <button nz-button type="button" (click)="load()">{{ 'sd.quotation.retry' | translate }}</button> }
      <div class="list-scroll"><nz-table #table [nzData]="rows()" [nzLoading]="loading()" [nzFrontPagination]="false"
        [nzTotal]="total()" [nzPageIndex]="page()" [nzPageSize]="pageSize()" nzShowSizeChanger
        [nzPageSizeOptions]="pageSizeOptions" (nzQueryParams)="onQuery($event)"
        [nzNoResult]="(error() ? 'sd.quotation.loadFailed' : filtered() ? 'sd.quotation.noResults' : 'sd.quotation.empty') | translate"
        data-testid="sd-quote-table">
        <thead><tr><th nzColumnKey="documentNo" [nzSortFn]="true" [nzSortOrder]="sortOrderOf(sort(), 'documentNo')">{{ 'sd.quotation.number' | translate }}</th><th>{{ 'sd.quotation.customer' | translate }}</th>
          <th nzColumnKey="businessDate" [nzSortFn]="true" [nzSortOrder]="sortOrderOf(sort(), 'businessDate')">{{ 'sd.quotation.date' | translate }}</th><th>{{ 'sd.quotation.expiry' | translate }}</th>
          <th>{{ 'sd.quotation.status' | translate }}</th><th>{{ 'sd.quotation.amount' | translate }}</th></tr></thead>
        <tbody>@for (row of table.data; track row.id) { <tr [attr.data-testid]="'sd-quote-row-' + row.id">
          <td><button nz-button nzType="link" type="button" (click)="openRow(row.id)">{{ row.documentNo }}</button></td>
          <td>{{ row.customerName }}</td><td>{{ row.businessDate }}</td><td>{{ row.expiryDate }}</td>
          <td><nz-tag>{{ statusKey(row.status) | translate }}</nz-tag></td>
          <td class="number">{{ row.originalGross.toLocaleString(undefined, { minimumFractionDigits: 2, maximumFractionDigits: 4 }) }}</td>
        </tr> }</tbody>
      </nz-table></div>
      @if (actionNotice(); as notice) { <nz-alert nzType="success" nzShowIcon role="status" data-testid="sd-quote-action-notice" [nzMessage]="notice.key | translate: notice.params" /> }
      @if (detailLoading()) { <p role="status">{{ 'sd.quotation.loadingDetail' | translate }}</p> }
      @if (detailError()) { <erp-api-error-display [messageKey]="detailError()!" [traceId]="detailTraceId()" data-testid="sd-quote-detail-error" />
        <button nz-button type="button" (click)="retryDetail()" data-testid="sd-quote-detail-retry">{{ 'sd.quotation.retry' | translate }}</button> }
      @if (detail(); as saved) { <section class="detail" data-testid="sd-quote-detail">
        <header><h2>{{ saved.documentNo }}</h2>
          @if (saved.status === 'Draft' || saved.status === 'Rejected') {
            <a nz-button [routerLink]="['/sal/quotations', saved.id, 'edit']" *erpHasPermission="'SAL.QUOTATION.EDIT'"
              data-testid="sd-quote-edit-link">{{ 'sd.quotationEdit.edit' | translate }}</a> }
          <button nz-button type="button" (click)="close()">{{ 'sd.quotation.close' | translate }}</button></header>
        <erp-sales-document-actions kind="quotation" [document]="saved" (completed)="onAction($event)" (refreshRequested)="retryDetail()" />
        @if (saved.status === 'Rejected' && permissions.has('SAL.QUOTATION.SUBMIT')) { <p class="hint" role="status" data-testid="sd-quote-rejected-hint">{{ 'sd.documentAction.quotation.rejectedHint' | translate }}</p> }
        <p><strong>{{ 'sd.quotation.savedStatus' | translate }}:</strong> {{ statusKey(saved.status) | translate }}
          @if (saved.isExpired) { <nz-tag data-testid="sd-quote-expired">{{ 'sd.quotation.expired' | translate }}</nz-tag> }</p>
        <p>{{ 'sd.quotation.customer' | translate }}: {{ saved.customerCode }} · {{ saved.customerName }}</p>
        <p>{{ 'sd.quotation.date' | translate }}: {{ saved.businessDate }} · {{ 'sd.quotation.expiry' | translate }}: {{ saved.expiryDate }}</p>
        <p>{{ 'sd.quotation.currency' | translate }}: {{ saved.currencyCode }} · {{ 'sd.quotation.amount' | translate }}: {{ saved.originalGross.toLocaleString(undefined, { minimumFractionDigits: 2, maximumFractionDigits: 4 }) }}</p>
        <p>{{ 'sd.quotation.version' | translate }}: {{ saved.version }}</p>
        @if (saved.remark) { <p>{{ 'sd.quotation.remark' | translate }}: {{ saved.remark }}</p> }
        <h3>{{ 'sd.quotation.lines' | translate }}</h3>
        <div class="scroll"><table><thead><tr><th>#</th><th>{{ 'sd.quotation.item' | translate }}</th>
          <th>{{ 'sd.quotation.quantity' | translate }}</th><th>{{ 'sd.quotation.unitPrice' | translate }}</th>
          <th>{{ 'sd.quotation.amount' | translate }}</th><th>{{ 'sd.pricing.source' | translate }}</th></tr></thead><tbody>
          @for (line of saved.lines; track line.id) { <tr><td>{{ line.lineNo }}</td><td>{{ line.itemCode }} · {{ line.itemName }}</td>
            <td class="number">{{ line.quantity }}</td><td class="number">{{ line.unitPrice }}</td><td class="number">{{ line.originalGross }}</td>
            <td [attr.data-testid]="'sd-quote-detail-pricing-' + line.lineNo">{{ pricingSource(line).key | translate: pricingSource(line).params }}</td></tr> }
        </tbody></table></div>
        <h3>{{ 'sd.quotation.history' | translate }}</h3>
        @for (round of saved.approvalHistory; track round.instanceId) { <section class="round">
          <h4>{{ 'sd.quotation.round' | translate }} {{ round.instanceId }} · {{ statusKey(round.status) | translate }}</h4>
          <p>{{ 'sd.quotation.submittedAt' | translate }}: {{ displayTime(round.submittedAt) }}</p>
          @for (step of round.steps; track step.stepNo) { <p>{{ step.stepNo }}. {{ step.name }} · {{ statusKey(step.status) | translate }}
            @if (step.comment) { — {{ step.comment }} }</p> }
        </section> } @empty { <p>{{ 'sd.quotation.noHistory' | translate }}</p> }
      </section> }
    </section>`,
  styles: `.quotation-page{display:grid;gap:16px;color:var(--erp-color-text);min-width:0}h1,h2,h3,h4{margin:0}.filters,.detail header{display:flex;gap:12px;flex-wrap:wrap;align-items:end}.filters label{display:grid;gap:4px}.filters input,.filters select{min-height:32px;padding:4px;background:var(--erp-color-bg-container);color:var(--erp-color-text);border:1px solid var(--erp-color-border);border-radius:4px}.list-scroll,.scroll{overflow-x:auto;min-width:0}.list-scroll nz-table{display:block;min-width:760px}.detail{border:1px solid var(--erp-color-border);padding:16px;display:grid;gap:12px;min-width:0}.detail p,.detail td{overflow-wrap:anywhere}.hint{color:var(--erp-color-text-secondary)}.detail table{width:100%;min-width:560px;border-collapse:collapse}.detail th,.detail td{padding:8px;border-bottom:1px solid var(--erp-color-border);text-align:left}.number{text-align:right!important;font-variant-numeric:tabular-nums}.round{border-top:1px solid var(--erp-color-border);padding-top:8px}button:focus-visible,input:focus-visible,select:focus-visible{outline:2px solid var(--erp-color-primary);outline-offset:2px}`,
})
export class SalesQuotationPage {
  private readonly api = inject(SalesQuotationService);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly company = inject(CompanyContextService);
  private readonly destroy = inject(DestroyRef);
  readonly permissions = inject(PermissionService);
  readonly statuses = STATUSES;
  readonly pricingSource = pricingSourceOf;
  readonly pageSizeOptions = [...PAGE_SIZE_OPTIONS];
  readonly sortOrderOf = sortOrderOf;
  readonly rows = signal<SalesQuotationSummary[]>([]);
  readonly detail = signal<SalesQuotationDetail | null>(null);
  readonly loading = signal(false);
  readonly detailLoading = signal(false);
  readonly total = signal(0);
  readonly page = signal(1);
  readonly pageSize = signal(20);
  readonly sort = signal('-businessDate');
  readonly filtered = signal(false);
  readonly validation = signal<string | null>(null);
  readonly error = signal<string | null>(null);
  readonly traceId = signal<string | null>(null);
  readonly detailError = signal<string | null>(null);
  readonly detailTraceId = signal<string | null>(null);
  /** Success feedback of a confirmed submit, void or delete; cleared by the next row, search or company. */
  readonly actionNotice = signal<{ key: string; params: Record<string, unknown> } | null>(null);
  keyword = ''; from = ''; to = ''; status = '';
  private applied: Partial<SalesQuotationQuery> = {};
  private listEpoch = 0;
  private detailEpoch = 0;
  private selectedDetailId: number | null = null;
  private first = true;
  constructor() {
    const params = this.route.snapshot.queryParamMap;
    this.keyword = params.get('keyword') ?? '';
    this.from = params.get('from') ?? '';
    this.to = params.get('to') ?? '';
    const state = params.get('status') ?? '';
    this.status = STATUSES.includes(state as SalesQuotationStatus) ? state : '';
    const page = Number(params.get('page'));
    if (Number.isSafeInteger(page) && page > 0) this.page.set(page);
    const pageSize = Number(params.get('pageSize'));
    if (PAGE_SIZE_OPTIONS.some(value => value === pageSize)) this.pageSize.set(pageSize);
    const sort = params.get('sort') ?? '';
    if (SORTS.includes(sort.replace(/^-/, ''))) this.sort.set(sort);
    this.destroy.onDestroy(() => { this.listEpoch++; this.detailEpoch++; });
    effect(() => { this.company.current(); untracked(() => {
      this.listEpoch++; this.detailEpoch++; this.close(); this.rows.set([]); this.total.set(0);
      if (!this.first) this.page.set(1);
      this.first = false; this.search(false);
    }); });
  }
  statusKey(status: string): string { return `sd.quotation.${status.toLowerCase()}`; }
  displayTime(value: string): string { return value.replace('T', ' ').slice(0, 16); }
  search(resetPage = true): void {
    if ((this.from && !validDate(this.from)) ||
        (this.to && !validDate(this.to)) ||
        (this.from && this.to && this.from > this.to)) {
      this.validation.set('sd.quotation.invalidDates'); return;
    }
    this.validation.set(null);
    this.applied = { keyword: this.keyword.trim() || undefined, from: this.from || undefined,
      to: this.to || undefined, status: this.status as SalesQuotationStatus || undefined };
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
    this.close(); this.actionNotice.set(null); this.loading.set(true); this.error.set(null); this.traceId.set(null);
    this.rows.set([]); this.total.set(0);
    this.api.list({ ...this.applied, page: this.page(), pageSize: this.pageSize(), sort: this.sort() }).subscribe({
      next: result => { if (epoch !== this.listEpoch) return;
        this.rows.set(result.items); this.total.set(result.totalCount); this.loading.set(false); },
      error: failure => { if (epoch !== this.listEpoch) return;
        this.error.set(apiErrorKey(failure, ['SAL.QUOTATION.NOT_FOUND', 'COMMON.REQUEST.VALIDATION_FAILED']));
        this.traceId.set(apiErrorTraceId(failure)); this.loading.set(false); },
    });
  }
  open(id: number): void {
    const epoch = ++this.detailEpoch;
    this.selectedDetailId = id;
    this.detail.set(null); this.detailError.set(null); this.detailTraceId.set(null); this.detailLoading.set(true);
    this.api.get(id).subscribe({ next: saved => { if (epoch !== this.detailEpoch) return;
      this.detail.set(saved); this.detailLoading.set(false);
      this.rows.update(rows => rows.map(row => row.id === saved.id ? { ...row, status: saved.status, version: saved.version } : row)); },
    error: failure => { if (epoch !== this.detailEpoch) return;
      this.detailError.set(apiErrorKey(failure, ['SAL.QUOTATION.NOT_FOUND']));
      this.detailTraceId.set(apiErrorTraceId(failure)); this.detailLoading.set(false); } });
  }
  openRow(id: number): void { this.actionNotice.set(null); this.open(id); }
  retryDetail(): void { if (this.selectedDetailId !== null) this.open(this.selectedDetailId); }
  /** A deleted draft leaves the list; any other action re-reads the saved quotation with its approval history. */
  onAction(result: SalesDocumentActionResult): void {
    if (result.document) this.open(result.document.id); else {
      if (this.rows().length === 1 && this.page() > 1) { this.page.update(page => page - 1); this.updateUrl(); }
      this.load();
    }
    this.actionNotice.set({ key: result.key, params: result.params });
  }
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
