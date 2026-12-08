import { Component, computed, inject } from '@angular/core';
import { RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { AuthService } from '../../core/auth.service';
import { ThemeService } from '../../core/theme.service';

@Component({
  selector: 'app-shell',
  imports: [RouterOutlet, RouterLink, RouterLinkActive],
  template: `
    <div class="shell">
      <header class="topbar">
        <div class="brand">
          <span class="mark">SM</span>
          <span class="name">نظام إدارة السوبر ماركت</span>
        </div>
        <nav class="nav">
          <a routerLink="/" [routerLinkActiveOptions]="{ exact: true }" routerLinkActive="active">الرئيسية</a>
          <a routerLink="/pos" routerLinkActive="active">نقطة البيع</a>
          <a routerLink="/purchasing" routerLinkActive="active">المشتريات</a>
          <a routerLink="/stock" routerLinkActive="active">المخزون</a>
          <a routerLink="/catalog/products" routerLinkActive="active">المنتجات</a>
          <a routerLink="/catalog/categories" routerLinkActive="active">الأقسام</a>
          <a routerLink="/catalog/suppliers" routerLinkActive="active">الموردون</a>
          <a routerLink="/catalog/customers" routerLinkActive="active">العملاء</a>
          @if (canUsers()) { <a routerLink="/admin/users" routerLinkActive="active">المستخدمون</a> }
          @if (auth.isSuperAdmin()) { <a routerLink="/admin/licence" routerLinkActive="active">الترخيص</a> }
          <a routerLink="/reports" routerLinkActive="active">التقارير</a>
          @if (canSettings()) { <a routerLink="/settings" routerLinkActive="active">الإعدادات</a> }
        </nav>
        <div class="actions">
          <button class="btn" type="button" (click)="theme.toggle()" [attr.aria-label]="theme.theme() === 'light' ? 'الوضع الليلي' : 'الوضع النهاري'">
            {{ theme.theme() === 'light' ? '🌙' : '☀️' }}
          </button>
          <a class="who" routerLink="/account">{{ auth.user()?.fullName }} · {{ roleLabel() }}</a>
          <button class="btn" type="button" (click)="auth.logout()">خروج</button>
        </div>
      </header>
      <main class="content"><router-outlet /></main>
    </div>
  `,
  styles: [`
    .shell { min-height: 100vh; display: flex; flex-direction: column; }
    .topbar { display: flex; align-items: center; gap: 1rem; flex-wrap: wrap; padding: .75rem 1rem; background: var(--surface); border-bottom: 1px solid var(--border); }
    .brand { display: flex; align-items: center; gap: .6rem; font-weight: 700; }
    .mark { display: grid; place-items: center; width: 2rem; height: 2rem; border-radius: 9px; background: var(--brand); color: var(--brand-text); font-size: .8rem; }
    .nav { display: flex; gap: .35rem; flex-wrap: wrap; }
    .nav a { padding: .45rem .7rem; border-radius: var(--radius-sm); color: var(--text-muted); text-decoration: none; font-weight: 600; font-size: .925rem; }
    .nav a.active { background: var(--brand-soft); color: var(--brand); }
    .actions { margin-inline-start: auto; display: flex; align-items: center; gap: .6rem; }
    .who { font-size: .85rem; color: var(--text-muted); text-decoration: none; }
    .who:hover { color: var(--brand); }
    .content { padding: 1.25rem; max-width: 1100px; width: 100%; margin-inline: auto; }
    @media (max-width: 640px) { .who { display: none; } .content { padding: 1rem; } }
  `]
})
export class ShellPage {
  protected readonly auth = inject(AuthService);
  protected readonly theme = inject(ThemeService);

  protected readonly canUsers = computed(() => ['SuperAdmin', 'Owner', 'Administrator'].includes(this.auth.user()?.roleCode ?? ''));
  protected readonly canSettings = computed(() => ['SuperAdmin', 'Owner'].includes(this.auth.user()?.roleCode ?? ''));
  protected readonly roleLabel = computed(() => {
    const labels: Record<string, string> = {
      SuperAdmin: 'المزوّد', Owner: 'المالك', Administrator: 'مدير النظام', GeneralManager: 'مدير عام',
      Accountant: 'محاسب', WarehouseManager: 'مدير مخازن', WarehouseEmployee: 'موظف مخازن',
      Cashier: 'كاشير', PurchasingEmployee: 'موظف مشتريات', Auditor: 'مراجع'
    };
    return labels[this.auth.user()?.roleCode ?? ''] ?? this.auth.user()?.roleCode ?? '';
  });
}
