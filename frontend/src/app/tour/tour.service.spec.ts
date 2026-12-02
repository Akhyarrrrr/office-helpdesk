import { TestBed } from '@angular/core/testing';
import { beforeEach, describe, expect, it } from 'vitest';
import { TourService } from './tour.service';

describe('TourService', () => {
  beforeEach(() => {
    sessionStorage.clear();
    TestBed.configureTestingModule({});
  });

  it('ticks steps once, points at the next one, and persists', () => {
    const tour = TestBed.inject(TourService);
    expect(tour.nextKey()).toBe('report');
    tour.mark('report');
    tour.mark('report');
    expect(tour.doneCount()).toBe(1);
    expect(tour.nextKey()).toBe('switch');
    expect(JSON.parse(sessionStorage.getItem('office-helpdesk.tour')!).done).toEqual(['report']);
  });

  it('restores progress from sessionStorage and resets on demand', () => {
    sessionStorage.setItem(
      'office-helpdesk.tour',
      JSON.stringify({ done: ['report', 'switch'], dismissed: true }),
    );
    const tour = TestBed.inject(TourService);
    expect(tour.doneCount()).toBe(2);
    expect(tour.dismissed()).toBe(true);
    tour.reset();
    expect(tour.doneCount()).toBe(0);
    expect(tour.dismissed()).toBe(false);
  });
});
