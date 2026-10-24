import { DatePipe } from '@angular/common';
import { Component, DestroyRef, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { MatButtonModule } from '@angular/material/button';
import { MatPaginatorModule, PageEvent } from '@angular/material/paginator';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatSelectModule } from '@angular/material/select';
import { firstValueFrom } from 'rxjs';
import { AuthService } from '../auth/auth.service';
import { Icon } from '../ui/icon';
import { TicketApi } from './ticket-api';
import {
  categoryLabels,
  statusLabels,
  TicketPage,
  TicketFilters,
  TicketStatus,
  TicketCategory,
  TicketPriority,
} from './ticket.models';

const emptyFilters: TicketFilters = {
  search: '',
  status: '',
  category: '',
  priority: '',
  assignment: 'All',
};

@Component({
  selector: 'app-ticket-list',
  imports: [
    DatePipe,
    RouterLink,
    ReactiveFormsModule,
    MatButtonModule,
    MatPaginatorModule,
    MatProgressBarModule,
    MatFormFieldModule,
    MatInputModule,
    MatSelectModule,
    Icon,
  ],
  templateUrl: './ticket-list.html',
  styleUrls: ['./tickets.scss', './ticket-list.scss', './ticket-loading.scss'],
})
export class TicketList {
  private readonly api = inject(TicketApi);
  private readonly router = inject(Router);
  private readonly destroyRef = inject(DestroyRef);
  protected readonly auth = inject(AuthService);
  private requestVersion = 0;
  protected readonly data = signal<TicketPage | null>(null);
  protected readonly loading = signal(true);
  protected readonly filtersExpanded = signal(false);
  protected readonly error = signal(false);
  protected readonly page = signal(1);
  protected readonly pageSize = signal(20);
  protected readonly categories = categoryLabels;
  protected readonly statuses = statusLabels;
  protected returnTo(): string {
    return this.router.url;
  }
  protected readonly technician = computed(() => this.auth.user()?.role === 'Technician');
  protected readonly applied = signal<TicketFilters>({ ...emptyFilters });
  protected readonly hasFilters = computed(() =>
    Object.entries(this.applied()).some(([key, value]) =>
      key === 'assignment' ? value !== 'All' : value !== '',
    ),
  );
  protected readonly filterForm = inject(FormBuilder).nonNullable.group({
    search: ['', Validators.maxLength(120)],
    status: ['' as TicketStatus | ''],
    category: ['' as TicketCategory | ''],
    priority: ['' as TicketPriority | ''],
    assignment: ['All' as TicketFilters['assignment']],
  });

  constructor() {
    this.destroyRef.onDestroy(() => this.requestVersion++);
    inject(ActivatedRoute)
      .queryParamMap.pipe(takeUntilDestroyed())
      .subscribe((params) => {
        const size = Number(params.get('pageSize') ?? 20);
        this.pageSize.set(Number.isInteger(size) && size >= 1 && size <= 50 ? size : 20);
        const page = Number(params.get('page') ?? 1);
        this.page.set(
          Number.isSafeInteger(page) && page >= 1 && (page - 1) * this.pageSize() <= 2147483647
            ? page
            : 1,
        );
        const status = params.get('status') ?? '';
        const category = params.get('category') ?? '';
        const priority = params.get('priority') ?? '';
        const assignment = params.get('assignment') ?? 'All';
        const filters: TicketFilters = {
          search: (params.get('search') ?? '').trim().slice(0, 120),
          status: Object.hasOwn(statusLabels, status) ? (status as TicketStatus) : '',
          category: Object.hasOwn(categoryLabels, category) ? (category as TicketCategory) : '',
          priority: ['Low', 'Normal', 'High'].includes(priority)
            ? (priority as TicketPriority)
            : '',
          assignment:
            this.technician() && ['Unassigned', 'Mine'].includes(assignment)
              ? (assignment as TicketFilters['assignment'])
              : 'All',
        };
        this.applied.set(filters);
        this.filterForm.setValue(filters);
        void this.load();
      });
  }

  protected async load(): Promise<void> {
    const version = ++this.requestVersion;
    this.loading.set(true);
    this.error.set(false);
    try {
      const data = await firstValueFrom(
        this.api
          .list(this.page(), this.pageSize(), this.applied())
          .pipe(takeUntilDestroyed(this.destroyRef)),
      );
      if (version === this.requestVersion) this.data.set(data);
    } catch {
      if (version === this.requestVersion) this.error.set(true);
    } finally {
      if (version === this.requestVersion) this.loading.set(false);
    }
  }

  protected applyFilters(): void {
    if (this.filterForm.invalid) return;
    const filters = this.filterForm.getRawValue();
    void this.router
      .navigate(['/tickets'], {
        queryParams: {
          ...filters,
          search: filters.search.trim(),
          page: 1,
          pageSize: this.pageSize(),
        },
      })
      .then((navigated) => {
        if (!navigated && !this.destroyRef.destroyed) void this.load();
      });
  }
  protected resetFilters(): void {
    this.filterForm.setValue({ ...emptyFilters });
    void this.router
      .navigate(['/tickets'], { queryParams: { pageSize: this.pageSize() } })
      .then((navigated) => {
        if (!navigated && !this.destroyRef.destroyed) void this.load();
      });
  }
  protected firstPage(): void {
    this.changePage({
      pageIndex: 0,
      pageSize: this.pageSize(),
      length: this.data()?.totalCount ?? 0,
    });
  }
  protected changePage(event: PageEvent): void {
    void this.router.navigate(['/tickets'], {
      queryParams: { ...this.applied(), page: event.pageIndex + 1, pageSize: event.pageSize },
    });
  }
}
