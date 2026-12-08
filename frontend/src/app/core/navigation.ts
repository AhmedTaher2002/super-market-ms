import type { AuthService } from './auth.service';

/** Who may see a link or a whole section. Missing gate = every signed-in user; the API still enforces access. */
export type NavGate = 'isAdmin' | 'isOwner' | 'isSuperAdmin';

export interface NavLink {
  path: string;
  label: string;
  icon: string;
  gate?: NavGate;
  /** Screen key used by the tenant's hidden-screen list. */
  screen?: string;
  /** Highlight only on this exact path, for a link that has screens nested under it. */
  exact?: boolean;
}

export interface NavSection {
  label: string;
  icon: string;
  gate?: NavGate;
  links: NavLink[];
}

/**
 * One list drives the sidebar, the top-bar dropdowns and the phone drawer. Order here is the order on screen.
 *
 * The groups follow the work, not the database: sell, stock, buy, customers, reports, administration.
 */
export const NAVIGATION: NavSection[] = [
  { label: 'الرئيسية', icon: 'fa-house', links: [
    { path: '/', label: 'لوحة التحكم', icon: 'fa-gauge-high', screen: 'dashboard' },
    { path: '/pos', label: 'نقطة البيع', icon: 'fa-cash-register', screen: 'pos' },
  ] },

  // Stock: the catalogue first, then what is on the shelf.
  { label: 'المخزون', icon: 'fa-boxes-stacked', links: [
    { path: '/catalog/products', label: 'المنتجات', icon: 'fa-barcode', screen: 'products' },
    { path: '/catalog/categories', label: 'الأصناف', icon: 'fa-tags', screen: 'categories' },
    { path: '/stock', label: 'أرصدة وحركة المخزون', icon: 'fa-warehouse', screen: 'stock', exact: true },
    { path: '/stock/transfers', label: 'التحويل بين المستودعات', icon: 'fa-right-left', screen: 'transfers' },
    { path: '/stock/warehouses', label: 'المستودعات', icon: 'fa-warehouse', screen: 'warehouses' },
    { path: '/shifts', label: 'الورديات', icon: 'fa-cash-register', screen: 'shifts' },
  ] },

  // Buying: the order, then who it came from.
  { label: 'المشتريات', icon: 'fa-truck-field', links: [
    { path: '/purchasing', label: 'أوامر الشراء والاستلام', icon: 'fa-file-invoice-dollar', screen: 'purchasing' },
    { path: '/catalog/suppliers', label: 'الموردون', icon: 'fa-truck', screen: 'suppliers' },
  ] },

  { label: 'العملاء', icon: 'fa-user-group', links: [
    { path: '/catalog/customers', label: 'العملاء', icon: 'fa-address-book', screen: 'customers' },
  ] },

  { label: 'التقارير', icon: 'fa-chart-line', links: [
    { path: '/reports', label: 'التقارير', icon: 'fa-chart-column', screen: 'reports' },
  ] },

  // Running the system: the account, the people, and the two screens that change the installation itself.
  { label: 'الإدارة', icon: 'fa-gear', links: [
    { path: '/admin/users', label: 'المستخدمون والصلاحيات', icon: 'fa-users', gate: 'isAdmin' },
    { path: '/settings', label: 'الإعدادات', icon: 'fa-gear', gate: 'isOwner' },
    { path: '/admin/licence', label: 'الترخيص', icon: 'fa-key', gate: 'isSuperAdmin' },
  ] },
];

function gateOk(auth: AuthService, gate?: NavGate): boolean {
  if (!gate) return true;
  if (gate === 'isSuperAdmin') return auth.isSuperAdmin();
  if (gate === 'isOwner') return auth.isOwner() || auth.isSuperAdmin();
  const role = auth.user()?.roleCode;
  return !!role && ['SuperAdmin', 'Owner', 'Administrator'].includes(role);
}

/** Sections with only the links the user may see; empty sections are dropped. */
export function visibleNav(auth: AuthService): NavSection[] {
  return NAVIGATION
    .filter((s) => gateOk(auth, s.gate))
    .map((s) => ({ ...s, links: s.links.filter((l) => gateOk(auth, l.gate) && (!l.screen || auth.sees(l.screen))) }))
    .filter((s) => s.links.length > 0);
}

export interface Crumb { section?: string; label: string }

/** The page's own name for the breadcrumb row, taken from the same list the sidebar uses. */
export function crumbFor(url: string): Crumb | null {
  const path = url.split('?')[0];
  let best: Crumb | null = null;
  let bestLen = -1;
  for (const s of NAVIGATION) {
    for (const l of s.links) {
      const hit = l.path === '/' ? path === '/' : path === l.path || path.startsWith(l.path + '/');
      if (hit && l.path.length > bestLen) { best = { section: s.links.length > 1 ? s.label : undefined, label: l.label }; bestLen = l.path.length; }
    }
  }
  return best;
}
