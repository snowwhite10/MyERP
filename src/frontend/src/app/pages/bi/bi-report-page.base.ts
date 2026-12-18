import { HttpErrorResponse } from '@angular/common/http';
import { computed, Directive, effect, inject, signal, untracked, WritableSignal } from '@angular/core';
import { TranslateService } from '@ngx-translate/core';
import { Observable, Subscription } from 'rxjs';
import { PermissionService } from '../../core/auth/permission.service';
import { CompanyContextService } from '../../core/company/company-context.service';
import { apiErrorKey, apiErrorTraceId, PERMISSION_DENIED_ERROR_KEY } from '../../core/http/api-error';
import { LanguageService } from '../../core/i18n/language.service';
import { displayTime } from '../../shared/date';
import { formatDecimalText } from '../../shared/decimal-text';
import { ErpDialogService } from '../../shared/dialogs/dialog.service';
import { statementRangeDays } from './statement-page.base';

/** A picked MD / INV reference shown in a filter (`code · name`). */
export type BiPicked = { id: number; code: string; name: string };

/** What the page shows when a read or export fails; `rerun` offers capturing the set again with the same criteria. */
export type BiReportFailure = { key: string; trace: string | null; rerun: boolean };

/** Page-specific wording of the shared failure classes. */
export interface BiReportFailureKeys {
  /** 409: the saved set expired. */
  expired: string;
  /** 400: a token was rejected (another user, other criteria or page size). */
  stale: string;
  /** 422 `BI.REPORT.EXPORT_TOO_LARGE`. */
  tooLarge: string;
  /** 422 `BI.REPORT.SOURCE_INCONSISTENT`: the source changed during the export; rerunning is offered. */
  inconsistent: string;
  /** Any other 422. */
  incomplete: string;
  /** Further owner-specific 422 codes (for example `INV.REPORT.SOURCE_LIMIT`). */
  codes?: Readonly<Record<string, string>>;
}

/** Continuation protocol of the BI report facades: a fresh capture, a reopened saved set, or a later page. */
export type BiReportCursor = { kind: 'fresh' } | { kind: 'set'; token: string } | { kind: 'next'; token: string; page: number };

const NO_ROWS: never[] = [];

/** The page envelope shared by every BI report / tracking read. */
export interface BiReportPage {
  page: number; totalCount: number; nextToken: string | null; sourceSetToken: string | null; items: readonly unknown[];
}

/**
 * Classifies a failed BI read or export (WU-BI-002c7d). `discard` means the saved set binding is unusable — an expired
 * set (409) or a rejected token (400) — so an older page must not stay on screen looking current.
 */
export function classifyBiReportFailure(error: unknown, keys: BiReportFailureKeys): { failure: BiReportFailure; discard: boolean } {
  const trace = apiErrorTraceId(error);
  if (!(error instanceof HttpErrorResponse)) return { failure: { key: apiErrorKey(error, []), trace, rerun: false }, discard: false };
  const code = (error.error as { errorCode?: unknown } | null)?.errorCode;
  switch (error.status) {
    case 409: return { failure: { key: keys.expired, trace, rerun: true }, discard: true };
    case 400: return { failure: { key: keys.stale, trace, rerun: true }, discard: true };
    case 403: return { failure: { key: PERMISSION_DENIED_ERROR_KEY, trace, rerun: false }, discard: false };
    case 422: {
      const key = code === 'BI.REPORT.EXPORT_TOO_LARGE' ? keys.tooLarge
        : code === 'BI.REPORT.SOURCE_INCONSISTENT' ? keys.inconsistent
          : (typeof code === 'string' ? keys.codes?.[code] : undefined) ?? keys.incomplete;
      return { failure: { key, trace, rerun: code === 'BI.REPORT.SOURCE_INCONSISTENT' }, discard: false };
    }
    default: return { failure: { key: apiErrorKey(error, []), trace, rerun: false }, discard: false };
  }
}

/**
 * Shared state and continuation handling of the BI report pages (purchase / sales / inventory reports, interfaces
 * 7.2–7.16) and the order tracking pages (7.1, 7.5). Each page keeps its own template, filters, labels and export
 * check; this base owns the date validation, clear, next page, request generation and failure classification.
 * The set binding itself (sourceSetToken or kept first page) is protocol-specific: see the two subclasses below.
 */
@Directive()
export abstract class BiReportPageBase<TCriteria, TResult extends BiReportPage, TCursor extends BiReportCursor, TNotice> {
  protected readonly dialogs = inject(ErpDialogService);
  protected readonly company = inject(CompanyContextService);
  protected readonly language = inject(LanguageService);
  protected readonly translate = inject(TranslateService);
  protected readonly permissions = inject(PermissionService);
  protected readonly displayTime = displayTime;
  readonly report = signal<TResult | null>(null);
  readonly loading = signal(false);
  readonly exporting = signal(false);
  readonly inputKey = signal<string | null>(null);
  readonly failure = signal<BiReportFailure | null>(null);
  readonly notice = signal<TNotice | null>(null);
  readonly rows = computed((): TResult['items'] => this.report()?.items ?? NO_ROWS);
  readonly pages = computed(() => Math.max(1, Math.ceil((this.report()?.totalCount ?? 0) / this.pageSize)));
  from = '';
  through = '';
  /** Criteria of the shown set (null before a run or after the criteria changed). */
  applied: TCriteria | null = null;
  /** Continuation token of each page > 1 of the shown view, so earlier pages reread the same saved set. */
  protected readonly pageTokens = new Map<number, string>();
  protected request?: Subscription;
  protected exportRequest?: Subscription;
  /** Bumped on every state change; a late response of an older request is ignored. */
  protected generation = 0;

  protected abstract readonly pageSize: number;
  /** Translation key prefix of the page (`layout.<page>`); `.invalidDates` and `.trace` live under it. */
  protected abstract readonly keyPrefix: string;
  protected abstract readonly failureKeys: BiReportFailureKeys;
  /** Grants whose change invalidates the saved set binding. */
  protected abstract readonly watchedPermissions: readonly string[];
  protected abstract readonly exportPermission: string;

  constructor() {
    // A company or grant change invalidates the saved set binding; never keep showing it.
    effect(() => {
      this.company.current();
      for (const code of this.watchedPermissions) this.permissions.has(code);
      untracked(() => this.reset());
    });
  }

  /** Clears the filters (pickers) and the shown report after a company or grant change. */
  protected abstract reset(): void;
  /** The applied criteria of a new run, read from the filters. */
  protected abstract criteria(): TCriteria;
  protected abstract read(criteria: TCriteria, cursor: TCursor): Observable<TResult>;
  /** Forgets the saved set binding (sourceSetToken or kept page 1). */
  protected abstract forgetSet(): void;
  /** Records the set binding of a successful read. */
  protected abstract remember(result: TResult, cursor: TCursor): void;
  /** Hook after a page is shown (for example loading names). */
  protected loaded(_result: TResult): void { /* optional */ }

  canExport(): boolean { return this.permissions.has(this.exportPermission); }

  /** Criteria changed: the shown report no longer matches them. */
  clear(): void {
    this.generation++; this.request?.unsubscribe(); this.exportRequest?.unsubscribe(); this.loading.set(false); this.exporting.set(false);
    this.report.set(null); this.applied = null; this.forgetSet(); this.pageTokens.clear();
    this.failure.set(null); this.notice.set(null); this.inputKey.set(null);
  }

  /** Captures a new committed owner set for the entered criteria. */
  load(): void {
    const days = statementRangeDays(this.from, this.through);
    if (!Number.isFinite(days) || days < 1 || days > 366) { this.clear(); this.inputKey.set(`${this.keyPrefix}.invalidDates`); return; }
    this.clear();
    this.applied = this.criteria();
    this.fetch({ kind: 'fresh' } as TCursor);
  }

  next(): void {
    const shown = this.report();
    if (!shown?.nextToken || !this.applied) return;
    this.pageTokens.set(shown.page + 1, shown.nextToken);
    this.fetch({ kind: 'next', token: shown.nextToken, page: shown.page + 1 } as TCursor);
  }

  amount(value: string): string { return formatDecimalText(value, this.language.current()); }

  /** A value the owner did not save shows a dash rather than a fabricated zero. */
  optional(value: string | null): string { return value === null ? '—' : this.amount(value); }

  /** Saved MD code · name; a deleted reference (null) still shows its immutable ID. */
  party(code: string | null, name: string | null, id: number): string {
    return code || name ? [code, name].filter(Boolean).join(' · ') : `#${id}`;
  }

  message(failure: BiReportFailure): string {
    const text = this.translate.instant(failure.key) as string;
    return failure.trace ? `${text} (${this.translate.instant(`${this.keyPrefix}.trace`)}: ${failure.trace})` : text;
  }

  /** Code and name columns of an MD picker dialog. */
  protected columns<T extends { code: string; name: string }>() {
    return [{ key: 'code', labelKey: `${this.keyPrefix}.code`, value: (row: T) => row.code },
      { key: 'name', labelKey: `${this.keyPrefix}.name`, value: (row: T) => row.name }];
  }

  protected fetch(cursor: TCursor): void {
    const criteria = this.applied!;
    const generation = ++this.generation;
    this.request?.unsubscribe();
    this.loading.set(true); this.failure.set(null);
    this.request = this.read(criteria, cursor).subscribe({
      next: result => { if (generation !== this.generation) return;
        this.remember(result, cursor);
        this.report.set(result); this.loading.set(false); this.loaded(result); },
      error: (error: unknown) => { if (generation !== this.generation) return;
        this.loading.set(false); this.fail(error); },
    });
  }

  protected fail(error: unknown): void {
    const { failure, discard } = classifyBiReportFailure(error, this.failureKeys);
    if (discard) { this.report.set(null); this.forgetSet(); this.pageTokens.clear(); }
    this.failure.set(failure);
  }
}

/**
 * Report pages with views (purchase / sales / inventory, ADR-267): the first read captures one owner saved set and
 * returns its `sourceSetToken`; the other views and page 1 reopen it with that token, later pages follow the view's
 * `nextToken`, and the export sends the viewed token so the file equals what was viewed.
 */
@Directive()
export abstract class BiSavedSetReportPageBase<TView extends string, TCriteria, TResult extends BiReportPage, TNotice>
  extends BiReportPageBase<TCriteria, TResult, BiReportCursor, TNotice> {
  abstract readonly view: WritableSignal<TView>;
  /** The saved owner set shared by all views (page 1 of any view). */
  protected sourceSetToken: string | null = null;

  protected forgetSet(): void { this.sourceSetToken = null; }

  protected remember(result: TResult): void { if (result.sourceSetToken) this.sourceSetToken = result.sourceSetToken; }

  /** After 409 or a rejected token the old set is unusable; capture again with the same criteria. */
  rerun(): void {
    if (!this.applied) return;
    this.sourceSetToken = null; this.pageTokens.clear();
    this.failure.set(null); this.notice.set(null); this.report.set(null);
    this.fetch({ kind: 'fresh' });
  }

  /** Another view of the same saved set; before any read only the selection changes. */
  switchView(view: TView): void {
    if (view === this.view()) return;
    this.view.set(view); this.pageTokens.clear(); this.notice.set(null);
    if (!this.applied) return;
    this.report.set(null);
    this.fetch(this.sourceSetToken ? { kind: 'set', token: this.sourceSetToken } : { kind: 'fresh' });
  }

  previous(): void {
    const shown = this.report();
    if (!shown || shown.page <= 1 || !this.applied || !this.sourceSetToken) return;
    const page = shown.page - 1;
    const token = this.pageTokens.get(page);
    this.fetch(page === 1 || !token ? { kind: 'set', token: this.sourceSetToken } : { kind: 'next', token, page });
  }
}

/** Continuation of the tracking facades: page 1 has no token, later pages follow `nextToken`. */
export type BiTrackingCursor = { kind: 'fresh' } | { kind: 'next'; token: string; page: number };

/**
 * Order tracking pages (7.1, 7.5): page 1 of the captured set cannot be reread without a new capture, so it is kept
 * on screen; later pages follow `nextToken`, and the export reopens the set with page 1's `sourceSetToken`.
 */
@Directive()
export abstract class BiTrackingPageBase<TCriteria, TResult extends BiReportPage, TNotice>
  extends BiReportPageBase<TCriteria, TResult, BiTrackingCursor, TNotice> {
  /** Page 1 of the captured set: it has no token, so it is kept rather than recaptured. */
  firstPage: TResult | null = null;

  protected forgetSet(): void { this.firstPage = null; }

  protected remember(result: TResult, cursor: BiTrackingCursor): void { if (cursor.kind === 'fresh') this.firstPage = result; }

  /** After 409 or a rejected token the old set is unusable; capture again with the same criteria. */
  rerun(): void {
    if (!this.applied) return;
    this.firstPage = null; this.pageTokens.clear(); this.failure.set(null); this.report.set(null);
    this.fetch({ kind: 'fresh' });
  }

  previous(): void {
    const shown = this.report();
    if (!shown || shown.page <= 1 || !this.applied) return;
    const page = shown.page - 1;
    if (page === 1) {
      // Page 1 cannot be reread without a new capture; show the kept page of the same set.
      if (!this.firstPage) return;
      this.generation++; this.request?.unsubscribe(); this.loading.set(false); this.failure.set(null);
      this.report.set(this.firstPage);
      return;
    }
    const token = this.pageTokens.get(page);
    if (token) this.fetch({ kind: 'next', token, page });
  }
}
