import { LocationStrategy } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, DestroyRef, effect, inject, signal, untracked, ViewChild } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, Router } from '@angular/router';
import { TranslatePipe } from '@ngx-translate/core';
import { NzAlertModule } from 'ng-zorro-antd/alert';
import { NzButtonModule } from 'ng-zorro-antd/button';
import { NzInputModule } from 'ng-zorro-antd/input';
import { NzTableModule, NzTableQueryParams } from 'ng-zorro-antd/table';
import { PermissionService } from '../../core/auth/permission.service';
import { CompanyContextService } from '../../core/company/company-context.service';
import { apiErrorTraceId } from '../../core/http/api-error';
import { ApiErrorDisplay } from '../../shared/api-error-display';
import { validIsoDate } from '../../shared/date';
import { formatDecimalText } from '../../shared/decimal-text';
import { nextTableState, PAGE_SIZE_OPTIONS, sortOrderOf } from '../../shared/list-page/table-query';
import { HasUnsavedChanges } from '../../shared/document-page/unsaved-changes.guard';
import { DocumentStatus, StatusTag } from '../../shared/status-tag/status-tag';
import { OtherCollectionEditor } from './other-collection-editor';
import { OtherCollectionMapEditor } from './other-collection-map-editor';
import { OTHER_COLLECTION_STATUSES, OtherCollectionMapRow, OtherCollectionService, OtherCollectionStatus, OtherCollectionSummary, otherCollectionMapStateKey } from './other-collection.service';

/** Server sort fields (OtherCollectionQueryService.SortFields) and the server default. */
const SORTS = ['businessDate', 'documentNo', 'amount'] as const;
const DEFAULT_SORT = '-businessDate';
const KEYWORD_MAX = 50;
const COLLECTION_ID = /^[1-9]\d{0,15}$/;
function collectionId(value: string | null): number | null {
  const text = (value ?? '').trim();
  if (!COLLECTION_ID.test(text)) return null;
  const id = Number(text);
  return Number.isSafeInteger(id) ? id : null;
}
interface Filters { keyword: string; status: string; from: string; to: string }
const NO_FILTERS: Filters = { keyword: '', status: '', from: '', to: '' };

const TAG: Record<OtherCollectionStatus, DocumentStatus> = {
  Draft: 'Draft', Pending: 'Submitted', Rejected: 'Rejected', Approved: 'Approved', Posted: 'Posted',
};

/** Company-scoped other-collection list (WU-FI-007c1, 6.4) hosting the inline editor (WU-FI-007c2, 6.5/6.6) and the income account map panel (WU-FI-007c3, 6.35), which owns
 * document writes and workflow actions. Mapping visibility is a separate GL permission. */
@Component({
  selector: 'erp-other-collection-page',
  imports: [FormsModule, TranslatePipe, NzAlertModule, NzButtonModule, NzInputModule, NzTableModule, ApiErrorDisplay, StatusTag, OtherCollectionEditor, OtherCollectionMapEditor],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <section class="collections">
      <header><h1>{{ 'fi.otherCollection.title' | translate }}</h1>
        <div class="head-actions">@if (canViewMaps) { <button nz-button type="button" (click)="toggleMapEditor()"
          [attr.aria-expanded]="showMapEditor()" aria-controls="fi-oc-map-host" data-testid="fi-oc-manage-map">{{ 'fi.otherCollection.mapEditor.open' | translate }}</button> }
        @if (canCreate) { <button nz-button nzType="primary" type="button" (click)="openCreate()" data-testid="fi-oc-create">{{ 'fi.otherCollection.create' | translate }}</button> }</div></header>
      <p class="hint">{{ 'fi.otherCollection.nonAr' | translate }}</p>
      @if (deletedNo(); as no) { <nz-alert nzType="success" [nzMessage]="'fi.otherCollection.deleted' | translate: { no }" nzShowIcon
        role="status" aria-live="polite" data-testid="fi-oc-deleted" /> }
      <div id="fi-oc-map-host">@if (showMapEditor() && canViewMaps) { <erp-other-collection-map-editor [rows]="mapRows()" [canEdit]="canEditMaps"
        [loading]="mapLoading()" [failed]="mapFailed()" [failedTraceId]="mapTraceId()" (changed)="load()" (dismissed)="toggleMapEditor(false)" /> }</div>
      @for (selection of editorSlot(); track selection.seq) { <erp-other-collection-editor [collectionId]="selection.id" (changed)="load()"
        (deleted)="deletedNo.set($event)" (dismissed)="closeDetail()" /> }
      <form class="filters" (ngSubmit)="search()" data-testid="fi-oc-filters">
        <input nz-input type="search" name="keyword" autocomplete="off" spellcheck="false" maxlength="50" [(ngModel)]="keyword"
          [attr.aria-label]="'fi.otherCollection.keyword' | translate" [placeholder]="'fi.otherCollection.keywordHint' | translate" data-testid="fi-oc-keyword" />
        <label>{{ 'fi.otherCollection.status' | translate }}
          <select name="status" [(ngModel)]="status" data-testid="fi-oc-status-filter">
            <option value="">{{ 'fi.otherCollection.allStatuses' | translate }}</option>
            @for (value of statuses; track value) { <option [value]="value">{{ statusKey(value) | translate }}</option> }
          </select></label>
        <label>{{ 'fi.otherCollection.from' | translate }} <input type="date" name="from" [(ngModel)]="from" data-testid="fi-oc-from" /></label>
        <label>{{ 'fi.otherCollection.to' | translate }} <input type="date" name="to" [(ngModel)]="to" data-testid="fi-oc-to" /></label>
        <span class="filter-actions"><button nz-button nzType="primary" type="submit" data-testid="fi-oc-search">{{ 'fi.otherCollection.search' | translate }}</button>
        <button nz-button type="button" (click)="reset()" data-testid="fi-oc-reset">{{ 'fi.otherCollection.reset' | translate }}</button></span>
      </form>
      @if (rangeInvalid()) { <p class="field-error" role="alert" data-testid="fi-oc-range-error">{{ 'fi.otherCollection.rangeInvalid' | translate }}</p> }
      @if (error()) { <erp-api-error-display [messageKey]="error()!" [traceId]="traceId()" data-testid="fi-oc-error" />
        <button nz-button type="button" (click)="load()" data-testid="fi-oc-retry">{{ 'fi.otherCollection.retry' | translate }}</button> }
      @if (rows().length) { <p class="scroll-hint" data-testid="fi-oc-scroll-hint">{{ 'fi.otherCollection.scrollHint' | translate }}</p> }
      <div class="table-scroll"><nz-table #table [nzData]="rows()" [nzLoading]="loading()" [nzFrontPagination]="false" [nzTotal]="total()"
        [nzPageIndex]="page()" [nzPageSize]="pageSize()" [nzShowSizeChanger]="true" [nzPageSizeOptions]="pageSizeOptions" (nzQueryParams)="onQuery($event)"
        [nzNoResult]="(listFailed() ? 'fi.otherCollection.loadFailed' : filtered() ? 'fi.otherCollection.searchEmpty' : 'fi.otherCollection.empty') | translate"
        data-testid="fi-oc-table">
        <thead><tr>
          <th nzColumnKey="documentNo" [nzSortFn]="true" [nzSortOrder]="sortOrderOf(sort(), 'documentNo')">{{ 'fi.otherCollection.documentNo' | translate }}</th>
          <th nzColumnKey="businessDate" [nzSortFn]="true" [nzSortOrder]="sortOrderOf(sort(), 'businessDate')">{{ 'fi.otherCollection.businessDate' | translate }}</th>
          <th class="payee-col">{{ 'fi.otherCollection.payer' | translate }}</th><th>{{ 'fi.otherCollection.category' | translate }}</th>
          <th>{{ 'fi.otherCollection.mapping' | translate }}</th><th>{{ 'fi.otherCollection.fundAccount' | translate }}</th>
          <th>{{ 'fi.otherCollection.bankReference' | translate }}</th>
          <th nzColumnKey="amount" [nzSortFn]="true" [nzSortOrder]="sortOrderOf(sort(), 'amount')" nzAlign="right">{{ 'fi.otherCollection.amount' | translate }}</th>
          <th>{{ 'fi.otherCollection.status' | translate }}</th><th>{{ 'fi.otherCollection.journal' | translate }}</th>
        </tr></thead>
        <tbody>@for (row of table.data; track row.id) {
          <tr [attr.data-testid]="'fi-oc-row-' + row.id">
            <td><a class="doc-link" [attr.href]="collectionHref(row.id)" (click)="onOpenClick($event, row.id)" [attr.aria-label]="('fi.otherCollection.open' | translate) + ' ' + row.documentNo"
              [attr.data-testid]="'fi-oc-open-' + row.id" translate="no">{{ row.documentNo }}</a></td><td>{{ row.businessDate }}</td>
            <td class="wrap payee-col" [title]="row.payerDescription">{{ row.payerDescription }}</td>
            <td>{{ label(row.incomeCategoryCode, row.incomeCategoryName, row.incomeCategoryId) }}</td>
            <td class="mapping" aria-live="polite" [attr.data-testid]="'fi-oc-map-' + row.id">{{ mappingKey(row) | translate }}</td>
            <td>{{ label(row.bankAccountCode, row.bankAccountName, row.bankAccountId) }}</td>
            <td class="wrap" [title]="row.bankReference">{{ row.bankReference }}</td>
            <td class="num">{{ money(row.amount) }} {{ row.currency }}</td>
            <td><erp-status-tag [status]="tag(row.status)" [labelKey]="statusKey(row.status)" /></td>
            <td translate="no">{{ row.journalId ? '#' + row.journalId : '—' }}</td>
          </tr>
        }</tbody>
      </nz-table></div>
    </section>`,
  styles: `:host{display:block;min-width:0}.collections{display:grid;gap:16px;min-width:0;color:var(--erp-color-text)}header{display:flex;align-items:center;justify-content:space-between}h1{font-size:20px;margin:0;text-wrap:balance}.hint,.scroll-hint{margin:0;color:var(--erp-color-text-secondary)}.scroll-hint{display:none}@media(max-width:1500px){.scroll-hint{display:block}}.filters{display:flex;align-items:center;gap:8px;flex-wrap:wrap}.filters input[type=search]{width:320px;max-width:100%}.filter-actions{display:flex;gap:8px;align-items:center}.filters label{display:flex;gap:4px;align-items:center}.filters select,.filters input[type=date]{background:var(--erp-color-bg-container);color:var(--erp-color-text);border:1px solid var(--erp-color-border);border-radius:4px}.collections>button{justify-self:start}.table-scroll th:nth-child(4),.table-scroll td:nth-child(4){min-width:170px}.field-error{margin:0;color:var(--erp-color-error-text)}.table-scroll{min-width:0;overflow-x:auto;overscroll-behavior-inline:contain;scrollbar-gutter:stable}.table-scroll nz-table{display:block;min-width:1300px}.table-scroll th{white-space:nowrap}.table-scroll ::ng-deep .ant-table-pagination.ant-pagination{position:sticky;left:0;width:fit-content;max-width:100%;justify-content:flex-start}.table-scroll th:nth-child(2),.table-scroll td:nth-child(2){min-width:130px;white-space:nowrap}.table-scroll th:nth-child(5),.table-scroll td:nth-child(5){min-width:220px}.wrap{overflow-wrap:anywhere;min-width:9em}.payee-col{min-width:15em}.num{text-align:right;font-variant-numeric:tabular-nums;white-space:nowrap}header{gap:8px;flex-wrap:wrap}.head-actions{display:flex;gap:8px;flex-wrap:wrap}.doc-link{color:var(--erp-color-primary);text-decoration:underline;cursor:pointer;touch-action:manipulation}.doc-link:hover{filter:brightness(.8)}.doc-link:focus-visible,button:focus-visible,input:focus-visible,select:focus-visible{outline:2px solid var(--erp-color-primary);outline-offset:2px}`,
})
export class OtherCollectionPage implements HasUnsavedChanges {
  @ViewChild(OtherCollectionEditor) private editorComponent?: OtherCollectionEditor;
  private readonly api = inject(OtherCollectionService);
  private readonly company = inject(CompanyContextService);
  private readonly route = inject(ActivatedRoute, { optional: true });
  private readonly router = inject(Router, { optional: true });
  private readonly locationStrategy = inject(LocationStrategy, { optional: true });
  readonly pageSizeOptions = [...PAGE_SIZE_OPTIONS];
  readonly sortOrderOf = sortOrderOf;
  readonly canViewMaps = inject(PermissionService).has('GL.OTHER_COLLECTION_MAP.VIEW');
  readonly canEditMaps = inject(PermissionService).has('GL.OTHER_COLLECTION_MAP.EDIT');
  /** 6.35 income account maintenance panel (WU-FI-007c3), toggled from the header; `map=1` in the URL (WU-FI-007c5). */
  readonly showMapEditor = signal(false);
  readonly canCreate = inject(PermissionService).has('AR.OTHER_COLLECTION.CREATE');
  /** Open editor: `id: null` creates a Draft; a number shows that saved collection (`collection=<id>` in the URL). */
  readonly editor = signal<{ id: number | null; seq: number } | null>(null);
  /** Keyed by `seq` so opening another row recreates the editor instead of reusing a stale one. */
  readonly editorSlot = computed(() => { const open = this.editor(); return open ? [open] : []; });
  /** Document number of the draft just deleted from the editor; cleared when another editor opens. */
  readonly deletedNo = signal<string | null>(null);
  readonly statuses = OTHER_COLLECTION_STATUSES;
  readonly rows = signal<OtherCollectionSummary[]>([]);
  readonly maps = signal<Map<number, OtherCollectionMapRow>>(new Map());
  readonly mapRows = signal<OtherCollectionMapRow[]>([]);
  readonly mapFailed = signal(false); readonly mapLoading = signal(false);
  readonly mapTraceId = signal<string | null>(null);
  readonly total = signal(0); readonly page = signal(1); readonly pageSize = signal(20); readonly sort = signal(DEFAULT_SORT);
  readonly loading = signal(false); readonly error = signal<string | null>(null); readonly traceId = signal<string | null>(null);
  readonly listFailed = signal(false); readonly filtered = signal(false); readonly rangeInvalid = signal(false);
  keyword = ''; status = ''; from = ''; to = '';
  /** Filters of the last accepted search: paging, sorting, retry and the URL use these, not unsent typing. */
  private applied: Filters = NO_FILTERS;
  private generation = 0; private editorSeq = 0; private first = true;

  constructor() {
    this.restoreFromUrl();
    inject(DestroyRef).onDestroy(() => this.generation++);
    // Collections belong to one company: a switch closes the editor and the map panel and drops filters and page (sort and page size stay).
    effect(() => { this.company.current(); untracked(() => {
      if (this.first) { this.first = false; this.search(false); }
      else { this.editor.set(null); this.showMapEditor.set(false); this.deletedNo.set(null); this.reset(); }
    }); });
  }
  hasUnsavedChanges(): boolean { return this.editorComponent?.dirty() ?? false; }
  openCreate(): void { if (this.canCreate) this.switchEditor(null); }
  openDetail(id: number): void { this.switchEditor(id); }
  closeDetail(): void { this.editor.set(null); this.updateUrl(); }
  collectionHref(id: number): string {
    if (!this.route || !this.router) return `?collection=${id}`;
    const tree = this.router.createUrlTree([], { relativeTo: this.route, queryParams: this.urlParams(id) });
    const url = this.router.serializeUrl(tree);
    return this.locationStrategy?.prepareExternalUrl(url) ?? url;
  }
  /** A plain click opens in place; Ctrl/Cmd/Shift/Alt or a middle click keeps the browser's own link behaviour. */
  onOpenClick(event: MouseEvent, id: number): void {
    if (event.button !== 0 || event.ctrlKey || event.metaKey || event.shiftKey || event.altKey) return;
    event.preventDefault(); this.openDetail(id);
  }
  toggleMapEditor(open = !this.showMapEditor()): void {
    if (!this.canViewMaps) return;
    this.showMapEditor.set(open); this.updateUrl();
  }
  /** Replacing an editor with unsaved input asks first, like closing it does. */
  private switchEditor(id: number | null): void {
    if (this.editorComponent?.dirty() && !this.editorComponent.confirmDiscard()) return;
    this.deletedNo.set(null); this.editor.set({ id, seq: ++this.editorSeq }); this.updateUrl();
  }
  statusKey(value: string): string { return `fi.otherCollection.state.${value.toLowerCase()}`; }
  tag(value: OtherCollectionStatus): DocumentStatus { return TAG[value] ?? 'Draft'; }
  label(code: string | null, name: string | null, id: number): string { return code ? `${code} · ${name ?? ''}` : `#${id}`; }
  money(value: string): string { return formatDecimalText(value, 'en-US'); }
  mappingKey(row: OtherCollectionSummary): string {
    if (!this.canViewMaps) return 'fi.otherCollection.map.hidden';
    if (this.mapFailed()) return 'fi.otherCollection.map.unavailable';
    if (this.mapLoading()) return 'fi.otherCollection.map.loading';
    return otherCollectionMapStateKey(this.maps().get(row.incomeCategoryId));
  }
  reset(): void { this.keyword = ''; this.status = ''; this.from = ''; this.to = ''; this.search(); }
  search(resetPage = true): void {
    this.rangeInvalid.set(!!this.from && !!this.to && this.from > this.to);
    if (this.rangeInvalid()) return;
    this.keyword = this.keyword.trim();
    this.applied = { keyword: this.keyword, status: this.status, from: this.from, to: this.to };
    this.filtered.set(Object.values(this.applied).some(value => value !== ''));
    if (resetPage) this.page.set(1);
    this.updateUrl(); this.load();
  }
  onQuery(query: NzTableQueryParams): void {
    const next = nextTableState(query, { page: this.page(), pageSize: this.pageSize(), sort: this.sort() }, SORTS, DEFAULT_SORT);
    if (!next) return;
    this.page.set(next.page); this.pageSize.set(next.pageSize); this.sort.set(next.sort);
    this.updateUrl(); this.load();
  }
  load(): void {
    const current = ++this.generation;
    this.loading.set(true); this.error.set(null); this.traceId.set(null); this.listFailed.set(false);
    this.maps.set(new Map()); this.mapFailed.set(false); this.mapTraceId.set(null); this.mapLoading.set(this.canViewMaps);
    this.api.list({ ...this.applied, page: this.page(), pageSize: this.pageSize(), sort: this.sort() }).subscribe({
      next: result => { if (current !== this.generation) return;
        // A shared link past the last page shows page 1 instead of an empty table that hides saved collections.
        if (!result.items.length && result.totalCount > 0 && this.page() > 1) { this.page.set(1); this.updateUrl(); this.load(); return; }
        this.rows.set(result.items); this.total.set(result.totalCount); this.loading.set(false); },
      error: e => { if (current !== this.generation) return; this.error.set(this.api.errorKey(e)); this.traceId.set(apiErrorTraceId(e));
        this.listFailed.set(true); this.rows.set([]); this.total.set(0); this.loading.set(false); },
    });
    if (this.canViewMaps) this.api.maps().subscribe({
      next: result => { if (current === this.generation) { this.mapRows.set(result.items); this.maps.set(new Map(result.items.map(row => [row.incomeCategoryId, row]))); this.mapLoading.set(false); } },
      error: (e: unknown) => { if (current === this.generation) { this.mapRows.set([]); this.mapFailed.set(true); this.mapTraceId.set(apiErrorTraceId(e)); this.mapLoading.set(false); } },
    });
  }

  /** Shared or returned-to links restore the query; anything invalid silently falls back to the default. */
  private restoreFromUrl(): void {
    const params = this.route?.snapshot.queryParamMap;
    if (!params) return;
    const keyword = (params.get('keyword') ?? '').trim();
    this.keyword = keyword.length <= KEYWORD_MAX ? keyword : '';
    const status = params.get('status') ?? '';
    this.status = (this.statuses as readonly string[]).includes(status) ? status : '';
    const from = params.get('from') ?? '', to = params.get('to') ?? '';
    this.from = validIsoDate(from) ? from : '';
    this.to = validIsoDate(to) ? to : '';
    if (this.from && this.to && this.from > this.to) { this.from = ''; this.to = ''; }
    const page = Number(params.get('page'));
    if (Number.isSafeInteger(page) && page > 0 && page <= 100_000) this.page.set(page);
    const pageSize = Number(params.get('pageSize'));
    if (PAGE_SIZE_OPTIONS.some(value => value === pageSize)) this.pageSize.set(pageSize);
    const sort = params.get('sort') ?? '';
    if ((SORTS as readonly string[]).includes(sort.replace(/^-/, ''))) this.sort.set(sort);
    const id = collectionId(params.get('collection'));
    if (id !== null) this.editor.set({ id, seq: ++this.editorSeq });
    if (params.get('map') === '1' && this.canViewMaps) this.showMapEditor.set(true);
  }

  /** Replaces the URL query with the applied filters, page, sort, open collection and map panel; defaults are omitted. */
  private updateUrl(): void {
    if (!this.route || !this.router) return;
    void this.router.navigate([], { relativeTo: this.route, replaceUrl: true, queryParams: this.urlParams(this.editor()?.id ?? null) });
  }
  private urlParams(collection: number | null): Record<string, string | number | null> {
    const a = this.applied;
    return {
      keyword: a.keyword || null, status: a.status || null, from: a.from || null, to: a.to || null,
      page: this.page() > 1 ? this.page() : null, pageSize: this.pageSize() !== 20 ? this.pageSize() : null,
      sort: this.sort() !== DEFAULT_SORT ? this.sort() : null, collection, map: this.showMapEditor() ? 1 : null,
    };
  }
}
