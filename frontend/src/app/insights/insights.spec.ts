import { TestBed } from '@angular/core/testing';
import { beforeEach, describe, expect, it } from 'vitest';
import { sessionUser, settle, setupPage } from '../testing';
import { Insights } from './insights';

describe('Insights', () => {
  let ctx: ReturnType<typeof setupPage>;
  beforeEach(() => {
    ctx = setupPage(sessionUser('Technician', 'arif', 'Arif Rahman'));
  });

  it('shows the numbers, a bar per category, and the deflection tile', async () => {
    const fixture = TestBed.createComponent(Insights);
    fixture.detectChanges();
    ctx.http.expectOne('/api/insights').flush({
      openByStatus: { new: 2, inProgress: 4, waiting: 1 },
      atRisk: 2,
      breached: 1,
      resolvedLast7Days: 5,
      averageResolutionHoursLast7Days: 11.6,
      topCategories: [
        { category: 'Network', count: 4 },
        { category: 'Software', count: 2 },
      ],
      deflectionsLast7Days: 6,
    });
    await settle(fixture);
    const el: HTMLElement = fixture.nativeElement;
    const values = Array.from(el.querySelectorAll('.stat .v')).map((n) => n.textContent?.trim());
    expect(values).toEqual(['7', '2', '1', '11.6h']);
    const bars = el.querySelectorAll<HTMLElement>('.bars .t span');
    expect(bars[0].style.width).toBe('100%');
    expect(bars[1].style.width).toBe('50%');
    expect(el.querySelector('.defl')?.textContent).toContain('6');
    expect(el.textContent).toContain('Network & Wi-Fi');
  });

  it('says None when nothing was fixed this week', async () => {
    const fixture = TestBed.createComponent(Insights);
    fixture.detectChanges();
    ctx.http.expectOne('/api/insights').flush({
      openByStatus: { new: 0, inProgress: 0, waiting: 0 },
      atRisk: 0,
      breached: 0,
      resolvedLast7Days: 0,
      averageResolutionHoursLast7Days: null,
      topCategories: [],
      deflectionsLast7Days: 0,
    });
    await settle(fixture);
    expect(fixture.nativeElement.textContent).toContain('None');
    expect(fixture.nativeElement.textContent).toContain('No tickets were opened');
  });
});
