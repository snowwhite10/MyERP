import { afterNextRender, ChangeDetectionStrategy, Component, ElementRef, inject, Injector, input, output, signal, viewChild } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { TranslatePipe } from '@ngx-translate/core';
import { NzAlertModule } from 'ng-zorro-antd/alert';
import { NzButtonModule } from 'ng-zorro-antd/button';
import { NzInputModule } from 'ng-zorro-antd/input';
import { apiErrorTraceId } from '../../core/http/api-error';
import { ApiErrorDisplay } from '../../shared/api-error-display';
import { OTHER_COLLECTION_MAP_CODE_MAX, OtherCollectionMapRow, OtherCollectionService, otherCollectionMapStateKey } from './other-collection.service';

/** Errors that mean the held row no longer matches the server: close the form and re-read the map. */
const RELOAD_STATUSES = new Set([404, 409]);

/**
 * WU-FI-007c3 Other Collection Income Account Maintenance (6.35, REQ_F4116.2.7, BR-FI-052): one row per MD income category
 * (inactive and unconfigured included) with its mapped Revenue account and posting readiness; a GL.OTHER_COLLECTION_MAP.EDIT
 * user changes one category at a time with the held row version. The page owns the map read (`rows`) and re-reads it on
 * `changed`; `changed=false` is a warning, account refusals are field messages and 404/409 close the form.
 */
@Component({
  selector: 'erp-other-collection-map-editor',
  imports: [FormsModule, TranslatePipe, NzAlertModule, NzButtonModule, NzInputModule, ApiErrorDisplay],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <section class="map-panel" data-testid="fi-oc-map-panel" aria-labelledby="fi-oc-map-title">
      <header><h2 id="fi-oc-map-title">{{ 'fi.otherCollection.mapEditor.title' | translate }}</h2>
        <button nz-button type="button" (click)="dismissed.emit()" data-testid="fi-oc-map-close">{{ 'fi.otherCollection.close' | translate }}</button></header>
      <p class="hint">{{ 'fi.otherCollection.mapEditor.hint' | translate }}</p>
      @if (!canEdit()) { <p class="hint" data-testid="fi-oc-map-readonly">{{ 'fi.otherCollection.mapEditor.readOnly' | translate }}</p> }
      @if (notice(); as message) { <nz-alert [nzType]="message.changed ? 'success' : 'warning'"
        [nzMessage]="(message.changed ? 'fi.otherCollection.mapEditor.saved' : 'fi.otherCollection.mapEditor.unchanged') | translate: message"
        nzShowIcon role="status" aria-live="polite" data-testid="fi-oc-map-notice" /> }
      @if (error()) { <erp-api-error-display [messageKey]="error()!" [traceId]="traceId()" data-testid="fi-oc-map-error" /> }
      @if (failed()) { <erp-api-error-display messageKey="fi.otherCollection.mapEditor.loadFailed" [traceId]="failedTraceId()" data-testid="fi-oc-map-failed" />
        <button nz-button type="button" class="reload" (click)="changed.emit()" data-testid="fi-oc-map-reload">{{ 'fi.otherCollection.retry' | translate }}</button> }
      @else if (loading() && !rows().length) { <p aria-live="polite">{{ 'fi.otherCollection.mapEditor.loading' | translate }}</p> }
      @else if (!rows().length) { <p data-testid="fi-oc-map-empty">{{ 'fi.otherCollection.mapEditor.empty' | translate }}</p> }
      @else { <div class="table-scroll"><table><thead><tr><th scope="col">{{ 'fi.otherCollection.category' | translate }}</th>
        <th scope="col">{{ 'fi.otherCollection.mapEditor.account' | translate }}</th><th scope="col">{{ 'fi.otherCollection.mapEditor.state' | translate }}</th>
        @if (canEdit()) { <th scope="col"><span class="sr-only">{{ 'fi.otherCollection.mapEditor.action' | translate }}</span></th> }</tr></thead><tbody>
        @for (row of rows(); track row.incomeCategoryId) { <tr [attr.data-testid]="'fi-oc-map-row-' + row.incomeCategoryId" [class.selected]="selected()?.incomeCategoryId === row.incomeCategoryId">
          <td translate="no">{{ categoryLabel(row) }}</td>
          <td translate="no">{{ row.incomeAccount ? (row.incomeAccount.code ?? '#' + row.incomeAccount.id) + ' · ' + (row.incomeAccount.name ?? '') : '—' }}</td>
          <td>{{ stateKey(row) | translate }}</td>
          @if (canEdit()) { <td><button nz-button type="button" [attr.data-testid]="'fi-oc-map-edit-' + row.incomeCategoryId"
            [attr.aria-label]="(actionKey(row) | translate) + ' ' + categoryLabel(row)" (click)="begin(row)">{{ actionKey(row) | translate }}</button></td> }
        </tr> }</tbody></table></div> }
      @if (selected(); as row) { <form (ngSubmit)="save()" class="edit" novalidate data-testid="fi-oc-map-form">
        <h3 translate="no">{{ categoryLabel(row) }}</h3>
        <label for="fi-oc-map-code">{{ 'fi.otherCollection.mapEditor.accountCode' | translate }}</label>
        <input #codeInput nz-input id="fi-oc-map-code" name="accountCode" autocomplete="off" spellcheck="false" [maxlength]="maxLength"
          [ngModel]="code" (ngModelChange)="code = $event; fieldError.set(null)" [attr.aria-invalid]="!!fieldError()"
          [attr.aria-describedby]="fieldError() ? 'fi-oc-map-code-error' : 'fi-oc-map-code-hint'" data-testid="fi-oc-map-code" />
        @if (fieldError(); as reason) { <small id="fi-oc-map-code-error" class="field-error" role="alert" data-testid="fi-oc-map-code-error">{{ reason | translate }}</small> }
        @else { <small id="fi-oc-map-code-hint" class="code-hint">{{ 'fi.otherCollection.mapEditor.codeHint' | translate }}</small> }
        <div class="actions"><button nz-button nzType="primary" type="submit" [disabled]="busy()" [nzLoading]="busy()" data-testid="fi-oc-map-save">
          {{ (busy() ? 'fi.otherCollection.saving' : 'fi.otherCollection.mapEditor.save') | translate }}</button>
          <button nz-button type="button" (click)="cancel()" data-testid="fi-oc-map-cancel">{{ 'fi.otherCollection.cancel' | translate }}</button></div>
      </form> }
    </section>`,
  styles: `:host{display:block;min-width:0}.map-panel{display:grid;gap:12px;padding:24px;border:1px solid var(--erp-color-border);border-radius:8px;background:var(--erp-color-bg-container);color:var(--erp-color-text);min-width:0}header{display:flex;justify-content:space-between;align-items:center;gap:16px;flex-wrap:wrap}h2{font-size:18px;margin:0;text-wrap:balance}h3{font-size:16px;margin:0}p{margin:0}.hint,.code-hint{color:var(--erp-color-text-secondary)}.reload{justify-self:start}.table-scroll{overflow-x:auto;overscroll-behavior-inline:contain}table{width:100%;min-width:650px;border-collapse:collapse}th,td{text-align:left;padding:8px;border-bottom:1px solid var(--erp-color-border);overflow-wrap:anywhere}tr.selected td{background:var(--erp-color-bg-body)}.edit{display:grid;gap:6px;max-width:420px}.actions{display:flex;gap:8px;margin-top:6px}.field-error{color:var(--erp-color-error-text)}.sr-only{position:absolute;width:1px;height:1px;overflow:hidden;clip:rect(0 0 0 0);white-space:nowrap}input:focus-visible,button:focus-visible{outline:2px solid var(--erp-color-primary);outline-offset:2px}`,
})
export class OtherCollectionMapEditor {
  readonly rows = input.required<OtherCollectionMapRow[]>();
  readonly canEdit = input(false);
  /** The page is (re)reading the map. */
  readonly loading = input(false);
  /** The page's map read failed; the editor offers a reload instead of an empty list. */
  readonly failed = input(false);
  /** Trace ID of the failed map read (500), shown so the failure can be reported. */
  readonly failedTraceId = input<string | null>(null);
  /** A committed change, a stale row (404/409) or a reload request: the page re-reads list and map. */
  readonly changed = output<void>();
  readonly dismissed = output<void>();
  private readonly api = inject(OtherCollectionService);
  private readonly injector = inject(Injector);
  private readonly codeInput = viewChild<ElementRef<HTMLInputElement>>('codeInput');
  readonly maxLength = OTHER_COLLECTION_MAP_CODE_MAX;
  readonly selected = signal<OtherCollectionMapRow | null>(null);
  readonly busy = signal(false);
  readonly error = signal<string | null>(null);
  readonly traceId = signal<string | null>(null);
  /** Client rule or server reason for the typed code; cleared as soon as the code is edited. */
  readonly fieldError = signal<string | null>(null);
  readonly notice = signal<{ changed: boolean; category: string; account: string } | null>(null);
  code = '';

  stateKey(row: OtherCollectionMapRow): string { return otherCollectionMapStateKey(row); }
  /** Visible row action; the accessible name repeats it and adds the category (label in name). */
  actionKey(row: OtherCollectionMapRow): string { return row.configured ? 'fi.otherCollection.edit' : 'fi.otherCollection.mapEditor.setUp'; }
  categoryLabel(row: OtherCollectionMapRow): string {
    return row.incomeCategoryCode ? `${row.incomeCategoryCode} · ${row.incomeCategoryName ?? ''}` : `#${row.incomeCategoryId}`;
  }
  begin(row: OtherCollectionMapRow): void {
    if (!this.canEdit()) return;
    this.selected.set(row); this.code = row.incomeAccount?.code ?? '';
    this.fieldError.set(null); this.error.set(null); this.traceId.set(null); this.notice.set(null);
    afterNextRender(() => this.codeInput()?.nativeElement.focus(), { injector: this.injector });
  }
  cancel(): void { this.selected.set(null); this.fieldError.set(null); }
  save(): void {
    const row = this.selected();
    if (!row || !this.canEdit() || this.busy()) return;
    const code = this.code.trim();
    if (!code || code.length > this.maxLength) {
      this.fieldError.set('fi.otherCollection.mapEditor.codeInvalid'); this.codeInput()?.nativeElement.focus(); return;
    }
    this.busy.set(true); this.error.set(null); this.traceId.set(null); this.fieldError.set(null); this.notice.set(null);
    this.api.saveMap(row.incomeCategoryId, row.version, code).subscribe({
      next: result => {
        this.busy.set(false); this.selected.set(null);
        const account = result.row?.incomeAccount?.code ?? code;
        this.notice.set({ changed: result.changed, category: this.categoryLabel(row), account });
        this.changed.emit();
      },
      error: (failure: unknown) => {
        this.busy.set(false);
        const field = this.api.mapFieldErrorKey(failure);
        if (field) { this.fieldError.set(field); this.codeInput()?.nativeElement.focus(); return; }
        this.error.set(this.api.mapErrorKey(failure)); this.traceId.set(apiErrorTraceId(failure));
        if (RELOAD_STATUSES.has((failure as { status?: number } | null)?.status ?? -1)) { this.selected.set(null); this.changed.emit(); }
      },
    });
  }
}
