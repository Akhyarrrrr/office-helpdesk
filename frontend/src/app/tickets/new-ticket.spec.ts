import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { describe, expect, it, vi } from 'vitest';
import { NewTicket } from './new-ticket';
import { TicketApi } from './ticket-api';
import { TicketDetail } from './ticket.models';

describe('ticket submission navigation', () => {
  it('does not replace the current page when a response arrives after leaving the form', async () => {
    let complete!: (ticket: TicketDetail) => void;
    const pending = new Promise<TicketDetail>((resolve) => {
      complete = resolve;
    });
    TestBed.configureTestingModule({
      providers: [provideRouter([]), { provide: TicketApi, useValue: { create: () => pending } }],
    });
    const fixture = TestBed.createComponent(NewTicket);
    const router = TestBed.inject(Router);
    const navigate = vi.spyOn(router, 'navigate').mockResolvedValue(true);
    fixture.componentInstance['form'].setValue({
      title: 'Printer queue stuck',
      description: 'Synthetic printer issue.',
      category: 'Printer',
      priority: 'Normal',
    });
    const submission = fixture.componentInstance['submit']();
    fixture.destroy();
    complete({ id: 'synthetic-ticket' } as TicketDetail);
    await submission;
    expect(navigate).not.toHaveBeenCalled();
  });
});
