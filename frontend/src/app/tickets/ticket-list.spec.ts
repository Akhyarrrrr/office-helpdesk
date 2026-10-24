import { TestBed } from '@angular/core/testing';
import { ActivatedRoute, Router, convertToParamMap, provideRouter } from '@angular/router';
import { signal } from '@angular/core';
import { of } from 'rxjs';
import { describe, expect, it, vi } from 'vitest';
import { AuthService } from '../auth/auth.service';
import { TicketApi } from './ticket-api';
import { TicketList } from './ticket-list';

describe('ticket filter reset', () => {
  it('clears unapplied input even when navigation stays on the same URL', async () => {
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        { provide: ActivatedRoute, useValue: { queryParamMap: of(convertToParamMap({})) } },
        { provide: AuthService, useValue: { user: signal({ id: 'employee', role: 'Employee' }) } },
        {
          provide: TicketApi,
          useValue: { list: () => of({ items: [], totalCount: 0, page: 1, pageSize: 20 }) },
        },
      ],
    });
    vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(false);
    const fixture = TestBed.createComponent(TicketList);
    await fixture.whenStable();
    fixture.componentInstance['filterForm'].controls.search.setValue('Unapplied search');
    fixture.componentInstance['resetFilters']();
    await fixture.whenStable();
    expect(fixture.componentInstance['filterForm'].controls.search.value).toBe('');
  });
});
