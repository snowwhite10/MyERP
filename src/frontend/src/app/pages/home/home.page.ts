import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { RouterLink } from '@angular/router';
import { TranslatePipe } from '@ngx-translate/core';
import { AuthService } from '../../core/auth/auth.service';
import { CompanyContextService } from '../../core/company/company-context.service';

/**
 * 首頁（介面 1.1，REQ_F4111.1.2）：顯示帳號、目前公司與個人操作入口。業務指標見 BI 報表與財務儀表板，首頁不放示範圖表。
 */
@Component({
  selector: 'erp-home-page',
  imports: [RouterLink, TranslatePipe],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <h1 class="erp-page-title" data-testid="home-title">{{ 'layout.home.welcome' | translate }}</h1>
    <p data-testid="home-identity">{{ auth.username() }} @if (company.current(); as selected) { · {{ selected.name }} }</p>
    <nav class="erp-home__links">
      <a routerLink="/change-password" data-testid="home-change-password">{{ 'layout.header.changePassword' | translate }}</a>
      <a routerLink="/personal-settings" data-testid="home-personal-settings">{{ 'layout.header.personalSettings' | translate }}</a>
    </nav>
  `,
  styles: `
    .erp-page-title {
      margin: 0 0 var(--erp-space-2);
      font-size: 20px;
      font-weight: 600;
      color: var(--erp-color-text);
    }
    .erp-home__links { display: flex; gap: 18px; margin-bottom: var(--erp-space-2); }
  `,
})
export class HomePage {
  protected readonly auth = inject(AuthService);
  protected readonly company = inject(CompanyContextService);
}
