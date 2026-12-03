import {
  ChangeDetectionStrategy,
  Component,
  computed,
  ElementRef,
  inject,
  signal,
  viewChild,
} from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import {
  categoryLabels,
  impactLabels,
  QuickFix,
  TicketCategory,
  TicketImpact,
} from '../api/api.models';
import { QuickFixApi } from '../api/quick-fix-api';
import { TicketApi } from '../api/ticket-api';
import { Icon, IconName } from '../ui/icon';
import { Failure, InlineError, toFailure } from '../ui/inline-error';

const categories: { key: TicketCategory; icon: IconName; hint: string }[] = [
  { key: 'Hardware', icon: 'laptop', hint: 'Laptop, monitor, dock' },
  { key: 'Software', icon: 'app', hint: 'Crashes, installs' },
  { key: 'AccountAccess', icon: 'key', hint: 'Passwords, folders' },
  { key: 'Network', icon: 'wifi', hint: 'No internet, VPN' },
  { key: 'Printer', icon: 'print', hint: 'Jams, scans, blanks' },
  { key: 'Other', icon: 'more', hint: 'Anything else' },
];

const impacts: TicketImpact[] = ['JustMe', 'MyTeam', 'WholeOffice'];

type Step = 1 | 2 | 3;

@Component({
  selector: 'app-report-problem',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [FormsModule, RouterLink, Icon, InlineError],
  styleUrl: './report-problem.scss',
  template: `
    <div class="page">
      <div class="page-h">
        <div>
          <h1>Report a problem</h1>
          <p>IT sees it the moment you send it.</p>
        </div>
        @if (!solved()) {
          <ol class="steps" [attr.aria-label]="'Step ' + step() + ' of 3'">
            @for (s of stepLabels; track s; let i = $index) {
              @if (i) {
                <li class="sep" aria-hidden="true"></li>
              }
              <li [class.ok]="step() > i + 1" [class.on]="step() === i + 1">
                <span class="n">
                  @if (step() > i + 1) {
                    <app-icon name="check" />
                  } @else {
                    {{ i + 1 }}
                  }
                </span>
                {{ s }}
              </li>
            }
          </ol>
        }
      </div>

      <app-inline-error [failure]="failure()" />

      @if (solved()) {
        <div class="card done" role="status">
          <span class="ico"><app-icon name="check" /></span>
          <h2>Glad that worked.</h2>
          <p>We counted it as solved, so IT does not need to look at it.</p>
          <div class="row">
            <a class="btn primary" routerLink="/requests">Back to my requests</a>
            <button type="button" class="btn quiet" (click)="reset()">Report something else</button>
          </div>
        </div>
      } @else if (step() < 3) {
        <div class="report">
          <div class="card">
            <h2>What's not working?</h2>
            <div class="cats">
              @for (c of categories; track c.key) {
                <button
                  type="button"
                  class="cat"
                  [attr.aria-pressed]="category() === c.key"
                  (click)="pick(c.key)"
                >
                  <app-icon [name]="c.icon" />
                  <span
                    ><b>{{ label(c.key) }}</b
                    ><small>{{ c.hint }}</small></span
                  >
                </button>
              }
            </div>
          </div>
          <div #fixesCard class="card" aria-live="polite">
            @if (step() === 1) {
              <h2>Try these first</h2>
              <p class="lead">Pick a category and we'll show quick fixes that often solve it.</p>
            } @else if (loadingFixes()) {
              <div class="skeleton block" aria-hidden="true"></div>
            } @else if (selected(); as fix) {
              <h2>Try these first</h2>
              @if (fixes().length > 1) {
                <div class="seg problems" role="group" aria-label="Which sounds like yours">
                  @for (f of fixes(); track f.key) {
                    <button
                      type="button"
                      [attr.aria-pressed]="f.key === fix.key"
                      (click)="selectedKey.set(f.key)"
                    >
                      {{ f.title }}
                    </button>
                  }
                </div>
              } @else {
                <p class="lead">{{ fix.title }}</p>
              }
              <ol class="fixes">
                @for (s of fix.steps; track $index) {
                  <li>
                    <span class="n">{{ $index + 1 }}</span>
                    <span>{{ s }}</span>
                  </li>
                }
              </ol>
              <div class="didit">
                <h3>Did this fix it?</h3>
                <p>If not, we'll take you to the details.</p>
                <div class="row">
                  <button
                    type="button"
                    class="btn primary"
                    [disabled]="busy()"
                    (click)="worked(fix)"
                  >
                    Yes, that fixed it
                  </button>
                  <button type="button" class="btn quiet" (click)="step.set(3)">
                    No, continue
                  </button>
                </div>
              </div>
            }
          </div>
        </div>
      } @else {
        <form class="card details" (ngSubmit)="submit()">
          <p class="back">
            <button type="button" class="link-btn" (click)="step.set(2)">
              Back to quick fixes
            </button>
          </p>
          <h2>Tell IT what happened</h2>
          <p class="lead">
            Category: {{ label(category()!) }}.
            <button type="button" class="link-btn" (click)="step.set(1)">Change</button>
          </p>

          <label for="title">Title</label>
          <input
            id="title"
            name="title"
            maxlength="120"
            autocomplete="off"
            placeholder="A short summary, like “Wi-Fi drops in Room B”"
            [(ngModel)]="title"
          />

          <label for="description">What's happening?</label>
          <textarea
            id="description"
            name="description"
            maxlength="4000"
            rows="6"
            placeholder="What did you try? When did it start? Who else is affected?"
            [(ngModel)]="description"
          ></textarea>

          <fieldset>
            <legend>Who is affected?</legend>
            <div class="seg" role="group" aria-label="Who is affected">
              @for (i of impacts; track i) {
                <button type="button" [attr.aria-pressed]="impact() === i" (click)="impact.set(i)">
                  {{ impactLabels[i] }}
                </button>
              }
            </div>
            <p class="helper">Sets how fast IT responds.</p>
          </fieldset>

          <div class="row">
            <button type="submit" class="btn lg primary" [disabled]="busy() || !valid()">
              {{ busy() ? 'Sending…' : 'Send to IT' }}
            </button>
          </div>
        </form>
      }
    </div>
  `,
})
export class ReportProblem {
  private readonly tickets = inject(TicketApi);
  private readonly quickFixes = inject(QuickFixApi);
  private readonly router = inject(Router);

  protected readonly categories = categories;
  protected readonly impacts = impacts;
  protected readonly impactLabels = impactLabels;
  protected readonly stepLabels = ["What's wrong", 'Quick fixes', 'Details'];

  protected readonly step = signal<Step>(1);
  private readonly fixesCard = viewChild<ElementRef<HTMLElement>>('fixesCard');
  protected readonly category = signal<TicketCategory | null>(null);
  protected readonly fixes = signal<QuickFix[]>([]);
  protected readonly selectedKey = signal('');
  protected readonly loadingFixes = signal(false);
  protected readonly solved = signal(false);
  protected readonly busy = signal(false);
  protected readonly failure = signal<Failure | null>(null);

  protected readonly title = signal('');
  protected readonly description = signal('');
  protected readonly impact = signal<TicketImpact>('JustMe');

  protected readonly selected = computed(
    () => this.fixes().find((f) => f.key === this.selectedKey()) ?? this.fixes()[0],
  );
  protected readonly valid = computed(
    () => !!this.title().trim() && !!this.description().trim() && !!this.category(),
  );

  protected label(key: TicketCategory): string {
    return categoryLabels[key];
  }

  /** In the one-column layout the quick fixes sit below the fold, so bring them up. */
  private revealFixes(): void {
    const card = this.fixesCard()?.nativeElement;
    if (!card?.scrollIntoView || !window.matchMedia?.('(max-width: 1000px)').matches) return;
    const still = window.matchMedia('(prefers-reduced-motion: reduce)').matches;
    card.scrollIntoView({ behavior: still ? 'auto' : 'smooth', block: 'start' });
  }

  protected async pick(category: TicketCategory): Promise<void> {
    this.category.set(category);
    this.failure.set(null);
    this.step.set(2);
    this.loadingFixes.set(true);
    try {
      const fixes = await firstValueFrom(this.quickFixes.list(category));
      // Ignore a slow answer for a category the person has already left.
      if (this.category() !== category) return;
      this.fixes.set(fixes);
      this.selectedKey.set(fixes[0]?.key ?? '');
      if (!fixes.length) this.step.set(3);
      else this.revealFixes();
    } catch {
      // Quick fixes are optional, so a failure should not block reporting.
      this.fixes.set([]);
      this.step.set(3);
    } finally {
      this.loadingFixes.set(false);
    }
  }

  protected async worked(fix: QuickFix): Promise<void> {
    this.busy.set(true);
    this.failure.set(null);
    try {
      await this.quickFixes.worked(fix.key);
      this.solved.set(true);
    } catch (error) {
      this.failure.set(toFailure(error));
    } finally {
      this.busy.set(false);
    }
  }

  protected async submit(): Promise<void> {
    const category = this.category();
    if (!category || !this.valid() || this.busy()) return;
    this.busy.set(true);
    this.failure.set(null);
    try {
      const ticket = await this.tickets.create({
        title: this.title().trim(),
        description: this.description().trim(),
        category,
        impact: this.impact(),
      });
      await this.router.navigate(['/requests', ticket.id]);
    } catch (error) {
      this.failure.set(toFailure(error, "We couldn't send your report. Try again."));
    } finally {
      this.busy.set(false);
    }
  }

  protected reset(): void {
    this.solved.set(false);
    this.category.set(null);
    this.fixes.set([]);
    this.step.set(1);
  }
}
