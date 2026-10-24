import { HttpErrorResponse } from '@angular/common/http';
import { Component, DestroyRef, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { ActivatedRoute, Router } from '@angular/router';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { AuthService, DemoAccess } from './auth.service';
import { Icon } from '../ui/icon';

@Component({
  selector: 'app-login',
  imports: [
    ReactiveFormsModule,
    MatButtonModule,
    MatFormFieldModule,
    MatInputModule,
    MatProgressSpinnerModule,
    Icon,
  ],
  templateUrl: './login.html',
  styleUrls: ['./auth.scss', './login-story.scss'],
})
export class Login {
  protected readonly auth = inject(AuthService);
  private readonly router = inject(Router);
  private readonly route = inject(ActivatedRoute);
  private readonly destroyRef = inject(DestroyRef);
  protected readonly sessionExpired = this.route.snapshot.queryParamMap.get('reason') === 'expired';
  private readonly builder = inject(FormBuilder);
  protected readonly busy = signal(false);
  protected readonly showPassword = signal(false);
  protected readonly error = signal('');
  protected readonly demoAccess = signal<DemoAccess | null>(null);
  protected readonly demoState = signal<'loading' | 'ready' | 'error'>('loading');
  protected readonly form = this.builder.nonNullable.group({
    email: ['', [Validators.required, Validators.email, Validators.maxLength(254)]],
    password: ['', [Validators.required, Validators.maxLength(1024)]],
  });

  constructor() {
    this.loadDemoAccess();
  }

  protected chooseAccount(email: string): void {
    this.form.patchValue({ email, password: this.demoAccess()?.password ?? '' });
    this.error.set('');
  }

  protected loadDemoAccess(): void {
    this.demoState.set('loading');
    this.auth
      .getDemoAccess()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (access) => {
          this.demoAccess.set(access);
          this.demoState.set('ready');
        },
        error: () => this.demoState.set('error'),
      });
  }

  protected async retry(): Promise<void> {
    await this.auth.initialize(true);
    if (this.auth.user()) await this.enterWorkspace();
  }

  private enterWorkspace(): Promise<boolean> {
    const returnUrl = this.route.snapshot.queryParamMap.get('returnUrl') ?? '';
    return this.router.navigateByUrl(
      this.auth.user() && /^\/tickets(?:[/?]|$)/.test(returnUrl) ? returnUrl : this.auth.homeUrl(),
    );
  }

  protected async submit(): Promise<void> {
    if (this.busy()) return;
    this.form.markAllAsTouched();
    if (this.form.invalid || this.auth.state() !== 'ready') return;
    this.busy.set(true);
    this.error.set('');
    try {
      const { email, password } = this.form.getRawValue();
      await this.auth.signIn(email.trim(), password);
      this.form.controls.password.reset();
      await this.enterWorkspace();
    } catch (error) {
      if (error instanceof HttpErrorResponse && error.status === 401) {
        this.error.set('Email or password is incorrect. Check both and try again.');
      } else if (error instanceof HttpErrorResponse && error.status === 400) {
        this.error.set('Your sign-in page is out of date. Try signing in again.');
      } else {
        this.error.set("We couldn't sign you in. Check your connection and try again.");
      }
    } finally {
      this.busy.set(false);
    }
  }
}
