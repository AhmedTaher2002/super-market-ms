import { Routes } from '@angular/router';
import { authGuard, roleGuard } from './core/guards';

export const routes: Routes = [
  { path: 'login', loadComponent: () => import('./features/login/login').then((m) => m.LoginPage) },
  {
    path: '',
    canActivate: [authGuard],
    loadComponent: () => import('./features/shell/shell').then((m) => m.ShellPage),
    children: [
      { path: '', loadComponent: () => import('./features/dashboard/dashboard').then((m) => m.DashboardPage) },
      { path: 'admin/users', canActivate: [roleGuard(['SuperAdmin', 'Owner', 'Administrator'])], loadComponent: () => import('./features/users/users').then((m) => m.UsersPage) },
      { path: 'admin/licence', canActivate: [roleGuard(['SuperAdmin'])], loadComponent: () => import('./features/license/license').then((m) => m.LicencePage) },
      { path: 'settings', canActivate: [roleGuard(['SuperAdmin', 'Owner'])], loadComponent: () => import('./features/settings/settings').then((m) => m.SettingsPage) },
      { path: 'setup', loadComponent: () => import('./features/login/setup').then((m) => m.SetupPage) }
    ]
  },
  { path: '**', redirectTo: '' }
];
