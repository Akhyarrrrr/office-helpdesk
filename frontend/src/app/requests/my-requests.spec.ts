import { TestBed } from '@angular/core/testing';
import { beforeEach, describe, expect, it } from 'vitest';
import { arif, detail, sessionUser, settle, setupPage, summary } from '../testing';
import { MyRequests } from './my-requests';

describe('MyRequests', () => {
  let ctx: ReturnType<typeof setupPage>;
  beforeEach(() => {
    ctx = setupPage(sessionUser('Employee', 'maya', 'Maya Chen'));
  });

  const page = (items: ReturnType<typeof summary>[]) => ({
    items,
    page: 1,
    pageSize: 50,
    totalCount: items.length,
  });

  it('puts the waiting request first with its question and an Answer button', async () => {
    const fixture = TestBed.createComponent(MyRequests);
    fixture.detectChanges();
    ctx.http
      .expectOne((r) => r.url === '/api/tickets')
      .flush(
        page([
          summary({
            id: 'a',
            title: 'Newer working ticket',
            status: 'InProgress',
            assignedTo: arif,
            updatedAt: '2026-12-02T12:00:00Z',
          }),
          summary({
            id: 'w',
            title: 'Laptop fan is loud',
            status: 'WaitingOnEmployee',
            assignedTo: arif,
            updatedAt: '2026-12-02T08:00:00Z',
          }),
          summary({ id: 'c', title: 'Old closed ticket', status: 'Closed', assignedTo: arif }),
        ]),
      );
    await settle(fixture);
    ctx.http.expectOne('/api/tickets/w').flush(
      detail({
        id: 'w',
        status: 'WaitingOnEmployee',
        comments: [
          {
            id: '1',
            actor: arif,
            body: 'Is the fan always loud?',
            isInternal: false,
            createdAt: '2026-12-02T08:00:00Z',
          },
        ],
      }),
    );
    await settle(fixture);

    const el: HTMLElement = fixture.nativeElement;
    const cards = el.querySelectorAll('article');
    expect(cards.length).toBe(2);
    expect(cards[0].classList).toContain('needs');
    expect(cards[0].textContent).toContain('Waiting on you');
    expect(cards[0].textContent).toContain('Is the fan always loud?');
    expect(cards[0].querySelector('a.btn')?.textContent).toContain('Answer Arif');
    expect(el.textContent).toContain('1 waiting for your answer');
    expect(el.textContent).not.toContain('Old closed ticket');
    expect(el.textContent).toContain('1 confirmed');
  });

  it('shows an empty state with a call to action', async () => {
    const fixture = TestBed.createComponent(MyRequests);
    fixture.detectChanges();
    ctx.http.expectOne((r) => r.url === '/api/tickets').flush(page([]));
    await settle(fixture);
    expect(fixture.nativeElement.textContent).toContain('Nothing reported yet');
  });

  it('refetches when the identity changes', async () => {
    const fixture = TestBed.createComponent(MyRequests);
    fixture.detectChanges();
    ctx.http.expectOne((r) => r.url === '/api/tickets').flush(page([]));
    await settle(fixture);
    ctx.auth.epoch.update((n) => n + 1);
    fixture.detectChanges();
    ctx.http.expectOne((r) => r.url === '/api/tickets').flush(page([]));
  });

  it('does not refetch after a switch to the other role (the route is about to change)', async () => {
    const fixture = TestBed.createComponent(MyRequests);
    fixture.detectChanges();
    ctx.http.expectOne((r) => r.url === '/api/tickets').flush(page([]));
    await settle(fixture);
    ctx.auth.user.set(sessionUser('Technician', 'arif', 'Arif Rahman'));
    ctx.auth.epoch.update((n) => n + 1);
    fixture.detectChanges();
    ctx.http.expectNone((r) => r.url === '/api/tickets');
  });
});
