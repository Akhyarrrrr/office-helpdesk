import { Component, DestroyRef, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatSelectModule } from '@angular/material/select';
import { TicketApi } from './ticket-api';
import { TicketCategory, TicketPriority } from './ticket.models';
import { Icon } from '../ui/icon';

@Component({
  selector: 'app-new-ticket',
  imports: [
    ReactiveFormsModule,
    RouterLink,
    MatButtonModule,
    MatFormFieldModule,
    MatInputModule,
    MatSelectModule,
    Icon,
  ],
  templateUrl: './new-ticket.html',
  styleUrls: ['./tickets.scss', './new-ticket.scss'],
})
export class NewTicket {
  private readonly api = inject(TicketApi);
  private readonly router = inject(Router);
  private readonly builder = inject(FormBuilder);
  private readonly destroyRef = inject(DestroyRef);
  protected readonly busy = signal(false);
  protected readonly error = signal(false);
  protected readonly form = this.builder.group({
    title: this.builder.nonNullable.control('', [
      Validators.required,
      Validators.pattern(/\S/),
      Validators.maxLength(120),
    ]),
    description: this.builder.nonNullable.control('', [
      Validators.required,
      Validators.pattern(/\S/),
      Validators.maxLength(4000),
    ]),
    category: this.builder.control<TicketCategory | null>(null, Validators.required),
    priority: this.builder.nonNullable.control<TicketPriority>('Normal', Validators.required),
  });

  protected async submit(): Promise<void> {
    if (this.busy()) return;
    this.form.markAllAsTouched();
    if (this.form.invalid) return;
    this.busy.set(true);
    this.error.set(false);
    const value = this.form.getRawValue();
    this.form.disable();
    try {
      const ticket = await this.api.create({ ...value, category: value.category! });
      if (this.destroyRef.destroyed) return;
      await this.router.navigate(['/tickets', ticket.id]);
    } catch {
      if (!this.destroyRef.destroyed) this.error.set(true);
    } finally {
      if (!this.destroyRef.destroyed) {
        this.form.enable();
        this.busy.set(false);
      }
    }
  }
}
