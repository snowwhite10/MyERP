import { HttpClient, HttpParams } from '@angular/common/http';
import { inject, Injectable, signal } from '@angular/core';
import { Observable } from 'rxjs';
import { CompanyContextService } from '../../../core/company/company-context.service';
import { PagedResult } from '../../../shared/list-page/table-query';
import { documentTypeKey } from '../approvals/approval.service';

export interface NotificationItem {
  id: number;
  category: string;
  title: string;
  body: string;
  targetPath: string | null;
  createdAt: string;
  readAt: string | null;
}

const API = '/api/v1/sys/notifications';

/** 已有三語名稱的通知類別；其他類別（新模組尚未加入翻譯）顯示原始代碼。 */
export const NOTIFICATION_CATEGORIES = ['approval'] as const;

export function notificationCategoryKey(category: string): string | null {
  return (NOTIFICATION_CATEGORIES as readonly string[]).includes(category) ? `sys.notifications.categories.${category}` : null;
}

/** 通知標題的翻譯 key 與參數。 */
export interface NotificationTitle {
  key: string;
  typeKey: string;
}

/** 審批引擎發布的標題是訊息代碼 `approval.{pending|approved|rejected}:{單據類型}`（REQ_F4117.30.4）。 */
const APPROVAL_TITLE = /^approval\.(pending|approved|rejected):([A-Z][A-Z0-9]*\.[A-Z0-9_]+)$/;

/** 已知訊息代碼回傳翻譯 key 與單據類型名稱 key；其他標題（純文字）回傳 null，原樣顯示。 */
export function notificationTitle(title: string): NotificationTitle | null {
  const match = APPROVAL_TITLE.exec(title);
  if (!match) return null;
  return { key: `sys.notifications.messages.${match[1]}`, typeKey: documentTypeKey(match[2]) };
}

@Injectable({ providedIn: 'root' })
export class NotificationService {
  private readonly http = inject(HttpClient);
  private readonly company = inject(CompanyContextService);
  readonly unreadCount = signal(0);
  private countRequest = 0;

  list(page: number, pageSize: number, unreadOnly: boolean): Observable<PagedResult<NotificationItem>> {
    return this.http.get<PagedResult<NotificationItem>>(API, {
      params: new HttpParams().set('page', page).set('pageSize', pageSize).set('unreadOnly', unreadOnly),
    });
  }

  refreshCount(): void {
    const request = ++this.countRequest;
    const companyId = this.company.current()?.id;
    if (!companyId) { this.unreadCount.set(0); return; }
    this.http.get<{ count: number }>(`${API}/unread-count`).subscribe({
      next: ({ count }) => { if (request === this.countRequest && this.company.current()?.id === companyId) this.unreadCount.set(count); },
      error: () => { if (request === this.countRequest && this.company.current()?.id === companyId) this.unreadCount.set(0); },
    });
  }

  markRead(id: number): Observable<void> { return this.http.post<void>(`${API}/${id}/read`, {}); }
  markAllRead(): Observable<{ updatedCount: number }> { return this.http.post<{ updatedCount: number }>(`${API}/read-all`, {}); }
}
