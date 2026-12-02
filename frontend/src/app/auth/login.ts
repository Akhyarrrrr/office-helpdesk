import { HttpErrorResponse } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { AuthService } from './auth.service';

@Component({
  selector: 'app-login',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ReactiveFormsModule, RouterLink, MatFormFieldModule, MatInputModule],
  styles: `
    :host {
      display: block;
      max-width: 440px;
      margin: 0 auto;
      padding: 72px 20px;
    }
    h1 {
      font-size: 40px;
      font-weight: 700;
      letter-spacing: -0.035em;
    }
    .lede {
      margin: 8px 0 28px;
      color: var(--muted);
      font-size: 15px;
    }
    form {
      display: grid;
      gap: 6px;
    }
    .error {
      margin: 0 0 12px;
      padding: 12px 16px;
      border-radius: var(--r-sm);
      background: var(--red-tint);
      color: var(--red);
      font-size: 14px;
    }
    .back {
      display: inline-block;
      margin-top: 24px;
      font-size: 14px;
    }
  `,
  template: `
    <h1>Sign in</h1>
    <p class="lede">
      For the Sample Office workspace. Visiting for the demo? Start from the home page.
    </p>
    <form [formGroup]="form" (ngSubmit)="submit()" novalidate>
      @if (error()) {
        <p class="error" role="alert">{{ error() }}</p>
      }
      <mat-form-field appearance="outline">
        <mat-label>Email</mat-label>
        <input matInput type="email" formControlName="email" autocomplete="username" />
        @if (form.controls.email.touched && form.controls.email.invalid) {
          <mat-error>Enter a valid email address.</mat-error>
        }
      </mat-form-field>
      <mat-form-field appearance="outline">
        <mat-label>Password</mat-label>
        <input
          matInput
          type="password"
          formControlName="password"
          autocomplete="current-password"
        />
        @if (form.controls.password.touched && form.controls.password.invalid) {
          <mat-error>Enter your password.</mat-error>
        }
      </mat-form-field>
      <button class="btn lg primary" type="submit" [disabled]="busy()">
        {{ busy() ? 'Signing in' : 'Sign in' }}
      </button>
    </form>
    <a class="back" routerLink="/">Back to the demo</a>
  `,
})
export class Login {
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);
  private readonly builder = inject(FormBuilder);
  protected readonly busy = signal(false);
  protected readonly error = signal('');
  protected readonly form = this.builder.nonNullable.group({
    email: ['', [Validators.required, Validators.email, Validators.maxLength(254)]],
    password: ['', [Validators.required, Validators.maxLength(1024)]],
  });

  protected async submit(): Promise<void> {
    if (this.busy()) return;
    this.form.markAllAsTouched();
    if (this.form.invalid) return;
    this.busy.set(true);
    this.error.set('');
    try {
      const { email, password } = this.form.getRawValue();
      await this.auth.signIn(email.trim(), password);
      this.form.controls.password.reset();
      await this.router.navigateByUrl(this.auth.homeUrl());
    } catch (error) {
      this.error.set(
        error instanceof HttpErrorResponse && error.status === 401
          ? 'Email or password is incorrect. Check both and try again.'
          : "We couldn't sign you in. Check your connection and try again.",
      );
    } finally {
      this.busy.set(false);
    }
  }
}
