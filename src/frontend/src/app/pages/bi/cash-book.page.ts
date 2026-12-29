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
import { apiErrorKey, apiErrorTraceId, PERMISSION_DENIED_ERROR_KEY, VALIDATION_ERROR_KEY } from '../../core/http/api-error';
import { LanguageService } from '../../core/i18n/language.service';
import { displayTime } from '../../shared/date';
import { formatDecimalText } from '../../shared/decimal-text';
import { ErpDialogService } from '../../shared/dialogs/dialog.service';
import { FundAccount, FundAccountService } from '../../modules/md/fund-setup.service';
import { saveBlob } from '../../shared/export/csv-export';
import { CashBookCriteria, CashBookLine, CashBookResult, CashBookService, checkCashBookExport, sameDecimal } from './cash-book.service';
import { glSourceTypeKey } from './source-documents';
import { statementCutoff, statementRangeDays } from './statement-page.base';

type AccountLabel = Pick<FundAccount, 'id' | 'code' | 'name' | 'isActive'>;
type Failure = { key: string; trace: string | null; expired: boolean };

/** FI's named 422 reasons; each is explained on screen and none is ever shown as a zero balance. */
const UNPROCESSABLE: Readonly<Record<string, string>> = {
  'FI.CASH_BOOK.OPENING_MISSING': 'layout.cashBook.openingMissing',
  'FI.CASH_BOOK.BEFORE_OPENING': 'layout.cashBook.beforeOpening',
  'FI.CASH_BOOK.UNSUPPORTED_CURRENCY': 'layout.cashBook.unsupportedCurrency',
  'FI.CASH_BOOK.BASE_CURRENCY_MISSING': 'layout.cashBook.baseCurrencyMissing',
  'FI.CASH_BOOK.TOO_MANY_ROWS': 'layout.cashBook.tooManyRows',
  'FI.CASH_BOOK.OVERFLOW': 'layout.cashBook.overflow',
  'FI.CASH_BOOK.SOURCE_INCOMPLETE': 'layout.cashBook.incomplete',
  'BI.REPORT.EXPORT_TOO_LARGE': 'layout.cashBook.exportTooLarge',
  'BI.REPORT.SOURCE_INCONSISTENT': 'layout.cashBook.exportInconsistent',
};

/** Maps an FI cash book failure to the message shown; 409 offers a fresh open, never a silent re-read. */
export function cashBookFailure(error: unknown): Failure {
  const trace = apiErrorTraceId(error);
  if (!(error instanceof HttpErrorResponse)) return { key: apiErrorKey(error, []), trace, expired: false };
  const code = (error.error as { errorCode?: unknown } | null)?.errorCode;
  switch (error.status) {
    case 409: return { key: 'layout.cashBook.expired', trace, expired: true };
    case 404: return { key: 'layout.cashBook.notFound', trace, expired: false };
    case 403: return { key: PERMISSION_DENIED_ERROR_KEY, trace, expired: false };
    case 422: return { key: (typeof code === 'string' ? UNPROCESSABLE[code] : undefined) ?? 'layout.cashBook.incomplete',
      trace, expired: false };
    case 400: return { key: VALIDATION_ERROR_KEY, trace, expired: false };
    default: return { key: apiErrorKey(error, []), trace, expired: false };
  }
}

/**
 * BI Cash & Bank Report (interface 4.4.1.6.12, REQ_F4116.4.1, WU-FI-010b1, ADR-286). Read-only view of FI's frozen
 * fund-account book: a load freezes one cutoff, "Next" follows FI's continuation token, "Previous" reshows pages
 * already read from the same cutoff. Unknown openings are named reasons, never zero.
 */
@Component({
  selector: 'erp-cash-book',
  imports: [FormsModule, TranslatePipe, NzAlertModule, NzButtonModule, NzTableModule],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <section class="cash-book" data-testid="bi-cash-book">
      <h1>{{ 'layout.cashBook.title' | translate }}</h1>
      <p class="muted">{{ 'layout.cashBook.readOnly' | translate }}</p>
      <div class="filters">
        <div class="field"><span id="bi-cb-account-label">{{ 'layout.cashBook.account' | translate }} <span aria-hidden="true">*</span></span>
          <div class="picker" role="group" aria-labelledby="bi-cb-account-label">
            <span [attr.translate]="account() ? 'no' : null" data-testid="bi-cb-account">{{ account() ? account()!.code + ' · ' + account()!.name : ('layout.cashBook.noAccount' | translate) }}</span>
            <button nz-button type="button" (click)="pickAccount()" data-testid="bi-cb-account-pick">{{ 'layout.cashBook.chooseAccount' | translate }}</button>
          </div>
        </div>
        <label>{{ 'layout.statement.from' | translate }} *<input type="date" name="from" autocomplete="off" [(ngModel)]="from" (ngModelChange)="clear()" data-testid="bi-cb-from" /></label>
        <label>{{ 'layout.statement.through' | translate }} *<input type="date" name="through" autocomplete="off" [(ngModel)]="through" (ngModelChange)="clear()" data-testid="bi-cb-through" /></label>
        <button nz-button nzType="primary" type="button" [disabled]="loading()" (click)="load()" data-testid="bi-cb-load">{{ (loading() ? 'layout.statement.loading' : 'layout.cashBook.load') | translate }}</button>
        @if (canExport()) {
          <button nz-button type="button" [disabled]="!current() || exporting() || loading()" (click)="exportCsv()" data-testid="bi-cb-export">{{ (exporting() ? 'layout.statement.exporting' : 'layout.statement.export') | translate }}</button>
        } @else {
          <button nz-button type="button" disabled aria-describedby="bi-cb-export-reason" data-testid="bi-cb-export">{{ 'layout.statement.export' | translate }}</button>
          <span id="bi-cb-export-reason" class="muted" data-testid="bi-cb-export-reason">{{ 'layout.cashBook.exportDenied' | translate }}</span>
        }
      </div>
      @if (notice(); as n) {
        <nz-alert [nzType]="n.newer ? 'warning' : 'success'" nzShowIcon aria-live="polite"
          [nzMessage]="(n.newer ? 'layout.cashBook.exportedNewer' : 'layout.cashBook.exported') | translate: { count: n.count }" data-testid="bi-cb-notice" />
      }
      @if (inputKey()) { <p class="field-error" role="alert" data-testid="bi-cb-input-error">{{ inputKey()! | translate }}</p> }
      @if (failure(); as f) {
        <nz-alert nzType="error" nzShowIcon aria-live="polite" [nzMessage]="message(f)" data-testid="bi-cb-error" />
        @if (f.expired) { <button nz-button type="button" (click)="reopen()" [disabled]="loading()" class="reopen" data-testid="bi-cb-reopen">{{ 'layout.cashBook.reopen' | translate }}</button> }
      }
      @if (current(); as s) {
        <dl class="summary" data-testid="bi-cb-summary">
          <div><dt>{{ 'layout.cashBook.account' | translate }}</dt><dd data-testid="bi-cb-summary-account"><span translate="no">{{ s.fundAccountCode }} · {{ s.fundAccountName }}</span>@if (!s.fundAccountActive) { <span class="muted"> ({{ 'layout.cashBook.inactive' | translate }})</span> }</dd></div>
          <div><dt>{{ 'layout.statement.period' | translate }}</dt><dd data-testid="bi-cb-period">{{ s.from }} – {{ s.through }}</dd></div>
          <div><dt>{{ 'layout.statement.currency' | translate }}</dt><dd translate="no" data-testid="bi-cb-currency">{{ s.baseCurrency }}</dd></div>
          <div><dt>{{ 'layout.cashBook.openingDate' | translate }}</dt><dd data-testid="bi-cb-opening-date">{{ s.openingEffectiveDate }}</dd></div>
          <div><dt>{{ 'layout.statement.expiresAt' | translate }}</dt><dd data-testid="bi-cb-expires">{{ cutoff(s.expiresAt) }}</dd></div>
          <div><dt>{{ 'layout.statement.opening' | translate }}</dt><dd class="number" [class.negative]="s.opening.startsWith('-')" data-testid="bi-cb-opening">{{ money(s.opening) }}</dd></div>
          <div><dt>{{ 'layout.cashBook.debits' | translate }}</dt><dd class="number" data-testid="bi-cb-debits">{{ money(s.debits) }}</dd></div>
          <div><dt>{{ 'layout.cashBook.credits' | translate }}</dt><dd class="number" data-testid="bi-cb-credits">{{ money(s.credits) }}</dd></div>
          <div><dt>{{ 'layout.statement.closing' | translate }}</dt><dd class="number strong" [class.negative]="s.closing.startsWith('-')" data-testid="bi-cb-closing">{{ money(s.closing) }}</dd></div>
          <div><dt>{{ 'layout.statement.totalLines' | translate }}</dt><dd data-testid="bi-cb-total">{{ s.totalRows }}</dd></div>
        </dl>
        <p class="muted" data-testid="bi-cb-book-note">{{ 'layout.cashBook.bookNote' | translate }}</p>
        @if (s.totalRows === 0) { <p role="status" class="erp-sr-only" data-testid="bi-cb-empty">{{ 'layout.cashBook.empty' | translate }}</p> }
      }
      <div class="table-scroll">
        <nz-table #table [nzData]="current()?.lines ?? []" [nzLoading]="loading()" [nzFrontPagination]="false" [nzShowPagination]="false"
          [nzNoResult]="(current() ? 'layout.cashBook.empty' : failure() ? 'layout.cashBook.unavailable' : 'layout.cashBook.prompt') | translate"
          nzSize="small" data-testid="bi-cb-table">
          <thead><tr>
            <th>{{ 'layout.statement.businessDate' | translate }}</th><th>{{ 'layout.statement.postingTime' | translate }}</th>
            <th>{{ 'layout.statement.source' | translate }}</th><th>{{ 'layout.statement.journal' | translate }}</th>
            <th>{{ 'layout.cashBook.ledgerAccount' | translate }}</th>
            <th class="number">{{ 'layout.cashBook.debit' | translate }}</th><th class="number">{{ 'layout.cashBook.credit' | translate }}</th>
            <th class="number">{{ 'layout.statement.balance' | translate }}</th>
          </tr></thead>
          <tbody>@for (line of table.data; track line.journalLineId) {
            <tr [attr.data-testid]="'bi-cb-line-' + line.journalLineId">
              <td class="nowrap">{{ line.businessDate }}</td><td class="nowrap">{{ displayTime(line.postedAt, true) }}</td>
              <td [attr.data-testid]="'bi-cb-source-' + line.journalLineId">@if (line.documentNo) { <span class="nowrap" translate="no">{{ line.documentNo }}</span><span class="source-type">{{ sourceLabel(line) }}</span> } @else { {{ sourceLabel(line) }} }</td>
              <td translate="no">#{{ line.journalId }}</td>
              <td translate="no">{{ line.accountCode }}</td>
              <td class="number">{{ amount(line.debit) }}</td><td class="number">{{ amount(line.credit) }}</td>
              <td class="number" [class.negative]="line.runningBalance.startsWith('-')">{{ money(line.runningBalance) }}</td>
            </tr>
          }</tbody>
        </nz-table>
      </div>
      @if (current(); as s) {
        @if (pageCount() > 1) {
          <nav class="pager" [attr.aria-label]="'layout.cashBook.pages' | translate" data-testid="bi-cb-pager">
            <button nz-button type="button" [disabled]="loading() || index() === 0" (click)="previous()" data-testid="bi-cb-previous">{{ 'layout.cashBook.previous' | translate }}</button>
            <span aria-live="polite" data-testid="bi-cb-page">{{ 'layout.cashBook.pageOf' | translate: { page: s.pageNumber, pages: pageCount() } }}</span>
            <button nz-button type="button" [disabled]="loading() || !hasNext()" (click)="next()" data-testid="bi-cb-next">{{ 'layout.cashBook.next' | translate }}</button>
          </nav>
        }
      }
    </section>
  `,
  styles: `
    .cash-book { display: grid; gap: 16px; color: var(--erp-color-text); }
    h1 { font-size: 20px; margin: 0; text-wrap: balance; }
    p { margin: 0; overflow-wrap: anywhere; }
    .muted { color: var(--erp-color-text-secondary); }
    .filters { display: flex; flex-wrap: wrap; align-items: end; gap: 12px; }
    .filters label, .field { display: grid; gap: 4px; }
    .picker { display: flex; align-items: center; gap: 8px; flex-wrap: wrap; }
    input { min-width: 140px; padding: 6px; border: 1px solid var(--erp-color-border); border-radius: 4px;
      background: var(--erp-color-bg-container); color: var(--erp-color-text); }
    input:focus-visible { outline: 2px solid var(--erp-color-primary); }
    .field-error, .negative { color: var(--erp-color-error-text); }
    .summary { display: grid; grid-template-columns: repeat(auto-fit, minmax(min(100%, 200px), 1fr)); gap: 8px 16px; margin: 0; }
    .summary div { display: grid; gap: 2px; }
    dt { color: var(--erp-color-text-secondary); }
    dd { margin: 0; overflow-wrap: anywhere; }
    .number { font-variant-numeric: tabular-nums; text-align: end; white-space: nowrap; }
    .summary .number { text-align: start; }
    .nowrap { white-space: nowrap; }
    .source-type { display: block; color: var(--erp-color-text-secondary); font-size: 12px; }
    .strong { font-weight: 600; }
    .table-scroll { overflow-x: auto; }
    .pager { display: flex; align-items: center; gap: 12px; justify-content: flex-end; flex-wrap: wrap; }
    .reopen { justify-self: start; }
  `,
})
export class CashBookPage {
  private readonly api = inject(CashBookService);
  private readonly funds = inject(FundAccountService);
  private readonly dialogs = inject(ErpDialogService);
  private readonly company = inject(CompanyContextService);
  private readonly language = inject(LanguageService);
  private readonly translate = inject(TranslateService);
  private readonly permissions = inject(PermissionService);
  protected readonly displayTime = displayTime;
  readonly account = signal<AccountLabel | null>(null);
  /** Pages already read from the current frozen cutoff, in order; index 0 is the first page. */
  readonly pages = signal<CashBookResult[]>([]);
  readonly index = signal(0);
  readonly current = computed<CashBookResult | null>(() => this.pages().at(this.index()) ?? null);
  readonly pageCount = computed(() => {
    const s = this.pages()[0];
    return s ? Math.max(1, Math.ceil(s.totalRows / s.pageSize)) : 0;
  });
  readonly hasNext = computed(() => this.index() + 1 < this.pages().length || !!this.current()?.nextToken);
  readonly loading = signal(false);
  readonly inputKey = signal<string | null>(null);
  readonly failure = signal<Failure | null>(null);
  readonly exporting = signal(false);
  /** Result of the last verified download; `newer` when the file's closing differs from the screen's. */
  readonly notice = signal<{ count: number; newer: boolean } | null>(null);
  from = '';
  through = '';
  private applied: CashBookCriteria | null = null;
  private request?: Subscription;
  private generation = 0;

  constructor() {
    // A company or grant change invalidates the frozen set's binding; never keep showing it.
    effect(() => {
      this.company.current(); this.permissions.has('BI.CASH_BOOK.VIEW'); this.permissions.has('CM.CASH_BOOK.VIEW');
      untracked(() => { this.account.set(null); this.clear(); });
    });
  }

  canExport(): boolean { return this.permissions.has('BI.CASH_BOOK.EXPORT'); }

  /** Criteria changed: the shown book no longer matches them. */
  clear(): void {
    this.generation++; this.request?.unsubscribe(); this.loading.set(false); this.exporting.set(false);
    this.pages.set([]); this.index.set(0); this.applied = null;
    this.failure.set(null); this.inputKey.set(null); this.notice.set(null);
  }

  /**
   * Downloads the whole range only after the file proves complete. The backend opens its own FI cutoff, so a
   * different closing than the screen is shown as a warning instead of a plain success (ADR-287).
   */
  exportCsv(): void {
    const shown = this.pages()[0];
    const criteria = this.applied;
    if (!shown || !criteria || !this.canExport() || this.exporting()) return;
    // Turning pages stays within the frozen set, so only a new or discarded set makes this export stale.
    const stale = () => this.applied !== criteria || this.pages()[0] !== shown;
    this.exporting.set(true); this.failure.set(null); this.notice.set(null);
    this.api.export(criteria).subscribe({
      next: response => void checkCashBookExport(response, criteria).then(outcome => {
        if (stale()) return;
        this.exporting.set(false);
        if (outcome.kind === 'invalid') { this.failure.set({ key: 'layout.cashBook.exportInvalid', trace: null, expired: false }); return; }
        saveBlob(outcome.blob, outcome.fileName);
        this.notice.set({ count: outcome.count, newer: !sameDecimal(outcome.closing, shown.closing) });
      }),
      error: (error: unknown) => {
        if (stale()) return;
        this.exporting.set(false);
        const failure = cashBookFailure(error);
        // The export's own cutoff expiring says nothing about the pages on screen; keep them and ask to retry.
        this.failure.set(failure.expired ? { key: 'layout.cashBook.exportInconsistent', trace: failure.trace, expired: false } : failure);
      },
    });
  }

  pickAccount(): void {
    this.dialogs.select<FundAccount>({ titleKey: 'layout.cashBook.chooseAccount',
      columns: [{ key: 'code', labelKey: 'layout.statement.customerCode', value: row => row.code },
        { key: 'name', labelKey: 'layout.statement.customerName', value: row => row.name },
        { key: 'fundType', labelKey: 'layout.cashBook.fundType',
          value: row => this.translate.instant(row.fundType === 'Bank' ? 'layout.cashBook.bank' : 'layout.cashBook.cash') as string },
        { key: 'isActive', labelKey: 'layout.cashBook.status',
          value: row => this.translate.instant(row.isActive ? 'layout.cashBook.active' : 'layout.cashBook.inactive') as string }],
      load: query => this.funds.list({ page: query.page, pageSize: query.pageSize, keyword: query.keyword, sort: 'code' }),
      rowKey: row => row.id, errorCodes: ['COMMON.PERMISSION.DENIED'] }).subscribe(rows => {
      const picked = rows?.[0];
      if (!picked) return;
      this.account.set({ id: picked.id, code: picked.code, name: picked.name, isActive: picked.isActive });
      this.clear();
    });
  }

  /** Freezes a new FI cutoff for the entered criteria. */
  load(): void {
    const account = this.account();
    if (!account) { this.clear(); this.inputKey.set('layout.cashBook.accountRequired'); return; }
    const days = statementRangeDays(this.from, this.through);
    if (!Number.isFinite(days) || days < 1 || days > 366) { this.clear(); this.inputKey.set('layout.statement.invalidDates'); return; }
    this.clear();
    this.applied = { fundAccountId: account.id, from: this.from, through: this.through };
    this.fetch();
  }

  /** After 409 the frozen set is gone; open again explicitly (a new cutoff) with the same criteria. */
  reopen(): void {
    if (!this.applied) return;
    this.discardSet(); this.notice.set(null);
    this.fetch();
  }

  previous(): void { if (this.index() > 0) { this.index.update(i => i - 1); this.failure.set(null); } }

  next(): void {
    if (this.index() + 1 < this.pages().length) { this.index.update(i => i + 1); this.failure.set(null); return; }
    const token = this.current()?.nextToken;
    if (token) this.fetch(token);
  }

  /** Translated source type (Sales collection, Fund account opening…); an unknown FI source is shown as sent. */
  sourceLabel(line: CashBookLine): string {
    const key = glSourceTypeKey(line.sourceModule, line.sourceType);
    return key ? this.translate.instant(key) as string : `${line.sourceModule} ${line.sourceType} #${line.sourceId}`;
  }

  money(value: string): string {
    return `${formatDecimalText(value, this.language.current())} ${this.current()?.baseCurrency ?? ''}`.trim();
  }

  /** A zero debit or credit cell stays blank so the moving side reads at a glance. */
  amount(value: string): string { return /^-?0*(\.0*)?$/.test(value.trim()) ? '' : formatDecimalText(value, this.language.current()); }

  cutoff(value: string): string { return statementCutoff(value); }

  message(failure: Failure): string {
    const text = this.translate.instant(failure.key) as string;
    return failure.trace ? `${text} (${this.translate.instant('layout.statement.trace')}: ${failure.trace})` : text;
  }

  private fetch(token?: string): void {
    const criteria = this.applied!;
    const generation = ++this.generation;
    this.request?.unsubscribe();
    this.loading.set(true); this.failure.set(null);
    this.request = this.api.read(criteria, token).subscribe({
      next: result => { if (generation !== this.generation) return;
        if (token) { this.pages.update(p => [...p, result]); this.index.set(this.pages().length - 1); }
        else { this.pages.set([result]); this.index.set(0); }
        this.loading.set(false); },
      error: (error: unknown) => { if (generation !== this.generation) return;
        this.loading.set(false);
        const failure = cashBookFailure(error);
        this.failure.set(failure);
        // An expired set, a rejected token or a revoked grant must not leave older pages looking current; after a
        // server or network failure the pages already read stay and Next can be tried again.
        if (error instanceof HttpErrorResponse && [400, 403, 404, 409, 422].includes(error.status)) this.discardSet(); },
    });
  }

  /** Drops every page of the frozen set and any export still running beside it. */
  private discardSet(): void { this.pages.set([]); this.index.set(0); this.exporting.set(false); }
}
