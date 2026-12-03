import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { categoryLabels, InsightsSummary } from '../api/api.models';
import { InsightsApi } from '../api/insights-api';
import { Failure, InlineError, toFailure } from '../ui/inline-error';
import { autoRefresh } from '../ui/refetch';

@Component({
  selector: 'app-insights',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [InlineError],
  styleUrl: './insights.scss',
  template: `
    <div class="page">
      <div class="page-h">
        <div>
          <h1>Insights</h1>
          <p>Open work now, and the last 7 days.</p>
        </div>
      </div>
      <app-inline-error [failure]="failure()" (refresh)="load()" />

      @if (data(); as d) {
        <div class="stats">
          <div class="stat">
            <p class="v">{{ open() }}</p>
            <p class="k">Open tickets</p>
            <p class="d">
              {{ d.openByStatus.new }} new, {{ d.openByStatus.inProgress }} in progress,
              {{ d.openByStatus.waiting }} waiting
            </p>
          </div>
          <div class="stat warn">
            <p class="v">{{ d.atRisk }}</p>
            <p class="k">At risk</p>
            <p class="d">Under 25% of their time left</p>
          </div>
          <div class="stat red">
            <p class="v">{{ d.breached }}</p>
            <p class="k">Over time</p>
            <p class="d">Past their target</p>
          </div>
          <div class="stat">
            <p class="v">
              @if (d.averageResolutionHoursLast7Days !== null) {
                {{ d.averageResolutionHoursLast7Days }}<small>h</small>
              } @else {
                <span class="none">None</span>
              }
            </p>
            <p class="k">Average fix time</p>
            <p class="d">{{ d.resolvedLast7Days }} fixed in the last 7 days</p>
          </div>
        </div>

        <div class="ins">
          <div class="card gray-card">
            <h3>Top categories</h3>
            <p class="sub">Tickets opened, last 30 days</p>
            @if (d.topCategories.length) {
              <ul class="bars">
                @for (c of d.topCategories; track c.category) {
                  <li>
                    <span>{{ labels[c.category] }}</span>
                    <span class="t" aria-hidden="true"
                      ><span [style.width.%]="(c.count / maxCount()) * 100"></span
                    ></span>
                    <span class="n">{{ c.count }}</span>
                  </li>
                }
              </ul>
            } @else {
              <p class="sub">No tickets were opened in this period.</p>
            }
          </div>
          <div class="card defl">
            <div>
              <h3>Solved without a ticket</h3>
              <p class="sub">People clicked "Yes, that fixed it" on a quick fix, last 7 days.</p>
            </div>
            <p class="big">{{ d.deflectionsLast7Days }}</p>
          </div>
        </div>
      } @else if (!failure()) {
        <div class="skeleton block" aria-hidden="true"></div>
      }
    </div>
  `,
})
export class Insights {
  private readonly api = inject(InsightsApi);
  protected readonly labels = categoryLabels;
  protected readonly data = signal<InsightsSummary | null>(null);
  protected readonly failure = signal<Failure | null>(null);
  protected readonly open = computed(() => {
    const o = this.data()?.openByStatus;
    return o ? o.new + o.inProgress + o.waiting : 0;
  });
  protected readonly maxCount = computed(() =>
    Math.max(1, ...(this.data()?.topCategories.map((c) => c.count) ?? [])),
  );

  constructor() {
    autoRefresh(() => void this.load(), undefined, undefined, 'Technician');
  }

  protected async load(): Promise<void> {
    try {
      this.data.set(await firstValueFrom(this.api.summary()));
      this.failure.set(null);
    } catch (error) {
      this.failure.set(toFailure(error, "We couldn't load the insights. Try again."));
    }
  }
}
