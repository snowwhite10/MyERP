import { LocationStrategy } from '@angular/common';
import { ChangeDetectionStrategy, Component, DestroyRef, effect, inject, signal, untracked, ViewChild } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { TranslatePipe } from '@ngx-translate/core';
import { NzAlertModule } from 'ng-zorro-antd/alert';
import { NzButtonModule } from 'ng-zorro-antd/button';
import { NzInputModule } from 'ng-zorro-antd/input';
import { NzTableModule, NzTableQueryParams } from 'ng-zorro-antd/table';
import { PermissionService } from '../../core/auth/permission.service';
import { CompanyContextService } from '../../core/company/company-context.service';
import { apiErrorTraceId } from '../../core/http/api-error';
import { ApiErrorDisplay } from '../../shared/api-error-display';
import { validIsoDate } from '../../shared/date';
import { formatDecimalText } from '../../shared/decimal-text';
import { HasUnsavedChanges } from '../../shared/document-page/unsaved-changes.guard';
import { nextTableState, PAGE_SIZE_OPTIONS, sortOrderOf } from '../../shared/list-page/table-query';
import { DocumentStatus, StatusTag } from '../../shared/status-tag/status-tag';
import { PaymentMapService, paymentAccountUnusable, paymentMappedAccount, PAYMENT_MAP_FIELDS } from './payment-map.service';
import { PurchasePaymentEditor } from './purchase-payment-editor';
import { PURCHASE_PAYMENT_STATUSES, PurchasePaymentService, PurchasePaymentStatus, PurchasePaymentSummary } from './purchase-payment.service';

/** Server sort fields (PurchasePaymentQueryService) and the server default. */
const SORTS = ['businessDate', 'documentNo', 'amount'] as const;
const DEFAULT_SORT = '-businessDate';
const KEYWORD_MAX = 50;
const PAYMENT_ID = /^[1-9]\d{0,15}$/;
function paymentId(value: string | null): number | null {
  const text = (value ?? '').trim();
  if (!PAYMENT_ID.test(text)) return null;
  const id = Number(text);
  return Number.isSafeInteger(id) ? id : null;
}
interface Filters { keyword: string; status: string; from: string; to: string; unappliedOnly: boolean }
const NO_FILTERS: Filters = { keyword: '', status: '', from: '', to: '', unappliedOnly: false };
type MapState = 'ready' | 'missing' | 'unusable' | 'unavailable' | 'hidden' | 'loading';

const TAG: Record<PurchasePaymentStatus, DocumentStatus> = {
  Draft: 'Draft', Pending: 'Submitted', Rejected: 'Rejected', Approved: 'Approved', Posted: 'Posted',
};

/**
 * Company-scoped purchase payment list (interface 6.4, WU-FI-006c1, BR-FI-173); the inline editor owns document writes and
 * workflow actions. A posted payment shows its committed unapplied amount; the page states that AP changes only through a
 * payment write-off. Users with `GL.PAYMENT_MAP.VIEW` see a warning when the payment accounts would make posting fail.
 */
@Component({
  selector: 'erp-purchase-payment-page',
  imports: [FormsModule, RouterLink, TranslatePipe, NzAlertModule, NzButtonModule, NzInputModule, NzTableModule, ApiErrorDisplay,
    StatusTag, PurchasePaymentEditor],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <section class="payments">
      <header><h1>{{ 'fi.purchasePayment.title' | translate }}</h1>
        <div class="head-actions">@if (canViewMap) { <a nz-button routerLink="/gl/purchase-payment-account-map" data-testid="fi-pp-map-link">
          {{ 'fi.purchasePayment.map.open' | translate }}</a> }
          @if (canCreate) { <button nz-button nzType="primary" type="button" (click)="openCreate()" data-testid="fi-pp-create">{{ 'fi.purchasePayment.create' | translate }}</button> }</div>
      </header>
      <p class="hint">{{ 'fi.purchasePayment.notAp' | translate }}</p>
      @if (mapState() === 'missing' || mapState() === 'unusable' || mapState() === 'unavailable') {
        <nz-alert nzType="warning" nzShowIcon data-testid="fi-pp-map-warning" [attr.data-state]="mapState()"
          [nzMessage]="'fi.purchasePayment.map.' + mapState() | translate" /> }
      @if (deletedNo(); as no) { <nz-alert nzType="success" [nzMessage]="'fi.purchasePayment.deleted' | translate: { no }" nzShowIcon
        role="status" aria-live="polite" data-testid="fi-pp-deleted" /> }
      @if (editor(); as selection) { <erp-purchase-payment-editor [paymentId]="selection.id" (changed)="load()"
        (deleted)="deletedNo.set($event)" (dismissed)="closeDetail()" /> }
      <form class="filters" (ngSubmit)="search()" data-testid="fi-pp-filters">
        <input nz-input type="search" name="keyword" autocomplete="off" spellcheck="false" maxlength="50" [(ngModel)]="keyword"
          [attr.aria-label]="'fi.purchasePayment.keyword' | translate" [placeholder]="'fi.purchasePayment.keywordHint' | translate" data-testid="fi-pp-keyword" />
        <label>{{ 'fi.purchasePayment.status' | translate }}
          <select name="status" [(ngModel)]="status" data-testid="fi-pp-status-filter">
            <option value="">{{ 'fi.purchasePayment.allStatuses' | translate }}</option>
            @for (value of statuses; track value) { <option [value]="value">{{ statusKey(value) | translate }}</option> }
          </select></label>
        <label>{{ 'fi.purchasePayment.from' | translate }} <input type="date" name="from" [(ngModel)]="from" data-testid="fi-pp-from" /></label>
        <label>{{ 'fi.purchasePayment.to' | translate }} <input type="date" name="to" [(ngModel)]="to" data-testid="fi-pp-to" /></label>
        <label class="check"><input type="checkbox" name="unappliedOnly" [(ngModel)]="unappliedOnly" data-testid="fi-pp-unapplied-only" />
          {{ 'fi.purchasePayment.unappliedOnly' | translate }}</label>
        <button nz-button nzType="primary" type="submit" data-testid="fi-pp-search">{{ 'fi.purchasePayment.search' | translate }}</button>
        <button nz-button type="button" (click)="reset()" data-testid="fi-pp-reset">{{ 'fi.purchasePayment.reset' | translate }}</button>
      </form>
      @if (rangeInvalid()) { <p class="field-error" role="alert" data-testid="fi-pp-range-error">{{ 'fi.purchasePayment.rangeInvalid' | translate }}</p> }
      @if (error()) { <erp-api-error-display [messageKey]="error()!" [traceId]="traceId()" data-testid="fi-pp-error" />
        <button nz-button type="button" class="retry" (click)="load()" data-testid="fi-pp-retry">{{ 'fi.purchasePayment.retry' | translate }}</button> }
      @if (rows().length) { <p class="scroll-hint" data-testid="fi-pp-scroll-hint">{{ 'fi.purchasePayment.scrollHint' | translate }}</p> }
      <div class="table-scroll"><nz-table #table [nzData]="rows()" [nzLoading]="loading()" [nzFrontPagination]="false" [nzTotal]="total()"
        [nzPageIndex]="page()" [nzPageSize]="pageSize()" [nzShowSizeChanger]="true" [nzPageSizeOptions]="pageSizeOptions" (nzQueryParams)="onQuery($event)"
        [nzNoResult]="(listFailed() ? 'fi.purchasePayment.loadFailed' : filtered() ? 'fi.purchasePayment.searchEmpty' : 'fi.purchasePayment.empty') | translate"
        data-testid="fi-pp-table">
        <thead><tr>
          <th nzColumnKey="documentNo" [nzSortFn]="true" [nzSortOrder]="sortOrderOf(sort(), 'documentNo')">{{ 'fi.purchasePayment.documentNo' | translate }}</th>
          <th nzColumnKey="businessDate" [nzSortFn]="true" [nzSortOrder]="sortOrderOf(sort(), 'businessDate')">{{ 'fi.purchasePayment.businessDate' | translate }}</th>
          <th class="party-col">{{ 'fi.purchasePayment.supplier' | translate }}</th><th class="party-col">{{ 'fi.purchasePayment.fundAccount' | translate }}</th>
          <th nzColumnKey="amount" [nzSortFn]="true" [nzSortOrder]="sortOrderOf(sort(), 'amount')" nzAlign="right">{{ 'fi.purchasePayment.amount' | translate }}</th>
          <th nzAlign="right">{{ 'fi.purchasePayment.unapplied' | translate }}</th>
          <th>{{ 'fi.purchasePayment.status' | translate }}</th><th>{{ 'fi.purchasePayment.journal' | translate }}</th>
          <th>{{ 'fi.purchasePayment.bankReference' | translate }}</th>
        </tr></thead>
        <tbody>@for (row of table.data; track row.id) {
          <tr [attr.data-testid]="'fi-pp-row-' + row.id">
            <td><a class="doc-link" [attr.href]="paymentHref(row.id)" (click)="onOpenClick($event, row.id)" [attr.aria-label]="row.documentNo"
              [attr.data-testid]="'fi-pp-open-' + row.id" translate="no">{{ row.documentNo }}</a></td><td>{{ row.businessDate }}</td>
            <td class="wrap party-col">{{ label(row.supplierCode, row.supplierName, row.supplierId) }}</td>
            <td class="wrap party-col">{{ label(row.bankAccountCode, row.bankAccountName, row.bankAccountId) }}</td>
            <td class="num">{{ money(row.amount) }} {{ row.currency }}</td>
            <td class="num" [attr.data-testid]="'fi-pp-unapplied-' + row.id">@if (row.unappliedAmount !== null) { {{ money(row.unappliedAmount) }} {{ row.currency }} }
              @else { <span class="muted">{{ 'fi.purchasePayment.notPosted' | translate }}</span> }</td>
            <td><erp-status-tag [status]="tag(row.status)" [labelKey]="statusKey(row.status)" /></td>
            <td translate="no">{{ row.journalId ? '#' + row.journalId : '—' }}</td>
            <td class="wrap" [title]="row.bankReference" translate="no">{{ row.bankReference }}</td>
          </tr>
        }</tbody>
      </nz-table></div>
    </section>`,
  styles: `:host{display:block;min-width:0}.payments{display:grid;gap:16px;min-width:0;color:var(--erp-color-text)}header{display:flex;align-items:center;justify-content:space-between;gap:8px;flex-wrap:wrap}h1{font-size:20px;margin:0;text-wrap:balance}.head-actions{display:flex;flex-wrap:wrap;gap:8px}.hint,.scroll-hint,.muted{margin:0;color:var(--erp-color-text-secondary)}.scroll-hint{display:none}@media(max-width:1500px){.scroll-hint{display:block}}.filters{display:flex;align-items:center;gap:8px;flex-wrap:wrap}.filters input[type=search]{max-width:260px}.filters label{display:flex;gap:4px;align-items:center}.filters select,.filters input[type=date]{background:var(--erp-color-bg-container);color:var(--erp-color-text);border:1px solid var(--erp-color-border);border-radius:4px}.field-error{margin:0;color:var(--erp-color-error-text)}.retry{justify-self:start}.table-scroll{min-width:0;overflow-x:auto;overscroll-behavior-inline:contain;scrollbar-gutter:stable}.table-scroll nz-table{display:block;min-width:1310px}.table-scroll th{white-space:nowrap}.table-scroll ::ng-deep .ant-table-pagination.ant-pagination{position:sticky;left:0;width:fit-content;max-width:100%;justify-content:flex-start}.table-scroll th:nth-child(2),.table-scroll td:nth-child(2){min-width:130px;white-space:nowrap}.wrap{overflow-wrap:anywhere;min-width:9em}.party-col{min-width:12em}.num{text-align:right;font-variant-numeric:tabular-nums;white-space:nowrap}.doc-link{color:var(--erp-color-primary);text-decoration:underline;cursor:pointer}.doc-link:hover{filter:brightness(.8)}.doc-link:focus-visible,a:focus-visible,button:focus-visible,input:focus-visible,select:focus-visible{outline:2px solid var(--erp-color-primary);outline-offset:2px}`,
})
export class PurchasePaymentPage implements HasUnsavedChanges {
  @ViewChild(PurchasePaymentEditor) private editorComponent?: PurchasePaymentEditor;
  private readonly api = inject(PurchasePaymentService);
  private readonly maps = inject(PaymentMapService);
  private readonly company = inject(CompanyContextService);
  private readonly route = inject(ActivatedRoute, { optional: true });
  private readonly router = inject(Router, { optional: true });
  private readonly locationStrategy = inject(LocationStrategy, { optional: true });
  readonly pageSizeOptions = [...PAGE_SIZE_OPTIONS];
  readonly sortOrderOf = sortOrderOf;
  readonly canCreate = inject(PermissionService).has('AP.PAYMENT.CREATE');
  readonly canViewMap = inject(PermissionService).has('GL.PAYMENT_MAP.VIEW');
  readonly statuses = PURCHASE_PAYMENT_STATUSES;
  readonly rows = signal<PurchasePaymentSummary[]>([]);
  readonly editor = signal<{ id: number | null } | null>(null);
  /** Document number of the draft just deleted from the editor; cleared when another editor opens. */
  readonly deletedNo = signal<string | null>(null);
  readonly mapState = signal<MapState>('hidden');
  readonly total = signal(0); readonly page = signal(1); readonly pageSize = signal(20); readonly sort = signal(DEFAULT_SORT);
  readonly loading = signal(false); readonly error = signal<string | null>(null); readonly traceId = signal<string | null>(null);
  readonly listFailed = signal(false); readonly filtered = signal(false); readonly rangeInvalid = signal(false);
  keyword = ''; status = ''; from = ''; to = ''; unappliedOnly = false;
  /** Filters of the last accepted search: paging, sorting, retry and the URL use these, not unsent typing. */
  private applied: Filters = NO_FILTERS;
  private generation = 0; private first = true;

  constructor() {
    this.restoreFromUrl();
    inject(DestroyRef).onDestroy(() => this.generation++);
    // Payments belong to one company: a switch drops filters, page and the open editor (sort and page size stay).
    effect(() => { this.company.current(); untracked(() => {
      if (this.first) { this.first = false; this.search(false); }
      else { this.editor.set(null); this.reset(); }
    }); });
  }
  hasUnsavedChanges(): boolean { return this.editorComponent?.dirty() ?? false; }
  statusKey(value: string): string { return `fi.purchasePayment.state.${value.toLowerCase()}`; }
  tag(value: PurchasePaymentStatus): DocumentStatus { return TAG[value] ?? 'Draft'; }
  label(code: string | null, name: string | null, id: number): string { return code ? `${code} · ${name ?? ''}` : `#${id}`; }
  money(value: string): string { return formatDecimalText(value, 'en-US'); }
  openCreate(): void { if (this.canCreate) { this.deletedNo.set(null); this.editor.set({ id: null }); this.updateUrl(); } }
  paymentHref(id: number): string {
    if (!this.route || !this.router) return `?payment=${id}`;
    const tree = this.router.createUrlTree([], { relativeTo: this.route, queryParams: this.urlParams(id) });
    const url = this.router.serializeUrl(tree);
    return this.locationStrategy?.prepareExternalUrl(url) ?? url;
  }
  onOpenClick(event: MouseEvent, id: number): void {
    if (event.button !== 0 || event.ctrlKey || event.metaKey || event.shiftKey || event.altKey) return;
    event.preventDefault(); this.openDetail(id);
  }
  openDetail(id: number): void { this.deletedNo.set(null); this.editor.set({ id }); this.updateUrl(); }
  closeDetail(): void { this.editor.set(null); this.updateUrl(); }
  reset(): void { this.keyword = ''; this.status = ''; this.from = ''; this.to = ''; this.unappliedOnly = false; this.search(); }
  search(resetPage = true): void {
    this.rangeInvalid.set(!!this.from && !!this.to && this.from > this.to);
    if (this.rangeInvalid()) return;
    this.keyword = this.keyword.trim();
    this.applied = { keyword: this.keyword, status: this.status, from: this.from, to: this.to, unappliedOnly: this.unappliedOnly };
    this.filtered.set(Object.values(this.applied).some(value => value !== '' && value !== false));
    if (resetPage) this.page.set(1);
    this.updateUrl(); this.load();
  }
  onQuery(query: NzTableQueryParams): void {
    const next = nextTableState(query, { page: this.page(), pageSize: this.pageSize(), sort: this.sort() }, SORTS, DEFAULT_SORT);
    if (!next) return;
    this.page.set(next.page); this.pageSize.set(next.pageSize); this.sort.set(next.sort);
    this.updateUrl(); this.load();
  }
  load(): void {
    const current = ++this.generation;
    this.loading.set(true); this.error.set(null); this.traceId.set(null); this.listFailed.set(false);
    this.mapState.set(this.canViewMap ? 'loading' : 'hidden');
    this.api.list({ ...this.applied, page: this.page(), pageSize: this.pageSize(), sort: this.sort() }).subscribe({
      next: result => { if (current !== this.generation) return;
        // A shared link past the last page shows page 1 instead of an empty table that hides saved payments.
        if (!result.items.length && result.totalCount > 0 && this.page() > 1) { this.page.set(1); this.updateUrl(); this.load(); return; }
        this.rows.set(result.items); this.total.set(result.totalCount); this.loading.set(false); },
      error: e => { if (current !== this.generation) return; this.error.set(this.api.errorKey(e)); this.traceId.set(apiErrorTraceId(e));
        this.listFailed.set(true); this.rows.set([]); this.total.set(0); this.loading.set(false); },
    });
    if (this.canViewMap) this.maps.get().subscribe({
      next: map => { if (current !== this.generation) return;
        this.mapState.set(!map.configured ? 'missing'
          : PAYMENT_MAP_FIELDS.some(field => paymentAccountUnusable(paymentMappedAccount(map, field))) ? 'unusable' : 'ready'); },
      error: () => { if (current === this.generation) this.mapState.set('unavailable'); },
    });
  }

  /** Shared or returned-to links restore the query; anything invalid silently falls back to the default. */
  private restoreFromUrl(): void {
    const params = this.route?.snapshot.queryParamMap;
    if (!params) return;
    const keyword = (params.get('keyword') ?? '').trim();
    this.keyword = keyword.length <= KEYWORD_MAX ? keyword : '';
    const status = params.get('status') ?? '';
    this.status = (this.statuses as readonly string[]).includes(status) ? status : '';
    const from = params.get('from') ?? '', to = params.get('to') ?? '';
    this.from = validIsoDate(from) ? from : '';
    this.to = validIsoDate(to) ? to : '';
    if (this.from && this.to && this.from > this.to) { this.from = ''; this.to = ''; }
    this.unappliedOnly = params.get('unappliedOnly') === 'true';
    const page = Number(params.get('page'));
    if (Number.isSafeInteger(page) && page > 0 && page <= 100_000) this.page.set(page);
    const pageSize = Number(params.get('pageSize'));
    if (PAGE_SIZE_OPTIONS.some(value => value === pageSize)) this.pageSize.set(pageSize);
    const sort = params.get('sort') ?? '';
    if ((SORTS as readonly string[]).includes(sort.replace(/^-/, ''))) this.sort.set(sort);
    const id = paymentId(params.get('payment'));
    if (id !== null) this.editor.set({ id });
  }

  /** Replaces the URL query with the applied filters, page and sort; defaults are omitted. */
  private updateUrl(): void {
    if (!this.route || !this.router) return;
    void this.router.navigate([], { relativeTo: this.route, replaceUrl: true, queryParams: this.urlParams(this.editor()?.id ?? null) });
  }
  private urlParams(payment: number | null): Record<string, string | number | boolean | null> {
    const a = this.applied;
    return {
      keyword: a.keyword || null, status: a.status || null, from: a.from || null, to: a.to || null,
      unappliedOnly: a.unappliedOnly || null,
      page: this.page() > 1 ? this.page() : null, pageSize: this.pageSize() !== 20 ? this.pageSize() : null,
      sort: this.sort() !== DEFAULT_SORT ? this.sort() : null, payment,
    };
  }
}
