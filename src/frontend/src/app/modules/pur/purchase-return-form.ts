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
import { sumDecimalText } from './purchase-receipt-form';
import { PURCHASE_RETURN_ERROR_CODES, PurchaseReturnDetail, PurchaseReturnDraft, PurchaseReturnLineDraft, PurchaseReturnOrderLineOption,
  PurchaseReturnOrderOption, PurchaseReturnService, PurchaseReturnStatus, PurchaseReturnWarehouseOption, purchaseReturnActionFailure,
  returnedLines, returnLineNumbers } from './purchase-return.service';

/** Positive quantity: up to 13 integer digits and 6 decimals (decimal(19,6)). */
const QUANTITY = /^(?:0|[1-9]\d{0,12})(?:\.\d{1,6})?$/;
const WHOLE = /^[1-9]\d{0,12}(?:\.0{1,6})?$/;
const MAX_LINES = 1000;
/** Save refusals the form explains in its own words ("not saved"), instead of the SUBMIT wording of errors.PUR.RETURN. */
const FORM_CODES = ['PUR.RETURN.INVALID_HEADER', 'PUR.RETURN.INVALID_LINES', 'PUR.RETURN.INVALID_SOURCE', 'PUR.RETURN.QUANTITY_EXCEEDED',
  'PUR.RETURN.SOURCE_EVIDENCE_MISSING', 'PUR.RETURN.TRACKING_NOT_FROM_RECEIPT', 'PUR.RETURN.SOURCE_LOCKED',
  'PUR.RETURN.STATUS_NOT_EDITABLE', 'PUR.RETURN.NOT_FOUND', 'MD.WAREHOUSE.NOT_FOUND', 'MD.WAREHOUSE.INACTIVE'];
export const PURCHASE_RETURN_FORM_ERROR_CODES = [...PURCHASE_RETURN_ERROR_CODES, 'MD.WAREHOUSE.NOT_FOUND', 'MD.WAREHOUSE.INACTIVE'];
/** Refusals meaning the saved return changed underneath the screen: explain, then re-read it. */
const RELOAD_CODES = ['PUR.RETURN.STATUS_NOT_EDITABLE', 'PUR.RETURN.SOURCE_LOCKED', 'PUR.RETURN.NOT_FOUND'];
/** Refusals after which the returnable quantities are re-read (typed input kept). */
const REFRESH_CODES = ['PUR.RETURN.INVALID_SOURCE', 'PUR.RETURN.QUANTITY_EXCEEDED', 'PUR.RETURN.TRACKING_NOT_FROM_RECEIPT'];
const STATUS_LABEL: Record<PurchaseReturnStatus, string> = { Draft: 'draft', PendingApproval: 'pendingApproval', Rejected: 'rejected',
  Posted: 'posted' };
const FIELD_LABEL: Record<string, string> = { quantity: 'quantity', warehouseId: 'warehouse', lotNo: 'lotNo', serialNo: 'serialNo',
  tracking: 'tracking', receiptLineId: 'receiptLine', lineNumber: 'quantity' };

const positiveId = (value: number | null) => Number.isSafeInteger(value) && (value ?? 0) > 0;
const validQuantity = (text: string) => QUANTITY.test(text) && /[1-9]/.test(text);

/**
 * Field paths of every local problem in display order (mirrors the server's 400 / 422 shape checks), so all can be explained at
 * once. Only returned rows (non-blank quantity) are checked; lot / serial picks may stay incomplete on a draft. A lot cannot
 * give more than was captured on the receipt line.
 */
export function purchaseReturnFieldErrors(draft: PurchaseReturnDraft): string[] {
  const errors: string[] = [];
  if (!positiveId(draft.purchaseOrderId)) errors.push('purchaseOrderId');
  if (!validIsoDate(draft.businessDate)) errors.push('businessDate');
  const returned = returnedLines(draft);
  if (draft.purchaseOrderId && (returned.length < 1 || returned.length > MAX_LINES)) errors.push('lines');
  draft.lines.forEach((line, i) => {
    const quantity = line.quantity.trim();
    if (!quantity) return;
    const key = `lines.${i}`;
    const valid = validQuantity(quantity);
    if (!valid) errors.push(`${key}.quantity`);
    else if (line.trackingMode === 'Serial' && !WHOLE.test(quantity)) errors.push(`${key}.serialWhole`);
    if (line.trackingMode === 'Lot') {
      let lotsValid = true;
      line.lots.forEach((lot, j) => {
        const q = lot.quantity.trim();
        if (!q) return;
        if (!validQuantity(q)) { errors.push(`${key}.lots.${j}.quantity`); lotsValid = false; }
        else if (compareDecimalText(q, lot.captured) > 0) errors.push(`${key}.lots.${j}.over`);
      });
      const given = line.lots.map(lot => lot.quantity.trim()).filter(Boolean);
      if (valid && lotsValid && compareDecimalText(sumDecimalText(given), quantity) > 0) errors.push(`${key}.trackingOver`);
    }
    if (line.trackingMode === 'Serial' && valid && compareDecimalText(String(line.serials.length), quantity) > 0) {
      errors.push(`${key}.trackingOver`);
    }
  });
  return errors;
}

/**
 * 介面 4.17／4.18 Purchase Return Create / Edit Interface (WU-PUR-007e5b, REQ_F4114.7.2): choose a purchase order with a
 * returnable Posted receipt line, then per receipt line type the returned quantity (blank = not returned), optionally another
 * issuing warehouse, and pick the lots / serial numbers captured on that receipt. Each row shows received / returned / pending /
 * returnable and the not-yet-invoiced quantity SUBMIT allows. A draft reserves nothing; SUBMIT on the detail rechecks everything.
 */
@Component({
  selector: 'erp-purchase-return-form',
  imports: [FormsModule, RouterLink, TranslatePipe, NzButtonModule, ApiErrorDisplay],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <section class="rt-form" data-testid="pur-rt-form">
      <header>
        @if (id) { <h1 data-testid="pur-rt-form-title">{{ 'pur.return.form.editTitle' | translate:{ number: documentNo() ?? ('#' + id) } }}</h1>
          @if (canView) { <a routerLink="/pur/purchase-returns" [queryParams]="{ id }" data-testid="pur-rt-form-back">{{ 'pur.return.form.backToDetail' | translate }}</a> } }
        @else { <h1 data-testid="pur-rt-form-title">{{ 'pur.return.form.createTitle' | translate }}</h1>
          @if (canView) { <a routerLink="/pur/purchase-returns" data-testid="pur-rt-form-back">{{ 'pur.return.form.back' | translate }}</a> } }</header>
      @if (error()) { <erp-api-error-display [messageKey]="error()!" [traceId]="errorTrace()" [details]="errorDetails()" data-testid="pur-rt-form-error" /> }
      @if (conflicted()) { <div><button nz-button type="button" (click)="confirmReload()" data-testid="pur-rt-form-reload">{{ 'pur.return.form.reload' | translate }}</button></div> }
      @if (saved(); as s) { <p role="status" class="success" data-testid="pur-rt-form-success">{{ savedKey() | translate:s }}</p> }
      @if (loading()) { <p role="status" class="hint" data-testid="pur-rt-form-loading">{{ 'pur.return.form.loading' | translate }}</p> }
      @else if (loadError(); as e) { <erp-api-error-display [messageKey]="e.key" [traceId]="e.traceId" data-testid="pur-rt-form-load-error" /> }
      @else if (status() && !editable()) { <p role="status" class="warning notice" data-testid="pur-rt-form-not-editable">{{ 'pur.return.form.notEditable' | translate:{ status: (statusLabel() | translate) } }}</p> }
      @if (ready()) {
      @if (status() === 'Rejected') { <p role="status" class="hint notice" data-testid="pur-rt-form-rejected">{{ 'pur.return.form.rejectedHint' | translate }}</p> }
      <p class="hint">{{ 'pur.return.form.draftNote' | translate }}</p>
      <div class="header-fields">
        <div><span class="label">{{ 'pur.return.form.order' | translate }} <span class="required" aria-hidden="true">*</span></span>
          @if (id) { <span class="locked-value" data-testid="pur-rt-form-order-locked">{{ orderLabel() }}</span>
            <p class="hint">{{ 'pur.return.form.orderLocked' | translate }}</p> }
          @else { <button nz-button type="button" class="picker" (click)="chooseOrder()" [disabled]="saving()" data-testid="pur-rt-form-order"
            [attr.aria-label]="'pur.return.form.chooseOrder' | translate" [attr.aria-invalid]="fieldError('purchaseOrderId')">{{ orderLabel() }}</button> }
          @if (fieldError('purchaseOrderId')) { <p class="field-error" role="alert" data-testid="pur-rt-form-order-error">{{ 'pur.return.form.issue.purchaseOrderId' | translate }}</p> }</div>
        <div><label><span>{{ 'pur.return.form.businessDate' | translate }} <span class="required" aria-hidden="true">*</span></span>
          <input type="date" name="rtBusinessDate" autocomplete="off" [(ngModel)]="draft.businessDate" [disabled]="saving()"
            [attr.aria-invalid]="fieldError('businessDate')" data-testid="pur-rt-form-date" /></label>
          @if (fieldError('businessDate')) { <p class="field-error" role="alert" data-testid="pur-rt-form-date-error">{{ 'pur.return.form.issue.businessDate' | translate }}</p> }</div>
        @if (order(); as o) { <div><span class="label">{{ 'pur.return.form.supplier' | translate }}</span>
          <span class="locked-value" data-testid="pur-rt-form-supplier">{{ supplierLabel(o) }} · {{ o.currency }}</span></div> }
      </div>
      @if (linesLoading()) { <p role="status" class="hint" data-testid="pur-rt-form-lines-loading">{{ 'pur.return.form.linesLoading' | translate }}</p> }
      @else if (linesError(); as e) { <erp-api-error-display [messageKey]="e.key" [traceId]="e.traceId" data-testid="pur-rt-form-lines-error" /> }
      @else if (!order()) { <p class="hint" data-testid="pur-rt-form-order-hint">{{ 'pur.return.form.orderHint' | translate }}</p> }
      @else {
      <h2>{{ 'pur.return.form.lines' | translate }}</h2>
      <p class="hint">{{ 'pur.return.form.linesNote' | translate }}</p>
      @if (fieldError('lines')) { <p class="field-error" role="alert" data-testid="pur-rt-form-lines-issue">{{ 'pur.return.form.issue.lines' | translate:{ max: maxLines } }}</p> }
      @if (draft.lines.length === 0) { <p class="warning" data-testid="pur-rt-form-no-open">{{ 'pur.return.form.noReturnable' | translate }}</p> }
      @for (line of draft.lines; track line; let i = $index) { @let o = optionOf(line);
        <fieldset class="line" [class.returned]="!!line.quantity.trim()" [class.refused]="refusedRows().includes(line)" [attr.data-testid]="'pur-rt-form-line-' + i">
          <legend>{{ 'pur.return.form.receiptLineNo' | translate:{ receipt: o?.receiptDocumentNo ?? '—', date: o?.receiptDate ?? '—', line: o?.receiptLineNumber ?? line.receiptLineId } }}
            @if (line.lineNumber) { · {{ 'pur.return.form.returnLine' | translate:{ line: line.lineNumber } }} }</legend>
          <div class="material"><strong [attr.data-testid]="'pur-rt-form-material-' + i">{{ materialLabel(o, line) }}</strong>
            <span class="hint">{{ 'pur.return.form.trackingMode.' + line.trackingMode.toLowerCase() | translate }}</span>
            <span class="hint numeric" [attr.data-testid]="'pur-rt-form-open-' + i">{{ 'pur.return.form.openDetail' | translate:{
              received: qty(o?.receivedQuantity), returned: qty(o?.postedReturned), pending: qty(o?.pendingReturnReserved), returnable: qty(o?.returnableQuantity) } }}</span>
            <span class="hint numeric" [attr.data-testid]="'pur-rt-form-uninvoiced-' + i">{{ 'pur.return.form.uninvoiced' | translate:{ invoiced: qty(o?.invoicedOrMatched), uninvoiced: qty(o?.uninvoicedReturnable) } }}</span>
            <span class="hint numeric" [attr.data-testid]="'pur-rt-form-cost-' + i">{{ 'pur.return.form.unitCost' | translate:{ cost: qty(o?.unitCost) } }}</span></div>
          <div><label><span>{{ 'pur.return.form.quantity' | translate }}</span>
            <input type="text" inputmode="decimal" [name]="'rtQty' + i" autocomplete="off" [(ngModel)]="line.quantity" [disabled]="saving()"
              [placeholder]="'pur.return.form.quantityPlaceholder' | translate" [attr.aria-invalid]="fieldError('lines.' + i + '.quantity') || fieldError('lines.' + i + '.serialWhole')"
              [attr.data-testid]="'pur-rt-form-quantity-' + i" /></label>
            @if (fieldError('lines.' + i + '.quantity')) { <p class="field-error" role="alert" [attr.data-testid]="'pur-rt-form-quantity-error-' + i">{{ 'pur.return.form.issue.quantity' | translate }}</p> }
            @if (fieldError('lines.' + i + '.serialWhole')) { <p class="field-error" role="alert" [attr.data-testid]="'pur-rt-form-serial-whole-' + i">{{ 'pur.return.form.issue.serialWhole' | translate }}</p> }
            @if (overReturnable(line)) { <p class="warning" [attr.data-testid]="'pur-rt-form-over-' + i">{{ 'pur.return.form.overReturnable' | translate:{ returnable: qty(o?.returnableQuantity) } }}</p> }
            @else if (overUninvoiced(line)) { <p class="warning" [attr.data-testid]="'pur-rt-form-over-invoiced-' + i">{{ 'pur.return.form.overUninvoiced' | translate:{ uninvoiced: qty(o?.uninvoicedReturnable) } }}</p> }
            @if (shortageOf(line); as s) { <p class="field-error" role="alert" [attr.data-testid]="'pur-rt-form-shortage-' + i">{{ 'pur.return.form.shortage' | translate:s }}</p> }
            @if (serverFieldError('lines.' + i + '.quantity'); as m) { <p class="field-error" role="alert" [attr.data-testid]="'pur-rt-form-server-quantity-' + i">{{ m }}</p> }</div>
          <div><span class="label">{{ 'pur.return.form.warehouse' | translate }}</span>
            <button nz-button type="button" class="picker" (click)="chooseWarehouse(line)" [disabled]="saving()" [attr.data-testid]="'pur-rt-form-warehouse-' + i"
              [attr.aria-label]="'pur.return.form.chooseWarehouse' | translate" [attr.title]="warehouseLabel(line, o)">{{ warehouseLabel(line, o) }}</button>
            @if (line.warehouseId !== null) { <button nz-button nzType="link" type="button" class="link" (click)="line.warehouseId = null" [disabled]="saving()"
              [attr.data-testid]="'pur-rt-form-warehouse-reset-' + i">{{ 'pur.return.form.useReceiptWarehouse' | translate }}</button> }
            @else { <span class="hint">{{ 'pur.return.form.receiptWarehouseHint' | translate }}</span> }
            @if (serverFieldError('lines.' + i + '.warehouseId'); as m) { <p class="field-error" role="alert">{{ m }}</p> }</div>
          @if (line.trackingMode === 'Lot') { <div class="tracking" [attr.data-testid]="'pur-rt-form-lots-' + i">
            <span class="label">{{ 'pur.return.form.lots' | translate }}</span>
            @if (line.lots.length === 0) { <p class="warning">{{ 'pur.return.form.noCapture' | translate }}</p> }
            @else { <div class="lot lot-head" aria-hidden="true"><span>{{ 'pur.return.form.lotNo' | translate }}</span>
              <span>{{ 'pur.return.form.lotReceived' | translate }}</span><span>{{ 'pur.return.form.lotQuantity' | translate }}</span></div> }
            @for (lot of line.lots; track lot; let j = $index) { <div class="lot">
              <span class="lot-name" [attr.data-testid]="'pur-rt-form-lot-' + i + '-' + j">{{ lot.lotNo }}</span>
              <span class="numeric" [attr.data-testid]="'pur-rt-form-lot-captured-' + i + '-' + j">{{ qty(lot.captured) }}</span>
              <label><span class="sr-only">{{ 'pur.return.form.lotQuantityFor' | translate:{ lot: lot.lotNo } }}</span>
                <input type="text" inputmode="decimal" [name]="'rtLotQty' + i + '-' + j" autocomplete="off" [(ngModel)]="lot.quantity" [disabled]="saving()"
                  [placeholder]="'pur.return.form.lotQuantity' | translate" [attr.aria-invalid]="fieldError('lines.' + i + '.lots.' + j + '.quantity') || fieldError('lines.' + i + '.lots.' + j + '.over')"
                  [attr.data-testid]="'pur-rt-form-lot-qty-' + i + '-' + j" /></label>
              @if (fieldError('lines.' + i + '.lots.' + j + '.quantity')) { <p class="field-error" role="alert">{{ 'pur.return.form.issue.lotQuantity' | translate }}</p> }
              @if (fieldError('lines.' + i + '.lots.' + j + '.over')) { <p class="field-error" role="alert" [attr.data-testid]="'pur-rt-form-lot-over-' + i + '-' + j">{{ 'pur.return.form.issue.lotOver' | translate:{ quantity: qty(lot.captured) } }}</p> }
            </div> }
            @for (m of serverTrackingErrors(i); track m) { <p class="field-error" role="alert">{{ m }}</p> }</div> }
          @if (line.trackingMode === 'Serial') { <div class="tracking" [attr.data-testid]="'pur-rt-form-serials-' + i">
            <span class="label" [id]="'rt-serials-' + i">{{ 'pur.return.form.serials' | translate }}</span>
            @if (capturedSerials(o).length === 0) { <p class="warning">{{ 'pur.return.form.noCapture' | translate }}</p> }
            <div class="serials" role="group" [attr.aria-labelledby]="'rt-serials-' + i">
            @for (serial of capturedSerials(o); track serial; let j = $index) {
              <label class="serial"><input type="checkbox" [name]="'rtSerial' + i + '-' + j" [checked]="line.serials.includes(serial)" [disabled]="saving()"
                (change)="toggleSerial(line, serial)" [attr.data-testid]="'pur-rt-form-serial-' + i + '-' + j" /> {{ serial }}</label> }</div>
            @if (capturedSerials(o).length) { <span class="hint">{{ 'pur.return.form.serialsHint' | translate }}</span> }
            @for (m of serverTrackingErrors(i); track m) { <p class="field-error" role="alert">{{ m }}</p> }</div> }
          @if (line.trackingMode !== 'None') {
            @if (fieldError('lines.' + i + '.trackingOver')) { <p class="field-error tracking-note" role="alert" [attr.data-testid]="'pur-rt-form-tracking-over-' + i">{{ 'pur.return.form.issue.trackingOver' | translate }}</p> }
            @if (captureShort(line); as c) { <p class="warning tracking-note" [attr.data-testid]="'pur-rt-form-capture-' + i">{{ 'pur.return.form.captureShort' | translate:c }}</p> } }
          @if (refusedRows().includes(line)) { <p class="field-error tracking-note" role="alert" [attr.data-testid]="'pur-rt-form-line-refusal-' + i">{{ 'pur.return.form.lineRefused' | translate }}</p> }
        </fieldset>
      } }
      <div class="actions">
        <button nz-button nzType="primary" type="button" (click)="save()" [disabled]="saving() || !order()"
          [attr.title]="saving() ? ('pur.return.actionBusy' | translate) : !order() ? ('pur.return.form.orderHint' | translate) : null" data-testid="pur-rt-form-save">
          {{ (saving() ? 'pur.return.actionBusy' : (id ? 'pur.return.form.saveRevision' : 'pur.return.form.save')) | translate }}</button>
      </div>
      }
    </section>`,
  styles: `.rt-form{display:grid;gap:16px;color:var(--erp-color-text)}header,.actions{display:flex;gap:12px;align-items:center;flex-wrap:wrap}
    header{justify-content:space-between}h1{margin:0;font-size:20px;text-wrap:balance}h2{margin:0;font-size:16px}
    .header-fields{display:grid;grid-template-columns:repeat(3,minmax(180px,1fr));gap:12px}
    .header-fields label,.line label,.header-fields>div,.line>div{display:grid;gap:4px;min-width:0;align-content:start}
    .required{color:var(--erp-color-error-text)}
    .line{display:grid;grid-template-columns:minmax(240px,2fr) minmax(140px,1fr) minmax(160px,1fr);gap:10px;align-items:start;
      padding:12px;margin:0;border:1px solid var(--erp-color-border);border-radius:4px}
    .line.returned{border-color:var(--erp-color-primary)}.line.refused{border-color:var(--erp-color-error-text);border-width:2px}
    .line legend{font-size:13px;padding:0 4px;width:auto;border:0;margin:0;color:var(--erp-color-text-secondary,inherit)}
    .material{gap:2px!important}.tracking,.tracking-note{grid-column:1/-1}
    .lot{display:grid;grid-template-columns:minmax(140px,2fr) minmax(120px,1fr) minmax(120px,1fr);gap:8px;align-items:center}
    .lot .field-error{grid-column:1/-1}.lot-name{overflow-wrap:anywhere}
    .lot-head{font-size:12px;color:var(--erp-color-text-secondary,inherit)}input[type=text]{padding:0 8px}
    .serials{display:flex;flex-wrap:wrap;gap:4px 16px}.serial{display:flex!important;grid-auto-flow:column;align-items:center;gap:6px}
    .serial input{width:auto;min-height:auto}
    input,.picker{min-height:32px;width:100%;background:var(--erp-color-bg-container);color:var(--erp-color-text);border:1px solid var(--erp-color-border);border-radius:4px}
    input:focus-visible{outline:2px solid var(--erp-color-primary)}
    .picker{overflow:hidden;text-overflow:ellipsis;white-space:nowrap;text-align:left}.link{justify-self:start;padding:0}
    button:disabled{cursor:not-allowed}.picker:disabled{opacity:.6}input[inputmode=decimal],.numeric{font-variant-numeric:tabular-nums}
    [aria-invalid=true]{border-color:var(--erp-color-error-text)}.field-error{color:var(--erp-color-error-text);margin:2px 0;font-size:12px}
    .hint{margin:0;font-size:12px;color:var(--erp-color-text-secondary,inherit)}.warning{margin:2px 0;font-size:12px;color:var(--erp-color-warning-text,#ad6800)}
    .success{color:var(--erp-color-success);margin:0}.notice{font-size:13px}
    .sr-only{position:absolute;width:1px;height:1px;overflow:hidden;clip:rect(0 0 0 0);white-space:nowrap}
    .locked-value{min-height:32px;display:flex;align-items:center;overflow-wrap:anywhere}
    @media(max-width:1100px){.line,.header-fields{grid-template-columns:repeat(2,minmax(0,1fr))}.lot{grid-template-columns:repeat(2,minmax(0,1fr))}}`,
})
export class PurchaseReturnForm implements HasUnsavedChanges {
  private readonly router = inject(Router);
  private readonly api = inject(PurchaseReturnService);
  private readonly dialogs = inject(ErpDialogService);
  private readonly translate = inject(TranslateService);
  private readonly company = inject(CompanyContextService);
  private readonly permissions = inject(PermissionService);
  private readonly cdr = inject(ChangeDetectorRef);
  private readonly route = inject(ActivatedRoute);
  /** Revision mode (介面 4.18) when the route carries a saved return ID. */
  readonly id = Number(this.route.snapshot.paramMap.get('id')) || null;
  readonly canView = this.permissions.has('PUR.RETURN.VIEW');
  readonly maxLines = MAX_LINES;
  readonly status = signal<PurchaseReturnStatus | null>(null); readonly documentNo = signal<string | null>(null);
  readonly loading = signal(false); readonly loadError = signal<{ key: string; traceId: string | null } | null>(null);
  readonly conflicted = signal(false); readonly savedKey = signal('pur.return.form.saved');
  readonly error = signal<string | null>(null); readonly errorTrace = signal<string | null>(null);
  readonly errorDetails = signal<string[]>([]); readonly fieldErrors = signal<string[]>([]);
  readonly serverFieldErrors = signal<Record<string, string>>({});
  readonly saving = signal(false);
  readonly saved = signal<{ number: string; count: number } | null>(null);
  readonly order = signal<PurchaseReturnOrderOption | null>(null);
  readonly linesLoading = signal(false);
  readonly linesError = signal<{ key: string; traceId: string | null } | null>(null);
  /** The rows a 422 `lineNo` / `lineNos` names. */
  readonly refusedRows = signal<PurchaseReturnLineDraft[]>([]);
  /** QUANTITY_EXCEEDED: requested vs returnable per receipt line, exact digits. */
  readonly shortages = signal<Map<number, { requested: string; returnable: string }>>(new Map());
  draft: PurchaseReturnDraft = { purchaseOrderId: null, businessDate: '', lines: [] };
  private version = 0; private firstNew = 1;
  private baseline = ''; private revision = 0;
  private lastServerError: unknown = null;
  private sent: PurchaseReturnLineDraft[] = []; private sentNumbers: number[] = [];
  private readonly options = new Map<number, PurchaseReturnOrderLineOption>();
  private readonly warehouses = new Map<number, PurchaseReturnWarehouseOption>();

  constructor() {
    this.translate.onLangChange.pipe(takeUntilDestroyed()).subscribe(() => { if (this.lastServerError) this.explain(this.lastServerError); });
    effect(() => { this.company.current(); this.reset(); });
  }

  /** Clears everything (also on company switch): an order or warehouse of another company must never be saved. */
  private reset(): void {
    ++this.revision;
    this.draft = { purchaseOrderId: null, businessDate: '', lines: [] }; this.options.clear(); this.warehouses.clear();
    this.order.set(null); this.linesLoading.set(false); this.linesError.set(null);
    this.clearErrors(); this.fieldErrors.set([]); this.saving.set(false);
    this.status.set(null); this.documentNo.set(null); this.loadError.set(null); this.conflicted.set(false);
    this.version = 0; this.firstNew = 1;
    this.baseline = JSON.stringify(this.draft); this.cdr.markForCheck();
    if (this.id) this.load();
  }

  ready(): boolean { return !this.id || (!this.loading() && !this.loadError() && this.editable()); }
  editable(): boolean { const s = this.status(); return s === 'Draft' || s === 'Rejected'; }
  statusLabel(): string { const s = this.status(); return s ? `pur.return.state.${STATUS_LABEL[s]}` : ''; }
  fieldError(path: string): boolean { return this.fieldErrors().includes(path); }
  serverFieldError(path: string): string | null { return this.serverFieldErrors()[path] ?? null; }
  serverTrackingErrors(i: number): string[] {
    const prefix = `lines.${i}.tracking`; const all = this.serverFieldErrors();
    return Object.keys(all).filter(k => k.startsWith(prefix)).map(k => all[k]);
  }
  hasUnsavedChanges(): boolean { return JSON.stringify(this.draft) !== this.baseline; }
  qty(value: string | null | undefined): string { return value ? formatDecimalText(value) : '—'; }
  optionOf(line: PurchaseReturnLineDraft): PurchaseReturnOrderLineOption | null { return this.options.get(line.receiptLineId) ?? null; }
  capturedSerials(o: PurchaseReturnOrderLineOption | null): string[] {
    return (o?.tracking ?? []).map(t => t.serialNo).filter((s): s is string => !!s);
  }
  orderLabel(): string {
    const o = this.order();
    return o ? `${o.documentNo} · ${o.businessDate ?? '—'}` : this.draft.purchaseOrderId ? `#${this.draft.purchaseOrderId}`
      : this.translate.instant('pur.return.form.chooseOrder');
  }
  supplierLabel(o: PurchaseReturnOrderOption): string {
    return o.supplierCode ? `${o.supplierCode} · ${o.supplierName ?? ''}`.trim() : `#${o.supplierId}`;
  }
  materialLabel(o: PurchaseReturnOrderLineOption | null, line: PurchaseReturnLineDraft): string {
    return o?.materialCode ? `${o.materialCode} · ${o.materialName ?? ''}`.trim() : `#${o?.materialId ?? line.receiptLineId}`;
  }
  /** The chosen issuing warehouse, or the receipt warehouse (named from the options) when none was chosen. */
  warehouseLabel(line: PurchaseReturnLineDraft, o: PurchaseReturnOrderLineOption | null): string {
    if (line.warehouseId === null) {
      const name = o?.warehouseCode ? `${o.warehouseCode} · ${o.warehouseName ?? ''}`.trim() : o ? `#${o.warehouseId}` : '—';
      return this.translate.instant('pur.return.form.receiptWarehouse', { warehouse: name });
    }
    const w = this.warehouses.get(line.warehouseId);
    return w ? `${w.code} · ${w.name}` : `#${line.warehouseId}`;
  }
  private typedQuantity(line: PurchaseReturnLineDraft): string | null {
    const q = line.quantity.trim(); return validQuantity(q) ? q : null;
  }
  /** Above the draft-save limit: saving will be refused (the server rechecks under lock). */
  overReturnable(line: PurchaseReturnLineDraft): boolean {
    const o = this.optionOf(line); const q = this.typedQuantity(line);
    return !!o && !!q && compareDecimalText(q, o.returnableQuantity) > 0;
  }
  /** Within the returnable quantity but above what is not yet invoiced: the draft saves, SUBMIT will be refused. */
  overUninvoiced(line: PurchaseReturnLineDraft): boolean {
    const o = this.optionOf(line); const q = this.typedQuantity(line);
    return !!o && !!q && compareDecimalText(q, o.uninvoicedReturnable) > 0;
  }
  shortageOf(line: PurchaseReturnLineDraft): { requested: string; returnable: string } | null {
    const s = this.shortages().get(line.receiptLineId);
    return s ? { requested: formatDecimalText(s.requested), returnable: formatDecimalText(s.returnable) } : null;
  }
  /** A tracked row whose picks do not yet total its quantity (allowed on a draft, refused by SUBMIT). */
  captureShort(line: PurchaseReturnLineDraft): { captured: string; quantity: string } | null {
    const q = this.typedQuantity(line);
    if (line.trackingMode === 'None' || !q) return null;
    if (line.trackingMode === 'Serial' && !WHOLE.test(q)) return null;
    const parts = line.trackingMode === 'Lot' ? line.lots.map(l => l.quantity.trim()).filter(Boolean) : line.serials.map(() => '1');
    if (!parts.every(p => QUANTITY.test(p))) return null;
    const captured = sumDecimalText(parts);
    return compareDecimalText(captured, q) < 0 ? { captured: formatDecimalText(captured), quantity: formatDecimalText(q) } : null;
  }

  /** Reads the saved return (EDIT scope) and its order's receipt lines together; the order is shown read-only. */
  private load(): void {
    const revision = this.revision;
    this.loading.set(true); this.loadError.set(null);
    this.api.getForEdit(this.id!).subscribe({
      next: detail => {
        if (revision !== this.revision) return;
        this.version = detail.version; this.status.set(detail.status); this.documentNo.set(detail.documentNo);
        if (!this.editable()) { this.loading.set(false); this.cdr.markForCheck(); return; }
        this.api.orderLines(detail.purchaseOrderId).subscribe({
          next: result => { if (revision !== this.revision) return; this.loading.set(false);
            this.order.set(result.order); this.options.clear(); result.lines.forEach(l => this.options.set(l.receiptLineId, l));
            this.fill(detail, result.lines); this.labelWarehouses(revision); this.cdr.markForCheck(); },
          error: (e: unknown) => { if (revision !== this.revision) return; this.loading.set(false);
            this.loadError.set({ key: this.formKey(e, 'pur.return.form.sourceUnavailable'), traceId: apiErrorTraceId(e) }); this.cdr.markForCheck(); },
        });
      },
      error: (e: unknown) => { if (revision !== this.revision) return; this.loading.set(false);
        this.loadError.set({ key: this.formKey(e), traceId: apiErrorTraceId(e) }); this.cdr.markForCheck(); },
    });
  }
  /** Saved rows first (also those with nothing left to return), then returnable receipt lines not yet on the return. */
  private fill(detail: PurchaseReturnDetail, lines: PurchaseReturnOrderLineOption[]): void {
    const saved = [...detail.lines].sort((a, b) => a.lineNumber - b.lineNumber).map(line => {
      const o = this.options.get(line.receiptLineId);
      const row = this.row(o, line.receiptLineId);
      row.lineNumber = line.lineNumber; row.quantity = trimDecimalText(line.quantity);
      row.warehouseId = o && line.warehouseId === o.warehouseId ? null : line.warehouseId;
      for (const t of line.tracking) {
        if (t.lotNo !== null) {
          const lot = row.lots.find(l => l.lotNo.toUpperCase() === t.lotNo!.trim().toUpperCase());
          if (lot) lot.quantity = trimDecimalText(t.quantity);
          else row.lots.push({ lotNo: t.lotNo, captured: '0', quantity: trimDecimalText(t.quantity) });
        } else if (t.serialNo !== null) row.serials.push(t.serialNo);
      }
      if (row.trackingMode === 'None' && line.tracking.length) row.trackingMode = line.tracking[0].serialNo !== null ? 'Serial' : 'Lot';
      return row;
    });
    const onReturn = new Set(detail.lines.map(l => l.receiptLineId));
    this.firstNew = Math.max(0, ...detail.lines.map(l => l.lineNumber)) + 1;
    this.draft = { purchaseOrderId: detail.purchaseOrderId, businessDate: detail.businessDate ?? '',
      lines: [...saved, ...this.openRows(lines.filter(l => !onReturn.has(l.receiptLineId)))] };
    this.fieldErrors.set([]); this.refusedRows.set([]);
    this.baseline = JSON.stringify(this.draft);
  }
  /** Names saved issuing warehouses (first 200 active ones by code); an inactive or unlisted one keeps its saved #ID. */
  private labelWarehouses(revision: number): void {
    if (!this.draft.lines.some(l => l.warehouseId !== null)) return;
    this.api.warehouseOptions({ page: 1, pageSize: 200, keyword: '' }).subscribe({
      next: page => { if (revision !== this.revision) return;
        page.items.forEach(w => { if (!this.warehouses.has(w.id)) this.warehouses.set(w.id, w); }); this.cdr.markForCheck(); },
      error: () => undefined,
    });
  }
  private row(o: PurchaseReturnOrderLineOption | undefined, receiptLineId: number): PurchaseReturnLineDraft {
    return { lineNumber: null, receiptLineId, trackingMode: o?.trackingMode ?? 'None', quantity: '', warehouseId: null,
      lots: (o?.tracking ?? []).filter(t => t.lotNo !== null).map(t => ({ lotNo: t.lotNo!, captured: trimDecimalText(t.quantity), quantity: '' })),
      serials: [] };
  }
  private openRows(lines: PurchaseReturnOrderLineOption[]): PurchaseReturnLineDraft[] {
    return lines.filter(l => compareDecimalText(l.returnableQuantity, '0') > 0).map(l => this.row(l, l.receiptLineId));
  }

  /** 409: the user decides to drop the input and re-read the saved return (confirmed first). */
  confirmReload(): void {
    if (!this.id) return;
    this.dialogs.confirm({ titleKey: 'pur.return.form.reloadConfirm', contentKey: 'pur.return.form.reloadWarning',
      okKey: 'pur.return.form.reload' }).subscribe(confirmed => {
      if (!confirmed) return;
      this.clearErrors(); this.conflicted.set(false); this.load(); this.cdr.markForCheck();
    });
  }

  /** Choosing another order replaces every row; typed input is discarded only after confirmation. */
  chooseOrder(): void {
    const revision = this.revision;
    this.dialogs.select<PurchaseReturnOrderOption>({ titleKey: 'pur.return.form.chooseOrder',
      columns: [{ key: 'documentNo', labelKey: 'pur.return.form.orderNo', value: row => row.documentNo },
        { key: 'businessDate', labelKey: 'pur.return.businessDate', value: row => row.businessDate ?? '—' },
        { key: 'supplier', labelKey: 'pur.return.form.supplier', value: row => this.supplierLabel(row) },
        { key: 'currency', labelKey: 'pur.return.currency', value: row => row.currency },
        { key: 'returnableLineCount', labelKey: 'pur.return.form.returnableLineCount', value: row => row.returnableLineCount }],
      load: query => this.api.orderOptions(query), rowKey: row => row.id, searchPlaceholderKey: 'pur.return.form.orderSearch',
      errorCodes: PURCHASE_RETURN_FORM_ERROR_CODES }).subscribe(rows => {
      const chosen = rows?.[0];
      if (!chosen || revision !== this.revision || chosen.id === this.draft.purchaseOrderId) return;
      const typed = this.draft.lines.some(l => l.quantity.trim() || l.warehouseId !== null || l.serials.length || l.lots.some(x => x.quantity.trim()));
      if (!typed) { this.loadOrder(chosen); return; }
      this.dialogs.confirm({ titleKey: 'pur.return.form.changeOrderConfirm', contentKey: 'pur.return.form.changeOrderWarning',
        okKey: 'pur.return.form.changeOrder' }).subscribe(ok => { if (ok && revision === this.revision) this.loadOrder(chosen); });
    });
  }
  private loadOrder(chosen: PurchaseReturnOrderOption): void {
    const revision = this.revision;
    this.draft.purchaseOrderId = chosen.id; this.draft.lines = []; this.order.set(chosen); this.options.clear();
    this.fieldErrors.set([]); this.clearErrors(); this.refusedRows.set([]);
    this.linesLoading.set(true); this.linesError.set(null); this.cdr.markForCheck();
    this.api.orderLines(chosen.id).subscribe({
      next: result => { if (revision !== this.revision || this.draft.purchaseOrderId !== chosen.id) return;
        this.linesLoading.set(false); this.order.set(result.order);
        result.lines.forEach(l => this.options.set(l.receiptLineId, l)); this.draft.lines = this.openRows(result.lines); this.cdr.markForCheck(); },
      error: (e: unknown) => { if (revision !== this.revision || this.draft.purchaseOrderId !== chosen.id) return;
        this.linesLoading.set(false); this.order.set(null); this.draft.purchaseOrderId = null;
        this.linesError.set({ key: this.formKey(e, 'pur.return.form.sourceUnavailable'), traceId: apiErrorTraceId(e) }); this.cdr.markForCheck(); },
    });
  }
  /** After INVALID_SOURCE / QUANTITY_EXCEEDED / TRACKING_NOT_FROM_RECEIPT the returnable quantities are re-read (input kept). */
  private refreshOptions(): void {
    const id = this.draft.purchaseOrderId; const revision = this.revision;
    if (!id) return;
    this.api.orderLines(id).subscribe({
      next: result => { if (revision !== this.revision) return; this.order.set(result.order);
        result.lines.forEach(l => this.options.set(l.receiptLineId, l)); this.cdr.markForCheck(); },
      error: () => undefined,
    });
  }

  chooseWarehouse(line: PurchaseReturnLineDraft): void {
    const revision = this.revision;
    this.dialogs.select<PurchaseReturnWarehouseOption>({ titleKey: 'pur.return.form.chooseWarehouse',
      columns: [{ key: 'code', labelKey: 'pur.return.form.code', value: row => row.code },
        { key: 'name', labelKey: 'pur.return.form.name', value: row => row.name }],
      load: query => this.api.warehouseOptions(query), rowKey: row => row.id, errorCodes: PURCHASE_RETURN_FORM_ERROR_CODES }).subscribe(rows => {
      if (!rows?.[0] || revision !== this.revision) return;
      const w = rows[0]; this.warehouses.set(w.id, w);
      // Choosing the receipt warehouse itself is the default: keep it as "receipt warehouse".
      line.warehouseId = w.id === this.optionOf(line)?.warehouseId ? null : w.id; this.cdr.markForCheck();
    });
  }
  toggleSerial(line: PurchaseReturnLineDraft, serial: string): void {
    const at = line.serials.indexOf(serial);
    if (at >= 0) line.serials.splice(at, 1); else line.serials.push(serial);
  }

  save(): void {
    if (this.saving() || !this.ready()) return;
    const errors = purchaseReturnFieldErrors(this.draft); this.fieldErrors.set(errors);
    this.clearErrors(); this.conflicted.set(false); this.refusedRows.set([]);
    if (errors.length) { this.error.set('pur.return.form.invalidForm'); this.focus(errors[0]); return; }
    this.saving.set(true);
    const revision = this.revision;
    this.sent = returnedLines(this.draft); this.sentNumbers = returnLineNumbers(this.draft, this.firstNew);
    const wasRejected = this.status() === 'Rejected';
    const request = this.id ? this.api.update(this.id, this.version, this.draft, this.firstNew) : this.api.create(this.draft);
    request.subscribe({
      next: saved => { if (revision !== this.revision) return;
        this.saving.set(false);
        const result = { number: saved.documentNo, count: saved.lines.length };
        const key = !this.id ? 'pur.return.form.saved' : wasRejected ? 'pur.return.form.updatedFromRejected' : 'pur.return.form.updated';
        this.baseline = JSON.stringify(this.draft);
        this.dialogs.success(key, result);
        if (this.canView) { void this.router.navigateByUrl(`/pur/purchase-returns?id=${saved.id}`); return; }
        if (this.id) { this.load(); } else { this.reset(); }
        this.savedKey.set(key); this.saved.set(result); this.cdr.markForCheck();
      },
      error: (e: unknown) => { if (revision !== this.revision) return;
        this.saving.set(false); this.explain(e);
        const code = e instanceof HttpErrorResponse ? (e.error as { errorCode?: unknown } | null)?.errorCode : undefined;
        if (this.id && e instanceof HttpErrorResponse && e.status === 409) this.conflicted.set(true);
        else if (this.id && RELOAD_CODES.includes(code as string)) this.load();
        else if (REFRESH_CODES.includes(code as string)) this.refreshOptions();
        this.cdr.markForCheck(); },
    });
  }

  private focus(path: string): void {
    const parts = path.split('.');
    const id = path === 'purchaseOrderId' ? 'pur-rt-form-order' : path === 'businessDate' ? 'pur-rt-form-date'
      : path === 'lines' ? 'pur-rt-form-quantity-0'
      : parts[2] === 'lots' ? `pur-rt-form-lot-qty-${parts[1]}-${parts[3]}`
      : parts[2] === 'trackingOver' ? (this.draft.lines[Number(parts[1])]?.trackingMode === 'Serial'
        ? `pur-rt-form-serial-${parts[1]}-0` : `pur-rt-form-lot-qty-${parts[1]}-0`)
      : `pur-rt-form-quantity-${parts[1]}`;
    setTimeout(() => document.querySelector<HTMLElement>(`[data-testid="${id}"]`)?.focus());
  }
  private clearErrors(): void {
    this.error.set(null); this.errorTrace.set(null); this.errorDetails.set([]); this.serverFieldErrors.set({});
    this.lastServerError = null; this.saved.set(null); this.shortages.set(new Map());
  }
  /** Form wording for save refusals; everything else uses the shared API error keys. */
  private formKey(error: unknown, invalidSourceKey = 'pur.return.form.error.PUR.RETURN.INVALID_SOURCE'): string {
    const code = error instanceof HttpErrorResponse ? (error.error as { errorCode?: unknown } | null)?.errorCode : undefined;
    if (code === 'PUR.RETURN.INVALID_SOURCE') return invalidSourceKey;
    if (typeof code === 'string' && FORM_CODES.includes(code)) return `pur.return.form.error.${code}`;
    if (error instanceof HttpErrorResponse && error.status === 404) return 'pur.return.form.error.PUR.RETURN.NOT_FOUND';
    return apiErrorKey(error, PURCHASE_RETURN_FORM_ERROR_CODES);
  }
  private rowLabel(row: PurchaseReturnLineDraft): string {
    const o = this.optionOf(row);
    return o ? `${o.receiptDocumentNo}-${o.receiptLineNumber}` : `#${row.receiptLineId}`;
  }

  /**
   * Server refusal: message in the user's language, field reasons beside the rows (400 paths are indexes into the sent rows),
   * the return lines a 422 `lineNo` / `lineNos` names, per receipt-line shortages, and a plain "not saved".
   */
  private explain(error: unknown): void {
    this.lastServerError = error;
    const key = !this.id && error instanceof HttpErrorResponse && error.status === 409 ? 'pur.return.form.createConflict'
      : this.formKey(error);
    const t = (k: string, p?: object) => this.translate.instant(k, p) as string;
    const inline: Record<string, string> = {}; const details: string[] = [];
    const body = error instanceof HttpErrorResponse ? error.error as { errors?: unknown } | null : null;
    const fields = error instanceof HttpErrorResponse && error.status === 400 ? body?.errors : null;
    if (fields && typeof fields === 'object' && !Array.isArray(fields)) {
      for (const path of Object.keys(fields).slice(0, 20)) {
        const match = /^lines\[(\d+)\](?:\.(\w+))?(?:\[(\d+)\])?(?:\.(\w+))?$/i.exec(path);
        const row = match ? this.sent[Number(match[1])] : undefined;
        const index = row ? this.draft.lines.indexOf(row) : -1;
        const raw = match?.[4] ?? match?.[2] ?? path; const field = raw.charAt(0).toLowerCase() + raw.slice(1);
        const label = t(`pur.return.form.${FIELD_LABEL[field] ?? 'field'}`);
        const name = index >= 0 ? t('pur.return.form.lineField', { line: this.rowLabel(row!), field: label }) : label;
        const reason = t('pur.return.form.serverFieldInvalid');
        if (index >= 0) {
          const local = match![2]?.toLowerCase() === 'tracking' ? `lines.${index}.tracking${match![3] !== undefined ? '.' + match![3] : ''}${match![4] ? '.' + match![4] : ''}`
            : `lines.${index}.${field}`;
          inline[local] = `${name}: ${reason}`;
        }
        details.push(t('pur.return.form.fieldReason', { name, reason }));
      }
    }
    const failure = purchaseReturnActionFailure(error);
    const refused = failure.lineNos.map(n => this.sent[this.sentNumbers.indexOf(n)]).filter((r): r is PurchaseReturnLineDraft => !!r);
    this.refusedRows.set(refused);
    if (failure.lineNos.length) {
      details.push(t('pur.return.form.refusedLines', { lines: refused.length ? refused.map(r => this.rowLabel(r)).join(', ') : failure.lineNos.join(', ') }));
    }
    this.shortages.set(new Map(failure.shortages.map(s => [s.receiptLineId, { requested: s.requested, returnable: s.returnable }])));
    // A lost connection or a 5xx may come after the commit: never claim nothing changed (MASTER_PROMPT 20.1, ADR-235).
    const unknown = error instanceof HttpErrorResponse && (error.status === 0 || error.status >= 500);
    details.push(t(unknown ? 'pur.return.form.saveUnknown' : 'pur.return.form.notSaved'));
    this.error.set(key); this.errorTrace.set(apiErrorTraceId(error));
    this.errorDetails.set(details); this.serverFieldErrors.set(inline);
  }
}
