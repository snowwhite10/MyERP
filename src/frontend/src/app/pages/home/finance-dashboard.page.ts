import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, effect, inject, signal, untracked } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { NzButtonModule } from 'ng-zorro-antd/button';
import { NzCardModule } from 'ng-zorro-antd/card';
import { CompanyContextService } from '../../core/company/company-context.service';
import { PermissionService } from '../../core/auth/permission.service';
import { apiErrorKey, apiErrorTraceId } from '../../core/http/api-error';
import { LanguageService } from '../../core/i18n/language.service';
import { displayTime, validIsoDate } from '../../shared/date';

export interface FinanceDashboardValue {
  key: string; amount: string; currency: string; manifestId: number;
  capturedAt: string; expiresAt: string; sourceCount: number;
}

type CardState = { current: FinanceDashboardValue | null; prior: FinanceDashboardValue | null;
  currentError: string | null; priorError: string | null; loading: boolean };
const emptyState = (): CardState => ({ current: null, prior: null, currentError: null, priorError: null, loading: false });

function shiftDate(value: string, days: number): string {
  const date = new Date(`${value}T00:00:00Z`);
  date.setUTCDate(date.getUTCDate() + days);
  return date.toISOString().slice(0, 10);
}

/** 幣別的顯示小數位（ICU 幣別資料，例如 MYR 2、JPY 0）；未知幣別用 2 位。 */
export function currencyDecimals(currency: string): number {
  try {
    return new Intl.NumberFormat('en', { style: 'currency', currency }).resolvedOptions().maximumFractionDigits ?? 2;
  } catch {
    return 2;
  }
}

/**
 * 金額文字補足到幣別小數位，並去掉超出幣別小數位的尾端零（18002.1500 → 18002.15、77 → 77.00）。
 * 超出幣別小數位的非零位數照樣保留（-0.0001 不會顯示成 0.00），不經 JS number，保留已保存的精確值。
 */
export function toCurrencyPrecision(value: string, decimals: number): string {
  const match = /^(-?)(\d+)(?:\.(\d+))?$/.exec(value);
  if (!match) return value;
  const fraction = (match[3] ?? '').replace(/0+$/, '').padEnd(decimals, '0');
  return `${match[1]}${match[2]}${fraction ? '.' + fraction : ''}`;
}

/** Shows a saved amount in the currency's precision (MYR 2 decimals) without dropping saved non-zero digits. */
export function formatSavedMoney(value: string, currency: string, locale: string): string {
  value = toCurrencyPrecision(value, currencyDecimals(currency));
  const [whole, fraction] = value.replace(/^-/, '').split('.');
  const parts = new Intl.NumberFormat(locale).formatToParts(1000.1);
  const group = parts.find(part => part.type === 'group')?.value ?? ',';
  const decimalMark = parts.find(part => part.type === 'decimal')?.value ?? '.';
  const groups = whole.replace(/\B(?=(\d{3})+(?!\d))/g, group);
  const decimal = fraction ? `${decimalMark}${fraction}` : '';
  return `${value.startsWith('-') ? '-' : ''}${currency} ${groups}${decimal}`;
}

@Component({
  selector: 'erp-finance-dashboard',
  imports: [FormsModule, TranslatePipe, NzButtonModule, NzCardModule],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <h1>{{ 'layout.dashboard.title' | translate }}</h1>
    <p>{{ 'layout.dashboard.independent' | translate }}</p>
    <div class="filters">
      <label>{{ 'layout.dashboard.from' | translate }}<input type="date" name="from" autocomplete="off" [(ngModel)]="from" (ngModelChange)="clear()" [attr.aria-invalid]="dateError() || null" [attr.aria-describedby]="dateError() ? 'dashboard-date-error' : null" data-testid="dashboard-from" /></label>
      <label>{{ 'layout.dashboard.through' | translate }}<input type="date" name="through" autocomplete="off" [(ngModel)]="through" (ngModelChange)="clear()" [attr.aria-invalid]="dateError() || null" [attr.aria-describedby]="dateError() ? 'dashboard-date-error' : null" data-testid="dashboard-through" /></label>
      <button nz-button nzType="primary" type="button" (click)="load()" [disabled]="revenue().loading || openAr().loading" data-testid="dashboard-load">{{ 'layout.dashboard.refresh' | translate }}</button>
    </div>
    @if (dateError()) { <p id="dashboard-date-error" class="field-error" role="alert" data-testid="dashboard-date-error">{{ 'layout.dashboard.invalidDates' | translate }}</p> }
    @if (!permissions.has('AR.REVENUE.VIEW') && !permissions.has('AR.OPEN_REPORT.VIEW')) {
      <p role="status">{{ 'layout.dashboard.denied' | translate }}</p>
    }
    <div class="cards">
      @if (permissions.has('AR.REVENUE.VIEW')) {
        <nz-card [nzTitle]="'layout.dashboard.revenue' | translate" data-testid="dashboard-revenue">
          @if (revenue().loading) { <p role="status">{{ 'layout.dashboard.loading' | translate }}</p> }
          @if (revenue().currentError; as error) { <p role="alert">{{ error }}</p> }
          @if (revenue().current; as value) {
            <strong data-testid="revenue-value">{{ money(value) }}</strong>
            <p>{{ 'layout.dashboard.interval' | translate }}: {{ from() }} – {{ through() }}</p>
            <p>{{ 'layout.dashboard.cutoff' | translate }}: {{ cutoff(value) }}</p>
            <p>{{ 'layout.dashboard.sourceCount' | translate }}: {{ value.sourceCount }}</p>
          }
          @if (revenue().priorError; as error) { <p role="alert">{{ 'layout.dashboard.priorUnavailable' | translate }}: {{ error }}</p> }
          @if (revenue().prior; as value) {
            <p>{{ 'layout.dashboard.priorInterval' | translate }}: {{ priorFrom() }} – {{ priorThrough() }}</p>
            <p>{{ 'layout.dashboard.priorValue' | translate }}: {{ money(value) }}</p>
            @if (cutoff(value) !== revenueCurrentCutoff()) { <p data-testid="revenue-prior-cutoff">{{ 'layout.dashboard.priorCutoff' | translate }}: {{ cutoff(value) }}</p> }
          }
        </nz-card>
      }
      @if (permissions.has('AR.OPEN_REPORT.VIEW')) {
        <nz-card [nzTitle]="'layout.dashboard.openAr' | translate" data-testid="dashboard-open-ar">
          @if (openAr().loading) { <p role="status">{{ 'layout.dashboard.loading' | translate }}</p> }
          @if (openAr().currentError; as error) { <p role="alert">{{ error }}</p> }
          @if (openAr().current; as value) {
            <strong data-testid="open-ar-value">{{ money(value) }}</strong>
            <p>{{ 'layout.dashboard.asOf' | translate }}: {{ through() }}</p>
            <p>{{ 'layout.dashboard.cutoff' | translate }}: {{ cutoff(value) }}</p>
            <p>{{ 'layout.dashboard.sourceCount' | translate }}: {{ value.sourceCount }}</p>
          }
          @if (openAr().priorError; as error) { <p role="alert">{{ 'layout.dashboard.priorUnavailable' | translate }}: {{ error }}</p> }
          @if (openAr().prior; as value) {
            <p>{{ 'layout.dashboard.priorAsOf' | translate }}: {{ priorThrough() }}</p>
            <p>{{ 'layout.dashboard.priorValue' | translate }}: {{ money(value) }}</p>
            @if (cutoff(value) !== openArCurrentCutoff()) { <p data-testid="open-ar-prior-cutoff">{{ 'layout.dashboard.priorCutoff' | translate }}: {{ cutoff(value) }}</p> }
          }
        </nz-card>
      }
    </div>
  `,
  styles: `
    .filters { display: flex; flex-wrap: wrap; align-items: end; gap: 16px; margin: 16px 0; }
    .filters label { display: grid; gap: 4px; }
    input[type='date'] { min-width: 140px; }
    .field-error { color: var(--erp-color-error-text); }
    .cards { display: grid; grid-template-columns: repeat(auto-fit, minmax(min(100%, 360px), 1fr)); gap: 16px; }
    strong { font-size: 28px; font-variant-numeric: tabular-nums; overflow-wrap: anywhere; }
    p { overflow-wrap: anywhere; }
  `,
})
export class FinanceDashboardPage {
  private readonly http = inject(HttpClient);
  private readonly company = inject(CompanyContextService);
  private readonly language = inject(LanguageService);
  private readonly translate = inject(TranslateService);
  protected readonly permissions = inject(PermissionService);
  readonly from = signal('');
  readonly through = signal('');
  readonly dateError = signal(false);
  readonly revenue = signal<CardState>(emptyState());
  readonly openAr = signal<CardState>(emptyState());
  private generation = 0;

  constructor() {
    effect(() => {
      this.company.current(); this.permissions.scopeOf('AR.REVENUE.VIEW'); this.permissions.scopeOf('AR.OPEN_REPORT.VIEW');
      untracked(() => this.clear());
    });
  }

  clear(): void {
    this.generation++; this.revenue.set(emptyState()); this.openAr.set(emptyState());
  }

  protected priorThrough(): string { return shiftDate(this.from(), -1); }
  protected priorFrom(): string {
    const days = (Date.parse(`${this.through()}T00:00:00Z`) - Date.parse(`${this.from()}T00:00:00Z`)) / 86400000 + 1;
    return shiftDate(this.from(), -days);
  }
  protected money(value: FinanceDashboardValue): string {
    return formatSavedMoney(value.amount, value.currency, this.language.current());
  }
  protected cutoff(value: FinanceDashboardValue): string { return `${displayTime(value.capturedAt, true)} (UTC+8)`; }
  protected revenueCurrentCutoff(): string | null { const v = this.revenue().current; return v ? this.cutoff(v) : null; }
  protected openArCurrentCutoff(): string | null { const v = this.openAr().current; return v ? this.cutoff(v) : null; }

  load(): void {
    const from = this.from(), through = this.through();
    const days = (Date.parse(`${through}T00:00:00Z`) - Date.parse(`${from}T00:00:00Z`)) / 86400000 + 1;
    if (!validIsoDate(from) || !validIsoDate(through)
      || !Number.isFinite(days) || days < 1 || days > 366) { this.dateError.set(true); return; }
    this.dateError.set(false);
    const generation = ++this.generation;
    this.revenue.set(emptyState()); this.openAr.set(emptyState());
    if (this.permissions.has('AR.REVENUE.VIEW')) {
      this.fetch('revenue', `${from}&through=${through}`, `${this.priorFrom()}&through=${this.priorThrough()}`, generation);
    }
    if (this.permissions.has('AR.OPEN_REPORT.VIEW')) {
      this.fetch('openAr', through, this.priorThrough(), generation);
    }
  }

  private fetch(kind: 'revenue' | 'openAr', current: string, prior: string, generation: number): void {
    const state = kind === 'revenue' ? this.revenue : this.openAr;
    const path = kind === 'revenue' ? 'revenue?from=' : 'open-ar?asOf=';
    state.set({ ...emptyState(), loading: true });
    this.http.get<FinanceDashboardValue>(`/api/v1/bi/dashboard/${path}${current}`).subscribe({
      next: value => { if (generation === this.generation) state.update(s => ({ ...s, current: value, loading: false })); },
      error: error => { if (generation === this.generation) state.update(s => ({ ...s, currentError: this.error(error), loading: false })); },
    });
    this.http.get<FinanceDashboardValue>(`/api/v1/bi/dashboard/${path}${prior}`).subscribe({
      next: value => { if (generation === this.generation) state.update(s => ({ ...s, prior: value })); },
      error: error => { if (generation === this.generation) state.update(s => ({ ...s, priorError: this.error(error) })); },
    });
  }

  private error(error: unknown): string {
    const key = error instanceof HttpErrorResponse && error.status === 409
      ? 'layout.dashboard.expired'
      : error instanceof HttpErrorResponse && error.status === 422
        ? 'layout.dashboard.incomplete' : apiErrorKey(error, []);
    const trace = apiErrorTraceId(error);
    const message = this.translate.instant(key) as string;
    return trace ? `${message} (${trace})` : message;
  }
}
