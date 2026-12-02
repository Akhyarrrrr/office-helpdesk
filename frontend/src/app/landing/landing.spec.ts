import { HttpErrorResponse, HttpHeaders } from '@angular/common/http';
import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { beforeEach, describe, expect, it, vi } from 'vitest';
import { SessionUser } from '../api/api.models';
import { AuthService } from '../auth/auth.service';
import { Landing } from './landing';

describe('Landing', () => {
  const user = signal<SessionUser | null>(null);
  const startDemo = vi.fn();
  let navigateByUrl: ReturnType<typeof vi.spyOn>;

  function render() {
    const fixture = TestBed.createComponent(Landing);
    fixture.detectChanges();
    return fixture;
  }
  const buttons = (f: ReturnType<typeof render>) =>
    Array.from(f.nativeElement.querySelectorAll('.ctas button')) as HTMLButtonElement[];

  beforeEach(() => {
    user.set(null);
    startDemo.mockReset();
    TestBed.configureTestingModule({
      imports: [Landing],
      providers: [
        provideRouter([]),
        {
          provide: AuthService,
          useValue: {
            user,
            initialize: () => Promise.resolve(),
            startDemo,
            homeUrl: (r?: string) => (r === 'Technician' ? '/board' : '/requests'),
          },
        },
      ],
    });
    navigateByUrl = vi.spyOn(TestBed.inject(Router), 'navigateByUrl').mockResolvedValue(true);
  });

  it('shows the hero and starts a demo as the chosen role', async () => {
    startDemo.mockResolvedValue({ role: 'Technician' });
    const fixture = render();
    expect(fixture.nativeElement.querySelector('h1').textContent).toContain('Broken. Reported.');
    const [, technician] = buttons(fixture);
    expect(technician.textContent).toContain('Start as Technician');
    technician.click();
    await fixture.whenStable();
    expect(startDemo).toHaveBeenCalledWith('Technician');
    expect(navigateByUrl).toHaveBeenCalledWith('/board');
  });

  it('shows a busy state while the workspace is created', async () => {
    let finish!: (v: unknown) => void;
    startDemo.mockReturnValue(new Promise((r) => (finish = r)));
    const fixture = render();
    buttons(fixture)[0].click();
    fixture.detectChanges();
    expect(buttons(fixture).every((b) => b.disabled)).toBe(true);
    expect(fixture.nativeElement.textContent).toContain('Creating your workspace');
    finish({ role: 'Employee' });
    await fixture.whenStable();
  });

  it('explains a 429 in plain words', async () => {
    startDemo.mockRejectedValue(
      new HttpErrorResponse({ status: 429, headers: new HttpHeaders({ 'Retry-After': '600' }) }),
    );
    const fixture = render();
    buttons(fixture)[0].click();
    await fixture.whenStable();
    fixture.detectChanges();
    expect(fixture.nativeElement.querySelector('[role="alert"]').textContent).toContain(
      'about 10 minutes',
    );
  });

  it('offers to continue when a session already exists', () => {
    user.set({ displayName: 'Maya Chen', role: 'Employee' } as SessionUser);
    const fixture = render();
    expect(buttons(fixture)[0].textContent).toContain('Continue as Maya Chen');
  });
});
