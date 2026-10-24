import { Component, inject } from '@angular/core';
import { Router, RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { AuthService } from './auth/auth.service';
import { Icon } from './ui/icon';

@Component({
  imports: [RouterOutlet, RouterLink, RouterLinkActive, MatProgressBarModule, Icon],
  selector: 'app-root',
  styleUrls: ['./app.scss', './app-responsive.scss'],
  templateUrl: './app.html',
})
export class App {
  protected readonly auth = inject(AuthService);
  protected readonly router = inject(Router);
  protected inTicketSection(): boolean {
    return this.router.url.startsWith('/tickets') && !this.router.url.startsWith('/tickets/new');
  }
}
