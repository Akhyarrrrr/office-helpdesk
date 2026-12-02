import { HttpErrorResponse, HttpHeaders, provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { afterEach, beforeEach, describe, expect, it } from 'vitest';
import { TourService } from '../tour/tour.service';
import { apiErrorMessage } from './api-error';
import { DemoApi } from './demo-api';
import { InsightsApi } from './insights-api';
import { NotificationApi } from './notification-api';
import { QuickFixApi } from './quick-fix-api';
import { TicketApi } from './ticket-api';

const tick = () => new Promise((resolve) => setTimeout(resolve));

describe('API services', () => {
  let http: HttpTestingController;
  beforeEach(() => {
    sessionStorage.clear();
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    http = TestBed.inject(HttpTestingController);
  });
  afterEach(() => http.verify());

  /** Answers the CSRF prefetch, then returns the mutation request. */
  async function mutation(url: string) {
    http.expectOne('/api/auth/csrf').flush(null);
    await tick();
    return http.expectOne(url);
  }

  it('TicketApi lists with only the filters that are set', () => {
    TestBed.inject(TicketApi)
      .list(2, 20, { search: 'vpn', status: '', assignment: 'Mine' })
      .subscribe();
    const req = http.expectOne((r) => r.url === '/api/tickets');
    expect(req.request.params.get('page')).toBe('2');
    expect(req.request.params.get('search')).toBe('vpn');
    expect(req.request.params.get('assignment')).toBe('Mine');
    expect(req.request.params.has('status')).toBe(false);
    req.flush({ items: [], page: 2, pageSize: 20, totalCount: 0 });
  });

  it('TicketApi mutations refetch csrf and tick the tour', async () => {
    const api = TestBed.inject(TicketApi);
    const tour = TestBed.inject(TourService);

    const created = api.create({
      title: 't',
      description: 'd',
      category: 'Network',
      impact: 'MyTeam',
    });
    (await mutation('/api/tickets')).flush({ id: 'x' });
    await created;
    expect(tour.doneKeys()).toEqual(['report']);

    const resolved = api.resolve('x', 4, 'done');
    const req = await mutation('/api/tickets/x/resolve');
    expect(req.request.body).toEqual({ version: 4, note: 'done' });
    req.flush({ id: 'x' });
    await resolved;

    const confirmed = api.confirm('x', 5);
    (await mutation('/api/tickets/x/confirm')).flush({ id: 'x' });
    await confirmed;
    expect(tour.doneKeys()).toEqual(['report', 'resolve', 'confirm']);
  });

  it('TicketApi sends triage and comment bodies per the contract', async () => {
    const api = TestBed.inject(TicketApi);
    const triage = api.triage('x', 2, { priority: 'High' });
    const t = await mutation('/api/tickets/x/triage');
    expect(t.request.body).toEqual({ version: 2, priority: 'High' });
    t.flush({});
    await triage;

    const comment = api.comment('x', 3, 'hi', true);
    const c = await mutation('/api/tickets/x/comments');
    expect(c.request.body).toEqual({ version: 3, body: 'hi', internal: true });
    c.flush({});
    await comment;
  });

  it('NotificationApi keeps the unread count and marks items read', async () => {
    const api = TestBed.inject(NotificationApi);
    const item = (id: string) => ({
      id,
      kind: 'Replied',
      ticketId: 't',
      ticketReference: 'HD-1',
      ticketTitle: 'x',
      actorName: 'Arif',
      createdAt: '',
      read: false,
    });
    const refreshed = api.refresh();
    http.expectOne('/api/notifications').flush({ unreadCount: 2, items: [item('a'), item('b')] });
    await refreshed;
    expect(api.unreadCount()).toBe(2);

    const read = api.markRead(['a']);
    const req = await mutation('/api/notifications/read');
    expect(req.request.body).toEqual({ ids: ['a'] });
    req.flush({ unreadCount: 1 });
    await read;
    expect(api.unreadCount()).toBe(1);
    expect(api.items().map((i) => i.read)).toEqual([true, false]);
  });

  it('QuickFixApi filters by category and records a deflection', async () => {
    const api = TestBed.inject(QuickFixApi);
    api.list('Printer').subscribe();
    http
      .expectOne((r) => r.url === '/api/quick-fixes' && r.params.get('category') === 'Printer')
      .flush([]);
    const worked = api.worked('printer-offline');
    (await mutation('/api/quick-fixes/printer-offline/worked')).flush(null, {
      status: 204,
      statusText: 'No Content',
    });
    await worked;
  });

  it('InsightsApi and DemoApi hit their endpoints', () => {
    TestBed.inject(InsightsApi).summary().subscribe();
    http.expectOne('/api/insights').flush({});
    TestBed.inject(DemoApi).people().subscribe();
    http.expectOne('/api/demo/people').flush([]);
  });

  it('maps 409 and 429 to friendly messages', () => {
    expect(apiErrorMessage(new HttpErrorResponse({ status: 409 }))).toBe(
      'This ticket changed. Refresh to see the latest.',
    );
    const limited = new HttpErrorResponse({
      status: 429,
      headers: new HttpHeaders({ 'Retry-After': '1800' }),
    });
    expect(apiErrorMessage(limited)).toContain('in about 30 minutes');
  });
});
