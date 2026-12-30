import { ChangeDetectionStrategy, Component, ElementRef, effect, inject, signal, untracked, viewChild } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, ParamMap, Router } from '@angular/router';
import { TranslatePipe } from '@ngx-translate/core';
import { NzAlertModule } from 'ng-zorro-antd/alert';
import { NzButtonModule } from 'ng-zorro-antd/button';
import { NzTableModule, NzTableQueryParams } from 'ng-zorro-antd/table';
import { forkJoin, map, Observable, of, skip, switchMap } from 'rxjs';
import { PermissionService } from '../../core/auth/permission.service';
import { DocumentPrintService } from '../../shared/printing/document-print.service';
import { CompanyContextService } from '../../core/company/company-context.service';
import { apiErrorTraceId } from '../../core/http/api-error';
import { fetchAllPages, OPTION_PAGE_SIZE } from '../../shared/list-page/fetch-all-pages';
import { PAGE_SIZE_OPTIONS, PagedResult } from '../../shared/list-page/table-query';
import { Item, ItemService } from '../md/item.service';
import { StorageLocation, Warehouse, WarehouseService } from '../md/warehouse.service';
import { BalanceRow, MovementRow, StockFilters, StockQueryService, stockCsvCell } from './stock-query.service';

type Tab = 'balances' | 'movements';

@Component({
  selector: 'erp-stock-query-page',
  imports: [FormsModule, TranslatePipe, NzAlertModule, NzButtonModule, NzTableModule],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <section class="stock-query" data-testid="inv-stock-query"><h1>{{ 'inv.query.title' | translate }}</h1>
      <nav aria-label="Stock query">
        @if (canBalances()) { <button nz-button [nzType]="tab() === 'balances' ? 'primary' : 'default'" (click)="selectTab('balances')" data-testid="inv-query-balances">{{ 'inv.query.balances' | translate }}</button> }
        @if (canMovements()) { <button nz-button [nzType]="tab() === 'movements' ? 'primary' : 'default'" (click)="selectTab('movements')" data-testid="inv-query-movements">{{ 'inv.query.movements' | translate }}</button> }
      </nav>
      <div class="filters">
        <select [(ngModel)]="itemId" [attr.aria-label]="'inv.query.item' | translate" data-testid="inv-query-item"><option [ngValue]="null">{{ 'inv.query.allItems' | translate }}</option>@for (item of items(); track item.id) { <option [ngValue]="item.id">{{ item.code }} · {{ item.name }}</option> }</select>
        <select [(ngModel)]="warehouseId" (ngModelChange)="onWarehouseChange()" [attr.aria-label]="'inv.query.warehouse' | translate" data-testid="inv-query-warehouse"><option [ngValue]="null">{{ 'inv.query.allWarehouses' | translate }}</option>@for (warehouse of warehouses(); track warehouse.id) { <option [ngValue]="warehouse.id">{{ warehouse.code }} · {{ warehouse.name }}</option> }</select>
        <select [(ngModel)]="locationId" [disabled]="!warehouseId" [attr.aria-label]="'inv.query.location' | translate" [attr.title]="!warehouseId ? ('inv.query.chooseWarehouse' | translate) : null"><option [ngValue]="null">{{ 'inv.query.allLocations' | translate }}</option>@for (location of locations(); track location.id) { <option [ngValue]="location.id">{{ location.code }} · {{ location.name }}</option> }</select>
        @if (tab() === 'movements') {
          <input type="date" [(ngModel)]="from" [attr.aria-label]="'inv.query.from' | translate" />
          <span class="date-filter"><input #toInput type="date" [(ngModel)]="to" [attr.aria-label]="'inv.query.to' | translate"
            [attr.aria-invalid]="invalidDates() ? 'true' : null" [attr.aria-describedby]="invalidDates() ? 'inv-query-date-error' : null" />
            @if (invalidDates()) { <span id="inv-query-date-error" class="field-error">{{ 'inv.query.invalidDates' | translate }}</span> }</span>
          <select [(ngModel)]="direction" [attr.aria-label]="'inv.query.direction' | translate"><option value="">{{ 'inv.query.allDirections' | translate }}</option><option value="In">{{ 'inv.query.in' | translate }}</option><option value="Out">{{ 'inv.query.out' | translate }}</option></select>
        }
        <button nz-button (click)="search()" data-testid="inv-query-search">{{ 'inv.query.search' | translate }}</button>
        <button nz-button (click)="print()" [disabled]="exporting()">{{ 'inv.query.print' | translate }}</button>
        <button nz-button (click)="exportCsv()" [disabled]="exporting()" data-testid="inv-query-export">{{ 'inv.query.export' | translate }}</button>
      </div>
      @if (error()) { <nz-alert nzType="error" nzShowIcon [nzMessage]="error()! | translate" [nzDescription]="errorTraceId()" /> }
      <nz-table #table [nzData]="rows()" [nzLoading]="loading()" [nzFrontPagination]="false" [nzTotal]="total()"
        [nzPageIndex]="page()" [nzPageSize]="pageSize()" (nzQueryParams)="onQuery($event)" [nzNoResult]="emptyKey() | translate" data-testid="inv-query-table">
        <thead><tr><th>{{ 'inv.query.item' | translate }}</th><th>{{ 'inv.query.warehouse' | translate }}</th><th>{{ 'inv.query.location' | translate }}</th>
          @if (tab() === 'movements') { <th>{{ 'inv.query.date' | translate }}</th><th>{{ 'inv.query.source' | translate }}</th><th>{{ 'inv.query.direction' | translate }}</th> }
          <th>{{ 'inv.query.quantity' | translate }}</th>@if (tab() === 'movements') { <th>{{ 'inv.query.unitCost' | translate }}</th> }</tr></thead>
        <tbody>@for (row of table.data; track tab() === 'balances' ? row.itemId + '-' + row.warehouseId + '-' + row.locationId : movement(row).id) {
          <tr><td>{{ itemName(row.itemId) }}</td><td>{{ warehouseName(row.warehouseId) }}</td><td>{{ locationName(row.warehouseId, row.locationId) }}</td>
          @if (tab() === 'movements') { <td>{{ movement(row).businessDate }}</td><td>{{ movement(row).sourceType }} #{{ movement(row).sourceId }}/{{ movement(row).sourceLineNo }}</td><td>{{ directionKey(movement(row).direction) | translate }}</td> }
          <td>{{ row.quantity }}</td>@if (tab() === 'movements') { <td>{{ movement(row).unitCost ?? '—' }}</td> }</tr>
        }</tbody>
      </nz-table>
      @if (printRows(); as printable) { <section class="print-sheet"><h2>{{ titleKey() | translate }}</h2><table><thead><tr><th>{{ 'inv.query.item' | translate }}</th><th>{{ 'inv.query.warehouse' | translate }}</th><th>{{ 'inv.query.location' | translate }}</th><th>{{ 'inv.query.date' | translate }}</th><th>{{ 'inv.query.source' | translate }}</th><th>{{ 'inv.query.direction' | translate }}</th><th>{{ 'inv.query.quantity' | translate }}</th></tr></thead><tbody>@for (row of printable; track $index) { <tr><td>{{ itemName(row.itemId) }}</td><td>{{ warehouseName(row.warehouseId) }}</td><td>{{ locationName(row.warehouseId, row.locationId) }}</td><td>{{ isMovement(row) ? row.businessDate : '' }}</td><td>{{ isMovement(row) ? row.sourceType + ' #' + row.sourceId : '' }}</td><td>{{ isMovement(row) ? (directionKey(row.direction) | translate) : '' }}</td><td>{{ row.quantity }}</td></tr> }</tbody></table></section> }
    </section>
  `,
  styles: `.stock-query{display:grid;gap:16px;color:var(--erp-color-text)}h1{font-size:20px;margin:0}nav,.filters{display:flex;gap:8px;flex-wrap:wrap;align-items:flex-start}select,input{min-width:130px}.date-filter{display:grid;gap:2px}.field-error{color:var(--erp-color-error-text);font-size:12px}.print-sheet{display:none}@media print{.stock-query>h1,nav,.filters,nz-table,nz-alert{display:none!important}.print-sheet{display:block}.print-sheet table{width:100%;border-collapse:collapse}.print-sheet td,.print-sheet th{border:1px solid #777;padding:4px}}`,
})
export class StockQueryPage {
  private readonly api = inject(StockQueryService);
  private readonly itemApi = inject(ItemService);
  private readonly warehouseApi = inject(WarehouseService);
  private readonly permissions = inject(PermissionService);
  private readonly printer = inject(DocumentPrintService);
  private readonly company = inject(CompanyContextService);
  private readonly route = inject(ActivatedRoute, { optional: true });
  private readonly router = inject(Router, { optional: true });
  private readonly toInput = viewChild<ElementRef<HTMLInputElement>>('toInput');
  readonly canBalances = () => this.permissions.has('INV.INVENTORY.VIEW');
  readonly canMovements = () => this.permissions.has('INV.MOVEMENT.VIEW');
  readonly tab = signal<Tab>(this.canBalances() ? 'balances' : 'movements');
  readonly rows = signal<(BalanceRow | MovementRow)[]>([]);
  readonly printRows = signal<(BalanceRow | MovementRow)[] | null>(null);
  readonly items = signal<Item[]>([]);
  readonly warehouses = signal<Warehouse[]>([]);
  readonly locations = signal<StorageLocation[]>([]);
  readonly locationMap = signal<Record<number, StorageLocation[]>>({});
  readonly page = signal(1); readonly pageSize = signal(20); readonly total = signal(0);
  readonly loading = signal(false); readonly exporting = signal(false); readonly error = signal<string | null>(null);
  readonly errorTraceId = signal<string | null>(null);
  readonly requestFailed = signal(false);
  readonly invalidDates = signal(false);
  readonly hasFilters = signal(false);
  itemId: number | null = null; warehouseId: number | null = null; locationId: number | null = null;
  from = ''; to = ''; direction = '';
  private generation = 0;

  constructor() {
    // 5.1 篩選、分頁與頁籤同步 URL（WU-INV-QRY-URL）：分享連結或上一頁可重現查詢狀態。
    if (this.route && this.router) {
      this.applyUrl(this.route.snapshot.queryParamMap);
      this.route.queryParamMap.pipe(skip(1), takeUntilDestroyed()).subscribe(params => { if (this.applyUrl(params)) this.load(true); });
    }
    let companyInitialized = false;
    effect(() => { this.company.current(); untracked(() => {
      if (companyInitialized) { this.itemId = null; this.warehouseId = null; this.locationId = null; this.page.set(1); }
      this.items.set([]); this.warehouses.set([]); this.locations.set([]); this.locationMap.set({}); this.loadNames();
      if (this.warehouseId) this.loadLocations(this.warehouseId);
      companyInitialized = true; this.load(true); }); });
  }
  /** 由 URL 套用查詢狀態；無效值退回預設。回傳是否與目前狀態不同。 */
  private applyUrl(params: ParamMap): boolean {
    const id = (value: string | null): number | null => value && /^[1-9]\d*$/.test(value) && Number.isSafeInteger(Number(value)) ? Number(value) : null;
    // Date.parse 會把 2026-02-30 進位成 3 月 2 日，須轉回比對才可排除不存在的日期。
    const date = (value: string | null): string => value && /^\d{4}-\d{2}-\d{2}$/.test(value) && !Number.isNaN(Date.parse(value))
      && new Date(value).toISOString().startsWith(value) ? value : '';
    const requested = params.get('tab');
    const tab: Tab = requested === 'movements' && this.canMovements() || requested === 'balances' && this.canBalances()
      ? requested : this.canBalances() ? 'balances' : 'movements';
    const size = id(params.get('pageSize')) ?? 20;
    const pageSize = PAGE_SIZE_OPTIONS.some(option => option === size) ? size : 20;
    const page = id(params.get('page')) ?? 1;
    const itemId = id(params.get('itemId')); const warehouseId = id(params.get('warehouseId'));
    const locationId = warehouseId ? id(params.get('locationId')) : null;
    let from = tab === 'movements' ? date(params.get('from')) : ''; let to = tab === 'movements' ? date(params.get('to')) : '';
    if (from && to && from > to) { from = ''; to = ''; }
    const requestedDirection = params.get('direction');
    const direction = tab === 'movements' && (requestedDirection === 'In' || requestedDirection === 'Out') ? requestedDirection : '';
    const state = this.urlState();
    const changed = tab !== this.tab() || page !== this.page() || pageSize !== this.pageSize() || itemId !== this.itemId || warehouseId !== this.warehouseId
      || locationId !== this.locationId || from !== state.from || to !== state.to || direction !== state.direction;
    const warehouseChanged = warehouseId !== this.warehouseId;
    this.tab.set(tab); this.page.set(page); this.pageSize.set(pageSize);
    this.itemId = itemId; this.warehouseId = warehouseId; this.locationId = locationId; this.from = from; this.to = to; this.direction = direction;
    if (warehouseChanged) { this.locations.set([]); if (warehouseId) this.loadLocations(warehouseId); }
    if (changed) this.printRows.set(null);
    return changed;
  }
  /** 目前生效的查詢狀態；日期與方向只屬異動頁籤。 */
  private urlState(): { from: string; to: string; direction: string } {
    return this.tab() === 'movements' ? { from: this.from, to: this.to, direction: this.direction } : { from: '', to: '', direction: '' };
  }
  private syncUrl(replaceUrl: boolean): void {
    if (!this.route || !this.router) return;
    const state = this.urlState();
    const queryParams: Record<string, string | number | null> = { tab: this.tab() === 'balances' ? null : this.tab(),
      itemId: this.itemId, warehouseId: this.warehouseId, locationId: this.warehouseId ? this.locationId : null,
      from: state.from || null, to: state.to || null, direction: state.direction || null,
      page: this.page() === 1 ? null : this.page(), pageSize: this.pageSize() === 20 ? null : this.pageSize() };
    const current = this.route.snapshot.queryParamMap;
    if (Object.entries(queryParams).every(([key, value]) => current.get(key) === (value === null ? null : String(value)))) return;
    void this.router.navigate([], { relativeTo: this.route, queryParams, queryParamsHandling: 'merge', replaceUrl });
  }
  titleKey(): string { return this.tab() === 'balances' ? 'inv.query.balances' : 'inv.query.movements'; }
  emptyKey(): string { return this.requestFailed() ? 'inv.query.loadFailed' : this.hasFilters() ? 'inv.query.noResults' : 'inv.query.empty'; }
  directionKey(direction: 'In' | 'Out'): string { return direction === 'In' ? 'inv.query.in' : 'inv.query.out'; }
  isMovement(row: BalanceRow | MovementRow): row is MovementRow { return 'sourceType' in row; }
  movement(row: BalanceRow | MovementRow): MovementRow { return row as MovementRow; }
  itemName(id: number): string { const value = this.items().find(x => x.id === id); return value ? `${value.code} · ${value.name}` : String(id); }
  warehouseName(id: number): string { const value = this.warehouses().find(x => x.id === id); return value ? `${value.code} · ${value.name}` : String(id); }
  locationName(warehouseId: number, locationId: number | null): string {
    if (!locationId) return '—'; const value = this.locationMap()[warehouseId]?.find(x => x.id === locationId);
    return value ? `${value.code} · ${value.name}` : String(locationId);
  }
  private loadNames(): void {
    forkJoin({ items: fetchAllPages(page => this.itemApi.list({ page, pageSize: OPTION_PAGE_SIZE })),
      warehouses: fetchAllPages(page => this.warehouseApi.list({ page, pageSize: OPTION_PAGE_SIZE })) }).subscribe({
      next: names => { this.items.set(names.items); this.warehouses.set(names.warehouses); },
      error: e => this.showError(e),
    });
  }
  onWarehouseChange(): void { this.locationId = null; this.locations.set([]); if (this.warehouseId) this.loadLocations(this.warehouseId); }
  private loadLocations(id: number): void {
    if (this.locationMap()[id]) { if (this.warehouseId === id) this.locations.set(this.locationMap()[id]); return; }
    fetchAllPages(page => this.warehouseApi.listLocations(id, { page, pageSize: OPTION_PAGE_SIZE })).subscribe({
      next: rows => { this.locationMap.update(map => ({ ...map, [id]: rows })); if (this.warehouseId === id) this.locations.set(rows); },
      error: e => this.showError(e),
    });
  }
  private loadRowLocations(rows: (BalanceRow | MovementRow)[]): void {
    for (const id of new Set(rows.filter(x => x.locationId).map(x => x.warehouseId))) this.loadLocations(id);
  }
  selectTab(tab: Tab): void { if (tab === 'balances' && !this.canBalances() || tab === 'movements' && !this.canMovements()) return;
    if (tab === 'movements' && this.refuseInvertedDates()) return;
    this.tab.set(tab); this.page.set(1); this.printRows.set(null); this.load(); }
  onQuery(query: NzTableQueryParams): void { if (query.pageIndex !== this.page() || query.pageSize !== this.pageSize()) {
    const previous = { page: this.page(), pageSize: this.pageSize() };
    this.page.set(query.pageIndex); this.pageSize.set(query.pageSize);
    if (this.tab() === 'movements' && this.refuseInvertedDates()) {
      // 分頁器已自行換頁，等它收到新值後再還原，才會重新顯示原來的頁碼。
      setTimeout(() => { this.page.set(previous.page); this.pageSize.set(previous.pageSize); });
      return;
    }
    this.load(); } }
  /** 起始日晚於截止日時提示並聚焦，不查詢也不寫入 URL。 */
  private refuseInvertedDates(): boolean {
    if (!this.from || !this.to || this.from <= this.to) return false;
    this.invalidDates.set(true); this.error.set('inv.query.invalidDates'); this.errorTraceId.set(null); this.toInput()?.nativeElement.focus();
    return true;
  }
  search(): void { if (this.tab() === 'movements' && this.refuseInvertedDates()) return;
    this.invalidDates.set(false);
    this.page.set(1); this.load(); }
  private filters(page: number, pageSize: number): StockFilters { return { page, pageSize,
    itemId: this.itemId ?? undefined, warehouseId: this.warehouseId ?? undefined, locationId: this.locationId ?? undefined,
    from: this.from || undefined, to: this.to || undefined, direction: (this.direction || undefined) as 'In' | 'Out' | undefined }; }
  private request(tab: Tab, page: number, size: number): Observable<PagedResult<BalanceRow | MovementRow>> {
    return tab === 'balances' ? this.api.balances(this.filters(page, size)) : this.api.movements(this.filters(page, size));
  }
  /** 以目前篩選載入並同步 URL；replaceUrl=false 時新增瀏覽紀錄，讓上一頁回到前一個查詢。 */
  load(replaceUrl = false): void { this.syncUrl(replaceUrl); const generation = ++this.generation; const tab = this.tab(); this.loading.set(true); this.error.set(null); this.errorTraceId.set(null); this.requestFailed.set(false); this.invalidDates.set(false);
    this.hasFilters.set(!!(this.itemId || this.warehouseId || this.locationId || tab === 'movements' && (this.from || this.to || this.direction)));
    this.request(tab, this.page(), this.pageSize()).subscribe({ next: result => {
      if (generation !== this.generation) return; this.rows.set(result.items); this.total.set(result.totalCount); this.loading.set(false); this.loadRowLocations(result.items);
    }, error: e => { if (generation === this.generation) { this.showError(e); this.requestFailed.set(true);
      this.rows.set([]); this.total.set(0); this.loading.set(false); } } }); }
  private allRows(): Observable<(BalanceRow | MovementRow)[]> { const tab = this.tab();
    const filters = this.filters(1, OPTION_PAGE_SIZE);
    return fetchAllPages(page => tab === 'balances' ? this.api.balances({ ...filters, page }) : this.api.movements({ ...filters, page })); }
  private snapshot(): Observable<(BalanceRow | MovementRow)[]> {
    return forkJoin({ rows: this.allRows(),
      items: fetchAllPages(page => this.itemApi.list({ page, pageSize: OPTION_PAGE_SIZE })),
      warehouses: fetchAllPages(page => this.warehouseApi.list({ page, pageSize: OPTION_PAGE_SIZE })) }).pipe(
      switchMap(({ rows, items, warehouses }) => {
        const ids = [...new Set(rows.filter(row => row.locationId).map(row => row.warehouseId))];
        const locations = ids.length ? forkJoin(ids.map(id => fetchAllPages(page => this.warehouseApi.listLocations(id, { page, pageSize: OPTION_PAGE_SIZE })))) : of([] as StorageLocation[][]);
        return locations.pipe(map(groups => ({ rows, items, warehouses, ids, groups })));
      }),
      map(({ rows, items, warehouses, ids, groups }) => {
        this.items.set(items); this.warehouses.set(warehouses);
        this.locationMap.set(Object.fromEntries(ids.map((id, index) => [id, groups[index]])));
        return rows;
      }),
    );
  }
  print(): void { if (this.exporting()) return; this.exporting.set(true); this.error.set(null);
    this.snapshot().subscribe({ next: rows => { this.printRows.set(rows);
      this.printer.print({ isCurrent: () => this.printRows() === rows, done: () => this.exporting.set(false) });
    }, error: e => { this.showError(e); this.exporting.set(false); } }); }
  exportCsv(): void { if (this.exporting()) return; this.exporting.set(true); this.error.set(null);
    const tab = this.tab(); this.snapshot().subscribe({ next: rows => {
      const header = ['Item', 'Warehouse', 'Location', 'Quantity'];
      if (tab === 'movements') header.push('Business Date', 'Source Type', 'Source ID', 'Source Line', 'Direction', 'Unit Cost');
      const data = [header, ...rows.map(row => { const base: (string | number | null)[] = [this.itemName(row.itemId), this.warehouseName(row.warehouseId), this.locationName(row.warehouseId, row.locationId), row.quantity];
        if (this.isMovement(row)) base.push(row.businessDate, row.sourceType, row.sourceId, row.sourceLineNo, row.direction, row.unitCost);
        return base; })];
      const blob = new Blob(['\ufeff', data.map(line => line.map(stockCsvCell).join(',')).join('\r\n')], { type: 'text/csv;charset=utf-8' });
      const url = URL.createObjectURL(blob); const link = document.createElement('a'); link.href = url;
      link.download = `inventory-${tab}.csv`; link.click(); URL.revokeObjectURL(url); this.exporting.set(false);
    }, error: e => { this.showError(e); this.exporting.set(false); } }); }
  private showError(error: unknown): void { this.error.set(this.api.errorKey(error)); this.errorTraceId.set(apiErrorTraceId(error)); }
}
