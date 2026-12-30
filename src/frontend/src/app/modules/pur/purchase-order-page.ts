import { ChangeDetectionStrategy, ChangeDetectorRef, Component, DestroyRef, computed, effect, inject, signal, untracked } from '@angular/core';
import { HttpErrorResponse } from '@angular/common/http';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { Observable, Subscription } from 'rxjs';
import { TranslatePipe } from '@ngx-translate/core';
import { NzAlertModule } from 'ng-zorro-antd/alert';
import { NzButtonModule } from 'ng-zorro-antd/button';
import { NzTableModule, NzTableQueryParams } from 'ng-zorro-antd/table';
import { HasPermissionDirective } from '../../core/auth/has-permission.directive';
import { PermissionService } from '../../core/auth/permission.service';
import { DocumentPrintService } from '../../shared/printing/document-print.service';
import { CompanyContextService } from '../../core/company/company-context.service';
import { apiErrorTraceId } from '../../core/http/api-error';
import { ApiErrorDisplay } from '../../shared/api-error-display';
import { displayTime } from '../../shared/date';
import { ErpDialogService } from '../../shared/dialogs/dialog.service';
import { FocusOnInit } from '../../shared/forms/focus-on-init';
import { checkCsvExport, saveBlob } from '../../shared/export/csv-export';
import { savedReferenceLabel } from '../../shared/reference-label';
import { DocumentStatus, StatusTag } from '../../shared/status-tag/status-tag';
import {
  PURCHASE_ORDER_EXPORT_FILE, PURCHASE_ORDER_REASON_MAX, PURCHASE_ORDER_SORTS, PURCHASE_ORDER_STATUSES, PurchaseOrderActionFailure,
  PurchaseOrderActionResult, PurchaseOrderDetail, PurchaseOrderExportFailure, PurchaseOrderFilter, PurchaseOrderFilterIssue,
  PurchaseOrderLine, PurchaseOrderReasonIssue, PurchaseOrderRequisitionLineOption, PurchaseOrderService, PurchaseOrderStatus,
  PurchaseOrderShortage, PurchaseOrderSummary, PurchaseOrderSupplierOption,
  PURCHASE_ORDER_ERROR_CODES, purchaseOrderActionFailure, purchaseOrderCancelReasonIssue, purchaseOrderExportFailure,
  purchaseOrderFilterIssue, purchaseOrderMoney,
} from './purchase-order.service';

/** Shared tag tone: pending approval uses the pending tone; a cancelled order is muted like a voided document. */
const TAG_STATUS: Record<PurchaseOrderStatus, DocumentStatus> = {
  Draft: 'Draft', PendingApproval: 'Submitted', Approved: 'Approved', Rejected: 'Rejected', Cancelled: 'Voided',
};
const EMPTY_FILTER: PurchaseOrderFilter = { keyword: '', from: '', to: '', status: '', supplierId: null, requisitionLineId: null };

/**
 * 介面 3.1 Purchase Order View Interface (WU-PUR-006e4): read-only list, saved detail with sources and SYS approval history,
 * server CSV of the applied filters and sort, and print that re-reads the saved detail first. WU-PUR-006f1 adds the lifecycle
 * buttons (REQ_IO_A3.1.4): SUBMIT / DELETE for Draft and Rejected, CANCEL with a reason for Approved — each shown only with its
 * permission, confirmed first, explained when disabled, and followed by a re-read of the saved order.
 */
@Component({
  selector: 'erp-purchase-order-page',
  imports: [FormsModule, RouterLink, TranslatePipe, ApiErrorDisplay, FocusOnInit, HasPermissionDirective, StatusTag, NzAlertModule, NzButtonModule, NzTableModule],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <section class="orders"><header><h1>{{ 'pur.order.title' | translate }}</h1>
      <a nz-button nzType="primary" routerLink="/pur/purchase-orders/new" *erpHasPermission="'PUR.ORDER.CREATE'" data-testid="pur-order-new">{{ 'pur.order.new' | translate }}</a></header>
      <form class="filters" (ngSubmit)="search()" data-testid="pur-order-filters">
        <label>{{ 'pur.order.keyword' | translate }} <input type="search" name="poKeyword" autocomplete="off" [(ngModel)]="filter.keyword"
          data-testid="pur-order-keyword" /></label>
        <label>{{ 'pur.order.from' | translate }} <input type="date" name="poFrom" autocomplete="off" [(ngModel)]="filter.from"
          data-testid="pur-order-from" /></label>
        <label>{{ 'pur.order.to' | translate }} <input type="date" name="poTo" autocomplete="off" [(ngModel)]="filter.to"
          data-testid="pur-order-to" /></label>
        <label>{{ 'pur.order.status' | translate }} <select name="poStatus" autocomplete="off" [(ngModel)]="filter.status" data-testid="pur-order-status">
          <option value="">{{ 'pur.order.allStatuses' | translate }}</option>
          @for (s of statuses; track s) { <option [value]="s">{{ statusLabel(s) | translate }}</option> }</select></label>
        @if (canChooseSupplier()) {
          <div class="supplier-filter" role="group" aria-labelledby="pur-order-supplier-label"><span id="pur-order-supplier-label">{{ 'pur.order.supplier' | translate }}</span>
            <span class="picker"><span class="picked" [class.none]="filter.supplierId === null" [attr.title]="supplierFilterText()" data-testid="pur-order-supplier-picked">{{ supplierFilterText() ?? ('pur.order.supplierFilter.all' | translate) }}</span>
              <button nz-button type="button" (click)="chooseSupplier()" data-testid="pur-order-supplier-choose">{{ 'pur.order.supplierFilter.choose' | translate }}</button>
              @if (filter.supplierId !== null) { <button nz-button type="button" (click)="clearSupplier()" data-testid="pur-order-supplier-clear">{{ 'pur.order.supplierFilter.clear' | translate }}</button> }</span></div>
        } @else {
          <label>{{ 'pur.order.supplierId' | translate }} <input type="number" name="poSupplier" min="1" step="1" inputmode="numeric" autocomplete="off"
            [(ngModel)]="filter.supplierId" data-testid="pur-order-supplier" /></label> }
        <div class="supplier-filter" role="group" aria-labelledby="pur-order-source-label"><span id="pur-order-source-label">{{ 'pur.order.sourceLine' | translate }}</span>
          <span class="picker"><span class="picked" [class.none]="filter.requisitionLineId === null" [attr.title]="sourceFilterText()" data-testid="pur-order-source-picked">{{ sourceFilterText() ?? ('pur.order.sourceFilter.all' | translate) }}</span>
            <button nz-button type="button" (click)="chooseSource()" data-testid="pur-order-source-choose">{{ 'pur.order.sourceFilter.choose' | translate }}</button>
            @if (filter.requisitionLineId !== null) { <button nz-button type="button" (click)="clearSource()" data-testid="pur-order-source-clear">{{ 'pur.order.sourceFilter.clear' | translate }}</button> }</span></div>
        <label>{{ 'pur.order.sort' | translate }} <select name="poSort" autocomplete="off" [(ngModel)]="sort" data-testid="pur-order-sort">
          @for (s of sorts; track s) { <option [value]="s">{{ sortLabel(s) | translate }}</option> }</select></label>
        <button nz-button nzType="primary" type="submit" data-testid="pur-order-search">{{ 'pur.order.search' | translate }}</button>
        <button nz-button type="button" (click)="reset()" data-testid="pur-order-reset">{{ 'pur.order.reset' | translate }}</button>
      </form>
      @if (filterIssue(); as issue) { <p class="field-error" role="alert" data-testid="pur-order-filter-error">{{ 'pur.order.filterIssue.' + issue | translate }}</p> }
      @if (error()) { <erp-api-error-display data-testid="pur-order-error" [messageKey]="error()!" [traceId]="traceId()" /> }
      <div class="export" *erpHasPermission="'PUR.ORDER.EXPORT'">
        <button nz-button type="button" [disabled]="!!exportBlockedKey()" [nzLoading]="exporting()" (click)="exportCsv()"
          aria-describedby="pur-order-export-hint" data-testid="pur-order-export">{{ (exporting() ? 'pur.order.exporting' : 'pur.order.export') | translate }}</button>
        <span id="pur-order-export-hint" class="hint" data-testid="pur-order-export-hint">{{ (exportBlockedKey() ?? 'pur.order.exportScope') | translate }}</span>
      </div>
      <div class="export-result" aria-live="polite" *erpHasPermission="'PUR.ORDER.EXPORT'">
        @if (exportNotice(); as notice) { <nz-alert [nzType]="notice.type" nzShowIcon
          [nzMessage]="notice.key | translate: { count: notice.count.toLocaleString() }" data-testid="pur-order-export-notice" /> }
        @if (exportFailure(); as failure) { <erp-api-error-display [messageKey]="failure.key" [traceId]="failure.traceId"
          [details]="failure.details" data-testid="pur-order-export-error" /> }
      </div>
      <nz-table #table [nzData]="rows()" [nzLoading]="loading()" [nzFrontPagination]="false" [nzTotal]="total()"
        [nzPageIndex]="page()" [nzPageSize]="pageSize()" [nzShowSizeChanger]="true" (nzQueryParams)="onQuery($event)"
        [nzNoResult]="(listFailed() ? 'pur.order.loadFailed' : filtered() ? 'pur.order.searchEmpty' : 'pur.order.empty') | translate"
        data-testid="pur-order-table">
        <thead><tr><th>{{ 'pur.order.number' | translate }}</th><th>{{ 'pur.order.businessDate' | translate }}</th>
          <th>{{ 'pur.order.supplier' | translate }}</th><th>{{ 'pur.order.status' | translate }}</th>
          <th>{{ 'pur.order.currency' | translate }}</th><th class="num">{{ 'pur.order.baseGross' | translate }}</th>
          <th class="num">{{ 'pur.order.lineCount' | translate }}</th></tr></thead>
        <tbody>@for (row of table.data; track row.id) { <tr [attr.data-testid]="'pur-order-row-' + row.id">
          <td><button nz-button nzType="link" type="button" (click)="view(row)">{{ row.documentNo ?? ('pur.order.unnumbered' | translate) }}</button></td>
          <td>{{ row.businessDate ?? '—' }}</td><td [attr.data-testid]="'pur-order-supplier-' + row.id">{{ supplier(row) }}</td>
          <td><erp-status-tag [status]="tag(row.status)" [labelKey]="statusLabel(row.status)" /></td>
          <td>{{ row.currency }}</td><td class="num">{{ money(row.baseGross) }}</td><td class="num">{{ row.lineCount }}</td></tr> }</tbody>
      </nz-table>
      @if (detail(); as d) { <section class="detail" data-testid="pur-order-detail" aria-labelledby="pur-order-detail-title">
        <div class="detail-head"><h2 id="pur-order-detail-title">{{ d.documentNo ?? ('pur.order.unnumbered' | translate) }}</h2>
          <erp-status-tag [status]="tag(d.status)" [labelKey]="statusLabel(d.status)" testId="pur-order-detail-status" />
          <span class="spacer"></span>
          @if (d.status === 'Draft' || d.status === 'Rejected') {
            <a *erpHasPermission="'PUR.ORDER.EDIT'" nz-button [routerLink]="['/pur/purchase-orders', d.id, 'edit']"
              data-testid="pur-order-edit">{{ 'pur.order.edit' | translate }}</a>
            <button *erpHasPermission="'PUR.ORDER.SUBMIT'" nz-button nzType="primary" type="button" [disabled]="submitBlocked(d)"
              [attr.aria-describedby]="actionHint(d) ? 'pur-order-action-hint' : null" [attr.aria-busy]="busy()" (click)="submit(d)"
              data-testid="pur-order-submit">{{ 'pur.order.submit' | translate }}</button>
            <button *erpHasPermission="'PUR.ORDER.DELETE'" nz-button nzDanger type="button" [disabled]="busy()"
              [attr.aria-describedby]="actionHint(d) ? 'pur-order-action-hint' : null" (click)="remove(d)"
              data-testid="pur-order-delete">{{ 'pur.order.delete' | translate }}</button> }
          @if (d.status === 'Approved' && !cancelOpen()) {
            <button *erpHasPermission="'PUR.ORDER.CANCEL'" nz-button nzDanger type="button" [disabled]="busy()"
              [attr.aria-describedby]="actionHint(d) ? 'pur-order-action-hint' : null" (click)="openCancel()"
              data-testid="pur-order-cancel">{{ 'pur.order.cancel' | translate }}</button> }
          <button nz-button type="button" [disabled]="printing()" [nzLoading]="printing()" (click)="print(d)" data-testid="pur-order-print">{{ (printing() ? 'pur.order.printing' : 'pur.order.print') | translate }}</button>
          <button nz-button type="button" (click)="closeDetail()" data-testid="pur-order-close">{{ 'pur.order.close' | translate }}</button></div>
        @if (actionHint(d); as hint) { <p id="pur-order-action-hint" class="hint" data-testid="pur-order-action-hint">{{ hint | translate }}</p> }
        @if (cancelOpen() && d.status === 'Approved') {
          <form class="cancel" (ngSubmit)="confirmCancel(d)" data-testid="pur-order-cancel-form" aria-labelledby="pur-order-cancel-title">
            <h3 id="pur-order-cancel-title">{{ 'pur.order.cancelTitle' | translate }}</h3>
            <p class="hint">{{ 'pur.order.cancelHelp' | translate }}</p>
            <label for="pur-order-cancel-reason">{{ 'pur.order.cancelReason' | translate }}</label>
            <textarea id="pur-order-cancel-reason" erpFocusOnInit rows="3" name="poCancelReason" autocomplete="off" [attr.maxlength]="reasonMax"
              [value]="cancelReason()" [disabled]="busy()" (input)="cancelReason.set($any($event.target).value)"
              [attr.aria-invalid]="reasonIssue() ? 'true' : null" [attr.aria-describedby]="reasonIssue() ? 'pur-order-cancel-reason-error' : null"
              data-testid="pur-order-cancel-reason"></textarea>
            @if (reasonIssue(); as issue) { <p id="pur-order-cancel-reason-error" class="field-error" role="alert"
              data-testid="pur-order-cancel-reason-error">{{ 'pur.order.reasonIssue.' + issue | translate: { max: reasonMax } }}</p> }
            <div class="cancel-actions">
              <button nz-button nzType="primary" nzDanger type="submit" [disabled]="busy()" [attr.aria-busy]="busy()"
                data-testid="pur-order-cancel-confirm">{{ 'pur.order.cancelConfirm' | translate }}</button>
              <button nz-button type="button" [disabled]="busy()" (click)="closeCancel()" data-testid="pur-order-cancel-back">{{ 'pur.order.cancelBack' | translate }}</button>
            </div></form> }
        @if (actionFailure(); as failure) { <div class="action-error" aria-live="polite">
          <erp-api-error-display data-testid="pur-order-action-error" [messageKey]="failure.key" [traceId]="failure.traceId" [details]="failure.fields" />
          @if (failure.shortages.length || failure.lineNos.length) { <ul class="action-details" data-testid="pur-order-action-details">
            @for (s of failure.shortages; track s.requisitionLineId) { <li>{{ 'pur.order.shortageDetail' | translate: { line: shortageSource(d, s),
              orders: s.orderLineNos.join(', '), requested: s.requested, available: s.available } }}</li> }
            @if (failure.lineNos.length) { <li>{{ 'pur.order.invalidLines' | translate: { lines: failure.lineNos.join(', ') } }}</li> }
          </ul> } </div> }
        <dl class="facts">
          <div><dt>{{ 'pur.order.businessDate' | translate }}</dt><dd>{{ d.businessDate ?? '—' }}</dd></div>
          <div><dt>{{ 'pur.order.supplier' | translate }}</dt><dd data-testid="pur-order-detail-supplier">{{ supplier(d) }}</dd></div>
          <div><dt>{{ 'pur.order.currency' | translate }}</dt><dd>{{ d.currency }}</dd></div>
          <div><dt>{{ 'pur.order.exchangeRate' | translate }}</dt><dd>{{ d.exchangeRate ?? '—' }}{{ d.baseCurrencyCode ? ' (' + d.baseCurrencyCode + ')' : '' }}</dd></div>
          <div><dt>{{ 'pur.order.baseNet' | translate }}</dt><dd>{{ money(d.baseNet) }}</dd></div>
          <div><dt>{{ 'pur.order.baseTax' | translate }}</dt><dd>{{ money(d.baseTax) }}</dd></div>
          <div><dt>{{ 'pur.order.baseGross' | translate }}</dt><dd data-testid="pur-order-detail-gross">{{ money(d.baseGross) }}</dd></div>
          <div class="screen-only"><dt>{{ 'pur.order.rfq' | translate }}</dt><dd data-testid="pur-order-detail-rfq">{{ d.rfqDocumentNo ?? ('pur.order.manual' | translate) }}</dd></div>
          <div class="screen-only"><dt>{{ 'pur.order.version' | translate }}</dt><dd>{{ d.version }}</dd></div>
          @if (d.remark) { <div class="wide"><dt>{{ 'pur.order.remark' | translate }}</dt><dd>{{ d.remark }}</dd></div> }
        </dl>
        <h3>{{ 'pur.order.lines' | translate }}</h3>
        <div class="scroll"><table data-testid="pur-order-lines"><thead><tr><th>#</th><th>{{ 'pur.order.item' | translate }}</th>
          <th class="num">{{ 'pur.order.quantity' | translate }}</th><th class="num">{{ 'pur.order.unitPrice' | translate }}</th>
          <th class="num">{{ 'pur.order.taxRate' | translate }}</th><th class="num">{{ 'pur.order.lineGross' | translate }}</th>
          <th class="screen-only">{{ 'pur.order.award' | translate }}</th><th class="screen-only">{{ 'pur.order.requisition' | translate }}</th>
          <th class="num screen-only">{{ 'pur.order.requisitionQuantity' | translate }}</th><th class="num screen-only">{{ 'pur.order.orderedQuantity' | translate }}</th>
          <th class="num screen-only">{{ 'pur.order.remainingQuantity' | translate }}</th></tr></thead>
          <tbody>@for (line of d.lines; track line.id) { <tr [attr.data-testid]="'pur-order-line-' + line.lineNo">
            <td>{{ line.lineNo }}</td><td [attr.data-testid]="'pur-order-line-item-' + line.lineNo">{{ item(line) }}</td><td class="num">{{ line.quantity }}</td>
            <td class="num">{{ line.unitPrice }}</td><td class="num">{{ line.taxRatePercent }}%</td><td class="num">{{ money(line.originalGross) }}</td>
            <td class="screen-only" [attr.data-testid]="'pur-order-line-award-' + line.lineNo">{{ award(d, line) }}</td>
            <td class="screen-only">{{ line.requisitionDocumentNo ? line.requisitionDocumentNo + ' #' + line.requisitionLineNo : '—' }}</td>
            <td class="num screen-only">{{ line.requisitionQuantity ?? '—' }}</td><td class="num screen-only">{{ line.requisitionOrderedQuantity ?? '—' }}</td>
            <td class="num screen-only">{{ line.requisitionRemainingQuantity ?? '—' }}</td></tr> }</tbody></table></div>
        <h3 class="screen-only">{{ 'pur.order.approvalHistory' | translate }}</h3>
        @if (d.approvalHistory.length === 0) { <p class="hint screen-only" data-testid="pur-order-no-history">{{ 'pur.order.noHistory' | translate }}</p> }
        @for (round of d.approvalHistory; track round.instanceId) { <div class="round screen-only" [attr.data-testid]="'pur-order-round-' + round.instanceId">
          <p><strong>{{ roundLabel(round.status) | translate }}</strong> · {{ 'pur.order.submittedAt' | translate }} {{ time(round.submittedAt) }}</p>
          <ol>@for (step of round.steps; track step.stepNo) { <li>{{ step.name }} — {{ 'pur.requisition.step.' + step.status.toLowerCase() | translate }}
            @if (step.actedAt) { · {{ time(step.actedAt) }} } @if (step.comment) { · “{{ step.comment }}” }</li> }</ol></div> }
      </section> }
    </section>`,
  styles: `.orders{display:grid;gap:16px;color:var(--erp-color-text)}header{display:flex;gap:8px;align-items:center;justify-content:space-between;flex-wrap:wrap}h1{margin:0;text-wrap:balance}
    .filters{display:flex;gap:8px;align-items:end;flex-wrap:wrap}.filters label{display:grid;gap:4px}
    .filters input,.filters select{min-height:32px;background:var(--erp-color-bg-container);color:var(--erp-color-text);border:1px solid var(--erp-color-border);border-radius:4px;padding:0 6px}
    .filters input[type=number]{width:120px}
    .supplier-filter{display:grid;gap:4px}.picker{display:flex;gap:4px;align-items:center}
    .picked{min-height:32px;min-width:140px;max-width:260px;display:inline-flex;align-items:center;padding:0 8px;border:1px solid var(--erp-color-border);border-radius:4px;font-size:14px;overflow:hidden;text-overflow:ellipsis;white-space:nowrap}
    .picked.none{color:var(--erp-color-text-secondary)}.field-error{color:var(--erp-color-error-text);margin:0}
    .export{display:flex;gap:8px;align-items:center;flex-wrap:wrap}.hint{color:var(--erp-color-text-secondary);margin:0}
    .num{text-align:right;font-variant-numeric:tabular-nums}
    .detail{padding:16px;border:1px solid var(--erp-color-border);border-radius:8px;display:grid;gap:12px;min-width:0}
    .detail-head{display:flex;gap:8px;align-items:center;flex-wrap:wrap}.detail-head h2{margin:0;font-size:18px}.spacer{flex:1}
    .facts{display:grid;grid-template-columns:repeat(auto-fill,minmax(180px,1fr));gap:8px 16px;margin:0}.facts dt{font-size:12px;color:var(--erp-color-text-secondary)}
    .facts dd{margin:0;overflow-wrap:anywhere;font-variant-numeric:tabular-nums}.facts .wide{grid-column:1/-1}h3{margin:0;font-size:15px}
    .scroll{overflow-x:auto}.detail table{width:100%;border-collapse:collapse}.detail th,.detail td{padding:6px;text-align:left;border-bottom:1px solid var(--erp-color-border)}
    .detail th.num,.detail td.num{text-align:right}
    .cancel{display:grid;gap:6px;max-width:640px;padding:12px;border:1px solid var(--erp-color-border);border-radius:6px}
    .cancel textarea{background:var(--erp-color-bg-container);color:var(--erp-color-text);border:1px solid var(--erp-color-border);border-radius:4px;padding:6px;resize:vertical}
    .cancel textarea[aria-invalid=true]{border-color:var(--erp-color-error-text)}
    .cancel-actions{display:flex;gap:8px;flex-wrap:wrap}.action-details{margin:6px 0 0;padding-left:24px;color:var(--erp-color-error-text);overflow-wrap:anywhere;font-variant-numeric:tabular-nums}
    button:focus-visible,textarea:focus-visible{outline:2px solid var(--erp-color-primary);outline-offset:2px}.round p{margin:0}.round ol{margin:4px 0 0;padding-left:20px}
    @media print{.orders>header,.filters,.field-error,.export,.export-result,nz-table,erp-api-error-display,.detail-head button,.cancel,.action-error,#pur-order-action-hint,.screen-only{display:none!important}
      .orders{display:block;color:#000;background:#fff}.detail{border:0;padding:0}.detail *{color:#000!important;background:#fff!important;border-color:#bbb!important}.scroll{overflow:visible}}`,
})
export class PurchaseOrderPage {
  private readonly api = inject(PurchaseOrderService);
  private readonly printer = inject(DocumentPrintService);
  private readonly company = inject(CompanyContextService);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly dialogs = inject(ErpDialogService);
  private readonly permissions = inject(PermissionService);
  private readonly cdr = inject(ChangeDetectorRef);
  /** Supplier chosen in the filter dialog (code · name); a supplier set by a link shows a listed row's label, else `#id`. */
  private filterSupplier: PurchaseOrderSupplierOption | null = null;
  private filterSource: PurchaseOrderRequisitionLineOption | null = null;
  readonly reasonMax = PURCHASE_ORDER_REASON_MAX;
  readonly statuses = PURCHASE_ORDER_STATUSES;
  readonly sorts = PURCHASE_ORDER_SORTS;
  readonly rows = signal<PurchaseOrderSummary[]>([]);
  readonly detail = signal<PurchaseOrderDetail | null>(null);
  readonly total = signal(0); readonly page = signal(1); readonly pageSize = signal(20);
  readonly loading = signal(false); readonly listFailed = signal(false); readonly filtered = signal(false);
  readonly error = signal<string | null>(null); readonly traceId = signal<string | null>(null);
  readonly filterIssue = signal<PurchaseOrderFilterIssue | null>(null);
  readonly printing = signal(false);
  /** One lifecycle action at a time; its refusal is shown on the detail with per-line reasons. */
  readonly busy = signal(false);
  readonly actionFailure = signal<PurchaseOrderActionFailure | null>(null);
  readonly cancelOpen = signal(false);
  readonly cancelReason = signal('');
  readonly cancelAttempted = signal(false);
  /** Reason problems appear after the first confirm attempt, then follow the typing live. */
  readonly reasonIssue = computed<PurchaseOrderReasonIssue | null>(() =>
    this.cancelAttempted() ? purchaseOrderCancelReasonIssue(this.cancelReason()) : null);
  readonly exporting = signal(false);
  readonly exportNotice = signal<{ type: 'success' | 'warning'; key: string; count: number } | null>(null);
  readonly exportFailure = signal<PurchaseOrderExportFailure | null>(null);
  /** Why export is unavailable right now (shown as the button hint); null = ready. */
  readonly exportBlockedKey = computed(() => this.exporting() ? 'pur.order.exportBusy' : this.loading() ? 'pur.order.exportWaitLoad' :
    this.listFailed() ? 'pur.order.exportNeedsList' : this.total() === 0 ? (this.filtered() ? 'pur.order.exportNoRows' : 'pur.order.exportNoOrders') : null);
  filter: PurchaseOrderFilter = { ...EMPTY_FILTER };
  sort: string = PURCHASE_ORDER_SORTS[0];
  private applied: PurchaseOrderFilter & { sort: string } = { ...EMPTY_FILTER, sort: PURCHASE_ORDER_SORTS[0] };
  private generation = 0; private detailGeneration = 0; private exportEpoch = 0;
  private exportRequest?: Subscription;
  private firstLoad = true;
  /** Order to open once the first list arrives (`?id=` after saving on 介面 3.2); used once, never written back to the URL. */
  private openId: number | null = null;

  constructor() {
    const params = this.route.snapshot.queryParamMap;
    const id = (key: string) => { const n = Number(params.get(key)); return Number.isSafeInteger(n) && n > 0 ? n : null; };
    const status = params.get('status') ?? '';
    const sort = params.get('sort') ?? '';
    this.filter = { keyword: params.get('keyword') ?? '', from: params.get('from') ?? '', to: params.get('to') ?? '',
      status: (PURCHASE_ORDER_STATUSES as readonly string[]).includes(status) ? status : '',
      supplierId: id('supplierId'), requisitionLineId: id('requisitionLineId') };
    if ((PURCHASE_ORDER_SORTS as readonly string[]).includes(sort)) this.sort = sort;
    const page = id('page'); if (page) this.page.set(page);
    this.openId = id('id');
    effect(() => { this.company.current(); untracked(() => { this.search(!this.firstLoad); this.firstLoad = false; }); });
    inject(DestroyRef).onDestroy(() => { this.generation++; this.detailGeneration++; this.stopExport(); });
  }

  tag(status: PurchaseOrderStatus): DocumentStatus { return TAG_STATUS[status] ?? 'Draft'; }
  statusLabel(status: string): string { return `pur.order.state.${status.charAt(0).toLowerCase()}${status.slice(1)}`; }
  /** SYS round statuses use the same words as the order status tag (Pending reads as pending approval). */
  roundLabel(status: string): string { return this.statusLabel(status === 'Pending' ? 'PendingApproval' : status); }
  sortLabel(sort: string): string { return 'pur.order.sortBy.' + (sort.startsWith('-') ? sort.slice(1) + 'Desc' : sort + 'Asc'); }
  /** Amounts like the Sales lists: grouping and at least two decimals, saved digits kept. */
  money(value: string | null): string { return purchaseOrderMoney(value); }
  /** "code · name" from the saved MD reference; `#id` when the supplier was deleted. */
  supplier(x: PurchaseOrderSummary | PurchaseOrderDetail): string { return savedReferenceLabel(x.supplierCode, x.supplierName, x.supplierId); }
  /** Short requisition line named as "requisition no. #line no." from the order's own lines; `#id` only when no line names it. */
  shortageSource(d: PurchaseOrderDetail, s: PurchaseOrderShortage): string {
    const line = d.lines.find(l => l.requisitionLineId === s.requisitionLineId && l.requisitionDocumentNo && l.requisitionLineNo);
    return line ? `${line.requisitionDocumentNo} #${line.requisitionLineNo}` : `#${s.requisitionLineId}`;
  }
  /**
   * The supplier chooser reads the approved active suppliers of 介面 3.2 / 3.3 (PUR.ORDER.CREATE or EDIT, ADR-216). Users with
   * only VIEW keep the numeric supplier ID filter, so no one loses the filter.
   */
  canChooseSupplier(): boolean { return this.permissions.hasAny(['PUR.ORDER.CREATE', 'PUR.ORDER.EDIT']); }
  /** The chosen supplier's code · name, else a listed row's label for that supplier, else its ID; null = no supplier filter. */
  supplierFilterText(): string | null {
    const id = this.filter.supplierId;
    if (id === null) return null;
    if (this.filterSupplier?.id === id) return `${this.filterSupplier.code} · ${this.filterSupplier.name}`;
    const row = this.rows().find(r => r.supplierId === id && r.supplierCode);
    return row ? this.supplier(row) : `#${id}`;
  }
  /** Picks the supplier filter in a select dialog; like the other filters it applies with the next search. */
  chooseSupplier(): void {
    if (!this.canChooseSupplier()) return;
    this.dialogs.select<PurchaseOrderSupplierOption>({ titleKey: 'pur.order.supplierFilter.title',
      columns: [{ key: 'code', labelKey: 'pur.order.supplierFilter.code', value: row => row.code },
        { key: 'name', labelKey: 'pur.order.supplierFilter.name', value: row => row.name }],
      load: query => this.api.supplierOptions(query), rowKey: row => row.id,
      selected: this.filter.supplierId === null ? [] : [{ id: this.filter.supplierId } as PurchaseOrderSupplierOption],
      searchPlaceholderKey: 'pur.order.supplierFilter.search', errorCodes: PURCHASE_ORDER_ERROR_CODES }).subscribe(rows => {
      const chosen = rows?.[0];
      if (!chosen) return;
      this.filter.supplierId = chosen.id; this.filterSupplier = chosen; this.cdr.markForCheck();
    });
  }
  clearSupplier(): void { this.filter.supplierId = null; this.filterSupplier = null; }
  /** Saved item "code · name"; `#id` when the item was deleted. */
  item(line: PurchaseOrderLine): string { return savedReferenceLabel(line.itemCode, line.itemName, line.itemId); }
  /** The award as "RFQ no. #RFQ line" (the RFQ the order was converted from); `#id` only if the server sent no line number. */
  award(d: PurchaseOrderDetail, line: PurchaseOrderLine): string {
    if (line.awardId === null) return '—';
    if (line.awardRfqLineNo == null) return `#${line.awardId}`;
    return `${d.rfqDocumentNo ?? (d.rfqId === null ? '' : `#${d.rfqId}`)} #${line.awardRfqLineNo}`.trim();
  }
  /** "PR-0004 #2 · M-77 · Bolt": requisition no., line and item (`#id` when the item was deleted). */
  sourceLabel(x: PurchaseOrderRequisitionLineOption): string {
    return `${x.documentNo ?? `#${x.requisitionId}`} #${x.lineNo} · ${savedReferenceLabel(x.itemCode, x.itemName, x.itemId)}`;
  }
  /** The picked requisition line's label, else its ID (e.g. set by a link); null = no requisition line filter. */
  sourceFilterText(): string | null {
    const id = this.filter.requisitionLineId;
    if (id === null) return null;
    return this.filterSource?.id === id ? this.sourceLabel(this.filterSource) : `#${id}`;
  }
  /**
   * Picks the requisition line filter among the lines used by orders this user may view (PUR.ORDER.VIEW is enough, so every
   * viewer gets the picker and nobody has to type a line ID); applies with the next search like the other filters.
   */
  chooseSource(): void {
    this.dialogs.select<PurchaseOrderRequisitionLineOption>({ titleKey: 'pur.order.sourceFilter.title',
      columns: [{ key: 'documentNo', labelKey: 'pur.order.sourceFilter.documentNo', value: row => row.documentNo ?? `#${row.requisitionId}` },
        { key: 'lineNo', labelKey: 'pur.order.sourceFilter.lineNo', value: row => String(row.lineNo) },
        { key: 'item', labelKey: 'pur.order.item', value: row => savedReferenceLabel(row.itemCode, row.itemName, row.itemId) }],
      load: query => this.api.requisitionLineOptions(query), rowKey: row => row.id,
      selected: this.filter.requisitionLineId === null ? [] : [{ id: this.filter.requisitionLineId } as PurchaseOrderRequisitionLineOption],
      searchPlaceholderKey: 'pur.order.sourceFilter.search', errorCodes: PURCHASE_ORDER_ERROR_CODES }).subscribe(rows => {
      const chosen = rows?.[0];
      if (!chosen) return;
      this.filter.requisitionLineId = chosen.id; this.filterSource = chosen; this.cdr.markForCheck();
    });
  }
  clearSource(): void { this.filter.requisitionLineId = null; this.filterSource = null; }
  time(value: string | null): string { return displayTime(value); }
  /** Why the lifecycle buttons are disabled or absent for this order; null when the shown actions are available. */
  actionHint(d: PurchaseOrderDetail): string | null {
    if (this.busy()) return 'pur.order.actionBusy';
    if (d.status === 'PendingApproval') return 'pur.order.actionHint.pending';
    if (d.status === 'Cancelled') return 'pur.order.actionHint.cancelled';
    if (d.status === 'Rejected') return 'pur.order.actionHint.rejected';
    if (d.status === 'Draft' && d.lines.length === 0) return 'pur.order.actionHint.empty';
    return null;
  }
  submitBlocked(d: PurchaseOrderDetail): boolean { return this.busy() || d.status !== 'Draft' || d.lines.length === 0; }

  /** SUBMIT after confirmation; the toast follows the saved status (zero-step flows approve at once). */
  submit(d: PurchaseOrderDetail): void {
    if (this.submitBlocked(d)) return;
    this.confirmed({ titleKey: 'pur.order.confirmSubmit', contentKey: 'pur.order.submitExplanation', okKey: 'pur.order.submit' }, d, () =>
      this.act(d, this.api.submit(d.id, d.version), saved => {
        this.dialogs.success(saved?.status === 'Approved' ? 'pur.order.submittedApproved' : 'pur.order.submittedPending', { number: d.documentNo });
        this.read(d.id, false, true);
      }));
  }
  /** DELETE (danger confirm): the order leaves the list; its number is never reused. */
  remove(d: PurchaseOrderDetail): void {
    if (this.busy() || (d.status !== 'Draft' && d.status !== 'Rejected')) return;
    this.confirmed({ titleKey: 'pur.order.confirmDelete', contentKey: 'pur.order.deleteExplanation', okKey: 'pur.order.delete', danger: true }, d,
      () => this.act(d, this.api.remove(d.id, d.version), () => {
        this.dialogs.success('pur.order.deleted', { number: d.documentNo });
        this.closeDetail(); this.load();
      }));
  }
  openCancel(): void { this.cancelReason.set(''); this.cancelAttempted.set(false); this.cancelOpen.set(true); }
  closeCancel(): void { this.cancelOpen.set(false); this.cancelReason.set(''); this.cancelAttempted.set(false); }
  /** CANCEL needs a 1–500 character reason, then a danger confirm that explains the requisition quantity release. */
  confirmCancel(d: PurchaseOrderDetail): void {
    if (this.busy() || d.status !== 'Approved') return;
    this.cancelAttempted.set(true);
    if (purchaseOrderCancelReasonIssue(this.cancelReason())) return;
    const reason = this.cancelReason();
    this.confirmed({ titleKey: 'pur.order.confirmCancel', contentKey: 'pur.order.cancelExplanation', okKey: 'pur.order.cancelConfirm', danger: true },
      d, () => this.act(d, this.api.cancel(d.id, d.version, reason), () => {
        this.dialogs.success('pur.order.cancelled', { number: d.documentNo });
        this.closeCancel(); this.read(d.id, false, true);
      }));
  }

  /** Applies the typed filters; invalid input is explained per field and nothing is requested. */
  search(resetPage = true): void {
    const issue = purchaseOrderFilterIssue(this.filter);
    this.filterIssue.set(issue);
    if (issue) return;
    this.clearExport();
    this.applied = { keyword: this.filter.keyword.trim(), from: this.filter.from, to: this.filter.to, status: this.filter.status,
      supplierId: this.filter.supplierId, requisitionLineId: this.filter.requisitionLineId, sort: this.sort };
    const a = this.applied;
    this.filtered.set(!!(a.keyword || a.from || a.to || a.status || a.supplierId || a.requisitionLineId));
    if (resetPage) this.page.set(1);
    this.updateUrl(); this.load();
  }
  reset(): void { this.filter = { ...EMPTY_FILTER }; this.filterSupplier = null; this.filterSource = null; this.sort = PURCHASE_ORDER_SORTS[0]; this.search(); }
  onQuery(query: NzTableQueryParams): void {
    if (query.pageIndex === this.page() && query.pageSize === this.pageSize()) return;
    this.page.set(query.pageIndex); this.pageSize.set(query.pageSize); this.updateUrl(); this.load();
  }
  private updateUrl(): void {
    const a = this.applied;
    void this.router.navigate([], { relativeTo: this.route, replaceUrl: true, queryParams: {
      keyword: a.keyword || null, from: a.from || null, to: a.to || null, status: a.status || null, supplierId: a.supplierId,
      requisitionLineId: a.requisitionLineId, sort: a.sort === PURCHASE_ORDER_SORTS[0] ? null : a.sort,
      page: this.page() > 1 ? this.page() : null } });
  }
  load(keepError = false): void {
    const current = ++this.generation; ++this.detailGeneration;
    this.detail.set(null); this.printing.set(false); this.resetActions(); this.loading.set(true); this.listFailed.set(false);
    if (!keepError) this.clearError();
    this.api.list({ ...this.applied, page: this.page(), pageSize: this.pageSize() }).subscribe({
      next: result => { if (current !== this.generation) return;
        this.rows.set(result.items); this.total.set(result.totalCount); this.loading.set(false);
        const open = this.openId; this.openId = null;
        if (open) this.read(open, false); },
      error: failure => { if (current !== this.generation) return;
        this.openId = null; this.rows.set([]); this.total.set(0); this.listFailed.set(true); this.showError(failure); this.loading.set(false); },
    });
  }
  view(row: PurchaseOrderSummary): void { this.resetActions(); this.read(row.id, false); }
  closeDetail(): void { ++this.detailGeneration; this.detail.set(null); this.printing.set(false); this.resetActions(); }
  /** Print always re-reads the saved order first; a failed read shows the reason and never opens the print dialog. */
  print(d: PurchaseOrderDetail): void { if (!this.printing()) this.read(d.id, true); }

  exportCsv(): void {
    if (this.exportBlockedKey()) return;
    const epoch = ++this.exportEpoch;
    this.exporting.set(true); this.exportNotice.set(null); this.exportFailure.set(null);
    this.exportRequest = this.api.export(this.applied).subscribe({
      next: response => void checkCsvExport(response).then(outcome => {
        if (epoch !== this.exportEpoch) return;
        this.exporting.set(false);
        if (outcome.kind === 'invalid') { this.exportFailure.set({ key: 'pur.order.exportIncomplete', traceId: null, details: [] }); return; }
        if (outcome.kind === 'empty') { this.exportNotice.set({ type: 'warning', key: 'pur.order.exportEmpty', count: 0 }); return; }
        saveBlob(outcome.blob, PURCHASE_ORDER_EXPORT_FILE);
        this.exportNotice.set({ type: 'success', key: 'pur.order.exported', count: outcome.count });
      }),
      error: failure => { if (epoch !== this.exportEpoch) return;
        this.exporting.set(false); this.exportFailure.set(purchaseOrderExportFailure(failure)); },
    });
  }

  /** Opens the confirm dialog; the action runs only if confirmed while the same order is still shown and idle. */
  private confirmed(options: { titleKey: string; contentKey: string; okKey: string; danger?: boolean }, d: PurchaseOrderDetail,
    run: () => void): void {
    this.dialogs.confirm({ ...options, params: { number: d.documentNo } }).subscribe(ok => {
      if (ok && !this.busy() && this.detail()?.id === d.id) run();
    });
  }
  /**
   * Runs one SUBMIT / DELETE / CANCEL. Success: update the row's status and version, then `done`. Refusal: show the reason on the
   * detail; when the saved order changed (409, status) re-read it, when it is gone (404) close it and reload the list.
   */
  private act(d: PurchaseOrderDetail, request: Observable<PurchaseOrderActionResult | void>,
    done: (saved: PurchaseOrderActionResult | undefined) => void): void {
    const current = this.detailGeneration;
    const live = () => current === this.detailGeneration && this.detail()?.id === d.id;
    this.busy.set(true); this.actionFailure.set(null); this.clearError();
    request.subscribe({
      next: saved => {
        if (!live()) return;
        this.busy.set(false);
        if (saved) this.rows.update(rows => rows.map(r => r.id === saved.id ? { ...r, status: saved.status, version: saved.version } : r));
        done(saved ?? undefined);
      },
      error: (e: unknown) => {
        if (!live()) return;
        this.busy.set(false);
        const failure = purchaseOrderActionFailure(e);
        if (failure.reload === 'list') { this.closeDetail(); this.showError(e); this.load(true); return; }
        this.actionFailure.set(failure);
        if (failure.reload === 'detail') this.read(d.id, false, true);
      },
    });
  }
  private resetActions(): void { this.busy.set(false); this.actionFailure.set(null); this.closeCancel(); }

  private read(id: number, thenPrint: boolean, keep = false): void {
    const current = ++this.detailGeneration;
    this.clearError(); this.printing.set(thenPrint);
    if (!thenPrint && !keep) this.detail.set(null);
    this.api.get(id).subscribe({
      next: saved => { if (current !== this.detailGeneration) return;
        this.detail.set(saved);
        // Keep the list row in step with the saved order (e.g. after a 409 / 422 re-read), so list and detail never disagree.
        this.rows.update(rows => rows.map(r => r.id === saved.id && (r.status !== saved.status || r.version !== saved.version)
          ? { ...r, status: saved.status, version: saved.version } : r));
        if (!thenPrint) return;
        this.printer.print({ document: 'purchaseOrder', isCurrent: () => current === this.detailGeneration,
          done: () => { if (current === this.detailGeneration) this.printing.set(false); } });
      },
      error: failure => { if (current !== this.detailGeneration) return;
        this.printing.set(false); this.showError(failure);
        if (failure instanceof HttpErrorResponse && failure.status === 404) this.load(true); },
    });
  }
  private stopExport(): void { this.exportEpoch++; this.exportRequest?.unsubscribe(); this.exporting.set(false); }
  private clearExport(): void { this.stopExport(); this.exportNotice.set(null); this.exportFailure.set(null); }
  private clearError(): void { this.error.set(null); this.traceId.set(null); }
  private showError(failure: unknown): void { this.error.set(this.api.errorKey(failure)); this.traceId.set(apiErrorTraceId(failure)); }
}
