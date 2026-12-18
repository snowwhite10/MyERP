import { ChangeDetectionStrategy, Component, input } from '@angular/core';
import { ReactiveFormsModule, ValidatorFn } from '@angular/forms';
import { TranslatePipe } from '@ngx-translate/core';
import { NzAlertModule } from 'ng-zorro-antd/alert';
import { NzButtonModule } from 'ng-zorro-antd/button';
import { NzInputModule } from 'ng-zorro-antd/input';
import { NzTagModule } from 'ng-zorro-antd/tag';
import { HasPermissionDirective } from '../../core/auth/has-permission.directive';
import { ApiErrorDisplay } from '../../shared/api-error-display';

export interface AccountMapViewConfig {
  testId: string;
  translation: string;
  editPermission: string;
  fields: readonly string[];
  maxLength: number;
  crossFieldValidator?: ValidatorFn;
  warning?: {
    matches: (map: unknown) => boolean;
    messageKey: string;
    params: (map: unknown) => Record<string, string>;
  };
}

/** Shared presentation for the company-scoped GL account maps. Each page retains its own API and validation rules. */
@Component({
  selector: 'erp-account-map-view',
  imports: [ReactiveFormsModule, TranslatePipe, NzAlertModule, NzButtonModule, NzInputModule,
    NzTagModule, HasPermissionDirective, ApiErrorDisplay],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @let p = model();
    @let c = config();
    <section class="map-page">
      <header><h1>{{ key('title') | translate }}</h1></header>
      <p class="hint">{{ key('intro') | translate }}</p>
      @if (p.loading()) { <p class="muted" role="status" [attr.data-testid]="id('loading')">{{ key('loading') | translate }}</p> }
      @if (p.error()) {
        <erp-api-error-display [attr.data-testid]="id('error')" [messageKey]="p.error()" [traceId]="p.traceId()" />
        <button nz-button type="button" class="retry" [attr.data-testid]="id('retry')" (click)="p.load()">{{ key('retry') | translate }}</button>
      }
      <div class="live" role="status" aria-live="polite">@if (p.notice(); as message) { <nz-alert [nzType]="message.type" nzShowIcon nzCloseable
        [attr.data-testid]="id('notice')" [attr.data-type]="message.type" [nzMessage]="message.key | translate: message.params" (nzOnClose)="p.notice.set(null)" /> }</div>
      @if (p.map(); as saved) {
        @if (!saved.configured) {
          <nz-alert nzType="warning" nzShowIcon [attr.data-testid]="id('unconfigured')" [nzMessage]="key('unconfigured') | translate"
            [nzDescription]="(p.canEdit() ? key('unconfiguredEdit') : key('unconfiguredView')) | translate" />
        } @else {
          @if (p.unusable(saved)) { <nz-alert nzType="warning" nzShowIcon [attr.data-testid]="id('unusable')"
            [nzMessage]="key('unusable') | translate" /> }
          @if (c.warning; as warning) {
            @if (warning.matches(saved)) { <nz-alert nzType="warning" nzShowIcon [attr.data-testid]="id('receivable-differs')"
              [nzMessage]="warning.messageKey | translate: warning.params(saved)" /> }
          }
          <dl class="accounts" [attr.data-testid]="id('saved')">
            @for (field of c.fields; track field) { @if (p.account(saved, field); as item) {
              <div class="account" [attr.data-testid]="id('saved-' + field)">
                <dt>{{ p.label(field) | translate }}</dt>
                <dd><span class="code" translate="no" [attr.data-testid]="id('code-' + field)">{{ item.code }}</span>
                  @if (item.name !== null) { <span [attr.data-testid]="id('name-' + field)">{{ item.name }}</span> }
                  @else { <nz-tag nzColor="error" [attr.data-testid]="id('missing-' + field)">{{ key('missing') | translate }}</nz-tag> }
                  @if (item.name !== null && !item.isActive) { <nz-tag nzColor="error" [attr.data-testid]="id('inactive-' + field)">{{ key('inactive') | translate }}</nz-tag> }
                  @else if (item.name !== null && !item.isPostable) { <nz-tag nzColor="warning" [attr.data-testid]="id('not-postable-' + field)">{{ key('notPostable') | translate }}</nz-tag> }
                  <span class="muted">{{ p.hint(field) | translate }}</span></dd>
              </div>
            } }
          </dl>
          <p class="muted" [attr.data-testid]="id('version')">{{ key('versionInfo') | translate: { version: saved.version, time: p.changedAt(saved) } }}</p>
        }
        <form class="map-form" *erpHasPermission="c.editPermission" [formGroup]="p.form" (ngSubmit)="p.save()" [attr.data-testid]="id('form')" novalidate>
          <h2>{{ (saved.configured ? key('editTitle') : key('createTitle')) | translate }}</h2>
          @if (p.saveError()) { <erp-api-error-display [attr.data-testid]="id('save-error')" [messageKey]="p.saveError()"
            [traceId]="p.saveTraceId()" [details]="p.saveDetails()" /> }
          @for (field of c.fields; track field) {
            <div class="form-field">
              <label [for]="id('input-' + field)">{{ p.label(field) | translate }} <span class="required" aria-hidden="true">*</span></label>
              <input nz-input [id]="id('input-' + field)" [attr.name]="field" [formControlName]="field" autocomplete="off" spellcheck="false"
                [attr.maxlength]="c.maxLength" required [attr.data-testid]="id('input-' + field)"
                [attr.aria-invalid]="!!p.fieldError(field)" [nzStatus]="p.fieldError(field) ? 'error' : ''" [attr.aria-describedby]="id('help-' + field)" />
              <span class="muted" [id]="id('help-' + field)">{{ p.hint(field) | translate }}</span>
              @if (p.fieldError(field); as reason) { <p class="field-error" role="alert" [attr.data-testid]="id('field-error-' + field)">{{ reason | translate: { max: c.maxLength } }}</p> }
            </div>
          }
          <div class="form-actions">
            <button nz-button nzType="primary" type="submit" [attr.data-testid]="id('save')" [nzLoading]="p.saving()">{{ key('save') | translate }}</button>
            <button nz-button type="button" [attr.data-testid]="id('undo')" [disabled]="p.saving() || !p.form.dirty"
              [attr.title]="p.form.dirty ? null : (key('undoDisabled') | translate)" (click)="p.undo()">{{ key('undo') | translate }}</button>
          </div>
          <p class="muted">{{ key('saveHint') | translate }}</p>
        </form>
      }
    </section>`,
  styles: `.live{display:contents}.map-page{display:grid;gap:16px;color:var(--erp-color-text);min-width:0;max-width:880px}h1,h2{margin:0}h2{font-size:16px}.hint,.muted{margin:0;color:var(--erp-color-text-secondary)}.muted{font-size:12px}.retry{justify-self:start}.accounts{display:grid;gap:12px;margin:0;padding:16px;border:1px solid var(--erp-color-border);border-radius:8px;background:var(--erp-color-bg-container)}.account{display:grid;grid-template-columns:minmax(120px,180px) 1fr;gap:8px}.account dt{font-weight:600}.account dd{margin:0;display:flex;flex-wrap:wrap;gap:8px;align-items:center;min-width:0;overflow-wrap:anywhere}.account dd .muted{flex-basis:100%}.code{font-variant-numeric:tabular-nums;font-weight:600}.map-form{display:grid;gap:12px;padding:16px;border:1px solid var(--erp-color-border);border-radius:8px;background:var(--erp-color-bg-container)}.form-field{display:grid;gap:4px;max-width:420px}.form-actions{display:flex;gap:8px;flex-wrap:wrap}.required,.field-error{color:var(--erp-color-error-text)}.field-error{margin:0}button:focus-visible,input:focus-visible{outline:2px solid var(--erp-color-primary);outline-offset:2px}@media (max-width:600px){.account{grid-template-columns:1fr}}`,
})
export class AccountMapView {
  readonly config = input.required<AccountMapViewConfig>();
  // The three page controllers have different mapped-account and form types; their public view contracts are identical.
  // eslint-disable-next-line @typescript-eslint/no-explicit-any
  readonly model = input.required<any>();
  id(suffix: string): string { return `${this.config().testId}-${suffix}`; }
  key(suffix: string): string { return `${this.config().translation}.${suffix}`; }
}
