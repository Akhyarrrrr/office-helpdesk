import { HttpClient } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { AuthService } from '../auth/auth.service';
import { CreateTicket, TicketDetail, TicketPage, TicketFilters } from './ticket.models';

@Injectable({ providedIn: 'root' })
export class TicketApi {
  private readonly http = inject(HttpClient);
  private readonly auth = inject(AuthService);
  list(page: number, pageSize: number, filters?: TicketFilters) {
    return this.http.get<TicketPage>('/api/tickets', { params: { page, pageSize, ...filters } });
  }
  detail(id: string) {
    return this.http.get<TicketDetail>(`/api/tickets/${encodeURIComponent(id)}`);
  }
  async create(ticket: CreateTicket): Promise<TicketDetail> {
    await this.auth.prepareMutation();
    return firstValueFrom(this.http.post<TicketDetail>('/api/tickets', ticket));
  }
  async act(
    id: string,
    action: 'claim' | 'resolve' | 'reopen' | 'comments',
    version: number,
    text = '',
  ): Promise<TicketDetail> {
    await this.auth.prepareMutation();
    const body =
      action === 'comments'
        ? { version, body: text }
        : action === 'resolve'
          ? { version, note: text }
          : action === 'reopen'
            ? { version, reason: text }
            : { version };
    return firstValueFrom(
      this.http.post<TicketDetail>(`/api/tickets/${encodeURIComponent(id)}/${action}`, body),
    );
  }
}
