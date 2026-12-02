import { HttpErrorResponse } from '@angular/common/http';
import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { beforeEach, describe, expect, it, vi } from 'vitest';
import { AuthService } from './auth.service';
import { Login } from './login';

describe('Login', () => {
  const signIn = vi.fn();
  let navigateByUrl: ReturnType<typeof vi.spyOn>;

  beforeEach(() => {
    signIn.mockReset();
    TestBed.configureTestingModule({
      imports: [Login],
      providers: [
        provideRouter([]),
        { provide: AuthService, useValue: { signIn, homeUrl: () => '/requests' } },
      ],
    });
    navigateByUrl = vi.spyOn(TestBed.inject(Router), 'navigateByUrl').mockResolvedValue(true);
  });

  function fill(fixture: ReturnType<typeof TestBed.createComponent<Login>>) {
    const email = fixture.nativeElement.querySelector('input[type="email"]') as HTMLInputElement;
    const password = fixture.nativeElement.querySelector(
      'input[type="password"]',
    ) as HTMLInputElement;
    email.value = 'employee.a@example.test';
    email.dispatchEvent(new Event('input'));
    password.value = 'secret';
    password.dispatchEvent(new Event('input'));
  }

  it('signs in and goes to the role home', async () => {
    signIn.mockResolvedValue(undefined);
    const fixture = TestBed.createComponent(Login);
    fixture.detectChanges();
    fill(fixture);
    fixture.nativeElement.querySelector('form').dispatchEvent(new Event('submit'));
    await fixture.whenStable();
    expect(signIn).toHaveBeenCalledWith('employee.a@example.test', 'secret');
    expect(navigateByUrl).toHaveBeenCalledWith('/requests');
  });

  it('shows a clear message for wrong credentials', async () => {
    signIn.mockRejectedValue(new HttpErrorResponse({ status: 401 }));
    const fixture = TestBed.createComponent(Login);
    fixture.detectChanges();
    fill(fixture);
    fixture.nativeElement.querySelector('form').dispatchEvent(new Event('submit'));
    await fixture.whenStable();
    fixture.detectChanges();
    expect(fixture.nativeElement.querySelector('[role="alert"]').textContent).toContain(
      'incorrect',
    );
    expect(navigateByUrl).not.toHaveBeenCalled();
  });
});
