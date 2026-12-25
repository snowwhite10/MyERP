import { afterNextRender, ChangeDetectionStrategy, Component, DestroyRef, effect, ElementRef, HostListener, Injector, inject, signal, untracked } from '@angular/core';
import { AbstractControl, FormControl, FormGroup, ValidationErrors, Validators } from '@angular/forms';
import { PermissionService } from '../../core/auth/permission.service';
import { CompanyContextService } from '../../core/company/company-context.service';
import { apiErrorTraceId, apiValidationDetails } from '../../core/http/api-error';
import { displayTime } from '../../shared/date';
import { HasUnsavedChanges } from '../../shared/document-page/unsaved-changes.guard';
import { AccountMapView, AccountMapViewConfig } from './account-map-view';
import {
  collectionAccountUnusable, collectionMapAccountErrors, collectionMappedAccount, CollectionMapCodes, CollectionMapField,
  CollectionMapService, COLLECTION_MAP_CODE_MAX, COLLECTION_MAP_FIELDS, COLLECTION_MAP_RECEIVABLE_DIFFERS, COLLECTION_MAP_SAME_ACCOUNT,
  receivableDiffersFromSalesMap, SalesCollectionAccountMap,
} from './collection-map.service';

type Notice = { type: 'success' | 'warning'; key: string; params: Record<string, string> };

/** i18n suffix per request field (`fi.collectionMap.<suffix>` label, `<suffix>Hint` meaning). */
const FIELD_KEYS: Record<CollectionMapField, string> = { unappliedCashAccountCode: 'unappliedCash', receivableAccountCode: 'receivable' };

const EMPTY: CollectionMapCodes = { unappliedCashAccountCode: '', receivableAccountCode: '' };

function codesOf(map: SalesCollectionAccountMap | null): CollectionMapCodes {
  if (!map?.configured) return { ...EMPTY };
  return { unappliedCashAccountCode: map.unappliedCashAccount?.code ?? '', receivableAccountCode: map.receivableAccount?.code ?? '' };
}

/** Same rule as the server and SQL check (BR-FI-154): the two codes, trimmed and case-insensitive, must differ. Set on the AR field. */
function distinctAccounts(group: AbstractControl): ValidationErrors | null {
  const receivable = (group as FormGroup).controls['receivableAccountCode'];
  const cash = String((group as FormGroup).controls['unappliedCashAccountCode'].value ?? '').trim().toLowerCase();
  const ar = String(receivable.value ?? '').trim().toLowerCase();
  return cash !== '' && cash === ar ? { sameAccount: true } : null;
}

/**
 * FI sales collection account map (interface 6.20, WU-FI-005a2f, ADR-120/123): which unapplied-cash clearing and AR control
 * accounts a collection receipt and a write-off post to in the current company; the bank side is the MD fund account's ledger
 * account. Same layout as the sales and purchase maps (6.23 / 6.24). View needs `GL.COLLECTION_MAP.VIEW`; the form needs
 * `GL.COLLECTION_MAP.EDIT`. A saved AR account that differs from the SD invoice map's receivable is allowed but shown as a
 * yellow warning naming both codes. `changed=false` is a warning, a stale version re-reads the saved map, and 422 reasons
 * (including "same as the unapplied-cash account") are shown under each field.
 */
@Component({
  selector: 'erp-collection-map-page',
  imports: [AccountMapView],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `<erp-account-map-view [model]="this" [config]="viewConfig" />`,
})
export class CollectionMapPage implements HasUnsavedChanges {
  private readonly api = inject(CollectionMapService);
  private readonly permissions = inject(PermissionService);
  private readonly company = inject(CompanyContextService);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);
  private readonly injector = inject(Injector);
  readonly viewConfig: AccountMapViewConfig = {
    testId: 'fi-collection-map', translation: 'fi.collectionMap', editPermission: 'GL.COLLECTION_MAP.EDIT',
    fields: COLLECTION_MAP_FIELDS, maxLength: COLLECTION_MAP_CODE_MAX, crossFieldValidator: distinctAccounts,
    warning: {
      matches: map => receivableDiffersFromSalesMap(map as SalesCollectionAccountMap),
      messageKey: `errors.${COLLECTION_MAP_RECEIVABLE_DIFFERS}`,
      params: map => {
        const saved = map as SalesCollectionAccountMap;
        return { collection: saved.receivableAccount?.code ?? '', sales: saved.salesInvoiceReceivableAccountCode ?? '' };
      },
    },
  };
  readonly fields = COLLECTION_MAP_FIELDS;
  readonly maxLength = COLLECTION_MAP_CODE_MAX;
  readonly map = signal<SalesCollectionAccountMap | null>(null);
  readonly loading = signal(false);
  readonly error = signal<string | null>(null);
  readonly traceId = signal<string | null>(null);
  readonly notice = signal<Notice | null>(null);
  readonly saving = signal(false);
  readonly saveError = signal<string | null>(null);
  readonly saveTraceId = signal<string | null>(null);
  readonly saveDetails = signal<string[]>([]);
  /** Server reasons from the last 422, cleared for a field as soon as the user edits it. */
  readonly serverErrors = signal<Partial<Record<CollectionMapField, string>>>({});
  readonly submitted = signal(false);
  readonly form = new FormGroup({
    unappliedCashAccountCode: new FormControl('', { nonNullable: true, validators: [Validators.required, Validators.maxLength(COLLECTION_MAP_CODE_MAX)] }),
    receivableAccountCode: new FormControl('', { nonNullable: true, validators: [Validators.required, Validators.maxLength(COLLECTION_MAP_CODE_MAX)] }),
  }, { validators: this.viewConfig.crossFieldValidator });
  private readEpoch = 0;
  private writeEpoch = 0;

  constructor() {
    inject(DestroyRef).onDestroy(() => { this.readEpoch++; this.writeEpoch++; });
    for (const field of COLLECTION_MAP_FIELDS) {
      this.form.controls[field].valueChanges.subscribe(() => {
        if (this.serverErrors()[field]) this.serverErrors.update(errors => { const next = { ...errors }; delete next[field]; return next; });
      });
    }
    // The map belongs to one company: a switch drops feedback and input and reads the new company's map.
    effect(() => { this.company.current(); untracked(() => { this.notice.set(null); this.load(); }); });
  }

  canEdit(): boolean { return this.permissions.has('GL.COLLECTION_MAP.EDIT'); }
  account(map: SalesCollectionAccountMap, field: CollectionMapField) { return collectionMappedAccount(map, field); }
  unusable(map: SalesCollectionAccountMap): boolean { return COLLECTION_MAP_FIELDS.some(field => collectionAccountUnusable(collectionMappedAccount(map, field))); }
  label(field: CollectionMapField): string { return `fi.collectionMap.${FIELD_KEYS[field]}`; }
  hint(field: CollectionMapField): string { return `fi.collectionMap.${FIELD_KEYS[field]}Hint`; }
  changedAt(map: SalesCollectionAccountMap): string { return displayTime(map.updatedAt ?? map.createdAt); }

  /** Client rules first (after a save attempt or once touched), then the server reason for the saved attempt. */
  fieldError(field: CollectionMapField): string | null {
    const control = this.form.controls[field];
    const shown = this.submitted() || control.touched;
    if (shown && control.invalid) {
      return control.hasError('required') || !control.value.trim() ? 'fi.collectionMap.required' : 'fi.collectionMap.tooLong';
    }
    if (field === 'receivableAccountCode' && shown && this.form.hasError('sameAccount')) return `errors.${COLLECTION_MAP_SAME_ACCOUNT}`;
    const reason = this.serverErrors()[field];
    if (!reason) return null;
    return reason.startsWith('FI.') ? `errors.${reason}` : `fi.collectionMap.reason.${reason}`;
  }

  /** Reads the saved map; after a version conflict the conflict message stays visible above the latest codes. */
  load(conflictKey: string | null = null): void {
    const epoch = ++this.readEpoch;
    this.writeEpoch++; this.saving.set(false);
    this.loading.set(true); this.error.set(null); this.traceId.set(null);
    this.api.get().subscribe({
      next: map => { if (epoch !== this.readEpoch) return; this.loading.set(false); this.apply(map); this.saveError.set(conflictKey); },
      error: (failure: unknown) => { if (epoch !== this.readEpoch) return;
        this.map.set(null); this.loading.set(false);
        this.error.set(this.api.errorKey(failure)); this.traceId.set(apiErrorTraceId(failure)); },
    });
  }

  save(): void {
    const saved = this.map();
    if (!saved || this.saving()) return;
    this.submitted.set(true); this.form.markAllAsTouched();
    for (const field of COLLECTION_MAP_FIELDS) {
      const control = this.form.controls[field];
      if (control.value.trim() === '' && !control.hasError('required')) control.setErrors({ required: true });
    }
    if (this.form.invalid) { this.focusFirstError(); return; }
    const codes = this.form.getRawValue();
    const trimmed: CollectionMapCodes = { unappliedCashAccountCode: codes.unappliedCashAccountCode.trim(),
      receivableAccountCode: codes.receivableAccountCode.trim() };
    const epoch = ++this.writeEpoch;
    this.saving.set(true); this.notice.set(null); this.clearSaveError();
    this.api.save(saved.version, trimmed).subscribe({
      next: result => { if (epoch !== this.writeEpoch) return;
        this.saving.set(false); this.apply(result.map);
        this.notice.set(result.changed
          ? { type: 'success', key: saved.configured ? 'fi.collectionMap.updated' : 'fi.collectionMap.created', params: { version: String(result.map.version) } }
          : { type: 'warning', key: 'fi.collectionMap.unchanged', params: { version: String(result.map.version) } }); },
      error: (failure: unknown) => { if (epoch !== this.writeEpoch) return;
        this.saving.set(false);
        const key = this.api.errorKey(failure);
        if (key === 'errors.FI.COLLECTION_MAP.VERSION_CONFLICT') {
          // Someone else saved first: show their map; the user's input was not saved and is replaced by the latest codes.
          this.load(key); return;
        }
        this.saveError.set(key); this.saveTraceId.set(apiErrorTraceId(failure));
        this.serverErrors.set(collectionMapAccountErrors(failure));
        this.saveDetails.set(Object.keys(this.serverErrors()).length ? [] : apiValidationDetails(failure));
        if (Object.keys(this.serverErrors()).length) this.focusFirstError(); },
    });
  }

  undo(): void { this.reset(this.map()); }

  hasUnsavedChanges(): boolean { return this.form.dirty; }

  @HostListener('window:beforeunload', ['$event'])
  beforeUnload(event: BeforeUnloadEvent): void {
    if (this.hasUnsavedChanges()) { event.preventDefault(); event.returnValue = ''; }
  }

  /** Moves focus (and scroll) to the first field with an error once it is rendered (ui-conventions B4). */
  private focusFirstError(): void {
    afterNextRender(() => this.host.nativeElement.querySelector<HTMLInputElement>('input[aria-invalid="true"]')?.focus(), { injector: this.injector });
  }

  private apply(map: SalesCollectionAccountMap): void { this.map.set(map); this.reset(map); }

  private reset(map: SalesCollectionAccountMap | null): void {
    this.form.reset(codesOf(map)); this.submitted.set(false); this.serverErrors.set({}); this.clearSaveError();
  }

  private clearSaveError(): void { this.saveError.set(null); this.saveTraceId.set(null); this.saveDetails.set([]); }
}
