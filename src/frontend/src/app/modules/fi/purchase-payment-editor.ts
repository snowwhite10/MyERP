import { HttpErrorResponse } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, HostListener, inject, input, OnInit, output, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { NzAlertModule } from 'ng-zorro-antd/alert';
import { NzButtonModule } from 'ng-zorro-antd/button';
import { NzInputModule } from 'ng-zorro-antd/input';
import { Observable } from 'rxjs';
import { PermissionService } from '../../core/auth/permission.service';
import { apiErrorTraceId } from '../../core/http/api-error';
import { ApiErrorDisplay } from '../../shared/api-error-display';
import { formatDecimalText } from '../../shared/decimal-text';
import { FundAccount, FundAccountService } from '../md/fund-setup.service';
import { Supplier, SupplierService } from '../md/supplier.service';
import { purchasePaymentIssues, PurchasePaymentIssues } from './purchase-payment-draft';
import { PurchasePaymentDetail, PurchasePaymentDraft, PurchasePaymentService, PurchasePaymentStatus,
  PurchasePaymentWorkflowResult } from './purchase-payment.service';

const emptyDraft = (): PurchasePaymentDraft => ({ supplierId: 0, bankAccountId: 0, bankReference: '', businessDate: '',
  amount: '', remark: '' });

const RELOAD_ERRORS = new Set(['fi.purchasePayment.error.version', 'fi.purchasePayment.error.missing', 'fi.purchasePayment.error.status']);
/** Field each server or client issue belongs to, for focus (ui-conventions B4). */
const FIELD_TEST_IDS: Record<string, string> = { supplierId: 'fi-pp-supplier', bankAccountId: 'fi-pp-fund',
  bankReference: 'fi-pp-reference', businessDate: 'fi-pp-date', amount: 'fi-pp-amount' };

/**
 * One purchase payment's saved detail and version-bound operations (interfaces 6.8 Create / 6.9 Edit, WU-FI-006c1);
 * the list owns navigation and refresh. Posting creates an unapplied payment only: no notice claims AP was settled.
 */
@Component({
  selector: 'erp-purchase-payment-editor',
  imports: [FormsModule, TranslatePipe, NzAlertModule, NzButtonModule, NzInputModule, ApiErrorDisplay],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <section class="editor" [attr.aria-label]="'fi.purchasePayment.detailTitle' | translate" data-testid="fi-pp-editor">
      <header><h2>{{ (documentId() === null ? 'fi.purchasePayment.createTitle' : 'fi.purchasePayment.detailTitle') | translate }}</h2>
        <button nz-button type="button" (click)="close()" data-testid="fi-pp-close">{{ 'fi.purchasePayment.close' | translate }}</button></header>
      @if (loading()) { <p role="status">{{ 'fi.purchasePayment.loading' | translate }}</p> }
      @if (busy()) { <p role="status" aria-live="polite">{{ 'fi.purchasePayment.working' | translate }}</p> }
      @if (notice(); as message) { <nz-alert [nzType]="message.warning ? 'warning' : 'success'" [nzMessage]="message.key | translate: message.params"
        nzShowIcon role="status" aria-live="polite" data-testid="fi-pp-notice" /> }
      @if (error()) { <erp-api-error-display [messageKey]="error()!" [traceId]="traceId()" data-testid="fi-pp-write-error" />
        @if (documentId() !== null && reloadHelps()) { <div class="recover"><button nz-button type="button" (click)="reload()" data-testid="fi-pp-reload">{{ 'fi.purchasePayment.reload' | translate }}</button></div> }
      }
      @if (detail(); as saved) {
        <dl class="summary"><div><dt>{{ 'fi.purchasePayment.documentNo' | translate }}</dt><dd translate="no" data-testid="fi-pp-saved-no">{{ saved.documentNo }}</dd></div>
          <div><dt>{{ 'fi.purchasePayment.status' | translate }}</dt><dd data-testid="fi-pp-saved-status">{{ statusKey(saved.status) | translate }}</dd></div>
          <div><dt>{{ 'fi.purchasePayment.amount' | translate }}</dt><dd class="num" data-testid="fi-pp-saved-amount">{{ money(saved.amount) }} {{ saved.currency }}</dd></div>
          <div><dt>{{ 'fi.purchasePayment.unapplied' | translate }}</dt><dd class="num" data-testid="fi-pp-saved-unapplied">@if (saved.unappliedAmount !== null) { {{ money(saved.unappliedAmount) }} {{ saved.currency }} }
            @else { <span class="muted">{{ 'fi.purchasePayment.notPosted' | translate }}</span> }</dd></div>
          <div><dt>{{ 'fi.purchasePayment.journal' | translate }}</dt><dd translate="no" data-testid="fi-pp-saved-journal">{{ saved.journalId ? '#' + saved.journalId : '—' }}</dd></div></dl>
      }
      @if (!loading() && (documentId() === null || detail())) {
        @if (editing()) {
          <form (ngSubmit)="save()" class="form" novalidate data-testid="fi-pp-form">
            <p class="hint full">{{ 'fi.purchasePayment.currencyHint' | translate }}</p>
            <div class="choice"><label for="fi-pp-supplier"><span>{{ 'fi.purchasePayment.supplier' | translate }} <span class="required" aria-hidden="true">*</span></span></label>
              <div class="finder"><input nz-input name="supplierSearch" autocomplete="off" [(ngModel)]="supplierSearch"
                [attr.aria-label]="'fi.purchasePayment.supplierSearch' | translate" [placeholder]="'fi.purchasePayment.supplierSearch' | translate" />
                <button nz-button type="button" (click)="loadSuppliers()">{{ 'fi.purchasePayment.find' | translate }}</button></div>
              <select id="fi-pp-supplier" name="supplier" [(ngModel)]="draft.supplierId" data-testid="fi-pp-supplier" required [attr.aria-invalid]="!!issues().supplierId">
                <option [ngValue]="0">{{ 'fi.purchasePayment.chooseSupplier' | translate }}</option>
                @if (detail(); as saved) { @if (!hasSupplier(saved.supplierId)) {
                  <option [ngValue]="saved.supplierId">{{ label(saved.supplierCode, saved.supplierName, saved.supplierId) }}</option> } }
                @for (supplier of suppliers(); track supplier.id) { @if (usableSupplier(supplier)) {
                  <option [ngValue]="supplier.id">{{ supplier.code }} · {{ supplier.name }}</option> } }
              </select>
              @if (issues().supplierId) { <small role="alert">{{ 'fi.purchasePayment.validation.supplierRequired' | translate }}</small> }
              @if (suppliers().length < supplierTotal()) { <button nz-button type="button" (click)="loadSuppliers(true)">{{ 'fi.purchasePayment.more' | translate }}</button> }</div>
            <div class="choice"><label for="fi-pp-fund"><span>{{ 'fi.purchasePayment.fundAccount' | translate }} <span class="required" aria-hidden="true">*</span></span></label>
              <div class="finder"><input nz-input name="fundSearch" autocomplete="off" [(ngModel)]="fundSearch"
                [attr.aria-label]="'fi.purchasePayment.fundSearch' | translate" [placeholder]="'fi.purchasePayment.fundSearch' | translate" />
                <button nz-button type="button" (click)="loadFunds()">{{ 'fi.purchasePayment.find' | translate }}</button></div>
              <select id="fi-pp-fund" name="fund" [(ngModel)]="draft.bankAccountId" data-testid="fi-pp-fund" required [attr.aria-invalid]="!!issues().bankAccountId">
                <option [ngValue]="0">{{ 'fi.purchasePayment.chooseFund' | translate }}</option>
                @if (detail(); as saved) { @if (!hasFund(saved.bankAccountId)) {
                  <option [ngValue]="saved.bankAccountId">{{ label(saved.bankAccountCode, saved.bankAccountName, saved.bankAccountId) }}</option> } }
                @for (fund of funds(); track fund.id) { @if (fund.isActive) {
                  <option [ngValue]="fund.id">{{ fund.code }} · {{ fund.name }}</option> } }
              </select>
              @if (issues().bankAccountId) { <small role="alert">{{ 'fi.purchasePayment.validation.fundRequired' | translate }}</small> }
              @if (funds().length < fundTotal()) { <button nz-button type="button" (click)="loadFunds(true)">{{ 'fi.purchasePayment.more' | translate }}</button> }</div>
            @if (optionError()) { <erp-api-error-display class="full" [messageKey]="optionError()!" data-testid="fi-pp-option-error" /> }
            <label><span>{{ 'fi.purchasePayment.bankReference' | translate }} <span class="required" aria-hidden="true">*</span></span><input nz-input name="reference" autocomplete="off" spellcheck="false"
              maxlength="50" required [(ngModel)]="draft.bankReference" data-testid="fi-pp-reference" [attr.aria-invalid]="!!issues().bankReference" />
              @if (issues().bankReference) { <small role="alert" data-testid="fi-pp-reference-error">{{ (issues().bankReference === 'duplicate' ? 'fi.purchasePayment.error.reference'
              : 'fi.purchasePayment.validation.referenceInvalid') | translate }}</small> }</label>
            <label><span>{{ 'fi.purchasePayment.businessDate' | translate }} <span class="required" aria-hidden="true">*</span></span><input name="date" type="date" required [(ngModel)]="draft.businessDate"
              data-testid="fi-pp-date" [attr.aria-invalid]="!!issues().businessDate" />
              @if (issues().businessDate) { <small role="alert">{{ 'fi.purchasePayment.validation.dateInvalid' | translate }}</small> }</label>
            <label><span>{{ 'fi.purchasePayment.amount' | translate }} <span class="required" aria-hidden="true">*</span></span><input nz-input name="amount" type="text" inputmode="decimal" autocomplete="off" required
              [(ngModel)]="draft.amount" data-testid="fi-pp-amount" [attr.aria-invalid]="!!issues().amount" />
              @if (issues().amount) { <small role="alert">{{ 'fi.purchasePayment.validation.amountInvalid' | translate }}</small> }</label>
            <label>{{ 'fi.purchasePayment.remark' | translate }}<textarea nz-input name="remark" autocomplete="off" maxlength="500" [(ngModel)]="draft.remark" data-testid="fi-pp-remark"></textarea>
              @if (issues().remark) { <small role="alert">{{ 'fi.purchasePayment.validation.remarkInvalid' | translate }}</small> }</label>
            <div class="actions"><button nz-button nzType="primary" type="submit" [disabled]="busy()" data-testid="fi-pp-save">
              {{ (busy() ? 'fi.purchasePayment.saving' : 'fi.purchasePayment.save') | translate }}</button>
              @if (documentId() !== null) { <button nz-button type="button" (click)="cancelEdit()" [disabled]="busy()">{{ 'fi.purchasePayment.cancel' | translate }}</button> }
            </div>
          </form>
        } @else if (detail(); as saved) {
          @if (!editable(saved.status)) { <p class="hint">{{ 'fi.purchasePayment.readOnlyState' | translate }}</p> }
          <dl class="summary"><div><dt>{{ 'fi.purchasePayment.supplier' | translate }}</dt><dd>{{ label(saved.supplierCode, saved.supplierName, saved.supplierId) }}</dd></div>
            <div><dt>{{ 'fi.purchasePayment.fundAccount' | translate }}</dt><dd>{{ label(saved.bankAccountCode, saved.bankAccountName, saved.bankAccountId) }}</dd></div>
            <div><dt>{{ 'fi.purchasePayment.bankReference' | translate }}</dt><dd translate="no">{{ saved.bankReference }}</dd></div>
            <div><dt>{{ 'fi.purchasePayment.businessDate' | translate }}</dt><dd>{{ saved.businessDate }}</dd></div>
            <div><dt>{{ 'fi.purchasePayment.remark' | translate }}</dt><dd>{{ saved.remark || '—' }}</dd></div></dl>
          <div class="actions">
            @if (editable(saved.status) && canEdit) { <button nz-button type="button" (click)="edit()" data-testid="fi-pp-edit">{{ 'fi.purchasePayment.edit' | translate }}</button> }
            @if (editable(saved.status) && canSubmit) { <button nz-button nzType="primary" type="button" (click)="action('submit')" [disabled]="busy()" data-testid="fi-pp-submit">{{ 'fi.purchasePayment.submit' | translate }}</button> }
            @if (saved.status === 'Pending' && canSubmit) { <button nz-button type="button" (click)="action('withdraw')" [disabled]="busy()" data-testid="fi-pp-withdraw">{{ 'fi.purchasePayment.withdraw' | translate }}</button> }
            @if (editable(saved.status) && canDelete) { <button nz-button nzDanger type="button" (click)="action('delete')" [disabled]="busy()" data-testid="fi-pp-delete">{{ 'fi.purchasePayment.delete' | translate }}</button> }
          </div>
        }
      }
    </section>`,
  styles: `:host{display:block;min-width:0}.editor{display:grid;gap:16px;padding:24px;border:1px solid var(--erp-color-border);border-radius:8px;background:var(--erp-color-bg-container);min-width:0}header{display:flex;justify-content:space-between;align-items:center;gap:16px}h2{font-size:18px;margin:0;text-wrap:balance}.summary{display:grid;grid-template-columns:repeat(auto-fit,minmax(180px,1fr));gap:12px;margin:0}.summary div{min-width:0}.summary dt{color:var(--erp-color-text-secondary)}.summary dd{margin:0;overflow-wrap:anywhere}.num{font-variant-numeric:tabular-nums}.hint,.muted{margin:0;color:var(--erp-color-text-secondary)}.full{grid-column:1/-1}.required{color:var(--erp-color-error-text)}.form{display:grid;grid-template-columns:repeat(2,minmax(0,1fr));gap:8px 16px}.form label,.form .choice{display:grid;gap:4px;min-width:0;align-content:start}.finder{display:flex;gap:8px}.form select,.form input[type=date]{background:var(--erp-color-bg-container);color:var(--erp-color-text);border:1px solid var(--erp-color-border);border-radius:4px;padding:4px}.form small{color:var(--erp-color-error-text)}.recover{display:flex;justify-content:flex-start}.actions{display:flex;flex-wrap:wrap;gap:8px;grid-column:1/-1}button:focus-visible,input:focus-visible,select:focus-visible,textarea:focus-visible{outline:2px solid var(--erp-color-primary);outline-offset:2px}@media(max-width:767px){.form{grid-template-columns:1fr}}`,
})
export class PurchasePaymentEditor implements OnInit {
  readonly paymentId = input<number | null>(null);
  readonly changed = output<void>(); readonly dismissed = output<void>();
  /** Emits the deleted document number so the list can confirm the removal after the editor closes. */
  readonly deleted = output<string>();
  private readonly api = inject(PurchasePaymentService);
  private readonly suppliersApi = inject(SupplierService);
  private readonly fundsApi = inject(FundAccountService);
  private readonly permission = inject(PermissionService);
  private readonly translate = inject(TranslateService);
  readonly canEdit = this.permission.has('AP.PAYMENT.EDIT');
  readonly canSubmit = this.permission.has('AP.PAYMENT.SUBMIT');
  readonly canDelete = this.permission.has('AP.PAYMENT.DELETE');
  readonly detail = signal<PurchasePaymentDetail | null>(null);
  readonly documentId = signal<number | null>(null);
  readonly loading = signal(false); readonly busy = signal(false); readonly editing = signal(true);
  readonly error = signal<string | null>(null); readonly traceId = signal<string | null>(null);
  readonly optionError = signal<string | null>(null);
  readonly issues = signal<PurchasePaymentIssues>({});
  readonly notice = signal<{ key: string; params?: Record<string, string>; warning: boolean } | null>(null);
  readonly suppliers = signal<Supplier[]>([]); readonly supplierTotal = signal(0);
  readonly funds = signal<FundAccount[]>([]); readonly fundTotal = signal(0);
  draft = emptyDraft(); supplierSearch = ''; fundSearch = '';
  private supplierPage = 0; private fundPage = 0; private original = '';

  ngOnInit(): void {
    this.documentId.set(this.paymentId()); this.loadSuppliers(); this.loadFunds();
    if (this.documentId() !== null) this.loadDetail(); else this.original = JSON.stringify(this.draft);
  }
  @HostListener('window:beforeunload', ['$event']) beforeUnload(event: BeforeUnloadEvent): void {
    if (this.dirty()) event.preventDefault();
  }
  statusKey(status: PurchasePaymentStatus): string { return `fi.purchasePayment.state.${status.toLowerCase()}`; }
  money(value: string): string { return formatDecimalText(value, 'en-US'); }
  label(code: string | null, name: string | null, id: number): string { return code ? `${code} · ${name ?? ''}` : `#${id}`; }
  editable(status: PurchasePaymentStatus): boolean { return status === 'Draft' || status === 'Rejected'; }
  /** Only approved, active suppliers can be paid (the server re-checks with MD on save and submit). */
  usableSupplier(supplier: Supplier): boolean { return supplier.isActive && (supplier.reviewStatus ?? 'Approved') === 'Approved'; }
  hasSupplier(id: number): boolean { return this.suppliers().some(x => x.id === id && this.usableSupplier(x)); }
  hasFund(id: number): boolean { return this.funds().some(x => x.id === id && x.isActive); }
  dirty(): boolean { return this.editing() && JSON.stringify(this.draft) !== this.original; }
  close(): void {
    if (this.dirty() && !window.confirm(this.translate.instant('fi.purchasePayment.discard'))) return;
    this.dismissed.emit();
  }
  cancelEdit(): void {
    if (this.dirty() && !window.confirm(this.translate.instant('fi.purchasePayment.discard'))) return;
    const saved = this.detail(); if (saved) this.copy(saved);
    this.editing.set(false); this.error.set(null); this.issues.set({});
  }
  reload(): void {
    if (this.dirty() && !window.confirm(this.translate.instant('fi.purchasePayment.discard'))) return;
    this.loadDetail();
  }
  loadSuppliers(more = false): void {
    if (!more) { this.supplierPage = 0; this.suppliers.set([]); }
    this.suppliersApi.list({ page: this.supplierPage + 1, pageSize: 100, keyword: this.supplierSearch.trim() || undefined }).subscribe({
      next: result => { this.supplierPage++; this.supplierTotal.set(result.totalCount);
        this.suppliers.set([...this.suppliers(), ...result.items]); this.optionError.set(null); },
      error: e => this.optionError.set(this.suppliersApi.errorKey(e)) });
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
  private copy(saved: PurchasePaymentDetail): void {
    this.draft = { supplierId: saved.supplierId, bankAccountId: saved.bankAccountId, bankReference: saved.bankReference,
      businessDate: saved.businessDate, amount: saved.amount, remark: saved.remark ?? '' };
    this.original = JSON.stringify(this.draft); this.issues.set({});
  }
  edit(): void { const saved = this.detail(); if (saved && this.editable(saved.status) && this.canEdit) this.editing.set(true); }
  save(): void {
    if (this.busy()) return;
    const issues = purchasePaymentIssues(this.draft); this.issues.set(issues);
    if (Object.keys(issues).length) { this.focusFirstIssue(issues); return; }
    this.busy.set(true); this.error.set(null); this.notice.set(null);
    const clean: PurchasePaymentDraft = { ...this.draft, bankReference: this.draft.bankReference.trim(), amount: this.draft.amount.trim(),
      remark: this.draft.remark?.trim() || null };
    const saved = this.detail();
    const request = saved ? this.api.update(saved.id, saved.version, clean) : this.api.create(clean);
    request.subscribe({ next: result => {
      this.busy.set(false); this.documentId.set(result.id); this.editing.set(false);
      this.notice.set({ key: 'fi.purchasePayment.saved', warning: false }); this.changed.emit(); this.loadDetail();
    }, error: e => { this.busy.set(false); this.handleError(e); } });
  }
  action(kind: 'submit' | 'withdraw' | 'delete'): void {
    const saved = this.detail(); if (!saved || this.busy()) return;
    if (kind === 'withdraw' ? saved.status !== 'Pending' : !this.editable(saved.status)) return;
    if (kind === 'delete' && !window.confirm(this.translate.instant('fi.purchasePayment.confirmDelete'))) return;
    this.busy.set(true); this.error.set(null); this.notice.set(null);
    const request: Observable<unknown> = kind === 'delete' ? this.api.remove(saved.id, saved.version)
      : kind === 'submit' ? this.api.submit(saved.id, saved.version) : this.api.withdraw(saved.id, saved.version);
    request.subscribe({ next: result => { this.busy.set(false); this.changed.emit();
      if (kind === 'delete') { this.deleted.emit(saved.documentNo); this.dismissed.emit(); return; }
      this.notice.set({ key: this.actionNoticeKey(kind, (result as PurchasePaymentWorkflowResult | null)?.status),
        params: { no: saved.documentNo }, warning: false });
      this.loadDetail();
    }, error: e => { this.busy.set(false); this.handleError(e); if (RELOAD_ERRORS.has(this.error() ?? '')) this.changed.emit(); } });
  }
  /** A zero-step workflow approves and posts inside the submit call, so the notice follows the returned status. */
  private actionNoticeKey(kind: 'submit' | 'withdraw', status: PurchasePaymentStatus | undefined): string {
    if (kind === 'withdraw') return 'fi.purchasePayment.withdrawn';
    return status === 'Posted' || status === 'Approved' ? 'fi.purchasePayment.submittedPosted' : 'fi.purchasePayment.submitted';
  }
  /** Reloading only helps when the saved row moved on or the server failed; input errors are fixed in place. */
  reloadHelps(): boolean {
    const key = this.error() ?? '';
    return !key.startsWith('fi.purchasePayment.error.') || RELOAD_ERRORS.has(key);
  }
  private handleError(error: unknown): void {
    this.error.set(this.api.errorKey(error)); this.traceId.set(apiErrorTraceId(error));
    if (this.error() === 'fi.purchasePayment.error.reference' && this.editing()) {
      const issues: PurchasePaymentIssues = { bankReference: 'duplicate' }; this.issues.set(issues); this.focusFirstIssue(issues); return;
    }
    if (error instanceof HttpErrorResponse && error.status === 400) {
      const fields = (error.error as { errors?: Record<string, unknown> } | null)?.errors ?? {};
      const issues: PurchasePaymentIssues = {};
      const reasons: Record<string, string> = { supplierId: 'supplierRequired', bankAccountId: 'fundRequired',
        bankReference: 'referenceInvalid', businessDate: 'dateInvalid', amount: 'amountInvalid', remark: 'remarkInvalid' };
      for (const field of Object.keys(fields)) if (reasons[field]) issues[field as keyof PurchasePaymentDraft] = reasons[field];
      this.issues.set(issues); this.focusFirstIssue(issues);
    }
  }
  private focusFirstIssue(issues: PurchasePaymentIssues): void {
    const field = Object.keys(issues)[0];
    if (FIELD_TEST_IDS[field]) document.querySelector<HTMLElement>(`[data-testid="${FIELD_TEST_IDS[field]}"]`)?.focus();
  }
}
