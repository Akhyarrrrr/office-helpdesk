import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { RouterOutlet } from '@angular/router';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { AuthService } from './auth/auth.service';
import { LiveService } from './live/live.service';
import { Header } from './shell/header';

@Component({
  imports: [RouterOutlet, MatProgressBarModule, Header],
  selector: 'app-root',
  changeDetection: ChangeDetectionStrategy.OnPush,
  styles: `
    .skip-link {
      position: absolute;
      left: 12px;
      top: -60px;
      z-index: 20;
      padding: 10px 16px;
      border-radius: 980px;
      background: var(--ink);
      color: #fff;
      &:focus {
        top: 8px;
      }
    }
    main:focus {
      outline: none;
    }
  `,
  template: `
    <a class="skip-link" href="#main-content" (click)="main.focus(); $event.preventDefault()"
      >Skip to content</a
    >
    <app-header />
    @if (auth.state() === 'loading') {
      <mat-progress-bar mode="indeterminate" aria-label="Checking your session" />
    }
    <main #main id="main-content" tabindex="-1">
      <router-outlet (activate)="main.focus()" />
    </main>
  `,
})
export class App {
  protected readonly auth = inject(AuthService);

  constructor() {
    // Instantiated here so the hub follows the session for the whole app.
    inject(LiveService);
  }
}
