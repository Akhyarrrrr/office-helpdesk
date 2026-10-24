import { Component, inject, signal } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { MatButtonModule } from '@angular/material/button';
import { AuthService } from './auth.service';
import { Icon } from '../ui/icon';

@Component({
  selector: 'app-account',
  imports: [MatButtonModule, RouterLink, Icon],
  template: `
    <section class="account-page page-enter" aria-labelledby="account-title">
      <div class="page-heading">
        <h1 id="account-title">Your account</h1>
        <p>You are signed in to Office Helpdesk.</p>
      </div>
      @if (auth.user(); as user) {
        <div class="account-surface">
          <div class="identity-heading">
            <span class="identity-avatar">{{ user.displayName.slice(0, 1) }}</span>
            <div>
              <h2>{{ user.displayName }}</h2>
              <span>{{ user.role }} workspace</span>
            </div>
            <app-icon name="user" />
          </div>
          <dl class="account-details">
            <div>
              <dt>Name</dt>
              <dd>{{ user.displayName }}</dd>
            </div>
            <div>
              <dt>Email</dt>
              <dd>{{ user.email }}</dd>
            </div>
            <div>
              <dt>Role</dt>
              <dd>{{ user.role }}</dd>
            </div>
          </dl>
          <p class="role-explanation">
            <app-icon name="info" />{{
              user.role === 'Employee'
                ? 'Create and follow your own tickets. Your technician will keep you updated here.'
                : 'Review the office queue. Claim a ticket to comment on it and record its resolution.'
            }}
          </p>
        </div>
      }
      @if (auth.user()?.role === 'Employee') {
        <p><a mat-flat-button routerLink="/tickets">Go to My tickets</a></p>
      } @else {
        <p><a mat-flat-button routerLink="/tickets">Go to Ticket queue</a></p>
      }
      @if (error()) {
        <p class="form-error" role="alert">{{ error() }}</p>
      }
      <button
        mat-button
        class="sign-out-button"
        type="button"
        [disabled]="busy()"
        (click)="signOut()"
      >
        <span class="button-content"
          ><app-icon name="logout" />{{ busy() ? 'Signing out...' : 'Sign out' }}</span
        >
      </button>
    </section>
  `,
  styleUrls: ['./auth.scss', './account.scss'],
})
export class Account {
  protected readonly auth = inject(AuthService);
  private readonly router = inject(Router);
  protected readonly busy = signal(false);
  protected readonly error = signal('');

  protected async signOut(): Promise<void> {
    if (this.busy()) return;
    this.busy.set(true);
    this.error.set('');
    try {
      await this.auth.signOut();
      await this.router.navigateByUrl('/login');
    } catch {
      if (!this.auth.user()) await this.router.navigateByUrl('/login');
      else this.error.set("We couldn't sign you out. Check your connection and try again.");
    } finally {
      this.busy.set(false);
    }
  }
}
