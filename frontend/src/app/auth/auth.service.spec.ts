import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { afterEach, beforeEach, describe, expect, it } from 'vitest';
import { AuthService, SessionUser } from './auth.service';

describe('AuthService session consistency', () => {
  let auth: AuthService;
  let http: HttpTestingController;
  const user: SessionUser = {
    id: 'synthetic-user-id',
    displayName: 'Employee A',
    email: 'employee.a@example.test',
    role: 'Employee',
  };

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    auth = TestBed.inject(AuthService);
    http = TestBed.inject(HttpTestingController);
  });
  afterEach(() => http.verify());

  it('keeps a successful login when the following CSRF refresh is unavailable', async () => {
    const result = auth
      .signIn(user.email, 'SyntheticFixtureOnly!2026')
      .catch((error: unknown) => error);
    http.expectOne('/api/auth/csrf').flush(null);
    await Promise.resolve();
    http.expectOne('/api/auth/login').flush(user);
    await Promise.resolve();
    http
      .expectOne('/api/auth/csrf')
      .flush('Unavailable', { status: 503, statusText: 'Service Unavailable' });

    expect(await result).toBeUndefined();
    expect(auth.user()).toEqual(user);
    expect(auth.state()).toBe('ready');
  });

  it('clears local account state when logout discovers an expired session', async () => {
    auth.user.set(user);
    const result = auth.signOut();
    http.expectOne('/api/auth/csrf').flush(null);
    await Promise.resolve();
    http.expectOne('/api/auth/logout').flush(null, { status: 401, statusText: 'Unauthorized' });
    await Promise.resolve();
    http.expectOne('/api/auth/csrf').flush(null);
    await result;

    expect(auth.user()).toBeNull();
  });
});
