import { ChangeDetectionStrategy, Component, effect, inject, signal, untracked } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { TranslatePipe } from '@ngx-translate/core';
import { NzButtonModule } from 'ng-zorro-antd/button';
import { NzInputModule } from 'ng-zorro-antd/input';
import { NzTableModule, NzTableQueryParams } from 'ng-zorro-antd/table';
import { apiErrorTraceId } from '../../core/http/api-error';
import { CompanyContextService } from '../../core/company/company-context.service';
import { ApiErrorDisplay } from '../../shared/api-error-display';
import { formatDecimalText, isZeroDecimalText, trimDecimalText } from '../../shared/decimal-text';
import { PurchaseSourceDetail, PurchaseSourceService, PurchaseSourceSummary } from './purchase-source.service';

const POSITIVE_ID = /^[1-9]\d*$/;
/** A positive whole ID that JavaScript can carry without rounding, or null. */
function parseId(text: string): number | null {
  const value = text.trim();
  return POSITIVE_ID.test(value) && Number.isSafeInteger(Number(value)) ? Number(value) : null;
}

/** Interface 6.33: read-only FI purchase payable source trace (WU-FI-003c2). Draft or unmatched PUR invoices never
 * appear: only sources FI committed with their journal and payable. */
@Component({
  selector: 'erp-purchase-source-page',
  imports: [FormsModule, TranslatePipe, NzButtonModule, NzInputModule, NzTableModule, ApiErrorDisplay],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <section class="trace">
      <h1>{{ 'fi.purchaseSource.title' | translate }}</h1>
      <p class="hint">{{ 'fi.purchaseSource.intro' | translate }}</p>
      <form class="filters" (ngSubmit)="search()" data-testid="fi-psource-filters">
        <label>{{ 'fi.purchaseSource.supplierId' | translate }}
          <input nz-input name="supplierId" type="text" inputmode="numeric" autocomplete="off" spellcheck="false"
            [(ngModel)]="supplierId" data-testid="fi-psource-supplier" /></label>
        <label>{{ 'fi.purchaseSource.invoiceId' | translate }}
          <input nz-input name="invoiceId" type="text" inputmode="numeric" autocomplete="off" spellcheck="false"
            [(ngModel)]="invoiceId" data-testid="fi-psource-invoice" /></label>
        <label>{{ 'fi.purchaseSource.from' | translate }} <input name="from" type="date" [(ngModel)]="from" data-testid="fi-psource-from" /></label>
        <label>{{ 'fi.purchaseSource.to' | translate }} <input name="to" type="date" [(ngModel)]="to" data-testid="fi-psource-to" /></label>
        <label class="check"><input name="openOnly" type="checkbox" [(ngModel)]="openOnly" data-testid="fi-psource-open-only" />
          {{ 'fi.purchaseSource.openOnly' | translate }}</label>
        <button nz-button nzType="primary" type="submit" data-testid="fi-psource-search">{{ 'fi.purchaseSource.search' | translate }}</button>
        <button nz-button type="button" (click)="reset()" data-testid="fi-psource-reset">{{ 'fi.purchaseSource.reset' | translate }}</button>
      </form>
      <form class="lookup" (ngSubmit)="lookup()" data-testid="fi-psource-lookup">
        <label for="fi-psource-lookup-id">{{ 'fi.purchaseSource.keyLookup' | translate }}</label>
        <input nz-input id="fi-psource-lookup-id" name="lookupId" type="text" inputmode="numeric" autocomplete="off" spellcheck="false"
          [(ngModel)]="lookupId" data-testid="fi-psource-lookup-id" />
        <button nz-button type="submit" data-testid="fi-psource-lookup-button">{{ 'fi.purchaseSource.findKey' | translate }}</button>
      </form>
      @if (validation()) { <p role="alert" class="validation" data-testid="fi-psource-validation">{{ validation()! | translate }}</p> }
      @if (error()) {
        <erp-api-error-display [messageKey]="error()!" [traceId]="traceId()" data-testid="fi-psource-error" />
        <button nz-button type="button" class="retry" (click)="retry()" data-testid="fi-psource-retry">{{ 'fi.purchaseSource.retry' | translate }}</button>
      }
      <div class="table-wrap">
        <nz-table #table [nzData]="rows()" [nzLoading]="loading()" [nzFrontPagination]="false" [nzTotal]="total()"
          [nzPageIndex]="page()" [nzPageSize]="pageSize()" [nzShowSizeChanger]="true" (nzQueryParams)="onQuery($event)"
          [nzNoResult]="(failed() ? 'fi.purchaseSource.loadFailed' : filtered() ? 'fi.purchaseSource.noResults' : 'fi.purchaseSource.empty') | translate"
          data-testid="fi-psource-table">
          <thead><tr>
            <th nzColumnKey="id" [nzSortFn]="true">{{ 'fi.purchaseSource.fiId' | translate }}</th>
            <th>{{ 'fi.purchaseSource.invoiceId' | translate }}</th>
            <th>{{ 'fi.purchaseSource.supplierId' | translate }}</th>
            <th nzColumnKey="businessDate" [nzSortFn]="true" nzSortOrder="descend">{{ 'fi.purchaseSource.date' | translate }}</th>
            <th class="num">{{ 'fi.purchaseSource.gross' | translate }}</th>
            <th class="num">{{ 'fi.purchaseSource.baseGross' | translate }}</th>
            <th>{{ 'fi.purchaseSource.payable' | translate }}</th>
            <th class="num">{{ 'fi.purchaseSource.openBase' | translate }}</th>
            <th>{{ 'fi.purchaseSource.journal' | translate }}</th>
          </tr></thead>
          <tbody>@for (row of table.data; track row.id) {
            <tr [attr.data-testid]="'fi-psource-row-' + row.id">
              <td><button nz-button nzType="link" type="button" (click)="view(row.id)" [attr.data-testid]="'fi-psource-view-' + row.id">#{{ row.id }}</button></td>
              <td>#{{ row.sourceId }}</td><td>#{{ row.supplierId }}</td><td>{{ row.businessDate }}</td>
              <td class="num">{{ money(row.grossAmount) }}&nbsp;{{ row.currency }}</td>
              <td class="num">{{ money(row.baseGrossAmount) }}&nbsp;{{ row.baseCurrency }}</td>
              <td>@if (row.payableId === null) { <span class="warn">{{ 'fi.purchaseSource.payableMissing' | translate }}</span> }
                @else { #{{ row.payableId }} }</td>
              <td class="num">{{ row.openBaseAmount === null ? '—' : money(row.openBaseAmount) + ' ' + row.baseCurrency }}</td>
              <td>#{{ row.glJournalId }}</td>
            </tr>
          }</tbody>
        </nz-table>
      </div>
      @if (detail(); as d) {
        <section class="detail" data-testid="fi-psource-detail" [attr.aria-label]="'fi.purchaseSource.detailTitle' | translate: { id: d.source.sourceId }">
          <header><h2>{{ 'fi.purchaseSource.detailTitle' | translate: { id: d.source.sourceId } }}</h2>
            <span class="tag" [class.settled]="settled(d)" data-testid="fi-psource-state">{{ (settled(d) ? 'fi.purchaseSource.settled' : 'fi.purchaseSource.open') | translate }}</span>
            <button nz-button type="button" (click)="detail.set(null)">{{ 'fi.purchaseSource.close' | translate }}</button></header>
          <dl>
            <dt>{{ 'fi.purchaseSource.fiId' | translate }}</dt><dd>#{{ d.source.id }}</dd>
            <dt>{{ 'fi.purchaseSource.version' | translate }}</dt><dd>{{ d.source.sourceVersion }}</dd>
            <dt>{{ 'fi.purchaseSource.supplierId' | translate }}</dt><dd>#{{ d.source.supplierId }}</dd>
            <dt>{{ 'fi.purchaseSource.date' | translate }}</dt><dd>{{ d.source.businessDate }}</dd>
            <dt>{{ 'fi.purchaseSource.net' | translate }}</dt><dd>{{ money(d.netAmount) }}&nbsp;{{ d.source.currency }}</dd>
            <dt>{{ 'fi.purchaseSource.tax' | translate }}</dt><dd>{{ money(d.taxAmount) }}&nbsp;{{ d.source.currency }}</dd>
            <dt>{{ 'fi.purchaseSource.gross' | translate }}</dt><dd data-testid="fi-psource-gross">{{ money(d.source.grossAmount) }}&nbsp;{{ d.source.currency }}</dd>
            <dt>{{ 'fi.purchaseSource.exchangeRate' | translate }}</dt><dd>{{ trimDecimalText(d.exchangeRate) }}</dd>
            <dt>{{ 'fi.purchaseSource.baseNet' | translate }}</dt><dd>{{ money(d.baseNetAmount) }}&nbsp;{{ d.source.baseCurrency }}</dd>
            <dt>{{ 'fi.purchaseSource.baseTax' | translate }}</dt><dd>{{ money(d.baseTaxAmount) }}&nbsp;{{ d.source.baseCurrency }}</dd>
            <dt>{{ 'fi.purchaseSource.baseGross' | translate }}</dt><dd>{{ money(d.source.baseGrossAmount) }}&nbsp;{{ d.source.baseCurrency }}</dd>
            <dt>{{ 'fi.purchaseSource.journal' | translate }}</dt><dd data-testid="fi-psource-journal">#{{ d.source.glJournalId }}</dd>
          </dl>
          <h3>{{ 'fi.purchaseSource.payableSection' | translate }}</h3>
          <dl data-testid="fi-psource-payable">
            <dt>{{ 'fi.purchaseSource.payable' | translate }}</dt><dd>#{{ d.payable.id }}</dd>
            <dt>{{ 'fi.purchaseSource.postingDate' | translate }}</dt><dd>{{ d.payable.postingDate }}</dd>
            <dt>{{ 'fi.purchaseSource.original' | translate }}</dt><dd>{{ money(d.payable.originalAmount) }}&nbsp;{{ d.source.currency }}</dd>
            <dt>{{ 'fi.purchaseSource.openAmount' | translate }}</dt><dd data-testid="fi-psource-open">{{ money(d.payable.openAmount) }}&nbsp;{{ d.source.currency }}</dd>
            <dt>{{ 'fi.purchaseSource.originalBase' | translate }}</dt><dd>{{ money(d.payable.originalBaseAmount) }}&nbsp;{{ d.source.baseCurrency }}</dd>
            <dt>{{ 'fi.purchaseSource.openBase' | translate }}</dt><dd data-testid="fi-psource-open-base">{{ money(d.payable.openBaseAmount) }}&nbsp;{{ d.source.baseCurrency }}</dd>
          </dl>
        </section>
      }
    </section>`,
  styles: `:host{display:block;min-width:0}.trace{display:grid;gap:16px;min-width:0;color:var(--erp-color-text)}h1,h2,h3,p{margin:0}h1{font-size:20px}h2{font-size:17px}h3{font-size:15px}.hint{color:var(--erp-color-text-secondary)}.filters,.lookup,header{display:flex;gap:8px;align-items:center;flex-wrap:wrap}.filters label{display:flex;gap:4px;align-items:center}.filters input[type=text],.lookup input{width:130px}.filters input[type=date]{width:145px}input[type=date]{background:var(--erp-color-bg-container);color:var(--erp-color-text);border:1px solid var(--erp-color-border);border-radius:4px;padding:4px}input[type=checkbox]{accent-color:var(--erp-color-primary)}.retry{justify-self:start}.validation,.warn{color:var(--erp-color-error-text)}.table-wrap{overflow-x:auto;min-width:0}.num{text-align:right;white-space:nowrap;font-variant-numeric:tabular-nums}.detail{display:grid;gap:12px;padding:16px;border:1px solid var(--erp-color-border);border-radius:8px;background:var(--erp-color-bg-container)}.detail header h2{flex:1}.tag{padding:1px 8px;border-radius:4px;border:1px solid var(--erp-color-border);color:var(--erp-color-text)}.tag.settled{color:var(--erp-color-text-secondary)}.detail dl{display:grid;grid-template-columns:minmax(125px,180px) 1fr;gap:7px;margin:0}.detail dt{font-weight:600}.detail dd{margin:0;overflow-wrap:anywhere;font-variant-numeric:tabular-nums}button:focus-visible,input:focus-visible{outline:2px solid var(--erp-color-primary);outline-offset:2px}@media(max-width:600px){.detail dl{grid-template-columns:1fr}}`,
})
export class PurchaseSourcePage {
  private readonly api = inject(PurchaseSourceService);
  private readonly company = inject(CompanyContextService);
  readonly rows = signal<PurchaseSourceSummary[]>([]);
  readonly detail = signal<PurchaseSourceDetail | null>(null);
  readonly page = signal(1); readonly pageSize = signal(20); readonly total = signal(0);
  readonly loading = signal(false); readonly failed = signal(false); readonly filtered = signal(false);
  readonly error = signal<string | null>(null); readonly traceId = signal<string | null>(null);
  readonly validation = signal<string | null>(null);
  supplierId = ''; invoiceId = ''; from = ''; to = ''; openOnly = false; lookupId = '';
  private sort = '-businessDate'; private generation = 0; private detailGeneration = 0;
  private lastRead: (() => void) | null = null;

  constructor() {
    effect(() => { this.company.current(); untracked(() => { this.lookupId = ''; this.detail.set(null); this.reset(); }); });
  }
  money(value: string): string { return formatDecimalText(value, 'en-US'); }
  readonly trimDecimalText = trimDecimalText;
  settled(d: PurchaseSourceDetail): boolean { return isZeroDecimalText(d.payable.openBaseAmount); }
  reset(): void { this.supplierId = ''; this.invoiceId = ''; this.from = ''; this.to = ''; this.openOnly = false; this.search(); }
  search(): void {
    this.validation.set(null);
    if (this.supplierId.trim() && parseId(this.supplierId) === null) this.validation.set('fi.purchaseSource.supplierInvalid');
    else if (this.invoiceId.trim() && parseId(this.invoiceId) === null) this.validation.set('fi.purchaseSource.keyInvalid');
    else if (this.from && this.to && this.from > this.to) this.validation.set('fi.purchaseSource.rangeInvalid');
    if (this.validation()) return;
    this.filtered.set(!!(this.supplierId.trim() || this.invoiceId.trim() || this.from || this.to || this.openOnly));
    this.page.set(1); ++this.detailGeneration; this.detail.set(null); this.load();
  }
  onQuery(query: NzTableQueryParams): void {
    const sorted = query.sort.find(x => x.value);
    const sort = sorted ? (sorted.value === 'descend' ? '-' : '') + sorted.key : '-businessDate';
    if (query.pageIndex === this.page() && query.pageSize === this.pageSize() && sort === this.sort) return;
    this.page.set(query.pageIndex); this.pageSize.set(query.pageSize); this.sort = sort;
    ++this.detailGeneration; this.detail.set(null); this.load();
  }
  load(): void {
    const current = ++this.generation; this.loading.set(true); this.failed.set(false); this.error.set(null);
    this.lastRead = () => this.load();
    this.api.list({ page: this.page(), pageSize: this.pageSize(), supplierId: parseId(this.supplierId) ?? undefined,
      sourceId: parseId(this.invoiceId) ?? undefined, from: this.from, to: this.to, openOnly: this.openOnly, sort: this.sort }).subscribe({
      next: result => { if (current !== this.generation) return; this.rows.set(result.items); this.total.set(result.totalCount); this.loading.set(false); },
      error: e => { if (current !== this.generation) return; this.rows.set([]); this.total.set(0); this.loading.set(false);
        this.failed.set(true); this.fail(e); },
    });
  }
  view(id: number): void { this.openDetail(() => this.view(id), this.api.get(id)); }
  lookup(): void {
    this.validation.set(null);
    const id = parseId(this.lookupId);
    if (id === null) { this.validation.set('fi.purchaseSource.keyInvalid'); return; }
    this.openKey(id);
  }
  openKey(invoiceId: number): void { this.openDetail(() => this.openKey(invoiceId), this.api.byInvoice(invoiceId)); }
  retry(): void { this.lastRead?.(); }
  private openDetail(again: () => void, read: ReturnType<PurchaseSourceService['get']>): void {
    const current = ++this.detailGeneration; this.detail.set(null); this.error.set(null); this.lastRead = again;
    read.subscribe({ next: result => { if (current === this.detailGeneration) this.detail.set(result); },
      error: e => { if (current === this.detailGeneration) { this.detail.set(null); this.fail(e); } } });
  }
  private fail(error: unknown): void { this.error.set(this.api.errorKey(error)); this.traceId.set(apiErrorTraceId(error)); }
}
