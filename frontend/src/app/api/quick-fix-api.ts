import { HttpClient } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { AuthService } from '../auth/auth.service';
import { QuickFix, TicketCategory } from './api.models';

@Injectable({ providedIn: 'root' })
export class QuickFixApi {
  private readonly http = inject(HttpClient);
  private readonly auth = inject(AuthService);

  list(category?: TicketCategory) {
    return this.http.get<QuickFix[]>('/api/quick-fixes', {
      params: category ? { category } : {},
    });
  }

  async worked(key: string): Promise<void> {
    await this.auth.prepareMutation();
    await firstValueFrom(
      this.http.post<void>(`/api/quick-fixes/${encodeURIComponent(key)}/worked`, null),
    );
  }
}
