import { Routes } from '@angular/router';
import { authGuard, roleGuard } from './core/guards';

export const routes: Routes = [
  { path: 'login', loadComponent: () => import('./features/login/login').then((m) => m.LoginPage) },
  { path: 'setup', loadComponent: () => import('./features/login/setup').then((m) => m.SetupPage) },
  {
    path: '',
    canActivate: [authGuard],
    loadComponent: () => import('./features/shell/shell').then((m) => m.ShellPage),
    children: [
      { path: '', loadComponent: () => import('./features/dashboard/dashboard').then((m) => m.DashboardPage) },
      { path: 'admin/users', canActivate: [roleGuard(['SuperAdmin', 'Owner', 'Administrator'])], loadComponent: () => import('./features/users/users').then((m) => m.UsersPage) },
      { path: 'admin/licence', canActivate: [roleGuard(['SuperAdmin'])], loadComponent: () => import('./features/license/license').then((m) => m.LicencePage) },
      { path: 'account', loadComponent: () => import('./features/account/account').then((m) => m.AccountPage) },
      { path: 'stock', loadComponent: () => import('./features/stock/stock').then((m) => m.StockPage) },
      { path: 'purchasing', loadComponent: () => import('./features/purchasing/purchasing').then((m) => m.PurchasingPage) },
      { path: 'pos', loadComponent: () => import('./features/pos/pos').then((m) => m.PosPage) },
      { path: 'reports', loadComponent: () => import('./features/reports/reports').then((m) => m.ReportsPage) },
      { path: 'catalog/products', loadComponent: () => import('./features/catalog/products').then((m) => m.ProductsPage) },
      { path: 'catalog/categories', loadComponent: () => import('./features/catalog/categories').then((m) => m.CategoriesPage) },
      { path: 'catalog/suppliers', loadComponent: () => import('./features/catalog/suppliers').then((m) => m.SuppliersPage) },
      { path: 'catalog/customers', loadComponent: () => import('./features/catalog/customers').then((m) => m.CustomersPage) },
      { path: 'settings', canActivate: [roleGuard(['SuperAdmin', 'Owner'])], loadComponent: () => import('./features/settings/settings').then((m) => m.SettingsPage) },
    ]
  },
  { path: '**', redirectTo: '' }
];
