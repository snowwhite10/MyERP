import { afterNextRender, ChangeDetectionStrategy, Component, DestroyRef, effect, ElementRef, HostListener, Injector, inject, signal, untracked } from '@angular/core';
import { FormControl, FormGroup, Validators } from '@angular/forms';
import { PermissionService } from '../../core/auth/permission.service';
import { CompanyContextService } from '../../core/company/company-context.service';
import { apiErrorTraceId, apiValidationDetails } from '../../core/http/api-error';
import { displayTime } from '../../shared/date';
import { HasUnsavedChanges } from '../../shared/document-page/unsaved-changes.guard';
import { AccountMapView, AccountMapViewConfig } from './account-map-view';
import {
  accountUnusable, mappedAccount, SALES_MAP_CODE_MAX, SALES_MAP_FIELDS, salesMapAccountErrors, SalesInvoiceAccountMap,
  SalesMapCodes, SalesMapField, SalesMapService,
} from './sales-map.service';

type Notice = { type: 'success' | 'warning'; key: string; params: Record<string, string> };

/** i18n suffix per request field (`fi.salesMap.<suffix>` label, `<suffix>Hint` meaning). */
const FIELD_KEYS: Record<SalesMapField, string> = {
  receivableAccountCode: 'receivable', revenueAccountCode: 'revenue', outputTaxAccountCode: 'outputTax',
};

const EMPTY: SalesMapCodes = { receivableAccountCode: '', revenueAccountCode: '', outputTaxAccountCode: '' };

function codesOf(map: SalesInvoiceAccountMap | null): SalesMapCodes {
  if (!map?.configured) return { ...EMPTY };
  return { receivableAccountCode: map.receivableAccount?.code ?? '', revenueAccountCode: map.revenueAccount?.code ?? '',
    outputTaxAccountCode: map.outputTaxAccount?.code ?? '' };
}

/**
 * SD invoice account map (interface 6.23, WU-FI-002a4c1, ADR-110/111): which receivable, revenue and output-tax accounts an
 * SD invoice posts to in the current company. View needs `GL.SALES_MAP.VIEW`; the form needs `GL.SALES_MAP.EDIT`.
 * `changed=false` is a warning, a stale version re-reads the saved map, and 422 reasons are shown under each field.
 */
@Component({
  selector: 'erp-sales-map-page',
  imports: [AccountMapView],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `<erp-account-map-view [model]="this" [config]="viewConfig" />`,
})
export class SalesMapPage implements HasUnsavedChanges {
  private readonly api = inject(SalesMapService);
  private readonly permissions = inject(PermissionService);
  private readonly company = inject(CompanyContextService);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);
  private readonly injector = inject(Injector);
  readonly viewConfig: AccountMapViewConfig = { testId: 'fi-sales-map', translation: 'fi.salesMap', editPermission: 'GL.SALES_MAP.EDIT', fields: SALES_MAP_FIELDS, maxLength: SALES_MAP_CODE_MAX };
  readonly fields = SALES_MAP_FIELDS;
  readonly maxLength = SALES_MAP_CODE_MAX;
  readonly map = signal<SalesInvoiceAccountMap | null>(null);
  readonly loading = signal(false);
  readonly error = signal<string | null>(null);
  readonly traceId = signal<string | null>(null);
  readonly notice = signal<Notice | null>(null);
  readonly saving = signal(false);
  readonly saveError = signal<string | null>(null);
  readonly saveTraceId = signal<string | null>(null);
  readonly saveDetails = signal<string[]>([]);
  /** Server reasons from the last 422, cleared for a field as soon as the user edits it. */
  readonly serverErrors = signal<Partial<Record<SalesMapField, string>>>({});
  readonly submitted = signal(false);
  readonly form = new FormGroup({
    receivableAccountCode: new FormControl('', { nonNullable: true, validators: [Validators.required, Validators.maxLength(SALES_MAP_CODE_MAX)] }),
    revenueAccountCode: new FormControl('', { nonNullable: true, validators: [Validators.required, Validators.maxLength(SALES_MAP_CODE_MAX)] }),
    outputTaxAccountCode: new FormControl('', { nonNullable: true, validators: [Validators.required, Validators.maxLength(SALES_MAP_CODE_MAX)] }),
  });
  private readEpoch = 0;
  private writeEpoch = 0;

  constructor() {
    inject(DestroyRef).onDestroy(() => { this.readEpoch++; this.writeEpoch++; });
    for (const field of SALES_MAP_FIELDS) {
      this.form.controls[field].valueChanges.subscribe(() => {
        if (this.serverErrors()[field]) this.serverErrors.update(errors => { const next = { ...errors }; delete next[field]; return next; });
      });
    }
    // The map belongs to one company: a switch drops feedback and input and reads the new company's map.
    effect(() => { this.company.current(); untracked(() => { this.notice.set(null); this.load(); }); });
  }

  canEdit(): boolean { return this.permissions.has('GL.SALES_MAP.EDIT'); }
  account(map: SalesInvoiceAccountMap, field: SalesMapField) { return mappedAccount(map, field); }
  unusable(map: SalesInvoiceAccountMap): boolean { return SALES_MAP_FIELDS.some(field => accountUnusable(mappedAccount(map, field))); }
  label(field: SalesMapField): string { return `fi.salesMap.${FIELD_KEYS[field]}`; }
  hint(field: SalesMapField): string { return `fi.salesMap.${FIELD_KEYS[field]}Hint`; }
  changedAt(map: SalesInvoiceAccountMap): string { return displayTime(map.updatedAt ?? map.createdAt); }

  /** Client rule first (after a save attempt or once touched), then the server reason for the saved attempt. */
  fieldError(field: SalesMapField): string | null {
    const control = this.form.controls[field];
    if ((this.submitted() || control.touched) && control.invalid) {
      return control.hasError('required') || !control.value.trim() ? 'fi.salesMap.required' : 'fi.salesMap.tooLong';
    }
    const reason = this.serverErrors()[field];
    return reason ? `fi.salesMap.reason.${reason}` : null;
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
    for (const field of SALES_MAP_FIELDS) {
      const control = this.form.controls[field];
      if (control.value.trim() === '' && !control.hasError('required')) control.setErrors({ required: true });
    }
    if (this.form.invalid) { this.focusFirstError(); return; }
    const codes = this.form.getRawValue();
    const trimmed: SalesMapCodes = { receivableAccountCode: codes.receivableAccountCode.trim(),
      revenueAccountCode: codes.revenueAccountCode.trim(), outputTaxAccountCode: codes.outputTaxAccountCode.trim() };
    const epoch = ++this.writeEpoch;
    this.saving.set(true); this.notice.set(null); this.clearSaveError();
    this.api.save(saved.version, trimmed).subscribe({
      next: result => { if (epoch !== this.writeEpoch) return;
        this.saving.set(false); this.apply(result.map);
        this.notice.set(result.changed
          ? { type: 'success', key: saved.configured ? 'fi.salesMap.updated' : 'fi.salesMap.created', params: { version: String(result.map.version) } }
          : { type: 'warning', key: 'fi.salesMap.unchanged', params: { version: String(result.map.version) } }); },
      error: (failure: unknown) => { if (epoch !== this.writeEpoch) return;
        this.saving.set(false);
        const key = this.api.errorKey(failure);
        if (key === 'errors.FI.SALES_MAP.VERSION_CONFLICT') {
          // Someone else saved first: show their map; the user's input was not saved and is replaced by the latest codes.
          this.load(key); return;
        }
        this.saveError.set(key); this.saveTraceId.set(apiErrorTraceId(failure));
        this.serverErrors.set(salesMapAccountErrors(failure));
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

  private apply(map: SalesInvoiceAccountMap): void { this.map.set(map); this.reset(map); }

  private reset(map: SalesInvoiceAccountMap | null): void {
    this.form.reset(codesOf(map)); this.submitted.set(false); this.serverErrors.set({}); this.clearSaveError();
  }

  private clearSaveError(): void { this.saveError.set(null); this.saveTraceId.set(null); this.saveDetails.set([]); }
}
