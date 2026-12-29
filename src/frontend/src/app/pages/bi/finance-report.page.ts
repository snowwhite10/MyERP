import { HttpErrorResponse } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, computed, effect, inject, signal, untracked } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute } from '@angular/router';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { NzAlertModule } from 'ng-zorro-antd/alert';
import { NzButtonModule } from 'ng-zorro-antd/button';
import { NzTableModule } from 'ng-zorro-antd/table';
import { Observable, Subscription } from 'rxjs';
import { PermissionService } from '../../core/auth/permission.service';
import { CompanyContextService } from '../../core/company/company-context.service';
import { apiErrorKey, apiErrorTraceId, PERMISSION_DENIED_ERROR_KEY } from '../../core/http/api-error';
import { LanguageService } from '../../core/i18n/language.service';
import { validIsoDate } from '../../shared/date';
import { formatDecimalText } from '../../shared/decimal-text';
import { ErpDialogService } from '../../shared/dialogs/dialog.service';
import { saveBlob } from '../../shared/export/csv-export';
import { BusinessPartner } from '../../modules/md/business-partner.service';
import { CustomerService } from '../../modules/md/customer.service';
import { SupplierService } from '../../modules/md/supplier.service';
import { statementRangeDays } from './statement-page.base';
import {
  ArApDetailRow, checkFinanceExport, FINANCE_REPORT_PAGE_SIZE, financeExportFileName, FinanceReportCriteria, FinanceReportKind,
  FinanceReportResult, FinanceReportService, otherKindName,
} from './finance-report.service';

type Picked = { id: number; code: string; name: string };
type Failure = { key: string; trace: string | null; rerun: boolean };

const K = 'layout.financeReport';

/** VIEW／EXPORT grants per report (ADR-275); the backend rechecks both on every call. */
export const FINANCE_REPORT_PERMISSIONS: Readonly<Record<FinanceReportKind, { view: string; export: string }>> = {
  'ar-details': { view: 'AR.DETAIL.VIEW', export: 'AR.DETAIL.EXPORT' },
  'ap-details': { view: 'AP.DETAIL.VIEW', export: 'AP.DETAIL.EXPORT' },
  'other-income-expenses': { view: 'GL.OTHER_REPORT.VIEW', export: 'GL.OTHER_REPORT.EXPORT' },
};

const TITLES: Readonly<Record<FinanceReportKind, string>> = {
  'ar-details': `${K}.titles.ar`, 'ap-details': `${K}.titles.ap`, 'other-income-expenses': `${K}.titles.other`,
};
const DESCRIPTIONS: Readonly<Record<FinanceReportKind, string>> = {
  'ar-details': `${K}.descriptions.ar`, 'ap-details': `${K}.descriptions.ap`, 'other-income-expenses': `${K}.descriptions.other`,
};
const OTHER_KINDS: Readonly<Record<string, string>> = {
  OtherCollection: `${K}.kinds.income`, OtherPayment: `${K}.kinds.expense`,
  Reversal: `${K}.kinds.reversal`, Compensation: `${K}.kinds.compensation`,
};
/** Source documents FI puts behind a receivable or payable, keyed by module／type. */
const SOURCES: Readonly<Record<string, string>> = {
  'SD/Invoice': `${K}.sources.salesInvoice`, 'PUR/PurchaseInvoice': `${K}.sources.purchaseInvoice`,
};

/**
 * BI finance reports (interfaces 4.4.1.6.13 AP, 6.14 AR, 6.17 other income／expense; REQ_F4116.4.2, 4.3, 4.6–4.7; WU-BI-001c): AR detail, AP detail and other
 * income／expense over FI's frozen report set. The route data `report` selects the report. The first read freezes the
 * FI set; next pages follow `nextToken`, earlier pages are the pages already read, and the export sends the first
 * page's `exportToken` with the same filters, so the file equals what was viewed. Read-only.
 */
@Component({
  selector: 'erp-finance-report',
  imports: [FormsModule, TranslatePipe, NzAlertModule, NzButtonModule, NzTableModule],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <section class="report" [attr.data-testid]="'bi-fin-report-' + kind">
      <h1>{{ titles[kind] | translate }}</h1>
      <p class="muted">{{ descriptions[kind] | translate }}</p>
      <div class="filters">
        @if (isOther) {
          <label>{{ '${K}.from' | translate }} *<input type="date" name="from" autocomplete="off" [(ngModel)]="from" (ngModelChange)="clear()" data-testid="bi-fin-from" /></label>
          <label>{{ '${K}.through' | translate }} *<input type="date" name="through" autocomplete="off" [(ngModel)]="through" (ngModelChange)="clear()" data-testid="bi-fin-through" /></label>
          <label>{{ '${K}.direction' | translate }}
            <select name="direction" [(ngModel)]="direction" (ngModelChange)="clear()" data-testid="bi-fin-direction">
              <option [ngValue]="null">{{ '${K}.allDirections' | translate }}</option>
              <option ngValue="OtherCollection">{{ '${K}.kinds.income' | translate }}</option>
              <option ngValue="OtherPayment">{{ '${K}.kinds.expense' | translate }}</option>
            </select>
          </label>
        } @else {
          <label>{{ '${K}.asOf' | translate }} *<input type="date" name="asOf" autocomplete="off" [(ngModel)]="asOf" (ngModelChange)="clear()" data-testid="bi-fin-as-of" /></label>
          <div class="field"><span id="bi-fin-partner-label">{{ (isAr ? '${K}.customer' : '${K}.supplier') | translate }}</span>
            <div class="picker" role="group" aria-labelledby="bi-fin-partner-label">
              <span [attr.translate]="partner() ? 'no' : null" data-testid="bi-fin-partner">{{ partner() ? partner()!.code + ' · ' + partner()!.name : ((isAr ? '${K}.allCustomers' : '${K}.allSuppliers') | translate) }}</span>
              <button nz-button type="button" (click)="pickPartner()" data-testid="bi-fin-partner-pick">{{ '${K}.choose' | translate }}</button>
              @if (partner()) { <button nz-button nzType="link" type="button" (click)="partner.set(null); clear()" data-testid="bi-fin-partner-clear">{{ '${K}.clearPick' | translate }}</button> }
            </div>
          </div>
          <label class="check"><input type="checkbox" name="includeZeroOpen" [(ngModel)]="includeZeroOpen" (ngModelChange)="clear()" data-testid="bi-fin-zero-open" />{{ '${K}.includeZeroOpen' | translate }}</label>
        }
        <button nz-button nzType="primary" type="button" [disabled]="loading()" (click)="load()" data-testid="bi-fin-load">{{ (loading() ? '${K}.loading' : '${K}.load') | translate }}</button>
        @if (canExport()) {
          <button nz-button type="button" [disabled]="!report() || totalRows() === 0 || !exportToken || exporting() || loading()" (click)="exportCsv()" data-testid="bi-fin-export">{{ (exporting() ? '${K}.exporting' : '${K}.export') | translate }}</button>
        } @else {
          <button nz-button type="button" disabled aria-describedby="bi-fin-export-reason" data-testid="bi-fin-export">{{ '${K}.export' | translate }}</button>
          <span id="bi-fin-export-reason" class="muted" data-testid="bi-fin-export-reason">{{ '${K}.exportDenied' | translate }}</span>
        }
      </div>
      @if (inputKey()) { <p class="field-error" role="alert" data-testid="bi-fin-input-error">{{ inputKey()! | translate }}</p> }
      @if (failure(); as f) {
        <nz-alert nzType="error" nzShowIcon aria-live="polite" [nzMessage]="message(f)" data-testid="bi-fin-error" />
        @if (f.rerun) { <button nz-button type="button" (click)="rerun()" [disabled]="loading()" class="rerun" data-testid="bi-fin-rerun">{{ '${K}.rerun' | translate }}</button> }
      }
      @if (notice() !== null) { <nz-alert nzType="success" nzShowIcon aria-live="polite" [nzMessage]="'${K}.exported' | translate: { count: notice() }" data-testid="bi-fin-notice" /> }
      @if (report(); as r) {
        <dl class="summary" data-testid="bi-fin-summary">
          @if (isOther) {
            <div><dt>{{ '${K}.period' | translate }}</dt><dd data-testid="bi-fin-period">{{ r.from }} – {{ r.through }}</dd></div>
          } @else {
            <div><dt>{{ '${K}.asOf' | translate }}</dt><dd data-testid="bi-fin-period">{{ r.asOf }}</dd></div>
            <div><dt>{{ '${K}.history' | translate }}</dt><dd data-testid="bi-fin-history">{{ (r.includeZeroOpen ? '${K}.historyOn' : '${K}.historyOff') | translate }}</dd></div>
          }
          <div><dt>{{ '${K}.cutoff' | translate }}</dt><dd translate="no" data-testid="bi-fin-cutoff">{{ r.cutoffSequence }}</dd></div>
          <div><dt>{{ '${K}.rowCount' | translate }}</dt><dd data-testid="bi-fin-total">{{ totalRows() }}</dd></div>
          @if (r.arApTotals; as t) {
            <div><dt>{{ '${K}.outstandingCount' | translate }}</dt><dd data-testid="bi-fin-outstanding">{{ t.outstandingCount }}</dd></div>
            <div class="wide"><dt>{{ '${K}.totals' | translate }}@if (baseCurrency()) { (<span translate="no">{{ baseCurrency() }}</span>)}</dt>
              <dd class="number" data-testid="bi-fin-totals">{{ '${K}.original' | translate }} {{ amount(t.original) }} · {{ '${K}.credit' | translate }} {{ amount(t.credit) }} · {{ '${K}.settled' | translate }} {{ amount(t.settled) }} · {{ '${K}.open' | translate }} {{ amount(t.open) }}</dd>
            </div>
          }
          @if (r.otherTotals; as t) {
            <div><dt>{{ '${K}.counts' | translate }}</dt><dd data-testid="bi-fin-counts">{{ '${K}.countText' | translate: { income: t.incomeCount, expense: t.expenseCount } }}</dd></div>
            <div class="wide"><dt>{{ '${K}.totals' | translate }}@if (baseCurrency()) { (<span translate="no">{{ baseCurrency() }}</span>)}</dt>
              <dd class="number" data-testid="bi-fin-totals">{{ '${K}.income' | translate }} {{ amount(t.income) }} · {{ '${K}.expense' | translate }} {{ amount(t.expense) }} · {{ '${K}.net' | translate }} {{ amount(t.net) }}</dd>
            </div>
          }
        </dl>
        @if (totalRows() === 0) { <p role="status" class="erp-sr-only" data-testid="bi-fin-empty">{{ (isOther ? '${K}.emptyOther' : '${K}.emptyArAp') | translate }}</p> }
      }
      @if (isOther) {
        <nz-table [nzData]="otherRows()" [nzLoading]="loading()" [nzFrontPagination]="false" [nzShowPagination]="false"
          [nzNoResult]="(report() ? '${K}.emptyOther' : failure() ? '${K}.unavailable' : '${K}.promptOther') | translate"
          nzSize="small" [nzScroll]="{ x: '1100px' }" data-testid="bi-fin-table">
          <thead><tr>
            <th>{{ '${K}.businessDate' | translate }}</th><th>{{ '${K}.kind' | translate }}</th><th>{{ '${K}.document' | translate }}</th>
            <th>{{ '${K}.category' | translate }}</th><th>{{ '${K}.account' | translate }}</th><th>{{ '${K}.journal' | translate }}</th>
            <th class="number">{{ '${K}.gross' | translate }}</th><th class="number">{{ '${K}.signed' | translate }}</th>
          </tr></thead>
          <tbody>@for (row of otherRows(); track kindName(row.kind) + '-' + row.sourceId) {
            <tr [attr.data-testid]="'bi-fin-row-' + kindName(row.kind) + '-' + row.sourceId">
              <td>{{ row.businessDate }}</td><td>{{ kindLabel(row.kind) }}</td><td translate="no">{{ row.documentReference }}</td>
              <td translate="no">{{ row.categoryLabel }}</td><td translate="no">{{ row.accountCode }} · {{ row.accountName }}</td>
              <td translate="no">#{{ row.journalId }}</td>
              <td class="number">{{ amount(row.grossBase) }}</td><td class="number">{{ amount(row.signedBase) }}</td>
            </tr>
          }</tbody>
        </nz-table>
      } @else {
        <nz-table [nzData]="arApRows()" [nzLoading]="loading()" [nzFrontPagination]="false" [nzShowPagination]="false"
          [nzNoResult]="(report() ? '${K}.emptyArAp' : failure() ? '${K}.unavailable' : '${K}.promptArAp') | translate"
          nzSize="small" [nzScroll]="{ x: '1200px' }" data-testid="bi-fin-table">
          <thead><tr>
            <th>{{ '${K}.businessDate' | translate }}</th><th>{{ (isAr ? '${K}.customer' : '${K}.supplier') | translate }}</th>
            <th>{{ '${K}.document' | translate }}</th><th>{{ '${K}.source' | translate }}</th><th>{{ '${K}.documentCurrency' | translate }}</th>
            <th class="number">{{ '${K}.original' | translate }}</th><th class="number">{{ '${K}.credit' | translate }}</th>
            <th class="number">{{ '${K}.settled' | translate }}</th><th class="number">{{ '${K}.open' | translate }}</th>
            <th class="number">{{ '${K}.allocations' | translate }}</th>
          </tr></thead>
          <tbody>@for (row of arApRows(); track row.principalId) {
            <tr [attr.data-testid]="'bi-fin-row-' + row.principalId">
              <td>{{ row.businessDate }}</td><td translate="no">{{ row.partnerLabel || '#' + row.partnerId }}</td>
              <td class="nowrap" translate="no" [attr.data-testid]="'bi-fin-document-' + row.principalId">{{ row.documentReference }}</td><td [attr.data-testid]="'bi-fin-source-' + row.principalId">{{ sourceLabel(row) }}</td>
              <td translate="no">{{ row.documentCurrency }}</td>
              <td class="number">{{ amount(row.originalBase) }}</td><td class="number">{{ amount(row.creditBase) }}</td>
              <td class="number">{{ amount(row.settlementBase) }}</td><td class="number" [class.open]="row.isOutstanding">{{ amount(row.openBase) }}</td>
              <td class="number">{{ row.allocationCount }}</td>
            </tr>
          }</tbody>
        </nz-table>
      }
      @if (report(); as r) {
        <nav class="pager" [attr.aria-label]="'${K}.pager' | translate">
          <button nz-button type="button" [disabled]="loading() || r.pageNumber <= 1" (click)="previous()" data-testid="bi-fin-prev">{{ '${K}.previous' | translate }}</button>
          <span data-testid="bi-fin-page">{{ '${K}.pageOf' | translate: { page: r.pageNumber, pages: pages() } }}</span>
          <button nz-button type="button" [disabled]="loading() || !r.nextToken" (click)="next()" data-testid="bi-fin-next">{{ '${K}.next' | translate }}</button>
        </nav>
      }
    </section>
  `,
  styles: `
    .report { display: grid; grid-template-columns: minmax(0, 1fr); gap: 16px; color: var(--erp-color-text); }
    h1 { font-size: 20px; margin: 0; text-wrap: balance; }
    p { margin: 0; overflow-wrap: anywhere; }
    .muted { color: var(--erp-color-text-secondary); }
    .filters, .pager { display: flex; flex-wrap: wrap; align-items: end; gap: 12px; }
    .pager { align-items: center; gap: 8px; }
    .filters label, .field { display: grid; gap: 4px; }
    .filters label.check { display: flex; align-items: center; gap: 6px; min-height: 32px; }
    .picker { display: flex; align-items: center; gap: 8px; flex-wrap: wrap; }
    input[type='date'], select { min-width: 140px; padding: 6px; border: 1px solid var(--erp-color-border); border-radius: 4px;
      background: var(--erp-color-bg-container); color: var(--erp-color-text); }
    input:focus-visible, select:focus-visible { outline: 2px solid var(--erp-color-primary); }
    .field-error { color: var(--erp-color-error-text); }
    .summary { display: grid; grid-template-columns: repeat(auto-fit, minmax(min(100%, 180px), 1fr)); gap: 8px 16px; margin: 0; }
    .summary div { display: grid; gap: 2px; align-content: start; }
    .summary .wide { grid-column: 1 / -1; }
    dt { color: var(--erp-color-text-secondary); }
    dd { margin: 0; overflow-wrap: anywhere; }
    .number { font-variant-numeric: tabular-nums; text-align: end; }
    .summary .number { text-align: start; }
    .nowrap { white-space: nowrap; }
    td.open { font-weight: 600; }
    .rerun { justify-self: start; }
  `,
})
export class FinanceReportPage {
  private readonly api = inject(FinanceReportService);
  private readonly customers = inject(CustomerService);
  private readonly suppliers = inject(SupplierService);
  private readonly dialogs = inject(ErpDialogService);
  private readonly company = inject(CompanyContextService);
  private readonly language = inject(LanguageService);
  private readonly translate = inject(TranslateService);
  private readonly permissions = inject(PermissionService);
  readonly kind: FinanceReportKind = (inject(ActivatedRoute).snapshot.data['report'] as FinanceReportKind | undefined) ?? 'ar-details';
  readonly isOther = this.kind === 'other-income-expenses';
  readonly isAr = this.kind === 'ar-details';
  protected readonly titles = TITLES;
  protected readonly descriptions = DESCRIPTIONS;
  readonly partner = signal<Picked | null>(null);
  readonly report = signal<FinanceReportResult | null>(null);
  readonly loading = signal(false);
  readonly exporting = signal(false);
  readonly inputKey = signal<string | null>(null);
  readonly failure = signal<Failure | null>(null);
  readonly notice = signal<number | null>(null);
  readonly arApRows = computed(() => this.report()?.arApRows ?? []);
  readonly otherRows = computed(() => this.report()?.otherRows ?? []);
  readonly totalRows = computed(() => {
    const r = this.report();
    return r?.arApTotals?.rowCount ?? r?.otherTotals?.rowCount ?? r?.totalRows ?? 0;
  });
  readonly pages = computed(() => Math.max(1, Math.ceil(this.totalRows() / FINANCE_REPORT_PAGE_SIZE)));
  /** Saved rows carry the FI base currency; every row of one set shares it. */
  readonly baseCurrency = computed(() => this.arApRows()[0]?.baseCurrency ?? this.otherRows()[0]?.baseCurrency ?? this.firstCurrency);
  asOf = '';
  includeZeroOpen = false;
  from = '';
  through = '';
  direction: 'OtherCollection' | 'OtherPayment' | null = null;
  /** First page's token for the export of the same frozen set. */
  exportToken: string | null = null;
  private firstCurrency: string | null = null;
  private applied: FinanceReportCriteria | null = null;
  /** Pages already read from the current frozen set; going back never starts a new set. */
  private readPages = new Map<number, FinanceReportResult>();
  private request?: Subscription;
  private generation = 0;

  constructor() {
    // A company or grant change invalidates the saved set binding; never keep showing it.
    effect(() => {
      this.company.current();
      this.permissions.has(FINANCE_REPORT_PERMISSIONS[this.kind].view);
      untracked(() => { this.partner.set(null); this.clear(); });
    });
  }

  canExport(): boolean { return this.permissions.has(FINANCE_REPORT_PERMISSIONS[this.kind].export); }

  /** Criteria changed: the shown report no longer matches them. */
  clear(): void {
    this.generation++; this.request?.unsubscribe(); this.loading.set(false); this.exporting.set(false);
    this.report.set(null); this.applied = null; this.exportToken = null; this.firstCurrency = null; this.readPages.clear();
    this.failure.set(null); this.notice.set(null); this.inputKey.set(null);
  }

  pickPartner(): void {
    const service = this.isAr ? this.customers : this.suppliers;
    this.dialogs.select<BusinessPartner>({
      titleKey: this.isAr ? `${K}.chooseCustomer` : `${K}.chooseSupplier`,
      columns: [{ key: 'code', labelKey: `${K}.code`, value: (row: BusinessPartner) => row.code },
        { key: 'name', labelKey: `${K}.name`, value: (row: BusinessPartner) => row.name }],
      load: query => service.list({ page: query.page, pageSize: query.pageSize, keyword: query.keyword, sort: 'code' }),
      rowKey: row => row.id, errorCodes: ['COMMON.PERMISSION.DENIED'] }).subscribe(rows => {
      const picked = rows?.[0];
      if (picked) { this.partner.set({ id: picked.id, code: picked.code, name: picked.name }); this.clear(); }
    });
  }

  /** Freezes a new FI set for the entered criteria and shows page 1. */
  load(): void {
    if (this.isOther) {
      const days = statementRangeDays(this.from, this.through);
      if (!Number.isFinite(days) || days < 1 || days > 366) { this.clear(); this.inputKey.set(`${K}.invalidRange`); return; }
    } else if (!validIsoDate(this.asOf)) { this.clear(); this.inputKey.set(`${K}.invalidAsOf`); return; }
    this.clear();
    this.applied = { kind: this.kind, asOf: this.asOf, partnerId: this.partner()?.id ?? null,
      includeZeroOpen: this.includeZeroOpen, from: this.from, through: this.through, direction: this.direction };
    this.fetch(null, 1);
  }

  /** After 409 or a rejected token the old set is unusable; freeze again with the same criteria. */
  rerun(): void {
    if (!this.applied) return;
    this.discardSet(); this.failure.set(null); this.notice.set(null);
    this.fetch(null, 1);
  }

  next(): void {
    const shown = this.report();
    if (!shown?.nextToken || !this.applied) return;
    const cached = this.readPages.get(shown.pageNumber + 1);
    if (cached) { this.showRead(cached); return; }
    this.fetch(shown.nextToken, shown.pageNumber + 1);
  }

  previous(): void {
    const shown = this.report();
    const cached = shown ? this.readPages.get(shown.pageNumber - 1) : undefined;
    if (cached) this.showRead(cached);
  }

  exportCsv(): void {
    if (!this.report() || this.totalRows() === 0 || !this.applied || !this.exportToken || !this.canExport()) return;
    const criteria = this.applied;
    const token = this.exportToken;
    // Turning pages stays within the saved set, so only a new or discarded set makes this export stale.
    const stale = () => this.applied !== criteria || this.exportToken !== token;
    const fileName = financeExportFileName(criteria);
    this.exporting.set(true); this.failure.set(null); this.notice.set(null);
    this.api.export(criteria, token).subscribe({
      next: response => void checkFinanceExport(response, criteria.kind, fileName).then(outcome => {
        if (stale()) return;
        this.exporting.set(false);
        if (outcome.kind === 'invalid') { this.failure.set({ key: `${K}.exportInvalid`, trace: null, rerun: false }); return; }
        saveBlob(outcome.blob, outcome.fileName);
        this.notice.set(outcome.count);
      }),
      error: (error: unknown) => { if (stale()) return;
        this.exporting.set(false); this.fail(error, true); },
    });
  }

  amount(value: string): string { return formatDecimalText(value, this.language.current()); }

  kindName(kind: string | number): string { return otherKindName(kind); }

  /** Known FI kinds are translated; an unknown value is shown as sent rather than hidden. */
  kindLabel(kind: string | number): string {
    const name = otherKindName(kind);
    const key = OTHER_KINDS[name];
    return key ? this.translate.instant(key) as string : name;
  }

  /** Known source documents are translated; an unknown pair is shown as sent. */
  sourceLabel(row: ArApDetailRow): string {
    const key = SOURCES[`${row.sourceModule}/${row.sourceType}`];
    return key ? this.translate.instant(key) as string : `${row.sourceModule} · ${row.sourceType}`;
  }

  message(failure: Failure): string {
    const text = this.translate.instant(failure.key) as string;
    return failure.trace ? `${text} (${this.translate.instant(`${K}.trace`)}: ${failure.trace})` : text;
  }

  private showRead(page: FinanceReportResult): void {
    this.report.set(page); this.failure.set(null); this.notice.set(null);
  }

  /** The saved set is unusable: drop every page and token, and any export still running from it. */
  private discardSet(): void {
    this.report.set(null); this.exportToken = null; this.firstCurrency = null; this.readPages.clear(); this.exporting.set(false);
  }

  private fetch(token: string | null, pageNumber: number): void {
    const criteria = this.applied!;
    const generation = ++this.generation;
    this.request?.unsubscribe();
    this.loading.set(true); this.failure.set(null); this.notice.set(null);
    const read: Observable<FinanceReportResult> = this.api.read(criteria, token);
    this.request = read.subscribe({
      next: result => { if (generation !== this.generation) return;
        if (pageNumber === 1) {
          this.exportToken = result.exportToken;
          this.firstCurrency = result.arApRows[0]?.baseCurrency ?? result.otherRows[0]?.baseCurrency ?? null;
        }
        this.readPages.set(result.pageNumber, result);
        this.report.set(result); this.loading.set(false); },
      error: (error: unknown) => { if (generation !== this.generation) return;
        this.loading.set(false); this.fail(error); },
    });
  }

  private fail(error: unknown, fromExport = false): void {
    const trace = apiErrorTraceId(error);
    if (!(error instanceof HttpErrorResponse)) { this.failure.set({ key: apiErrorKey(error, []), trace, rerun: false }); return; }
    const code = (error.error as { errorCode?: unknown } | null)?.errorCode;
    switch (error.status) {
      // An expired set or a rejected token must not leave an older page looking current.
      case 409: this.discardSet(); this.failure.set({ key: `${K}.expired`, trace, rerun: true }); return;
      case 400: this.discardSet(); this.failure.set({ key: `${K}.stale`, trace, rerun: true }); return;
      // A read refused mid-set means VIEW was revoked; a refused export only lacks EXPORT.
      case 403: if (!fromExport) this.discardSet(); this.failure.set({ key: PERMISSION_DENIED_ERROR_KEY, trace, rerun: false }); return;
      case 404: this.discardSet(); this.failure.set({ key: this.isAr ? `${K}.customerNotFound` : `${K}.supplierNotFound`, trace, rerun: false }); return;
      case 422: if (!fromExport) this.discardSet(); this.failure.set({ key: this.unprocessableKey(typeof code === 'string' ? code : ''), trace, rerun: false }); return;
      default: this.failure.set({ key: apiErrorKey(error, []), trace, rerun: false });
    }
  }

  private unprocessableKey(code: string): string {
    if (code.endsWith('.SOURCE_INCOMPLETE')) return `${K}.incomplete`;
    if (code.endsWith('.BASE_CURRENCY_MISSING')) return `${K}.baseCurrencyMissing`;
    if (code === 'FI.OTHER_REPORT.RANGE_TOO_LONG') return `${K}.invalidRange`;
    if (code.endsWith('.TOO_MANY_ROWS')) return `${K}.tooLarge`;
    return `${K}.unprocessable`;
  }
}
