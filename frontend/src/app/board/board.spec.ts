import { CdkDragDrop } from '@angular/cdk/drag-drop';
import { TestBed } from '@angular/core/testing';
import { beforeEach, describe, expect, it } from 'vitest';
import { TicketSummary } from '../api/api.models';
import { arif, detail, sessionUser, settle, setupPage, summary, tick } from '../testing';
import { Board, Column, dropAction } from './board';

describe('dropAction', () => {
  it('only allows claim, ask and resolve moves', () => {
    expect(dropAction('new', 'inProgress')).toBe('claim');
    expect(dropAction('inProgress', 'waiting')).toBe('requestInfo');
    expect(dropAction('inProgress', 'resolved')).toBe('resolve');
    expect(dropAction('waiting', 'resolved')).toBe('resolve');
    expect(dropAction('new', 'resolved')).toBeNull();
    expect(dropAction('new', 'waiting')).toBeNull();
    expect(dropAction('waiting', 'inProgress')).toBeNull();
    expect(dropAction('resolved', 'new')).toBeNull();
  });
});

describe('Board', () => {
  let ctx: ReturnType<typeof setupPage>;
  const fresh = summary({ id: 'n1', reference: 'HD-0004', title: 'Meeting room Wi-Fi drops' });
  const mine = summary({
    id: 'p1',
    reference: 'HD-0003',
    title: 'Access to Q4 folder',
    status: 'InProgress',
    assignedTo: arif,
  });

  beforeEach(() => {
    ctx = setupPage(sessionUser('Technician', 'arif', 'Arif Rahman'));
  });

  async function open() {
    const fixture = TestBed.createComponent(Board);
    fixture.detectChanges();
    ctx.http.expectOne('/api/tickets/board').flush({
      new: [fresh],
      inProgress: [mine],
      waiting: [],
      resolved: [],
    });
    await settle(fixture);
    return fixture;
  }

  const dropEvent = (from: Column, to: Column, card: TicketSummary) =>
    ({
      previousContainer: { data: from },
      container: { data: to },
      item: { data: card },
    }) as unknown as CdkDragDrop<Column, Column, TicketSummary>;

  it('renders four columns with counts and a summary line', async () => {
    const fixture = await open();
    const el: HTMLElement = fixture.nativeElement;
    expect(el.querySelectorAll('section.col').length).toBe(4);
    expect(el.textContent).toContain('2 open. 0 over time, 0 at risk.');
    expect(el.textContent).toContain('Meeting room Wi-Fi drops');
  });

  it('dropping a New card on In progress claims it with the current version', async () => {
    const fixture = await open();
    const done = (fixture.componentInstance as any).drop(dropEvent('new', 'inProgress', fresh));
    await tick();
    ctx.http
      .expectOne('/api/tickets/n1')
      .flush(detail({ id: 'n1', version: 7, allowedActions: ['claim'] }));
    await tick();
    const claim = ctx.http.expectOne('/api/tickets/n1/claim');
    expect(claim.request.body).toEqual({ version: 7 });
    claim.flush(detail({ id: 'n1', version: 8, status: 'InProgress', assignedTo: arif }));
    await tick();
    ctx.http
      .expectOne('/api/tickets/board')
      .flush({ new: [], inProgress: [mine], waiting: [], resolved: [] });
    await done;
  });

  it('rejects an invalid drop without calling the API', async () => {
    const fixture = await open();
    await (fixture.componentInstance as any).drop(dropEvent('new', 'resolved', fresh));
    fixture.detectChanges();
    ctx.http.expectNone(() => true);
    expect(fixture.nativeElement.querySelector('.notice')?.textContent).toContain(
      "That move isn't allowed",
    );
  });

  it('does not claim when the fetched ticket no longer allows it', async () => {
    const fixture = await open();
    const done = (fixture.componentInstance as any).drop(dropEvent('new', 'inProgress', fresh));
    await tick();
    ctx.http.expectOne('/api/tickets/n1').flush(detail({ id: 'n1', allowedActions: [] }));
    await done;
    fixture.detectChanges();
    ctx.http.expectNone('/api/tickets/n1/claim');
    expect(fixture.nativeElement.querySelector('[role="alert"]')).not.toBeNull();
  });

  it('hides the Claim button on cards that are not New and unassigned', async () => {
    const fixture = await open();
    const cards = fixture.nativeElement.querySelectorAll('article.tk');
    expect(cards[0].textContent).toContain('Claim');
    expect(cards[1].querySelector('.btn.secondary')).toBeNull();
  });

  it('switches to the list view and uses the ticket list endpoint', async () => {
    const fixture = await open();
    const el: HTMLElement = fixture.nativeElement;
    Array.from(el.querySelectorAll<HTMLButtonElement>('.seg button'))
      .find((b) => b.textContent?.includes('List'))!
      .click();
    const req = ctx.http.expectOne((r) => r.url === '/api/tickets');
    expect(req.request.params.get('pageSize')).toBe('20');
    expect(req.request.params.get('assignment')).toBe('All');
    req.flush({ items: [fresh], page: 1, pageSize: 20, totalCount: 1 });
    await settle(fixture);
    expect(el.querySelector('ul.rows')?.textContent).toContain('Meeting room Wi-Fi drops');
  });
});
