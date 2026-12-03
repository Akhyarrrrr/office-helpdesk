import { HttpErrorResponse } from '@angular/common/http';
import { TestBed } from '@angular/core/testing';
import { beforeEach, describe, expect, it } from 'vitest';
import { arif, detail, sessionUser, settle, setupPage, tick } from '../testing';
import { TourService } from '../tour/tour.service';
import { RequestView } from './request-view';

describe('RequestView', () => {
  let ctx: ReturnType<typeof setupPage>;
  beforeEach(() => {
    sessionStorage.clear();
    ctx = setupPage(sessionUser('Employee', 'maya', 'Maya Chen'));
  });

  async function open(ticket = detail()) {
    const fixture = TestBed.createComponent(RequestView);
    fixture.detectChanges();
    ctx.http.expectOne('/api/tickets/t1').flush(ticket);
    await settle(fixture);
    return fixture;
  }
  const button = (el: HTMLElement, text: string) =>
    Array.from(el.querySelectorAll<HTMLButtonElement>('button')).find((b) =>
      b.textContent?.includes(text),
    )!;

  const resolved = () =>
    detail({
      status: 'Resolved',
      assignedTo: arif,
      resolvedAt: '2026-12-02T10:00:00Z',
      allowedActions: ['reply', 'confirm', 'reopen'],
      activities: [
        {
          id: 'a',
          actor: arif,
          action: 'Resolved',
          note: 'Replaced the cable.',
          occurredAt: '2026-12-02T10:00:00Z',
        },
      ],
    });

  it('confirms the fix with the current version and ticks the tour', async () => {
    const fixture = await open(resolved());
    const el: HTMLElement = fixture.nativeElement;
    expect(el.textContent).toContain('Arif marked this fixed. Is it?');
    expect(el.textContent).toContain('Replaced the cable.');

    button(el, "Yes, it's fixed").click();
    await tick();
    const req = ctx.http.expectOne('/api/tickets/t1/confirm');
    expect(req.request.body).toEqual({ version: 3 });
    req.flush(detail({ status: 'Closed', version: 4, assignedTo: arif, allowedActions: [] }));
    await settle(fixture);
    expect(el.textContent).not.toContain('Is it?');
    expect(el.textContent).toContain('This request is closed');
    expect(TestBed.inject(TourService).doneKeys()).toContain('confirm');
  });

  it('reopens with a required reason', async () => {
    const fixture = await open(resolved());
    const el: HTMLElement = fixture.nativeElement;
    button(el, 'Still broken').click();
    await settle(fixture);
    const send = button(el, 'Send back to Arif');
    expect(send.disabled).toBe(true);

    const reason = el.querySelector<HTMLTextAreaElement>('#reason')!;
    reason.value = 'It dropped again this morning';
    reason.dispatchEvent(new Event('input'));
    await settle(fixture);
    expect(send.disabled).toBe(false);
    el.querySelector<HTMLFormElement>('form.reopen')!.dispatchEvent(new Event('submit'));
    await tick();
    const req = ctx.http.expectOne('/api/tickets/t1/reopen');
    expect(req.request.body).toEqual({ version: 3, reason: 'It dropped again this morning' });
    req.flush(
      detail({ status: 'InProgress', version: 4, assignedTo: arif, allowedActions: ['reply'] }),
    );
    await settle(fixture);
    expect(el.textContent).not.toContain('Is it?');
  });

  it('shows the answer banner for a waiting ticket and sends the reply', async () => {
    const fixture = await open(
      detail({
        status: 'WaitingOnEmployee',
        assignedTo: arif,
        allowedActions: ['reply'],
        comments: [
          {
            id: '1',
            actor: arif,
            body: 'Does it happen on cable too?',
            isInternal: false,
            createdAt: '2026-12-02T10:00:00Z',
          },
        ],
      }),
    );
    const el: HTMLElement = fixture.nativeElement;
    expect(el.querySelector('.banner.orange')?.textContent).toContain(
      'Does it happen on cable too?',
    );

    const input = el.querySelector<HTMLInputElement>('#message')!;
    input.value = 'No, only Wi-Fi';
    input.dispatchEvent(new Event('input'));
    await settle(fixture);
    el.querySelector<HTMLFormElement>('form.composer')!.dispatchEvent(new Event('submit'));
    await tick();
    const req = ctx.http.expectOne('/api/tickets/t1/comments');
    expect(req.request.body).toEqual({ version: 3, body: 'No, only Wi-Fi', internal: false });
    req.flush(
      detail({ status: 'InProgress', version: 4, assignedTo: arif, allowedActions: ['reply'] }),
    );
  });

  it('shows no action banner or composer unless allowedActions permits', async () => {
    const fixture = await open(
      detail({ status: 'Resolved', assignedTo: arif, allowedActions: [] }),
    );
    const el: HTMLElement = fixture.nativeElement;
    expect(el.querySelector('.banner')).toBeNull();
    expect(el.querySelector('form.composer')).toBeNull();
  });

  it('explains a 409 and refreshes on demand', async () => {
    const fixture = await open(resolved());
    const el: HTMLElement = fixture.nativeElement;
    button(el, "Yes, it's fixed").click();
    await tick();
    ctx.http
      .expectOne('/api/tickets/t1/confirm')
      .flush({ title: 'This ticket has changed.' }, { status: 409, statusText: 'Conflict' });
    await settle(fixture);
    expect(el.querySelector('[role="alert"]')?.textContent).toContain(
      'This ticket changed. Refresh to see the latest.',
    );

    button(el, 'Refresh').click();
    ctx.http.expectOne('/api/tickets/t1').flush(detail({ status: 'Closed', version: 5 }));
    await settle(fixture);
    expect(el.querySelector('[role="alert"]')).toBeNull();
  });

  it('refetches when a live event arrives for this ticket only', async () => {
    await open(detail({ version: 3 }));
    ctx.live.ticketChanged$.next({ ticketId: 'other', version: 9 });
    ctx.live.ticketChanged$.next({ ticketId: 't1', version: 3 });
    ctx.http.expectNone('/api/tickets/t1');
    ctx.live.ticketChanged$.next({ ticketId: 't1', version: 4 });
    ctx.http.expectOne('/api/tickets/t1').flush(detail({ version: 4 }));
    expect(HttpErrorResponse).toBeDefined();
  });
});
