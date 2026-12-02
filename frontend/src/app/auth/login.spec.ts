import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { ActivatedRoute, Router } from '@angular/router';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { AuthService, DemoAccess } from './auth.service';
import { Login } from './login';

describe('Login demo access', () => {
  let http: HttpTestingController;
  let auth: AuthService;

  const access: DemoAccess = {
    password: 'server-supplied-demo-password',
    accounts: [
      { name: 'Employee A', email: 'employee.a@example.test', role: 'Employee' },
      { name: 'Technician A', email: 'technician.a@example.test', role: 'Technician' },
    ],
  };

  beforeEach(() => {
    TestBed.configureTestingModule({
      imports: [Login],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: Router, useValue: { navigateByUrl: vi.fn() } },
        { provide: ActivatedRoute, useValue: { snapshot: { queryParamMap: { get: () => null } } } },
      ],
    });
    http = TestBed.inject(HttpTestingController);
    auth = TestBed.inject(AuthService);
    auth.state.set('ready');
  });

  afterEach(() => http.verify());

  it('shows the returned password and fills both fields without submitting', () => {
    const fixture = TestBed.createComponent(Login);
    fixture.detectChanges();
    http.expectOne('/api/auth/demo-access').flush(access);
    fixture.detectChanges();

    const details = fixture.nativeElement.querySelector('details') as HTMLDetailsElement;
    details.open = true;
    fixture.detectChanges();
    expect(fixture.nativeElement.textContent).toContain(access.password);

    const account = fixture.nativeElement.querySelector(
      '.account-list button',
    ) as HTMLButtonElement;
    account.click();
    fixture.detectChanges();

    expect(
      (fixture.nativeElement.querySelector('input[type="email"]') as HTMLInputElement).value,
    ).toBe(access.accounts[0].email);
    expect(
      (
        fixture.nativeElement.querySelector(
          'input[autocomplete="current-password"]',
        ) as HTMLInputElement
      ).value,
    ).toBe(access.password);
    http.expectNone('/api/auth/login');
  });

  it('hides demo access when the endpoint returns 204', () => {
    const fixture = TestBed.createComponent(Login);
    fixture.detectChanges();
    http.expectOne('/api/auth/demo-access').flush(null, { status: 204, statusText: 'No Content' });
    fixture.detectChanges();

    expect(fixture.nativeElement.querySelector('details.demo-accounts')).toBeNull();
  });

  it('offers a local retry after a fetch error and preserves manual input', () => {
    const fixture = TestBed.createComponent(Login);
    fixture.detectChanges();
    http
      .expectOne('/api/auth/demo-access')
      .flush(null, { status: 503, statusText: 'Service Unavailable' });
    fixture.detectChanges();

    const email = fixture.nativeElement.querySelector('input[type="email"]') as HTMLInputElement;
    const password = fixture.nativeElement.querySelector(
      'input[autocomplete="current-password"]',
    ) as HTMLInputElement;
    email.value = 'manual@example.test';
    email.dispatchEvent(new Event('input'));
    password.value = 'manual-pass';
    password.dispatchEvent(new Event('input'));
    (fixture.nativeElement.querySelector('.demo-retry') as HTMLButtonElement).click();
    fixture.detectChanges();
    http.expectOne('/api/auth/demo-access').flush(access);
    fixture.detectChanges();

    expect(email.value).toBe('manual@example.test');
    expect(password.value).toBe('manual-pass');
  });

  it('cancels the optional request when the login component is destroyed', () => {
    const fixture = TestBed.createComponent(Login);
    fixture.detectChanges();
    const request = http.expectOne('/api/auth/demo-access');

    fixture.destroy();

    expect(request.cancelled).toBe(true);
  });
});
