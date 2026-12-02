import { HttpClient, provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { Router } from '@angular/router';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { AuthService } from './auth.service';
import { sessionInterceptor } from './session.interceptor';

describe('session expiry', () => {
  let http: HttpTestingController;
  let client: HttpClient;
  let auth: AuthService;
  const navigate = vi.fn().mockResolvedValue(true);
  beforeEach(() => {
    navigate.mockClear();
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(withInterceptors([sessionInterceptor])),
        provideHttpClientTesting(),
        { provide: Router, useValue: { navigate, url: '/requests' } },
      ],
    });
    http = TestBed.inject(HttpTestingController);
    client = TestBed.inject(HttpClient);
    auth = TestBed.inject(AuthService);
    auth.user.set({
      id: 'demo',
      displayName: 'Maya Chen',
      email: 'maya@demo.example.test',
      role: 'Employee',
      jobTitle: 'Marketing Lead',
      workspace: { id: 'w', name: 'Northwind Studio', isDemo: true },
    });
  });
  afterEach(() => http.verify());

  it('clears an expired identity and sends the visitor to the landing page', () => {
    client.get('/api/tickets').subscribe({ error: () => {} });
    http.expectOne('/api/tickets').flush(null, { status: 401, statusText: 'Unauthorized' });
    expect(auth.user()).toBeNull();
    expect(navigate).toHaveBeenCalledWith(['/'], { queryParams: { reason: 'expired' } });
  });

  it('keeps login failures on the login form instead of redirecting', () => {
    client.post('/api/auth/login', {}).subscribe({ error: () => {} });
    http.expectOne('/api/auth/login').flush(null, { status: 401, statusText: 'Unauthorized' });
    expect(navigate).not.toHaveBeenCalled();
  });
});
