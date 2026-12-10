import { HttpErrorResponse } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, HostListener, inject, input, OnInit, output, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { NzButtonModule } from 'ng-zorro-antd/button';
import { NzAlertModule } from 'ng-zorro-antd/alert';
import { NzInputModule } from 'ng-zorro-antd/input';
import { Observable } from 'rxjs';
import { PermissionService } from '../../core/auth/permission.service';
import { apiErrorTraceId } from '../../core/http/api-error';
import { ApiErrorDisplay } from '../../shared/api-error-display';
import { formatDecimalText } from '../../shared/decimal-text';
import { FundAccount, FundAccountService, IncomeExpenseCategory, IncomeExpenseCategoryService } from '../md/fund-setup.service';
import { otherCollectionIssues, OtherCollectionIssues } from './other-collection-draft';
import { OtherCollectionDetail, OtherCollectionDraft, OtherCollectionService, OtherCollectionStatus, OtherCollectionWorkflowResult } from './other-collection.service';

const emptyDraft = (): OtherCollectionDraft => ({ payerDescription: '', incomeCategoryId: 0, bankAccountId: 0,
  bankReference: '', businessDate: '', amount: '', remark: '' });

const RELOAD_ERRORS = new Set(['fi.otherCollection.error.version', 'fi.otherCollection.error.missing', 'fi.otherCollection.error.status']);

/** One collection's saved detail and version-bound operations; the list owns navigation and refresh. */
@Component({
  selector: 'erp-other-collection-editor',
  imports: [FormsModule, TranslatePipe, NzAlertModule, NzButtonModule, NzInputModule, ApiErrorDisplay],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <section class="editor" [attr.aria-label]="'fi.otherCollection.detailTitle' | translate" data-testid="fi-oc-editor">
      <header><h2>{{ (documentId() === null ? 'fi.otherCollection.createTitle' : 'fi.otherCollection.detailTitle') | translate }}</h2>
        <button nz-button type="button" (click)="close()" data-testid="fi-oc-close">{{ 'fi.otherCollection.close' | translate }}</button></header>
      @if (loading()) { <p role="status">{{ 'fi.otherCollection.loading' | translate }}</p> }
      @if (busy()) { <p role="status" aria-live="polite">{{ 'fi.otherCollection.working' | translate }}</p> }
      @if (notice(); as message) { <nz-alert [nzType]="message.warning ? 'warning' : 'success'" [nzMessage]="message.key | translate: message.params"
        nzShowIcon role="status" aria-live="polite" data-testid="fi-oc-notice" /> }
      @if (error()) { <erp-api-error-display [messageKey]="error()!" [traceId]="traceId()" data-testid="fi-oc-write-error" />
        @if (documentId() !== null && reloadHelps()) { <div class="recover"><button nz-button type="button" (click)="reload()" data-testid="fi-oc-reload">{{ 'fi.otherCollection.reload' | translate }}</button></div> }
      }
      @if (detail(); as saved) {
        <dl class="summary"><div><dt>{{ 'fi.otherCollection.documentNo' | translate }}</dt><dd translate="no">{{ saved.documentNo }}</dd></div>
          <div><dt>{{ 'fi.otherCollection.status' | translate }}</dt><dd>{{ statusKey(saved.status) | translate }}</dd></div>
          <div><dt>{{ 'fi.otherCollection.journal' | translate }}</dt><dd translate="no">{{ saved.journalId ? '#' + saved.journalId : '—' }}</dd></div>
          <div><dt>{{ 'fi.otherCollection.amount' | translate }}</dt><dd>{{ money(saved.amount) }} {{ saved.currency }}</dd></div></dl>
      }
      @if (!loading() && (documentId() === null || detail())) {
        @if (editing()) {
          <form (ngSubmit)="save()" class="form" novalidate data-testid="fi-oc-form">
            <label><span>{{ 'fi.otherCollection.payer' | translate }} <span class="required" aria-hidden="true">*</span></span><input nz-input name="payer" autocomplete="off" maxlength="200" required
              [(ngModel)]="draft.payerDescription" [attr.aria-invalid]="!!issues().payerDescription" data-testid="fi-oc-payer" />
              @if (issues().payerDescription) { <small role="alert">{{ 'fi.otherCollection.validation.payerInvalid' | translate }}</small> }</label>
            <div class="choice"><label for="fi-oc-category"><span>{{ 'fi.otherCollection.category' | translate }} <span class="required" aria-hidden="true">*</span></span></label>
              <input nz-input name="categorySearch" autocomplete="off" [(ngModel)]="categorySearch"
                [attr.aria-label]="'fi.otherCollection.categorySearch' | translate" [placeholder]="'fi.otherCollection.categorySearch' | translate" />
              <button nz-button type="button" (click)="loadCategories()">{{ 'fi.otherCollection.find' | translate }}</button>
              <select id="fi-oc-category" name="category" [(ngModel)]="draft.incomeCategoryId" data-testid="fi-oc-category" required [attr.aria-invalid]="!!issues().incomeCategoryId">
                <option [ngValue]="0">{{ 'fi.otherCollection.chooseCategory' | translate }}</option>
                @if (detail(); as saved) { @if (!hasCategory(saved.incomeCategoryId)) {
                  <option [ngValue]="saved.incomeCategoryId">{{ saved.incomeCategoryCode }} · {{ saved.incomeCategoryName }}</option> } }
                @for (category of categories(); track category.id) { @if (category.isActive) {
                  <option [ngValue]="category.id">{{ category.code }} · {{ category.name }}</option> } }
              </select>
              @if (issues().incomeCategoryId) { <small role="alert">{{ 'fi.otherCollection.validation.categoryRequired' | translate }}</small> }
              @if (categories().length < categoryTotal()) { <button nz-button type="button" (click)="loadCategories(true)">{{ 'fi.otherCollection.more' | translate }}</button> }</div>
            <div class="choice"><label for="fi-oc-fund"><span>{{ 'fi.otherCollection.fundAccount' | translate }} <span class="required" aria-hidden="true">*</span></span></label>
              <input nz-input name="fundSearch" autocomplete="off" [(ngModel)]="fundSearch"
                [attr.aria-label]="'fi.otherCollection.fundSearch' | translate" [placeholder]="'fi.otherCollection.fundSearch' | translate" />
              <button nz-button type="button" (click)="loadFunds()">{{ 'fi.otherCollection.find' | translate }}</button>
              <select id="fi-oc-fund" name="fund" [(ngModel)]="draft.bankAccountId" data-testid="fi-oc-fund" required [attr.aria-invalid]="!!issues().bankAccountId">
                <option [ngValue]="0">{{ 'fi.otherCollection.chooseFund' | translate }}</option>
                @if (detail(); as saved) { @if (!hasFund(saved.bankAccountId)) {
                  <option [ngValue]="saved.bankAccountId">{{ saved.bankAccountCode }} · {{ saved.bankAccountName }}</option> } }
                @for (fund of funds(); track fund.id) { @if (fund.isActive) {
                  <option [ngValue]="fund.id">{{ fund.code }} · {{ fund.name }}</option> } }
              </select>
              @if (issues().bankAccountId) { <small role="alert">{{ 'fi.otherCollection.validation.fundRequired' | translate }}</small> }
              @if (funds().length < fundTotal()) { <button nz-button type="button" (click)="loadFunds(true)">{{ 'fi.otherCollection.more' | translate }}</button> }</div>
            @if (optionError()) { <erp-api-error-display [messageKey]="optionError()!" /> }
            <label><span>{{ 'fi.otherCollection.bankReference' | translate }} <span class="required" aria-hidden="true">*</span></span><input nz-input name="reference" autocomplete="off" spellcheck="false"
              maxlength="50" required [(ngModel)]="draft.bankReference" data-testid="fi-oc-reference" [attr.aria-invalid]="!!issues().bankReference" />
              @if (issues().bankReference) { <small role="alert" data-testid="fi-oc-reference-error">{{ (issues().bankReference === 'duplicate' ? 'fi.otherCollection.error.reference'
              : 'fi.otherCollection.validation.referenceInvalid') | translate }}</small> }</label>
            <label><span>{{ 'fi.otherCollection.businessDate' | translate }} <span class="required" aria-hidden="true">*</span></span><input name="date" type="date" required [(ngModel)]="draft.businessDate"
              data-testid="fi-oc-date" [attr.aria-invalid]="!!issues().businessDate" />
              @if (issues().businessDate) { <small role="alert">{{ 'fi.otherCollection.validation.dateInvalid' | translate }}</small> }</label>
            <label><span>{{ 'fi.otherCollection.amount' | translate }} <span class="required" aria-hidden="true">*</span></span><input nz-input name="amount" type="text" inputmode="decimal" autocomplete="off" required
              [(ngModel)]="draft.amount" data-testid="fi-oc-amount" [attr.aria-invalid]="!!issues().amount" />
              @if (issues().amount) { <small role="alert">{{ 'fi.otherCollection.validation.amountInvalid' | translate }}</small> }</label>
            <label>{{ 'fi.otherCollection.remark' | translate }}<textarea nz-input name="remark" autocomplete="off" maxlength="500" [(ngModel)]="draft.remark"></textarea>
              @if (issues().remark) { <small role="alert">{{ 'fi.otherCollection.validation.remarkInvalid' | translate }}</small> }</label>
            <div class="actions"><button nz-button nzType="primary" type="submit" [disabled]="busy()" data-testid="fi-oc-save">
              {{ (busy() ? 'fi.otherCollection.saving' : 'fi.otherCollection.save') | translate }}</button>
              @if (documentId() !== null) { <button nz-button type="button" (click)="cancelEdit()" [disabled]="busy()">{{ 'fi.otherCollection.cancel' | translate }}</button> }
            </div>
          </form>
        } @else if (detail(); as saved) {
          @if (!editable(saved.status)) { <p class="hint">{{ 'fi.otherCollection.readOnlyState' | translate }}</p> }
          <dl class="summary"><div><dt>{{ 'fi.otherCollection.payer' | translate }}</dt><dd>{{ saved.payerDescription }}</dd></div>
            <div><dt>{{ 'fi.otherCollection.category' | translate }}</dt><dd>{{ saved.incomeCategoryCode }} · {{ saved.incomeCategoryName }}</dd></div>
            <div><dt>{{ 'fi.otherCollection.fundAccount' | translate }}</dt><dd>{{ saved.bankAccountCode }} · {{ saved.bankAccountName }}</dd></div>
            <div><dt>{{ 'fi.otherCollection.bankReference' | translate }}</dt><dd translate="no">{{ saved.bankReference }}</dd></div>
            <div><dt>{{ 'fi.otherCollection.businessDate' | translate }}</dt><dd>{{ saved.businessDate }}</dd></div>
            <div><dt>{{ 'fi.otherCollection.remark' | translate }}</dt><dd>{{ saved.remark || '—' }}</dd></div></dl>
          <div class="actions">
            @if (editable(saved.status) && canEdit) { <button nz-button type="button" (click)="edit()" data-testid="fi-oc-edit">{{ 'fi.otherCollection.edit' | translate }}</button> }
            @if (editable(saved.status) && canSubmit) { <button nz-button nzType="primary" type="button" (click)="action('submit')" [disabled]="busy()" data-testid="fi-oc-submit">{{ 'fi.otherCollection.submit' | translate }}</button> }
            @if (saved.status === 'Pending' && canSubmit) { <button nz-button type="button" (click)="action('withdraw')" [disabled]="busy()" data-testid="fi-oc-withdraw">{{ 'fi.otherCollection.withdraw' | translate }}</button> }
            @if (editable(saved.status) && canDelete) { <button nz-button nzDanger type="button" (click)="action('delete')" [disabled]="busy()" data-testid="fi-oc-delete">{{ 'fi.otherCollection.delete' | translate }}</button> }
          </div>
        }
      }
    </section>`,
  styles: `:host{display:block;min-width:0}.editor{display:grid;gap:16px;padding:24px;border:1px solid var(--erp-color-border);border-radius:8px;background:var(--erp-color-bg-container);min-width:0}header{display:flex;justify-content:space-between;align-items:center;gap:16px}h2{font-size:18px;margin:0;text-wrap:balance}.summary{display:grid;grid-template-columns:repeat(auto-fit,minmax(180px,1fr));gap:12px;margin:0}.summary div{min-width:0}.summary dt{color:var(--erp-color-text-secondary)}.summary dd{margin:0;overflow-wrap:anywhere}.hint{color:var(--erp-color-text-secondary)}.required{color:var(--erp-color-error-text)}.form{display:grid;grid-template-columns:repeat(2,minmax(0,1fr));gap:8px 16px}.form label,.form .choice{display:grid;gap:4px;min-width:0;align-content:start}.form select,.form input[type=date]{background:var(--erp-color-bg-container);color:var(--erp-color-text);border:1px solid var(--erp-color-border);border-radius:4px;padding:4px}.form small{color:var(--erp-color-error-text)}.recover{display:flex;justify-content:flex-start}.actions{display:flex;flex-wrap:wrap;gap:8px;grid-column:1/-1}button:focus-visible,input:focus-visible,select:focus-visible,textarea:focus-visible{outline:2px solid var(--erp-color-primary);outline-offset:2px}@media(max-width:767px){.form{grid-template-columns:1fr}}`,
})
export class OtherCollectionEditor implements OnInit {
  readonly collectionId = input<number | null>(null);
  readonly changed = output<void>(); readonly dismissed = output<void>();
  /** Emits the deleted document number so the list can confirm the removal after the editor closes. */
  readonly deleted = output<string>();
  private readonly api = inject(OtherCollectionService);
  private readonly categoriesApi = inject(IncomeExpenseCategoryService);
  private readonly fundsApi = inject(FundAccountService);
  private readonly permission = inject(PermissionService);
  private readonly translate = inject(TranslateService);
  readonly canEdit = this.permission.has('AR.OTHER_COLLECTION.EDIT');
  readonly canSubmit = this.permission.has('AR.OTHER_COLLECTION.SUBMIT');
  readonly canDelete = this.permission.has('AR.OTHER_COLLECTION.DELETE');
  readonly detail = signal<OtherCollectionDetail | null>(null);
  readonly documentId = signal<number | null>(null);
  readonly loading = signal(false); readonly busy = signal(false); readonly editing = signal(true);
  readonly error = signal<string | null>(null); readonly traceId = signal<string | null>(null);
  readonly optionError = signal<string | null>(null);
  readonly issues = signal<OtherCollectionIssues>({});
  readonly notice = signal<{ key: string; params?: Record<string, string>; warning: boolean } | null>(null);
  readonly categories = signal<IncomeExpenseCategory[]>([]); readonly categoryTotal = signal(0);
  readonly funds = signal<FundAccount[]>([]); readonly fundTotal = signal(0);
  draft = emptyDraft(); categorySearch = ''; fundSearch = '';
  private categoryPage = 0; private fundPage = 0; private original = '';

  ngOnInit(): void { this.documentId.set(this.collectionId()); this.loadCategories(); this.loadFunds(); if (this.documentId() !== null) this.loadDetail();
    else this.original = JSON.stringify(this.draft); }
  @HostListener('window:beforeunload', ['$event']) beforeUnload(event: BeforeUnloadEvent): void {
    if (this.dirty()) event.preventDefault();
  }
  statusKey(status: OtherCollectionStatus): string { return `fi.otherCollection.state.${status.toLowerCase()}`; }
  money(value: string): string { return formatDecimalText(value, 'en-US'); }
  editable(status: OtherCollectionStatus): boolean { return status === 'Draft' || status === 'Rejected'; }
  hasCategory(id: number): boolean { return this.categories().some(x => x.id === id && x.isActive); }
  hasFund(id: number): boolean { return this.funds().some(x => x.id === id && x.isActive); }
  dirty(): boolean { return this.editing() && JSON.stringify(this.draft) !== this.original; }
  confirmDiscard(): boolean { return window.confirm(this.translate.instant('fi.otherCollection.discard')); }
  close(): void {
    if (this.dirty() && !this.confirmDiscard()) return;
    this.dismissed.emit();
  }
  cancelEdit(): void {
    if (this.dirty() && !this.confirmDiscard()) return;
    this.editing.set(false); this.error.set(null); this.issues.set({});
  }
  reload(): void {
    if (this.dirty() && !this.confirmDiscard()) return;
    this.loadDetail();
  }
  loadCategories(more = false): void {
    if (!more) { this.categoryPage = 0; this.categories.set([]); }
    this.categoriesApi.list({ page: this.categoryPage + 1, pageSize: 100, keyword: this.categorySearch,
      direction: 'Income' }).subscribe({ next: result => {
        this.categoryPage++; this.categoryTotal.set(result.totalCount);
        this.categories.set([...this.categories(), ...result.items]); this.optionError.set(null);
      }, error: e => this.optionError.set(this.categoriesApi.errorKey(e)) });
  }
  loadFunds(more = false): void {
    if (!more) { this.fundPage = 0; this.funds.set([]); }
    this.fundsApi.list({ page: this.fundPage + 1, pageSize: 100, keyword: this.fundSearch }).subscribe({ next: result => {
      this.fundPage++; this.fundTotal.set(result.totalCount);
      this.funds.set([...this.funds(), ...result.items]); this.optionError.set(null);
    }, error: e => this.optionError.set(this.fundsApi.errorKey(e)) });
  }
  loadDetail(): void {
    const id = this.documentId(); if (id === null) return;
    this.loading.set(true); this.error.set(null);
    this.api.detail(id).subscribe({ next: saved => { this.detail.set(saved); this.copy(saved); this.editing.set(false);
      this.loading.set(false); }, error: e => { this.handleError(e); this.loading.set(false); } });
  }
  private copy(saved: OtherCollectionDetail): void {
    this.draft = { payerDescription: saved.payerDescription, incomeCategoryId: saved.incomeCategoryId,
      bankAccountId: saved.bankAccountId, bankReference: saved.bankReference, businessDate: saved.businessDate,
      amount: saved.amount, remark: saved.remark ?? '' };
    this.original = JSON.stringify(this.draft); this.issues.set({});
  }
  edit(): void { if (this.detail() && this.editable(this.detail()!.status) && this.canEdit) this.editing.set(true); }
  save(): void {
    if (this.busy()) return;
    const issues = otherCollectionIssues(this.draft); this.issues.set(issues);
    if (Object.keys(issues).length) { this.focusFirstIssue(issues); return; }
    this.busy.set(true); this.error.set(null); this.notice.set(null);
    const clean = { ...this.draft, payerDescription: this.draft.payerDescription.trim(),
      bankReference: this.draft.bankReference.trim(), amount: this.draft.amount.trim(), remark: this.draft.remark?.trim() || null };
    const saved = this.detail();
    const request = saved ? this.api.update(saved.id, saved.version, clean) : this.api.create(clean);
    request.subscribe({ next: result => {
      this.busy.set(false); this.documentId.set(result.id); this.editing.set(false);
      this.notice.set({ key: 'fi.otherCollection.saved', warning: false }); this.changed.emit(); this.loadDetail();
    }, error: e => { this.busy.set(false); this.handleError(e); } });
  }
  action(kind: 'submit' | 'withdraw' | 'delete'): void {
    const saved = this.detail(); if (!saved || this.busy()) return;
    if (kind === 'delete' && !window.confirm(this.translate.instant('fi.otherCollection.confirmDelete'))) return;
    if (kind === 'submit' && !this.editable(saved.status)) return;
    if (kind === 'withdraw' && saved.status !== 'Pending') return;
    if (kind === 'delete' && !this.editable(saved.status)) return;
    this.busy.set(true); this.error.set(null); this.notice.set(null);
    const request: Observable<unknown> = kind === 'delete' ? this.api.remove(saved.id, saved.version)
      : kind === 'submit' ? this.api.submit(saved.id, saved.version) : this.api.withdraw(saved.id, saved.version);
    request.subscribe({ next: result => { this.busy.set(false); this.changed.emit();
      if (kind === 'delete') { this.deleted.emit(saved.documentNo); this.dismissed.emit(); return; }
      this.notice.set({ key: this.actionNoticeKey(kind, (result as OtherCollectionWorkflowResult | null)?.status),
        params: { no: saved.documentNo }, warning: false });
      this.loadDetail();
    }, error: e => { this.busy.set(false); this.handleError(e); } });
  }
  /** Zero-step workflows approve and post inside the submit call, so the notice follows the returned status. */
  private actionNoticeKey(kind: 'submit' | 'withdraw', status: OtherCollectionStatus | undefined): string {
    if (kind === 'withdraw') return 'fi.otherCollection.withdrawn';
    return status === 'Posted' || status === 'Approved' ? 'fi.otherCollection.submittedPosted' : 'fi.otherCollection.submitted';
  }
  /** Reloading only helps when the saved row moved on or the server failed; input errors are fixed in place. */
  reloadHelps(): boolean {
    const key = this.error() ?? '';
    return !key.startsWith('fi.otherCollection.error.') || RELOAD_ERRORS.has(key);
  }
  private handleError(error: unknown): void {
    this.error.set(this.api.errorKey(error)); this.traceId.set(apiErrorTraceId(error));
    if (this.error() === 'fi.otherCollection.error.reference') {
      // The reason is shown once, beside the reference field; repeating it in the header adds noise (WU-FI-007c4b).
      this.error.set(null); this.traceId.set(null);
      const issues: OtherCollectionIssues = { bankReference: 'duplicate' }; this.issues.set(issues); this.focusFirstIssue(issues); return;
    }
    if (error instanceof HttpErrorResponse && error.status === 400) {
      const fields = (error.error as { errors?: Record<string, unknown> } | null)?.errors ?? {};
      const issues: OtherCollectionIssues = {};
      for (const field of Object.keys(fields) as (keyof OtherCollectionDraft)[]) {
        if (field in this.draft) issues[field] = `${field}Invalid`;
      }
      this.issues.set(issues); this.focusFirstIssue(issues);
    }
  }
  private focusFirstIssue(issues: OtherCollectionIssues): void {
    const field = Object.keys(issues)[0];
    const id: Record<string, string> = { payerDescription: 'fi-oc-payer', incomeCategoryId: 'fi-oc-category',
      bankAccountId: 'fi-oc-fund', bankReference: 'fi-oc-reference', businessDate: 'fi-oc-date', amount: 'fi-oc-amount' };
    if (id[field]) document.querySelector<HTMLElement>(`[data-testid="${id[field]}"]`)?.focus();
  }
}
