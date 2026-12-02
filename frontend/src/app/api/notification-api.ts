import { HttpClient } from '@angular/common/http';
import { inject, Injectable, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { AuthService } from '../auth/auth.service';
import { NotificationItem, NotificationList } from './api.models';

@Injectable({ providedIn: 'root' })
export class NotificationApi {
  private readonly http = inject(HttpClient);
  private readonly auth = inject(AuthService);
  readonly unreadCount = signal(0);
  readonly items = signal<NotificationItem[]>([]);

  async refresh(): Promise<void> {
    const list = await firstValueFrom(this.http.get<NotificationList>('/api/notifications'));
    this.unreadCount.set(list.unreadCount);
    this.items.set(list.items);
  }

  /** An empty array marks everything read. */
  async markRead(ids: string[]): Promise<void> {
    await this.auth.prepareMutation();
    const result = await firstValueFrom(
      this.http.post<{ unreadCount: number }>('/api/notifications/read', { ids }),
    );
    this.unreadCount.set(result.unreadCount);
    this.items.update((items) =>
      items.map((item) => (!ids.length || ids.includes(item.id) ? { ...item, read: true } : item)),
    );
  }

  clear(): void {
    this.unreadCount.set(0);
    this.items.set([]);
  }
}
