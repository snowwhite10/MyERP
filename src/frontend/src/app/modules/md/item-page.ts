import { ErpFormErrors, focusFirstInvalid } from '../../shared/forms/form-errors';
import { ChangeDetectionStrategy, Component, computed, effect, inject, signal, untracked } from '@angular/core';
import { FormControl, FormGroup, ReactiveFormsModule, Validators } from '@angular/forms';
import { ActivatedRoute, ParamMap, Router } from '@angular/router';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { skip } from 'rxjs';
import { TranslatePipe } from '@ngx-translate/core';
import { NzAlertModule } from 'ng-zorro-antd/alert';
import { NzButtonModule } from 'ng-zorro-antd/button';
import { NzInputModule } from 'ng-zorro-antd/input';
import { NzModalModule } from 'ng-zorro-antd/modal';
import { NzTableModule, NzTableQueryParams } from 'ng-zorro-antd/table';
import { NzTagModule } from 'ng-zorro-antd/tag';
import { HasPermissionDirective } from '../../core/auth/has-permission.directive';
import { PermissionService } from '../../core/auth/permission.service';
import { apiErrorTraceId } from '../../core/http/api-error';
import { CompanyContextService } from '../../core/company/company-context.service';
import { ErpDialogService } from '../../shared/dialogs/dialog.service';
import { fetchAllPages, OPTION_PAGE_SIZE } from '../../shared/list-page/fetch-all-pages';
import { latestRequest } from '../../shared/list-page/latest-request';
import { isStaleRowError } from '../../shared/list-page/stale-row';
import { ListPage } from '../../shared/list-page/list-page';
import { PAGE_SIZE_OPTIONS, nextTableState, sortOrderOf } from '../../shared/list-page/table-query';
import { Item, ITEM_TRACKING_MODES, ItemService, ItemTrackingMode } from './item.service';
import { Uom, UomService } from './uom.service';
import { ItemBrandService } from './item-brand.service';
import { MasterCategory } from './master-category.service';
import { flattenCategoryTree, ItemCategoryRow, ItemCategoryService } from './item-category.service';
import { ItemConversionDialog } from './item-conversion-dialog';
import { ItemImageDialog } from './item-image-dialog';
import { ItemAttributeDialog } from './item-attribute-dialog';
import { PartnerImportDialog } from './partner-import-dialog';

/**
 * 物料主檔維護（介面 7.11–7.13）、物料專屬換算（介面 7.71）、圖片（介面 7.15）與屬性（介面 7.16）：
 * 只讀參照權限與新增／修改物料權限獨立。
 */
@Component({
  selector: 'erp-item-page',
  imports: [ErpFormErrors, ReactiveFormsModule, TranslatePipe, NzAlertModule, NzButtonModule, NzInputModule,
    NzModalModule, NzTableModule, NzTagModule, HasPermissionDirective, ListPage, ItemConversionDialog,
    ItemImageDialog, ItemAttributeDialog, PartnerImportDialog],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <erp-list-page titleKey="md.item.title" testId="md-item" [resettable]="false"
      [errorKey]="loadError()" [errorTraceId]="loadTraceId()" (querySubmit)="search()" (retryLoad)="reload()">
        <button erpListActions nz-button data-testid="md-item-import-open" *erpHasPermission="'MD.ITEM.IMPORT'"
          (click)="importOpen.set(true)">{{ 'md.customerImport.open' | translate }}</button>
        <button erpListActions nz-button nzType="primary" data-testid="md-item-create" *erpHasPermission="'MD.ITEM.CREATE'"
          (click)="openCreate()">{{ 'common.action.add' | translate }}</button>
      <input erpListFilters nz-input type="search" name="keyword" autocomplete="off" data-testid="md-item-search" [formControl]="searchControl"
        [attr.aria-label]="'md.item.search' | translate" [placeholder]="'md.item.search' | translate" (keyup.enter)="search()" />
      @if (error() && !loadError()) { <nz-alert nzType="error" nzShowIcon data-testid="md-item-error" [nzMessage]="actionErrorMessage" />
        <ng-template #actionErrorMessage>{{ error()! | translate }}
          @if (actionTraceId()) { {{ 'common.state.traceId' | translate }}: {{ actionTraceId() }} }
        </ng-template>
      }
      @if (!loadError()) {
      <nz-table #table data-testid="md-item-table" nzSize="middle" [nzData]="rows()" [nzLoading]="loading()"
        [nzFrontPagination]="false" [nzTotal]="total()" [nzPageIndex]="page()" [nzPageSize]="pageSize()"
        nzShowSizeChanger [nzPageSizeOptions]="pageSizeOptions" [nzNoResult]="(appliedKeyword() ? 'md.item.noResults' : 'md.item.empty') | translate"
        (nzQueryParams)="onQueryParams($event)">
        <thead><tr>
          <th nzColumnKey="code" [nzSortFn]="true" [nzSortOrder]="sortOrder('code')">{{ 'md.item.code' | translate }}</th>
          <th nzColumnKey="name" [nzSortFn]="true" [nzSortOrder]="sortOrder('name')">{{ 'md.item.name' | translate }}</th>
          <th>{{ 'md.item.specification' | translate }}</th><th>{{ 'md.item.baseUom' | translate }}</th>
          <th>{{ 'md.item.brand' | translate }}</th><th>{{ 'md.item.category' | translate }}</th>
          <th>{{ 'md.item.trackingMode' | translate }}</th><th>{{ 'md.item.status' | translate }}</th><th>{{ 'md.item.actions' | translate }}</th>
        </tr></thead>
        <tbody>@for (row of table.data; track row.id) {
          <tr [attr.data-testid]="'md-item-row-' + row.code"><td>{{ row.code }}</td><td>{{ row.name }}</td>
            <td>{{ row.specification }}</td><td>{{ uomName(row.baseUomId) }}</td>
            <td>{{ brandName(row.brandId) }}</td><td>{{ categoryName(row.categoryId) }}</td>
            <td [attr.data-testid]="'md-item-tracking-' + row.code">{{ trackingKey(row.trackingMode) | translate }}</td>
            <td><nz-tag [nzColor]="row.isActive ? 'success' : 'default'">{{ (row.isActive ? 'md.item.active' : 'md.item.inactive') | translate }}</nz-tag></td>
            <td><button nz-button nzType="link" *erpHasPermission="'MD.ITEM.EDIT'"
              [attr.data-testid]="'md-item-edit-' + row.code" (click)="openEdit(row)">{{ 'common.action.edit' | translate }}</button>
              <button nz-button nzType="link" [attr.data-testid]="'md-item-conversions-' + row.code"
                (click)="conversionItem.set(row)">{{ 'md.item.conversions' | translate }}</button>
              <button nz-button nzType="link" [attr.data-testid]="'md-item-images-' + row.code"
                (click)="imageItem.set(row)">{{ 'md.item.images' | translate }}</button>
              <button nz-button nzType="link" [attr.data-testid]="'md-item-attributes-' + row.code"
                (click)="attributeItem.set(row)">{{ 'md.item.attributes' | translate }}</button>
              <button nz-button nzType="link" nzDanger *erpHasPermission="'MD.ITEM.DELETE'"
                [attr.data-testid]="'md-item-delete-' + row.code" [disabled]="deleting()" (click)="confirmDelete(row)">{{ (deleting() ? 'common.action.processing' : 'common.action.delete') | translate }}</button></td></tr>
        }</tbody>
      </nz-table>
      }
    </erp-list-page>
    <nz-modal [nzVisible]="dialogOpen()" [nzTitle]="(editing() ? 'md.item.editTitle' : 'md.item.createTitle') | translate"
      [nzOkText]="'common.action.save' | translate" [nzCancelText]="'common.action.cancel' | translate"
      [nzOkLoading]="saving()" (nzOnOk)="save()" (nzOnCancel)="closeDialog()">
      <ng-container *nzModalContent>
        @if (saveError()) { <nz-alert nzType="error" nzShowIcon data-testid="md-item-save-error" [nzMessage]="saveError()! | translate" /> }
        <form class="item-form" [formGroup]="form" erpFormErrors (ngSubmit)="save()" data-testid="md-item-form">
          <label for="item-code">{{ 'md.item.code' | translate }}</label>
          <input nz-input id="item-code" data-testid="md-item-code" formControlName="code" maxlength="30" />
          @if (form.controls.code.touched && form.controls.code.invalid) { <p role="alert">{{ 'md.item.invalidCode' | translate }}</p> }
          <label for="item-name">{{ 'md.item.name' | translate }}</label>
          <input nz-input id="item-name" data-testid="md-item-name" formControlName="name" maxlength="200" />
          @if (form.controls.name.touched && form.controls.name.invalid) { <p role="alert">{{ 'md.item.invalidName' | translate }}</p> }
          <label for="item-specification">{{ 'md.item.specification' | translate }}</label>
          <input nz-input id="item-specification" data-testid="md-item-specification" formControlName="specification" maxlength="500" />
          <label for="item-uom">{{ 'md.item.baseUom' | translate }}</label>
          <select id="item-uom" data-testid="md-item-uom" formControlName="baseUomId">
            <option [ngValue]="null">{{ 'md.item.selectUom' | translate }}</option>
            @for (option of uomOptions(); track option.id) { <option [ngValue]="option.id" [disabled]="!option.isActive && option.id !== editing()?.baseUomId">{{ option.code }} — {{ option.name }}</option> }
          </select>
          @if (form.controls.baseUomId.touched && form.controls.baseUomId.invalid) { <p role="alert">{{ 'md.item.selectUom' | translate }}</p> }
          <label for="item-brand">{{ 'md.item.brand' | translate }}</label>
          <select id="item-brand" data-testid="md-item-brand" formControlName="brandId">
            <option [ngValue]="null">{{ 'md.item.none' | translate }}</option>
            @for (option of brandOptions(); track option.id) { <option [ngValue]="option.id" [disabled]="!option.isActive && option.id !== editing()?.brandId">{{ option.code }} — {{ option.name }}</option> }
          </select>
          <label for="item-category">{{ 'md.item.category' | translate }}</label>
          <select id="item-category" data-testid="md-item-category" formControlName="categoryId">
            <option [ngValue]="null">{{ 'md.item.none' | translate }}</option>
            @for (option of categoryOptions(); track option.id) { <option [ngValue]="option.id" [disabled]="!option.isActive && option.id !== editing()?.categoryId">{{ indent(option.level) }}{{ option.code }} — {{ option.name }}</option> }
          </select>
          <label for="item-tracking">{{ 'md.item.trackingMode' | translate }}</label>
          <select id="item-tracking" data-testid="md-item-tracking" formControlName="trackingMode" aria-describedby="item-tracking-hint">
            @for (mode of trackingModes; track mode) { <option [ngValue]="mode">{{ trackingKey(mode) | translate }}</option> }
          </select>
          <small id="item-tracking-hint" class="hint">{{ 'md.item.trackingHint' | translate }}</small>
          @if (editing()) { <label><input type="checkbox" formControlName="isActive" data-testid="md-item-active" />{{ 'md.item.active' | translate }}</label> }
          <button type="submit" hidden></button>
        </form>
      </ng-container>
    </nz-modal>
    <erp-item-conversion-dialog [item]="conversionItem()" [uoms]="uomOptions()" (closed)="conversionItem.set(null)" />
    <erp-item-image-dialog [item]="imageItem()" (closed)="imageItem.set(null)" />
    <erp-item-attribute-dialog [item]="attributeItem()" (closed)="attributeItem.set(null)" />
    <erp-partner-import-dialog kind="item" [open]="importOpen()" (closed)="importOpen.set(false)"
      (imported)="reload()" />
  `,
  styles: `
    input[erpListFilters] { max-width: 320px; }
    .item-form { display: grid; gap: 8px; } .item-form p { color: var(--erp-color-error-text); margin: 0; }
    .item-form .hint { color: var(--erp-color-text-secondary); }
  `,
})
export class ItemPage {
  readonly pageSizeOptions = [...PAGE_SIZE_OPTIONS];
  private readonly api = inject(ItemService);
  private readonly uomApi = inject(UomService);
  private readonly brandApi = inject(ItemBrandService);
  private readonly categoryApi = inject(ItemCategoryService);
  private readonly permissions = inject(PermissionService);
  private readonly company = inject(CompanyContextService);
  private readonly route = inject(ActivatedRoute, { optional: true });
  private readonly router = inject(Router, { optional: true });
  private readonly dialogs = inject(ErpDialogService);
  private readonly listRequest = latestRequest();
  private readonly uomRequest = latestRequest();
  private readonly brandRequest = latestRequest();
  private readonly categoryRequest = latestRequest();
  private readonly companyId = computed(() => this.company.current()?.id ?? null);
  readonly rows = signal<Item[]>([]);
  readonly total = signal(0);
  readonly page = signal(1);
  readonly pageSize = signal(20);
  readonly sort = signal('code');
  readonly loading = signal(false);
  readonly error = signal<string | null>(null);
  readonly loadError = signal<string | null>(null);
  readonly loadTraceId = signal<string | null>(null);
  readonly actionTraceId = signal<string | null>(null);
  readonly appliedKeyword = signal('');
  readonly uomOptions = signal<Uom[]>([]);
  readonly brandOptions = signal<MasterCategory[]>([]);
  readonly categoryOptions = signal<ItemCategoryRow[]>([]);
  readonly dialogOpen = signal(false);
  readonly editing = signal<Item | null>(null);
  readonly conversionItem = signal<Item | null>(null);
  readonly imageItem = signal<Item | null>(null);
  readonly attributeItem = signal<Item | null>(null);
  readonly importOpen = signal(false);
  readonly saving = signal(false);
  /** 刪除進行中：避免第二次確認帶舊版本而得到 409（MD-F05）。 */
  readonly deleting = signal(false);
  readonly saveError = signal<string | null>(null);
  readonly searchControl = new FormControl('', { nonNullable: true });
  readonly form = new FormGroup({
    code: new FormControl('', { nonNullable: true, validators: [Validators.required, Validators.pattern(/^[A-Za-z0-9_-]{1,30}$/)] }),
    name: new FormControl('', { nonNullable: true, validators: [Validators.required, Validators.pattern(/.*\S.*/), Validators.maxLength(200)] }),
    specification: new FormControl('', { nonNullable: true, validators: [Validators.maxLength(500)] }),
    baseUomId: new FormControl<number | null>(null, Validators.required),
    brandId: new FormControl<number | null>(null),
    categoryId: new FormControl<number | null>(null),
    trackingMode: new FormControl<ItemTrackingMode>('None', { nonNullable: true }),
    isActive: new FormControl(true, { nonNullable: true }),
  });
  readonly trackingModes = ITEM_TRACKING_MODES;
  constructor() {
    if (this.route && this.router) {
      this.applyUrl(this.route.snapshot.queryParamMap);
      this.syncUrl(true);
      this.route.queryParamMap.pipe(skip(1), takeUntilDestroyed()).subscribe((params) => {
        if (this.applyUrl(params)) this.reload();
        this.syncUrl(true);
      });
    }
    let companyInitialized = false;
    effect(() => { this.companyId(); untracked(() => {
      this.closeDialog(); this.conversionItem.set(null); this.imageItem.set(null); this.attributeItem.set(null);
      this.importOpen.set(false);
      if (companyInitialized) { this.page.set(1); this.syncUrl(true); }
      companyInitialized = true;
      this.reload(); this.loadReferences();
    }); });
  }
  private applyUrl(params: ParamMap): boolean {
    const positiveInt = (value: string | null, fallback: number): number =>
      value && /^[1-9]\d*$/.test(value) && Number.isSafeInteger(Number(value)) ? Number(value) : fallback;
    const keyword = (params.get('keyword') ?? '').trim();
    const page = positiveInt(params.get('page'), 1);
    const size = positiveInt(params.get('pageSize'), 20);
    const pageSize = PAGE_SIZE_OPTIONS.some((option) => option === size) ? size : 20;
    const requestedSort = params.get('sort') ?? 'code';
    const sort = ['code', '-code', 'name', '-name'].includes(requestedSort) ? requestedSort : 'code';
    const changed = keyword !== this.appliedKeyword() || page !== this.page() || pageSize !== this.pageSize() || sort !== this.sort();
    this.searchControl.setValue(keyword, { emitEvent: false });
    this.appliedKeyword.set(keyword); this.page.set(page); this.pageSize.set(pageSize); this.sort.set(sort);
    return changed;
  }
  private syncUrl(replaceUrl = false): void {
    if (!this.route || !this.router) return;
    const queryParams = { keyword: this.appliedKeyword() || null, page: this.page() === 1 ? null : this.page(),
      pageSize: this.pageSize() === 20 ? null : this.pageSize(), sort: this.sort() === 'code' ? null : this.sort() };
    const current = this.route.snapshot.queryParamMap;
    if (Object.entries(queryParams).every(([key, value]) => current.get(key) === (value === null ? null : String(value)))) return;
    void this.router.navigate([], { relativeTo: this.route, queryParams, queryParamsHandling: 'merge', replaceUrl });
  }
  trackingKey(mode: ItemTrackingMode | undefined): string { return `md.item.tracking.${(mode ?? 'None').toLowerCase()}`; }
  indent(level: number): string { return '　'.repeat(level); }
  uomName(id: number): string { return this.uomOptions().find((x) => x.id === id)?.name ?? ''; }
  brandName(id: number | null): string { return this.brandOptions().find((x) => x.id === id)?.name ?? ''; }
  categoryName(id: number | null): string { return this.categoryOptions().find((x) => x.id === id)?.name ?? ''; }
  sortOrder(field: 'code' | 'name'): 'ascend' | 'descend' | null {
    return sortOrderOf(this.sort(), field);
  }
  search(): void { this.appliedKeyword.set(this.searchControl.value.trim()); this.page.set(1); this.syncUrl(); this.reload(); }
  onQueryParams(params: NzTableQueryParams): void {
    const next = nextTableState(params, { page: this.page(), pageSize: this.pageSize(), sort: this.sort() }, ['code', 'name'], 'code');
    if (!next) return;
    this.page.set(next.page); this.pageSize.set(next.pageSize); this.sort.set(next.sort); this.syncUrl(); this.reload();
  }
  reload(): void {
    this.loading.set(true); this.error.set(null); this.loadError.set(null); this.loadTraceId.set(null); this.actionTraceId.set(null);
    this.listRequest.run(this.api.list({ page: this.page(), pageSize: this.pageSize(),
      keyword: this.appliedKeyword(), sort: this.sort() }), {
      next: (result) => { this.rows.set(result.items); this.total.set(result.totalCount); this.loading.set(false); },
      error: (error: unknown) => { this.rows.set([]); this.total.set(0); this.error.set(this.api.errorKey(error));
        this.loadError.set(this.api.errorKey(error)); this.loadTraceId.set(apiErrorTraceId(error)); this.loading.set(false); },
    });
  }
  loadReferences(): void {
    if (this.permissions.has('MD.UOM.VIEW')) this.uomRequest.run(fetchAllPages((page) => this.uomApi.list({ page, pageSize: OPTION_PAGE_SIZE, sort: 'code' })), {
      next: (items) => this.uomOptions.set(items), error: () => this.uomOptions.set([]),
    }); else this.uomOptions.set([]);
    if (this.permissions.has('MD.ITEM_BRAND.VIEW')) this.brandRequest.run(fetchAllPages((page) => this.brandApi.list({ page, pageSize: OPTION_PAGE_SIZE, sort: 'code' })), {
      next: (items) => this.brandOptions.set(items), error: () => this.brandOptions.set([]),
    }); else this.brandOptions.set([]);
    if (this.permissions.has('MD.ITEM_CATEGORY.VIEW')) this.categoryRequest.run(this.categoryApi.list(), {
      next: (items) => this.categoryOptions.set(flattenCategoryTree(items)), error: () => this.categoryOptions.set([]),
    }); else this.categoryOptions.set([]);
  }
  openCreate(): void {
    this.editing.set(null); this.form.reset({ code: '', name: '', specification: '', baseUomId: null,
      brandId: null, categoryId: null, trackingMode: 'None', isActive: true });
    this.form.controls.code.enable(); this.saveError.set(null); this.dialogOpen.set(true);
  }
  openEdit(row: Item): void {
    this.editing.set(row); this.form.reset({ code: row.code, name: row.name, specification: row.specification ?? '',
      baseUomId: row.baseUomId, brandId: row.brandId, categoryId: row.categoryId,
      trackingMode: row.trackingMode ?? 'None', isActive: row.isActive });
    this.form.controls.code.disable(); this.saveError.set(null); this.dialogOpen.set(true);
  }
  closeDialog(): void { this.dialogOpen.set(false); this.saveError.set(null); }
  save(): void {
    // 關閉動畫期間表單仍可收到 Enter（按住不放），已關閉就不再寫入
    if (!this.dialogOpen() || this.saving()) return;
    this.form.markAllAsTouched(); if (this.form.invalid) { focusFirstInvalid(this.form); return; }
    const draft = this.form.getRawValue(); const row = this.editing();
    const body = { name: draft.name, specification: draft.specification, baseUomId: draft.baseUomId!,
      brandId: draft.brandId, categoryId: draft.categoryId, trackingMode: draft.trackingMode };
    const request = row ? this.api.update(row.id, { ...body, isActive: draft.isActive, version: row.version })
      : this.api.create({ ...body, code: draft.code });
    this.saving.set(true); this.saveError.set(null);
    request.subscribe({
      next: () => { this.saving.set(false); this.closeDialog(); this.reload(); },
      error: (error: unknown) => { this.saving.set(false); this.saveError.set(this.api.errorKey(error)); if (isStaleRowError(error)) this.reload(); },
    });
  }
  confirmDelete(row: Item): void {
    if (this.deleting()) return;
    this.dialogs.confirm({ titleKey: 'md.item.deleteConfirm', contentKey: 'common.confirm.irreversible',
      params: { code: row.code }, okKey: 'common.action.delete', danger: true }).subscribe((ok) => {
      if (!ok || this.deleting()) return;
      this.deleting.set(true); this.error.set(null); this.actionTraceId.set(null);
      this.api.remove(row.id, row.version).subscribe({
        next: () => { this.deleting.set(false); this.reload(); },
        error: (error: unknown) => { this.deleting.set(false); if (isStaleRowError(error)) this.reload(); this.error.set(this.api.errorKey(error));
          this.actionTraceId.set(apiErrorTraceId(error)); },
      });
    });
  }
}
