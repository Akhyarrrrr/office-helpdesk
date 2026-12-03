import { HttpErrorResponse } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { Role } from '../api/api.models';
import { apiErrorMessage } from '../api/api-error';
import { AuthService } from '../auth/auth.service';
import { Avatar } from '../ui/avatar';
import { Icon } from '../ui/icon';

@Component({
  selector: 'app-landing',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [RouterLink, MatProgressSpinnerModule, Avatar, Icon],
  templateUrl: './landing.html',
  styleUrl: './landing.scss',
})
export class Landing {
  protected readonly auth = inject(AuthService);
  private readonly router = inject(Router);
  protected readonly expired =
    inject(ActivatedRoute).snapshot.queryParamMap.get('reason') === 'expired';
  protected readonly busy = signal<Role | null>(null);
  protected readonly error = signal('');

  constructor() {
    void this.auth.initialize();
  }

  protected async start(role: Role): Promise<void> {
    if (this.busy()) return;
    this.busy.set(role);
    this.error.set('');
    try {
      const user = await this.auth.startDemo(role);
      await this.router.navigateByUrl(this.auth.homeUrl(user.role));
    } catch (error) {
      this.error.set(
        error instanceof HttpErrorResponse
          ? apiErrorMessage(error, "We couldn't create your workspace. Try again.")
          : "We couldn't create your workspace. Try again.",
      );
    } finally {
      this.busy.set(null);
    }
  }

  protected continue(): void {
    void this.router.navigateByUrl(this.auth.homeUrl());
  }
}
