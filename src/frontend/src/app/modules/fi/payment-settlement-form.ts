import { ChangeDetectionStrategy, ChangeDetectorRef, Component, effect, ElementRef, inject, signal, untracked } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { TranslatePipe } from '@ngx-translate/core';
import { map, of } from 'rxjs';
import { NzAlertModule } from 'ng-zorro-antd/alert';
import { NzButtonModule } from 'ng-zorro-antd/button';
import { NzInputModule } from 'ng-zorro-antd/input';
import { PermissionService } from '../../core/auth/permission.service';
import { CompanyContextService } from '../../core/company/company-context.service';
import { apiErrorTraceId, apiValidationDetails } from '../../core/http/api-error';
import { ApiErrorDisplay } from '../../shared/api-error-display';
import { isoDate } from '../../shared/date';
import { formatDecimalText } from '../../shared/decimal-text';
import { ErpDialogService } from '../../shared/dialogs/dialog.service';
import { HasUnsavedChanges } from '../../shared/document-page/unsaved-changes.guard';
import { amountUnits, unitsText } from './collection-settlement.service';
import {
  hasPaymentSettlementIssues, PAYMENT_SETTLEMENT_REMARK_MAX, PaymentSettlementDetail, PaymentSettlementDraft,
  PaymentSettlementDraftLine, paymentSettlementFieldErrors, PaymentSettlementHeaderField, PaymentSettlementIssues,
  paymentSettlementIssues, paymentSettlementLineErrors, paymentSettlementLineReasonKey, PaymentSettlementService,
  paymentSettlementTotalText,
} from './payment-settlement.service';
import { PurchasePaymentService, PurchasePaymentSummary } from './purchase-payment.service';
import { PurchaseSourceService, PurchaseSourceSummary } from './purchase-source.service';

const LIST = '/ap/payment-settlements';
/** The payable picker reads committed purchase sources with an open payable (ADR-257). */
export const PAYABLE_PICKER_PERMISSION = 'AP.PURCHASE_SOURCE.VIEW';
const empty = (): PaymentSettlementDraft => ({ paymentId: null, supplierId: null, businessDate: '', remark: '', lines: [] });
const noIssues = (): PaymentSettlementIssues => ({ header: {}, lines: {} });

/** Payment-level refusals shown under the payment field as well as in the error banner. */
const PAYMENT_CODES = ['FI.PAYMENT_SETTLEMENT.PAYMENT_NOT_POSTED', 'FI.PAYMENT_SETTLEMENT.PAYMENT_MISMATCH',
  'FI.PAYMENT_SETTLEMENT.PAYMENT_INSUFFICIENT'];
const STALE_CODES = ['COMMON.CONCURRENCY.CONFLICT', 'FI.PAYMENT_SETTLEMENT.INVALID_STATUS', 'FI.PAYMENT_SETTLEMENT.NOT_FOUND'];

/** A purchase source row that has a posted payable (the only ones the picker offers). */
type OpenPayableRow = PurchaseSourceSummary & { payableId: number; openBaseAmount: string };
const isOpenPayable = (row: PurchaseSourceSummary): row is OpenPayableRow => row.payableId !== null && row.openBaseAmount !== null;

/**
 * Purchase payment write-off create / edit (interface 6.11, WU-FI-006c2, REQ_F4116.6.2). The user chooses a posted payment
 * that still has an unapplied amount (`unappliedOnly`; its supplier decides which payables may be chosen), then adds that
 * supplier's open payables posted on or before the write-off date and types an exact amount per line. The total may not
 * exceed the payment's unapplied amount. Saving keeps a Draft without reserving anything (BR-FI-044); only Draft / Rejected
 * write-offs are editable. 400 `lines[i].*` and 422 `lineErrors` are shown on their line.
 */
@Component({
  selector: 'erp-payment-settlement-form',
  imports: [FormsModule, RouterLink, TranslatePipe, NzAlertModule, NzButtonModule, NzInputModule, ApiErrorDisplay],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <section class="settle-form">
      <header><h1>{{ (id ? 'fi.paymentSettlement.editTitle' : 'fi.paymentSettlement.createTitle') | translate }}
          @if (documentNo()) { <span class="doc-no" data-testid="fi-pset-form-no" translate="no">{{ documentNo() }}</span> }</h1>
        <a [routerLink]="list" data-testid="fi-pset-back">{{ 'fi.paymentSettlement.back' | translate }}</a></header>
      <p class="hint">{{ 'fi.paymentSettlement.formIntro' | translate }}</p>
      @if (loading()) { <p class="hint" role="status" data-testid="fi-pset-form-loading">{{ 'fi.paymentSettlement.loading' | translate }}</p> }
      @if (lockedKey()) { <nz-alert nzType="warning" nzShowIcon data-testid="fi-pset-form-locked" [nzMessage]="lockedKey()! | translate" /> }
      @if (rejected()) { <nz-alert nzType="info" nzShowIcon data-testid="fi-pset-form-rejected" [nzMessage]="'fi.paymentSettlement.rejectedHint' | translate" /> }
      @if (error()) {
        <erp-api-error-display data-testid="fi-pset-form-error" [messageKey]="error()!" [traceId]="traceId()" [details]="details()" />
        @if (stale()) { <button nz-button type="button" class="reload" data-testid="fi-pset-form-reload" (click)="reload()">{{ 'fi.paymentSettlement.reload' | translate }}</button> }
      }
      @if (!loading() && !loadFailed()) {
        <form class="fields" (ngSubmit)="save()" novalidate data-testid="fi-pset-form">
          <div class="field">
            <span class="label" id="fi-pset-payment-label">{{ 'fi.paymentSettlement.payment' | translate }} <span class="required" aria-hidden="true">*</span></span>
            <div class="picker" role="group" aria-labelledby="fi-pset-payment-label" [attr.aria-invalid]="!!headerIssue('paymentId')">
              <span data-testid="fi-pset-form-payment" translate="no">{{ paymentLabel() || ('fi.paymentSettlement.noPayment' | translate) }}</span>
              <button nz-button type="button" data-testid="fi-pset-payment-pick" [disabled]="!editable()" (click)="pickPayment()">{{ 'fi.paymentSettlement.choosePayment' | translate }}</button>
            </div>
            @if (supplierLabel()) { <span class="muted" data-testid="fi-pset-form-supplier">{{ 'fi.paymentSettlement.supplierOf' | translate: { supplier: supplierLabel() } }}</span> }
            @if (headerIssue('paymentId'); as key) { <p class="field-error" role="alert" data-testid="fi-pset-issue-paymentId">{{ key | translate }}</p> }
          </div>
          <div class="field">
            <label for="fi-pset-date">{{ 'fi.paymentSettlement.businessDate' | translate }} <span class="required" aria-hidden="true">*</span></label>
            <input nz-input id="fi-pset-date" name="businessDate" type="date" required [ngModel]="draft.businessDate" (ngModelChange)="dateChanged($event)" [disabled]="!editable()"
              data-testid="fi-pset-date" [nzStatus]="headerIssue('businessDate') ? 'error' : ''" [attr.aria-invalid]="!!headerIssue('businessDate')"
              aria-describedby="fi-pset-date-help" />
            <span class="muted" id="fi-pset-date-help">{{ 'fi.paymentSettlement.dateHelp' | translate }}</span>
            @if (headerIssue('businessDate'); as key) { <p class="field-error" role="alert" data-testid="fi-pset-issue-businessDate">{{ key | translate: { date: paymentDate() } }}</p> }
          </div>
          <div class="lines-head">
            <h2 id="fi-pset-lines-title">{{ 'fi.paymentSettlement.linesCaption' | translate }}</h2>
            <button nz-button type="button" data-testid="fi-pset-add-lines" [disabled]="!editable() || !draft.supplierId || !canPickPayables" (click)="pickPayables()"
              [attr.title]="addLinesBlockedKey() ? (addLinesBlockedKey()! | translate) : null">{{ 'fi.paymentSettlement.addLines' | translate }}</button>
          </div>
          @if (editable() && addLinesBlockedKey(); as key) { <p class="muted" data-testid="fi-pset-add-hint">{{ key | translate }}</p> }
          <div class="lines-wrap">
            <table class="lines" data-testid="fi-pset-form-lines" aria-labelledby="fi-pset-lines-title">
              <thead><tr>
                <th scope="col">{{ 'fi.paymentSettlement.payable' | translate }}</th>
                <th scope="col">{{ 'fi.paymentSettlement.postingDate' | translate }}</th>
                <th scope="col" class="num">{{ 'fi.paymentSettlement.openNow' | translate }}</th>
                <th scope="col" class="num">{{ 'fi.paymentSettlement.lineAmount' | translate }} <span class="required" aria-hidden="true">*</span></th>
                <th scope="col"><span class="sr-only">{{ 'fi.paymentSettlement.actions' | translate }}</span></th>
              </tr></thead>
              <tbody>
                @for (line of draft.lines; track line.payableId; let i = $index) {
                  <tr [attr.data-testid]="'fi-pset-form-line-' + line.payableId" [class.bad]="!!lineIssue(i)">
                    <td><span class="doc" translate="no">{{ payableRef(line) }}</span>
                      @if (!line.sourceDocumentNo && line.invoiceId !== null) { <span class="muted source"> {{ 'fi.paymentSettlement.sourceInvoice' | translate: { id: line.invoiceId } }}</span> }</td>
                    <td class="date">{{ line.postingDate ?? '—' }}</td>
                    <td class="num" [attr.data-testid]="'fi-pset-form-open-' + line.payableId">{{ line.openAmount !== null ? money(line.openAmount) : '—' }}</td>
                    <td class="amount-cell">
                      <input nz-input type="text" inputmode="decimal" autocomplete="off" [name]="'amount-' + line.payableId" [ngModel]="line.amount" (ngModelChange)="amountChanged(i, $event)"
                        [disabled]="!editable()" [attr.data-testid]="'fi-pset-form-amount-' + line.payableId" [nzStatus]="lineIssue(i) ? 'error' : ''"
                        [attr.aria-invalid]="!!lineIssue(i)" [attr.aria-label]="'fi.paymentSettlement.lineAmountFor' | translate: { payable: payableRef(line) }" />
                      @if (lineIssue(i); as key) { <p class="field-error" role="alert" [attr.data-testid]="'fi-pset-line-issue-' + line.payableId">{{ key | translate }}</p> }
                    </td>
                    <td><button nz-button nzType="link" nzDanger type="button" [disabled]="!editable()" [attr.data-testid]="'fi-pset-form-remove-' + line.payableId"
                      [attr.aria-label]="'fi.paymentSettlement.removeLineFor' | translate: { payable: payableRef(line) }" (click)="removeLine(i)">{{ 'fi.paymentSettlement.removeLine' | translate }}</button></td>
                  </tr>
                } @empty {
                  <tr><td colspan="5" class="muted empty" data-testid="fi-pset-form-no-lines">{{ 'fi.paymentSettlement.noLines' | translate }}</td></tr>
                }
              </tbody>
            </table>
          </div>
          @if (headerIssue('lines'); as key) { <p class="field-error" role="alert" data-testid="fi-pset-issue-lines">{{ key | translate: totals() }}</p> }
          <dl class="totals" data-testid="fi-pset-form-totals">
            <dt>{{ 'fi.paymentSettlement.formTotal' | translate }}</dt><dd class="num" data-testid="fi-pset-form-total">{{ money(total()) }}</dd>
            <dt>{{ 'fi.paymentSettlement.paymentUnapplied' | translate }}</dt><dd class="num" data-testid="fi-pset-form-unapplied">{{ paymentUnapplied() !== null ? money(paymentUnapplied()!) : '—' }}</dd>
            <dt>{{ 'fi.paymentSettlement.remainingAfter' | translate }}</dt><dd class="num" data-testid="fi-pset-form-remaining" [class.over]="overUnapplied()">{{ remaining() !== null ? money(remaining()!) : '—' }}</dd>
          </dl>
          <p class="muted">{{ 'fi.paymentSettlement.openNowHint' | translate }}</p>
          <div class="field">
            <label for="fi-pset-remark">{{ 'fi.paymentSettlement.remark' | translate }}</label>
            <textarea nz-input id="fi-pset-remark" name="remark" rows="2" [maxlength]="remarkMax" [(ngModel)]="draft.remark" [disabled]="!editable()"
              data-testid="fi-pset-remark" [attr.aria-invalid]="!!headerIssue('remark')"></textarea>
            @if (headerIssue('remark'); as key) { <p class="field-error" role="alert" data-testid="fi-pset-issue-remark">{{ key | translate: { max: remarkMax } }}</p> }
          </div>
          <div class="form-actions">
            <button nz-button nzType="primary" type="submit" data-testid="fi-pset-save" [nzLoading]="saving()" [disabled]="!editable()"
              [attr.title]="lockedKey() ? (lockedKey()! | translate) : null">{{ 'fi.paymentSettlement.save' | translate }}</button>
            <a nz-button [routerLink]="list">{{ 'fi.paymentSettlement.cancel' | translate }}</a>
          </div>
          <p class="muted">{{ 'fi.paymentSettlement.saveHint' | translate }}</p>
        </form>
      }
    </section>`,
  styles: `.settle-form{display:grid;gap:16px;color:var(--erp-color-text);min-width:0;max-width:960px}header{display:flex;gap:8px;align-items:center;justify-content:space-between;flex-wrap:wrap}h1{margin:0;font-size:20px;display:flex;gap:8px;align-items:baseline;flex-wrap:wrap}h2{margin:0;font-size:16px}.doc-no{font-size:14px;color:var(--erp-color-text-secondary);white-space:nowrap}.hint,.muted{margin:0;color:var(--erp-color-text-secondary)}.muted{font-size:12px}.fields{display:grid;gap:12px;padding:16px;border:1px solid var(--erp-color-border);border-radius:8px;background:var(--erp-color-bg-container);min-width:0}.field{display:grid;gap:4px;max-width:520px}.picker{display:flex;gap:8px;align-items:center;flex-wrap:wrap;min-width:0}.picker span{overflow-wrap:anywhere}.required,.field-error{color:var(--erp-color-error-text)}.field-error{margin:0}.lines-head{display:flex;gap:8px;align-items:center;justify-content:space-between;flex-wrap:wrap}.lines-wrap{overflow-x:auto;min-width:0}.lines{width:100%;border-collapse:collapse}.lines th,.lines td{padding:6px 8px;border-bottom:1px solid var(--erp-color-border);vertical-align:top}.lines th{font-weight:600;text-align:left}.lines th.num,.num{text-align:right;font-variant-numeric:tabular-nums;white-space:nowrap}.amount-cell{min-width:180px}.amount-cell input{text-align:right;font-variant-numeric:tabular-nums}.doc,.date{white-space:nowrap}.empty{text-align:center;padding:16px}.totals{display:grid;grid-template-columns:auto minmax(140px,max-content);gap:4px 16px;margin:0;justify-content:end}.totals dt{font-weight:600}.totals dd{margin:0}.over{color:var(--erp-color-error-text)}.sr-only{position:absolute;width:1px;height:1px;overflow:hidden;clip:rect(0 0 0 0);white-space:nowrap}.form-actions{display:flex;gap:8px;flex-wrap:wrap}.reload{justify-self:start}button:focus-visible,a:focus-visible,input:focus-visible,textarea:focus-visible{outline:2px solid var(--erp-color-primary);outline-offset:2px}`,
})
export class PaymentSettlementForm implements HasUnsavedChanges {
  payableRef(line: PaymentSettlementDraftLine): string { return line.sourceDocumentNo || `#${line.payableId}`; }
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly api = inject(PaymentSettlementService);
  private readonly payments = inject(PurchasePaymentService);
  private readonly sources = inject(PurchaseSourceService);
  private readonly dialogs = inject(ErpDialogService);
  private readonly company = inject(CompanyContextService);
  private readonly cdr = inject(ChangeDetectorRef);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);
  readonly list = LIST;
  readonly remarkMax = PAYMENT_SETTLEMENT_REMARK_MAX;
  readonly canPickPayables = inject(PermissionService).has(PAYABLE_PICKER_PERMISSION);
  readonly id = Number(this.route.snapshot.paramMap.get('id')) || null;
  readonly loading = signal(false); readonly loadFailed = signal(false); readonly saving = signal(false);
  readonly error = signal<string | null>(null); readonly traceId = signal<string | null>(null);
  readonly details = signal<readonly string[]>([]); readonly stale = signal(false);
  readonly issues = signal<PaymentSettlementIssues>(noIssues());
  readonly paymentLabel = signal(''); readonly supplierLabel = signal('');
  /** The chosen payment's unapplied amount when read (exact text); null when unknown or not posted. */
  readonly paymentUnapplied = signal<string | null>(null);
  /** The chosen payment's date (only known after choosing it here). */
  readonly paymentDate = signal<string | null>(null);
  readonly documentNo = signal(''); readonly lockedKey = signal<string | null>(null); readonly rejected = signal(false);
  draft: PaymentSettlementDraft = empty();
  private version = 0;
  private saved = JSON.stringify(empty());
  private epoch = 0;
  private skipFirstCompany = true;

  constructor() {
    effect(() => {
      this.company.current();
      untracked(() => {
        // Another company's payment and payable IDs mean nothing here: a switch while editing returns to the list.
        if (this.skipFirstCompany) { this.skipFirstCompany = false; this.start(); return; }
        this.epoch++; this.saved = JSON.stringify(this.draft); void this.router.navigateByUrl(LIST);
      });
    });
  }

  editable(): boolean { return !this.loading() && !this.lockedKey() && !this.saving(); }
  /** Why "Add payables" cannot be used now (shown as tooltip and hint), or null when it can. */
  addLinesBlockedKey(): string | null {
    if (!this.canPickPayables) return 'fi.paymentSettlement.addLinesNoPermission';
    return this.draft.supplierId ? null : 'fi.paymentSettlement.addLinesNeedsPayment';
  }
  headerIssue(field: PaymentSettlementHeaderField): string | null { return this.issueKey(this.issues().header[field]); }
  lineIssue(index: number): string | null { return this.issueKey(this.issues().lines[index]); }
  hasUnsavedChanges(): boolean { return !this.lockedKey() && JSON.stringify(this.draft) !== this.saved; }
  money(value: string): string { return formatDecimalText(value, 'en-US'); }
  total(): string { return paymentSettlementTotalText(this.draft); }
  remaining(): string | null {
    const unapplied = amountUnits(this.paymentUnapplied());
    return unapplied === null ? null : unitsText(unapplied - amountUnits(this.total())!);
  }
  overUnapplied(): boolean { return (this.remaining() ?? '').startsWith('-'); }
  totals(): Record<string, string> { return { total: this.money(this.total()), unapplied: this.money(this.paymentUnapplied() ?? '0') }; }

  reload(): void { this.start(); }

  private issueKey(key: string | undefined): string | null {
    if (!key) return null;
    return key.includes('.') ? key : `fi.paymentSettlement.issue.${key}`;
  }

  private start(): void {
    const epoch = ++this.epoch;
    this.error.set(null); this.traceId.set(null); this.details.set([]); this.stale.set(false); this.issues.set(noIssues());
    if (!this.id) { this.draft.businessDate ||= isoDate(new Date()); this.saved = JSON.stringify(this.draft); return; }
    this.loading.set(true); this.loadFailed.set(false);
    this.api.get(this.id).subscribe({
      next: detail => { if (epoch === this.epoch) this.apply(detail); },
      error: e => { if (epoch !== this.epoch) return; this.loading.set(false); this.loadFailed.set(true); this.fail(e); },
    });
  }

  private apply(detail: PaymentSettlementDetail): void {
    this.version = detail.version;
    this.documentNo.set(detail.documentNo);
    this.draft = { paymentId: detail.paymentId, supplierId: detail.supplierId, businessDate: detail.businessDate,
      remark: detail.remark ?? '', lines: detail.lines.map(line => ({ payableId: line.payableId, amount: line.amount,
        openAmount: line.payableOpenAmount, invoiceId: line.purchaseInvoiceId ?? null, postingDate: line.postingDate ?? null,
        sourceDocumentNo: line.sourceDocumentNo ?? null })) };
    this.saved = JSON.stringify(this.draft);
    this.paymentLabel.set(detail.paymentDocumentNo ?? `#${detail.paymentId}`);
    this.supplierLabel.set(this.party(detail));
    this.paymentUnapplied.set(detail.paymentUnappliedAmount);
    this.paymentDate.set(null);
    const editable = detail.status === 'Draft' || detail.status === 'Rejected';
    this.lockedKey.set(editable ? null : `fi.paymentSettlement.lockedHint.${detail.status.toLowerCase()}`);
    this.rejected.set(detail.status === 'Rejected');
    this.loading.set(false);
    this.cdr.markForCheck();
  }

  pickPayment(): void {
    const epoch = this.epoch;
    this.dialogs.select<PurchasePaymentSummary>({ titleKey: 'fi.paymentSettlement.choosePayment',
      columns: [{ key: 'documentNo', labelKey: 'fi.paymentSettlement.documentNo', value: row => row.documentNo },
        { key: 'supplier', labelKey: 'fi.paymentSettlement.supplier', value: row => this.party(row) },
        { key: 'businessDate', labelKey: 'fi.paymentSettlement.paymentDate', value: row => row.businessDate },
        { key: 'unapplied', labelKey: 'fi.paymentSettlement.paymentUnapplied', value: row => `${this.money(row.unappliedAmount ?? '0')} ${row.currency}` }],
      load: query => this.payments.list({ ...query, status: 'Posted', unappliedOnly: true }), rowKey: row => row.id }).subscribe(rows => {
      const payment = rows?.[0];
      if (epoch !== this.epoch || !payment) return;
      // Payables belong to one supplier: lines chosen for another supplier's payment cannot stay.
      if (this.draft.supplierId !== null && this.draft.supplierId !== payment.supplierId) this.draft.lines = [];
      this.draft.paymentId = payment.id; this.draft.supplierId = payment.supplierId;
      this.paymentLabel.set(payment.documentNo); this.supplierLabel.set(this.party(payment));
      this.paymentUnapplied.set(payment.unappliedAmount); this.paymentDate.set(payment.businessDate);
      if (this.draft.businessDate && this.draft.businessDate < payment.businessDate) this.draft.businessDate = payment.businessDate;
      this.issues.update(current => ({ header: { ...current.header, paymentId: undefined, businessDate: undefined }, lines: current.lines }));
      this.cdr.markForCheck();
    });
  }

  pickPayables(): void {
    const supplierId = this.draft.supplierId;
    if (!supplierId || !this.editable() || !this.canPickPayables) return;
    const epoch = this.epoch;
    const to = /^\d{4}-\d{2}-\d{2}$/.test(this.draft.businessDate) ? this.draft.businessDate : undefined;
    this.dialogs.select<OpenPayableRow>({ titleKey: 'fi.paymentSettlement.choosePayables', multiple: true,
      columns: [{ key: 'payableId', labelKey: 'fi.paymentSettlement.payable', value: row => row.sourceDocumentNo || `#${row.payableId}` },
        { key: 'source', labelKey: 'fi.paymentSettlement.source', value: row => `#${row.sourceId}` },
        { key: 'postingDate', labelKey: 'fi.paymentSettlement.postingDate', value: row => row.businessDate },
        { key: 'openAmount', labelKey: 'fi.paymentSettlement.openNow', value: row => `${this.money(row.openBaseAmount)} ${row.baseCurrency}` }],
      searchPlaceholderKey: 'fi.paymentSettlement.payableSearchHint', descriptionKey: 'fi.paymentSettlement.payablePickerHint',
      load: query => {
        // The source list has no keyword search: the box takes a purchase invoice ID; any other text matches nothing.
        const keyword = query.keyword.trim();
        if (keyword && !/^[1-9]\d{0,15}$/.test(keyword)) return of({ items: [], totalCount: 0, page: query.page, pageSize: query.pageSize });
        return this.sources.list({ page: query.page, pageSize: query.pageSize, supplierId, to, openOnly: true, sort: 'businessDate',
          sourceId: keyword ? Number(keyword) : undefined }).pipe(map(result => ({ ...result, items: result.items.filter(isOpenPayable) })));
      },
      rowKey: row => row.payableId }).subscribe(rows => {
      if (epoch !== this.epoch || !rows?.length) return;
      // A new line starts with what can still be applied: its open amount, capped by the payment's unapplied amount left.
      let left = amountUnits(this.remaining());
      for (const row of rows) {
        if (this.draft.lines.some(line => line.payableId === row.payableId)) continue;
        const open = amountUnits(row.openBaseAmount) ?? 0n;
        const amount = left === null ? open : (left > 0n ? (open < left ? open : left) : 0n);
        if (left !== null) left -= amount;
        this.draft.lines.push({ payableId: row.payableId, amount: amount > 0n ? unitsText(amount) : '', openAmount: row.openBaseAmount,
          invoiceId: row.sourceId, postingDate: row.businessDate, sourceDocumentNo: row.sourceDocumentNo ?? null });
      }
      this.issues.update(current => ({ header: { ...current.header, lines: undefined }, lines: {} }));
      this.cdr.markForCheck();
    });
  }

  /** A changed amount drops that line's reason and re-checks the total, so no message describes a corrected value. */
  amountChanged(index: number, value: string): void {
    const line = this.draft.lines[index];
    if (!line) return;
    line.amount = value ?? '';
    this.issues.update(current => {
      const lines = { ...current.lines };
      delete lines[index];
      const header = { ...current.header };
      if (header.lines === 'exceedsUnapplied' || header.lines === 'invalid')
        header.lines = paymentSettlementIssues(this.draft, this.paymentUnapplied(), this.paymentDate()).header.lines;
      return { header, lines };
    });
  }

  dateChanged(value: string): void {
    this.draft.businessDate = value ?? '';
    this.issues.update(current => ({ header: { ...current.header, businessDate: undefined }, lines: current.lines }));
  }

  removeLine(index: number): void {
    if (!this.editable()) return;
    this.draft.lines.splice(index, 1);
    this.issues.update(current => ({ header: { ...current.header, lines: undefined }, lines: {} }));
  }

  save(): void {
    if (this.saving() || !this.editable()) return;
    this.error.set(null); this.traceId.set(null); this.details.set([]); this.stale.set(false);
    const issues = paymentSettlementIssues(this.draft, this.paymentUnapplied(), this.paymentDate());
    this.issues.set(issues);
    if (hasPaymentSettlementIssues(issues)) { this.focusFirstIssue(); return; }
    const epoch = this.epoch;
    this.saving.set(true);
    const request = this.id ? this.api.update(this.id, this.version, this.draft) : this.api.create(this.draft);
    request.subscribe({
      next: saved => {
        if (epoch !== this.epoch) return;
        this.saving.set(false); this.saved = JSON.stringify(this.draft);
        void this.router.navigateByUrl(LIST, { state: { paymentSettlementSaved: { no: saved.documentNo, created: !this.id,
          total: saved.totalAmount, currency: saved.currency, count: saved.lines.length } } });
      },
      error: e => {
        if (epoch !== this.epoch) return;
        this.saving.set(false); this.fail(e);
        this.issues.set(this.serverIssues(e));
        if (paymentSettlementLineErrors(e).length) this.refreshOpenAmounts(epoch);
        const code = (e?.error as { errorCode?: string } | null)?.errorCode ?? '';
        this.stale.set(STALE_CODES.includes(code));
        // The form does not reload by itself, so the shared "latest status is shown" wording would mislead here.
        if (code === 'FI.PAYMENT_SETTLEMENT.INVALID_STATUS') this.error.set('fi.paymentSettlement.statusChanged');
        this.focusFirstIssue();
      },
    });
  }

  /** 400 fields and 422 refusals placed on their field or line (lines matched by payable: the server orders them by ID). */
  private serverIssues(error: unknown): PaymentSettlementIssues {
    const result = noIssues();
    const fields = paymentSettlementFieldErrors(error);
    for (const field of fields.header) result.header[field] = 'invalid';
    for (const [index, field] of Object.entries(fields.lines))
      result.lines[Number(index)] = field === 'payableId' ? 'payableInvalid' : 'invalid';
    for (const lineError of paymentSettlementLineErrors(error)) {
      const index = this.draft.lines.findIndex(line => line.payableId === lineError.payableId);
      if (index >= 0) result.lines[index] = paymentSettlementLineReasonKey(lineError.reason);
    }
    const code = ((error as { error?: { errorCode?: string } } | null)?.error?.errorCode) ?? '';
    if (PAYMENT_CODES.includes(code)) result.header.paymentId = `errors.${code}`;
    return result;
  }

  /**
   * After the server refused lines, "Open now" is re-read so the user sees what can still be applied (another write-off may
   * have reduced it): the supplier's open payables (any date, 200 per page, at most 5 pages = the 1000-line limit); a line
   * no longer listed has nothing open. Lines are only refreshed, never removed or re-amounted.
   */
  private refreshOpenAmounts(epoch: number, page = 1, found = new Map<number, string>()): void {
    const supplierId = this.draft.supplierId;
    if (!supplierId || !this.canPickPayables) return;
    this.sources.list({ page, pageSize: 200, supplierId, openOnly: true }).subscribe({
      next: result => {
        if (epoch !== this.epoch) return;
        for (const row of result.items) if (isOpenPayable(row)) found.set(row.payableId, row.openBaseAmount);
        if (page * 200 < result.totalCount && page < 5) { this.refreshOpenAmounts(epoch, page + 1, found); return; }
        for (const line of this.draft.lines) line.openAmount = found.get(line.payableId) ?? '0';
        this.cdr.markForCheck();
      },
      // The refusal itself is already shown; a failed refresh keeps the amounts read before.
      error: () => undefined,
    });
  }

  private fail(error: unknown): void {
    this.error.set(this.api.errorKey(error)); this.traceId.set(apiErrorTraceId(error)); this.details.set(apiValidationDetails(error));
  }
  private party(row: { supplierCode: string | null; supplierName: string | null; supplierId: number }): string {
    return row.supplierCode ? `${row.supplierCode} · ${row.supplierName ?? ''}` : `#${row.supplierId}`;
  }
  private focusFirstIssue(): void {
    const { header, lines } = this.issues();
    let testId: string | null = null;
    if (header.paymentId) testId = 'fi-pset-payment-pick';
    else if (header.businessDate) testId = 'fi-pset-date';
    else {
      const index = this.draft.lines.findIndex((_, i) => lines[i]);
      if (index >= 0) testId = `fi-pset-form-amount-${this.draft.lines[index].payableId}`;
      else if (header.lines) testId = 'fi-pset-add-lines';
      else if (header.remark) testId = 'fi-pset-remark';
    }
    if (testId) setTimeout(() => this.host.nativeElement.querySelector<HTMLElement>(`[data-testid="${testId}"]`)?.focus());
  }
}
