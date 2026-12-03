import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { ActivatedRoute, convertToParamMap, provideRouter } from '@angular/router';
import { of, Subject } from 'rxjs';
import {
  LiveNotificationsChanged,
  LiveTicketChanged,
  Role,
  SessionUser,
  TicketDetail,
  TicketSummary,
} from './api/api.models';
import { AuthService } from './auth/auth.service';
import { LiveService } from './live/live.service';

export const tick = () => new Promise((resolve) => setTimeout(resolve));

/** Lets pending promises settle, then renders. */
export async function settle(fixture: { detectChanges(): void }): Promise<void> {
  await tick();
  fixture.detectChanges();
  await tick();
  fixture.detectChanges();
}

export const person = (id: string, displayName: string) => ({ id, displayName });
export const maya = person('maya', 'Maya Chen');
export const arif = person('arif', 'Arif Rahman');

export function sessionUser(role: Role, id: string, displayName: string): SessionUser {
  return {
    id,
    displayName,
    email: `${id}@demo.example.test`,
    role,
    jobTitle: role === 'Technician' ? 'IT Support' : 'Marketing Lead',
    workspace: { id: 'w1', name: 'Northwind Studio', isDemo: true },
  };
}

export function summary(overrides: Partial<TicketSummary> = {}): TicketSummary {
  return {
    id: 't1',
    reference: 'HD-0001',
    title: 'Wi-Fi drops in Room B',
    category: 'Network',
    priority: 'Normal',
    impact: 'MyTeam',
    status: 'New',
    createdAt: '2026-12-02T09:00:00Z',
    updatedAt: '2026-12-02T09:00:00Z',
    dueAt: '2026-12-03T09:00:00Z',
    sla: 'OnTrack',
    commentCount: 0,
    createdBy: maya,
    assignedTo: null,
    ...overrides,
  };
}

export function detail(overrides: Partial<TicketDetail> = {}): TicketDetail {
  const { commentCount: _count, ...base } = summary();
  return {
    ...base,
    description: 'The Wi-Fi drops every few minutes.',
    version: 3,
    resolutionNote: null,
    resolvedAt: null,
    closedAt: null,
    allowedActions: [],
    comments: [],
    activities: [],
    ...overrides,
  };
}

/** Mocks the session and the live hub, and wires HTTP testing. */
export function setupPage(user: SessionUser, ticketId = 't1') {
  const auth = {
    user: signal<SessionUser | null>(user),
    epoch: signal(0),
    prepareMutation: () => Promise.resolve(),
    homeUrl: () => '/',
  };
  const live = {
    ticketChanged$: new Subject<LiveTicketChanged>(),
    notificationsChanged$: new Subject<LiveNotificationsChanged>(),
    reconnected$: new Subject<void>(),
  };
  TestBed.configureTestingModule({
    providers: [
      provideHttpClient(),
      provideHttpClientTesting(),
      provideRouter([]),
      { provide: AuthService, useValue: auth },
      { provide: LiveService, useValue: live },
      {
        provide: ActivatedRoute,
        useValue: { paramMap: of(convertToParamMap({ id: ticketId })) },
      },
    ],
  });
  return { auth, live, http: TestBed.inject(HttpTestingController) };
}
