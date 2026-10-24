import { Routes } from '@angular/router';
import { accountGuard, employeeGuard, signedOutGuard } from './auth/auth.guards';

export const routes: Routes = [
  { path: '', pathMatch: 'full', redirectTo: 'tickets' },
  {
    path: 'tickets',
    canActivate: [accountGuard],
    loadComponent: () => import('./tickets/ticket-list').then((m) => m.TicketList),
  },
  {
    path: 'tickets/new',
    canActivate: [employeeGuard],
    loadComponent: () => import('./tickets/new-ticket').then((m) => m.NewTicket),
  },
  {
    path: 'tickets/:id',
    canActivate: [accountGuard],
    loadComponent: () => import('./tickets/ticket-detail').then((m) => m.TicketDetail),
  },
  {
    path: 'login',
    canActivate: [signedOutGuard],
    loadComponent: () => import('./auth/login').then((module) => module.Login),
  },
  {
    path: 'account',
    canActivate: [accountGuard],
    loadComponent: () => import('./auth/account').then((module) => module.Account),
  },
  { path: '**', redirectTo: 'tickets' },
];
