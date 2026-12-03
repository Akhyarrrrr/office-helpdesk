import { Routes } from '@angular/router';
import { accountGuard, employeeGuard, signedOutGuard, technicianGuard } from './auth/auth.guards';

export const routes: Routes = [
  {
    path: '',
    pathMatch: 'full',
    loadComponent: () => import('./landing/landing').then((m) => m.Landing),
  },
  {
    path: 'requests',
    title: 'My requests',
    canActivate: [employeeGuard],
    loadComponent: () => import('./requests/my-requests').then((m) => m.MyRequests),
  },
  {
    path: 'requests/new',
    title: 'Report a problem',
    canActivate: [employeeGuard],
    loadComponent: () => import('./requests/report-problem').then((m) => m.ReportProblem),
  },
  {
    path: 'requests/:id',
    title: 'Request',
    canActivate: [employeeGuard],
    loadComponent: () => import('./requests/request-view').then((m) => m.RequestView),
  },
  {
    path: 'board',
    title: 'Board',
    canActivate: [technicianGuard],
    loadComponent: () => import('./board/board').then((m) => m.Board),
  },
  {
    path: 'tickets/:id',
    title: 'Ticket',
    canActivate: [technicianGuard],
    loadComponent: () => import('./board/ticket-workspace').then((m) => m.TicketWorkspace),
  },
  {
    path: 'insights',
    title: 'Insights',
    canActivate: [technicianGuard],
    loadComponent: () => import('./insights/insights').then((m) => m.Insights),
  },
  {
    path: 'login',
    title: 'Sign in',
    canActivate: [signedOutGuard],
    loadComponent: () => import('./auth/login').then((m) => m.Login),
  },
  { path: '**', redirectTo: '' },
];
