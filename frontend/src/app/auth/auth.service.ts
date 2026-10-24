import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { Injectable, inject, signal } from '@angular/core';
import { firstValueFrom, Observable } from 'rxjs';

export interface SessionUser {
  id: string;
  displayName: string;
  email: string;
  role: 'Employee' | 'Technician';
}

export interface DemoAccess {
  password: string;
  accounts: { name: string; email: string; role: 'Employee' | 'Technician' }[];
}

@Injectable({ providedIn: 'root' })
export class AuthService {
  private readonly http = inject(HttpClient);
  private initialization?: Promise<void>;
  readonly user = signal<SessionUser | null>(null);
  readonly state = signal<'loading' | 'ready' | 'error'>('loading');

  getDemoAccess(): Observable<DemoAccess | null> {
    return this.http.get<DemoAccess | null>('/api/auth/demo-access');
  }

  initialize(force = false): Promise<void> {
    if (!this.initialization || force) {
      this.initialization = this.restoreSession();
    }
    return this.initialization;
  }

  async signIn(email: string, password: string): Promise<void> {
    await this.refreshCsrf();
    const user = await firstValueFrom(
      this.http.post<SessionUser>('/api/auth/login', { email, password }),
    );
    this.user.set(user);
    this.state.set('ready');
    try {
      await this.refreshCsrf();
    } catch {
      // The sign-in cookie is valid; mutations refresh CSRF before their POST.
    }
  }

  async signOut(): Promise<void> {
    await this.refreshCsrf();
    try {
      await firstValueFrom(this.http.post<void>('/api/auth/logout', {}));
    } catch (error) {
      if (!(error instanceof HttpErrorResponse) || error.status !== 401) throw error;
    }
    this.user.set(null);
    await this.refreshCsrf();
  }

  prepareMutation(): Promise<void> {
    return this.refreshCsrf();
  }

  expireSession(): void {
    this.user.set(null);
    this.state.set('ready');
  }

  homeUrl(): string {
    return '/tickets';
  }

  private async restoreSession(): Promise<void> {
    this.state.set('loading');
    try {
      await this.refreshCsrf();
      try {
        this.user.set(await firstValueFrom(this.http.get<SessionUser>('/api/auth/session')));
      } catch (error) {
        if (!(error instanceof HttpErrorResponse) || error.status !== 401) throw error;
        this.user.set(null);
      }
      this.state.set('ready');
    } catch {
      this.state.set('error');
    }
  }

  private refreshCsrf(): Promise<void> {
    return firstValueFrom(this.http.get<void>('/api/auth/csrf'));
  }
}
