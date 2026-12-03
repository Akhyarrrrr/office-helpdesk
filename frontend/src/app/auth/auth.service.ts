import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { inject, Injectable, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { Role, SessionUser } from '../api/api.models';
import { DemoApi } from '../api/demo-api';
import { TourService } from '../tour/tour.service';

@Injectable({ providedIn: 'root' })
export class AuthService {
  private readonly http = inject(HttpClient);
  private readonly demo = inject(DemoApi);
  private readonly tour = inject(TourService);
  private initialization?: Promise<void>;
  readonly user = signal<SessionUser | null>(null);
  readonly state = signal<'loading' | 'ready' | 'error'>('loading');
  /** Bumps whenever the identity changes, so open pages can refetch their data. */
  readonly epoch = signal(0);

  initialize(force = false): Promise<void> {
    if (!this.initialization || force) {
      this.initialization = this.restoreSession();
    }
    return this.initialization;
  }

  async signIn(email: string, password: string): Promise<void> {
    await this.refreshCsrf();
    this.adopt(
      await firstValueFrom(this.http.post<SessionUser>('/api/auth/login', { email, password })),
    );
    await this.refreshCsrfQuietly();
  }

  async startDemo(role: Role): Promise<SessionUser> {
    await this.refreshCsrf();
    const user = await firstValueFrom(this.demo.start(role));
    this.tour.reset();
    this.adopt(user);
    await this.refreshCsrfQuietly();
    return user;
  }

  async switchTo(userId: string): Promise<SessionUser> {
    await this.refreshCsrf();
    const user = await firstValueFrom(this.demo.switch(userId));
    this.adopt(user);
    if (user.role === 'Technician') this.tour.mark('switch');
    await this.refreshCsrfQuietly();
    return user;
  }

  async signOut(): Promise<void> {
    await this.refreshCsrf();
    try {
      await firstValueFrom(this.http.post<void>('/api/auth/logout', {}));
    } catch (error) {
      if (!(error instanceof HttpErrorResponse) || error.status !== 401) throw error;
    }
    this.user.set(null);
    this.epoch.update((n) => n + 1);
    await this.refreshCsrf();
  }

  prepareMutation(): Promise<void> {
    return this.refreshCsrf();
  }

  expireSession(): void {
    this.user.set(null);
    this.state.set('ready');
    this.epoch.update((n) => n + 1);
  }

  homeUrl(role: Role | undefined = this.user()?.role): string {
    return role === 'Technician' ? '/board' : role === 'Employee' ? '/requests' : '/';
  }

  private adopt(user: SessionUser): void {
    this.user.set(user);
    this.state.set('ready');
    this.epoch.update((n) => n + 1);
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

  private async refreshCsrfQuietly(): Promise<void> {
    try {
      await this.refreshCsrf();
    } catch {
      // The session cookie is valid; every mutation refreshes CSRF before its POST.
    }
  }

  private refreshCsrf(): Promise<void> {
    return firstValueFrom(this.http.get<void>('/api/auth/csrf'));
  }
}
