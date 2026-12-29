import { HttpErrorResponse } from '@angular/common/http';
import { Directive, effect, inject, Injector, signal, Type, untracked } from '@angular/core';
import { TranslateService } from '@ngx-translate/core';
import { Subscription } from 'rxjs';
import { PermissionService } from '../../core/auth/permission.service';
import { CompanyContextService } from '../../core/company/company-context.service';
import { apiErrorKey, apiErrorTraceId, VALIDATION_ERROR_KEY } from '../../core/http/api-error';
import { LanguageService } from '../../core/i18n/language.service';
import { displayTime, validIsoDate } from '../../shared/date';
import { formatDecimalText } from '../../shared/decimal-text';
import { ErpDialogService } from '../../shared/dialogs/dialog.service';
import { saveBlob } from '../../shared/export/csv-export';
import { BusinessPartner, BusinessPartnerService } from '../../modules/md/business-partner.service';
import { checkStatementExport, STATEMENT_PAGE_SIZE, StatementCriteria, StatementKind, StatementLine, StatementPage, StatementService } from './statement.service';
import { statementSourceTypeKey } from './source-documents';

type PartnerLabel = Pick<BusinessPartner, 'id' | 'code' | 'name'>;
type Failure = { key: string; trace: string | null; expired: boolean };

/** Party-specific wording; everything else on the two statement pages is shared (`layout.statement.*`). */
export interface StatementKeys {
  title: string; readOnly: string; party: string; noParty: string; choose: string; required: string;
  notFound: string; prompt: string; charges: string; allocations: string; exportDenied: string;
  /** Translation key per FI movement kind shown on this statement. */
  kinds: Readonly<Record<string, string>>;
}

/** What differs between the client (FI AR) and supplier (FI AP) statements (WU-FI-009b3). */
export interface StatementPageConfig {
  kind: StatementKind;
  /** `data-testid` of the page section. */
  testId: string;
  /** Both the BI page grant and the FI owner grant are needed to view (ADR-261). */
  viewPermissions: readonly [string, string];
  exportPermission: string;
  /** MD partner list used by the picker. */
  partners: Type<BusinessPartnerService>;
  /** Client statements show AR credit notes; AP has no credit movements. */
  showCredits: boolean;
  keys: StatementKeys;
}

/**
 * FI totals credits and allocations as positive magnitudes (closing = opening + charges - credits - allocations,
 * FiStatementRules), while lines carry the signed effect. The summary shows the signed effect too, so the figures on
 * screen add up to the closing balance. Exact text negation; no number conversion.
 */
export function statementReduction(value: string): string {
  const text = value.trim();
  if (/^-?0*(\.0*)?$/.test(text)) return '0';
  return text.startsWith('-') ? text.slice(1) : `-${text}`;
}

/** Inclusive day count of a `yyyy-MM-dd` range; NaN when either date is invalid. */
export function statementRangeDays(from: string, through: string): number {
  if (!validIsoDate(from) || !validIsoDate(through)) return Number.NaN;
  return (Date.parse(`${through}T00:00:00Z`) - Date.parse(`${from}T00:00:00Z`)) / 86400000 + 1;
}

/** Server time with its own offset (`2026-12-10 19:53:00 +08:00`); never converted to the browser zone. */
export function statementCutoff(value: string): string {
  const offset = /(Z|[+-]\d{2}:\d{2})$/.exec(value)?.[1] ?? '';
  return `${displayTime(value, true)}${offset ? ' ' + (offset === 'Z' ? 'UTC' : offset) : ''}`;
}

/** Shared template of the BI statement pages (interfaces 4.4.1.6.15 and 6.16). */
export const STATEMENT_TEMPLATE = `
    <section class="statement" [attr.data-testid]="cfg.testId">
      <h1>{{ cfg.keys.title | translate }}</h1>
      <p class="muted">{{ cfg.keys.readOnly | translate }}</p>
      <div class="filters">
        <div class="field"><span id="bi-stmt-partner-label">{{ cfg.keys.party | translate }} <span aria-hidden="true">*</span></span>
          <div class="picker" role="group" aria-labelledby="bi-stmt-partner-label">
            <span [attr.translate]="partner() ? 'no' : null" data-testid="bi-stmt-partner">{{ partner() ? partner()!.code + ' · ' + partner()!.name : (cfg.keys.noParty | translate) }}</span>
            <button nz-button type="button" (click)="pickPartner()" data-testid="bi-stmt-partner-pick">{{ cfg.keys.choose | translate }}</button>
          </div>
        </div>
        <label>{{ 'layout.statement.from' | translate }} *<input type="date" name="from" autocomplete="off" [(ngModel)]="from" (ngModelChange)="clear()" data-testid="bi-stmt-from" /></label>
        <label>{{ 'layout.statement.through' | translate }} *<input type="date" name="through" autocomplete="off" [(ngModel)]="through" (ngModelChange)="clear()" data-testid="bi-stmt-through" /></label>
        <button nz-button nzType="primary" type="button" [disabled]="loading()" (click)="load()" data-testid="bi-stmt-load">{{ (loading() ? 'layout.statement.loading' : 'layout.statement.load') | translate }}</button>
        @if (canExport()) {
          <button nz-button type="button" [disabled]="!statement() || exporting() || loading()" (click)="exportCsv()" data-testid="bi-stmt-export">{{ (exporting() ? 'layout.statement.exporting' : 'layout.statement.export') | translate }}</button>
        } @else {
          <button nz-button type="button" disabled aria-describedby="bi-stmt-export-reason" data-testid="bi-stmt-export">{{ 'layout.statement.export' | translate }}</button>
          <span id="bi-stmt-export-reason" class="muted" data-testid="bi-stmt-export-reason">{{ cfg.keys.exportDenied | translate }}</span>
        }
      </div>
      @if (inputKey()) { <p class="field-error" role="alert" data-testid="bi-stmt-input-error">{{ inputKey()! | translate }}</p> }
      @if (failure(); as f) {
        <nz-alert nzType="error" nzShowIcon aria-live="polite" [nzMessage]="message(f)" data-testid="bi-stmt-error" />
        @if (f.expired) { <button nz-button type="button" (click)="recapture()" [disabled]="loading()" class="recapture" data-testid="bi-stmt-recapture">{{ 'layout.statement.recapture' | translate }}</button> }
      }
      @if (notice(); as n) { <nz-alert nzType="success" nzShowIcon aria-live="polite" [nzMessage]="'layout.statement.exported' | translate: { count: n.count }" data-testid="bi-stmt-notice" /> }
      @if (statement(); as s) {
        <dl class="summary" data-testid="bi-stmt-summary">
          <div><dt>{{ cfg.keys.party | translate }}</dt><dd translate="no" data-testid="bi-stmt-summary-partner">{{ appliedPartner()?.code }} · {{ appliedPartner()?.name }}</dd></div>
          <div><dt>{{ 'layout.statement.period' | translate }}</dt><dd data-testid="bi-stmt-period">{{ s.from }} – {{ s.through }}</dd></div>
          <div><dt>{{ 'layout.statement.currency' | translate }}</dt><dd translate="no" data-testid="bi-stmt-currency">{{ s.baseCurrency }}</dd></div>
          <div><dt>{{ 'layout.statement.capturedAt' | translate }}</dt><dd data-testid="bi-stmt-captured">{{ cutoff(s.capturedAt) }}</dd></div>
          <div><dt>{{ 'layout.statement.expiresAt' | translate }}</dt><dd data-testid="bi-stmt-expires">{{ cutoff(s.expiresAt) }}</dd></div>
          <div><dt>{{ 'layout.statement.opening' | translate }}</dt><dd class="number" data-testid="bi-stmt-opening">{{ money(s.opening) }}</dd></div>
          <div><dt>{{ cfg.keys.charges | translate }}</dt><dd class="number" data-testid="bi-stmt-charges">{{ money(s.charges) }}</dd></div>
          @if (cfg.showCredits) {
            <div><dt>{{ 'layout.statement.credits' | translate }}</dt><dd class="number" [class.negative]="reduces(s.credits ?? '0')" data-testid="bi-stmt-credits">{{ money(reduction(s.credits ?? '0')) }}</dd></div>
          }
          <div><dt>{{ cfg.keys.allocations | translate }}</dt><dd class="number" [class.negative]="reduces(s.allocations)" data-testid="bi-stmt-allocations">{{ money(reduction(s.allocations)) }}</dd></div>
          <div><dt>{{ 'layout.statement.closing' | translate }}</dt><dd class="number strong" data-testid="bi-stmt-closing">{{ money(s.closing) }}</dd></div>
          <div><dt>{{ 'layout.statement.totalLines' | translate }}</dt><dd data-testid="bi-stmt-total">{{ s.totalLines }}</dd></div>
        </dl>
        @if (s.totalLines === 0) { <p role="status" class="erp-sr-only" data-testid="bi-stmt-empty">{{ 'layout.statement.empty' | translate }}</p> }
      }
      <nz-table #table [nzData]="statement()?.lines ?? []" [nzLoading]="loading()" [nzFrontPagination]="false"
        [nzTotal]="statement()?.totalLines ?? 0" [nzPageIndex]="statement()?.page ?? 1" [nzPageSize]="pageSize"
        (nzPageIndexChange)="goTo($event)" [nzNoResult]="(statement() ? 'layout.statement.empty' : failure() ? 'layout.statement.unavailable' : cfg.keys.prompt) | translate"
        nzSize="small" data-testid="bi-stmt-table">
        <thead><tr>
          <th>{{ 'layout.statement.businessDate' | translate }}</th><th>{{ 'layout.statement.postingTime' | translate }}</th>
          <th>{{ 'layout.statement.movement' | translate }}</th><th>{{ 'layout.statement.source' | translate }}</th>
          <th>{{ 'layout.statement.journal' | translate }}</th>
          <th class="number">{{ 'layout.statement.amount' | translate }}</th><th class="number">{{ 'layout.statement.balance' | translate }}</th>
        </tr></thead>
        <tbody>@for (line of table.data; track line.lineId + '-' + line.movementKind + '-' + line.postingSequence) {
          <tr [attr.data-testid]="'bi-stmt-line-' + line.postingSequence">
            <td>{{ line.businessDate }}</td><td>{{ displayTime(line.postingTime, true) }}</td>
            <td>{{ movement(line.movementKind) }}</td><td class="source" [attr.translate]="line.documentNo ? 'no' : null" [attr.data-testid]="'bi-stmt-source-' + line.lineId">{{ source(line) }}</td><td translate="no">#{{ line.journalId }}</td>
            <td class="number" [class.negative]="line.signedAmount.startsWith('-')">{{ money(line.signedAmount) }}</td>
            <td class="number">{{ money(line.runningBalance) }}</td>
          </tr>
        }</tbody>
      </nz-table>
    </section>
  `;

export const STATEMENT_STYLES = `
    .statement { display: grid; gap: 16px; color: var(--erp-color-text); }
    h1 { font-size: 20px; margin: 0; text-wrap: balance; }
    p { margin: 0; overflow-wrap: anywhere; }
    .muted { color: var(--erp-color-text-secondary); }
    .filters { display: flex; flex-wrap: wrap; align-items: end; gap: 12px; }
    .filters label, .field { display: grid; gap: 4px; }
    .picker { display: flex; align-items: center; gap: 8px; flex-wrap: wrap; }
    input { min-width: 140px; padding: 6px; border: 1px solid var(--erp-color-border); border-radius: 4px;
      background: var(--erp-color-bg-container); color: var(--erp-color-text); }
    input:focus-visible { outline: 2px solid var(--erp-color-primary); }
    .field-error, .negative { color: var(--erp-color-error-text); }
    .summary { display: grid; grid-template-columns: repeat(auto-fit, minmax(min(100%, 200px), 1fr)); gap: 8px 16px; margin: 0; }
    .summary div { display: grid; gap: 2px; }
    dt { color: var(--erp-color-text-secondary); }
    dd { margin: 0; overflow-wrap: anywhere; }
    .number { font-variant-numeric: tabular-nums; text-align: end; }
    .summary .number { text-align: start; }
    .strong { font-weight: 600; }
    .source { white-space: nowrap; }
    .recapture { justify-self: start; }
  `;

/**
 * Read-only BI view of one saved FI statement capture (ADR-261): first load captures without manifestId, later pages
 * and the CSV export reuse the viewed manifestId. Concrete pages only supply a {@link StatementPageConfig}.
 */
@Directive()
export abstract class StatementPageBase {
  private readonly api = inject(StatementService);
  private readonly injector = inject(Injector);
  private readonly dialogs = inject(ErpDialogService);
  private readonly company = inject(CompanyContextService);
  private readonly language = inject(LanguageService);
  private readonly translate = inject(TranslateService);
  private readonly permissions = inject(PermissionService);
  protected readonly displayTime = displayTime;
  readonly pageSize = STATEMENT_PAGE_SIZE;
  readonly partner = signal<PartnerLabel | null>(null);
  readonly appliedPartner = signal<PartnerLabel | null>(null);
  readonly statement = signal<StatementPage | null>(null);
  readonly loading = signal(false);
  readonly exporting = signal(false);
  readonly inputKey = signal<string | null>(null);
  readonly failure = signal<Failure | null>(null);
  readonly notice = signal<{ count: number } | null>(null);
  from = '';
  through = '';
  private applied: StatementCriteria | null = null;
  private request?: Subscription;
  private generation = 0;

  protected constructor(readonly cfg: StatementPageConfig) {
    // A company or grant change invalidates the saved manifest binding; never keep showing it.
    effect(() => {
      this.company.current(); this.permissions.has(cfg.viewPermissions[0]); this.permissions.has(cfg.viewPermissions[1]);
      untracked(() => { this.partner.set(null); this.clear(); });
    });
  }

  canExport(): boolean { return this.permissions.has(this.cfg.exportPermission); }

  /** Criteria changed: the shown statement no longer matches them. */
  clear(): void {
    this.generation++; this.request?.unsubscribe(); this.loading.set(false); this.exporting.set(false);
    this.statement.set(null); this.applied = null; this.appliedPartner.set(null);
    this.failure.set(null); this.notice.set(null); this.inputKey.set(null);
  }

  pickPartner(): void {
    const partners = this.injector.get(this.cfg.partners);
    this.dialogs.select<BusinessPartner>({ titleKey: this.cfg.keys.choose,
      columns: [{ key: 'code', labelKey: 'layout.statement.customerCode', value: row => row.code },
        { key: 'name', labelKey: 'layout.statement.customerName', value: row => row.name }],
      load: query => partners.list({ page: query.page, pageSize: query.pageSize, keyword: query.keyword, sort: 'code' }),
      rowKey: row => row.id, errorCodes: ['COMMON.PERMISSION.DENIED'] }).subscribe(rows => {
      const picked = rows?.[0];
      if (!picked) return;
      this.partner.set({ id: picked.id, code: picked.code, name: picked.name });
      this.clear();
    });
  }

  /** Captures a new committed FI set for the entered criteria. */
  load(): void {
    const partner = this.partner();
    if (!partner) { this.clear(); this.inputKey.set(this.cfg.keys.required); return; }
    const days = statementRangeDays(this.from, this.through);
    if (!Number.isFinite(days) || days < 1 || days > 366) { this.clear(); this.inputKey.set('layout.statement.invalidDates'); return; }
    this.clear();
    this.applied = { partnerId: partner.id, from: this.from, through: this.through };
    this.appliedPartner.set(partner);
    this.fetch(1);
  }

  /** After 409 the old manifest is gone; capture again with the same criteria. */
  recapture(): void {
    if (!this.applied) return;
    this.failure.set(null); this.notice.set(null); this.statement.set(null);
    this.fetch(1);
  }

  /** Another page of the same saved manifest. */
  goTo(page: number): void {
    const saved = this.statement();
    if (!saved || !this.applied || page === saved.page) return;
    this.fetch(page, saved.manifestId);
  }

  exportCsv(): void {
    const saved = this.statement();
    if (!saved || !this.applied || !this.canExport()) return;
    const generation = this.generation;
    const kind = this.cfg.kind;
    this.exporting.set(true); this.failure.set(null); this.notice.set(null);
    this.api.export(kind, this.applied, saved.manifestId).subscribe({
      next: response => void checkStatementExport(response, saved.manifestId, kind).then(outcome => {
        if (generation !== this.generation) return;
        this.exporting.set(false);
        if (outcome.kind === 'invalid') { this.failure.set({ key: 'layout.statement.exportInvalid', trace: null, expired: false }); return; }
        saveBlob(outcome.blob, outcome.fileName);
        this.notice.set({ count: outcome.count });
      }),
      error: (error: unknown) => { if (generation !== this.generation) return;
        this.exporting.set(false); this.failure.set(this.describe(error));
        if (error instanceof HttpErrorResponse && error.status === 409) this.statement.set(null); },
    });
  }

  money(value: string): string {
    return `${formatDecimalText(value, this.language.current())} ${this.statement()?.baseCurrency ?? ''}`.trim();
  }

  /** Known FI movement kinds are translated; an unknown kind is shown as sent rather than hidden. */
  movement(kind: string): string {
    const key = this.cfg.keys.kinds[kind];
    return key ? this.translate.instant(key) as string : kind;
  }

  /** The source document number; without one, the translated source type; an unknown source is shown as sent. */
  source(line: StatementLine): string {
    if (line.documentNo) return line.documentNo;
    const key = statementSourceTypeKey(this.cfg.kind, line.sourceModule, line.movementKind);
    return key ? this.translate.instant(key) as string : `${line.sourceModule} #${line.sourceId}`;
  }

  cutoff(value: string): string { return statementCutoff(value); }

  reduction(value: string): string { return statementReduction(value); }

  reduces(value: string): boolean { return statementReduction(value).startsWith('-'); }

  message(failure: Failure): string {
    const text = this.translate.instant(failure.key) as string;
    return failure.trace ? `${text} (${this.translate.instant('layout.statement.trace')}: ${failure.trace})` : text;
  }

  private fetch(page: number, manifestId?: number): void {
    const criteria = this.applied!;
    const generation = ++this.generation;
    this.request?.unsubscribe();
    this.loading.set(true); this.failure.set(null);
    this.request = this.api.read(this.cfg.kind, criteria, page, manifestId).subscribe({
      next: result => { if (generation !== this.generation) return;
        this.statement.set(result); this.loading.set(false); },
      error: (error: unknown) => { if (generation !== this.generation) return;
        this.loading.set(false); this.failure.set(this.describe(error));
        // An expired or failed read must not leave an older page looking current.
        if (error instanceof HttpErrorResponse && error.status === 409) this.statement.set(null); },
    });
  }

  private describe(error: unknown): Failure {
    const trace = apiErrorTraceId(error);
    if (!(error instanceof HttpErrorResponse)) return { key: apiErrorKey(error, []), trace, expired: false };
    const code = (error.error as { errorCode?: unknown } | null)?.errorCode;
    switch (error.status) {
      case 409: return { key: 'layout.statement.expired', trace, expired: true };
      case 404: return { key: this.cfg.keys.notFound, trace, expired: false };
      case 422: return { key: code === 'BI.STATEMENT.EXPORT_TOO_LARGE' ? 'layout.statement.tooLarge'
        : code === 'BI.STATEMENT.SOURCE_INCONSISTENT' ? 'layout.statement.inconsistent' : 'layout.statement.incomplete',
      trace, expired: false };
      case 400: return { key: VALIDATION_ERROR_KEY, trace, expired: false };
      default: return { key: apiErrorKey(error, []), trace, expired: false };
    }
  }
}
