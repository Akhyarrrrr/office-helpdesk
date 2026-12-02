import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { afterEach, beforeEach, describe, expect, it } from 'vitest';
import { SessionUser } from '../api/api.models';
import { TourService } from '../tour/tour.service';
import { AuthService } from './auth.service';

const user = (over: Partial<SessionUser> = {}): SessionUser => ({
  id: 'u1',
  displayName: 'Maya Chen',
  email: 'maya@demo.example.test',
  role: 'Employee',
  jobTitle: 'Marketing Lead',
  workspace: { id: 'w1', name: 'Northwind Studio', isDemo: true },
  ...over,
});

const tick = () => new Promise((resolve) => setTimeout(resolve));

describe('AuthService', () => {
  let auth: AuthService;
  let http: HttpTestingController;

  beforeEach(() => {
    sessionStorage.clear();
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    auth = TestBed.inject(AuthService);
    http = TestBed.inject(HttpTestingController);
  });
  afterEach(() => http.verify());

  it('keeps a successful login when the following CSRF refresh is unavailable', async () => {
    const result = auth.signIn('a@example.test', 'pw').catch((error: unknown) => error);
    http.expectOne('/api/auth/csrf').flush(null);
    await tick();
    http.expectOne('/api/auth/login').flush(user());
    await tick();
    http
      .expectOne('/api/auth/csrf')
      .flush('Unavailable', { status: 503, statusText: 'Service Unavailable' });

    expect(await result).toBeUndefined();
    expect(auth.user()?.displayName).toBe('Maya Chen');
    expect(auth.state()).toBe('ready');
  });

  it('clears local account state when logout discovers an expired session', async () => {
    auth.user.set(user());
    const result = auth.signOut();
    http.expectOne('/api/auth/csrf').flush(null);
    await tick();
    http.expectOne('/api/auth/logout').flush(null, { status: 401, statusText: 'Unauthorized' });
    await tick();
    http.expectOne('/api/auth/csrf').flush(null);
    await result;
    expect(auth.user()).toBeNull();
  });

  it('starts a demo: csrf, start, reset the tour, csrf again', async () => {
    const tour = TestBed.inject(TourService);
    tour.mark('report');
    const result = auth.startDemo('Technician');
    http.expectOne('/api/auth/csrf').flush(null);
    await tick();
    const start = http.expectOne('/api/demo/start');
    expect(start.request.body).toEqual({ role: 'Technician' });
    start.flush(user({ displayName: 'Arif Rahman', role: 'Technician' }));
    await tick();
    http.expectOne('/api/auth/csrf').flush(null);
    await result;

    expect(auth.user()?.role).toBe('Technician');
    expect(tour.doneCount()).toBe(0);
    expect(auth.homeUrl()).toBe('/board');
  });

  it('switching to a technician ticks the tour and refetches csrf', async () => {
    const tour = TestBed.inject(TourService);
    auth.user.set(user());
    const epoch = auth.epoch();
    const result = auth.switchTo('u2');
    http.expectOne('/api/auth/csrf').flush(null);
    await tick();
    const request = http.expectOne('/api/demo/switch');
    expect(request.request.body).toEqual({ userId: 'u2' });
    request.flush(user({ id: 'u2', displayName: 'Arif Rahman', role: 'Technician' }));
    await tick();
    http.expectOne('/api/auth/csrf').flush(null);
    await result;

    expect(auth.user()?.id).toBe('u2');
    expect(auth.epoch()).toBeGreaterThan(epoch);
    expect(tour.doneKeys()).toContain('switch');
  });
});
