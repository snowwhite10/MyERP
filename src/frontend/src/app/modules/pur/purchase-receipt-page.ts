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
import { formatDecimalText } from '../../shared/decimal-text';
import { savedReferenceLabel } from '../../shared/reference-label';
import { ErpDialogService } from '../../shared/dialogs/dialog.service';
import { checkCsvExport, saveBlob } from '../../shared/export/csv-export';
import { DocumentStatus, StatusTag } from '../../shared/status-tag/status-tag';
import {
  PURCHASE_RECEIPT_EXPORT_FILE, PURCHASE_RECEIPT_SORTS, PURCHASE_RECEIPT_STATUSES, PurchaseReceiptActionFailure, PurchaseReceiptActionResult,
  PurchaseReceiptDetail, purchaseReceiptActionFailure,
  PurchaseReceiptExportFailure, PurchaseReceiptFilter, PurchaseReceiptFilterIssue, PurchaseReceiptService, PurchaseReceiptStatus,
  PurchaseReceiptLine, PurchaseReceiptSummary, PurchaseReceiptTracking, purchaseReceiptExportFailure, purchaseReceiptFilterIssue,
} from './purchase-receipt.service';
import { choosePurchaseOrderFilter, PURCHASE_ORDER_FILTER_PERMISSION } from './purchase-order-filter';
import { PurchaseOrderService } from './purchase-order.service';

/** Shared tag tone: pending approval uses the pending tone; Posted (stock received) uses the posted tone. */
const TAG_STATUS: Record<PurchaseReceiptStatus, DocumentStatus> = {
  Draft: 'Draft', PendingApproval: 'Submitted', Rejected: 'Rejected', Posted: 'Posted',
};
const EMPTY_FILTER: PurchaseReceiptFilter = { keyword: '', from: '', to: '', status: '', purchaseOrderId: null };

/**
 * 介面 3.4 Purchase Inbound View Interface (WU-PUR-007e1): read-only list with server paging, saved detail with lines, warehouse,
 * saved base unit cost and lot / serial capture, server CSV of the applied filters and sort, and print that re-reads the saved
 * detail first. Each status explains whether stock has changed. WU-PUR-007e2 adds SUBMIT and DELETE for Draft receipts — each shown
 * only with its permission, confirmed first, explained when disabled or absent, and followed by a re-read of the saved receipt.
 * WU-PUR-007e3b links the create form (CREATE) and, for Draft / Rejected receipts, the revision form (EDIT).
 */
@Component({
  selector: 'erp-purchase-receipt-page',
  imports: [FormsModule, RouterLink, TranslatePipe, ApiErrorDisplay, HasPermissionDirective, StatusTag, NzAlertModule, NzButtonModule, NzTableModule],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <section class="receipts"><header><h1>{{ 'pur.receipt.title' | translate }}</h1>
      <a nz-button nzType="primary" routerLink="/pur/purchase-receipts/new" *erpHasPermission="'PUR.RECEIPT.CREATE'" data-testid="pur-receipt-new">{{ 'pur.receipt.new' | translate }}</a></header>
      <form class="filters" (ngSubmit)="search()" data-testid="pur-receipt-filters">
        <label>{{ 'pur.receipt.keyword' | translate }} <input type="search" name="grKeyword" autocomplete="off" [(ngModel)]="filter.keyword"
          data-testid="pur-receipt-keyword" /></label>
        <label>{{ 'pur.receipt.from' | translate }} <input type="date" name="grFrom" autocomplete="off" [(ngModel)]="filter.from"
          data-testid="pur-receipt-from" /></label>
        <label>{{ 'pur.receipt.to' | translate }} <input type="date" name="grTo" autocomplete="off" [(ngModel)]="filter.to"
          data-testid="pur-receipt-to" /></label>
        <label>{{ 'pur.receipt.status' | translate }} <select name="grStatus" autocomplete="off" [(ngModel)]="filter.status" data-testid="pur-receipt-status">
          <option value="">{{ 'pur.receipt.allStatuses' | translate }}</option>
          @for (s of statuses; track s) { <option [value]="s">{{ statusLabel(s) | translate }}</option> }</select></label>
        <div class="order-filter" role="group" aria-labelledby="pur-receipt-order-label"><span id="pur-receipt-order-label">{{ 'pur.receipt.purchaseOrderId' | translate }}</span>
          <span class="picker"><span class="picked" [class.none]="filter.purchaseOrderId === null" [attr.title]="orderFilterText()" data-testid="pur-receipt-order">{{ orderFilterText() ?? ('pur.receipt.orderFilter.all' | translate) }}</span>
            @if (canChooseOrder()) { <button nz-button type="button" (click)="chooseOrder()" data-testid="pur-receipt-order-choose">{{ 'pur.receipt.orderFilter.choose' | translate }}</button> }
            @if (filter.purchaseOrderId !== null) { <button nz-button type="button" (click)="clearOrder()" data-testid="pur-receipt-order-clear">{{ 'pur.receipt.orderFilter.clear' | translate }}</button> }</span></div>
        <label>{{ 'pur.receipt.sort' | translate }} <select name="grSort" autocomplete="off" [(ngModel)]="sort" data-testid="pur-receipt-sort">
          @for (s of sorts; track s) { <option [value]="s">{{ sortLabel(s) | translate }}</option> }</select></label>
        <button nz-button nzType="primary" type="submit" data-testid="pur-receipt-search">{{ 'pur.receipt.search' | translate }}</button>
        <button nz-button type="button" (click)="reset()" data-testid="pur-receipt-reset">{{ 'pur.receipt.reset' | translate }}</button>
      </form>
      @if (!canChooseOrder()) { <p class="hint" data-testid="pur-receipt-order-hint">{{ 'pur.receipt.orderFilter.denied' | translate }}</p> }
      @if (filterIssue(); as issue) { <p class="field-error" role="alert" data-testid="pur-receipt-filter-error">{{ 'pur.receipt.filterIssue.' + issue | translate }}</p> }
      @if (error()) { <erp-api-error-display data-testid="pur-receipt-error" [messageKey]="error()!" [traceId]="traceId()" /> }
      <div class="export" *erpHasPermission="'PUR.RECEIPT.EXPORT'">
        <button nz-button type="button" [disabled]="!!exportBlockedKey()" [nzLoading]="exporting()" (click)="exportCsv()"
          aria-describedby="pur-receipt-export-hint" data-testid="pur-receipt-export">{{ (exporting() ? 'pur.receipt.exporting' : 'pur.receipt.export') | translate }}</button>
        <span id="pur-receipt-export-hint" class="hint" data-testid="pur-receipt-export-hint">{{ (exportBlockedKey() ?? 'pur.receipt.exportScope') | translate }}</span>
      </div>
      <div class="export-result" aria-live="polite" *erpHasPermission="'PUR.RECEIPT.EXPORT'">
        @if (exportNotice(); as notice) { <nz-alert [nzType]="notice.type" nzShowIcon
          [nzMessage]="notice.key | translate: { count: notice.count.toLocaleString() }" data-testid="pur-receipt-export-notice" /> }
        @if (exportFailure(); as failure) { <erp-api-error-display [messageKey]="failure.key" [traceId]="failure.traceId"
          [details]="failure.details" data-testid="pur-receipt-export-error" /> }
      </div>
      <nz-table #table [nzData]="rows()" [nzLoading]="loading()" [nzFrontPagination]="false" [nzTotal]="total()"
        [nzPageIndex]="page()" [nzPageSize]="pageSize()" [nzShowSizeChanger]="true" (nzQueryParams)="onQuery($event)"
        [nzNoResult]="(listFailed() ? 'pur.receipt.loadFailed' : filtered() ? 'pur.receipt.searchEmpty' : 'pur.receipt.empty') | translate"
        data-testid="pur-receipt-table">
        <thead><tr><th>{{ 'pur.receipt.number' | translate }}</th><th>{{ 'pur.receipt.businessDate' | translate }}</th>
          <th>{{ 'pur.receipt.purchaseOrder' | translate }}</th><th>{{ 'pur.receipt.supplierId' | translate }}</th>
          <th>{{ 'pur.receipt.status' | translate }}</th><th>{{ 'pur.receipt.currency' | translate }}</th>
          <th class="num">{{ 'pur.receipt.lineCount' | translate }}</th><th class="num">{{ 'pur.receipt.totalQuantity' | translate }}</th></tr></thead>
        <tbody>@for (row of table.data; track row.id) { <tr [attr.data-testid]="'pur-receipt-row-' + row.id">
          <td><button nz-button nzType="link" type="button" (click)="view(row)">{{ row.documentNo }}</button></td>
          <td>{{ row.businessDate }}</td><td>{{ row.purchaseOrderDocumentNo ?? ('pur.receipt.orderId' | translate: { id: row.purchaseOrderId }) }}</td>
          <td>{{ supplier(row) }}</td>
          <td><erp-status-tag [status]="tag(row.status)" [labelKey]="statusLabel(row.status)" /></td>
          <td>{{ row.currency }}</td><td class="num">{{ row.lineCount }}</td><td class="num">{{ qty(row.totalQuantity) }}</td></tr> }</tbody>
      </nz-table>
      @if (detail(); as d) { <section class="detail" data-testid="pur-receipt-detail" aria-labelledby="pur-receipt-detail-title">
        <div class="detail-head"><h2 id="pur-receipt-detail-title">{{ d.documentNo }}</h2>
          <erp-status-tag [status]="tag(d.status)" [labelKey]="statusLabel(d.status)" testId="pur-receipt-detail-status" />
          <span class="spacer"></span>
          @if (d.status === 'Draft' || d.status === 'Rejected') {
            <a *erpHasPermission="'PUR.RECEIPT.EDIT'" nz-button [routerLink]="['/pur/purchase-receipts', d.id, 'edit']"
              data-testid="pur-receipt-edit">{{ 'pur.receipt.edit' | translate }}</a>
            <button *erpHasPermission="'PUR.RECEIPT.SUBMIT'" nz-button nzType="primary" type="button" [disabled]="submitBlocked(d)"
              [attr.aria-describedby]="actionHint(d) ? 'pur-receipt-action-hint' : null" [attr.aria-busy]="busy()" (click)="submit(d)"
              data-testid="pur-receipt-submit">{{ 'pur.receipt.submit' | translate }}</button> }
          @if (d.status === 'Draft') {
            <button *erpHasPermission="'PUR.RECEIPT.DELETE'" nz-button nzDanger type="button" [disabled]="busy()"
              [attr.aria-describedby]="actionHint(d) ? 'pur-receipt-action-hint' : null" (click)="remove(d)"
              data-testid="pur-receipt-delete">{{ 'pur.receipt.delete' | translate }}</button> }
          <button nz-button type="button" [disabled]="printing()" [nzLoading]="printing()" (click)="print(d)" data-testid="pur-receipt-print">{{ (printing() ? 'pur.receipt.printing' : 'pur.receipt.print') | translate }}</button>
          <button nz-button type="button" (click)="closeDetail()" data-testid="pur-receipt-close">{{ 'pur.receipt.close' | translate }}</button></div>
        @if (actionHint(d); as hint) { <p id="pur-receipt-action-hint" class="hint" data-testid="pur-receipt-action-hint">{{ hint | translate }}</p> }
        @if (actionFailure(); as failure) { <div class="action-error" aria-live="polite">
          <erp-api-error-display data-testid="pur-receipt-action-error" [messageKey]="failure.key" [traceId]="failure.traceId" [details]="failure.fields" />
          @if (failure.lineNo) { <p class="action-line" data-testid="pur-receipt-action-line">{{ 'pur.receipt.actionLine' | translate: { line: failure.lineNo } }}</p> }
        </div> }
        <p class="hint" data-testid="pur-receipt-stock-hint">{{ stockHint(d) | translate }}</p>
        <dl class="facts">
          <div><dt>{{ 'pur.receipt.businessDate' | translate }}</dt><dd>{{ d.businessDate }}</dd></div>
          <div><dt>{{ 'pur.receipt.purchaseOrder' | translate }}</dt><dd data-testid="pur-receipt-detail-order">{{ orderLabel(d) }}</dd></div>
          <div><dt>{{ 'pur.receipt.supplierId' | translate }}</dt><dd data-testid="pur-receipt-detail-supplier">{{ supplier(d) }}</dd></div>
          <div><dt>{{ 'pur.receipt.currency' | translate }}</dt><dd>{{ d.currency }}</dd></div>
          <div><dt>{{ 'pur.receipt.lineCount' | translate }}</dt><dd>{{ d.lines.length }}</dd></div>
          <div><dt>{{ 'pur.receipt.version' | translate }}</dt><dd>{{ d.version }}</dd></div>
        </dl>
        <h3>{{ 'pur.receipt.lines' | translate }}</h3>
        @if (d.lines.length === 0) { <p class="hint" data-testid="pur-receipt-no-lines">{{ 'pur.receipt.noLines' | translate }}</p> }
        @else { <div class="scroll"><table data-testid="pur-receipt-lines"><thead><tr><th>#</th><th>{{ 'pur.receipt.orderLine' | translate }}</th>
          <th>{{ 'pur.receipt.item' | translate }}</th><th>{{ 'pur.receipt.warehouse' | translate }}</th>
          <th class="num">{{ 'pur.receipt.quantity' | translate }}</th><th class="num">{{ 'pur.receipt.unitCost' | translate }}</th>
          <th>{{ 'pur.receipt.tracking' | translate }}</th></tr></thead>
          <tbody>@for (line of d.lines; track line.id) { <tr [attr.data-testid]="'pur-receipt-line-' + line.lineNumber">
            <td>{{ line.lineNumber }}</td>
            <td>{{ line.purchaseOrderLineNumber != null ? orderLabel(d) + ' #' + line.purchaseOrderLineNumber : ('pur.receipt.orderLineId' | translate: { id: line.purchaseOrderLineId }) }}</td>
            <td>{{ item(line) }}</td><td>{{ warehouse(line) ?? ('pur.receipt.notProvided' | translate) }}</td>
            <td class="num">{{ qty(line.quantity) }}</td><td class="num">{{ line.unitCost === null ? ('pur.receipt.notProvided' | translate) : qty(line.unitCost) }}</td>
            <td>@if (line.tracking.length === 0) { — } @else { <ul class="tracking">@for (t of line.tracking; track t.seqNo) {
              <li>{{ trackingLabel(t) | translate: trackingParams(t) }}</li> }</ul> }</td></tr> }</tbody></table></div>
          <p class="hint">{{ 'pur.receipt.costNote' | translate }}</p> }
      </section> }
    </section>`,
  styles: `.receipts{display:grid;gap:16px;color:var(--erp-color-text)}header{display:flex;gap:8px;align-items:center;justify-content:space-between;flex-wrap:wrap}h1{margin:0;text-wrap:balance}
    .filters{display:flex;gap:8px;align-items:end;flex-wrap:wrap}.filters label{display:grid;gap:4px}
    .filters input,.filters select{min-height:32px;background:var(--erp-color-bg-container);color:var(--erp-color-text);border:1px solid var(--erp-color-border);border-radius:4px;padding:0 6px}
    .order-filter{display:grid;gap:4px}.picker{display:flex;gap:4px;align-items:center}
    .picked{min-height:32px;min-width:140px;max-width:240px;display:inline-flex;align-items:center;padding:0 8px;border:1px solid var(--erp-color-border);border-radius:4px;font-size:14px;overflow:hidden;text-overflow:ellipsis;white-space:nowrap}
    .picked.none{color:var(--erp-color-text-secondary)}.field-error{color:var(--erp-color-error-text);margin:0}
    .export{display:flex;gap:8px;align-items:center;flex-wrap:wrap}.hint{color:var(--erp-color-text-secondary);margin:0}
    .num{text-align:right;font-variant-numeric:tabular-nums}
    .detail{padding:16px;border:1px solid var(--erp-color-border);border-radius:8px;display:grid;gap:12px;min-width:0}
    .detail-head{display:flex;gap:8px;align-items:center;flex-wrap:wrap}.detail-head h2{margin:0;font-size:18px}.spacer{flex:1}
    .facts{display:grid;grid-template-columns:repeat(auto-fill,minmax(180px,1fr));gap:8px 16px;margin:0}.facts dt{font-size:12px;color:var(--erp-color-text-secondary)}
    .facts dd{margin:0;overflow-wrap:anywhere;font-variant-numeric:tabular-nums}h3{margin:0;font-size:15px}
    .scroll{overflow-x:auto}.detail table{width:100%;border-collapse:collapse}.detail th,.detail td{padding:6px;text-align:left;border-bottom:1px solid var(--erp-color-border);vertical-align:top}
    .detail th.num,.detail td.num{text-align:right}.tracking{margin:0;padding-left:16px;overflow-wrap:anywhere}
    .action-line{margin:6px 0 0;color:var(--erp-color-error-text);font-variant-numeric:tabular-nums}
    button:focus-visible{outline:2px solid var(--erp-color-primary);outline-offset:2px}
    @media print{.receipts>header,.filters,.field-error,.export,.export-result,nz-table,erp-api-error-display,.detail-head button,.action-error,#pur-receipt-action-hint{display:none!important}
      .receipts{display:block;color:#000;background:#fff}.detail{border:0;padding:0}.detail *{color:#000!important;background:#fff!important;border-color:#bbb!important}.scroll{overflow:visible}}`,
})
export class PurchaseReceiptPage {
  private readonly api = inject(PurchaseReceiptService);
  private readonly printer = inject(DocumentPrintService);
  private readonly company = inject(CompanyContextService);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly dialogs = inject(ErpDialogService);
  private readonly orders = inject(PurchaseOrderService);
  private readonly permissions = inject(PermissionService);
  private readonly cdr = inject(ChangeDetectorRef);
  /** Number of the order chosen in the filter dialog (the filter itself keeps only the ID). */
  private orderFilterNo: string | null = null;
  readonly statuses = PURCHASE_RECEIPT_STATUSES;
  readonly sorts = PURCHASE_RECEIPT_SORTS;
  readonly rows = signal<PurchaseReceiptSummary[]>([]);
  readonly detail = signal<PurchaseReceiptDetail | null>(null);
  readonly total = signal(0); readonly page = signal(1); readonly pageSize = signal(20);
  readonly loading = signal(false); readonly listFailed = signal(false); readonly filtered = signal(false);
  readonly error = signal<string | null>(null); readonly traceId = signal<string | null>(null);
  readonly filterIssue = signal<PurchaseReceiptFilterIssue | null>(null);
  readonly printing = signal(false);
  /** One SUBMIT / DELETE at a time; its refusal is shown on the detail (with the receipt line for lot / serial reasons). */
  readonly busy = signal(false);
  readonly actionFailure = signal<PurchaseReceiptActionFailure | null>(null);
  readonly exporting = signal(false);
  readonly exportNotice = signal<{ type: 'success' | 'warning'; key: string; count: number } | null>(null);
  readonly exportFailure = signal<PurchaseReceiptExportFailure | null>(null);
  /** Why export is unavailable right now (shown as the button hint); null = ready. */
  readonly exportBlockedKey = computed(() => this.exporting() ? 'pur.receipt.exportBusy' : this.loading() ? 'pur.receipt.exportWaitLoad' :
    this.listFailed() ? 'pur.receipt.exportNeedsList' : this.total() === 0 ? (this.filtered() ? 'pur.receipt.exportNoRows' : 'pur.receipt.exportNoReceipts') : null);
  filter: PurchaseReceiptFilter = { ...EMPTY_FILTER };
  sort: string = PURCHASE_RECEIPT_SORTS[0];
  private applied: PurchaseReceiptFilter & { sort: string } = { ...EMPTY_FILTER, sort: PURCHASE_RECEIPT_SORTS[0] };
  private generation = 0; private detailGeneration = 0; private exportEpoch = 0;
  private exportRequest?: Subscription;
  private firstLoad = true;
  /** Receipt to open once the first list arrives (`?id=`, e.g. after saving on 介面 3.5); used once, never written back. */
  private openId: number | null = null;

  constructor() {
    const params = this.route.snapshot.queryParamMap;
    const id = (key: string) => { const n = Number(params.get(key)); return Number.isSafeInteger(n) && n > 0 ? n : null; };
    const status = params.get('status') ?? '';
    const sort = params.get('sort') ?? '';
    this.filter = { keyword: params.get('keyword') ?? '', from: params.get('from') ?? '', to: params.get('to') ?? '',
      status: (PURCHASE_RECEIPT_STATUSES as readonly string[]).includes(status) ? status : '', purchaseOrderId: id('purchaseOrderId') };
    if ((PURCHASE_RECEIPT_SORTS as readonly string[]).includes(sort)) this.sort = sort;
    const page = id('page'); if (page) this.page.set(page);
    this.openId = id('id');
    // Switching company re-runs the search: old rows, detail and export results never stay on screen.
    effect(() => { this.company.current(); untracked(() => { this.search(!this.firstLoad); this.firstLoad = false; }); });
    inject(DestroyRef).onDestroy(() => { this.generation++; this.detailGeneration++; this.stopExport(); });
  }

  tag(status: PurchaseReceiptStatus): DocumentStatus { return TAG_STATUS[status] ?? 'Draft'; }
  /** Stock effect of the receipt; a posted line without a saved warehouse or cost cannot claim "added at the saved unit cost". */
  stockHint(d: PurchaseReceiptDetail): string {
    const incomplete = d.status === 'Posted' && d.lines.some(line => line.warehouseId === null || line.unitCost === null);
    return 'pur.receipt.stockHint.' + (incomplete ? 'postedIncomplete' : this.stateKey(d.status));
  }
  stateKey(status: string): string { return status.charAt(0).toLowerCase() + status.slice(1); }
  statusLabel(status: string): string { return `pur.receipt.state.${this.stateKey(status)}`; }
  sortLabel(sort: string): string { return 'pur.receipt.sortBy.' + (sort.startsWith('-') ? sort.slice(1) + 'Desc' : sort + 'Asc'); }
  qty(value: string): string { return formatDecimalText(value, 'en-US'); }
  /** The saved purchase order number (007e7a GET), else the list row's; otherwise its ID. */
  orderLabel(d: PurchaseReceiptDetail): string {
    return d.purchaseOrderNo ?? this.rows().find(r => r.id === d.id)?.purchaseOrderDocumentNo ?? `#${d.purchaseOrderId}`;
  }
  supplier(r: PurchaseReceiptSummary | PurchaseReceiptDetail): string { return savedReferenceLabel(r.supplierCode, r.supplierName, r.supplierId); }
  item(line: PurchaseReceiptLine): string { return savedReferenceLabel(line.materialCode, line.materialName, line.materialId); }
  /** Null when the posted line never recorded a warehouse. */
  warehouse(line: PurchaseReceiptLine): string | null {
    return line.warehouseId === null ? null : savedReferenceLabel(line.warehouseCode, line.warehouseName, line.warehouseId);
  }
  /** Only users who may browse purchase orders get the chooser (ADR-234); others keep an order set by a link and may clear it. */
  canChooseOrder(): boolean { return this.permissions.has(PURCHASE_ORDER_FILTER_PERMISSION); }
  /** The chosen order's number, else a listed row's number for that order, else its ID; null = no order filter. */
  orderFilterText(): string | null {
    const id = this.filter.purchaseOrderId;
    if (id === null) return null;
    return this.orderFilterNo ?? this.rows().find(r => r.purchaseOrderId === id)?.purchaseOrderDocumentNo ?? `#${id}`;
  }
  /** Picks the order filter in a select dialog; like the other filters it applies with the next search. */
  chooseOrder(): void {
    choosePurchaseOrderFilter(this.dialogs, this.orders, 'pur.receipt', this.filter.purchaseOrderId).subscribe(chosen => {
      if (!chosen) return;
      this.filter.purchaseOrderId = chosen.id; this.orderFilterNo = chosen.documentNo; this.cdr.markForCheck();
    });
  }
  clearOrder(): void { this.filter.purchaseOrderId = null; this.orderFilterNo = null; }
  trackingLabel(t: PurchaseReceiptTracking): string {
    return t.serialNo ? 'pur.receipt.serial' : t.expiryDate || t.manufactureDate ? 'pur.receipt.lotDated' : 'pur.receipt.lot';
  }
  trackingParams(t: PurchaseReceiptTracking): Record<string, string> {
    return { serial: t.serialNo ?? '', lot: t.lotNo ?? '', quantity: this.qty(t.quantity),
      made: t.manufactureDate ?? '—', expiry: t.expiryDate ?? '—' };
  }

  /** Why SUBMIT / DELETE are disabled or absent for this receipt; null when the shown actions are available. */
  actionHint(d: PurchaseReceiptDetail): string | null {
    if (this.busy()) return 'pur.receipt.actionBusy';
    if (d.status === 'PendingApproval') return 'pur.receipt.actionHint.pending';
    if (d.status === 'Posted') return 'pur.receipt.actionHint.posted';
    if (d.status === 'Rejected') return 'pur.receipt.actionHint.rejected';
    if (d.lines.length === 0) return 'pur.receipt.actionHint.empty';
    return null;
  }
  submitBlocked(d: PurchaseReceiptDetail): boolean { return this.busy() || d.status !== 'Draft' || d.lines.length === 0; }
  /** SUBMIT after confirmation; the toast follows the saved status (a zero-step flow posts the stock at once). */
  submit(d: PurchaseReceiptDetail): void {
    if (this.submitBlocked(d)) return;
    this.confirmed({ titleKey: 'pur.receipt.confirmSubmit', contentKey: 'pur.receipt.submitExplanation', okKey: 'pur.receipt.submit' }, d,
      () => this.act(d, this.api.submit(d.id, d.version), saved => {
        this.dialogs.success(saved?.status === 'Posted' ? 'pur.receipt.submittedPosted' : 'pur.receipt.submittedPending', { number: d.documentNo });
        this.read(d.id, false, true);
      }));
  }
  /** DELETE (danger confirm) of a Draft: the receipt leaves the list; its number is never reused and stock is untouched. */
  remove(d: PurchaseReceiptDetail): void {
    if (this.busy() || d.status !== 'Draft') return;
    this.confirmed({ titleKey: 'pur.receipt.confirmDelete', contentKey: 'pur.receipt.deleteExplanation', okKey: 'pur.receipt.delete', danger: true },
      d, () => this.act(d, this.api.remove(d.id, d.version), () => {
        this.dialogs.success('pur.receipt.deleted', { number: d.documentNo });
        this.closeDetail(); this.load();
      }));
  }

  /** Applies the typed filters; invalid input is explained and nothing is requested. */
  search(resetPage = true): void {
    const issue = purchaseReceiptFilterIssue(this.filter);
    this.filterIssue.set(issue);
    if (issue) return;
    this.clearExport();
    this.applied = { keyword: this.filter.keyword.trim(), from: this.filter.from, to: this.filter.to, status: this.filter.status,
      purchaseOrderId: this.filter.purchaseOrderId, sort: this.sort };
    const a = this.applied;
    this.filtered.set(!!(a.keyword || a.from || a.to || a.status || a.purchaseOrderId));
    if (resetPage) this.page.set(1);
    this.updateUrl(); this.load();
  }
  reset(): void { this.filter = { ...EMPTY_FILTER }; this.orderFilterNo = null; this.sort = PURCHASE_RECEIPT_SORTS[0]; this.search(); }
  onQuery(query: NzTableQueryParams): void {
    if (query.pageIndex === this.page() && query.pageSize === this.pageSize()) return;
    this.page.set(query.pageIndex); this.pageSize.set(query.pageSize); this.updateUrl(); this.load();
  }
  private updateUrl(): void {
    const a = this.applied;
    void this.router.navigate([], { relativeTo: this.route, replaceUrl: true, queryParams: {
      keyword: a.keyword || null, from: a.from || null, to: a.to || null, status: a.status || null,
      purchaseOrderId: a.purchaseOrderId, sort: a.sort === PURCHASE_RECEIPT_SORTS[0] ? null : a.sort,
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
  view(row: PurchaseReceiptSummary): void { this.resetActions(); this.read(row.id, false); }
  closeDetail(): void { ++this.detailGeneration; this.detail.set(null); this.printing.set(false); this.resetActions(); }
  /** Print always re-reads the saved receipt first; a failed read shows the reason and never opens the print dialog. */
  print(d: PurchaseReceiptDetail): void { if (!this.printing()) this.read(d.id, true); }

  exportCsv(): void {
    if (this.exportBlockedKey()) return;
    const epoch = ++this.exportEpoch;
    this.exporting.set(true); this.exportNotice.set(null); this.exportFailure.set(null);
    this.exportRequest = this.api.export(this.applied).subscribe({
      next: response => void checkCsvExport(response).then(outcome => {
        if (epoch !== this.exportEpoch) return;
        this.exporting.set(false);
        if (outcome.kind === 'invalid') { this.exportFailure.set({ key: 'pur.receipt.exportIncomplete', traceId: null, details: [] }); return; }
        if (outcome.kind === 'empty') { this.exportNotice.set({ type: 'warning', key: 'pur.receipt.exportEmpty', count: 0 }); return; }
        saveBlob(outcome.blob, PURCHASE_RECEIPT_EXPORT_FILE);
        this.exportNotice.set({ type: 'success', key: 'pur.receipt.exported', count: outcome.count });
      }),
      error: failure => { if (epoch !== this.exportEpoch) return;
        this.exporting.set(false); this.exportFailure.set(purchaseReceiptExportFailure(failure)); },
    });
  }

  /** Opens the confirm dialog; the action runs only if confirmed while the same receipt is still shown and idle. */
  private confirmed(options: { titleKey: string; contentKey: string; okKey: string; danger?: boolean }, d: PurchaseReceiptDetail,
    run: () => void): void {
    this.dialogs.confirm({ ...options, params: { number: d.documentNo } }).subscribe(ok => {
      if (ok && !this.busy() && this.detail()?.id === d.id) run();
    });
  }
  /**
   * Runs one SUBMIT / DELETE. Success: update the row's status and version, then `done`. Refusal: show the reason on the detail;
   * when the saved receipt changed (409, status) re-read it, when it is gone (404) close it and reload the list.
   */
  private act(d: PurchaseReceiptDetail, request: Observable<PurchaseReceiptActionResult | void>,
    done: (saved: PurchaseReceiptActionResult | undefined) => void): void {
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
        const failure = purchaseReceiptActionFailure(e);
        if (failure.reload === 'list') { this.closeDetail(); this.showError(e); this.load(true); return; }
        this.actionFailure.set(failure);
        if (failure.reload === 'detail') this.read(d.id, false, true);
      },
    });
  }
  private resetActions(): void { this.busy.set(false); this.actionFailure.set(null); }

  private read(id: number, thenPrint: boolean, keep = false): void {
    const current = ++this.detailGeneration;
    this.clearError(); this.printing.set(thenPrint);
    if (!thenPrint && !keep) this.detail.set(null);
    this.api.get(id).subscribe({
      next: saved => { if (current !== this.detailGeneration) return;
        this.detail.set(saved);
        // Keep the list row in step with the saved receipt (e.g. after a 409 re-read), so list and detail never disagree.
        this.rows.update(rows => rows.map(r => r.id === saved.id && (r.status !== saved.status || r.version !== saved.version)
          ? { ...r, status: saved.status, version: saved.version } : r));
        if (!thenPrint) return;
        this.printer.print({ document: 'purchaseReceipt', isCurrent: () => current === this.detailGeneration,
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
