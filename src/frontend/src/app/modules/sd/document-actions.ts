import { ChangeDetectionStrategy, Component, DestroyRef, ElementRef, Injector, afterNextRender, computed, effect, inject, input, output, signal, untracked } from '@angular/core';
import { TranslatePipe } from '@ngx-translate/core';
import { Observable, Subscription, TimeoutError } from 'rxjs';
import { NzAlertModule } from 'ng-zorro-antd/alert';
import { NzButtonModule } from 'ng-zorro-antd/button';
import { PermissionService } from '../../core/auth/permission.service';
import { apiErrorKey, apiErrorTraceId } from '../../core/http/api-error';
import { ApiErrorDisplay } from '../../shared/api-error-display';
import { ErpDialogService } from '../../shared/dialogs/dialog.service';
import { SalesOrderService } from './order.service';
import { SalesQuotationService } from './quotation.service';

export type SalesDocumentKind = 'quotation' | 'order';
export type SalesDocumentAction = 'submit' | 'void' | 'cancel' | 'delete';
/** The saved fields an action needs; both SalesQuotationDetail and SalesOrderDetail satisfy it. */
export interface SalesActionDocument { id: number; documentNo: string; status: string; version: number; isExpired?: boolean }
/** Emitted only for a confirmed outcome; `document` is null after a delete. */
export interface SalesDocumentActionResult { document: SalesActionDocument | null; key: string; params: Record<string, unknown> }

interface ActionRule { action: SalesDocumentAction; permission: string; from: string; to: Record<string, string>; danger: boolean }
const RULES: Record<SalesDocumentKind, ActionRule[]> = {
  quotation: [
    { action: 'submit', permission: 'SAL.QUOTATION.SUBMIT', from: 'Draft', to: { Pending: 'submitted', Approved: 'approved' }, danger: false },
    { action: 'void', permission: 'SAL.QUOTATION.VOID', from: 'Approved', to: { Voided: 'voided' }, danger: true },
    { action: 'delete', permission: 'SAL.QUOTATION.DELETE', from: 'Draft', to: {}, danger: true },
  ],
  order: [
    { action: 'cancel', permission: 'SAL.ORDER.CANCEL', from: 'Approved', to: { Cancelled: 'cancelled' }, danger: true },
    { action: 'delete', permission: 'SAL.ORDER.DELETE', from: 'Draft', to: {}, danger: true },
  ],
};
/** Refusals explained in the words of this action (the shared `errors.*` texts of these codes describe conversion). */
const REFUSALS: Record<string, string> = {
  'SAL.QUOTATION.EXPIRED': 'sd.documentAction.quotation.expired',
  'SAL.QUOTATION.ALREADY_CONVERTED': 'sd.documentAction.quotation.hasOrder',
  'SAL.QUOTATION.EMPTY': 'sd.documentAction.quotation.noLines',
  'SAL.QUOTATION.BASE_CURRENCY_CHANGED': 'sd.documentAction.quotation.baseCurrencyChanged',
  'SAL.ORDER.HAS_DELIVERY': 'sd.documentAction.order.hasDelivery',
};
const MD_CODES = ['MD.CUSTOMER.NOT_APPROVED', 'MD.CUSTOMER.NOT_FOUND', 'MD.ITEM.NOT_FOUND', 'MD.ITEM.INACTIVE',
  'MD.CURRENCY.NOT_FOUND', 'MD.TAX_RATE.NOT_FOUND', 'MD.TAX_RATE.DIRECTION_MISMATCH', 'COMMON.PERMISSION.DENIED'];
const text = (key: string) => `sd.documentAction.${key}`;

/**
 * Lifecycle buttons of a saved quotation (submit, void, delete; REQ_F4112.1.3, interface 2.1) or order (cancel, delete;
 * REQ_F4112.2.6, interface 2.4), ADR-309. Each button needs its own permission and saved status, asks for confirmation
 * and sends the loaded version. Success is reported only for a confirmed reply; an uncertain outcome, a newer version
 * or a changed status pauses every button until the saved document is reloaded.
 */
@Component({
  selector: 'erp-sales-document-actions',
  imports: [TranslatePipe, NzAlertModule, NzButtonModule, ApiErrorDisplay],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @if (rules().length) { <div class="actions">
      @for (rule of rules(); track rule.action) {
        <button nz-button type="button" [nzType]="rule.danger ? 'default' : 'primary'" [nzDanger]="rule.danger" (click)="run(rule)"
          [nzLoading]="acting() === rule.action" [disabled]="locked() || blocked(rule)"
          [attr.aria-describedby]="blocked(rule) ? 'sd-document-action-expired' : null"
          [attr.data-testid]="'sd-' + kind() + '-' + rule.action">{{ key(rule.action) | translate }}</button>
        @if (blocked(rule)) { <span id="sd-document-action-expired" class="hint" data-testid="sd-document-action-expired">{{ 'sd.documentAction.quotation.expired' | translate }}</span> }
      }</div> }
    @if (stale(); as message) { <nz-alert nzType="warning" nzShowIcon role="status" data-testid="sd-document-action-stale" [nzMessage]="message | translate" />
      <div class="actions"><button nz-button type="button" (click)="refreshRequested.emit()" data-testid="sd-document-action-refresh">{{ 'sd.documentAction.refresh' | translate }}</button></div> }
    @if (error(); as failure) { <erp-api-error-display [messageKey]="failure.key" [traceId]="failure.traceId" data-testid="sd-document-action-error" /> }
    @if (unchanged(); as message) { <p class="hint" role="status" data-testid="sd-document-action-unchanged">{{ message | translate }}</p> }`,
  styles: `:host{display:grid;gap:8px;min-width:0}:host:empty{display:none}.actions{display:flex;gap:8px;flex-wrap:wrap;align-items:center}.hint{color:var(--erp-color-text-secondary);margin:0;overflow-wrap:anywhere}button:focus-visible{outline:2px solid var(--erp-color-primary);outline-offset:2px}`,
})
export class SalesDocumentActions {
  private readonly quotations = inject(SalesQuotationService);
  private readonly orders = inject(SalesOrderService);
  private readonly permissions = inject(PermissionService);
  private readonly dialogs = inject(ErpDialogService);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);
  private readonly injector = inject(Injector);
  readonly kind = input.required<SalesDocumentKind>();
  readonly document = input.required<SalesActionDocument>();
  readonly completed = output<SalesDocumentActionResult>();
  readonly refreshRequested = output<void>();
  readonly acting = signal<SalesDocumentAction | null>(null);
  readonly stale = signal<string | null>(null);
  readonly error = signal<{ key: string; traceId: string | null } | null>(null);
  readonly unchanged = signal<string | null>(null);
  readonly rules = computed(() => RULES[this.kind()].filter(rule =>
    rule.from === this.document().status && this.permissions.has(rule.permission)));
  readonly locked = computed(() => this.acting() !== null || this.stale() !== null);
  /** Changes with every loaded document, so an answer to an earlier confirmation is never applied to a later one. */
  private epoch = 0;
  private request?: Subscription;

  constructor() {
    inject(DestroyRef).onDestroy(() => { this.epoch++; this.request?.unsubscribe(); });
    effect(() => { this.document(); untracked(() => { this.epoch++; this.request?.unsubscribe(); this.acting.set(null); this.clear(); }); });
  }

  key(suffix: string): string { return text(`${this.kind()}.${suffix}`); }
  /** An expired quotation cannot be submitted (the server refuses it); the reason is shown next to the button. */
  blocked(rule: ActionRule): boolean { return rule.action === 'submit' && this.document().isExpired === true; }

  run(rule: ActionRule): void {
    if (this.locked() || this.blocked(rule) || !this.rules().includes(rule)) return;
    const saved = this.document(), epoch = this.epoch, { action } = rule;
    this.dialogs.confirm({ titleKey: this.key(`${action}Title`), contentKey: this.key(`${action}Confirm`),
      params: { number: saved.documentNo }, okKey: this.key(action),
      // "Cancel" beside "Cancel order" would be ambiguous.
      cancelKey: action === 'cancel' ? this.key('keep') : undefined, danger: rule.danger }).subscribe(ok => {
      if (!ok || epoch !== this.epoch || this.locked()) return;
      this.clear(); this.acting.set(action);
      this.request = this.send(action, saved).subscribe({
        next: reply => {
          this.acting.set(null);
          if (action === 'delete') {
            this.completed.emit({ document: null, key: this.key('deleted'), params: { number: saved.documentNo } });
            return;
          }
          // Success only for this document, in a newer version and in a status the action can produce.
          const outcome = reply && reply.id === saved.id && reply.version > saved.version ? rule.to[reply.status] : undefined;
          if (!reply || !outcome) { this.pause(text('unknown')); return; }
          this.completed.emit({ document: reply, key: this.key(outcome), params: { number: reply.documentNo, version: reply.version } });
        },
        error: failure => { this.acting.set(null); this.fail(failure, action); },
      });
    });
  }

  private send(action: SalesDocumentAction, saved: SalesActionDocument): Observable<SalesActionDocument | void> {
    if (this.kind() === 'order')
      return action === 'cancel' ? this.orders.cancel(saved.id, saved.version) : this.orders.remove(saved.id, saved.version);
    return action === 'submit' ? this.quotations.submit(saved.id, saved.version)
      : action === 'void' ? this.quotations.void(saved.id, saved.version) : this.quotations.remove(saved.id, saved.version);
  }

  private fail(failure: unknown, action: SalesDocumentAction): void {
    const { status, error: body } = (failure ?? {}) as { status?: number; error?: { errorCode?: unknown } | null };
    if (failure instanceof TimeoutError || status === undefined || status === 0 || status >= 500) {
      if (status && status >= 500) this.error.set({ key: text('serverError'), traceId: apiErrorTraceId(failure) });
      this.pause(text('unknownNetwork')); return;
    }
    const code = typeof body?.errorCode === 'string' ? body.errorCode : '';
    if (code === 'SAL.QUOTATION.NOT_FOUND' || code === 'SAL.ORDER.NOT_FOUND') { this.pause(text('unavailable')); return; }
    if (code === 'SAL.QUOTATION.INVALID_STATUS' || code === 'SAL.ORDER.INVALID_STATUS') { this.pause(text('statusChanged')); return; }
    if (status === 409) { this.pause(text('conflict')); return; }
    this.error.set({ key: REFUSALS[code] ?? apiErrorKey(failure, MD_CODES), traceId: null });
    this.unchanged.set(this.key(`${action}Unchanged`));
  }

  /** Buttons pause until a reload; the disabled button loses focus, so keyboard users land on Refresh. */
  private pause(key: string): void {
    this.stale.set(key);
    afterNextRender(() => this.host.nativeElement.querySelector<HTMLElement>('[data-testid="sd-document-action-refresh"]')?.focus(), { injector: this.injector });
  }
  private clear(): void { this.stale.set(null); this.error.set(null); this.unchanged.set(null); }
}
