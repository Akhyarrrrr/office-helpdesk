import { DatePipe } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { Component, DestroyRef, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormControl, ReactiveFormsModule, Validators } from '@angular/forms';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { MatButtonModule } from '@angular/material/button';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { firstValueFrom } from 'rxjs';
import { AuthService } from '../auth/auth.service';
import { Icon } from '../ui/icon';
import { TicketApi } from './ticket-api';
import { categoryLabels, statusLabels, TicketDetail as TicketDocument } from './ticket.models';

@Component({
  selector: 'app-ticket-detail',
  imports: [
    DatePipe,
    RouterLink,
    MatButtonModule,
    MatProgressBarModule,
    ReactiveFormsModule,
    MatFormFieldModule,
    MatInputModule,
    Icon,
  ],
  templateUrl: './ticket-detail.html',
  styleUrls: [
    './tickets.scss',
    './ticket-detail-layout.scss',
    './ticket-detail.scss',
    './ticket-workflow.scss',
  ],
})
export class TicketDetail {
  private readonly api = inject(TicketApi);
  protected readonly auth = inject(AuthService);
  private readonly destroyRef = inject(DestroyRef);
  private readonly returnTo = inject(ActivatedRoute).snapshot.queryParamMap.get('returnTo') ?? '';
  protected readonly backLink = inject(Router).parseUrl(
    /^\/tickets(?:\?|$)/.test(this.returnTo) ? this.returnTo : '/tickets',
  );
  private id = '';
  private requestVersion = 0;
  protected readonly ticket = signal<TicketDocument | null>(null);
  protected readonly loading = signal(true);
  protected readonly error = signal<'missing' | 'connection' | null>(null);
  protected readonly categories = categoryLabels;
  protected readonly statuses = statusLabels;
  protected readonly busy = signal(false);
  protected readonly conflict = signal(false);
  protected readonly feedback = signal('');
  protected readonly failure = signal('');
  protected readonly editor = signal<'resolve' | 'reopen' | null>(null);
  protected readonly note = new FormControl('', {
    nonNullable: true,
    validators: [Validators.required, Validators.pattern(/\S/), Validators.maxLength(4000)],
  });
  protected readonly comment = new FormControl('', {
    nonNullable: true,
    validators: [Validators.required, Validators.pattern(/\S/), Validators.maxLength(4000)],
  });
  protected readonly canClaim = computed(
    () =>
      this.auth.user()?.role === 'Technician' &&
      this.ticket()?.status === 'Open' &&
      !this.ticket()?.assignedTo,
  );
  protected readonly canResolve = computed(
    () =>
      this.auth.user()?.role === 'Technician' &&
      this.ticket()?.status === 'InProgress' &&
      this.ticket()?.assignedTo?.id === this.auth.user()?.id,
  );
  protected readonly canReopen = computed(
    () => this.auth.user()?.role === 'Employee' && this.ticket()?.status === 'Resolved',
  );
  protected readonly canComment = computed(
    () =>
      this.auth.user()?.role === 'Employee' ||
      this.ticket()?.assignedTo?.id === this.auth.user()?.id,
  );
  protected readonly actionLabels = {
    Created: 'created this ticket',
    Claimed: 'claimed this ticket',
    Commented: 'added a comment',
    Resolved: 'resolved this ticket',
    Reopened: 'reopened this ticket',
  };

  constructor() {
    this.destroyRef.onDestroy(() => this.requestVersion++);
    inject(ActivatedRoute)
      .paramMap.pipe(takeUntilDestroyed())
      .subscribe((params) => {
        this.id = params.get('id') ?? '';
        void this.load();
      });
  }

  protected async load(): Promise<void> {
    if (this.busy()) return;
    const version = ++this.requestVersion;
    this.loading.set(true);
    this.error.set(null);
    try {
      const ticket = await firstValueFrom(
        this.api.detail(this.id).pipe(takeUntilDestroyed(this.destroyRef)),
      );
      if (version === this.requestVersion) {
        this.ticket.set(ticket);
        this.conflict.set(false);
        this.failure.set('');
        if (
          (this.editor() === 'resolve' && !this.canResolve()) ||
          (this.editor() === 'reopen' && !this.canReopen())
        )
          this.editor.set(null);
      }
    } catch (error) {
      if (version === this.requestVersion)
        this.error.set(
          error instanceof HttpErrorResponse && error.status === 404 ? 'missing' : 'connection',
        );
    } finally {
      if (version === this.requestVersion) this.loading.set(false);
    }
  }

  protected openEditor(action: 'resolve' | 'reopen'): void {
    this.editor.set(action);
    this.note.markAsUntouched();
  }

  protected async mutate(action: 'claim' | 'resolve' | 'reopen' | 'comments'): Promise<void> {
    const ticket = this.ticket();
    if (!ticket || this.busy() || this.conflict()) return;
    const control = action === 'comments' ? this.comment : this.note;
    if (action !== 'claim') {
      control.markAsTouched();
      if (control.invalid) return;
    }
    this.busy.set(true);
    this.feedback.set('');
    this.failure.set('');
    this.note.disable();
    this.comment.disable();
    try {
      const updated = await this.api.act(
        ticket.id,
        action,
        ticket.version,
        action === 'claim' ? '' : control.value,
      );
      if (this.destroyRef.destroyed) return;
      this.ticket.set(updated);
      if (action === 'comments') this.comment.reset();
      else {
        this.editor.set(null);
        this.note.reset();
      }
      this.feedback.set(
        {
          claim: 'Ticket claimed. You are now assigned.',
          resolve: 'Ticket resolved. Your resolution note is saved.',
          reopen: 'Ticket reopened. The previous technician remains assigned.',
          comments: 'Comment added.',
        }[action],
      );
    } catch (error) {
      if (this.destroyRef.destroyed) return;
      this.conflict.set(true);
      this.failure.set(
        error instanceof HttpErrorResponse && error.status === 409
          ? 'This ticket changed while you were working. Refresh the ticket and review the latest details. Your text is kept.'
          : error instanceof HttpErrorResponse && error.status === 403
            ? 'You no longer have permission for this action. Refresh the ticket to review its assignment.'
            : "We couldn't confirm this change. Refresh the ticket before trying again. Your text is kept.",
      );
    } finally {
      if (!this.destroyRef.destroyed) {
        this.busy.set(false);
        this.note.enable();
        this.comment.enable();
      }
    }
  }
}
