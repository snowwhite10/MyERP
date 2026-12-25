import { LocationStrategy } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, DestroyRef, effect, inject, signal, untracked } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { TranslatePipe } from '@ngx-translate/core';
import { Observable } from 'rxjs';
import { NzAlertModule } from 'ng-zorro-antd/alert';
import { NzButtonModule } from 'ng-zorro-antd/button';
import { NzInputModule } from 'ng-zorro-antd/input';
import { NzTableModule, NzTableQueryParams } from 'ng-zorro-antd/table';
import { HasPermissionDirective } from '../../core/auth/has-permission.directive';
import { CompanyContextService } from '../../core/company/company-context.service';
import { apiErrorTraceId } from '../../core/http/api-error';
import { ApiErrorDisplay } from '../../shared/api-error-display';
import { validIsoDate } from '../../shared/date';
import { formatDecimalText } from '../../shared/decimal-text';
import { ErpDialogService } from '../../shared/dialogs/dialog.service';
import { nextTableState, PAGE_SIZE_OPTIONS, sortOrderOf } from '../../shared/list-page/table-query';
import { DocumentStatus, StatusTag } from '../../shared/status-tag/status-tag';
import {
  PAYMENT_SETTLEMENT_STATUSES, PaymentSettlementDetail, PaymentSettlementLine, PaymentSettlementLineError, paymentSettlementLineErrors,
  paymentSettlementLineReasonKey, PaymentSettlementService, PaymentSettlementStatus, PaymentSettlementSummary,
} from './payment-settlement.service';

type Notice = { type: 'success' | 'warning' | 'info'; key: string; params: Record<string, string> };
/** One payable reduced by a posting that SYS approved at once: what was applied and what is still open. */
type Reduction = { payableId: number; amount: string; open: string };

const TAG_STATUS: Record<PaymentSettlementStatus, DocumentStatus> = {
  Draft: 'Draft', Pending: 'Submitted', Rejected: 'Rejected', Approved: 'Approved', Posted: 'Posted',
};
/** Server sort fields (PurchasePaymentQueryService.SettlementSortFields) and the server default. */
const SORTS = ['businessDate', 'documentNo', 'totalAmount'] as const;
const DEFAULT_SORT = '-businessDate';
const KEYWORD_MAX = 50;
const SETTLEMENT_ID = /^[1-9]\d{0,15}$/;
function settlementId(value: string | null): number | null {
  const text = (value ?? '').trim();
  if (!SETTLEMENT_ID.test(text)) return null;
  const id = Number(text);
  return Number.isSafeInteger(id) ? id : null;
}
interface Filters { keyword: string; status: string; from: string; to: string }
const NO_FILTERS: Filters = { keyword: '', status: '', from: '', to: '' };

/**
 * Purchase payment write-offs (interface 6.10, WU-FI-006c2, REQ_F4116.6.1): list with keyword / status / date filters,
 * paging and sorting, read-only detail with the allocation lines and the Draft / Rejected / Pending actions the API allows.
 * Only a posted write-off reduces payables and the payment's unapplied amount: an immediate approval lists each payable's
 * actual reduction and open amount after it; a refused submit names every bad line and its reason. Draft / Rejected rows
 * link to the allocation form (interface 6.11), which returns here with what it saved. Filters, page, size, sort and the open
 * detail live in the URL (WU-FI-006c5b, same rules as 6.7) so a link restores the same view.
 */
@Component({
  selector: 'erp-payment-settlement-page',
  imports: [FormsModule, RouterLink, TranslatePipe, NzAlertModule, NzButtonModule, NzInputModule, NzTableModule,
    HasPermissionDirective, ApiErrorDisplay, StatusTag],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <section class="settlements">
      <header><h1>{{ 'fi.paymentSettlement.title' | translate }}</h1>
        <a nz-button nzType="primary" routerLink="new" *erpHasPermission="'AP.SETTLEMENT.CREATE'" data-testid="fi-pset-new">{{ 'fi.paymentSettlement.new' | translate }}</a></header>
      <p class="hint">{{ 'fi.paymentSettlement.intro' | translate }}</p>
      <form class="filters" (ngSubmit)="search()" data-testid="fi-pset-filters">
        <input nz-input type="search" name="keyword" autocomplete="off" spellcheck="false" [(ngModel)]="keyword" maxlength="50" data-testid="fi-pset-keyword"
          [placeholder]="'fi.paymentSettlement.keywordHint' | translate" [attr.aria-label]="'fi.paymentSettlement.keyword' | translate" />
        <label>{{ 'fi.paymentSettlement.status' | translate }}
          <select name="status" [(ngModel)]="status" data-testid="fi-pset-status-filter">
            <option value="">{{ 'fi.paymentSettlement.allStatuses' | translate }}</option>
            @for (value of statuses; track value) { <option [value]="value">{{ statusLabel(value) | translate }}</option> }
          </select></label>
        <label>{{ 'fi.paymentSettlement.from' | translate }} <input type="date" name="from" [(ngModel)]="from" data-testid="fi-pset-from" /></label>
        <label>{{ 'fi.paymentSettlement.to' | translate }} <input type="date" name="to" [(ngModel)]="to" data-testid="fi-pset-to" /></label>
        <div class="filter-actions">
          <button nz-button nzType="primary" type="submit" data-testid="fi-pset-search">{{ 'fi.paymentSettlement.search' | translate }}</button>
          <button nz-button type="button" data-testid="fi-pset-reset" (click)="reset()">{{ 'fi.paymentSettlement.reset' | translate }}</button>
        </div>
      </form>
      @if (rangeInvalid()) { <p class="field-error" role="alert" data-testid="fi-pset-range-error">{{ 'fi.paymentSettlement.rangeInvalid' | translate }}</p> }
      <div class="live" role="status" aria-live="polite">@if (notice(); as message) { <nz-alert [nzType]="message.type" nzShowIcon nzCloseable
        data-testid="fi-pset-notice" [attr.data-type]="message.type" [nzMessage]="message.key | translate: message.params" (nzOnClose)="closeNotice()" /> }</div>
      @if (reductions().length) {
        <ul class="reductions" data-testid="fi-pset-reductions" [attr.aria-label]="'fi.paymentSettlement.reductionsTitle' | translate">
          @for (r of reductions(); track r.payableId) {
            <li [attr.data-testid]="'fi-pset-reduction-' + r.payableId">{{ 'fi.paymentSettlement.reduction' | translate: { payable: r.payableId, amount: money(r.amount), open: money(r.open) } }}</li>
          }
        </ul>
      }
      @if (error()) {
        <erp-api-error-display data-testid="fi-pset-error" [messageKey]="error()!" [traceId]="traceId()" />
        @if (lineErrors().length) {
          <ul class="line-errors" role="alert" data-testid="fi-pset-line-errors" [attr.aria-label]="'fi.paymentSettlement.lineErrorsTitle' | translate">
            @for (e of lineErrors(); track $index) {
              <li [attr.data-testid]="'fi-pset-line-error-' + e.line">{{ 'fi.paymentSettlement.lineError' | translate: { line: e.line, payable: payableErrorRef(e.payableId) } }}{{ lineReason(e.reason) | translate }}</li>
            }
          </ul>
        }
      }
      @if (rows().length) { <p class="scroll-hint" data-testid="fi-pset-scroll-hint">{{ 'fi.paymentSettlement.scrollHint' | translate }}</p> }
      <div class="table-scroll"><nz-table #table [nzData]="rows()" [nzLoading]="loading()" [nzFrontPagination]="false" [nzTotal]="total()"
        [nzPageIndex]="page()" [nzPageSize]="pageSize()" [nzShowSizeChanger]="true" [nzPageSizeOptions]="pageSizeOptions" (nzQueryParams)="onQuery($event)"
        [nzNoResult]="(listFailed() ? 'fi.paymentSettlement.loadFailed' : filtered() ? 'fi.paymentSettlement.searchEmpty' : 'fi.paymentSettlement.empty') | translate"
        data-testid="fi-pset-table">
        <thead><tr>
          <th nzColumnKey="documentNo" [nzSortFn]="true" [nzSortOrder]="sortOrderOf(sort(), 'documentNo')">{{ 'fi.paymentSettlement.documentNo' | translate }}</th>
          <th nzColumnKey="businessDate" [nzSortFn]="true" [nzSortOrder]="sortOrderOf(sort(), 'businessDate')">{{ 'fi.paymentSettlement.businessDate' | translate }}</th>
          <th class="supplier-col">{{ 'fi.paymentSettlement.supplier' | translate }}</th>
          <th>{{ 'fi.paymentSettlement.payment' | translate }}</th>
          <th nzAlign="right">{{ 'fi.paymentSettlement.lineCount' | translate }}</th>
          <th nzColumnKey="totalAmount" [nzSortFn]="true" [nzSortOrder]="sortOrderOf(sort(), 'totalAmount')" nzAlign="right">{{ 'fi.paymentSettlement.totalAmount' | translate }}</th>
          <th>{{ 'fi.paymentSettlement.actions' | translate }}</th>
          <th>{{ 'fi.paymentSettlement.status' | translate }}</th>
          <th>{{ 'fi.paymentSettlement.journal' | translate }}</th>
        </tr></thead>
        <tbody>@for (row of table.data; track row.id) {
          <tr [attr.data-testid]="'fi-pset-row-' + row.id">
            <td><a class="doc-link" [attr.href]="settlementHref(row.id)" (click)="onOpenClick($event, row.id)" translate="no"
              [attr.data-testid]="'fi-pset-view-' + row.id">{{ row.documentNo }}</a></td>
            <td class="date">{{ row.businessDate }}</td>
            <td class="supplier-col">{{ partyLabel(row.supplierCode, row.supplierName, row.supplierId) }}</td>
            <td class="doc" [attr.data-testid]="'fi-pset-payment-' + row.id">{{ row.paymentDocumentNo ?? '#' + row.paymentId }}</td>
            <td class="count">{{ row.lineCount }}</td>
            <td class="num" [attr.data-testid]="'fi-pset-total-' + row.id"><span class="amt">{{ money(row.totalAmount) }}</span> {{ row.currency }}</td>
            <td class="actions">
              @if (row.status === 'Draft' || row.status === 'Rejected') {
                <a nz-button nzType="link" *erpHasPermission="'AP.SETTLEMENT.EDIT'" [routerLink]="[row.id, 'edit']" [attr.data-testid]="'fi-pset-edit-' + row.id">{{ 'fi.paymentSettlement.edit' | translate }}</a>
                <button nz-button nzType="link" type="button" *erpHasPermission="'AP.SETTLEMENT.SUBMIT'" [disabled]="busy()" [attr.data-testid]="'fi-pset-submit-' + row.id" (click)="submit(row)">{{ 'fi.paymentSettlement.submit' | translate }}</button>
              }
              @if (row.status === 'Pending') {
                <button nz-button nzType="link" type="button" *erpHasPermission="'AP.SETTLEMENT.SUBMIT'" [disabled]="busy()" [attr.data-testid]="'fi-pset-withdraw-' + row.id" (click)="withdraw(row)">{{ 'fi.paymentSettlement.withdraw' | translate }}</button>
              }
              @if (row.status === 'Draft' || row.status === 'Rejected') {
                <button nz-button nzType="link" nzDanger type="button" *erpHasPermission="'AP.SETTLEMENT.DELETE'" [disabled]="busy()" [attr.data-testid]="'fi-pset-delete-' + row.id" (click)="remove(row)">{{ 'fi.paymentSettlement.delete' | translate }}</button>
              }
            </td>
            <td><erp-status-tag [status]="tagStatus(row.status)" [labelKey]="statusLabel(row.status)" [testId]="'fi-pset-status-' + row.id" /></td>
            <td class="doc" [attr.data-testid]="'fi-pset-journal-' + row.id">{{ row.journalId !== null ? '#' + row.journalId : ('fi.paymentSettlement.notPosted' | translate) }}</td>
          </tr>
        }</tbody>
      </nz-table></div>
      @if (detail(); as d) {
        <section class="detail" data-testid="fi-pset-detail" [attr.aria-label]="d.documentNo">
          <header><h2>{{ d.documentNo }} <erp-status-tag [status]="tagStatus(d.status)" [labelKey]="statusLabel(d.status)" testId="fi-pset-detail-status" /></h2>
            <button nz-button type="button" data-testid="fi-pset-detail-close" (click)="closeDetail()">{{ 'fi.paymentSettlement.close' | translate }}</button></header>
          <p class="state-hint" data-testid="fi-pset-state-hint">{{ stateHint(d.status) | translate }}</p>
          <dl>
            <dt>{{ 'fi.paymentSettlement.supplier' | translate }}</dt><dd>{{ partyLabel(d.supplierCode, d.supplierName, d.supplierId) }}</dd>
            <dt>{{ 'fi.paymentSettlement.businessDate' | translate }}</dt><dd>{{ d.businessDate }}</dd>
            <dt>{{ 'fi.paymentSettlement.payment' | translate }}</dt><dd class="ref">{{ d.paymentDocumentNo ?? '#' + d.paymentId }}</dd>
            <dt>{{ 'fi.paymentSettlement.paymentUnapplied' | translate }}</dt><dd data-testid="fi-pset-detail-unapplied">{{ d.paymentUnappliedAmount !== null ? money(d.paymentUnappliedAmount) + ' ' + d.currency : ('fi.paymentSettlement.paymentNotPosted' | translate) }}</dd>
            <dt>{{ 'fi.paymentSettlement.totalAmount' | translate }}</dt><dd data-testid="fi-pset-detail-total">{{ money(d.totalAmount) }} {{ d.currency }}</dd>
            <dt>{{ 'fi.paymentSettlement.journal' | translate }}</dt><dd data-testid="fi-pset-detail-journal">@if (d.status !== 'Posted') { {{ 'fi.paymentSettlement.notPosted' | translate }} }
              @else if (detailJournal() !== null) { #{{ detailJournal() }} } @else { — }</dd>
            <dt>{{ 'fi.paymentSettlement.remark' | translate }}</dt><dd class="ref">{{ d.remark || '—' }}</dd>
          </dl>
          <div class="lines-wrap">
            <table class="lines" data-testid="fi-pset-detail-lines">
              <caption>{{ 'fi.paymentSettlement.linesCaption' | translate }}</caption>
              <thead><tr>
                <th scope="col">{{ 'fi.paymentSettlement.lineNo' | translate }}</th>
                <th scope="col">{{ 'fi.paymentSettlement.payable' | translate }}</th>
                <th scope="col" class="num">{{ 'fi.paymentSettlement.lineAmount' | translate }}</th>
                <th scope="col" class="num">{{ 'fi.paymentSettlement.openNow' | translate }}</th>
              </tr></thead>
              <tbody>@for (line of d.lines; track line.lineNo) {
                <tr [attr.data-testid]="'fi-pset-line-' + line.lineNo">
                  <td class="count">{{ line.lineNo }}</td>
                  <td translate="no">{{ payableLabel(line) }}</td>
                  <td class="num" [attr.data-testid]="'fi-pset-line-amount-' + line.lineNo">{{ money(line.amount) }}</td>
                  <td class="num" [attr.data-testid]="'fi-pset-line-open-' + line.lineNo">{{ money(line.payableOpenAmount) }}</td>
                </tr>
              }</tbody>
            </table>
          </div>
          <p class="muted">{{ (d.status === 'Posted' ? 'fi.paymentSettlement.openNowPostedHint' : 'fi.paymentSettlement.openNowHint') | translate }}</p>
        </section>
      }
    </section>`,
  styles: `:host{display:block;min-width:0}.live{display:contents}.settlements{display:grid;gap:16px;color:var(--erp-color-text);min-width:0}header{display:flex;gap:8px;align-items:center;justify-content:space-between;flex-wrap:wrap}h1,h2{margin:0}h1{font-size:20px}h2{font-size:16px;display:flex;gap:8px;align-items:center}.hint,.scroll-hint,.muted,.state-hint{margin:0;color:var(--erp-color-text-secondary)}.scroll-hint{display:none}@media(max-width:1500px){.scroll-hint{display:block}}.muted{font-size:12px}.filters{display:flex;gap:8px;align-items:center;flex-wrap:wrap}.filters input[type=search]{max-width:260px}.filters label{display:flex;gap:4px;align-items:center}.filter-actions{display:flex;align-items:center;gap:8px;flex:0 0 auto}.filters select,.filters input[type=date]{background-color:var(--erp-color-bg-container);color:var(--erp-color-text);border:1px solid var(--erp-color-border);border-radius:4px}.field-error{margin:0;color:var(--erp-color-error-text)}.line-errors{margin:0;padding-left:20px;color:var(--erp-color-error-text)}.reductions{margin:0;padding-left:20px;font-variant-numeric:tabular-nums}.num{text-align:right;font-variant-numeric:tabular-nums;overflow-wrap:anywhere;min-width:96px}.count{text-align:right;font-variant-numeric:tabular-nums}.ref{overflow-wrap:anywhere}.date,.doc,.amt{white-space:nowrap}.actions{min-width:160px}.actions button,.actions a{padding:0 4px}.table-scroll{min-width:0;overflow-x:auto;overscroll-behavior-inline:contain}.table-scroll th,.table-scroll .num{white-space:nowrap}.table-scroll ::ng-deep .ant-table-pagination.ant-pagination{position:sticky;left:0;width:fit-content;max-width:100%;justify-content:flex-start}.supplier-col{min-width:15em;overflow-wrap:anywhere}.doc-link{color:var(--erp-color-primary);text-decoration:underline;cursor:pointer;white-space:nowrap}.doc-link:hover{filter:brightness(.8)}.detail{display:grid;gap:12px;padding:16px;border:1px solid var(--erp-color-border);border-radius:8px;background:var(--erp-color-bg-container);min-width:0}.detail dl{display:grid;grid-template-columns:minmax(120px,180px) 1fr;gap:8px;margin:0}.detail dt{font-weight:600}.detail dd{margin:0;min-width:0}.lines-wrap{overflow-x:auto;min-width:0}.lines{width:100%;border-collapse:collapse}.lines caption{caption-side:top;text-align:left;font-weight:600;padding-bottom:4px;color:var(--erp-color-text)}.lines th,.lines td{padding:6px 8px;border-bottom:1px solid var(--erp-color-border)}.lines th{font-weight:600;text-align:left}.lines th.num{text-align:right}a:focus-visible,button:focus-visible,input:focus-visible,select:focus-visible{outline:2px solid var(--erp-color-primary);outline-offset:2px}@media (max-width:600px){.detail dl{grid-template-columns:1fr}}`,
})
export class PaymentSettlementPage {
  payableLabel(line: PaymentSettlementLine): string { return line.sourceDocumentNo || `#${line.payableId}`; }
  payableErrorRef(payableId: number): string {
    const line = this.detail()?.lines.find(item => item.payableId === payableId);
    return line ? this.payableLabel(line) : this.errorLineLabels()[payableId] || `#${payableId}`;
  }
  private readonly api = inject(PaymentSettlementService);
  private readonly company = inject(CompanyContextService);
  private readonly dialogs = inject(ErpDialogService);
  private readonly route = inject(ActivatedRoute, { optional: true });
  private readonly router = inject(Router, { optional: true });
  private readonly locationStrategy = inject(LocationStrategy, { optional: true });
  readonly pageSizeOptions = [...PAGE_SIZE_OPTIONS];
  readonly sortOrderOf = sortOrderOf;
  readonly statuses = PAYMENT_SETTLEMENT_STATUSES;
  readonly rows = signal<PaymentSettlementSummary[]>([]);
  /** ID of the write-off whose detail is open (or loading); written to the URL as `settlement`. */
  readonly openId = signal<number | null>(null);
  readonly detail = signal<PaymentSettlementDetail | null>(null);
  /**
   * Journal of the open write-off, from its list row (the detail API has no journal). Null when the row is not on the current
   * page (a shared link): a Posted detail then shows "—" rather than claiming it is not posted.
   */
  readonly detailJournal = computed(() => {
    const id = this.detail()?.id;
    return id === undefined ? null : this.rows().find(row => row.id === id)?.journalId ?? null;
  });
  readonly total = signal(0); readonly page = signal(1); readonly pageSize = signal(20); readonly sort = signal(DEFAULT_SORT);
  readonly loading = signal(false); readonly busy = signal(false);
  readonly error = signal<string | null>(null); readonly traceId = signal<string | null>(null);
  readonly lineErrors = signal<PaymentSettlementLineError[]>([]);
  readonly errorLineLabels = signal<Record<number, string>>({});
  readonly notice = signal<Notice | null>(null);
  readonly reductions = signal<Reduction[]>([]);
  readonly filtered = signal(false); readonly rangeInvalid = signal(false);
  readonly listFailed = signal(false);
  keyword = ''; status = ''; from = ''; to = '';
  /** Filters of the last accepted search: paging, sorting, reloads and the URL use these, not unsent typing. */
  private applied: Filters = NO_FILTERS;
  private generation = 0; private detailGeneration = 0; private first = true;

  constructor() {
    // The form returns here with what it saved (a Draft: nothing applied yet); shown once, cleared by a company switch.
    const saved = this.router?.currentNavigation()?.extras.state?.['paymentSettlementSaved'] as
      { no: string; created: boolean; total: string; currency: string; count: number } | undefined;
    let arrival: Notice | null = saved?.no ? { type: 'success', key: saved.created ? 'fi.paymentSettlement.notice.created'
      : 'fi.paymentSettlement.notice.updated', params: { no: saved.no, amount: this.money(String(saved.total)),
        currency: saved.currency, count: String(saved.count) } } : null;
    const linked = this.restoreFromUrl();
    inject(DestroyRef).onDestroy(() => { this.generation++; this.detailGeneration++; });
    // Write-offs belong to one company: a switch drops filters, page and the open detail (sort and page size stay).
    effect(() => {
      this.company.current();
      untracked(() => {
        this.reductions.set([]); this.notice.set(arrival); arrival = null;
        if (this.first) {
          this.first = false; this.search(false);
          if (linked !== null) this.openDetail(linked, true);
        } else { this.dropDetail(); this.reset(); }
      });
    });
  }

  tagStatus(status: PaymentSettlementStatus): DocumentStatus { return TAG_STATUS[status] ?? 'Draft'; }
  statusLabel(status: PaymentSettlementStatus | string): string { return `fi.paymentSettlement.state.${status.toLowerCase()}`; }
  stateHint(status: PaymentSettlementStatus): string { return `fi.paymentSettlement.stateHint.${status.toLowerCase()}`; }
  lineReason(reason: string): string { return paymentSettlementLineReasonKey(reason); }
  partyLabel(code: string | null, name: string | null, id: number): string { return code ? `${code} · ${name ?? ''}` : `#${id}`; }
  money(value: string): string { return formatDecimalText(value, 'en-US'); }
  closeNotice(): void { this.notice.set(null); this.reductions.set([]); }

  /** Link of a write-off detail with the current query, so it can be opened in a new tab or shared. */
  settlementHref(id: number): string {
    if (!this.route || !this.router) return `?settlement=${id}`;
    const tree = this.router.createUrlTree([], { relativeTo: this.route, queryParams: this.urlParams(id) });
    const url = this.router.serializeUrl(tree);
    return this.locationStrategy?.prepareExternalUrl(url) ?? url;
  }
  /** A plain left click opens the detail in place; modified clicks keep the browser's own link behaviour. */
  onOpenClick(event: MouseEvent, id: number): void {
    if (event.button !== 0 || event.ctrlKey || event.metaKey || event.shiftKey || event.altKey) return;
    event.preventDefault(); this.openDetail(id);
  }
  /** Reads one write-off; a failed link (deleted, other company) names the reason and leaves the list as it is. */
  openDetail(id: number, fromLink = false): void {
    const current = ++this.detailGeneration;
    this.openId.set(id); this.updateUrl();
    this.api.get(id).subscribe({
      next: d => { if (current === this.detailGeneration) this.detail.set(d); },
      error: e => {
        if (current !== this.detailGeneration) return;
        this.dropDetail(); this.updateUrl();
        if (!fromLink) this.load();
        this.fail(e);
      },
    });
  }
  closeDetail(): void { this.dropDetail(); this.updateUrl(); }

  reset(): void { this.keyword = ''; this.status = ''; this.from = ''; this.to = ''; this.search(); }
  search(resetPage = true): void {
    this.rangeInvalid.set(!!this.from && !!this.to && this.from > this.to);
    if (this.rangeInvalid()) return;
    this.keyword = this.keyword.trim();
    this.applied = { keyword: this.keyword, status: this.status, from: this.from, to: this.to };
    this.filtered.set(Object.values(this.applied).some(value => value !== ''));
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
    const current = ++this.generation; this.loading.set(true); this.clearError(); this.listFailed.set(false);
    this.api.list({ ...this.applied, page: this.page(), pageSize: this.pageSize(), sort: this.sort() }).subscribe({
      next: result => { if (current !== this.generation) return;
        // A shared link past the last page shows page 1 instead of an empty table that hides saved write-offs.
        if (!result.items.length && result.totalCount > 0 && this.page() > 1) { this.page.set(1); this.updateUrl(); this.load(); return; }
        this.rows.set(result.items); this.total.set(result.totalCount); this.loading.set(false); },
      error: e => { if (current !== this.generation) return; this.fail(e); this.listFailed.set(true); this.rows.set([]); this.total.set(0); this.loading.set(false); },
    });
  }
  submit(row: PaymentSettlementSummary): void {
    this.act(row, this.api.submit(row.id, row.version), (result): Notice => {
      if (result.status === 'Posted' && result.posting) {
        const posting = result.posting;
        this.reductions.set(posting.allocations.map(a => ({ payableId: a.payableId, amount: a.amount, open: a.payableOpenBaseAmount })));
        return { type: 'success', key: 'fi.paymentSettlement.notice.posted', params: { no: result.documentNo,
          amount: this.money(posting.totalAmount), currency: posting.baseCurrency || row.currency, count: String(posting.allocations.length),
          payment: row.paymentDocumentNo ?? `#${row.paymentId}`, unapplied: this.money(posting.paymentUnappliedAmount),
          journal: String(posting.journalId) } };
      }
      return { type: 'success', key: 'fi.paymentSettlement.notice.submitted', params: { no: result.documentNo } };
    });
  }
  withdraw(row: PaymentSettlementSummary): void {
    this.act(row, this.api.withdraw(row.id, row.version),
      (result): Notice => ({ type: 'success', key: 'fi.paymentSettlement.notice.withdrawn', params: { no: result.documentNo } }));
  }
  remove(row: PaymentSettlementSummary): void {
    if (this.busy()) return;
    this.dialogs.confirm({ titleKey: 'fi.paymentSettlement.confirmDelete', params: { no: row.documentNo }, danger: true,
      okKey: 'fi.paymentSettlement.delete' }).subscribe(confirmed => {
      if (!confirmed) return;
      this.act(row, this.api.remove(row.id, row.version),
        (): Notice => ({ type: 'success', key: 'fi.paymentSettlement.notice.deleted', params: { no: row.documentNo } }));
    });
  }

  private act<T>(row: PaymentSettlementSummary, request: Observable<T>, notice: (result: T) => Notice): void {
    if (this.busy()) return;
    this.busy.set(true); this.notice.set(null); this.reductions.set([]); this.clearError();
    const current = this.generation;
    request.subscribe({
      next: result => {
        this.busy.set(false);
        if (current !== this.generation) return;
        this.notice.set(notice(result));
        if (this.openId() === row.id) this.closeDetail();
        this.load();
      },
      error: e => {
        this.busy.set(false);
        if (current !== this.generation) return;
        // The row may be stale (409 / 422 / 404): show the reason (and every refused line), then the current saved state.
        this.load(); this.fail(e);
        if (this.openId() === row.id) this.closeDetail();
        if (this.lineErrors().length) {
          const labelGeneration = this.generation;
          this.api.get(row.id).subscribe({
            next: detail => {
              if (labelGeneration !== this.generation) return;
              this.errorLineLabels.set(Object.fromEntries(detail.lines
                .filter(line => !!line.sourceDocumentNo).map(line => [line.payableId, line.sourceDocumentNo!])));
            }, error: () => undefined,
          });
        }
      },
    });
  }
  private dropDetail(): void { this.detailGeneration++; this.openId.set(null); this.detail.set(null); }

  /** Shared or returned-to links restore the query; anything invalid silently falls back to the default. Returns the linked ID. */
  private restoreFromUrl(): number | null {
    const params = this.route?.snapshot.queryParamMap;
    if (!params) return null;
    const keyword = (params.get('keyword') ?? '').trim();
    this.keyword = keyword.length <= KEYWORD_MAX ? keyword : '';
    const status = params.get('status') ?? '';
    this.status = (this.statuses as readonly string[]).includes(status) ? status : '';
    const from = params.get('from') ?? '', to = params.get('to') ?? '';
    this.from = validIsoDate(from) ? from : '';
    this.to = validIsoDate(to) ? to : '';
    if (this.from && this.to && this.from > this.to) { this.from = ''; this.to = ''; }
    const page = Number(params.get('page'));
    if (Number.isSafeInteger(page) && page > 0 && page <= 100_000) this.page.set(page);
    const pageSize = Number(params.get('pageSize'));
    if (PAGE_SIZE_OPTIONS.some(value => value === pageSize)) this.pageSize.set(pageSize);
    const sort = params.get('sort') ?? '';
    if ((SORTS as readonly string[]).includes(sort.replace(/^-/, ''))) this.sort.set(sort);
    return settlementId(params.get('settlement'));
  }
  /** Replaces the URL query with the applied filters, page, sort and open write-off; defaults are omitted. */
  private updateUrl(): void {
    if (!this.route || !this.router) return;
    void this.router.navigate([], { relativeTo: this.route, replaceUrl: true, queryParams: this.urlParams(this.openId()) });
  }
  private urlParams(settlement: number | null): Record<string, string | number | null> {
    const a = this.applied;
    return {
      keyword: a.keyword || null, status: a.status || null, from: a.from || null, to: a.to || null,
      page: this.page() > 1 ? this.page() : null, pageSize: this.pageSize() !== 20 ? this.pageSize() : null,
      sort: this.sort() !== DEFAULT_SORT ? this.sort() : null, settlement,
    };
  }
  private clearError(): void { this.error.set(null); this.traceId.set(null); this.lineErrors.set([]); this.errorLineLabels.set({}); }
  private fail(error: unknown): void {
    this.error.set(this.api.errorKey(error)); this.traceId.set(apiErrorTraceId(error)); this.lineErrors.set(paymentSettlementLineErrors(error));
  }
}
