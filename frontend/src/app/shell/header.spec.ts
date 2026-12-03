import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { afterEach, beforeEach, describe, expect, it } from 'vitest';
import { SessionUser } from '../api/api.models';
import { AuthService } from '../auth/auth.service';
import { LiveService } from '../live/live.service';
import { TourService } from '../tour/tour.service';
import { Subject } from 'rxjs';
import { Header } from './header';

const maya: SessionUser = {
  id: 'maya',
  displayName: 'Maya Chen',
  email: 'm@demo.example.test',
  role: 'Employee',
  jobTitle: 'Marketing Lead',
  workspace: { id: 'w', name: 'Northwind Studio', isDemo: true },
};

describe('Header', () => {
  let http: HttpTestingController;
  beforeEach(() => {
    sessionStorage.clear();
    TestBed.configureTestingModule({
      imports: [Header],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([]),
        {
          provide: LiveService,
          useValue: { notificationsChanged$: new Subject(), reconnected$: new Subject() },
        },
      ],
    });
    http = TestBed.inject(HttpTestingController);
  });
  afterEach(() => http.verify());

  it('offers sign in to guests', () => {
    const fixture = TestBed.createComponent(Header);
    fixture.detectChanges();
    expect(fixture.nativeElement.textContent).toContain('Sign in');
    expect(fixture.nativeElement.querySelector('.ibtn')).toBeNull();
  });

  it('shows nav, unread badge, tour pill and switcher for a demo employee', async () => {
    TestBed.inject(AuthService).user.set(maya);
    const fixture = TestBed.createComponent(Header);
    fixture.detectChanges();
    http.expectOne('/api/notifications').flush({ unreadCount: 2, items: [] });
    http.expectOne('/api/demo/people').flush([
      { id: 'maya', displayName: 'Maya Chen', jobTitle: 'Marketing Lead', role: 'Employee' },
      { id: 'arif', displayName: 'Arif Rahman', jobTitle: 'IT Support', role: 'Technician' },
    ]);
    await fixture.whenStable();
    fixture.detectChanges();

    const el: HTMLElement = fixture.nativeElement;
    expect(el.querySelector('.nav')!.textContent).toContain('My requests');
    expect(el.querySelector('.badge')!.textContent!.trim()).toBe('2');
    expect(el.querySelector('.ibtn')!.getAttribute('aria-label')).toBe('Notifications, 2 unread');
    expect(el.querySelector('.who')!.textContent).toContain('Viewing as');
    expect(el.querySelector('.tour-btn')!.textContent).toContain('Tour 0 of 4');

    TestBed.inject(TourService).mark('report');
    fixture.detectChanges();
    expect(el.querySelector('.tour-btn')!.textContent).toContain('Tour 1 of 4');
  });

  it('gives technicians Board and Insights, and hides the tour outside demos', async () => {
    TestBed.inject(AuthService).user.set({
      ...maya,
      role: 'Technician',
      workspace: { id: 's', name: 'Sample Office', isDemo: false },
    });
    const fixture = TestBed.createComponent(Header);
    fixture.detectChanges();
    http.expectOne('/api/notifications').flush({ unreadCount: 0, items: [] });
    await fixture.whenStable();
    fixture.detectChanges();
    const nav = fixture.nativeElement.querySelector('.nav').textContent;
    expect(nav).toContain('Board');
    expect(nav).toContain('Insights');
    expect(fixture.nativeElement.querySelector('.tour-btn')).toBeNull();
    expect(fixture.nativeElement.querySelector('.badge')).toBeNull();
  });

  it('opens notifications as a dialog that the bell and Escape close again', async () => {
    TestBed.inject(AuthService).user.set({
      ...maya,
      workspace: { id: 's', name: 'Sample Office', isDemo: false },
    });
    const fixture = TestBed.createComponent(Header);
    fixture.detectChanges();
    http.expectOne('/api/notifications').flush({ unreadCount: 0, items: [] });
    await fixture.whenStable();
    fixture.detectChanges();

    const bell: HTMLButtonElement = fixture.nativeElement.querySelector('.ibtn');
    const dialog = () => document.querySelector('[role="dialog"][aria-label="Notifications"]');
    bell.click();
    fixture.detectChanges();
    expect(bell.getAttribute('aria-expanded')).toBe('true');
    expect(dialog()!.textContent).toContain("You're all caught up.");

    bell.click();
    fixture.detectChanges();
    expect(dialog()).toBeNull();

    bell.click();
    fixture.detectChanges();
    dialog()!.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape', bubbles: true }));
    fixture.detectChanges();
    expect(dialog()).toBeNull();
    expect(bell.getAttribute('aria-expanded')).toBe('false');
  });
});
