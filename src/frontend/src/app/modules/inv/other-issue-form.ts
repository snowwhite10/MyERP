import { ChangeDetectionStrategy, ChangeDetectorRef, Component, ElementRef, HostListener, effect, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { NzAlertModule } from 'ng-zorro-antd/alert';
import { NzButtonModule } from 'ng-zorro-antd/button';
import { NzInputModule } from 'ng-zorro-antd/input';
import { CompanyContextService } from '../../core/company/company-context.service';
import { InventoryOption, InventorySavedReferences, InventorySelectionOptionsService } from './selection-options.service';
import { OtherIssueService, IssueDraft, IssueLineDraft, validIssueLine } from './other-issue.service';
import { TrackingInput } from './tracking-input';
import { duplicateSerialAcrossLines, trackingError } from './tracking';
import { HasUnsavedChanges } from '../../shared/document-page/unsaved-changes.guard';
import { apiErrorTraceId } from '../../core/http/api-error';

const blankLine = (): IssueLineDraft => ({ itemId: null, warehouseId: null, locationId: null, quantity: '', unitCost: '0' });

@Component({
  selector: 'erp-other-issue-form',
  imports: [FormsModule, RouterLink, TranslatePipe, NzAlertModule, NzButtonModule, NzInputModule, TrackingInput],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <section class="issue-form"><header><h1>{{ (id ? 'inv.issue.edit' : 'inv.issue.new') | translate }}</h1>
      <a routerLink="/inv/other-issues">{{ 'inv.issue.back' | translate }}</a></header>
      @if (error()) { <nz-alert nzType="error" nzShowIcon data-testid="inv-issue-error" [nzMessage]="error()! | translate"
        [nzDescription]="errorTraceId() ? ('common.state.traceId' | translate) + ': ' + errorTraceId() : null" /> }
      <div class="head"><label>{{ 'inv.issue.date' | translate }} * <input nz-input type="date" name="businessDate" autocomplete="off" [(ngModel)]="draft.businessDate" (ngModelChange)="onDraftChanged()" required [attr.aria-invalid]="fieldError('date') ? 'true' : null" data-testid="inv-issue-date" />
        @if (fieldError('date')) { <span class="field-error" role="alert">{{ fieldError('date')! | translate }}</span> }</label>
        <label class="remark">{{ 'inv.issue.remark' | translate }} <input nz-input name="remark" autocomplete="off" [(ngModel)]="draft.remark" (ngModelChange)="onDraftChanged()" maxlength="500" data-testid="inv-issue-remark" /></label></div>
      <h2>{{ 'inv.issue.lines' | translate }}</h2>
      <div class="line-head"><span>{{ 'inv.issue.item' | translate }} *</span><span>{{ 'inv.issue.warehouse' | translate }} *</span>
        <span>{{ 'inv.issue.location' | translate }}</span><span>{{ 'inv.issue.quantity' | translate }} *</span><span>{{ 'inv.issue.estimatedUnitCost' | translate }} *</span><span></span></div>
      @for (line of draft.lines; track $index; let index = $index) {
        <div class="line" [attr.data-testid]="'inv-issue-line-' + index">
          <div class="field"><button nz-button type="button" [attr.title]="label(items(), line.itemId)" [attr.aria-label]="'inv.issue.item' | translate" aria-required="true" [attr.aria-invalid]="fieldError(index + '-item') ? 'true' : null" (click)="chooseItem(line)">{{ label(items(), line.itemId) }}</button>
            @if (fieldError(index + '-item')) { <span class="field-error" role="alert">{{ fieldError(index + '-item')! | translate }}</span> }</div>
          <div class="field"><button nz-button type="button" [attr.title]="label(warehouses(), line.warehouseId)" [attr.aria-label]="'inv.issue.warehouse' | translate" aria-required="true" [attr.aria-invalid]="fieldError(index + '-warehouse') ? 'true' : null" (click)="chooseWarehouse(line)">{{ label(warehouses(), line.warehouseId) }}</button>
            @if (fieldError(index + '-warehouse')) { <span class="field-error" role="alert">{{ fieldError(index + '-warehouse')! | translate }}</span> }</div>
          <button nz-button type="button" [disabled]="!line.warehouseId" [attr.title]="line.warehouseId ? label(locations(), line.locationId) : ('inv.selection.chooseWarehouseFirst' | translate)" [attr.aria-label]="'inv.issue.location' | translate" (click)="chooseLocation(line)">{{ label(locations(), line.locationId) }}</button>
          <div class="field"><input nz-input type="text" inputmode="decimal" [attr.name]="'quantity-' + index" autocomplete="off" spellcheck="false" [(ngModel)]="line.quantity" (ngModelChange)="onDraftChanged()" [attr.aria-label]="'inv.issue.quantity' | translate" required [attr.aria-invalid]="fieldError(index + '-quantity') ? 'true' : null" />
            @if (fieldError(index + '-quantity')) { <span class="field-error" role="alert">{{ fieldError(index + '-quantity')! | translate }}</span> }</div>
          <div class="field"><input nz-input type="text" inputmode="decimal" [attr.name]="'unitCost-' + index" autocomplete="off" spellcheck="false" [(ngModel)]="line.unitCost" (ngModelChange)="onDraftChanged()" [attr.aria-label]="'inv.issue.estimatedUnitCost' | translate" required [attr.aria-invalid]="fieldError(index + '-unitCost') ? 'true' : null" />
            @if (fieldError(index + '-unitCost')) { <span class="field-error" role="alert">{{ fieldError(index + '-unitCost')! | translate }}</span> }</div>
          <button nz-button class="remove-line" type="button" [attr.aria-label]="'inv.issue.removeLine' | translate" (click)="removeLine(index)">×</button>
          @if (mode(line) !== 'None') { <erp-tracking-input class="tracking" [mode]="mode(line)" [quantity]="line.quantity"
            [rows]="line.tracking ?? []" [incoming]="false" (rowsChange)="line.tracking = $event; onDraftChanged()" /> }
        </div>
      }
      <div class="actions"><button nz-button type="button" (click)="addLine()">{{ 'inv.issue.addLine' | translate }}</button>
        <button nz-button nzType="primary" type="button" data-testid="inv-issue-save" [disabled]="saving()" (click)="save()">{{ 'inv.issue.save' | translate }}</button></div>
    </section>
  `,
  styles: `.issue-form{display:grid;gap:16px;color:var(--erp-color-text)}header,.head,.actions{display:flex;gap:16px;align-items:center;flex-wrap:wrap}.head .remark{flex:1 1 320px;min-width:0}header{justify-content:space-between}h1{margin:0;font-size:20px}h2{font-size:16px}.head label,.field{display:grid;gap:4px;min-width:0}.field-error{color:var(--erp-color-error-text);font-size:12px}.line,.line-head{display:grid;grid-template-columns:2fr 2fr 2fr 1fr 1fr 40px;gap:8px;align-items:start}.line button,.line input{min-width:0;width:100%}.line button{height:auto;min-height:32px;white-space:normal;overflow-wrap:anywhere;line-height:1.4;padding-block:4px}.line .remove-line{padding:0;overflow:visible}.tracking{grid-column:1/-1}@media(max-width:900px){.line,.line-head{grid-template-columns:repeat(2,minmax(0,1fr))}}`,
})
export class OtherIssueForm implements HasUnsavedChanges {
  private readonly route = inject(ActivatedRoute); private readonly router = inject(Router);
  private readonly api = inject(OtherIssueService); private readonly selection = inject(InventorySelectionOptionsService);
  private readonly company = inject(CompanyContextService);
  private readonly cdr = inject(ChangeDetectorRef);
  private readonly translate = inject(TranslateService);
  private readonly host = inject(ElementRef<HTMLElement>);
  readonly id = Number(this.route.snapshot.paramMap.get('id')) || null;
  readonly error = signal<string | null>(null); readonly saving = signal(false);
  readonly errorTraceId = signal<string | null>(null);
  readonly fieldErrors = signal<Record<string, string>>({});
  readonly items = signal<InventoryOption[]>([]); readonly warehouses = signal<InventoryOption[]>([]);
  readonly locations = signal<InventoryOption[]>([]);
  private contextRevision = 0;
  private version = 0;
  private savedDraft = '';
  private saveSucceeded = false;
  draft: IssueDraft = { businessDate: '', remark: '', lines: [blankLine()] };
  constructor() { this.savedDraft = JSON.stringify(this.draft); effect(() => { this.company.current(); const revision = ++this.contextRevision; this.items.set([]); this.warehouses.set([]); this.locations.set([]); if (this.id) this.load(revision); }); }
  private load(revision: number): void { this.loadSaved(revision); this.api.get(this.id!).subscribe({ next: d => { if (revision !== this.contextRevision) return;
    this.version = d.version; this.draft = { businessDate: d.businessDate, remark: d.remark ?? '', lines: d.lines.map(l => ({
      itemId: l.itemId, warehouseId: l.warehouseId, locationId: l.locationId,
      quantity: String(l.quantity), unitCost: String(l.unitCost), tracking: l.tracking?.map(t => ({
        lotNo: t.lotNo, serialNo: t.serialNo, quantity: String(t.quantity), })) ?? [],
    })) }; this.savedDraft = JSON.stringify(this.draft); this.cdr.markForCheck();
  }, error: e => { if (revision === this.contextRevision) this.error.set(this.api.errorKey(e)); } }); }
  private loadSaved(revision: number): void { this.selection.saved('other-issues', this.id!).subscribe({
    next: (refs: InventorySavedReferences) => { if (revision !== this.contextRevision) return;
      this.items.update(current => [...refs.items.filter(x => !current.some(y => y.id === x.id)), ...current]);
      this.warehouses.update(current => [...refs.warehouses.filter(x => !current.some(y => y.id === x.id)), ...current]);
      this.locations.update(current => [...refs.locations.filter(x => !current.some(y => y.id === x.id)), ...current]); },
    error: e => { if (revision === this.contextRevision) this.error.set(this.api.errorKey(e)); },
  }); }
  label(options: InventoryOption[], id: number | null): string {
    const option = options.find(x => x.id === id);
    return option ? `${option.code} · ${option.name}${option.isActive === false ? ` (${this.translate.instant('inv.selection.inactive')})` : ''}` : '—';
  }
  chooseItem(line: IssueLineDraft): void { const revision = this.contextRevision; this.selection.choose('item').subscribe(rows => {
    if (!rows?.[0] || revision !== this.contextRevision) return;
    if (line.itemId !== rows[0].id) line.tracking = [];
    line.itemId = rows[0].id; this.onDraftChanged(); this.items.update(old => [...old.filter(x => x.id !== rows[0].id), rows[0]]); this.cdr.markForCheck();
  }); }
  chooseWarehouse(line: IssueLineDraft): void { const revision = this.contextRevision; this.selection.choose('warehouse').subscribe(rows => {
    if (!rows?.[0] || revision !== this.contextRevision) return;
    if (line.warehouseId !== rows[0].id) line.locationId = null;
    line.warehouseId = rows[0].id; this.onDraftChanged(); this.warehouses.update(old => [...old.filter(x => x.id !== rows[0].id), rows[0]]); this.cdr.markForCheck();
  }); }
  chooseLocation(line: IssueLineDraft): void { if (!line.warehouseId) return; const warehouseId = line.warehouseId; const revision = this.contextRevision; this.selection.choose('location', warehouseId).subscribe(rows => {
    if (!rows?.[0] || line.warehouseId !== warehouseId || revision !== this.contextRevision) return;
    line.locationId = rows[0].id; this.onDraftChanged(); this.locations.update(old => [...old.filter(x => x.id !== rows[0].id), rows[0]]); this.cdr.markForCheck();
  }); }
  addLine(): void { this.draft.lines.push(blankLine()); this.onDraftChanged(); }
  removeLine(index: number): void { this.draft.lines.splice(index, 1); this.onDraftChanged(); }
  mode(line: IssueLineDraft): 'None' | 'Lot' | 'Serial' { return this.items().find(x => x.id === line.itemId)?.trackingMode ?? 'None'; }
  fieldError(key: string): string | null { return this.fieldErrors()[key] ?? null; }
  onDraftChanged(): void { this.fieldErrors.set({}); this.error.set(null); this.errorTraceId.set(null); }
  hasUnsavedChanges(): boolean { return !this.saveSucceeded && JSON.stringify(this.draft) !== this.savedDraft; }
  @HostListener('window:beforeunload', ['$event']) beforeUnload(event: BeforeUnloadEvent): void {
    if (this.hasUnsavedChanges()) event.preventDefault();
  }
  save(): void {
    if (this.saving()) return;
    const errors: Record<string, string> = {};
    if (!this.draft.businessDate) errors['date'] = 'inv.issue.validation.dateRequired';
    this.draft.lines.forEach((line, index) => {
      if (!line.itemId) errors[`${index}-item`] = 'inv.issue.validation.itemRequired';
      if (!line.warehouseId) errors[`${index}-warehouse`] = 'inv.issue.validation.warehouseRequired';
      if (!/^(?:0|[1-9]\d*)(?:\.\d{1,6})?$/.test(line.quantity) || Number(line.quantity) <= 0) errors[`${index}-quantity`] = 'inv.issue.validation.quantityInvalid';
      if (!/^(?:0|[1-9]\d*)(?:\.\d{1,6})?$/.test(line.unitCost)) errors[`${index}-unitCost`] = 'inv.issue.validation.unitCostInvalid';
    });
    this.fieldErrors.set(errors);
    if (!this.draft.businessDate || !this.draft.lines.length || !this.draft.lines.every(validIssueLine)) {
      this.error.set('inv.issue.invalid');
      const first = Object.keys(errors)[0];
      setTimeout(() => { const field = first === 'date' ? '[data-testid="inv-issue-date"]' : `[data-testid="inv-issue-line-${first.split('-')[0]}"] [aria-invalid="true"]`;
        const input = this.host.nativeElement.querySelector(field) as HTMLElement | null; input?.focus(); input?.scrollIntoView({ block: 'center' }); });
      return;
    }
    const trackingIssue = this.draft.lines.map(line => trackingError(this.mode(line), line.quantity, line.tracking ?? [], false)).find(Boolean);
    if (trackingIssue) { this.error.set(trackingIssue); return; }
    if (duplicateSerialAcrossLines(this.draft.lines)) { this.error.set('inv.tracking.duplicate'); return; }
    this.error.set(null); this.errorTraceId.set(null); this.saving.set(true);
    const action = this.id ? this.api.update(this.id, this.version, this.draft) : this.api.create(this.draft);
    action.subscribe({ next: () => { this.saving.set(false); this.saveSucceeded = true; void this.router.navigateByUrl('/inv/other-issues'); },
      error: e => { this.saving.set(false); this.error.set(this.api.errorKey(e)); this.errorTraceId.set(apiErrorTraceId(e)); } });
  }
}
