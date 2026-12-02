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
    canActivate: [employeeGuard],
    loadComponent: () => import('./requests/my-requests').then((m) => m.MyRequests),
  },
  {
    path: 'requests/new',
    canActivate: [employeeGuard],
    loadComponent: () => import('./requests/report-problem').then((m) => m.ReportProblem),
  },
  {
    path: 'requests/:id',
    canActivate: [employeeGuard],
    loadComponent: () => import('./requests/request-view').then((m) => m.RequestView),
  },
  {
    path: 'board',
    canActivate: [technicianGuard],
    loadComponent: () => import('./board/board').then((m) => m.Board),
  },
  {
    path: 'tickets/:id',
    canActivate: [technicianGuard],
    loadComponent: () => import('./board/ticket-workspace').then((m) => m.TicketWorkspace),
  },
  {
    path: 'insights',
    canActivate: [technicianGuard],
    loadComponent: () => import('./insights/insights').then((m) => m.Insights),
  },
  {
    path: 'login',
    canActivate: [signedOutGuard],
    loadComponent: () => import('./auth/login').then((m) => m.Login),
  },
  { path: '**', redirectTo: '' },
];
