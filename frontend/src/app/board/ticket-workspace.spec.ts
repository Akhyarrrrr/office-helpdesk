import { TestBed } from '@angular/core/testing';
import { beforeEach, describe, expect, it } from 'vitest';
import { arif, detail, sessionUser, settle, setupPage, tick } from '../testing';
import { TicketWorkspace } from './ticket-workspace';

describe('TicketWorkspace', () => {
  let ctx: ReturnType<typeof setupPage>;
  const technicians = [
    { id: 'arif', displayName: 'Arif Rahman', jobTitle: 'IT Support' },
    { id: 'sofia', displayName: 'Sofia Lindqvist', jobTitle: 'IT Support' },
  ];

  beforeEach(() => {
    ctx = setupPage(sessionUser('Technician', 'arif', 'Arif Rahman'));
  });

  async function open(ticket = detail()) {
    const fixture = TestBed.createComponent(TicketWorkspace);
    fixture.detectChanges();
    ctx.http.expectOne('/api/tickets/t1').flush(ticket);
    ctx.http.expectOne('/api/technicians').flush(technicians);
    await settle(fixture);
    return fixture;
  }
  const mine = () =>
    detail({
      status: 'InProgress',
      assignedTo: arif,
      allowedActions: [
        'assign',
        'unassign',
        'triage',
        'requestInfo',
        'reply',
        'internalNote',
        'resolve',
      ],
    });
  const button = (el: HTMLElement, text: string) =>
    Array.from(el.querySelectorAll<HTMLButtonElement>('button')).find((b) =>
      b.textContent?.includes(text),
    )!;

  it('sends an internal note with internal: true and the pale-yellow composer', async () => {
    const fixture = await open(mine());
    const el: HTMLElement = fixture.nativeElement;
    expect(el.querySelector('.reply-box.internal')).toBeNull();
    button(el, 'Internal note').click();
    await settle(fixture);
    expect(el.querySelector('.reply-box.internal')).not.toBeNull();
    expect(el.textContent).toContain("Maya won't see this");

    const box = el.querySelector<HTMLTextAreaElement>('#composer')!;
    box.value = 'Spare cables are on shelf 2';
    box.dispatchEvent(new Event('input'));
    await settle(fixture);
    button(el, 'Add note').click();
    await tick();
    const req = ctx.http.expectOne('/api/tickets/t1/comments');
    expect(req.request.body).toEqual({
      version: 3,
      body: 'Spare cables are on shelf 2',
      internal: true,
    });
    req.flush(mine());
  });

  it('sends a public reply with internal: false', async () => {
    const fixture = await open(mine());
    const el: HTMLElement = fixture.nativeElement;
    const box = el.querySelector<HTMLTextAreaElement>('#composer')!;
    box.value = 'On my way';
    box.dispatchEvent(new Event('input'));
    await settle(fixture);
    button(el, 'Send reply').click();
    await tick();
    const req = ctx.http.expectOne('/api/tickets/t1/comments');
    expect(req.request.body).toEqual({ version: 3, body: 'On my way', internal: false });
    req.flush(mine());
  });

  it('picking a technician in the assignee select calls /assign', async () => {
    const fixture = await open(mine());
    const select = fixture.debugElement.nativeElement.querySelector(
      'mat-select[aria-label="Assignee"]',
    );
    expect(select).not.toBeNull();
    const debug = fixture.debugElement.query((d) => d.nativeElement === select);
    debug.triggerEventHandler('selectionChange', { value: 'sofia' });
    await tick();
    const req = ctx.http.expectOne('/api/tickets/t1/assign');
    expect(req.request.body).toEqual({ version: 3, assigneeId: 'sofia' });
    req.flush(
      detail({
        version: 4,
        status: 'InProgress',
        assignedTo: { id: 'sofia', displayName: 'Sofia Lindqvist' },
      }),
    );
  });

  it('choosing Unassigned calls /unassign, and priority calls /triage', async () => {
    const fixture = await open(mine());
    const trigger = (label: string, value: string) =>
      fixture.debugElement
        .query(
          (d) => d.nativeElement.getAttribute?.('aria-label') === label && d.name === 'mat-select',
        )
        .triggerEventHandler('selectionChange', { value });
    trigger('Assignee', '');
    await tick();
    const unassign = ctx.http.expectOne('/api/tickets/t1/unassign');
    expect(unassign.request.body).toEqual({ version: 3 });
    unassign.flush(mine());
    await settle(fixture);
    trigger('Priority', 'High');
    await tick();
    const triage = ctx.http.expectOne('/api/tickets/t1/triage');
    expect(triage.request.body).toEqual({ version: 3, priority: 'High' });
    triage.flush(mine());
  });

  it('gates every control on allowedActions', async () => {
    const fixture = await open(detail({ status: 'Closed', allowedActions: [] }));
    const el: HTMLElement = fixture.nativeElement;
    expect(el.querySelector('.reply-box')).toBeNull();
    expect(el.textContent).toContain('This ticket is closed');
    expect(button(el, 'Claim this ticket')).toBeUndefined();
    const selects = el.querySelectorAll('mat-select');
    selects.forEach((s) => expect(s.classList).toContain('mat-mdc-select-disabled'));
  });

  it('offers Claim for a New ticket and falls back to the note tab when reply is not allowed', async () => {
    const fixture = await open(
      detail({ allowedActions: ['claim', 'internalNote', 'assign', 'triage'] }),
    );
    const el: HTMLElement = fixture.nativeElement;
    expect(button(el, 'Claim this ticket')).toBeDefined();
    expect(el.querySelector('.reply-box.internal')).not.toBeNull();
    expect(button(el, 'Reply to')).toBeUndefined();
  });

  it('shows the refresh message on a 409', async () => {
    const fixture = await open(mine());
    const el: HTMLElement = fixture.nativeElement;
    const box = el.querySelector<HTMLTextAreaElement>('#composer')!;
    box.value = 'Hello';
    box.dispatchEvent(new Event('input'));
    await settle(fixture);
    button(el, 'Send reply').click();
    await tick();
    ctx.http
      .expectOne('/api/tickets/t1/comments')
      .flush({ title: 'This ticket has changed.' }, { status: 409, statusText: 'Conflict' });
    await settle(fixture);
    expect(el.querySelector('[role="alert"]')?.textContent).toContain(
      'This ticket changed. Refresh to see the latest.',
    );
    button(el, 'Refresh').click();
    ctx.http.expectOne('/api/tickets/t1').flush(mine());
  });
});
