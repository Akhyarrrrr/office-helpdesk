import { HttpClient } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { DemoPerson, Role, SessionUser } from './api.models';

/** Raw demo endpoints. CSRF handling and session state live in AuthService. */
@Injectable({ providedIn: 'root' })
export class DemoApi {
  private readonly http = inject(HttpClient);

  start(role: Role) {
    return this.http.post<SessionUser>('/api/demo/start', { role });
  }

  people() {
    return this.http.get<DemoPerson[]>('/api/demo/people');
  }

  switch(userId: string) {
    return this.http.post<SessionUser>('/api/demo/switch', { userId });
  }
}
