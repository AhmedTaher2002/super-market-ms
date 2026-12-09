import { Routes } from '@angular/router';
import { authGuard, roleGuard } from './core/guards';

/**
 * The shell lives in the root component, so the guarded routes hang off one componentless parent:
 * authGuard runs before any page, and the app renders the sidebar and top bar around it.
 */
export const routes: Routes = [
  { path: 'login', loadComponent: () => import('./features/login/login').then((m) => m.LoginPage) },
  { path: 'setup', loadComponent: () => import('./features/login/setup').then((m) => m.SetupPage) },
  {
    path: '',
    canActivate: [authGuard],
    children: [
      { path: '', loadComponent: () => import('./features/dashboard/dashboard').then((m) => m.DashboardPage) },
      { path: 'pos', loadComponent: () => import('./features/pos/pos').then((m) => m.PosPage) },
      { path: 'catalog/products', loadComponent: () => import('./features/catalog/products').then((m) => m.ProductsPage) },
      { path: 'catalog/categories', loadComponent: () => import('./features/catalog/categories').then((m) => m.CategoriesPage) },
      { path: 'catalog/suppliers', loadComponent: () => import('./features/catalog/suppliers').then((m) => m.SuppliersPage) },
      { path: 'catalog/customers', loadComponent: () => import('./features/catalog/customers').then((m) => m.CustomersPage) },
      { path: 'stock', loadComponent: () => import('./features/stock/stock').then((m) => m.StockPage) },
      { path: 'stock/transfers', loadComponent: () => import('./features/stock/transfers').then((m) => m.TransfersPage) },
      { path: 'stock/warehouses', loadComponent: () => import('./features/stock/warehouses').then((m) => m.WarehousesPage) },
      // No 'shifts' route: shifts were abolished by the owner's decision (2026-12-09).
      // The backend shift endpoints stay for old audit data; the screen is hidden.
      { path: 'purchasing', loadComponent: () => import('./features/purchasing/purchasing').then((m) => m.PurchasingPage) },
      { path: 'reports', loadComponent: () => import('./features/reports/reports').then((m) => m.ReportsPage) },
      { path: 'account', loadComponent: () => import('./features/account/account').then((m) => m.AccountPage) },
      { path: 'admin/users', canActivate: [roleGuard(['SuperAdmin', 'Owner', 'Administrator'])], loadComponent: () => import('./features/users/users').then((m) => m.UsersPage) },
      { path: 'admin/licence', canActivate: [roleGuard(['SuperAdmin'])], loadComponent: () => import('./features/license/license').then((m) => m.LicencePage) },
      { path: 'settings', canActivate: [roleGuard(['SuperAdmin', 'Owner'])], loadComponent: () => import('./features/settings/settings').then((m) => m.SettingsPage) },
    ]
  },
  { path: '**', redirectTo: '' }
];
