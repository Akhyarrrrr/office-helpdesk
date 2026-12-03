import { TestBed } from '@angular/core/testing';
import { Router } from '@angular/router';
import { beforeEach, describe, expect, it, vi } from 'vitest';
import { QuickFix } from '../api/api.models';
import { detail, sessionUser, settle, setupPage, tick } from '../testing';
import { TourService } from '../tour/tour.service';
import { ReportProblem } from './report-problem';

const wifi: QuickFix[] = [
  {
    key: 'wifi-keeps-dropping',
    category: 'Network',
    title: 'Wi-Fi keeps dropping',
    steps: ['Forget the network', 'Join again'],
  },
];

describe('ReportProblem', () => {
  let ctx: ReturnType<typeof setupPage>;
  beforeEach(() => {
    sessionStorage.clear();
    ctx = setupPage(sessionUser('Employee', 'maya', 'Maya Chen'));
  });

  async function chooseNetwork(fixture: ReturnType<typeof TestBed.createComponent<ReportProblem>>) {
    const el: HTMLElement = fixture.nativeElement;
    const network = Array.from(el.querySelectorAll<HTMLButtonElement>('.cat')).find((b) =>
      b.textContent?.includes('Network'),
    )!;
    network.click();
    const req = ctx.http.expectOne((r) => r.url === '/api/quick-fixes');
    expect(req.request.params.get('category')).toBe('Network');
    req.flush(wifi);
    await settle(fixture);
  }
  const button = (el: HTMLElement, text: string) =>
    Array.from(el.querySelectorAll<HTMLButtonElement>('button')).find((b) =>
      b.textContent?.includes(text),
    )!;

  it('"Yes, that fixed it" records the deflection and shows the success screen', async () => {
    const fixture = TestBed.createComponent(ReportProblem);
    fixture.detectChanges();
    await chooseNetwork(fixture);
    const el: HTMLElement = fixture.nativeElement;
    expect(el.textContent).toContain('Forget the network');

    button(el, 'Yes, that fixed it').click();
    await tick();
    const req = ctx.http.expectOne('/api/quick-fixes/wifi-keeps-dropping/worked');
    expect(req.request.method).toBe('POST');
    req.flush(null);
    await settle(fixture);
    expect(el.textContent).toContain('Glad that worked');
  });

  it('submits title, description, category and impact', async () => {
    const fixture = TestBed.createComponent(ReportProblem);
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
    fixture.detectChanges();
    await chooseNetwork(fixture);
    const el: HTMLElement = fixture.nativeElement;
    button(el, 'No, continue').click();
    await settle(fixture);

    const title = el.querySelector<HTMLInputElement>('#title')!;
    title.value = 'Wi-Fi drops in Room B';
    title.dispatchEvent(new Event('input'));
    const description = el.querySelector<HTMLTextAreaElement>('#description')!;
    description.value = 'It drops every ten minutes.';
    description.dispatchEvent(new Event('input'));
    button(el, 'Whole office').click();
    await settle(fixture);

    el.querySelector<HTMLFormElement>('form')!.dispatchEvent(new Event('submit'));
    await tick();
    const req = ctx.http.expectOne('/api/tickets');
    expect(req.request.body).toEqual({
      title: 'Wi-Fi drops in Room B',
      description: 'It drops every ten minutes.',
      category: 'Network',
      impact: 'WholeOffice',
    });
    req.flush(detail({ id: 'new-id' }));
    await settle(fixture);
    expect(navigate).toHaveBeenCalledWith(['/requests', 'new-id']);
    expect(TestBed.inject(TourService).doneKeys()).toContain('report');
  });

  it('keeps Send disabled until title and description are filled', async () => {
    const fixture = TestBed.createComponent(ReportProblem);
    fixture.detectChanges();
    await chooseNetwork(fixture);
    const el: HTMLElement = fixture.nativeElement;
    button(el, 'No, continue').click();
    await settle(fixture);
    expect(button(el, 'Send to IT').disabled).toBe(true);
  });
});
