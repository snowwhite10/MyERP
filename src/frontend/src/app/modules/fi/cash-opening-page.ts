import { DatePipe } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, HostListener, inject, OnInit, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { NzAlertModule } from 'ng-zorro-antd/alert';
import { NzButtonModule } from 'ng-zorro-antd/button';
import { NzInputModule } from 'ng-zorro-antd/input';
import { PermissionService } from '../../core/auth/permission.service';
import { apiErrorTraceId, CONFLICT_RELOADED_ERROR_KEY } from '../../core/http/api-error';
import { ApiErrorDisplay } from '../../shared/api-error-display';
import { formatDecimalText } from '../../shared/decimal-text';
import { DocumentStatus, StatusTag } from '../../shared/status-tag/status-tag';
import { Account, AccountService } from '../md/account.service';
import { FundAccount, FundAccountService } from '../md/fund-setup.service';
import { CashOpeningDetail, CashOpeningDraft, CashOpeningIssues, cashOpeningIssues, CashOpeningService,
  CashOpeningStatus, isZeroAmount } from './cash-opening.service';
import { glPostingResultUncertain } from './gl-posting-errors';

const emptyDraft = (): CashOpeningDraft => ({ effectiveDate: '', amount: '', offsetAccountId: null });
const TAG_STATUS: Record<CashOpeningStatus, DocumentStatus> = { Draft: 'Draft', Pending: 'Submitted', Rejected: 'Rejected', Posted: 'Posted' };

type Notice = { key: string; params?: Record<string, string>; warning: boolean };

/**
 * WU-FI-010a3b1d fund-account opening page (REQ_F4116.12, ADR-283). One permanent claim per MD fund account:
 * choose the account, then read its claim or start a Draft; Draft/Rejected are editable and can be submitted;
 * Pending can be withdrawn; Posted is read-only. The page never shows a Draft/Pending claim as a certified balance.
 */
@Component({
  selector: 'erp-cash-opening-page',
  imports: [DatePipe, FormsModule, TranslatePipe, NzAlertModule, NzButtonModule, NzInputModule, ApiErrorDisplay, StatusTag],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <section class="page" data-testid="fi-co-page">
      <header><h1>{{ 'fi.cashOpening.title' | translate }}</h1></header>
      <p class="hint">{{ 'fi.cashOpening.intro' | translate }}</p>
      <div class="picker">
        <label for="fi-co-fund-search" class="sr-only">{{ 'fi.cashOpening.fundSearch' | translate }}</label>
        <input nz-input id="fi-co-fund-search" name="fundSearch" autocomplete="off" [(ngModel)]="fundSearch"
          [placeholder]="'fi.cashOpening.fundSearch' | translate" (keydown.enter)="loadFunds()" data-testid="fi-co-fund-search" />
        <button nz-button type="button" (click)="loadFunds()">{{ 'fi.cashOpening.find' | translate }}</button>
        <label for="fi-co-fund">{{ 'fi.cashOpening.fundAccount' | translate }}</label>
        <select id="fi-co-fund" name="fund" (change)="choose($any($event.target))" data-testid="fi-co-fund">
          <option value="0" [selected]="fundAccountId() === 0">{{ 'fi.cashOpening.chooseFund' | translate }}</option>
          @for (fund of funds(); track fund.id) {
            <option [value]="fund.id" [selected]="fund.id === fundAccountId()">{{ fund.code }} · {{ fund.name }}{{ fund.isActive ? '' : ' (' + ('fi.cashOpening.inactive' | translate) + ')' }}</option>
          }
        </select>
        @if (funds().length < fundTotal()) { <button nz-button type="button" (click)="loadFunds(true)">{{ 'fi.cashOpening.more' | translate }}</button> }
      </div>
      @if (optionError()) { <erp-api-error-display [messageKey]="optionError()!" data-testid="fi-co-option-error" /> }
      @if (fundAccountId() === 0 && !optionError()) { <p class="empty" data-testid="fi-co-empty">{{ (funds().length || fundTotal() ? 'fi.cashOpening.pickFirst' : 'fi.cashOpening.noFunds') | translate }}</p> }
      @if (loading()) { <p role="status">{{ 'fi.cashOpening.loading' | translate }}</p> }
      @if (busy()) { <p role="status" aria-live="polite">{{ 'fi.cashOpening.working' | translate }}</p> }
      @if (notice(); as message) { <nz-alert [nzType]="message.warning ? 'warning' : 'success'" [nzMessage]="message.key | translate: message.params"
        nzShowIcon role="status" aria-live="polite" data-testid="fi-co-notice" /> }
      @if (error()) { <erp-api-error-display [messageKey]="error()!" [traceId]="traceId()" data-testid="fi-co-error" /> }

      @if (fundAccountId() !== 0 && !loading()) {
        <section class="card" [attr.aria-label]="'fi.cashOpening.detailTitle' | translate">
          @if (detail(); as saved) {
            <div class="head"><h2>{{ saved.fundAccountCode }} · {{ saved.fundAccountName }}</h2>
              <erp-status-tag [status]="tagStatus(saved.status)" [labelKey]="statusKey(saved.status)" testId="fi-co-status" /></div>
            @if (saved.status !== 'Posted') { <p class="hint" data-testid="fi-co-uncertified">{{ 'fi.cashOpening.notCertified' | translate }}</p> }
            <dl class="summary">
              <div><dt>{{ 'fi.cashOpening.effectiveDate' | translate }}</dt><dd>{{ saved.effectiveDate }}</dd></div>
              <div><dt>{{ 'fi.cashOpening.amount' | translate }}</dt><dd class="num" data-testid="fi-co-saved-amount">{{ money(saved.amount) }} {{ saved.baseCurrency }}</dd></div>
              <div><dt>{{ 'fi.cashOpening.offsetAccount' | translate }}</dt><dd>{{ saved.offsetAccountCode ? saved.offsetAccountCode + ' · ' + saved.offsetAccountName : ('fi.cashOpening.noOffset' | translate) }}</dd></div>
              <div><dt>{{ 'fi.cashOpening.journal' | translate }}</dt><dd translate="no">{{ saved.glJournalId ? '#' + saved.glJournalId : (saved.status === 'Posted' ? ('fi.cashOpening.zeroNoJournal' | translate) : '—') }}</dd></div>
            </dl>
          } @else if (missing()) {
            <p class="empty" data-testid="fi-co-none">{{ (canCreate ? 'fi.cashOpening.noneCreate' : 'fi.cashOpening.none') | translate }}</p>
          }

          @if (editing()) {
            <form (ngSubmit)="save()" class="form" novalidate data-testid="fi-co-form">
              <label><span>{{ 'fi.cashOpening.effectiveDate' | translate }} <span class="required" aria-hidden="true">*</span></span>
                <input name="effectiveDate" type="date" required [(ngModel)]="draft.effectiveDate" [attr.aria-invalid]="!!issues().effectiveDate" data-testid="fi-co-date" />
                @if (issues().effectiveDate) { <small role="alert">{{ issues().effectiveDate! | translate }}</small> }</label>
              <label><span>{{ 'fi.cashOpening.amount' | translate }} <span class="required" aria-hidden="true">*</span></span>
                <input nz-input name="amount" type="text" inputmode="decimal" autocomplete="off" required [(ngModel)]="draft.amount"
                  [attr.aria-invalid]="!!issues().amount" aria-describedby="fi-co-amount-hint" data-testid="fi-co-amount" />
                <small id="fi-co-amount-hint" class="field-hint">{{ 'fi.cashOpening.amountHint' | translate }}</small>
                @if (issues().amount) { <small role="alert">{{ issues().amount! | translate }}</small> }</label>
              <label class="wide"><span>{{ 'fi.cashOpening.offsetAccount' | translate }} @if (!zero()) { <span class="required" aria-hidden="true">*</span> }</span>
                <select name="offset" [(ngModel)]="draft.offsetAccountId" [disabled]="zero()" [attr.aria-invalid]="!!issues().offsetAccountId" data-testid="fi-co-offset">
                  <option [ngValue]="null">{{ 'fi.cashOpening.chooseOffset' | translate }}</option>
                  @if (detail(); as saved) { @if (saved.offsetAccountId && !hasOffset(saved.offsetAccountId)) {
                    <option [ngValue]="saved.offsetAccountId">{{ saved.offsetAccountCode }} · {{ saved.offsetAccountName }}</option> } }
                  @for (account of equity(); track account.id) { <option [ngValue]="account.id">{{ account.code }} · {{ account.name }}</option> }
                </select>
                <small class="field-hint">{{ (zero() ? 'fi.cashOpening.offsetZeroHint' : 'fi.cashOpening.offsetHint') | translate }}</small>
                @if (issues().offsetAccountId) { <small role="alert">{{ issues().offsetAccountId! | translate }}</small> }</label>
              @if (accountError()) { <erp-api-error-display class="wide" [messageKey]="accountError()!" /> }
              <div class="actions"><button nz-button nzType="primary" type="submit" [disabled]="busy()" data-testid="fi-co-save">
                {{ (busy() ? 'fi.cashOpening.saving' : 'fi.cashOpening.save') | translate }}</button>
                @if (detail()) { <button nz-button type="button" (click)="cancelEdit()" [disabled]="busy()" data-testid="fi-co-cancel">{{ 'fi.cashOpening.cancel' | translate }}</button> }
              </div>
            </form>
          } @else if (detail(); as saved) {
            @if (saved.status === 'Posted') { <p class="hint" data-testid="fi-co-readonly">{{ 'fi.cashOpening.postedReadOnly' | translate }}</p> }
            @if (saved.status === 'Pending') { <p class="hint">{{ 'fi.cashOpening.pendingReadOnly' | translate }}</p> }
            <div class="actions">
              @if (editable(saved.status) && canEdit) { <button nz-button type="button" (click)="edit()" [disabled]="busy()" data-testid="fi-co-edit">{{ 'fi.cashOpening.edit' | translate }}</button> }
              @if (editable(saved.status) && canSubmit) { <button nz-button nzType="primary" type="button" (click)="act('submit')" [disabled]="busy()" data-testid="fi-co-submit">{{ 'fi.cashOpening.submit' | translate }}</button> }
              @if (saved.status === 'Pending' && canSubmit) { <button nz-button type="button" (click)="act('withdraw')" [disabled]="busy()" data-testid="fi-co-withdraw">{{ 'fi.cashOpening.withdraw' | translate }}</button> }
            </div>
            @if (saved.approvalHistory?.length) {
              <section class="history" data-testid="fi-co-approval-history"><h3>{{ 'fi.cashOpening.approvalHistory' | translate }}</h3>
                @for (round of saved.approvalHistory; track round.instanceId) {
                  <div class="round"><strong>{{ approvalKey(round.status) | translate }}</strong>
                    <span> · {{ round.submittedAt | date:'yyyy-MM-dd HH:mm' }}</span>
                    @if (round.submittedByName) { <span> · {{ round.submittedByName }}</span> }
                    @if (!round.steps.length) { <p>{{ 'fi.cashOpening.noSteps' | translate }}</p> }
                    @for (step of round.steps; track step.stepNo) {
                      <p>{{ 'fi.cashOpening.step' | translate: { number: step.stepNo } }} · {{ step.name }} · {{ stepKey(step.status) | translate }}
                        @if (step.actedByName) { · {{ step.actedByName }} }
                        @if (step.actedAt) { · {{ step.actedAt | date:'yyyy-MM-dd HH:mm' }} }
                        @if (step.comment) { <span class="comment"> · {{ 'fi.cashOpening.comment' | translate }}: {{ step.comment }}</span> }</p>
                    }
                  </div>
                }
              </section>
            }
          }
        </section>
      }
    </section>`,
  styles: `:host{display:block}.page{display:grid;gap:16px;color:var(--erp-color-text);min-width:0}header{display:flex;justify-content:space-between;align-items:center}h1{font-size:20px;margin:0;text-wrap:balance}h2{font-size:16px;margin:0;overflow-wrap:anywhere}h3{font-size:14px;margin:0 0 8px}.hint,.empty,.field-hint{color:var(--erp-color-text-secondary);margin:0}.picker{display:flex;flex-wrap:wrap;align-items:center;gap:8px}.picker input{max-width:240px}select,input[type=date]{min-height:32px;background:var(--erp-color-bg-container);color:var(--erp-color-text);border:1px solid var(--erp-color-border);border-radius:4px;padding:4px;max-width:100%}.card{display:grid;gap:16px;padding:24px;border:1px solid var(--erp-color-border);border-radius:8px;background:var(--erp-color-bg-container);min-width:0}.head{display:flex;flex-wrap:wrap;gap:12px;align-items:center}.summary{display:grid;grid-template-columns:repeat(auto-fit,minmax(180px,1fr));gap:12px;margin:0}.summary div{min-width:0}.summary dt{color:var(--erp-color-text-secondary)}.summary dd{margin:0;overflow-wrap:anywhere}.num{font-variant-numeric:tabular-nums}.form{display:grid;grid-template-columns:repeat(2,minmax(0,1fr));gap:8px 16px}.form label{display:grid;gap:4px;min-width:0;align-content:start}.form .wide{grid-column:1/-1}.form small[role=alert]{color:var(--erp-color-error-text)}.required{color:var(--erp-color-error-text)}.actions{display:flex;flex-wrap:wrap;gap:8px;grid-column:1/-1}.history{padding:12px;border:1px solid var(--erp-color-border);border-radius:4px}.round{overflow-wrap:anywhere}.round p{margin:4px 0 0}.round+.round{border-top:1px solid var(--erp-color-border);margin-top:8px;padding-top:8px}.comment{white-space:pre-wrap}.sr-only{position:absolute;width:1px;height:1px;overflow:hidden;clip:rect(0 0 0 0);white-space:nowrap}button:focus-visible,input:focus-visible,select:focus-visible{outline:2px solid var(--erp-color-primary);outline-offset:2px}@media(max-width:767px){.form{grid-template-columns:1fr}}`,
})
export class CashOpeningPage implements OnInit {
  private readonly api = inject(CashOpeningService);
  private readonly fundsApi = inject(FundAccountService);
  private readonly accountsApi = inject(AccountService);
  private readonly permission = inject(PermissionService);
  private readonly translate = inject(TranslateService);
  readonly canCreate = this.permission.has('CM.CASH_OPENING.CREATE');
  readonly canEdit = this.permission.has('CM.CASH_OPENING.EDIT');
  readonly canSubmit = this.permission.has('CM.CASH_OPENING.SUBMIT');

  readonly funds = signal<FundAccount[]>([]); readonly fundTotal = signal(0);
  readonly equity = signal<Account[]>([]);
  readonly fundAccountId = signal(0);
  readonly detail = signal<CashOpeningDetail | null>(null);
  readonly missing = signal(false);
  readonly loading = signal(false); readonly busy = signal(false); readonly editing = signal(false);
  readonly error = signal<string | null>(null); readonly traceId = signal<string | null>(null);
  readonly optionError = signal<string | null>(null); readonly accountError = signal<string | null>(null);
  readonly issues = signal<CashOpeningIssues>({});
  readonly notice = signal<Notice | null>(null);
  draft = emptyDraft(); fundSearch = '';
  private fundPage = 0; private original = JSON.stringify(emptyDraft()); private accountsLoaded = false;

  ngOnInit(): void { this.loadFunds(); }
  @HostListener('window:beforeunload', ['$event']) beforeUnload(event: BeforeUnloadEvent): void {
    if (this.hasUnsavedChanges()) event.preventDefault();
  }
  /** Read by the route's unsavedChangesGuard. */
  hasUnsavedChanges(): boolean { return this.editing() && JSON.stringify(this.draft) !== this.original; }

  tagStatus(status: CashOpeningStatus): DocumentStatus { return TAG_STATUS[status] ?? 'Draft'; }
  statusKey(status: CashOpeningStatus): string { return `fi.cashOpening.state.${status.toLowerCase()}`; }
  approvalKey(status: string): string {
    return 'fi.cashOpening.approvalStatus.' + ({ Pending: 'pending', Approved: 'approved', Rejected: 'rejected', Cancelled: 'cancelled' }[status] ?? 'pending');
  }
  stepKey(status: string): string {
    return 'fi.cashOpening.stepStatus.' + ({ Waiting: 'waiting', Pending: 'pending', Approved: 'approved', Rejected: 'rejected', Skipped: 'skipped' }[status] ?? 'waiting');
  }
  money(value: string): string { return formatDecimalText(value, 'en-US'); }
  editable(status: CashOpeningStatus): boolean { return status === 'Draft' || status === 'Rejected'; }
  zero(): boolean { return isZeroAmount(this.draft.amount) && this.draft.amount.trim() !== ''; }
  hasOffset(id: number): boolean { return this.equity().some(x => x.id === id); }

  loadFunds(more = false): void {
    if (!more) { this.fundPage = 0; this.funds.set([]); }
    this.fundsApi.list({ page: this.fundPage + 1, pageSize: 100, keyword: this.fundSearch }).subscribe({ next: result => {
      this.fundPage++; this.fundTotal.set(result.totalCount);
      this.funds.set([...this.funds(), ...result.items]); this.optionError.set(null);
    }, error: e => this.optionError.set(this.fundsApi.errorKey(e)) });
  }
  private loadAccounts(): void {
    if (this.accountsLoaded) return;
    this.accountsApi.list().subscribe({ next: rows => {
      this.accountsLoaded = true; this.accountError.set(null);
      this.equity.set(rows.filter(x => x.accountType === 'Equity' && x.isActive && x.isPostable));
    }, error: e => this.accountError.set(this.accountsApi.errorKey(e)) });
  }

  choose(select: HTMLSelectElement): void {
    const id = Number(select.value) || 0;
    if (id === this.fundAccountId()) return;
    if (this.hasUnsavedChanges() && !window.confirm(this.translate.instant('fi.cashOpening.discard'))) {
      select.value = String(this.fundAccountId()); return; // keep showing the account still being edited
    }
    this.fundAccountId.set(id); this.notice.set(null); this.load();
  }

  load(): void {
    const id = this.fundAccountId();
    this.detail.set(null); this.missing.set(false); this.editing.set(false); this.error.set(null); this.traceId.set(null);
    this.issues.set({});
    if (id <= 0) return;
    this.loading.set(true);
    this.api.get(id).subscribe({ next: saved => { this.loading.set(false); this.show(saved); },
      error: e => {
        this.loading.set(false);
        if (this.api.isMissing(e)) {
          this.missing.set(true);
          if (this.canCreate) this.startDraft(emptyDraft());
          return;
        }
        this.fail(e);
      } });
  }

  private show(saved: CashOpeningDetail): void {
    this.detail.set(saved); this.missing.set(false); this.editing.set(false);
    this.draft = { effectiveDate: saved.effectiveDate, amount: saved.amount, offsetAccountId: saved.offsetAccountId };
    this.original = JSON.stringify(this.draft);
  }
  private startDraft(draft: CashOpeningDraft): void {
    this.draft = draft; this.original = JSON.stringify(draft); this.issues.set({}); this.editing.set(true); this.loadAccounts();
  }

  edit(): void {
    const saved = this.detail();
    if (!saved || !this.editable(saved.status) || !this.canEdit) return;
    this.notice.set(null); this.error.set(null);
    this.startDraft({ effectiveDate: saved.effectiveDate, amount: saved.amount, offsetAccountId: saved.offsetAccountId });
  }
  cancelEdit(): void {
    if (this.hasUnsavedChanges() && !window.confirm(this.translate.instant('fi.cashOpening.discard'))) return;
    const saved = this.detail(); if (saved) this.show(saved);
    this.issues.set({}); this.error.set(null);
  }

  save(): void {
    if (this.busy()) return;
    const issues = cashOpeningIssues(this.draft); this.issues.set(issues);
    if (Object.keys(issues).length) { this.focus(issues); return; }
    const saved = this.detail(); const id = this.fundAccountId();
    // Nothing changed: no request, and a warning rather than a success message (MASTER_PROMPT §20.1).
    if (saved && !this.hasUnsavedChanges()) {
      this.editing.set(false); this.notice.set({ key: 'fi.cashOpening.unchanged', warning: true }); return;
    }
    this.busy.set(true); this.error.set(null); this.traceId.set(null); this.notice.set(null);
    const request = saved ? this.api.update(id, saved.version, this.draft) : this.api.create(id, this.draft);
    request.subscribe({ next: () => {
      this.busy.set(false); this.original = JSON.stringify(this.draft); this.editing.set(false);
      this.notice.set({ key: saved ? 'fi.cashOpening.updated' : 'fi.cashOpening.created', warning: false });
      this.reload();
    }, error: e => { this.busy.set(false); this.fail(e); } });
  }

  act(kind: 'submit' | 'withdraw'): void {
    const saved = this.detail(); if (!saved || this.busy()) return;
    if (kind === 'submit' && !this.editable(saved.status)) return;
    if (kind === 'withdraw' && saved.status !== 'Pending') return;
    this.busy.set(true); this.error.set(null); this.traceId.set(null); this.notice.set(null);
    const request = kind === 'submit' ? this.api.submit(saved.fundAccountId, saved.version) : this.api.withdraw(saved.fundAccountId, saved.version);
    request.subscribe({ next: result => {
      this.busy.set(false);
      const status = result?.opening?.status;
      const key = kind === 'withdraw' ? 'fi.cashOpening.withdrawn'
        : status === 'Posted' ? (result.opening.glJournalId ? 'fi.cashOpening.submittedPosted' : 'fi.cashOpening.submittedZero')
        : 'fi.cashOpening.submitted';
      this.notice.set({ key, params: { journal: result?.opening?.glJournalId ? '#' + result.opening.glJournalId : '' }, warning: false });
      this.reload();
    }, error: e => { this.busy.set(false); this.fail(e); } });
  }

  /** Re-reads the saved claim without clearing the notice or error that explains why. */
  private reload(): void {
    const id = this.fundAccountId(); if (id <= 0) return;
    this.api.get(id).subscribe({ next: saved => this.show(saved), error: e => {
      if (this.api.isMissing(e)) { this.detail.set(null); this.missing.set(true); return; }
      this.error.set(this.api.errorKey(e)); this.traceId.set(apiErrorTraceId(e));
    } });
  }

  private fail(error: unknown): void {
    this.traceId.set(apiErrorTraceId(error));
    if (error instanceof HttpErrorResponse && error.status === 400) {
      const fields = (error.error as { errors?: Record<string, unknown> } | null)?.errors ?? {};
      const issues: CashOpeningIssues = {};
      for (const field of Object.keys(fields)) {
        if (field === 'effectiveDate') issues.effectiveDate = 'fi.cashOpening.validation.dateRequired';
        else if (field === 'amount') issues.amount = 'fi.cashOpening.validation.amountInvalid';
        else if (field === 'offsetAccountId') issues.offsetAccountId = 'fi.cashOpening.validation.offsetRequired';
      }
      if (Object.keys(issues).length) { this.issues.set(issues); this.error.set(null); this.focus(issues); return; }
    }
    const key = this.api.errorKey(error);
    if (key === 'errors.FI.CASH_OPENING.OFFSET_ACCOUNT_INVALID' && this.editing()) {
      this.issues.set({ offsetAccountId: key }); this.error.set(null); this.focus({ offsetAccountId: key }); return;
    }
    const code = error instanceof HttpErrorResponse ? (error.error as { errorCode?: unknown } | null)?.errorCode : null;
    // A stale version or a status that moved on: show the latest saved claim and say it was reloaded.
    if (error instanceof HttpErrorResponse && error.status === 409 && code === 'COMMON.CONCURRENCY.CONFLICT') {
      this.error.set(CONFLICT_RELOADED_ERROR_KEY); this.reload(); return;
    }
    this.error.set(key);
    if (code === 'FI.CASH_OPENING.INVALID_STATUS' || code === 'FI.CASH_OPENING.APPROVAL_STATE_CHANGED'
      || glPostingResultUncertain(error)) this.reload();
  }

  private focus(issues: CashOpeningIssues): void {
    const id: Record<string, string> = { effectiveDate: 'fi-co-date', amount: 'fi-co-amount', offsetAccountId: 'fi-co-offset' };
    const field = Object.keys(issues)[0];
    if (id[field]) queueMicrotask(() => document.querySelector<HTMLElement>(`[data-testid="${id[field]}"]`)?.focus());
  }
}
