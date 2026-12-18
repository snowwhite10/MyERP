import { ChangeDetectionStrategy, ChangeDetectorRef, Component, effect, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormsModule } from '@angular/forms';
import { HttpErrorResponse } from '@angular/common/http';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { NzButtonModule } from 'ng-zorro-antd/button';
import { CompanyContextService } from '../../core/company/company-context.service';
import { PermissionService } from '../../core/auth/permission.service';
import { apiErrorKey, apiErrorTraceId } from '../../core/http/api-error';
import { ApiErrorDisplay } from '../../shared/api-error-display';
import { validIsoDate } from '../../shared/date';
import { formatDecimalText, trimDecimalText } from '../../shared/decimal-text';
import { ErpDialogService } from '../../shared/dialogs/dialog.service';
import { HasUnsavedChanges } from '../../shared/document-page/unsaved-changes.guard';
import { compareDecimalText } from './purchase-order-form';
import { PURCHASE_INVOICE_ERROR_CODES, PurchaseInvoiceDetail, PurchaseInvoiceDraft, PurchaseInvoiceLineAmounts, PurchaseInvoiceLineDraft,
  PurchaseInvoiceOrderLineOption, PurchaseInvoiceOrderOption, PurchaseInvoiceService, PurchaseInvoiceStatus, invoicedLines,
  invoiceLineNumbers, purchaseInvoiceLineAmounts, sumAmountText } from './purchase-invoice.service';

/** Positive quantity: up to 13 integer digits and 6 decimals (decimal(19,6), BR-PUR-036c). */
const QUANTITY = /^(?:0|[1-9]\d{0,12})(?:\.\d{1,6})?$/;
/** Unit price: zero allowed, below 10^13, at most 6 decimals. */
const PRICE = /^(?:0|[1-9]\d{0,12})(?:\.\d{1,6})?$/;
/** Tax rate: 0–100 with at most 4 decimals. */
const RATE = /^(?:0|[1-9]\d?|100)(?:\.\d{1,4})?$/;
/** Amounts are decimal(19,4): every line amount and every total stays below 10^15. */
const AMOUNT_LIMIT = '1000000000000000';
const NUMBER_MAX = 80;
const MAX_LINES = 1000;
/** Control / format characters and lone surrogates are refused by BR-PUR-036a. */
const INVISIBLE = /[\p{Cc}\p{Cf}]/u;
const LONE_SURROGATE = /[\uD800-\uDBFF](?![\uDC00-\uDFFF])|(?<![\uD800-\uDBFF])[\uDC00-\uDFFF]/;
/** Save refusals the form explains in its own words ("not saved") rather than with the MATCH / POST wording. */
const FORM_CODES = ['PUR.INVOICE.INVALID_HEADER', 'PUR.INVOICE.INVALID_NUMBER', 'PUR.INVOICE.INVALID_LINES',
  'PUR.INVOICE.INVALID_SOURCE_IDENTITY', 'PUR.INVOICE.INVALID_AMOUNT_SOURCE', 'PUR.INVOICE.INVALID_SOURCE_QUANTITY',
  'PUR.INVOICE.INVALID_REQUEST_QUANTITY', 'PUR.INVOICE.NUMBER_EXISTS', 'PUR.INVOICE.NOT_DRAFT', 'PUR.INVOICE.NOT_FOUND',
  'PUR.INVOICE.DRAFT_LOCK_UNAVAILABLE'];
export const PURCHASE_INVOICE_FORM_ERROR_CODES = [...PURCHASE_INVOICE_ERROR_CODES, 'PUR.INVOICE.INVALID_HEADER',
  'PUR.INVOICE.INVALID_NUMBER', 'PUR.INVOICE.INVALID_LINES', 'PUR.INVOICE.NUMBER_EXISTS', 'PUR.INVOICE.NOT_DRAFT'];
/** Refusals meaning the saved invoice changed underneath the screen: explain, then re-read it. */
const RELOAD_CODES = ['PUR.INVOICE.NOT_DRAFT', 'PUR.INVOICE.NOT_FOUND'];
/** Refusals after which the order's receipt lines are re-read (typed input kept). */
const REFRESH_CODES = ['PUR.INVOICE.INVALID_SOURCE_IDENTITY', 'PUR.INVOICE.INVALID_AMOUNT_SOURCE'];
/** Refusals that belong to the supplier invoice number field. */
const NUMBER_CODES = ['PUR.INVOICE.NUMBER_EXISTS', 'PUR.INVOICE.INVALID_NUMBER'];
const FIELD_LABEL: Record<string, string> = { quantity: 'quantity', unitPrice: 'unitPrice', taxRatePercent: 'taxRate', net: 'net',
  tax: 'tax', gross: 'gross', receiptLineId: 'receiptLine', lineNumber: 'quantity', supplierInvoiceNumber: 'number',
  businessDate: 'businessDate', purchaseOrderId: 'order' };

const positiveId = (value: number | null) => Number.isSafeInteger(value) && (value ?? 0) > 0;
const validQuantity = (text: string) => QUANTITY.test(text) && /[1-9]/.test(text);
const validRate = (text: string) => RATE.test(text) && compareDecimalText(text, '100') <= 0;

/** Why the supplier invoice number cannot be saved (BR-PUR-036a), or null. Length counts UTF-16 units of the trimmed text. */
export function supplierInvoiceNumberIssue(value: string): 'required' | 'tooLong' | 'invalid' | null {
  const trimmed = value.trim();
  if (!trimmed) return 'required';
  if (INVISIBLE.test(value) || LONE_SURROGATE.test(value)) return 'invalid';
  return trimmed.length > NUMBER_MAX ? 'tooLong' : null;
}

/** Amounts of a row whose quantity, price and rate are all valid; null otherwise (nothing to show yet). */
export function invoiceRowAmounts(line: PurchaseInvoiceLineDraft): PurchaseInvoiceLineAmounts | null {
  const q = line.quantity.trim(); const p = line.unitPrice.trim(); const r = line.taxRatePercent.trim();
  return validQuantity(q) && PRICE.test(p) && validRate(r) ? purchaseInvoiceLineAmounts(q, p, r) : null;
}

/**
 * Field paths of every local problem in display order (mirrors PurchaseInvoiceDraftInput.Validate and PurchaseInvoiceDraftLines),
 * so all can be explained at once. Only invoiced rows (non-blank quantity) are checked.
 */
export function purchaseInvoiceFieldErrors(draft: PurchaseInvoiceDraft): string[] {
  const errors: string[] = [];
  if (!positiveId(draft.purchaseOrderId)) errors.push('purchaseOrderId');
  const number = supplierInvoiceNumberIssue(draft.supplierInvoiceNumber);
  if (number) errors.push(`supplierInvoiceNumber.${number}`);
  if (!validIsoDate(draft.businessDate)) errors.push('businessDate');
  const invoiced = invoicedLines(draft);
  if (draft.purchaseOrderId && (invoiced.length < 1 || invoiced.length > MAX_LINES)) errors.push('lines');
  const totals: PurchaseInvoiceLineAmounts[] = [];
  draft.lines.forEach((line, i) => {
    if (!line.quantity.trim()) return;
    const key = `lines.${i}`;
    if (!validQuantity(line.quantity.trim())) errors.push(`${key}.quantity`);
    if (!PRICE.test(line.unitPrice.trim())) errors.push(`${key}.unitPrice`);
    if (!validRate(line.taxRatePercent.trim())) errors.push(`${key}.taxRatePercent`);
    const amounts = invoiceRowAmounts(line);
    if (amounts && compareAmount(amounts.gross, AMOUNT_LIMIT) >= 0) errors.push(`${key}.amount`);
    else if (amounts) totals.push(amounts);
  });
  if (totals.length && compareAmount(sumAmountText(totals.map(a => a.gross)), AMOUNT_LIMIT) >= 0) errors.push('totals');
  return errors;
}
const compareAmount = (a: string, b: string) => compareDecimalText(a, b);

/**
 * 介面 4.20／4.21 Purchase Invoice Create / Edit Interface (WU-PUR-008c2b, REQ_F4114.8.2): choose an Approved purchase order with
 * an invoiceable Posted receipt line, type the supplier's invoice number (80 characters at most) and date, then per receipt line the
 * invoiced quantity (blank = not invoiced), unit price and tax rate — prefilled from the order and editable. Net / tax / gross are
 * computed live with the same 4-decimal rounding the server rechecks. A draft reserves nothing; MATCH on 4.19 checks quantities
 * and compares prices with the order. Only a Draft invoice can be revised.
 */
@Component({
  selector: 'erp-purchase-invoice-form',
  imports: [FormsModule, RouterLink, TranslatePipe, NzButtonModule, ApiErrorDisplay],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <section class="iv-form" data-testid="pur-iv-form">
      <header>
        @if (id) { <h1 data-testid="pur-iv-form-title">{{ 'pur.invoice.form.editTitle' | translate:{ number: savedNumber() ?? ('#' + id) } }}</h1>
          @if (canView) { <a routerLink="/pur/purchase-invoices" [queryParams]="{ id }" data-testid="pur-iv-form-back">{{ 'pur.invoice.form.backToDetail' | translate }}</a> } }
        @else { <h1 data-testid="pur-iv-form-title">{{ 'pur.invoice.form.createTitle' | translate }}</h1>
          @if (canView) { <a routerLink="/pur/purchase-invoices" data-testid="pur-iv-form-back">{{ 'pur.invoice.form.back' | translate }}</a> } }</header>
      @if (error()) { <erp-api-error-display [messageKey]="error()!" [traceId]="errorTrace()" [details]="errorDetails()" data-testid="pur-iv-form-error" /> }
      @if (conflicted()) { <div><button nz-button type="button" (click)="confirmReload()" data-testid="pur-iv-form-reload">{{ 'pur.invoice.form.reload' | translate }}</button></div> }
      @if (saved(); as s) { <p role="status" class="success" data-testid="pur-iv-form-success">{{ savedKey() | translate:s }}</p> }
      @if (loading()) { <p role="status" class="hint" data-testid="pur-iv-form-loading">{{ 'pur.invoice.form.loading' | translate }}</p> }
      @else if (loadError(); as e) { <erp-api-error-display [messageKey]="e.key" [traceId]="e.traceId" data-testid="pur-iv-form-load-error" /> }
      @else if (status() && !editable()) { <p role="status" class="warning notice" data-testid="pur-iv-form-not-editable">{{ 'pur.invoice.form.notEditable' | translate:{ status: ('pur.invoice.state.' + status()!.toLowerCase() | translate) } }}</p> }
      @if (ready()) {
      <p class="hint">{{ 'pur.invoice.form.draftNote' | translate }}</p>
      <div class="header-fields">
        <div><span class="label">{{ 'pur.invoice.form.order' | translate }} <span class="required" aria-hidden="true">*</span></span>
          @if (id) { <span class="locked-value" data-testid="pur-iv-form-order-locked">{{ orderLabel() }}</span>
            <p class="hint">{{ 'pur.invoice.form.orderLocked' | translate }}</p> }
          @else { <button nz-button type="button" class="picker" (click)="chooseOrder()" [disabled]="saving()" data-testid="pur-iv-form-order"
            [attr.aria-label]="'pur.invoice.form.chooseOrder' | translate" [attr.aria-invalid]="fieldError('purchaseOrderId')" [attr.title]="orderLabel()">{{ orderLabel() }}</button> }
          @if (fieldError('purchaseOrderId')) { <p class="field-error" role="alert" data-testid="pur-iv-form-order-error">{{ 'pur.invoice.form.issue.purchaseOrderId' | translate }}</p> }</div>
        <div><label><span>{{ 'pur.invoice.form.number' | translate }} <span class="required" aria-hidden="true">*</span></span>
          <input type="text" name="ivNumber" autocomplete="off" spellcheck="false" [attr.maxlength]="numberMax" [(ngModel)]="draft.supplierInvoiceNumber" [disabled]="saving()"
            [attr.aria-invalid]="!!numberIssue()" aria-describedby="pur-iv-number-hint" data-testid="pur-iv-form-number" /></label>
          <span class="hint" id="pur-iv-number-hint">{{ 'pur.invoice.form.numberHint' | translate:{ max: numberMax } }}</span>
          @if (numberIssue(); as m) { <p class="field-error" role="alert" data-testid="pur-iv-form-number-error">{{ m }}</p> }</div>
        <div><label><span>{{ 'pur.invoice.form.businessDate' | translate }} <span class="required" aria-hidden="true">*</span></span>
          <input type="date" name="ivBusinessDate" autocomplete="off" [(ngModel)]="draft.businessDate" [disabled]="saving()"
            [attr.aria-invalid]="fieldError('businessDate')" data-testid="pur-iv-form-date" /></label>
          @if (fieldError('businessDate')) { <p class="field-error" role="alert" data-testid="pur-iv-form-date-error">{{ 'pur.invoice.form.issue.businessDate' | translate }}</p> }</div>
        @if (order(); as o) { <div><span class="label">{{ 'pur.invoice.form.supplier' | translate }}</span>
          <span class="locked-value" data-testid="pur-iv-form-supplier">{{ supplierLabel(o) }} · {{ o.currency }}</span></div> }
      </div>
      @if (linesLoading()) { <p role="status" class="hint" data-testid="pur-iv-form-lines-loading">{{ 'pur.invoice.form.linesLoading' | translate }}</p> }
      @else if (linesError(); as e) { <erp-api-error-display [messageKey]="e.key" [traceId]="e.traceId" data-testid="pur-iv-form-lines-error" /> }
      @else if (!order()) { <p class="hint" data-testid="pur-iv-form-order-hint">{{ 'pur.invoice.form.orderHint' | translate }}</p> }
      @else {
      <h2>{{ 'pur.invoice.form.lines' | translate }}</h2>
      <p class="hint">{{ 'pur.invoice.form.linesNote' | translate }}</p>
      @if (fieldError('lines')) { <p class="field-error" role="alert" data-testid="pur-iv-form-lines-issue">{{ 'pur.invoice.form.issue.lines' | translate:{ max: maxLines } }}</p> }
      @if (draft.lines.length === 0) { <p class="warning" data-testid="pur-iv-form-no-open">{{ 'pur.invoice.form.noInvoiceable' | translate }}</p> }
      @for (line of draft.lines; track line; let i = $index) { @let o = optionOf(line); @let a = amounts(line);
        <fieldset class="line" [class.invoiced]="!!line.quantity.trim()" [attr.data-testid]="'pur-iv-form-line-' + i">
          <legend>{{ 'pur.invoice.form.receiptLineNo' | translate:{ receipt: o?.receiptDocumentNo ?? '—', date: o?.receiptDate ?? '—', line: o?.receiptLineNumber ?? line.receiptLineId, orderLine: o?.orderLineNumber ?? '—' } }}
            @if (line.lineNo) { · <span [attr.data-testid]="'pur-iv-form-invoice-line-' + i">{{ 'pur.invoice.form.invoiceLine' | translate:{ line: line.lineNo } }}</span> }</legend>
          <div class="material"><strong [attr.data-testid]="'pur-iv-form-material-' + i">{{ materialLabel(o, line) }}</strong>
            <span class="hint numeric" [attr.data-testid]="'pur-iv-form-open-' + i">{{ 'pur.invoice.form.openDetail' | translate:{
              received: qty(o?.receivedQuantity), returned: qty(o?.postedReturned), pending: qty(o?.pendingReturnReserved),
              invoiced: qty(o?.postedInvoiced), matched: qty(o?.matchedReserved), invoiceable: qty(o?.invoiceableQuantity) } }}</span>
            <span class="hint numeric" [attr.data-testid]="'pur-iv-form-baseline-' + i">{{ 'pur.invoice.form.baseline' | translate:{ price: qty(o?.unitPrice), rate: qty(o?.taxRatePercent) } }}</span></div>
          <div><label><span>{{ 'pur.invoice.form.quantity' | translate }}</span>
            <input type="text" inputmode="decimal" [name]="'ivQty' + i" autocomplete="off" [(ngModel)]="line.quantity" [disabled]="saving()"
              [placeholder]="'pur.invoice.form.quantityPlaceholder' | translate" [attr.aria-invalid]="fieldError('lines.' + i + '.quantity')"
              [attr.data-testid]="'pur-iv-form-quantity-' + i" /></label>
            @if (fieldError('lines.' + i + '.quantity')) { <p class="field-error" role="alert" [attr.data-testid]="'pur-iv-form-quantity-error-' + i">{{ 'pur.invoice.form.issue.quantity' | translate }}</p> }
            @if (overInvoiceable(line)) { <p class="warning" [attr.data-testid]="'pur-iv-form-over-' + i">{{ 'pur.invoice.form.overInvoiceable' | translate:{ invoiceable: qty(o?.invoiceableQuantity) } }}</p> }</div>
          <div><label><span>{{ 'pur.invoice.form.unitPrice' | translate }}</span>
            <input type="text" inputmode="decimal" [name]="'ivPrice' + i" autocomplete="off" [(ngModel)]="line.unitPrice" [disabled]="saving()"
              [attr.aria-invalid]="fieldError('lines.' + i + '.unitPrice')" [attr.data-testid]="'pur-iv-form-price-' + i" /></label>
            @if (fieldError('lines.' + i + '.unitPrice')) { <p class="field-error" role="alert" [attr.data-testid]="'pur-iv-form-price-error-' + i">{{ 'pur.invoice.form.issue.unitPrice' | translate }}</p> }
            @else if (priceDiffers(line)) { <p class="warning" [attr.data-testid]="'pur-iv-form-price-diff-' + i">{{ 'pur.invoice.form.priceDiffers' | translate:{ price: qty(o?.unitPrice) } }}</p> }</div>
          <div><label><span>{{ 'pur.invoice.form.taxRate' | translate }}</span>
            <input type="text" inputmode="decimal" [name]="'ivRate' + i" autocomplete="off" [(ngModel)]="line.taxRatePercent" [disabled]="saving()"
              [attr.aria-invalid]="fieldError('lines.' + i + '.taxRatePercent')" [attr.data-testid]="'pur-iv-form-rate-' + i" /></label>
            @if (fieldError('lines.' + i + '.taxRatePercent')) { <p class="field-error" role="alert" [attr.data-testid]="'pur-iv-form-rate-error-' + i">{{ 'pur.invoice.form.issue.taxRate' | translate }}</p> }
            @else if (rateDiffers(line)) { <p class="warning" [attr.data-testid]="'pur-iv-form-rate-diff-' + i">{{ 'pur.invoice.form.rateDiffers' | translate:{ rate: qty(o?.taxRatePercent) } }}</p> }</div>
          <div class="amounts numeric" [attr.data-testid]="'pur-iv-form-amounts-' + i">
            @if (a) { {{ 'pur.invoice.form.lineAmounts' | translate:{ net: money(a.net), tax: money(a.tax), gross: money(a.gross), currency: order()?.currency } }} }
            @else if (line.quantity.trim()) { <span class="hint">{{ 'pur.invoice.form.amountPending' | translate }}</span> }</div>
          @if (fieldError('lines.' + i + '.amount')) { <p class="field-error wide" role="alert" [attr.data-testid]="'pur-iv-form-amount-error-' + i">{{ 'pur.invoice.form.issue.amount' | translate }}</p> }
          @for (m of serverRowErrors(i); track m) { <p class="field-error wide" role="alert" [attr.data-testid]="'pur-iv-form-server-' + i">{{ m }}</p> }
        </fieldset>
      }
      <dl class="totals" data-testid="pur-iv-form-totals">
        <dt>{{ 'pur.invoice.totalNet' | translate }}</dt><dd data-testid="pur-iv-form-total-net">{{ money(totals().net) }} {{ order()?.currency }}</dd>
        <dt>{{ 'pur.invoice.totalTax' | translate }}</dt><dd data-testid="pur-iv-form-total-tax">{{ money(totals().tax) }} {{ order()?.currency }}</dd>
        <dt>{{ 'pur.invoice.totalGross' | translate }}</dt><dd data-testid="pur-iv-form-total-gross">{{ money(totals().gross) }} {{ order()?.currency }}</dd>
      </dl>
      @if (fieldError('totals')) { <p class="field-error" role="alert" data-testid="pur-iv-form-totals-error">{{ 'pur.invoice.form.issue.totals' | translate }}</p> }
      }
      <div class="actions">
        <button nz-button nzType="primary" type="button" (click)="save()" [disabled]="saving() || !order()"
          [attr.title]="saving() ? ('pur.invoice.busy' | translate) : !order() ? ('pur.invoice.form.orderHint' | translate) : null" data-testid="pur-iv-form-save">
          {{ (saving() ? 'pur.invoice.busy' : (id ? 'pur.invoice.form.saveRevision' : 'pur.invoice.form.save')) | translate }}</button>
      </div>
      }
    </section>`,
  styles: `.iv-form{display:grid;gap:16px;color:var(--erp-color-text)}header,.actions{display:flex;gap:12px;align-items:center;flex-wrap:wrap}
    header{justify-content:space-between}h1{margin:0;font-size:20px;text-wrap:balance;overflow-wrap:anywhere}h2{margin:0;font-size:16px}
    .header-fields{display:grid;grid-template-columns:repeat(4,minmax(160px,1fr));gap:12px}
    .header-fields label,.line label,.header-fields>div,.line>div{display:grid;gap:4px;min-width:0;align-content:start}
    .required{color:var(--erp-color-error-text)}
    .line{display:grid;grid-template-columns:minmax(220px,2fr) repeat(3,minmax(110px,1fr)) minmax(180px,1.4fr);gap:10px;align-items:start;
      padding:12px;margin:0;border:1px solid var(--erp-color-border);border-radius:4px;min-width:0}
    .line.invoiced{border-color:var(--erp-color-primary)}
    .line legend{font-size:13px;padding:0 4px;width:auto;border:0;margin:0;color:var(--erp-color-text-secondary,inherit)}
    .material{gap:2px!important}.material strong{overflow-wrap:anywhere}.wide{grid-column:1/-1}
    .amounts{align-self:start;padding-top:28px;overflow-wrap:anywhere}
    input,.picker{min-height:32px;width:100%;background:var(--erp-color-bg-container);color:var(--erp-color-text);border:1px solid var(--erp-color-border);border-radius:4px}
    input[type=text]{padding:0 8px}input:focus-visible,button:focus-visible{outline:2px solid var(--erp-color-primary);outline-offset:2px}
    .picker{overflow:hidden;text-overflow:ellipsis;white-space:nowrap;text-align:left}
    button:disabled{cursor:not-allowed}.picker:disabled{opacity:.6}input[inputmode=decimal],.numeric,.totals dd{font-variant-numeric:tabular-nums}
    [aria-invalid=true]{border-color:var(--erp-color-error-text)}.field-error{color:var(--erp-color-error-text);margin:2px 0;font-size:12px}
    .hint{margin:0;font-size:12px;color:var(--erp-color-text-secondary,inherit)}.warning{margin:2px 0;font-size:12px;color:var(--erp-color-warning-text,#ad6800)}
    .success{color:var(--erp-color-success);margin:0}.notice{font-size:13px}
    .locked-value{min-height:32px;display:flex;align-items:center;overflow-wrap:anywhere}
    .totals{display:grid;grid-template-columns:max-content max-content;gap:4px 16px;margin:0;justify-content:end}
    .totals dt{font-weight:600}.totals dd{margin:0;text-align:right}
    @media(max-width:1100px){.line,.header-fields{grid-template-columns:repeat(2,minmax(0,1fr))}.material{grid-column:1/-1}}`,
})
export class PurchaseInvoiceForm implements HasUnsavedChanges {
  private readonly router = inject(Router);
  private readonly api = inject(PurchaseInvoiceService);
  private readonly dialogs = inject(ErpDialogService);
  private readonly translate = inject(TranslateService);
  private readonly company = inject(CompanyContextService);
  private readonly permissions = inject(PermissionService);
  private readonly cdr = inject(ChangeDetectorRef);
  private readonly route = inject(ActivatedRoute);
  /** Revision mode (介面 4.21) when the route carries a saved invoice ID. */
  readonly id = Number(this.route.snapshot.paramMap.get('id')) || null;
  readonly canView = this.permissions.has('PUR.INVOICE.VIEW');
  readonly maxLines = MAX_LINES; readonly numberMax = NUMBER_MAX;
  readonly status = signal<PurchaseInvoiceStatus | null>(null); readonly savedNumber = signal<string | null>(null);
  readonly loading = signal(false); readonly loadError = signal<{ key: string; traceId: string | null } | null>(null);
  readonly conflicted = signal(false); readonly savedKey = signal('pur.invoice.form.saved');
  readonly error = signal<string | null>(null); readonly errorTrace = signal<string | null>(null);
  readonly errorDetails = signal<string[]>([]); readonly fieldErrors = signal<string[]>([]);
  /** Server reasons by local path (`supplierInvoiceNumber`, `lines.<row>`). */
  readonly serverFieldErrors = signal<Record<string, string[]>>({});
  readonly saving = signal(false);
  readonly saved = signal<{ number: string; count: number } | null>(null);
  readonly order = signal<PurchaseInvoiceOrderOption | null>(null);
  readonly linesLoading = signal(false);
  readonly linesError = signal<{ key: string; traceId: string | null } | null>(null);
  draft: PurchaseInvoiceDraft = this.emptyDraft();
  private version = 0; private firstNew = 1;
  private baseline = ''; private revision = 0;
  private lastServerError: unknown = null;
  private sent: PurchaseInvoiceLineDraft[] = [];
  private readonly options = new Map<number, PurchaseInvoiceOrderLineOption>();

  constructor() {
    this.translate.onLangChange.pipe(takeUntilDestroyed()).subscribe(() => { if (this.lastServerError) this.explain(this.lastServerError); });
    effect(() => { this.company.current(); this.reset(); });
  }

  private emptyDraft(): PurchaseInvoiceDraft {
    return { purchaseOrderId: null, supplierId: null, currency: '', supplierInvoiceNumber: '', businessDate: '', lines: [] };
  }
  /** Clears everything (also on company switch): an order of another company must never be saved. */
  private reset(): void {
    ++this.revision;
    this.draft = this.emptyDraft(); this.options.clear();
    this.order.set(null); this.linesLoading.set(false); this.linesError.set(null);
    this.clearErrors(); this.fieldErrors.set([]); this.saving.set(false);
    this.status.set(null); this.savedNumber.set(null); this.loadError.set(null); this.conflicted.set(false);
    this.version = 0; this.firstNew = 1;
    this.baseline = JSON.stringify(this.draft); this.cdr.markForCheck();
    if (this.id) this.load();
  }

  ready(): boolean { return !this.id || (!this.loading() && !this.loadError() && this.editable()); }
  /** PUT accepts only a Draft invoice (PUR.INVOICE.NOT_DRAFT otherwise). */
  editable(): boolean { return this.status() === 'Draft'; }
  fieldError(path: string): boolean { return this.fieldErrors().includes(path); }
  numberIssue(): string | null {
    const local = this.fieldErrors().find(f => f.startsWith('supplierInvoiceNumber.'));
    if (local) return this.translate.instant(`pur.invoice.form.issue.number.${local.split('.')[1]}`, { max: NUMBER_MAX });
    return this.serverFieldErrors()['supplierInvoiceNumber']?.[0] ?? null;
  }
  serverRowErrors(i: number): string[] { return this.serverFieldErrors()[`lines.${i}`] ?? []; }
  hasUnsavedChanges(): boolean { return JSON.stringify(this.draft) !== this.baseline; }
  qty(value: string | null | undefined): string { return value ? formatDecimalText(value) : '—'; }
  money(value: string): string { return formatDecimalText(value, 'en-US'); }
  optionOf(line: PurchaseInvoiceLineDraft): PurchaseInvoiceOrderLineOption | null { return this.options.get(line.receiptLineId) ?? null; }
  amounts(line: PurchaseInvoiceLineDraft): PurchaseInvoiceLineAmounts | null { return invoiceRowAmounts(line); }
  /** Live totals of every invoiced row with valid numbers. */
  totals(): PurchaseInvoiceLineAmounts {
    const all = invoicedLines(this.draft).map(invoiceRowAmounts).filter((a): a is PurchaseInvoiceLineAmounts => !!a);
    return { net: sumAmountText(all.map(a => a.net)), tax: sumAmountText(all.map(a => a.tax)), gross: sumAmountText(all.map(a => a.gross)) };
  }
  orderLabel(): string {
    const o = this.order();
    return o ? `${o.documentNo} · ${o.businessDate ?? '—'}` : this.draft.purchaseOrderId ? `#${this.draft.purchaseOrderId}`
      : this.translate.instant('pur.invoice.form.chooseOrder');
  }
  supplierLabel(o: PurchaseInvoiceOrderOption): string {
    return o.supplierCode ? `${o.supplierCode} · ${o.supplierName ?? ''}`.trim() : `#${o.supplierId}`;
  }
  materialLabel(o: PurchaseInvoiceOrderLineOption | null, line: PurchaseInvoiceLineDraft): string {
    return o?.materialCode ? `${o.materialCode} · ${o.materialName ?? ''}`.trim() : `#${o?.materialId ?? line.receiptLineId}`;
  }
  /** Above the invoiceable quantity: the draft saves, MATCH will refuse it (PUR.INVOICE.INSUFFICIENT_RECEIPT_QUANTITY). */
  overInvoiceable(line: PurchaseInvoiceLineDraft): boolean {
    const o = this.optionOf(line); const q = line.quantity.trim();
    return !!o && validQuantity(q) && compareDecimalText(q, o.invoiceableQuantity) > 0;
  }
  /** A valid price / rate on an invoiced row that differs from the order: MATCH will report a difference to resolve. */
  priceDiffers(line: PurchaseInvoiceLineDraft): boolean {
    const o = this.optionOf(line); const p = line.unitPrice.trim();
    return !!o && !!line.quantity.trim() && PRICE.test(p) && compareDecimalText(p, o.unitPrice) !== 0;
  }
  rateDiffers(line: PurchaseInvoiceLineDraft): boolean {
    const o = this.optionOf(line); const r = line.taxRatePercent.trim();
    return !!o && !!line.quantity.trim() && validRate(r) && compareDecimalText(r, o.taxRatePercent) !== 0;
  }

  /** Reads the saved invoice (EDIT scope) and its order's receipt lines; the order is shown read-only. */
  private load(): void {
    const revision = this.revision;
    this.loading.set(true); this.loadError.set(null);
    this.api.getForEdit(this.id!).subscribe({
      next: detail => {
        if (revision !== this.revision) return;
        this.version = detail.version; this.status.set(detail.status); this.savedNumber.set(detail.supplierInvoiceNumber);
        if (!this.editable()) { this.loading.set(false); this.cdr.markForCheck(); return; }
        this.api.orderLines(detail.purchaseOrderId).subscribe({
          next: result => { if (revision !== this.revision) return; this.loading.set(false);
            this.order.set(result.order); this.options.clear(); result.lines.forEach(l => this.options.set(l.receiptLineId, l));
            this.fill(detail, result.lines); this.cdr.markForCheck(); },
          error: (e: unknown) => { if (revision !== this.revision) return; this.loading.set(false);
            this.loadError.set({ key: this.formKey(e, 'pur.invoice.form.sourceUnavailable'), traceId: apiErrorTraceId(e) }); this.cdr.markForCheck(); },
        });
      },
      error: (e: unknown) => { if (revision !== this.revision) return; this.loading.set(false);
        this.loadError.set({ key: this.formKey(e), traceId: apiErrorTraceId(e) }); this.cdr.markForCheck(); },
    });
  }
  /** Saved rows first (also those with nothing left to invoice), then invoiceable receipt lines not yet on the invoice. */
  private fill(detail: PurchaseInvoiceDetail, lines: PurchaseInvoiceOrderLineOption[]): void {
    const saved = [...detail.lines].sort((a, b) => a.lineNo - b.lineNo).map(line => ({ lineNo: line.lineNo,
      receiptLineId: line.receiptLineId, quantity: trimDecimalText(line.quantity), unitPrice: trimDecimalText(line.unitPrice),
      taxRatePercent: trimDecimalText(line.taxRatePercent) }));
    const onInvoice = new Set(detail.lines.map(l => l.receiptLineId));
    this.firstNew = Math.max(0, ...detail.lines.map(l => l.lineNo)) + 1;
    this.draft = { purchaseOrderId: detail.purchaseOrderId, supplierId: detail.supplierId, currency: detail.currency,
      supplierInvoiceNumber: detail.supplierInvoiceNumber, businessDate: detail.businessDate ?? '',
      lines: [...saved, ...this.openRows(lines.filter(l => !onInvoice.has(l.receiptLineId)))] };
    this.fieldErrors.set([]);
    this.baseline = JSON.stringify(this.draft);
  }
  /** New rows for receipt lines with something left to invoice, prefilled with the order's saved price and tax rate. */
  private openRows(lines: PurchaseInvoiceOrderLineOption[]): PurchaseInvoiceLineDraft[] {
    return lines.filter(l => compareDecimalText(l.invoiceableQuantity, '0') > 0).map(l => ({ lineNo: null, receiptLineId: l.receiptLineId,
      quantity: '', unitPrice: trimDecimalText(l.unitPrice), taxRatePercent: trimDecimalText(l.taxRatePercent) }));
  }

  /** 409 version conflict: the user decides to drop the input and re-read the saved invoice (confirmed first). */
  confirmReload(): void {
    if (!this.id) return;
    this.dialogs.confirm({ titleKey: 'pur.invoice.form.reloadConfirm', contentKey: 'pur.invoice.form.reloadWarning',
      okKey: 'pur.invoice.form.reload' }).subscribe(confirmed => {
      if (!confirmed) return;
      this.clearErrors(); this.conflicted.set(false); this.load(); this.cdr.markForCheck();
    });
  }

  /** Choosing another order replaces every row; typed quantities / prices are discarded only after confirmation. */
  chooseOrder(): void {
    const revision = this.revision;
    this.dialogs.select<PurchaseInvoiceOrderOption>({ titleKey: 'pur.invoice.form.chooseOrder',
      columns: [{ key: 'documentNo', labelKey: 'pur.invoice.form.orderNo', value: row => row.documentNo },
        { key: 'businessDate', labelKey: 'pur.invoice.businessDate', value: row => row.businessDate ?? '—' },
        { key: 'supplier', labelKey: 'pur.invoice.supplier', value: row => this.supplierLabel(row) },
        { key: 'currency', labelKey: 'pur.invoice.form.currency', value: row => row.currency },
        { key: 'invoiceableLineCount', labelKey: 'pur.invoice.form.invoiceableLineCount', value: row => row.invoiceableLineCount }],
      load: query => this.api.orderOptions(query), rowKey: row => row.id, searchPlaceholderKey: 'pur.invoice.form.orderSearch',
      errorCodes: PURCHASE_INVOICE_FORM_ERROR_CODES }).subscribe(rows => {
      const chosen = rows?.[0];
      if (!chosen || revision !== this.revision || chosen.id === this.draft.purchaseOrderId) return;
      const typed = this.draft.lines.some(l => {
        const o = this.optionOf(l);
        return l.quantity.trim() || (o && (l.unitPrice !== trimDecimalText(o.unitPrice) || l.taxRatePercent !== trimDecimalText(o.taxRatePercent)));
      });
      if (!typed) { this.loadOrder(chosen); return; }
      this.dialogs.confirm({ titleKey: 'pur.invoice.form.changeOrderConfirm', contentKey: 'pur.invoice.form.changeOrderWarning',
        okKey: 'pur.invoice.form.changeOrder' }).subscribe(ok => { if (ok && revision === this.revision) this.loadOrder(chosen); });
    });
  }
  private loadOrder(chosen: PurchaseInvoiceOrderOption): void {
    const revision = this.revision;
    Object.assign(this.draft, { purchaseOrderId: chosen.id, supplierId: chosen.supplierId, currency: chosen.currency, lines: [] });
    this.order.set(chosen); this.options.clear();
    this.fieldErrors.set([]); this.clearErrors();
    this.linesLoading.set(true); this.linesError.set(null); this.cdr.markForCheck();
    this.api.orderLines(chosen.id).subscribe({
      next: result => { if (revision !== this.revision || this.draft.purchaseOrderId !== chosen.id) return;
        this.linesLoading.set(false); this.order.set(result.order);
        Object.assign(this.draft, { supplierId: result.order.supplierId, currency: result.order.currency });
        result.lines.forEach(l => this.options.set(l.receiptLineId, l)); this.draft.lines = this.openRows(result.lines); this.cdr.markForCheck(); },
      error: (e: unknown) => { if (revision !== this.revision || this.draft.purchaseOrderId !== chosen.id) return;
        this.linesLoading.set(false); this.order.set(null);
        Object.assign(this.draft, { purchaseOrderId: null, supplierId: null, currency: '' });
        this.linesError.set({ key: this.formKey(e, 'pur.invoice.form.sourceUnavailable'), traceId: apiErrorTraceId(e) }); this.cdr.markForCheck(); },
    });
  }
  /** After INVALID_SOURCE_IDENTITY / INVALID_AMOUNT_SOURCE the order's receipt lines are re-read (typed input kept). */
  private refreshOptions(): void {
    const id = this.draft.purchaseOrderId; const revision = this.revision;
    if (!id) return;
    this.api.orderLines(id).subscribe({
      next: result => { if (revision !== this.revision) return; this.order.set(result.order);
        result.lines.forEach(l => this.options.set(l.receiptLineId, l)); this.cdr.markForCheck(); },
      error: () => undefined,
    });
  }

  save(): void {
    if (this.saving() || !this.ready()) return;
    const errors = purchaseInvoiceFieldErrors(this.draft); this.fieldErrors.set(errors);
    this.clearErrors(); this.conflicted.set(false);
    if (errors.length) { this.error.set('pur.invoice.form.invalidForm'); this.focus(errors[0]); return; }
    this.saving.set(true);
    const revision = this.revision;
    this.sent = invoicedLines(this.draft);
    const number = this.draft.supplierInvoiceNumber.trim(); const count = this.sent.length;
    const request = this.id ? this.api.update(this.id, this.version, this.draft, this.firstNew) : this.api.create(this.draft);
    request.subscribe({
      next: saved => { if (revision !== this.revision) return;
        this.saving.set(false);
        const result = { number, count };
        const key = this.id ? 'pur.invoice.form.updated' : 'pur.invoice.form.saved';
        this.baseline = JSON.stringify(this.draft);
        this.dialogs.success(key, result);
        if (this.canView) { void this.router.navigateByUrl(`/pur/purchase-invoices?id=${saved.id}`); return; }
        if (this.id) { this.load(); } else { this.reset(); }
        this.savedKey.set(key); this.saved.set(result); this.cdr.markForCheck();
      },
      error: (e: unknown) => { if (revision !== this.revision) return;
        this.saving.set(false); this.explain(e);
        const code = this.code(e);
        if (this.id && e instanceof HttpErrorResponse && e.status === 409 && code === 'COMMON.CONCURRENCY.CONFLICT') this.conflicted.set(true);
        else if (this.id && (RELOAD_CODES.includes(code as string) || (e instanceof HttpErrorResponse && e.status === 404))) this.load();
        else if (REFRESH_CODES.includes(code as string)) this.refreshOptions();
        if (NUMBER_CODES.includes(code as string)) this.focus('supplierInvoiceNumber');
        this.cdr.markForCheck(); },
    });
  }

  private code(error: unknown): string | undefined {
    const code = error instanceof HttpErrorResponse ? (error.error as { errorCode?: unknown } | null)?.errorCode : undefined;
    return typeof code === 'string' ? code : undefined;
  }
  private focus(path: string): void {
    const parts = path.split('.');
    const map: Record<string, string> = { purchaseOrderId: 'pur-iv-form-order', supplierInvoiceNumber: 'pur-iv-form-number',
      businessDate: 'pur-iv-form-date', lines: 'pur-iv-form-quantity-0', totals: 'pur-iv-form-quantity-0' };
    const field: Record<string, string> = { quantity: 'quantity', unitPrice: 'price', taxRatePercent: 'rate', amount: 'quantity' };
    const id = map[parts[0]] ?? `pur-iv-form-${field[parts[2]] ?? 'quantity'}-${parts[1]}`;
    setTimeout(() => document.querySelector<HTMLElement>(`[data-testid="${id}"]`)?.focus());
  }
  private clearErrors(): void {
    this.error.set(null); this.errorTrace.set(null); this.errorDetails.set([]); this.serverFieldErrors.set({});
    this.lastServerError = null; this.saved.set(null);
  }
  /** Form wording for save refusals; everything else uses the shared API error keys. */
  private formKey(error: unknown, invalidSourceKey = 'pur.invoice.form.error.PUR.INVOICE.INVALID_SOURCE_IDENTITY'): string {
    const code = this.code(error);
    if (code === 'PUR.INVOICE.INVALID_SOURCE_IDENTITY') return invalidSourceKey;
    if (code && FORM_CODES.includes(code)) return `pur.invoice.form.error.${code}`;
    if (error instanceof HttpErrorResponse && error.status === 404) return 'pur.invoice.form.error.PUR.INVOICE.NOT_FOUND';
    return apiErrorKey(error, PURCHASE_INVOICE_FORM_ERROR_CODES);
  }
  private rowLabel(row: PurchaseInvoiceLineDraft): string {
    const o = this.optionOf(row);
    return o ? `${o.receiptDocumentNo}-${o.receiptLineNumber}` : `#${row.receiptLineId}`;
  }

  /**
   * Server refusal: message in the user's language; 400 field paths beside the rows they name (paths index the sent rows) and
   * as a list; a 409 duplicate or invalid number beside the number field; then an honest outcome — "not saved", or for a lost
   * connection / timeout / 5xx "cannot confirm whether it was saved" (ADR-235).
   */
  private explain(error: unknown): void {
    this.lastServerError = error;
    const code = this.code(error);
    const key = this.formKey(error);
    const t = (k: string, p?: object) => this.translate.instant(k, p) as string;
    const inline: Record<string, string[]> = {}; const details: string[] = [];
    const add = (path: string, message: string) => { (inline[path] ??= []).push(message); };
    const body = error instanceof HttpErrorResponse ? error.error as { errors?: unknown } | null : null;
    const fields = error instanceof HttpErrorResponse && error.status === 400 ? body?.errors : null;
    if (fields && typeof fields === 'object' && !Array.isArray(fields)) {
      for (const path of Object.keys(fields).slice(0, 20)) {
        const match = /^lines\[(\d+)\](?:\.(\w+))?$/i.exec(path);
        const row = match ? this.sent[Number(match[1])] : undefined;
        const index = row ? this.draft.lines.indexOf(row) : -1;
        const raw = match?.[2] ?? path.replace(/^\$\.?/, ''); const field = raw.charAt(0).toLowerCase() + raw.slice(1);
        const label = t(`pur.invoice.form.field.${FIELD_LABEL[field] ?? 'other'}`);
        const name = index >= 0 ? t('pur.invoice.form.lineField', { line: this.rowLabel(row!), field: label }) : label;
        const message = t('pur.invoice.form.fieldReason', { name, reason: t('pur.invoice.form.serverFieldInvalid') });
        if (index >= 0) add(`lines.${index}`, message);
        else if (field === 'supplierInvoiceNumber') add('supplierInvoiceNumber', message);
        details.push(message);
      }
    }
    if (code && NUMBER_CODES.includes(code)) add('supplierInvoiceNumber', t(`pur.invoice.form.error.${code}`));
    const unknown = error instanceof HttpErrorResponse && (error.status === 0 || error.status >= 500);
    details.push(t(unknown ? 'pur.invoice.form.saveUnknown' : 'pur.invoice.form.notSaved'));
    this.error.set(key); this.errorTrace.set(apiErrorTraceId(error));
    this.errorDetails.set(details); this.serverFieldErrors.set(inline);
  }
}
