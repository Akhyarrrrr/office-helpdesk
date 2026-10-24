import { TestBed } from '@angular/core/testing';
import { signal } from '@angular/core';
import { ActivatedRoute, convertToParamMap, provideRouter } from '@angular/router';
import { of } from 'rxjs';
import { describe, expect, it, vi } from 'vitest';
import { HttpErrorResponse } from '@angular/common/http';
import { AuthService } from '../auth/auth.service';
import { TicketApi } from './ticket-api';
import { TicketDetail } from './ticket-detail';

describe('ticket workflow affordances', () => {
  async function render(
    role: 'Employee' | 'Technician',
    status: string,
    assignedId: string | null,
  ) {
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        {
          provide: ActivatedRoute,
          useValue: {
            paramMap: of(convertToParamMap({ id: 'ticket-id' })),
            snapshot: {
              queryParamMap: convertToParamMap({ returnTo: '/tickets?status=Open&page=2' }),
            },
          },
        },
        { provide: AuthService, useValue: { user: signal({ id: 'current-user', role }) } },
        {
          provide: TicketApi,
          useValue: {
            detail: () =>
              of({
                id: 'ticket-id',
                reference: 'HD-0001',
                title: 'Printer queue',
                description: 'Synthetic issue',
                status,
                category: 'Printer',
                priority: 'Normal',
                createdAt: '2026-10-23T12:00:00Z',
                updatedAt: '2026-10-23T12:00:00Z',
                version: 1,
                createdBy: { id: 'employee', displayName: 'Employee A' },
                assignedTo: assignedId ? { id: assignedId, displayName: 'Technician A' } : null,
                comments: [],
                activities: [],
              }),
          },
        },
      ],
    });
    const fixture = TestBed.createComponent(TicketDetail);
    await fixture.whenStable();
    fixture.detectChanges();
    return fixture.nativeElement as HTMLElement;
  }
  it('offers claim to a technician on an open unassigned ticket', async () => {
    const view = await render('Technician', 'Open', null);
    expect(view.textContent).toContain('Claim ticket');
    expect(view.textContent).not.toContain('Resolve ticket');
  });
  it('returns to the filtered queue instead of discarding list context', async () => {
    const view = await render('Technician', 'Open', null);
    expect(view.querySelector('a.back-link')?.getAttribute('href')).toBe(
      '/tickets?status=Open&page=2',
    );
  });
  it('offers resolution only to the assigned technician', async () => {
    const view = await render('Technician', 'InProgress', 'someone-else');
    expect(view.textContent).not.toContain('Resolve ticket');
    expect(view.querySelector('textarea')).toBeNull();
  });
  it('offers the employee a reason form for reopening a resolved ticket', async () => {
    const view = await render('Employee', 'Resolved', 'technician');
    expect(view.textContent).toContain('Reopen ticket');
  });

  it('renders comment markup as plain text without creating HTML elements', async () => {
    await render('Employee', 'Open', null);
    const fixture = TestBed.createComponent(TicketDetail);
    await fixture.whenStable();
    const current = fixture.componentInstance['ticket']()!;
    fixture.componentInstance['ticket'].set({
      ...current,
      comments: [
        {
          id: 'comment',
          actor: { id: 'employee', displayName: 'Employee A' },
          body: '<img src=x onerror=alert(1)>',
          createdAt: '2026-10-23T12:00:00Z',
        },
      ],
    });
    fixture.detectChanges();
    expect(fixture.nativeElement.textContent).toContain('<img src=x onerror=alert(1)>');
    expect(fixture.nativeElement.querySelector('img')).toBeNull();
  });

  it('retains a comment on conflict and permits retry only after a fresh read', async () => {
    await render('Employee', 'InProgress', 'technician');
    const fixture = TestBed.createComponent(TicketDetail);
    await fixture.whenStable();
    const api = TestBed.inject(TicketApi);
    api.act = vi.fn().mockRejectedValue(new HttpErrorResponse({ status: 409 }));
    fixture.componentInstance['comment'].setValue('Keep this draft after a competing update.');
    await fixture.componentInstance['mutate']('comments');
    expect(fixture.componentInstance['conflict']()).toBe(true);
    expect(fixture.componentInstance['comment'].value).toBe(
      'Keep this draft after a competing update.',
    );
    await fixture.componentInstance['load']();
    expect(fixture.componentInstance['conflict']()).toBe(false);
    expect(fixture.componentInstance['comment'].value).toBe(
      'Keep this draft after a competing update.',
    );
  });
});
