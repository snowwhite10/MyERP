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
import { PURCHASE_RECEIPT_ERROR_CODES, PurchaseReceiptDetail, PurchaseReceiptDraft, PurchaseReceiptLineDraft, PurchaseReceiptOrderLineOption,
  PurchaseReceiptOrderOption, PurchaseReceiptService, PurchaseReceiptStatus, PurchaseReceiptWarehouseOption, receiptLineNumbers,
  receiptSerials, receivedLines } from './purchase-receipt.service';

/** Positive quantity: up to 13 integer digits and 6 decimals (decimal(19,6)). */
const QUANTITY = /^(?:0|[1-9]\d{0,12})(?:\.\d{1,6})?$/;
const WHOLE = /^[1-9]\d{0,12}(?:\.0{1,6})?$/;
const MAX_LINES = 1000;
const MAX_TRACKING = 1000;
const LOT_MAX = 50;
const SERIAL_MAX = 100;
/** Save refusals the form explains in its own words ("not saved"), instead of the SUBMIT wording of errors.PUR.RECEIPT. */
const FORM_CODES = ['PUR.RECEIPT.QUANTITY_EXCEEDED', 'PUR.RECEIPT.INVALID_SOURCE', 'PUR.RECEIPT.INVALID_LINES',
  'PUR.RECEIPT.INVALID_HEADER', 'PUR.RECEIPT.COST_UNAVAILABLE', 'PUR.RECEIPT.SOURCE_LOCKED', 'PUR.RECEIPT.STATUS_NOT_EDITABLE',
  'PUR.RECEIPT.TRACKING_MODE_MISMATCH', 'PUR.RECEIPT.SERIAL_DUPLICATE', 'PUR.RECEIPT.NOT_FOUND', 'MD.WAREHOUSE.NOT_FOUND',
  'MD.WAREHOUSE.INACTIVE'];
export const PURCHASE_RECEIPT_FORM_ERROR_CODES = [...PURCHASE_RECEIPT_ERROR_CODES, 'MD.WAREHOUSE.NOT_FOUND', 'MD.WAREHOUSE.INACTIVE'];
/** Refusals meaning the saved receipt changed underneath the screen: explain, then re-read it. */
const RELOAD_CODES = ['PUR.RECEIPT.STATUS_NOT_EDITABLE', 'PUR.RECEIPT.SOURCE_LOCKED'];
const STATUS_LABEL: Record<PurchaseReceiptStatus, string> = { Draft: 'draft', PendingApproval: 'pendingApproval', Rejected: 'rejected',
  Posted: 'posted' };
const FIELD_LABEL: Record<string, string> = { quantity: 'quantity', warehouseId: 'warehouse', lotNo: 'lotNo', serialNo: 'serialNo',
  manufactureDate: 'manufactureDate', expiryDate: 'expiryDate', tracking: 'tracking', purchaseOrderLineId: 'orderLine',
  lineNumber: 'quantity' };

const positiveId = (value: number | null) => Number.isSafeInteger(value) && (value ?? 0) > 0;
const lower = (text: string) => text.trim().toLocaleLowerCase();

/**
 * Field paths of every local problem in display order (mirrors the server's 400 / 422 shape checks), so all can be explained at
 * once. Only received rows (non-blank quantity) are checked; lot / serial capture may stay incomplete on a draft.
 */
export function purchaseReceiptFieldErrors(draft: PurchaseReceiptDraft): string[] {
  const errors: string[] = [];
  if (!positiveId(draft.purchaseOrderId)) errors.push('purchaseOrderId');
  if (!validIsoDate(draft.businessDate)) errors.push('businessDate');
  const received = receivedLines(draft);
  if (draft.purchaseOrderId && (received.length < 1 || received.length > MAX_LINES)) errors.push('lines');
  draft.lines.forEach((line, i) => {
    const quantity = line.quantity.trim();
    if (!quantity) return;
    const key = `lines.${i}`;
    const validQuantity = QUANTITY.test(quantity) && /[1-9]/.test(quantity);
    if (!validQuantity) errors.push(`${key}.quantity`);
    else if (line.trackingMode === 'Serial' && !WHOLE.test(quantity)) errors.push(`${key}.serialWhole`);
    if (!positiveId(line.warehouseId)) errors.push(`${key}.warehouseId`);
    if (line.trackingMode === 'Lot') {
      line.lots.forEach((lot, j) => {
        const lotNo = lot.lotNo.trim();
        if (!lotNo || lotNo.length > LOT_MAX) errors.push(`${key}.lots.${j}.lotNo`);
        const q = lot.quantity.trim();
        if (!QUANTITY.test(q) || !/[1-9]/.test(q)) errors.push(`${key}.lots.${j}.quantity`);
        if ((lot.manufactureDate && !validIsoDate(lot.manufactureDate)) || (lot.expiryDate && !validIsoDate(lot.expiryDate))
          || (lot.manufactureDate && lot.expiryDate && lot.expiryDate < lot.manufactureDate)) errors.push(`${key}.lots.${j}.expiryDate`);
      });
      const names = line.lots.map(lot => lower(lot.lotNo)).filter(Boolean);
      if (line.lots.length > MAX_TRACKING) errors.push(`${key}.trackingCount`);
      else if (new Set(names).size !== names.length) errors.push(`${key}.trackingDuplicate`);
      else if (validQuantity && line.lots.every(lot => QUANTITY.test(lot.quantity.trim()))
        && compareDecimalText(sumDecimalText(line.lots.map(lot => lot.quantity.trim())), quantity) > 0) errors.push(`${key}.trackingOver`);
    }
    if (line.trackingMode === 'Serial') {
      const serials = receiptSerials(line);
      if (serials.some(s => s.length > SERIAL_MAX)) errors.push(`${key}.serials`);
      if (serials.length > MAX_TRACKING) errors.push(`${key}.trackingCount`);
      else if (new Set(serials.map(lower)).size !== serials.length) errors.push(`${key}.trackingDuplicate`);
      else if (validQuantity && compareDecimalText(String(serials.length), quantity) > 0) errors.push(`${key}.trackingOver`);
    }
  });
  return errors;
}

/** Exact sum of plain nonnegative decimal texts (6 decimals at most), as plain text. */
export function sumDecimalText(values: string[]): string {
  const total = values.reduce((sum, text) => { const [whole, fraction = ''] = text.split('.');
    return sum + BigInt(whole + fraction.padEnd(6, '0').slice(0, 6)); }, 0n);
  const digits = total.toString().padStart(7, '0');
  const fraction = digits.slice(-6).replace(/0+$/, '');
  return `${digits.slice(0, -6).replace(/^0+(?=\d)/, '')}${fraction ? '.' + fraction : ''}`;
}

/**
 * 介面 4.5／4.6 Purchase Inbound Create / Edit Interface (WU-PUR-007e3b, REQ_F4114.2.2／2.3): choose an approved purchase order
 * with an open quantity, then per order line type the received quantity (blank = not received), warehouse and — for tracked
 * items — lots (with optional manufacture / expiry dates) or serial numbers. Each row shows ordered / received / pending /
 * available quantities and the saved base unit cost. A draft reserves nothing; SUBMIT on the detail rechecks everything.
 */
@Component({
  selector: 'erp-purchase-receipt-form',
  imports: [FormsModule, RouterLink, TranslatePipe, NzButtonModule, ApiErrorDisplay],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <section class="gr-form" data-testid="pur-gr-form">
      <header>
        @if (id) { <h1 data-testid="pur-gr-form-title">{{ 'pur.receipt.form.editTitle' | translate:{ number: documentNo() ?? ('#' + id) } }}</h1>
          @if (canView) { <a routerLink="/pur/purchase-receipts" [queryParams]="{ id }" data-testid="pur-gr-form-back">{{ 'pur.receipt.form.backToDetail' | translate }}</a> } }
        @else { <h1 data-testid="pur-gr-form-title">{{ 'pur.receipt.form.createTitle' | translate }}</h1>
          @if (canView) { <a routerLink="/pur/purchase-receipts" data-testid="pur-gr-form-back">{{ 'pur.receipt.form.back' | translate }}</a> } }</header>
      @if (error()) { <erp-api-error-display [messageKey]="error()!" [traceId]="errorTrace()" [details]="errorDetails()" data-testid="pur-gr-form-error" /> }
      @if (conflicted()) { <div><button nz-button type="button" (click)="confirmReload()" data-testid="pur-gr-form-reload">{{ 'pur.receipt.form.reload' | translate }}</button></div> }
      @if (saved(); as s) { <p role="status" class="success" data-testid="pur-gr-form-success">{{ savedKey() | translate:s }}</p> }
      @if (loading()) { <p role="status" class="hint" data-testid="pur-gr-form-loading">{{ 'pur.receipt.form.loading' | translate }}</p> }
      @else if (loadError(); as e) { <erp-api-error-display [messageKey]="e.key" [traceId]="e.traceId" data-testid="pur-gr-form-load-error" /> }
      @else if (status() && !editable()) { <p role="status" class="warning notice" data-testid="pur-gr-form-not-editable">{{ 'pur.receipt.form.notEditable' | translate:{ status: (statusLabel() | translate) } }}</p> }
      @if (ready()) {
      @if (status() === 'Rejected') { <p role="status" class="hint notice" data-testid="pur-gr-form-rejected">{{ 'pur.receipt.form.rejectedHint' | translate }}</p> }
      <p class="hint">{{ 'pur.receipt.form.draftNote' | translate }}</p>
      <div class="header-fields">
        <div><span class="label">{{ 'pur.receipt.form.order' | translate }} <span class="required" aria-hidden="true">*</span></span>
          @if (id) { <span class="locked-value" data-testid="pur-gr-form-order-locked">{{ orderLabel() }}</span>
            <p class="hint">{{ 'pur.receipt.form.orderLocked' | translate }}</p> }
          @else { <button nz-button type="button" class="picker" (click)="chooseOrder()" [disabled]="saving()" data-testid="pur-gr-form-order"
            [attr.aria-label]="'pur.receipt.form.chooseOrder' | translate" [attr.aria-invalid]="fieldError('purchaseOrderId')">{{ orderLabel() }}</button> }
          @if (fieldError('purchaseOrderId')) { <p class="field-error" role="alert" data-testid="pur-gr-form-order-error">{{ 'pur.receipt.form.issue.purchaseOrderId' | translate }}</p> }</div>
        <div><label><span>{{ 'pur.receipt.form.businessDate' | translate }} <span class="required" aria-hidden="true">*</span></span>
          <input type="date" name="grBusinessDate" autocomplete="off" [(ngModel)]="draft.businessDate" [disabled]="saving()"
            [attr.aria-invalid]="fieldError('businessDate')" data-testid="pur-gr-form-date" /></label>
          @if (fieldError('businessDate')) { <p class="field-error" role="alert" data-testid="pur-gr-form-date-error">{{ 'pur.receipt.form.issue.businessDate' | translate }}</p> }</div>
        @if (order(); as o) { <div><span class="label">{{ 'pur.receipt.form.supplier' | translate }}</span>
          <span class="locked-value" data-testid="pur-gr-form-supplier">{{ supplierLabel(o) }} · {{ o.currency }}</span></div> }
      </div>
      @if (linesLoading()) { <p role="status" class="hint" data-testid="pur-gr-form-lines-loading">{{ 'pur.receipt.form.linesLoading' | translate }}</p> }
      @else if (linesError(); as e) { <erp-api-error-display [messageKey]="e.key" [traceId]="e.traceId" data-testid="pur-gr-form-lines-error" /> }
      @else if (!order()) { <p class="hint" data-testid="pur-gr-form-order-hint">{{ 'pur.receipt.form.orderHint' | translate }}</p> }
      @else {
      <h2>{{ 'pur.receipt.form.lines' | translate }}</h2>
      <p class="hint">{{ 'pur.receipt.form.linesNote' | translate }}</p>
      @if (fieldError('lines')) { <p class="field-error" role="alert" data-testid="pur-gr-form-lines-issue">{{ 'pur.receipt.form.issue.lines' | translate:{ max: maxLines } }}</p> }
      @if (draft.lines.length === 0) { <p class="warning" data-testid="pur-gr-form-no-open">{{ 'pur.receipt.form.noOpenLines' | translate }}</p> }
      @else { <div class="bulk">
        <button nz-button type="button" (click)="fillAvailable()" [disabled]="saving()" data-testid="pur-gr-form-fill">{{ 'pur.receipt.form.fillAvailable' | translate }}</button>
        <button nz-button type="button" (click)="applyWarehouse()" [disabled]="saving()" data-testid="pur-gr-form-warehouse-all">{{ 'pur.receipt.form.applyWarehouse' | translate }}</button></div> }
      @for (line of draft.lines; track line; let i = $index) { @let o = optionOf(line);
        <fieldset class="line" [class.received]="!!line.quantity.trim()" [class.refused]="lineRefusal() === line" [attr.data-testid]="'pur-gr-form-line-' + i">
          <legend>{{ 'pur.receipt.form.orderLineNo' | translate:{ number: o?.lineNo ?? line.purchaseOrderLineId } }}
            @if (line.lineNumber) { · {{ 'pur.receipt.actionLine' | translate:{ line: line.lineNumber } }} }</legend>
          <div class="material"><strong [attr.data-testid]="'pur-gr-form-material-' + i">{{ materialLabel(o, line) }}</strong>
            <span class="hint">{{ 'pur.receipt.form.trackingMode.' + line.trackingMode.toLowerCase() | translate }}</span>
            <span class="hint numeric" [attr.data-testid]="'pur-gr-form-open-' + i">{{ 'pur.receipt.form.openDetail' | translate:{
              ordered: qty(o?.orderedQuantity), received: qty(o?.postedReceived), pending: qty(o?.pendingReserved), available: qty(o?.availableQuantity) } }}</span>
            <span class="hint numeric" [attr.data-testid]="'pur-gr-form-cost-' + i">{{ o?.unitCost ? ('pur.receipt.form.unitCost' | translate:{ cost: qty(o?.unitCost) }) : ('pur.receipt.form.noCost' | translate) }}</span></div>
          <div><label><span>{{ 'pur.receipt.form.quantity' | translate }}</span>
            <input type="text" inputmode="decimal" [name]="'grQty' + i" autocomplete="off" [(ngModel)]="line.quantity" [disabled]="saving()"
              [placeholder]="'pur.receipt.form.quantityPlaceholder' | translate" [attr.aria-invalid]="fieldError('lines.' + i + '.quantity') || fieldError('lines.' + i + '.serialWhole')"
              [attr.data-testid]="'pur-gr-form-quantity-' + i" /></label>
            @if (fieldError('lines.' + i + '.quantity')) { <p class="field-error" role="alert" [attr.data-testid]="'pur-gr-form-quantity-error-' + i">{{ 'pur.receipt.form.issue.quantity' | translate }}</p> }
            @if (fieldError('lines.' + i + '.serialWhole')) { <p class="field-error" role="alert" [attr.data-testid]="'pur-gr-form-serial-whole-' + i">{{ 'pur.receipt.form.issue.serialWhole' | translate }}</p> }
            @if (overAvailable(line)) { <p class="warning" [attr.data-testid]="'pur-gr-form-over-' + i">{{ 'pur.receipt.form.overAvailable' | translate:{ available: qty(o?.availableQuantity) } }}</p> }
            @if (serverFieldError('lines.' + i + '.quantity'); as m) { <p class="field-error" role="alert" [attr.data-testid]="'pur-gr-form-server-quantity-' + i">{{ m }}</p> }</div>
          <div><span class="label">{{ 'pur.receipt.form.warehouse' | translate }}</span>
            <button nz-button type="button" class="picker" (click)="chooseWarehouse(line)" [disabled]="saving()" [attr.data-testid]="'pur-gr-form-warehouse-' + i"
              [attr.aria-label]="'pur.receipt.form.chooseWarehouse' | translate" [attr.aria-invalid]="fieldError('lines.' + i + '.warehouseId')">{{ warehouseLabel(line.warehouseId) }}</button>
            @if (fieldError('lines.' + i + '.warehouseId')) { <p class="field-error" role="alert" [attr.data-testid]="'pur-gr-form-warehouse-error-' + i">{{ 'pur.receipt.form.issue.warehouseId' | translate }}</p> }
            @if (serverFieldError('lines.' + i + '.warehouseId'); as m) { <p class="field-error" role="alert">{{ m }}</p> }</div>
          @if (line.trackingMode === 'Lot') { <div class="tracking" [attr.data-testid]="'pur-gr-form-lots-' + i">
            <span class="label">{{ 'pur.receipt.form.lots' | translate }}</span>
            @for (lot of line.lots; track lot; let j = $index) { <div class="lot">
              <label><span class="small">{{ 'pur.receipt.form.lotNo' | translate }}</span>
                <input [name]="'grLot' + i + '-' + j" autocomplete="off" [(ngModel)]="lot.lotNo" [disabled]="saving()" [maxlength]="lotMax + 1"
                  [placeholder]="'pur.receipt.form.lotNo' | translate" [attr.aria-invalid]="fieldError('lines.' + i + '.lots.' + j + '.lotNo')"
                  [attr.data-testid]="'pur-gr-form-lot-' + i + '-' + j" /></label>
              <label><span class="small">{{ 'pur.receipt.form.lotQuantity' | translate }}</span>
                <input type="text" inputmode="decimal" [name]="'grLotQty' + i + '-' + j" autocomplete="off" [(ngModel)]="lot.quantity" [disabled]="saving()"
                  [placeholder]="'pur.receipt.form.lotQuantity' | translate" [attr.aria-invalid]="fieldError('lines.' + i + '.lots.' + j + '.quantity')"
                  [attr.data-testid]="'pur-gr-form-lot-qty-' + i + '-' + j" /></label>
              <label><span class="small">{{ 'pur.receipt.form.manufactureDate' | translate }}</span>
                <input type="date" [name]="'grMade' + i + '-' + j" autocomplete="off" [(ngModel)]="lot.manufactureDate" [disabled]="saving()"
                  [attr.data-testid]="'pur-gr-form-lot-made-' + i + '-' + j" /></label>
              <label><span class="small">{{ 'pur.receipt.form.expiryDate' | translate }}</span>
                <input type="date" [name]="'grExpiry' + i + '-' + j" autocomplete="off" [(ngModel)]="lot.expiryDate" [disabled]="saving()"
                  [attr.aria-invalid]="fieldError('lines.' + i + '.lots.' + j + '.expiryDate')" [attr.data-testid]="'pur-gr-form-lot-expiry-' + i + '-' + j" /></label>
              <button nz-button nzType="link" type="button" (click)="removeLot(line, j)" [disabled]="saving()"
                [attr.data-testid]="'pur-gr-form-lot-remove-' + i + '-' + j">{{ 'pur.receipt.form.removeLot' | translate }}</button>
              @if (fieldError('lines.' + i + '.lots.' + j + '.lotNo')) { <p class="field-error" role="alert">{{ 'pur.receipt.form.issue.lotNo' | translate:{ max: lotMax } }}</p> }
              @if (fieldError('lines.' + i + '.lots.' + j + '.quantity')) { <p class="field-error" role="alert">{{ 'pur.receipt.form.issue.lotQuantity' | translate }}</p> }
              @if (fieldError('lines.' + i + '.lots.' + j + '.expiryDate')) { <p class="field-error" role="alert" [attr.data-testid]="'pur-gr-form-lot-date-error-' + i + '-' + j">{{ 'pur.receipt.form.issue.expiryDate' | translate }}</p> }
              @for (m of serverTrackingErrors(i, j); track m) { <p class="field-error" role="alert">{{ m }}</p> }
            </div> }
            <div><button nz-button type="button" (click)="addLot(line)" [disabled]="saving() || line.lots.length >= maxTracking"
              [attr.title]="line.lots.length >= maxTracking ? ('pur.receipt.form.issue.trackingCount' | translate:{ max: maxTracking }) : null"
              [attr.data-testid]="'pur-gr-form-lot-add-' + i">{{ 'pur.receipt.form.addLot' | translate }}</button></div></div> }
          @if (line.trackingMode === 'Serial') { <div class="tracking">
            <label><span class="label">{{ 'pur.receipt.form.serials' | translate }}</span>
              <textarea [name]="'grSerials' + i" rows="3" autocomplete="off" [(ngModel)]="line.serials" [disabled]="saving()"
                [attr.aria-invalid]="fieldError('lines.' + i + '.serials')" [attr.data-testid]="'pur-gr-form-serials-' + i"></textarea></label>
            <span class="hint">{{ 'pur.receipt.form.serialsHint' | translate }}</span>
            @if (fieldError('lines.' + i + '.serials')) { <p class="field-error" role="alert" [attr.data-testid]="'pur-gr-form-serials-error-' + i">{{ 'pur.receipt.form.issue.serials' | translate:{ max: serialMax } }}</p> }
            @for (m of serverTrackingErrors(i, null); track m) { <p class="field-error" role="alert">{{ m }}</p> }</div> }
          @if (line.trackingMode !== 'None') {
            @if (fieldError('lines.' + i + '.trackingDuplicate')) { <p class="field-error tracking-note" role="alert" [attr.data-testid]="'pur-gr-form-tracking-duplicate-' + i">{{ 'pur.receipt.form.issue.trackingDuplicate' | translate }}</p> }
            @if (fieldError('lines.' + i + '.trackingOver')) { <p class="field-error tracking-note" role="alert" [attr.data-testid]="'pur-gr-form-tracking-over-' + i">{{ 'pur.receipt.form.issue.trackingOver' | translate }}</p> }
            @if (fieldError('lines.' + i + '.trackingCount')) { <p class="field-error tracking-note" role="alert">{{ 'pur.receipt.form.issue.trackingCount' | translate:{ max: maxTracking } }}</p> }
            @if (captureShort(line); as c) { <p class="warning tracking-note" [attr.data-testid]="'pur-gr-form-capture-' + i">{{ 'pur.receipt.form.captureShort' | translate:c }}</p> } }
          @if (lineRefusal() === line) { <p class="field-error tracking-note" role="alert" [attr.data-testid]="'pur-gr-form-line-refusal-' + i">{{ 'pur.receipt.form.lineRefused' | translate }}</p> }
        </fieldset>
      } }
      <div class="actions">
        <button nz-button nzType="primary" type="button" (click)="save()" [disabled]="saving() || !order()"
          [attr.title]="saving() ? ('pur.receipt.actionBusy' | translate) : !order() ? ('pur.receipt.form.orderHint' | translate) : null" data-testid="pur-gr-form-save">
          {{ (saving() ? 'pur.receipt.actionBusy' : (id ? 'pur.receipt.form.saveRevision' : 'pur.receipt.form.save')) | translate }}</button>
      </div>
      }
    </section>`,
  styles: `.gr-form{display:grid;gap:16px;color:var(--erp-color-text)}header,.actions,.bulk{display:flex;gap:12px;align-items:center;flex-wrap:wrap}
    header{justify-content:space-between}h1{margin:0;font-size:20px;text-wrap:balance}h2{margin:0;font-size:16px}
    .header-fields{display:grid;grid-template-columns:repeat(3,minmax(180px,1fr));gap:12px}
    .header-fields label,.line label,.header-fields>div,.line>div{display:grid;gap:4px;min-width:0;align-content:start}
    .required{color:var(--erp-color-error-text)}
    .line{display:grid;grid-template-columns:minmax(220px,2fr) minmax(140px,1fr) minmax(160px,1fr);gap:10px;align-items:start;
      padding:12px;margin:0;border:1px solid var(--erp-color-border);border-radius:4px}
    .line.received{border-color:var(--erp-color-primary)}.line.refused{border-color:var(--erp-color-error-text);border-width:2px}
    .line legend{font-size:13px;padding:0 4px;width:auto;border:0;margin:0;color:var(--erp-color-text-secondary,inherit)}
    .material{gap:2px!important}.tracking,.tracking-note{grid-column:1/-1}
    .lot{display:grid;grid-template-columns:minmax(140px,2fr) minmax(100px,1fr) minmax(130px,1fr) minmax(130px,1fr) auto;gap:8px;align-items:end}
    .lot .field-error{grid-column:1/-1}
    input,select,textarea,.picker{min-height:32px;width:100%;background:var(--erp-color-bg-container);color:var(--erp-color-text);border:1px solid var(--erp-color-border);border-radius:4px}
    textarea{font-family:inherit;padding:4px 6px}
    input:focus-visible,select:focus-visible,textarea:focus-visible{outline:2px solid var(--erp-color-primary)}
    .picker{overflow:hidden;text-overflow:ellipsis;white-space:nowrap;text-align:left}
    button:disabled{cursor:not-allowed}.picker:disabled{opacity:.6}input[inputmode=decimal],.numeric{font-variant-numeric:tabular-nums}
    [aria-invalid=true]{border-color:var(--erp-color-error-text)}.field-error{color:var(--erp-color-error-text);margin:2px 0;font-size:12px}
    .hint{margin:0;font-size:12px;color:var(--erp-color-text-secondary,inherit)}.warning{margin:2px 0;font-size:12px;color:var(--erp-color-warning-text,#ad6800)}
    .success{color:var(--erp-color-success);margin:0}.notice{font-size:13px}.small{font-size:12px}
    .locked-value{min-height:32px;display:flex;align-items:center;overflow-wrap:anywhere}
    @media(max-width:1100px){.line,.header-fields{grid-template-columns:repeat(2,minmax(0,1fr))}.lot{grid-template-columns:repeat(2,minmax(0,1fr))}}`,
})
export class PurchaseReceiptForm implements HasUnsavedChanges {
  private readonly router = inject(Router);
  private readonly api = inject(PurchaseReceiptService);
  private readonly dialogs = inject(ErpDialogService);
  private readonly translate = inject(TranslateService);
  private readonly company = inject(CompanyContextService);
  private readonly permissions = inject(PermissionService);
  private readonly cdr = inject(ChangeDetectorRef);
  private readonly route = inject(ActivatedRoute);
  /** Revision mode (介面 4.6) when the route carries a saved receipt ID. */
  readonly id = Number(this.route.snapshot.paramMap.get('id')) || null;
  readonly canView = this.permissions.has('PUR.RECEIPT.VIEW');
  readonly maxLines = MAX_LINES; readonly maxTracking = MAX_TRACKING; readonly lotMax = LOT_MAX; readonly serialMax = SERIAL_MAX;
  readonly status = signal<PurchaseReceiptStatus | null>(null); readonly documentNo = signal<string | null>(null);
  readonly loading = signal(false); readonly loadError = signal<{ key: string; traceId: string | null } | null>(null);
  readonly conflicted = signal(false); readonly savedKey = signal('pur.receipt.form.saved');
  readonly error = signal<string | null>(null); readonly errorTrace = signal<string | null>(null);
  readonly errorDetails = signal<string[]>([]); readonly fieldErrors = signal<string[]>([]);
  readonly serverFieldErrors = signal<Record<string, string>>({});
  readonly saving = signal(false);
  readonly saved = signal<{ number: string; count: number } | null>(null);
  readonly order = signal<PurchaseReceiptOrderOption | null>(null);
  readonly linesLoading = signal(false);
  readonly linesError = signal<{ key: string; traceId: string | null } | null>(null);
  /** The row a 422 with `lineNo` points to (lot / serial / mode refusals). */
  readonly lineRefusal = signal<PurchaseReceiptLineDraft | null>(null);
  draft: PurchaseReceiptDraft = { purchaseOrderId: null, businessDate: '', lines: [] };
  private version = 0; private firstNew = 1;
  private baseline = ''; private revision = 0;
  private lastServerError: unknown = null;
  private sent: PurchaseReceiptLineDraft[] = []; private sentNumbers: number[] = [];
  private readonly options = new Map<number, PurchaseReceiptOrderLineOption>();
  private readonly warehouses = new Map<number, PurchaseReceiptWarehouseOption>();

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
  statusLabel(): string { const s = this.status(); return s ? `pur.receipt.state.${STATUS_LABEL[s]}` : ''; }
  fieldError(path: string): boolean { return this.fieldErrors().includes(path); }
  serverFieldError(path: string): string | null { return this.serverFieldErrors()[path] ?? null; }
  serverTrackingErrors(i: number, j: number | null): string[] {
    const prefix = j === null ? `lines.${i}.tracking` : `lines.${i}.tracking.${j}`;
    const all = this.serverFieldErrors();
    return Object.keys(all).filter(k => j === null ? k.startsWith(prefix) : k === prefix || k.startsWith(prefix + '.')).map(k => all[k]);
  }
  hasUnsavedChanges(): boolean { return JSON.stringify(this.draft) !== this.baseline; }
  qty(value: string | null | undefined): string { return value ? formatDecimalText(value) : '—'; }
  optionOf(line: PurchaseReceiptLineDraft): PurchaseReceiptOrderLineOption | null { return this.options.get(line.purchaseOrderLineId) ?? null; }
  orderLabel(): string {
    const o = this.order();
    return o ? `${o.documentNo} · ${o.businessDate ?? '—'}` : this.draft.purchaseOrderId ? `#${this.draft.purchaseOrderId}`
      : this.translate.instant('pur.receipt.form.chooseOrder');
  }
  supplierLabel(o: PurchaseReceiptOrderOption): string {
    return o.supplierCode ? `${o.supplierCode} · ${o.supplierName ?? ''}`.trim() : `#${o.supplierId}`;
  }
  materialLabel(o: PurchaseReceiptOrderLineOption | null, line: PurchaseReceiptLineDraft): string {
    return o?.materialCode ? `${o.materialCode} · ${o.materialName ?? ''}`.trim() : `#${o?.materialId ?? line.purchaseOrderLineId}`;
  }
  warehouseLabel(id: number | null): string {
    const w = id ? this.warehouses.get(id) : null;
    return w ? `${w.code} · ${w.name}` : id ? `#${id}` : this.translate.instant('pur.receipt.form.chooseWarehouse');
  }
  /** Soft warning only: a draft reserves nothing; SUBMIT refuses quantities above the open order quantity. */
  overAvailable(line: PurchaseReceiptLineDraft): boolean {
    const o = this.optionOf(line); const q = line.quantity.trim();
    return !!o && QUANTITY.test(q) && compareDecimalText(q, o.availableQuantity) > 0;
  }
  /** A tracked row whose capture does not yet total its quantity (allowed on a draft, refused by SUBMIT). */
  captureShort(line: PurchaseReceiptLineDraft): { captured: string; quantity: string } | null {
    const q = line.quantity.trim();
    if (line.trackingMode === 'None' || !QUANTITY.test(q) || !/[1-9]/.test(q)) return null;
    if (line.trackingMode === 'Serial' && !WHOLE.test(q)) return null;
    const parts = line.trackingMode === 'Lot' ? line.lots.map(l => l.quantity.trim()) : receiptSerials(line).map(() => '1');
    if (!parts.every(p => QUANTITY.test(p))) return null;
    const captured = sumDecimalText(parts);
    return compareDecimalText(captured, q) < 0 ? { captured: formatDecimalText(captured), quantity: formatDecimalText(q) } : null;
  }

  /** Reads the saved receipt (EDIT scope) and its order lines together; the order is shown read-only. */
  private load(): void {
    const revision = this.revision;
    this.loading.set(true); this.loadError.set(null);
    this.api.getForEdit(this.id!).subscribe({
      next: detail => {
        if (revision !== this.revision) return;
        this.version = detail.version; this.status.set(detail.status); this.documentNo.set(detail.documentNo);
        if (!this.editable()) { this.loading.set(false); this.cdr.markForCheck(); return; }
        this.api.orderLines(detail.purchaseOrderId).subscribe({
          next: lines => { if (revision !== this.revision) return; this.loading.set(false);
            this.order.set(lines.order); this.options.clear(); lines.lines.forEach(l => this.options.set(l.id, l));
            this.fill(detail, lines.lines); this.labelWarehouses(revision); this.cdr.markForCheck(); },
          error: (e: unknown) => { if (revision !== this.revision) return; this.loading.set(false);
            this.loadError.set({ key: this.formKey(e, 'pur.receipt.form.sourceUnavailable'), traceId: apiErrorTraceId(e) }); this.cdr.markForCheck(); },
        });
      },
      error: (e: unknown) => { if (revision !== this.revision) return; this.loading.set(false);
        this.loadError.set({ key: this.formKey(e), traceId: apiErrorTraceId(e) }); this.cdr.markForCheck(); },
    });
  }
  /** Saved rows first (also those with no open quantity left), then open order lines not yet on the receipt. */
  private fill(detail: PurchaseReceiptDetail, lines: PurchaseReceiptOrderLineOption[]): void {
    const modeOf = (lineId: number) => this.options.get(lineId)?.trackingMode ?? 'None';
    const saved: PurchaseReceiptLineDraft[] = [...detail.lines].sort((a, b) => a.lineNumber - b.lineNumber).map(line => ({
      lineNumber: line.lineNumber, purchaseOrderLineId: line.purchaseOrderLineId, trackingMode: modeOf(line.purchaseOrderLineId),
      quantity: trimDecimalText(line.quantity), warehouseId: line.warehouseId,
      lots: line.tracking.filter(t => t.lotNo !== null).map(t => ({ lotNo: t.lotNo ?? '', quantity: trimDecimalText(t.quantity),
        manufactureDate: t.manufactureDate ?? '', expiryDate: t.expiryDate ?? '' })),
      serials: line.tracking.filter(t => t.serialNo !== null).map(t => t.serialNo).join('\n') }));
    const onReceipt = new Set(detail.lines.map(l => l.purchaseOrderLineId));
    this.firstNew = Math.max(0, ...detail.lines.map(l => l.lineNumber)) + 1;
    this.draft = { purchaseOrderId: detail.purchaseOrderId, businessDate: detail.businessDate ?? '',
      lines: [...saved, ...this.openRows(lines.filter(l => !onReceipt.has(l.id)))] };
    this.fieldErrors.set([]); this.lineRefusal.set(null);
    this.baseline = JSON.stringify(this.draft);
  }
  /** Names the saved warehouses (first 200 active ones by code); an inactive or unlisted one keeps its saved #ID. */
  private labelWarehouses(revision: number): void {
    if (!this.draft.lines.some(l => l.warehouseId)) return;
    this.api.warehouseOptions({ page: 1, pageSize: 200, keyword: '' }).subscribe({
      next: page => { if (revision !== this.revision) return;
        page.items.forEach(w => { if (!this.warehouses.has(w.id)) this.warehouses.set(w.id, w); }); this.cdr.markForCheck(); },
      error: () => undefined,
    });
  }
  private openRows(lines: PurchaseReceiptOrderLineOption[]): PurchaseReceiptLineDraft[] {
    return lines.filter(l => compareDecimalText(l.availableQuantity, '0') > 0).map(l => ({ lineNumber: null, purchaseOrderLineId: l.id,
      trackingMode: l.trackingMode, quantity: '', warehouseId: null, lots: [], serials: '' }));
  }

  /** 409: the user decides to drop the input and re-read the saved receipt (confirmed first). */
  confirmReload(): void {
    if (!this.id) return;
    this.dialogs.confirm({ titleKey: 'pur.receipt.form.reloadConfirm', contentKey: 'pur.receipt.form.reloadWarning',
      okKey: 'pur.receipt.form.reload' }).subscribe(confirmed => {
      if (!confirmed) return;
      this.clearErrors(); this.conflicted.set(false); this.load(); this.cdr.markForCheck();
    });
  }

  /** Choosing another order replaces every row; typed quantities are discarded only after confirmation. */
  chooseOrder(): void {
    const revision = this.revision;
    this.dialogs.select<PurchaseReceiptOrderOption>({ titleKey: 'pur.receipt.form.chooseOrder',
      columns: [{ key: 'documentNo', labelKey: 'pur.receipt.form.orderNo', value: row => row.documentNo },
        { key: 'businessDate', labelKey: 'pur.receipt.businessDate', value: row => row.businessDate ?? '—' },
        { key: 'supplier', labelKey: 'pur.receipt.form.supplier', value: row => this.supplierLabel(row) },
        { key: 'currency', labelKey: 'pur.receipt.currency', value: row => row.currency },
        { key: 'receivableLineCount', labelKey: 'pur.receipt.form.openLineCount', value: row => row.receivableLineCount }],
      load: query => this.api.orderOptions(query), rowKey: row => row.id, searchPlaceholderKey: 'pur.receipt.form.orderSearch',
      errorCodes: PURCHASE_RECEIPT_FORM_ERROR_CODES }).subscribe(rows => {
      const chosen = rows?.[0];
      if (!chosen || revision !== this.revision || chosen.id === this.draft.purchaseOrderId) return;
      const typed = this.draft.lines.some(l => l.quantity.trim() || l.warehouseId || l.lots.length || l.serials.trim());
      if (!typed) { this.loadOrder(chosen); return; }
      this.dialogs.confirm({ titleKey: 'pur.receipt.form.changeOrderConfirm', contentKey: 'pur.receipt.form.changeOrderWarning',
        okKey: 'pur.receipt.form.changeOrder' }).subscribe(ok => { if (ok && revision === this.revision) this.loadOrder(chosen); });
    });
  }
  private loadOrder(chosen: PurchaseReceiptOrderOption): void {
    const revision = this.revision;
    this.draft.purchaseOrderId = chosen.id; this.draft.lines = []; this.order.set(chosen); this.options.clear();
    this.fieldErrors.set([]); this.clearErrors(); this.lineRefusal.set(null);
    this.linesLoading.set(true); this.linesError.set(null); this.cdr.markForCheck();
    this.api.orderLines(chosen.id).subscribe({
      next: result => { if (revision !== this.revision || this.draft.purchaseOrderId !== chosen.id) return;
        this.linesLoading.set(false); this.order.set(result.order);
        result.lines.forEach(l => this.options.set(l.id, l)); this.draft.lines = this.openRows(result.lines); this.cdr.markForCheck(); },
      error: (e: unknown) => { if (revision !== this.revision || this.draft.purchaseOrderId !== chosen.id) return;
        this.linesLoading.set(false); this.order.set(null); this.draft.purchaseOrderId = null;
        this.linesError.set({ key: this.formKey(e, 'pur.receipt.form.sourceUnavailable'), traceId: apiErrorTraceId(e) }); this.cdr.markForCheck(); },
    });
  }
  /** After INVALID_SOURCE / QUANTITY_EXCEEDED the open quantities are re-read (rows and typed input are kept). */
  private refreshOptions(): void {
    const id = this.draft.purchaseOrderId; const revision = this.revision;
    if (!id) return;
    this.api.orderLines(id).subscribe({
      next: result => { if (revision !== this.revision) return; this.order.set(result.order);
        result.lines.forEach(l => this.options.set(l.id, l)); this.cdr.markForCheck(); },
      error: () => undefined,
    });
  }

  private pickWarehouse(apply: (w: PurchaseReceiptWarehouseOption) => void): void {
    const revision = this.revision;
    this.dialogs.select<PurchaseReceiptWarehouseOption>({ titleKey: 'pur.receipt.form.chooseWarehouse',
      columns: [{ key: 'code', labelKey: 'pur.receipt.form.code', value: row => row.code },
        { key: 'name', labelKey: 'pur.receipt.form.name', value: row => row.name }],
      load: query => this.api.warehouseOptions(query), rowKey: row => row.id, errorCodes: PURCHASE_RECEIPT_FORM_ERROR_CODES }).subscribe(rows => {
      if (!rows?.[0] || revision !== this.revision) return;
      this.warehouses.set(rows[0].id, rows[0]); apply(rows[0]); this.cdr.markForCheck();
    });
  }
  chooseWarehouse(line: PurchaseReceiptLineDraft): void { this.pickWarehouse(w => { line.warehouseId = w.id; }); }
  /** Fills only rows without a warehouse yet; rows already set keep their choice. */
  applyWarehouse(): void { this.pickWarehouse(w => this.draft.lines.forEach(line => { if (!line.warehouseId) line.warehouseId = w.id; })); }
  /** Fills blank quantities with the open quantity of each line (typed quantities are kept). */
  fillAvailable(): void {
    for (const line of this.draft.lines) {
      const o = this.optionOf(line);
      if (!line.quantity.trim() && o && compareDecimalText(o.availableQuantity, '0') > 0) line.quantity = trimDecimalText(o.availableQuantity);
    }
  }
  addLot(line: PurchaseReceiptLineDraft): void {
    if (line.lots.length < MAX_TRACKING) line.lots.push({ lotNo: '', quantity: '', manufactureDate: '', expiryDate: '' });
  }
  removeLot(line: PurchaseReceiptLineDraft, index: number): void { line.lots.splice(index, 1); }

  save(): void {
    if (this.saving() || !this.ready()) return;
    const errors = purchaseReceiptFieldErrors(this.draft); this.fieldErrors.set(errors);
    this.clearErrors(); this.conflicted.set(false); this.lineRefusal.set(null);
    if (errors.length) { this.error.set('pur.receipt.form.invalidForm'); this.focus(errors[0]); return; }
    this.saving.set(true);
    const revision = this.revision;
    this.sent = receivedLines(this.draft); this.sentNumbers = receiptLineNumbers(this.draft, this.firstNew);
    const wasRejected = this.status() === 'Rejected';
    const request = this.id ? this.api.update(this.id, this.version, this.draft, this.firstNew) : this.api.create(this.draft);
    request.subscribe({
      next: saved => { if (revision !== this.revision) return;
        this.saving.set(false);
        const result = { number: saved.documentNo, count: saved.lines.length };
        const key = !this.id ? 'pur.receipt.form.saved' : wasRejected ? 'pur.receipt.form.updatedFromRejected' : 'pur.receipt.form.updated';
        this.baseline = JSON.stringify(this.draft);
        this.dialogs.success(key, result);
        if (this.canView) { void this.router.navigateByUrl(`/pur/purchase-receipts?id=${saved.id}`); return; }
        if (this.id) { this.load(); } else { this.reset(); }
        this.savedKey.set(key); this.saved.set(result); this.cdr.markForCheck();
      },
      error: (e: unknown) => { if (revision !== this.revision) return;
        this.saving.set(false); this.explain(e);
        const code = e instanceof HttpErrorResponse ? (e.error as { errorCode?: unknown } | null)?.errorCode : undefined;
        if (this.id && e instanceof HttpErrorResponse && e.status === 409) this.conflicted.set(true);
        else if (this.id && (RELOAD_CODES.includes(code as string) || code === 'PUR.RECEIPT.NOT_FOUND')) this.load();
        else if (code === 'PUR.RECEIPT.INVALID_SOURCE' || code === 'PUR.RECEIPT.QUANTITY_EXCEEDED') this.refreshOptions();
        this.cdr.markForCheck(); },
    });
  }

  private focus(path: string): void {
    const parts = path.split('.');
    const id = path === 'purchaseOrderId' ? 'pur-gr-form-order' : path === 'businessDate' ? 'pur-gr-form-date'
      : path === 'lines' ? 'pur-gr-form-fill'
      : parts[2] === 'warehouseId' ? `pur-gr-form-warehouse-${parts[1]}`
      : parts[2] === 'lots' ? `pur-gr-form-${parts[4] === 'lotNo' ? 'lot' : parts[4] === 'quantity' ? 'lot-qty' : 'lot-expiry'}-${parts[1]}-${parts[3]}`
      : parts[2] === 'serials' ? `pur-gr-form-serials-${parts[1]}`
      : parts[2]?.startsWith('tracking') ? (this.draft.lines[Number(parts[1])]?.trackingMode === 'Serial'
        ? `pur-gr-form-serials-${parts[1]}` : `pur-gr-form-lot-add-${parts[1]}`)
      : `pur-gr-form-quantity-${parts[1]}`;
    setTimeout(() => document.querySelector<HTMLElement>(`[data-testid="${id}"]`)?.focus());
  }
  private clearErrors(): void {
    this.error.set(null); this.errorTrace.set(null); this.errorDetails.set([]); this.serverFieldErrors.set({});
    this.lastServerError = null; this.saved.set(null);
  }
  /** Form wording for save refusals; everything else uses the shared API error keys. */
  private formKey(error: unknown, invalidSourceKey = 'pur.receipt.form.error.PUR.RECEIPT.INVALID_SOURCE'): string {
    const code = error instanceof HttpErrorResponse ? (error.error as { errorCode?: unknown } | null)?.errorCode : undefined;
    if (code === 'PUR.RECEIPT.INVALID_SOURCE') return invalidSourceKey;
    if (typeof code === 'string' && FORM_CODES.includes(code)) return `pur.receipt.form.error.${code}`;
    if (error instanceof HttpErrorResponse && error.status === 404) return 'pur.receipt.form.error.PUR.RECEIPT.NOT_FOUND';
    return apiErrorKey(error, PURCHASE_RECEIPT_FORM_ERROR_CODES);
  }

  /**
   * Server refusal: message in the user's language, field reasons beside the rows (400 paths are indexes into the sent rows),
   * the receipt line a 422 `lineNo` names, and a plain "not saved".
   */
  private explain(error: unknown): void {
    this.lastServerError = error;
    const key = !this.id && error instanceof HttpErrorResponse && error.status === 409 ? 'pur.receipt.form.createConflict'
      : this.formKey(error);
    const t = (k: string, p?: object) => this.translate.instant(k, p) as string;
    const inline: Record<string, string> = {}; const details: string[] = [];
    const body = error instanceof HttpErrorResponse ? error.error as { errors?: unknown; lineNo?: unknown } | null : null;
    const fields = error instanceof HttpErrorResponse && error.status === 400 ? body?.errors : null;
    if (fields && typeof fields === 'object' && !Array.isArray(fields)) {
      for (const path of Object.keys(fields).slice(0, 20)) {
        const match = /^lines\[(\d+)\](?:\.(\w+))?(?:\[(\d+)\])?(?:\.(\w+))?$/i.exec(path);
        const row = match ? this.sent[Number(match[1])] : undefined;
        const index = row ? this.draft.lines.indexOf(row) : -1;
        const raw = match?.[4] ?? match?.[2] ?? path; const field = raw.charAt(0).toLowerCase() + raw.slice(1);
        const label = t(`pur.receipt.form.${FIELD_LABEL[field] ?? 'field'}`);
        const name = index >= 0 ? t('pur.receipt.form.lineField', { number: this.optionOf(row!)?.lineNo ?? index + 1, field: label }) : label;
        const reason = t('pur.receipt.form.serverFieldInvalid');
        if (index >= 0) {
          const local = match![3] !== undefined ? `lines.${index}.tracking.${match![3]}${match![4] ? '.' + match![4] : ''}`
            : match![2]?.toLowerCase() === 'tracking' ? `lines.${index}.tracking` : `lines.${index}.${field}`;
          inline[local] = `${name}: ${reason}`;
        }
        details.push(t('pur.receipt.form.fieldReason', { name, reason }));
      }
    }
    const lineNo = body?.lineNo;
    if (Number.isSafeInteger(lineNo) && (lineNo as number) > 0) {
      const at = this.sentNumbers.indexOf(lineNo as number);
      const row = at >= 0 ? this.sent[at] : undefined;
      this.lineRefusal.set(row ?? null);
      details.push(t('pur.receipt.form.refusedLine', { line: row ? (this.optionOf(row)?.lineNo ?? lineNo) : lineNo }));
    }
    // A lost connection or a 5xx may come after the commit: never claim nothing changed (MASTER_PROMPT 20.1, ADR-235).
    const unknown = error instanceof HttpErrorResponse && (error.status === 0 || error.status >= 500);
    details.push(t(unknown ? 'pur.receipt.form.saveUnknown' : 'pur.receipt.form.notSaved'));
    this.error.set(key); this.errorTrace.set(apiErrorTraceId(error));
    this.errorDetails.set(details); this.serverFieldErrors.set(inline);
  }
}

