import { ChangeDetectionStrategy, Component, DestroyRef, ElementRef, HostListener, effect, inject, signal, untracked, viewChild } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormsModule } from '@angular/forms';
import { HttpErrorResponse } from '@angular/common/http';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { TranslatePipe } from '@ngx-translate/core';
import { NzButtonModule } from 'ng-zorro-antd/button';
import { NzTableModule, NzTableQueryParams } from 'ng-zorro-antd/table';
import { NzTagModule } from 'ng-zorro-antd/tag';
import { CompanyContextService } from '../../core/company/company-context.service';
import { HasPermissionDirective } from '../../core/auth/has-permission.directive';
import { PermissionService } from '../../core/auth/permission.service';
import { apiErrorTraceId } from '../../core/http/api-error';
import { ApiErrorDisplay } from '../../shared/api-error-display';
import { ErpDialogService } from '../../shared/dialogs/dialog.service';
import { HasUnsavedChanges } from '../../shared/document-page/unsaved-changes.guard';
import { savedReferenceLabel } from '../../shared/reference-label';
import { validRequisitionDate } from './requisition.service';
import { QuotationContext, QuotationDetail, QuotationDraft, QuotationLine, QuotationQuery, QuotationStatus, QuotationSummary,
  QuotationSupplierOption, RfqService, quotationFieldErrors } from './rfq.service';

/** Explains why the currency select has no choice once the quote context has loaded. */
export function currencyOptionReason(contextLoaded: boolean, count: number): string | null {
  return contextLoaded && count === 0 ? 'pur.quotation.noCurrencies' : null;
}
/** Explains an empty input tax rate select; `loadedFor` is the quote date of the last completed lookup. */
export function taxRateOptionReason(quoteDate: string, loadedFor: string | null, count: number): string | null {
  if (count > 0) return null;
  if (!quoteDate || !validRequisitionDate(quoteDate)) return 'pur.quotation.taxNeedsDate';
  return loadedFor === quoteDate ? 'pur.quotation.noTaxRates' : null;
}

/** Interface 3.14: saved quotation summaries and immutable revision history. */
@Component({
  selector: 'erp-quotation-page',
  imports: [FormsModule, RouterLink, TranslatePipe, ApiErrorDisplay, HasPermissionDirective, NzButtonModule, NzTableModule, NzTagModule],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <section class="quotes">
      <header><h1>{{ 'pur.quotation.title' | translate }} · <span data-testid="pur-quotation-rfq">{{ rfqLabel() }}</span></h1>
        <a nz-button routerLink="/pur/rfqs" *erpHasPermission="'PUR.RFQ.VIEW'">{{ 'pur.quotation.back' | translate }}</a></header>
      <div class="filters">
        <label>{{ 'pur.quotation.supplier' | translate }} <select name="quotationSupplier" autocomplete="off"
          [(ngModel)]="supplierId" data-testid="pur-quotation-supplier">
          <option [ngValue]="null">{{ 'pur.quotation.all' | translate }}</option>
          @for (option of supplierOptions(); track option.supplierId) { <option [ngValue]="option.supplierId">{{ supplierOptionLabel(option) }}</option> }
          @if (supplierId !== null && !isInvitedOption(supplierId)) { <option [ngValue]="supplierId">#{{ supplierId }}</option> }</select></label>
        <label>{{ 'pur.quotation.status' | translate }} <select name="quotationStatus" autocomplete="off"
          [(ngModel)]="status" data-testid="pur-quotation-status">
          <option value="">{{ 'pur.quotation.all' | translate }}</option>
          <option value="Active">{{ 'pur.quotation.active' | translate }}</option>
          <option value="Withdrawn">{{ 'pur.quotation.withdrawn' | translate }}</option>
          <option value="Awarded">{{ 'pur.quotation.awarded' | translate }}</option></select></label>
        <label>{{ 'pur.quotation.validOn' | translate }} <input #validOnInput type="date" name="quotationValidOn"
          autocomplete="off" [(ngModel)]="validOn" data-testid="pur-quotation-valid-on" />
          @if (error() === 'pur.quotation.invalidDate') { <small role="alert">{{ 'pur.quotation.invalidDate' | translate }}</small> }</label>
        <button nz-button (click)="search()" data-testid="pur-quotation-search">{{ 'pur.quotation.search' | translate }}</button>
        <button nz-button (click)="reset()" data-testid="pur-quotation-reset">{{ 'pur.quotation.reset' | translate }}</button>
      </div>
      @if (error()) { <erp-api-error-display [messageKey]="error()!" [traceId]="traceId()"
        data-testid="pur-quotation-error" /> }
      @if (contextError()) { <erp-api-error-display [messageKey]="contextError()!"
        [traceId]="contextTraceId()" data-testid="pur-quotation-context-error" /> }
      @if (rfq()?.status === 'Sent' && canQuote() && !editor()) {
        <button nz-button nzType="primary" type="button" (click)="startCreate()" data-testid="pur-quotation-create">{{ 'pur.quotation.create' | translate }}</button>
      }
      <nz-table #table [nzData]="rows()" [nzLoading]="loading()" [nzFrontPagination]="false"
        [nzTotal]="total()" [nzPageIndex]="page()" [nzPageSize]="pageSize()" (nzQueryParams)="onQuery($event)"
        [nzNoResult]="(loadFailed() ? 'pur.quotation.loadFailed' : filtered() ? 'pur.quotation.noResults' : 'pur.quotation.empty') | translate"
        data-testid="pur-quotation-table">
        <thead><tr><th>{{ 'pur.quotation.supplier' | translate }}</th><th>{{ 'pur.quotation.status' | translate }}</th>
          <th>{{ 'pur.quotation.revision' | translate }}</th><th>{{ 'pur.quotation.quoteDate' | translate }}</th>
          <th>{{ 'pur.quotation.validUntil' | translate }}</th></tr></thead>
        <tbody>@for (row of table.data; track row.id) { <tr [attr.data-testid]="'pur-quotation-row-' + row.id">
          <td><button nz-button nzType="link" (click)="view(row)" [attr.data-testid]="'pur-quotation-supplier-' + row.id">{{ supplier(row) }}</button></td>
          <td><nz-tag [nzColor]="row.status === 'Active' && !row.isExpired ? 'processing' : 'default'">
            {{ statusKey(row.status) | translate }}</nz-tag>
            @if (row.isExpired) { <nz-tag>{{ 'pur.quotation.expired' | translate }}</nz-tag> }</td>
          <td>{{ row.currentRevisionNo }}</td><td>{{ row.quoteDate }}</td><td>{{ row.validUntil }}</td></tr> }</tbody>
      </nz-table>
      @if (detail(); as d) { <section class="detail" data-testid="pur-quotation-detail">
        <div class="detail-head">
          <h2 data-testid="pur-quotation-detail-title">{{ 'pur.quotation.supplier' | translate }} {{ supplier(d) }} · {{ statusKey(d.status) | translate }}</h2>
          <button nz-button type="button" (click)="closeDetail()" [attr.aria-label]="'pur.quotation.closeDetail' | translate"
            [attr.title]="'pur.quotation.closeDetail' | translate">×</button></div>
        @if (d.isExpired) { <p>{{ 'pur.quotation.expired' | translate }}</p> }
        @if (canQuote() && rfq()?.status === 'Sent' && d.status === 'Active' && !d.isExpired) { <div class="actions">
          <button nz-button type="button" (click)="startRevision(d)" data-testid="pur-quotation-revise">{{ 'pur.quotation.revise' | translate }}</button>
          <button nz-button nzDanger type="button" (click)="confirmWithdraw(d)" [disabled]="saving()"
            data-testid="pur-quotation-withdraw">{{ 'pur.quotation.withdraw' | translate }}</button></div>
        }
        <p>{{ 'pur.quotation.currentRevision' | translate }}: {{ d.currentRevisionNo }}</p>
        <h3>{{ 'pur.quotation.history' | translate }}</h3>
        @for (revision of d.revisions; track revision.id) { <section class="revision">
          <h4>{{ 'pur.quotation.revision' | translate }} {{ revision.revisionNo }}
            @if (revision.revisionNo === d.currentRevisionNo) { · {{ 'pur.quotation.current' | translate }} }</h4>
          <p>{{ 'pur.quotation.quoteDate' | translate }}: {{ revision.quoteDate }} ·
            {{ 'pur.quotation.validUntil' | translate }}: {{ revision.validUntil }}</p>
          @if (revision.remark) { <p>{{ 'pur.quotation.remark' | translate }}: {{ revision.remark }}</p> }
          <table><thead><tr><th>{{ 'pur.quotation.rfqLineItem' | translate }}</th>
            <th>{{ 'pur.quotation.unitPrice' | translate }}</th><th>{{ 'pur.quotation.currency' | translate }}</th>
            <th>{{ 'pur.quotation.taxRate' | translate }}</th></tr></thead><tbody>
            @for (line of revision.lines; track line.id) { <tr [attr.data-testid]="'pur-quotation-line-' + line.id"><td>{{ revisionLine(line) }}</td>
              <td>{{ line.unitPrice }}</td><td>{{ line.currencyCode }}</td><td>{{ taxRateLabel(line.taxRateId, line.taxRateCode) }}</td></tr> }
          </tbody></table>
        </section> }
      </section> }
      @if (editor(); as draft) { <section class="editor" data-testid="pur-quotation-editor">
        <h2>{{ (editId() ? 'pur.quotation.revise' : 'pur.quotation.create') | translate }}</h2>
        @if (conflict()) { <p role="alert">{{ 'pur.quotation.conflict' | translate }}</p>
          <button nz-button type="button" (click)="reloadAfterConflict()">{{ 'pur.quotation.reload' | translate }}</button> }
        <div class="fields">
          <div><label>{{ 'pur.quotation.supplier' | translate }} * <select name="quoteSupplier" autocomplete="off" [(ngModel)]="draft.supplierId" (ngModelChange)="onDraftChanged()"
            [disabled]="!!editId() || saving()" data-testid="pur-quotation-edit-supplier">
            <option [ngValue]="null">{{ 'pur.quotation.chooseSupplier' | translate }}</option>
            @for (supplier of rfq()?.invitations ?? []; track supplier.id) { <option [ngValue]="supplier.supplierId">
              {{ supplier.supplierCodeSnapshot || supplier.supplierId }} · {{ supplier.supplierNameSnapshot || supplier.supplierId }}</option> }
          </select></label>@if (invalid('supplierId')) { <small role="alert">{{ fieldErrorKey('supplierId', 'pur.quotation.invalidEditSupplier') | translate }}</small> }</div>
          <div><label>{{ 'pur.quotation.quoteDate' | translate }} * <input type="date" name="quoteDate" autocomplete="off" [(ngModel)]="draft.quoteDate" (ngModelChange)="onQuoteDateChanged($event)"
            [disabled]="saving()" data-testid="pur-quotation-edit-date" /></label>@if (invalid('quoteDate')) { <small role="alert">{{ fieldErrorKey('quoteDate', 'pur.quotation.invalidDate') | translate }}</small> }</div>
          <div><label>{{ 'pur.quotation.validUntil' | translate }} * <input type="date" name="validUntil" autocomplete="off" [(ngModel)]="draft.validUntil" (ngModelChange)="onDraftChanged()"
            [disabled]="saving()" data-testid="pur-quotation-edit-until" /></label>@if (invalid('validUntil')) { <small role="alert">{{ fieldErrorKey('validUntil', 'pur.quotation.invalidUntil') | translate }}</small> }</div>
          <div><label>{{ 'pur.quotation.remark' | translate }} <input name="quoteRemark" autocomplete="off" [(ngModel)]="draft.remark" (ngModelChange)="onDraftChanged()" maxlength="501"
            [disabled]="saving()" data-testid="pur-quotation-edit-remark" /></label>@if (invalid('remark')) { <small role="alert">{{ fieldErrorKey('remark', 'pur.quotation.maxRemark') | translate }}</small> }</div>
        </div>
        <h3>{{ 'pur.quotation.lines' | translate }}</h3>
        @for (line of draft.lines; track line.rfqLineId; let index = $index) { <div class="edit-line">
          <span>{{ 'pur.quotation.rfqLine' | translate }} {{ lineNumber(line.rfqLineId) }}</span>
          <div><label>{{ 'pur.quotation.unitPrice' | translate }} * <input [name]="'price' + index" type="text" inputmode="decimal" autocomplete="off"
            [(ngModel)]="line.unitPrice" (ngModelChange)="onDraftChanged()" [disabled]="saving()" [attr.data-testid]="'pur-quotation-price-' + index" /></label>
            @if (invalid('lines.' + index + '.unitPrice')) { <small role="alert">{{ fieldErrorKey('lines.' + index + '.unitPrice', 'pur.quotation.invalidPrice') | translate }}</small> }</div>
          <div><label>{{ 'pur.quotation.currency' | translate }} * <select [name]="'currency' + index"
            [(ngModel)]="line.currencyCode" (ngModelChange)="onDraftChanged()" [disabled]="saving()" [attr.data-testid]="'pur-quotation-currency-' + index"
            [attr.aria-describedby]="currencyReason() ? 'quote-currency-reason-' + index : null">
            <option value="">{{ 'pur.quotation.chooseCurrency' | translate }}</option>
            @for (currency of currencies(); track currency.code) { <option [value]="currency.code">{{ currency.code }} · {{ currency.name }}</option> }
          </select></label>
            @if (currencyReason(); as reason) { <small [class.reason]="!invalid('lines.' + index + '.currencyCode')"
              [attr.role]="invalid('lines.' + index + '.currencyCode') ? 'alert' : null"
              [id]="'quote-currency-reason-' + index" [attr.data-testid]="'pur-quotation-currency-reason-' + index">{{ reason | translate }}</small> }
            @else if (invalid('lines.' + index + '.currencyCode')) { <small role="alert">{{ fieldErrorKey('lines.' + index + '.currencyCode', 'pur.quotation.invalidCurrency') | translate }}</small> }</div>
          <div><label>{{ 'pur.quotation.taxRate' | translate }} * <select [name]="'taxRate' + index"
            [(ngModel)]="line.taxRateId" (ngModelChange)="onDraftChanged()" [disabled]="saving()" [attr.data-testid]="'pur-quotation-tax-' + index"
            [attr.aria-describedby]="taxReason(draft.quoteDate) ? 'quote-tax-reason-' + index : null">
            <option [ngValue]="null">{{ 'pur.quotation.chooseTaxRate' | translate }}</option>
            @for (rate of taxRates(); track rate.id) { <option [ngValue]="rate.id">{{ rate.code }} · {{ rate.name }} ({{ rate.ratePercent }}%)</option> }
          </select></label>
            @if (taxReason(draft.quoteDate); as reason) { <small [class.reason]="!invalid('lines.' + index + '.taxRateId')"
              [attr.role]="invalid('lines.' + index + '.taxRateId') ? 'alert' : null"
              [id]="'quote-tax-reason-' + index" [attr.data-testid]="'pur-quotation-tax-reason-' + index">{{ reason | translate }}</small> }
            @else if (invalid('lines.' + index + '.taxRateId')) { <small role="alert">{{ fieldErrorKey('lines.' + index + '.taxRateId', 'pur.quotation.invalidTax') | translate }}</small> }</div>
        </div> }
        <div class="actions"><button nz-button nzType="primary" type="button" (click)="save()" [disabled]="saving() || conflict()"
          data-testid="pur-quotation-save">{{ 'pur.quotation.save' | translate }}</button>
          <button nz-button type="button" (click)="cancelEdit()" [disabled]="saving()">{{ 'pur.quotation.cancel' | translate }}</button></div>
      </section> }
      @if (success()) { <p role="status" class="success" data-testid="pur-quotation-success">{{ success()! | translate }}</p> }
    </section>`,
  styles: `.quotes{display:grid;gap:16px;color:var(--erp-color-text)}header,.filters,.fields,.actions{display:flex;gap:8px;align-items:end;flex-wrap:wrap}h1{margin:0;text-wrap:balance}.filters label,.fields label,.edit-line label{display:grid;gap:4px}.detail-head{display:flex;justify-content:space-between;align-items:flex-start;gap:12px}.detail-head h2{margin:0}.detail>.actions{margin:8px 0}small{color:var(--erp-color-error-text);max-width:220px}small.reason{color:var(--erp-color-text-secondary)}.filters input,.filters select,.editor input,.editor select{min-height:32px;background:var(--erp-color-bg-container);color:var(--erp-color-text);border:1px solid var(--erp-color-border);border-radius:4px}.filters input[type=number]{width:120px}.fields select[name=quoteSupplier]{min-width:300px;max-width:100%}.detail,.editor{padding:16px;border:1px solid var(--erp-color-border);overflow-x:auto}.detail table{width:100%}.detail th,.detail td{padding:6px;text-align:left;border-bottom:1px solid var(--erp-color-border);font-variant-numeric:tabular-nums}.detail td{overflow-wrap:anywhere}.revision{margin-top:16px;border-top:1px solid var(--erp-color-border)}.revision th:nth-child(2),.revision td:nth-child(2){text-align:right}.edit-line{display:grid;grid-template-columns:130px repeat(3,minmax(130px,1fr));gap:12px;align-items:start;padding:8px;border-bottom:1px solid var(--erp-color-border)}.edit-line>span{padding-top:28px}.success{color:var(--erp-color-success)}button:focus-visible,a:focus-visible,input:focus-visible,select:focus-visible{outline:2px solid var(--erp-color-primary);outline-offset:2px}@media(max-width:700px){.edit-line{grid-template-columns:repeat(2,minmax(0,1fr))}}`,
})
export class QuotationPage implements HasUnsavedChanges {
  private readonly api = inject(RfqService);
  private readonly company = inject(CompanyContextService);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly destroyRef = inject(DestroyRef);
  private readonly permissions = inject(PermissionService);
  private readonly dialogs = inject(ErpDialogService);
  readonly rfqId = Number(this.route.snapshot.paramMap.get('id'));
  readonly rows = signal<QuotationSummary[]>([]);
  readonly detail = signal<QuotationDetail | null>(null);
  readonly total = signal(0); readonly page = signal(1); readonly pageSize = signal(20);
  readonly loading = signal(false); readonly loadFailed = signal(false); readonly filtered = signal(false);
  readonly error = signal<string | null>(null); readonly traceId = signal<string | null>(null);
  readonly rfq = signal<QuotationContext['rfq'] | null>(null);
  readonly currencies = signal<QuotationContext['currencies']>([]);
  readonly taxRates = signal<QuotationContext['taxRates']>([]);
  /** Every input rate seen in a quote context, so saved revisions keep their tax code while the editor reloads rates for another date. */
  private readonly seenTaxRates = new Map<number, QuotationContext['taxRates'][number]>();
  readonly contextError = signal<string | null>(null);
  /** Quote date whose input tax rates finished loading; null while loading, failed or reset. */
  readonly taxRatesFor = signal<string | null>(null);
  readonly contextTraceId = signal<string | null>(null);
  readonly editor = signal<QuotationDraft | null>(null);
  readonly editId = signal<number | null>(null);
  private editVersion: number | null = null;
  private editBaseline = '';
  readonly saving = signal(false); readonly conflict = signal(false);
  readonly validation = signal<string[]>([]); readonly success = signal<string | null>(null);
  readonly serverValidation = signal<string[]>([]);
  private readonly validOnInput = viewChild<ElementRef<HTMLInputElement>>('validOnInput');
  /** The RFQ's invited suppliers for the filter (QUOTATION.VIEW); empty when they cannot load, so only "All" and a linked #ID remain. */
  readonly supplierOptions = signal<QuotationSupplierOption[]>([]);
  supplierId: number | null = null; status = ''; validOn = '';
  private applied: Pick<QuotationQuery, 'supplierId' | 'status' | 'validOn'> = {};
  private listGeneration = 0; private detailGeneration = 0; private supplierOptionsGeneration = 0; private firstLoad = true;
  constructor() {
    const params = this.route.snapshot.queryParamMap;
    const supplier = Number(params.get('supplierId'));
    this.supplierId = Number.isSafeInteger(supplier) && supplier > 0 ? supplier : null;
    const status = params.get('status') ?? '';
    this.status = ['Active', 'Withdrawn', 'Awarded'].includes(status) ? status : '';
    this.validOn = params.get('validOn') ?? '';
    const page = Number(params.get('page'));
    if (Number.isSafeInteger(page) && page > 0) this.page.set(page);
    this.destroyRef.onDestroy(() => { ++this.listGeneration; ++this.detailGeneration; });
    // 報價上下文缺稅率時（舊回應或錯誤回應）視為沒有選項，不中斷頁面。
    effect(() => { for (const rate of this.taxRates() ?? []) this.seenTaxRates.set(rate.id, rate); });
    effect(() => { this.company.current(); untracked(() => {
      this.loadSupplierOptions();
      if (this.firstLoad) { this.firstLoad = false; this.search(false); }
      else {
        ++this.listGeneration; ++this.detailGeneration;
        this.rows.set([]); this.total.set(0); this.detail.set(null); this.rfq.set(null); this.contextError.set(null);
        this.contextTraceId.set(null);
        this.currencies.set([]); this.taxRates.set([]); this.taxRatesFor.set(null); this.seenTaxRates.clear();
        this.editor.set(null); this.editId.set(null); this.editVersion = null; this.editBaseline = ''; this.saving.set(false); this.success.set(null);
        this.search();
      }
    }); });
  }
  canQuote(): boolean { return this.permissions.has('PUR.QUOTATION.QUOTE'); }
  hasUnsavedChanges(): boolean { return !!this.editor() && JSON.stringify(this.editor()) !== this.editBaseline; }
  @HostListener('window:beforeunload', ['$event']) beforeUnload(event: BeforeUnloadEvent): void {
    if (this.hasUnsavedChanges()) event.preventDefault();
  }
  currencyReason(): string | null { return currencyOptionReason(!!this.rfq(), this.currencies().length); }
  taxReason(quoteDate: string): string | null {
    return taxRateOptionReason(quoteDate, this.taxRatesFor(), this.taxRates().length);
  }
  invalid(path: string): boolean { return this.validation().includes(path); }
  fieldErrorKey(path: string, localKey: string): string {
    return this.serverValidation().includes(path) ? 'pur.quotation.serverFieldInvalid' : localKey;
  }
  onDraftChanged(): void { this.validation.set([]); this.serverValidation.set([]); if (!this.conflict()) this.clearError(); }
  onQuoteDateChanged(date: string, clearRate = true): void {
    this.onDraftChanged();
    if (clearRate) this.editor()?.lines.forEach(line => { line.taxRateId = null; });
    this.loadTaxRates(date);
  }
  /** Loads the input rates effective on the quote date without touching validation messages. */
  private loadTaxRates(date: string): void {
    this.taxRatesFor.set(null);
    if (!date || !validRequisitionDate(date)) { this.taxRates.set([]); return; }
    const current = this.listGeneration;
    this.taxRates.set([]);
    this.api.quotationContext(this.rfqId, date).subscribe({ next: context => {
      if (current !== this.listGeneration || this.editor()?.quoteDate !== date) return;
      this.taxRates.set(context.taxRates); this.taxRatesFor.set(date);
    }, error: error => { if (current === this.listGeneration && this.editor()?.quoteDate === date) {
      this.taxRates.set([]); this.showError(error); } } });
  }
  lineNumber(id: number): number { return this.rfq()?.lines.find(x => x.id === id)?.lineNo ?? id; }
  /** RFQ document number for the title; `#id` until a reply that carries it has arrived. */
  rfqLabel(): string {
    return this.rfq()?.documentNo || this.rows().find(x => x.rfqDocumentNo)?.rfqDocumentNo || this.detail()?.rfqDocumentNo || `#${this.rfqId}`;
  }
  /** Supplier code · name saved on the RFQ invitation (from the reply, else the quote context); `#id` when neither has it. */
  supplier(x: Pick<QuotationSummary, 'supplierId' | 'supplierCode' | 'supplierName'>): string {
    if (x.supplierCode) return savedReferenceLabel(x.supplierCode, x.supplierName, x.supplierId);
    const invited = this.rfq()?.invitations.find(i => i.supplierId === x.supplierId);
    return savedReferenceLabel(invited?.supplierCodeSnapshot, invited?.supplierNameSnapshot, x.supplierId);
  }
  /** "line number · item code · name" for a saved revision line; the item part is left out when the line has no item. */
  revisionLine(line: QuotationLine): string {
    const lineNo = line.rfqLineNo ?? this.lineNumber(line.rfqLineId);
    const itemId = line.itemId ?? this.rfq()?.lines.find(x => x.id === line.rfqLineId)?.itemId ?? null;
    return itemId === null ? String(lineNo) : `${lineNo} · ${savedReferenceLabel(line.itemCode, line.itemName, itemId)}`;
  }
  /**
   * Input tax rate code and percent from the quote context's rates; otherwise the tax code saved with the line (readers without
   * QUOTE have no context); `#id` when neither knows the rate.
   */
  taxRateLabel(id: number, savedCode?: string | null): string {
    const rate = this.taxRates().find(x => x.id === id) ?? this.seenTaxRates.get(id);
    return rate ? `${rate.code} (${rate.ratePercent}%)` : savedCode || `#${id}`;
  }
  supplierOptionLabel(option: QuotationSupplierOption): string { return savedReferenceLabel(option.code, option.name, option.supplierId); }
  isInvitedOption(id: number): boolean { return this.supplierOptions().some(x => x.supplierId === id); }
  private loadSupplierOptions(): void {
    const current = ++this.supplierOptionsGeneration;
    this.supplierOptions.set([]);
    this.api.quotationSupplierOptions(this.rfqId).pipe(takeUntilDestroyed(this.destroyRef)).subscribe({
      next: options => { if (current === this.supplierOptionsGeneration) this.supplierOptions.set(Array.isArray(options) ? options : []); },
      error: () => { if (current === this.supplierOptionsGeneration) this.supplierOptions.set([]); } });
  }
  statusKey(status: QuotationStatus): string { return 'pur.quotation.' + status.toLowerCase(); }
  private clearError(): void { this.error.set(null); this.traceId.set(null); }
  private showError(error: unknown): void {
    this.error.set(this.api.errorKey(error)); this.traceId.set(apiErrorTraceId(error));
    this.conflict.set(error instanceof HttpErrorResponse && error.status === 409);
    if (error instanceof HttpErrorResponse && [400, 422].includes(error.status)) {
      const raw = (error.error as { errors?: Record<string, unknown> } | null)?.errors;
      if (raw && typeof raw === 'object') {
        const fields = Object.keys(raw).map(path => path.replace(/lines\[(\d+)\]/i, 'lines.$1')
          .replace(/\.([A-Z])/g, (_, ch: string) => `.${ch.toLowerCase()}`)
          .replace(/^([A-Z])/, (_, ch: string) => ch.toLowerCase()));
        this.serverValidation.set(fields); this.validation.set(fields);
      }
    }
  }
  private updateUrl(): void { void this.router.navigate([], { relativeTo: this.route, replaceUrl: true,
    queryParams: { supplierId: this.applied.supplierId ?? null, status: this.applied.status || null,
      validOn: this.applied.validOn || null, page: this.page() > 1 ? this.page() : null } }); }
  search(resetPage = true): void {
    if (this.validOn && !validRequisitionDate(this.validOn)) {
      this.error.set('pur.quotation.invalidDate'); this.validOnInput()?.nativeElement.focus(); return;
    }
    this.applied = { supplierId: this.supplierId ?? undefined,
      status: this.status as QuotationStatus || undefined, validOn: this.validOn || undefined };
    this.filtered.set(!!(this.applied.supplierId || this.applied.status || this.applied.validOn));
    if (resetPage) this.page.set(1);
    this.updateUrl(); this.load();
  }
  reset(): void { this.supplierId = null; this.status = ''; this.validOn = ''; this.search(); }
  onQuery(query: NzTableQueryParams): void {
    if (query.pageIndex === this.page() && query.pageSize === this.pageSize()) return;
    this.page.set(query.pageIndex); this.pageSize.set(query.pageSize); this.updateUrl(); this.load();
  }
  load(preserveError = false): void {
    const current = ++this.listGeneration; ++this.detailGeneration;
    this.detail.set(null); this.loading.set(true); this.loadFailed.set(false);
    if (!preserveError) this.clearError();
    this.api.listQuotations(this.rfqId, { ...this.applied, page: this.page(), pageSize: this.pageSize() })
      .subscribe({ next: result => { if (current !== this.listGeneration) return;
        this.rows.set(result.items); this.total.set(result.totalCount); this.loading.set(false); },
        error: error => { if (current !== this.listGeneration) return;
          this.rows.set([]); this.total.set(0); this.loadFailed.set(true);
          this.showError(error); this.loading.set(false); } });
    if (this.canQuote()) this.loadRfq(current);
  }
  private loadRfq(current: number): void {
    this.api.quotationContext(this.rfqId).subscribe({ next: context => { if (current === this.listGeneration) {
      this.rfq.set(context.rfq); this.currencies.set(context.currencies);
      this.contextError.set(null); this.contextTraceId.set(null);
      // 編輯中重新載入時保留報價日的稅率，不以預設日期的稅率覆蓋。
      const date = this.editor()?.quoteDate;
      if (date && validRequisitionDate(date)) this.loadTaxRates(date);
      else { this.taxRates.set(context.taxRates); this.taxRatesFor.set(null); } } },
      error: error => { if (current === this.listGeneration) { this.rfq.set(null); this.currencies.set([]);
        this.taxRates.set([]); this.taxRatesFor.set(null); this.contextError.set(error instanceof HttpErrorResponse && error.status === 404
          ? 'pur.quotation.rfqContextUnavailable' : this.api.errorKey(error));
        this.contextTraceId.set(apiErrorTraceId(error)); } } });
  }
  closeDetail(): void { ++this.detailGeneration; this.detail.set(null); }
  view(row: QuotationSummary): void {
    const current = ++this.detailGeneration; this.detail.set(null); this.clearError();
    this.api.getQuotation(this.rfqId, row.id).subscribe({
      next: detail => { if (current === this.detailGeneration) this.detail.set(detail); },
      error: error => { if (current !== this.detailGeneration) return;
        this.showError(error);
        if (error instanceof HttpErrorResponse && error.status === 404) this.load(true);
      }
    });
  }
  startCreate(): void {
    const rfq = this.rfq();
    if (!this.canQuote() || !rfq || rfq.status !== 'Sent' || this.saving()) return;
    this.clearError(); this.validation.set([]); this.serverValidation.set([]); this.success.set(null); this.conflict.set(false);
    this.editId.set(null); this.detail.set(null);
    this.editVersion = null;
    const draft = { supplierId: null, quoteDate: '', validUntil: '', remark: '',
      lines: rfq.lines.map(line => ({ rfqLineId: line.id, unitPrice: '', currencyCode: '', taxRateId: null })) };
    this.editor.set(draft); this.editBaseline = JSON.stringify(draft);
  }
  startRevision(detail: QuotationDetail): void {
    if (!this.canQuote() || this.rfq()?.status !== 'Sent' || detail.status !== 'Active' || detail.isExpired || this.saving()) return;
    const current = detail.revisions.find(x => x.revisionNo === detail.currentRevisionNo);
    if (!current) return;
    this.clearError(); this.validation.set([]); this.serverValidation.set([]); this.success.set(null); this.conflict.set(false);
    this.editId.set(detail.id);
    this.editVersion = detail.version;
    const draft = { supplierId: detail.supplierId, quoteDate: current.quoteDate, validUntil: current.validUntil,
      remark: current.remark ?? '', lines: current.lines.map(line => ({ rfqLineId: line.rfqLineId,
        unitPrice: String(line.unitPrice), currencyCode: line.currencyCode, taxRateId: line.taxRateId })) };
    this.editor.set(draft); this.editBaseline = JSON.stringify(draft);
    this.onQuoteDateChanged(draft.quoteDate, false);
  }
  cancelEdit(): void { if (this.saving()) return;
    if (this.hasUnsavedChanges()) { this.dialogs.confirm({ titleKey: 'common.document.leaveTitle',
      contentKey: 'common.document.leaveContent', okKey: 'common.document.leave', danger: true })
      .subscribe(confirmed => { if (confirmed) this.discardEdit(); }); return; }
    this.discardEdit();
  }
  private discardEdit(): void { this.editor.set(null); this.editId.set(null); this.editVersion = null; this.editBaseline = '';
    this.validation.set([]); this.serverValidation.set([]); this.conflict.set(false); this.clearError(); }
  save(): void {
    const draft = this.editor(); const rfq = this.rfq();
    if (!draft || !rfq || rfq.status !== 'Sent' || !this.canQuote() || this.saving() || this.conflict()) return;
    const errors = quotationFieldErrors(draft);
    if (draft.lines.length !== rfq.lines.length || draft.lines.some(x => !rfq.lines.some(line => line.id === x.rfqLineId)))
      errors.push('lines');
    if (draft.supplierId && !rfq.invitations.some(x => x.supplierId === draft.supplierId)) errors.push('supplierId');
    this.serverValidation.set([]); this.validation.set(errors); this.success.set(null);
    if (errors.length) { this.error.set('pur.quotation.invalidForm'); this.traceId.set(null);
      const first = errors[0]; const index = /lines\.(\d+)/.exec(first)?.[1];
      const selector = index !== undefined ? `[data-testid="pur-quotation-${first.split('.')[2] === 'unitPrice' ? 'price' : first.split('.')[2] === 'currencyCode' ? 'currency' : 'tax'}-${index}"]` :
        `[data-testid="pur-quotation-edit-${({ supplierId: 'supplier', quoteDate: 'date', validUntil: 'until', remark: 'remark' } as Record<string, string>)[first] ?? 'supplier'}"]`;
      document.querySelector<HTMLElement>(selector)?.focus(); return; }
    this.clearError(); this.validation.set([]); this.serverValidation.set([]); this.saving.set(true);
    const generation = this.listGeneration; const id = this.editId(); const version = this.editVersion;
    if (id && !version) { this.saving.set(false); this.error.set('pur.quotation.conflict'); return; }
    const action = id ? this.api.reviseQuotation(this.rfqId, id, version!, draft) : this.api.createQuotation(this.rfqId, draft);
    action.subscribe({ next: saved => { if (generation !== this.listGeneration) return;
      this.saving.set(false); this.editor.set(null); this.editId.set(null); this.editVersion = null; this.editBaseline = '';
      this.success.set(id ? 'pur.quotation.revised' : 'pur.quotation.created');
      this.load(); this.api.getQuotation(this.rfqId, saved.id).subscribe({ next: detail => {
        if (generation + 1 === this.listGeneration) this.detail.set(detail); } });
    }, error: error => { if (generation !== this.listGeneration) return;
      this.saving.set(false); this.showError(error);
      if (error instanceof HttpErrorResponse && [404, 409, 422].includes(error.status)) this.load(true);
    } });
  }
  confirmWithdraw(detail: QuotationDetail): void {
    if (!this.canQuote() || this.rfq()?.status !== 'Sent' || detail.status !== 'Active' || detail.isExpired || this.saving()) return;
    this.dialogs.confirm({ titleKey: 'pur.quotation.confirmWithdraw', contentKey: 'pur.quotation.withdrawExplanation',
      okKey: 'pur.quotation.withdraw', danger: true }).subscribe(confirmed => {
      if (!confirmed || this.saving()) return;
      const generation = this.listGeneration; this.saving.set(true); this.clearError(); this.success.set(null);
      this.api.withdrawQuotation(this.rfqId, detail.id, detail.version).subscribe({ next: saved => {
        if (generation !== this.listGeneration) return;
        this.saving.set(false); this.success.set('pur.quotation.withdrawnSuccess'); this.load();
        this.api.getQuotation(this.rfqId, saved.id).subscribe({ next: latest => {
          if (generation + 1 === this.listGeneration) this.detail.set(latest); } });
      }, error: error => { if (generation !== this.listGeneration) return;
        this.saving.set(false); this.showError(error);
        if (error instanceof HttpErrorResponse && [404, 409, 422].includes(error.status)) this.load(true);
      } });
    });
  }
  reloadAfterConflict(): void { this.dialogs.confirm({ titleKey: 'pur.quotation.reloadConfirm',
    contentKey: 'common.document.leaveContent', okKey: 'pur.quotation.reload', danger: true })
    .subscribe(confirmed => { if (confirmed) { this.discardEdit(); this.load(); } }); }
}
