import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, computed, effect, inject, signal, untracked, WritableSignal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { NzButtonModule } from 'ng-zorro-antd/button';
import { NzCardModule } from 'ng-zorro-antd/card';
import { CompanyContextService } from '../../core/company/company-context.service';
import { PermissionService } from '../../core/auth/permission.service';
import { apiErrorKey, apiErrorTraceId } from '../../core/http/api-error';
import { LanguageService } from '../../core/i18n/language.service';
import { displayTime, validIsoDate } from '../../shared/date';

/** FI 金額卡（已過帳銷售收入、開放應收）。 */
export interface FinanceDashboardValue {
  key: string; amount: string; currency: string; manifestId: number;
  capturedAt: string; expiresAt: string; sourceCount: number;
}

/** SD／INV 數量卡（已核准銷售訂單、低庫存品項，REQ_F4116.5.3–4）。 */
export interface DashboardCountValue {
  key: string; count: number; manifestId: number;
  capturedAt: string; expiresAt: string; sourceCount: number;
}

type DashboardValue = FinanceDashboardValue | DashboardCountValue;
type CardKind = 'revenue' | 'openAr' | 'approvedOrders' | 'lowStock';

/** 每張卡由擁有模組獨立擷取：區間卡（本期／前期同長度區間）或截至卡（截至日／本期起始前一日）。 */
interface CardDefinition {
  kind: CardKind; permission: string; title: string; testId: string; valueTestId: string;
  path: string; interval: boolean; sourceLabel: string; note: string | null;
}

const CARDS: readonly CardDefinition[] = [
  { kind: 'revenue', permission: 'AR.REVENUE.VIEW', title: 'layout.dashboard.revenue', testId: 'dashboard-revenue',
    valueTestId: 'revenue-value', path: 'revenue', interval: true, sourceLabel: 'layout.dashboard.sourceCount', note: null },
  { kind: 'openAr', permission: 'AR.OPEN_REPORT.VIEW', title: 'layout.dashboard.openAr', testId: 'dashboard-open-ar',
    valueTestId: 'open-ar-value', path: 'open-ar', interval: false, sourceLabel: 'layout.dashboard.sourceCount', note: null },
  { kind: 'approvedOrders', permission: 'SAL.ORDER.VIEW', title: 'layout.dashboard.approvedOrders', testId: 'dashboard-approved-orders',
    valueTestId: 'approved-orders-value', path: 'approved-orders', interval: true, sourceLabel: 'layout.dashboard.sourceCount', note: null },
  { kind: 'lowStock', permission: 'INV.SAFETY_STOCK.VIEW', title: 'layout.dashboard.lowStock', testId: 'dashboard-low-stock',
    valueTestId: 'low-stock-value', path: 'low-stock', interval: false, sourceLabel: 'layout.dashboard.thresholdCount',
    note: 'layout.dashboard.thresholdNote' },
];

type CardState = { current: DashboardValue | null; prior: DashboardValue | null;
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
      <button nz-button nzType="primary" type="button" (click)="load()" [disabled]="loading()" data-testid="dashboard-load">{{ 'layout.dashboard.refresh' | translate }}</button>
    </div>
    @if (dateError()) { <p id="dashboard-date-error" class="field-error" role="alert" data-testid="dashboard-date-error">{{ 'layout.dashboard.invalidDates' | translate }}</p> }
    @if (!visibleCards().length) {
      <p role="status">{{ 'layout.dashboard.denied' | translate }}</p>
    }
    <div class="cards">
      @for (card of visibleCards(); track card.kind) {
        @let state = states[card.kind]();
        <nz-card [nzTitle]="card.title | translate" [attr.data-testid]="card.testId">
          @if (state.loading) { <p role="status">{{ 'layout.dashboard.loading' | translate }}</p> }
          @if (state.currentError; as error) { <p role="alert">{{ error }}</p> }
          @if (state.current; as value) {
            <strong [attr.data-testid]="card.valueTestId">{{ display(value) }}</strong>
            @if (card.interval) {
              <p>{{ 'layout.dashboard.interval' | translate }}: {{ from() }} – {{ through() }}</p>
            } @else {
              <p>{{ 'layout.dashboard.asOf' | translate }}: {{ through() }}</p>
            }
            <p>{{ 'layout.dashboard.cutoff' | translate }}: {{ cutoff(value) }}</p>
            <p>{{ card.sourceLabel | translate }}: {{ value.sourceCount }}</p>
            @if (card.note) { <p class="note">{{ card.note | translate }}</p> }
          }
          @if (state.priorError; as error) { <p role="alert">{{ 'layout.dashboard.priorUnavailable' | translate }}: {{ error }}</p> }
          @if (state.prior; as value) {
            @if (card.interval) {
              <p>{{ 'layout.dashboard.priorInterval' | translate }}: {{ priorFrom() }} – {{ priorThrough() }}</p>
            } @else {
              <p>{{ 'layout.dashboard.priorAsOf' | translate }}: {{ priorThrough() }}</p>
            }
            <p>{{ (isMoney(value) ? 'layout.dashboard.priorValue' : 'layout.dashboard.priorCount') | translate }}: {{ display(value) }}</p>
            @if (state.current && cutoff(value) !== cutoff(state.current)) {
              <p [attr.data-testid]="card.valueTestId.replace('-value', '-prior-cutoff')">{{ 'layout.dashboard.priorCutoff' | translate }}: {{ cutoff(value) }}</p>
            }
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
    .note { color: var(--erp-color-text-secondary); }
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
  readonly approvedOrders = signal<CardState>(emptyState());
  readonly lowStock = signal<CardState>(emptyState());
  protected readonly states: Record<CardKind, WritableSignal<CardState>> = {
    revenue: this.revenue, openAr: this.openAr, approvedOrders: this.approvedOrders, lowStock: this.lowStock,
  };
  /** 只顯示用戶有擁有模組權限的卡；權限或公司改變時重算。 */
  protected readonly visibleCards = computed(() => {
    this.company.current();
    return CARDS.filter(card => this.permissions.has(card.permission));
  });
  protected readonly loading = computed(() => CARDS.some(card => this.states[card.kind]().loading));
  private generation = 0;

  constructor() {
    effect(() => {
      this.company.current();
      for (const card of CARDS) this.permissions.scopeOf(card.permission);
      untracked(() => this.clear());
    });
  }

  clear(): void {
    this.generation++;
    for (const card of CARDS) this.states[card.kind].set(emptyState());
  }

  protected priorThrough(): string { return shiftDate(this.from(), -1); }
  protected priorFrom(): string {
    const days = (Date.parse(`${this.through()}T00:00:00Z`) - Date.parse(`${this.from()}T00:00:00Z`)) / 86400000 + 1;
    return shiftDate(this.from(), -days);
  }
  protected isMoney(value: DashboardValue): value is FinanceDashboardValue { return 'amount' in value; }
  protected display(value: DashboardValue): string {
    return this.isMoney(value)
      ? formatSavedMoney(value.amount, value.currency, this.language.current())
      : new Intl.NumberFormat(this.language.current(), { maximumFractionDigits: 0 }).format(value.count);
  }
  protected cutoff(value: DashboardValue): string { return `${displayTime(value.capturedAt, true)} (UTC+8)`; }

  load(): void {
    const from = this.from(), through = this.through();
    const days = (Date.parse(`${through}T00:00:00Z`) - Date.parse(`${from}T00:00:00Z`)) / 86400000 + 1;
    if (!validIsoDate(from) || !validIsoDate(through)
      || !Number.isFinite(days) || days < 1 || days > 366) { this.dateError.set(true); return; }
    this.dateError.set(false);
    const generation = ++this.generation;
    for (const card of CARDS) this.states[card.kind].set(emptyState());
    for (const card of this.visibleCards()) {
      const [current, prior] = card.interval
        ? [`from=${from}&through=${through}`, `from=${this.priorFrom()}&through=${this.priorThrough()}`]
        : [`asOf=${through}`, `asOf=${this.priorThrough()}`];
      this.fetch(card, current, prior, generation);
    }
  }

  private fetch(card: CardDefinition, current: string, prior: string, generation: number): void {
    const state = this.states[card.kind];
    state.set({ ...emptyState(), loading: true });
    this.http.get<DashboardValue>(`/api/v1/bi/dashboard/${card.path}?${current}`).subscribe({
      next: value => { if (generation === this.generation) state.update(s => ({ ...s, current: value, loading: false })); },
      error: error => { if (generation === this.generation) state.update(s => ({ ...s, currentError: this.error(error), loading: false })); },
    });
    this.http.get<DashboardValue>(`/api/v1/bi/dashboard/${card.path}?${prior}`).subscribe({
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
