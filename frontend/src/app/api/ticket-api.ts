import { HttpClient, HttpParams } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { AuthService } from '../auth/auth.service';
import { TourService } from '../tour/tour.service';
import {
  Board,
  CreateTicket,
  Technician,
  TicketCategory,
  TicketDetail,
  TicketFilters,
  TicketPage,
  TicketPriority,
} from './api.models';

@Injectable({ providedIn: 'root' })
export class TicketApi {
  private readonly http = inject(HttpClient);
  private readonly auth = inject(AuthService);
  private readonly tour = inject(TourService);

  list(page: number, pageSize: number, filters: TicketFilters = {}) {
    let params = new HttpParams().set('page', page).set('pageSize', pageSize);
    for (const [key, value] of Object.entries(filters)) {
      if (value) params = params.set(key, value);
    }
    return this.http.get<TicketPage>('/api/tickets', { params });
  }

  board() {
    return this.http.get<Board>('/api/tickets/board');
  }

  detail(id: string) {
    return this.http.get<TicketDetail>(this.url(id));
  }

  technicians() {
    return this.http.get<Technician[]>('/api/technicians');
  }

  async create(ticket: CreateTicket): Promise<TicketDetail> {
    const created = await this.post<TicketDetail>('/api/tickets', ticket);
    this.tour.mark('report');
    return created;
  }

  claim(id: string, version: number) {
    return this.post<TicketDetail>(`${this.url(id)}/claim`, { version });
  }

  assign(id: string, version: number, assigneeId: string) {
    return this.post<TicketDetail>(`${this.url(id)}/assign`, { version, assigneeId });
  }

  unassign(id: string, version: number) {
    return this.post<TicketDetail>(`${this.url(id)}/unassign`, { version });
  }

  triage(
    id: string,
    version: number,
    change: { priority?: TicketPriority; category?: TicketCategory },
  ) {
    return this.post<TicketDetail>(`${this.url(id)}/triage`, { version, ...change });
  }

  requestInfo(id: string, version: number, body: string) {
    return this.post<TicketDetail>(`${this.url(id)}/request-info`, { version, body });
  }

  comment(id: string, version: number, body: string, internal = false) {
    return this.post<TicketDetail>(`${this.url(id)}/comments`, { version, body, internal });
  }

  async resolve(id: string, version: number, note: string) {
    const ticket = await this.post<TicketDetail>(`${this.url(id)}/resolve`, { version, note });
    this.tour.mark('resolve');
    return ticket;
  }

  async confirm(id: string, version: number) {
    const ticket = await this.post<TicketDetail>(`${this.url(id)}/confirm`, { version });
    this.tour.mark('confirm');
    return ticket;
  }

  reopen(id: string, version: number, reason: string) {
    return this.post<TicketDetail>(`${this.url(id)}/reopen`, { version, reason });
  }

  private url(id: string) {
    return `/api/tickets/${encodeURIComponent(id)}`;
  }

  private async post<T>(url: string, body: unknown): Promise<T> {
    await this.auth.prepareMutation();
    return firstValueFrom(this.http.post<T>(url, body));
  }
}
