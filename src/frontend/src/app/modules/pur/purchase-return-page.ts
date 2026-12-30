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
  PURCHASE_RETURN_EXPORT_FILE, PURCHASE_RETURN_SORTS, PURCHASE_RETURN_STATUSES, PurchaseReturnActionFailure, PurchaseReturnActionResult,
  PurchaseReturnDetail, PurchaseReturnShortage, purchaseReturnActionFailure, PurchaseReturnExportFailure,
  PurchaseReturnFilter, PurchaseReturnFilterIssue, PurchaseReturnLine, PurchaseReturnService, PurchaseReturnStatus, PurchaseReturnSummary,
  PurchaseReturnTracking, purchaseReturnExportFailure, purchaseReturnFilterIssue,
} from './purchase-return.service';
import { choosePurchaseOrderFilter, PURCHASE_ORDER_FILTER_PERMISSION } from './purchase-order-filter';
import { PurchaseOrderService } from './purchase-order.service';

/** Shared tag tone: pending approval uses the pending tone; Posted (stock returned) uses the posted tone. */
const TAG_STATUS: Record<PurchaseReturnStatus, DocumentStatus> = {
  Draft: 'Draft', PendingApproval: 'Submitted', Rejected: 'Rejected', Posted: 'Posted',
};
const EMPTY_FILTER: PurchaseReturnFilter = { keyword: '', from: '', to: '', status: '', purchaseOrderId: null };

/**
 * 介面 3.16 Purchase Return View Interface (WU-PUR-007e4a): read-only list with server paging and the base-currency return amount
 * (marked as an estimate until Posted), saved detail with the source receipt line, warehouse, quantity, the receipt cost and the
 * original inventory cost once Posted, lot / serial numbers, server CSV of the applied filters and sort, and print that re-reads
 * the saved detail first. Each status explains whether stock has changed. SUBMIT and DELETE for Draft returns are each shown only
 * with their permission, confirmed first, explained when disabled or absent, and followed by a re-read of the saved return; a refusal
 * names the return lines and, for quantity limits, each receipt line's requested and still-returnable quantity.
 */
@Component({
  selector: 'erp-purchase-return-page',
  imports: [FormsModule, RouterLink, TranslatePipe, ApiErrorDisplay, HasPermissionDirective, StatusTag, NzAlertModule, NzButtonModule, NzTableModule],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <section class="returns"><header><h1>{{ 'pur.return.title' | translate }}</h1>
      <a nz-button nzType="primary" routerLink="/pur/purchase-returns/new" *erpHasPermission="'PUR.RETURN.CREATE'" data-testid="pur-return-new">{{ 'pur.return.new' | translate }}</a></header>
      <form class="filters" (ngSubmit)="search()" data-testid="pur-return-filters">
        <label>{{ 'pur.return.keyword' | translate }} <input type="search" name="rtKeyword" autocomplete="off" [(ngModel)]="filter.keyword"
          data-testid="pur-return-keyword" /></label>
        <label>{{ 'pur.return.from' | translate }} <input type="date" name="rtFrom" autocomplete="off" [(ngModel)]="filter.from"
          data-testid="pur-return-from" /></label>
        <label>{{ 'pur.return.to' | translate }} <input type="date" name="rtTo" autocomplete="off" [(ngModel)]="filter.to"
          data-testid="pur-return-to" /></label>
        <label>{{ 'pur.return.status' | translate }} <select name="rtStatus" autocomplete="off" [(ngModel)]="filter.status" data-testid="pur-return-status">
          <option value="">{{ 'pur.return.allStatuses' | translate }}</option>
          @for (s of statuses; track s) { <option [value]="s">{{ statusLabel(s) | translate }}</option> }</select></label>
        <div class="order-filter" role="group" aria-labelledby="pur-return-order-label"><span id="pur-return-order-label">{{ 'pur.return.purchaseOrderId' | translate }}</span>
          <span class="picker"><span class="picked" [class.none]="filter.purchaseOrderId === null" [attr.title]="orderFilterText()" data-testid="pur-return-order">{{ orderFilterText() ?? ('pur.return.orderFilter.all' | translate) }}</span>
            @if (canChooseOrder()) { <button nz-button type="button" (click)="chooseOrder()" data-testid="pur-return-order-choose">{{ 'pur.return.orderFilter.choose' | translate }}</button> }
            @if (filter.purchaseOrderId !== null) { <button nz-button type="button" (click)="clearOrder()" data-testid="pur-return-order-clear">{{ 'pur.return.orderFilter.clear' | translate }}</button> }</span></div>
        <label>{{ 'pur.return.sort' | translate }} <select name="rtSort" autocomplete="off" [(ngModel)]="sort" data-testid="pur-return-sort">
          @for (s of sorts; track s) { <option [value]="s">{{ sortLabel(s) | translate }}</option> }</select></label>
        <button nz-button nzType="primary" type="submit" data-testid="pur-return-search">{{ 'pur.return.search' | translate }}</button>
        <button nz-button type="button" (click)="reset()" data-testid="pur-return-reset">{{ 'pur.return.reset' | translate }}</button>
      </form>
      @if (!canChooseOrder()) { <p class="hint" data-testid="pur-return-order-hint">{{ 'pur.return.orderFilter.denied' | translate }}</p> }
      @if (filterIssue(); as issue) { <p class="field-error" role="alert" data-testid="pur-return-filter-error">{{ 'pur.return.filterIssue.' + issue | translate }}</p> }
      @if (error()) { <erp-api-error-display data-testid="pur-return-error" [messageKey]="error()!" [traceId]="traceId()" /> }
      <div class="export" *erpHasPermission="'PUR.RETURN.EXPORT'">
        <button nz-button type="button" [disabled]="!!exportBlockedKey()" [nzLoading]="exporting()" (click)="exportCsv()"
          aria-describedby="pur-return-export-hint" data-testid="pur-return-export">{{ (exporting() ? 'pur.return.exporting' : 'pur.return.export') | translate }}</button>
        <span id="pur-return-export-hint" class="hint" data-testid="pur-return-export-hint">{{ (exportBlockedKey() ?? 'pur.return.exportScope') | translate }}</span>
      </div>
      <div class="export-result" aria-live="polite" *erpHasPermission="'PUR.RETURN.EXPORT'">
        @if (exportNotice(); as notice) { <nz-alert [nzType]="notice.type" nzShowIcon
          [nzMessage]="notice.key | translate: { count: notice.count.toLocaleString() }" data-testid="pur-return-export-notice" /> }
        @if (exportFailure(); as failure) { <erp-api-error-display [messageKey]="failure.key" [traceId]="failure.traceId"
          [details]="failure.details" data-testid="pur-return-export-error" /> }
      </div>
      <nz-table #table [nzData]="rows()" [nzLoading]="loading()" [nzFrontPagination]="false" [nzTotal]="total()"
        [nzPageIndex]="page()" [nzPageSize]="pageSize()" [nzShowSizeChanger]="true" (nzQueryParams)="onQuery($event)"
        [nzNoResult]="(listFailed() ? 'pur.return.loadFailed' : filtered() ? 'pur.return.searchEmpty' : 'pur.return.empty') | translate"
        data-testid="pur-return-table">
        <thead><tr><th>{{ 'pur.return.number' | translate }}</th><th>{{ 'pur.return.businessDate' | translate }}</th>
          <th>{{ 'pur.return.purchaseOrder' | translate }}</th><th>{{ 'pur.return.supplierId' | translate }}</th>
          <th>{{ 'pur.return.status' | translate }}</th><th>{{ 'pur.return.currency' | translate }}</th>
          <th class="num">{{ 'pur.return.lineCount' | translate }}</th><th class="num">{{ 'pur.return.totalQuantity' | translate }}</th>
          <th class="num">{{ 'pur.return.returnAmount' | translate }}</th></tr></thead>
        <tbody>@for (row of table.data; track row.id) { <tr [attr.data-testid]="'pur-return-row-' + row.id">
          <td><button nz-button nzType="link" type="button" (click)="view(row)">{{ row.documentNo }}</button></td>
          <td class="nowrap">{{ row.businessDate }}</td><td>{{ row.purchaseOrderDocumentNo ?? ('pur.return.orderId' | translate: { id: row.purchaseOrderId }) }}</td>
          <td>{{ supplier(row) }}</td>
          <td><erp-status-tag [status]="tag(row.status)" [labelKey]="statusLabel(row.status)" /></td>
          <td>{{ row.currency }}</td><td class="num">{{ row.lineCount }}</td><td class="num">{{ qty(row.totalQuantity) }}</td>
          <td class="num">@if (row.returnAmount) { {{ qty(row.returnAmount) }}@if (row.amountEstimated) { <span class="estimate"
            [attr.title]="'pur.return.estimateHint' | translate" [attr.data-testid]="'pur-return-estimate-' + row.id">{{ 'pur.return.estimate' | translate }}</span> } }
            @else { <span [attr.title]="'pur.return.amountStale' | translate" [attr.data-testid]="'pur-return-amount-stale-' + row.id">—</span> }</td></tr> }</tbody>
      </nz-table>
      @if (rows().length > 0) { <p class="hint" data-testid="pur-return-amount-note">{{ 'pur.return.amountNote' | translate }}</p> }
      @if (detail(); as d) { <section class="detail" data-testid="pur-return-detail" aria-labelledby="pur-return-detail-title">
        <div class="detail-head"><h2 id="pur-return-detail-title">{{ d.documentNo }}</h2>
          <erp-status-tag [status]="tag(d.status)" [labelKey]="statusLabel(d.status)" testId="pur-return-detail-status" />
          <span class="spacer"></span>
          @if (d.status === 'Draft' || d.status === 'Rejected') {
            <a *erpHasPermission="'PUR.RETURN.EDIT'" nz-button [routerLink]="['/pur/purchase-returns', d.id, 'edit']"
              data-testid="pur-return-edit">{{ 'pur.return.edit' | translate }}</a>
            <button *erpHasPermission="'PUR.RETURN.SUBMIT'" nz-button nzType="primary" type="button" [disabled]="submitBlocked(d)"
              [attr.aria-describedby]="actionHint(d) ? 'pur-return-action-hint' : null" [attr.aria-busy]="busy()" (click)="submit(d)"
              data-testid="pur-return-submit">{{ 'pur.return.submit' | translate }}</button> }
          @if (d.status === 'Draft') {
            <button *erpHasPermission="'PUR.RETURN.DELETE'" nz-button nzDanger type="button" [disabled]="busy()"
              [attr.aria-describedby]="actionHint(d) ? 'pur-return-action-hint' : null" (click)="remove(d)"
              data-testid="pur-return-delete">{{ 'pur.return.delete' | translate }}</button> }
          <button nz-button type="button" [disabled]="printing()" [nzLoading]="printing()" (click)="print(d)" data-testid="pur-return-print">{{ (printing() ? 'pur.return.printing' : 'pur.return.print') | translate }}</button>
          <button nz-button type="button" (click)="closeDetail()" data-testid="pur-return-close">{{ 'pur.return.close' | translate }}</button></div>
        @if (actionHint(d); as hint) { <p id="pur-return-action-hint" class="hint" data-testid="pur-return-action-hint">{{ hint | translate }}</p> }
        @if (actionFailure(); as failure) { <div class="action-error" aria-live="polite">
          <erp-api-error-display data-testid="pur-return-action-error" [messageKey]="failure.key" [traceId]="failure.traceId" [details]="failure.fields" />
          @if (failure.lineNos.length) { <p class="action-line" data-testid="pur-return-action-lines">{{ 'pur.return.actionLines' | translate: { lines: failure.lineNos.join(', ') } }}</p> }
          @if (failure.shortages.length) { <ul class="shortages" data-testid="pur-return-action-shortages">@for (s of failure.shortages; track s.receiptLineId) {
            <li>{{ shortageKey(s) | translate: shortageParams(d, s) }}</li> }</ul> }
        </div> }
        <p class="hint" data-testid="pur-return-stock-hint">{{ 'pur.return.stockHint.' + stateKey(d.status) | translate }}</p>
        <dl class="facts">
          <div><dt>{{ 'pur.return.businessDate' | translate }}</dt><dd>{{ d.businessDate }}</dd></div>
          <div><dt>{{ 'pur.return.purchaseOrder' | translate }}</dt><dd data-testid="pur-return-detail-order">{{ d.purchaseOrderNo ?? ('pur.return.orderId' | translate: { id: d.purchaseOrderId }) }}</dd></div>
          <div><dt>{{ 'pur.return.supplierId' | translate }}</dt><dd data-testid="pur-return-detail-supplier">{{ supplier(d) }}</dd></div>
          <div><dt>{{ 'pur.return.currency' | translate }}</dt><dd>{{ d.currency }}</dd></div>
          <div><dt>{{ 'pur.return.lineCount' | translate }}</dt><dd>{{ d.lines.length }}</dd></div>
          <div><dt>{{ 'pur.return.returnAmount' | translate }}</dt><dd data-testid="pur-return-detail-amount">@if (amountOf(d); as a) {
            {{ qty(a.returnAmount) }}@if (a.amountEstimated) { <span class="estimate">{{ 'pur.return.estimate' | translate }}</span> } } @else { — }</dd></div>
          <div><dt>{{ 'pur.return.version' | translate }}</dt><dd>{{ d.version }}</dd></div>
        </dl>
        <h3>{{ 'pur.return.lines' | translate }}</h3>
        @if (d.lines.length === 0) { <p class="hint" data-testid="pur-return-no-lines">{{ 'pur.return.noLines' | translate }}</p> }
        @else { <div class="scroll"><table data-testid="pur-return-lines"><thead><tr><th>#</th><th>{{ 'pur.return.receipt' | translate }}</th>
          <th>{{ 'pur.return.item' | translate }}</th><th>{{ 'pur.return.warehouse' | translate }}</th>
          <th class="num">{{ 'pur.return.quantity' | translate }}</th><th class="num">{{ 'pur.return.returnable' | translate }}</th>
          <th class="num">{{ 'pur.return.unitCost' | translate }}</th><th>{{ 'pur.return.tracking' | translate }}</th></tr></thead>
          <tbody>@for (line of d.lines; track line.id) { <tr [attr.data-testid]="'pur-return-line-' + line.lineNumber"
            [class.refused]="refused(line.lineNumber)">
            <td>{{ line.lineNumber }}</td>
            <td>{{ 'pur.return.receiptLine' | translate: { number: line.receiptDocumentNo, line: line.receiptLineNumber } }}</td>
            <td>{{ item(line) }}</td><td>{{ warehouse(line) }}</td>
            <td class="num">{{ qty(line.quantity) }}</td><td class="num">{{ qty(line.returnableQuantity) }}</td>
            <td class="num">{{ qty(line.originalUnitCost ?? line.receiptUnitCost) }}<span class="cost-source">{{ costSource(line) | translate }}</span></td>
            <td>@if (line.tracking.length === 0) { — } @else { <ul class="tracking">@for (t of line.tracking; track t.seqNo) {
              <li>{{ trackingLabel(t) | translate: trackingParams(t) }}</li> }</ul> }</td></tr> }</tbody></table></div>
          <p class="hint">{{ 'pur.return.costNote' | translate }}</p> }
      </section> }
    </section>`,
  styles: `.returns{display:grid;gap:16px;color:var(--erp-color-text)}header{display:flex;gap:8px;align-items:center;justify-content:space-between;flex-wrap:wrap}h1{margin:0;text-wrap:balance}
    .filters{display:flex;gap:8px;align-items:end;flex-wrap:wrap}.filters label{display:grid;gap:4px}
    .filters input,.filters select{min-height:32px;background:var(--erp-color-bg-container);color:var(--erp-color-text);border:1px solid var(--erp-color-border);border-radius:4px;padding:0 6px}
    .order-filter{display:grid;gap:4px}.picker{display:flex;gap:4px;align-items:center}
    .picked{min-height:32px;min-width:140px;max-width:240px;display:inline-flex;align-items:center;padding:0 8px;border:1px solid var(--erp-color-border);border-radius:4px;font-size:14px;overflow:hidden;text-overflow:ellipsis;white-space:nowrap}
    .picked.none{color:var(--erp-color-text-secondary)}.field-error{color:var(--erp-color-error-text);margin:0}
    .export{display:flex;gap:8px;align-items:center;flex-wrap:wrap}.hint{color:var(--erp-color-text-secondary);margin:0}
    .num{text-align:right;font-variant-numeric:tabular-nums}
    .estimate{margin-left:6px;padding:0 4px;border:1px dashed var(--erp-color-border);border-radius:4px;font-size:12px;color:var(--erp-color-text-secondary);white-space:nowrap}
    .cost-source{display:block;font-size:12px;color:var(--erp-color-text-secondary)}
    .detail{padding:16px;border:1px solid var(--erp-color-border);border-radius:8px;display:grid;gap:12px;min-width:0}
    .detail-head{display:flex;gap:8px;align-items:center;flex-wrap:wrap}.detail-head h2{margin:0;font-size:18px}.spacer{flex:1}
    .facts{display:grid;grid-template-columns:repeat(auto-fill,minmax(180px,1fr));gap:8px 16px;margin:0}.facts dt{font-size:12px;color:var(--erp-color-text-secondary)}
    .facts dd{margin:0;overflow-wrap:anywhere;font-variant-numeric:tabular-nums}h3{margin:0;font-size:15px}
    .scroll{overflow-x:auto}.detail table{width:100%;border-collapse:collapse}.detail th,.detail td{padding:6px;text-align:left;border-bottom:1px solid var(--erp-color-border);vertical-align:top}
    .detail th.num,.detail td.num{text-align:right}.tracking{margin:0;padding-left:16px;overflow-wrap:anywhere}
    .action-line{margin:6px 0 0;color:var(--erp-color-error-text);font-variant-numeric:tabular-nums}
    .shortages{margin:4px 0 0;padding-left:18px;color:var(--erp-color-error-text);font-variant-numeric:tabular-nums;overflow-wrap:anywhere}
    .detail tr.refused td:first-child{box-shadow:inset 3px 0 0 var(--erp-color-error-text);color:var(--erp-color-error-text);font-weight:600}
    .nowrap{white-space:nowrap}
    button:focus-visible{outline:2px solid var(--erp-color-primary);outline-offset:2px}
    @media print{.returns>header,.filters,.field-error,.export,.export-result,nz-table,[data-testid=pur-return-amount-note],erp-api-error-display,.detail-head button,.action-error,#pur-return-action-hint{display:none!important}
      .returns{display:block;color:#000;background:#fff}.detail{border:0;padding:0}.detail *{color:#000!important;background:#fff!important;border-color:#bbb!important}.scroll{overflow:visible}}`,
})
export class PurchaseReturnPage {
  private readonly api = inject(PurchaseReturnService);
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
  readonly statuses = PURCHASE_RETURN_STATUSES;
  readonly sorts = PURCHASE_RETURN_SORTS;
  readonly rows = signal<PurchaseReturnSummary[]>([]);
  readonly detail = signal<PurchaseReturnDetail | null>(null);
  readonly total = signal(0); readonly page = signal(1); readonly pageSize = signal(20);
  readonly loading = signal(false); readonly listFailed = signal(false); readonly filtered = signal(false);
  readonly error = signal<string | null>(null); readonly traceId = signal<string | null>(null);
  readonly filterIssue = signal<PurchaseReturnFilterIssue | null>(null);
  readonly printing = signal(false);
  /** One SUBMIT / DELETE at a time; its refusal is shown on the detail with the return lines it names. */
  readonly busy = signal(false);
  readonly actionFailure = signal<PurchaseReturnActionFailure | null>(null);
  readonly exporting = signal(false);
  readonly exportNotice = signal<{ type: 'success' | 'warning'; key: string; count: number } | null>(null);
  readonly exportFailure = signal<PurchaseReturnExportFailure | null>(null);
  /** Why export is unavailable right now (shown as the button hint); null = ready. */
  readonly exportBlockedKey = computed(() => this.exporting() ? 'pur.return.exportBusy' : this.loading() ? 'pur.return.exportWaitLoad' :
    this.listFailed() ? 'pur.return.exportNeedsList' : this.total() === 0 ? (this.filtered() ? 'pur.return.exportNoRows' : 'pur.return.exportNoReturns') : null);
  filter: PurchaseReturnFilter = { ...EMPTY_FILTER };
  sort: string = PURCHASE_RETURN_SORTS[0];
  private applied: PurchaseReturnFilter & { sort: string } = { ...EMPTY_FILTER, sort: PURCHASE_RETURN_SORTS[0] };
  private generation = 0; private detailGeneration = 0; private exportEpoch = 0;
  private exportRequest?: Subscription;
  private firstLoad = true;
  /** Return to open once the first list arrives (`?id=`); used once, never written back. */
  private openId: number | null = null;

  constructor() {
    const params = this.route.snapshot.queryParamMap;
    const id = (key: string) => { const n = Number(params.get(key)); return Number.isSafeInteger(n) && n > 0 ? n : null; };
    const status = params.get('status') ?? '';
    const sort = params.get('sort') ?? '';
    this.filter = { keyword: params.get('keyword') ?? '', from: params.get('from') ?? '', to: params.get('to') ?? '',
      status: (PURCHASE_RETURN_STATUSES as readonly string[]).includes(status) ? status : '', purchaseOrderId: id('purchaseOrderId') };
    if ((PURCHASE_RETURN_SORTS as readonly string[]).includes(sort)) this.sort = sort;
    const page = id('page'); if (page) this.page.set(page);
    this.openId = id('id');
    // Switching company re-runs the search: old rows, detail and export results never stay on screen.
    effect(() => { this.company.current(); untracked(() => { this.search(!this.firstLoad); this.firstLoad = false; }); });
    inject(DestroyRef).onDestroy(() => { this.generation++; this.detailGeneration++; this.stopExport(); });
  }

  tag(status: PurchaseReturnStatus): DocumentStatus { return TAG_STATUS[status] ?? 'Draft'; }
  stateKey(status: string): string { return status.charAt(0).toLowerCase() + status.slice(1); }
  statusLabel(status: string): string { return `pur.return.state.${this.stateKey(status)}`; }
  sortLabel(sort: string): string { return 'pur.return.sortBy.' + (sort.startsWith('-') ? sort.slice(1) + 'Desc' : sort + 'Asc'); }
  qty(value: string): string { return formatDecimalText(value, 'en-US'); }
  supplier(r: PurchaseReturnSummary | PurchaseReturnDetail): string { return savedReferenceLabel(r.supplierCode, r.supplierName, r.supplierId); }
  item(line: PurchaseReturnLine): string { return savedReferenceLabel(line.materialCode, line.materialName, line.materialId); }
  warehouse(line: PurchaseReturnLine): string { return savedReferenceLabel(line.warehouseCode, line.warehouseName, line.warehouseId); }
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
    choosePurchaseOrderFilter(this.dialogs, this.orders, 'pur.return', this.filter.purchaseOrderId).subscribe(chosen => {
      if (!chosen) return;
      this.filter.purchaseOrderId = chosen.id; this.orderFilterNo = chosen.documentNo; this.cdr.markForCheck();
    });
  }
  clearOrder(): void { this.filter.purchaseOrderId = null; this.orderFilterNo = null; }
  /** The saved return amount from the list summary (the detail does not carry it); null when the row is not on this page. */
  amountOf(d: PurchaseReturnDetail): PurchaseReturnSummary | null {
    return this.rows().find(r => r.id === d.id && r.version === d.version && r.returnAmount !== '') ?? null;
  }
  /** Original inventory receipt cost once Posted; until then the receipt line cost, marked as an estimate. */
  costSource(line: PurchaseReturnLine): string { return line.originalUnitCost !== null ? 'pur.return.costOriginal' : 'pur.return.costEstimate'; }
  trackingLabel(t: PurchaseReturnTracking): string { return t.serialNo ? 'pur.return.serial' : 'pur.return.lot'; }
  trackingParams(t: PurchaseReturnTracking): Record<string, string> {
    return { serial: t.serialNo ?? '', lot: t.lotNo ?? '', quantity: this.qty(t.quantity) };
  }

  /** Why SUBMIT / DELETE are disabled or absent for this return; null when the shown actions are available. */
  actionHint(d: PurchaseReturnDetail): string | null {
    if (this.busy()) return 'pur.return.actionBusy';
    if (d.status === 'PendingApproval') return 'pur.return.actionHint.pending';
    if (d.status === 'Posted') return 'pur.return.actionHint.posted';
    if (d.status === 'Rejected') return 'pur.return.actionHint.rejected';
    if (d.lines.length === 0) return 'pur.return.actionHint.empty';
    return null;
  }
  submitBlocked(d: PurchaseReturnDetail): boolean { return this.busy() || d.status !== 'Draft' || d.lines.length === 0; }
  refused(lineNumber: number): boolean { return this.actionFailure()?.lineNos.includes(lineNumber) ?? false; }
  shortageKey(s: PurchaseReturnShortage): string { return s.invoicedOrMatched !== null ? 'pur.return.shortageInvoiced' : 'pur.return.shortage'; }
  /** Names the refused receipt line by the saved return line that uses it (receipt number and line), else by its ID. */
  shortageParams(d: PurchaseReturnDetail, s: PurchaseReturnShortage): Record<string, string> {
    const line = d.lines.find(l => l.receiptLineId === s.receiptLineId);
    return { receipt: line ? `${line.receiptDocumentNo} #${line.receiptLineNumber}` : `ID ${s.receiptLineId}`,
      requested: this.qty(s.requested), returnable: this.qty(s.returnable), invoiced: this.qty(s.invoicedOrMatched ?? '0') };
  }
  /** SUBMIT after confirmation; the toast follows the saved status (a zero-step flow takes the goods out of stock at once). */
  submit(d: PurchaseReturnDetail): void {
    if (this.submitBlocked(d)) return;
    this.confirmed({ titleKey: 'pur.return.confirmSubmit', contentKey: 'pur.return.submitExplanation', okKey: 'pur.return.submit' }, d,
      () => this.act(d, this.api.submit(d.id, d.version), saved => {
        this.dialogs.success(saved?.status === 'Posted' ? 'pur.return.submittedPosted' : 'pur.return.submittedPending', { number: d.documentNo });
        this.read(d.id, false, true);
      }));
  }
  /** DELETE (danger confirm) of a Draft: the return leaves the list; its number is never reused and stock is untouched. */
  remove(d: PurchaseReturnDetail): void {
    if (this.busy() || d.status !== 'Draft') return;
    this.confirmed({ titleKey: 'pur.return.confirmDelete', contentKey: 'pur.return.deleteExplanation', okKey: 'pur.return.delete', danger: true },
      d, () => this.act(d, this.api.remove(d.id, d.version), () => {
        this.dialogs.success('pur.return.deleted', { number: d.documentNo });
        this.closeDetail(); this.load();
      }));
  }

  /** Applies the typed filters; invalid input is explained and nothing is requested. */
  search(resetPage = true): void {
    const issue = purchaseReturnFilterIssue(this.filter);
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
  reset(): void { this.filter = { ...EMPTY_FILTER }; this.orderFilterNo = null; this.sort = PURCHASE_RETURN_SORTS[0]; this.search(); }
  onQuery(query: NzTableQueryParams): void {
    if (query.pageIndex === this.page() && query.pageSize === this.pageSize()) return;
    this.page.set(query.pageIndex); this.pageSize.set(query.pageSize); this.updateUrl(); this.load();
  }
  private updateUrl(): void {
    const a = this.applied;
    void this.router.navigate([], { relativeTo: this.route, replaceUrl: true, queryParams: {
      keyword: a.keyword || null, from: a.from || null, to: a.to || null, status: a.status || null,
      purchaseOrderId: a.purchaseOrderId, sort: a.sort === PURCHASE_RETURN_SORTS[0] ? null : a.sort,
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
  view(row: PurchaseReturnSummary): void { this.resetActions(); this.read(row.id, false); }
  closeDetail(): void { ++this.detailGeneration; this.detail.set(null); this.printing.set(false); this.resetActions(); }
  /** Print always re-reads the saved return first; a failed read shows the reason and never opens the print dialog. */
  print(d: PurchaseReturnDetail): void { if (!this.printing()) this.read(d.id, true); }

  exportCsv(): void {
    if (this.exportBlockedKey()) return;
    const epoch = ++this.exportEpoch;
    this.exporting.set(true); this.exportNotice.set(null); this.exportFailure.set(null);
    this.exportRequest = this.api.export(this.applied).subscribe({
      next: response => void checkCsvExport(response).then(outcome => {
        if (epoch !== this.exportEpoch) return;
        this.exporting.set(false);
        if (outcome.kind === 'invalid') { this.exportFailure.set({ key: 'pur.return.exportIncomplete', traceId: null, details: [] }); return; }
        if (outcome.kind === 'empty') { this.exportNotice.set({ type: 'warning', key: 'pur.return.exportEmpty', count: 0 }); return; }
        saveBlob(outcome.blob, PURCHASE_RETURN_EXPORT_FILE);
        this.exportNotice.set({ type: 'success', key: 'pur.return.exported', count: outcome.count });
      }),
      error: failure => { if (epoch !== this.exportEpoch) return;
        this.exporting.set(false); this.exportFailure.set(purchaseReturnExportFailure(failure)); },
    });
  }

  /** Opens the confirm dialog; the action runs only if confirmed while the same return is still shown and idle. */
  private confirmed(options: { titleKey: string; contentKey: string; okKey: string; danger?: boolean }, d: PurchaseReturnDetail,
    run: () => void): void {
    this.dialogs.confirm({ ...options, params: { number: d.documentNo } }).subscribe(ok => {
      if (ok && !this.busy() && this.detail()?.id === d.id) run();
    });
  }
  /**
   * Runs one SUBMIT / DELETE. Success: update the row's status and version (its amount is blanked until the list reloads), then
   * `done`. Refusal: show the reason on the detail; when the saved return changed (409, status) re-read it, when it is gone (404)
   * close it and reload the list.
   */
  private act(d: PurchaseReturnDetail, request: Observable<PurchaseReturnActionResult | void>,
    done: (saved: PurchaseReturnActionResult | undefined) => void): void {
    const current = this.detailGeneration;
    const live = () => current === this.detailGeneration && this.detail()?.id === d.id;
    this.busy.set(true); this.actionFailure.set(null); this.clearError();
    request.subscribe({
      next: saved => {
        if (!live()) return;
        this.busy.set(false);
        if (saved) this.rows.update(rows => rows.map(r => r.id === saved.id
          ? { ...r, status: saved.status, version: saved.version, returnAmount: '', amountEstimated: false } : r));
        done(saved ?? undefined);
      },
      error: (e: unknown) => {
        if (!live()) return;
        this.busy.set(false);
        const failure = purchaseReturnActionFailure(e);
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
        // Keep the list row in step with the saved return, so list and detail never disagree on status. The row's amount was
        // computed for the old version (a Posted return switches to the original cost), so it is blanked until the list reloads.
        this.rows.update(rows => rows.map(r => r.id === saved.id && (r.status !== saved.status || r.version !== saved.version)
          ? { ...r, status: saved.status, version: saved.version, returnAmount: '', amountEstimated: false } : r));
        if (!thenPrint) return;
        this.printer.print({ document: 'purchaseReturn', isCurrent: () => current === this.detailGeneration,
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
