import { Component, computed, inject } from '@angular/core';
import { RouterLink } from '@angular/router';
import { AuthService } from '../../core/auth.service';

@Component({
  host: { class: 'page-dashboard' },
  selector: 'app-dashboard',
  imports: [RouterLink],
  template: `
    <div class="hero-banner">
      <h1 class="hero-h">لوحة التحكم</h1>
      <p class="period-range">مرحباً {{ auth.user()?.fullName }} — نظرة سريعة على السوق اليوم.</p>
    </div>

    <div class="qa-tiles" style="--cd:5">
      <a class="qa-tile" style="--c:#0f5f4e" routerLink="/pos"><i class="fa-solid fa-cash-register" aria-hidden="true"></i>نقطة البيع</a>
      <a class="qa-tile" style="--c:#c58a1a" routerLink="/purchasing"><i class="fa-solid fa-truck-ramp-box" aria-hidden="true"></i>المشتريات</a>
      <a class="qa-tile" style="--c:#0f766e" routerLink="/stock"><i class="fa-solid fa-boxes-stacked" aria-hidden="true"></i>المخزون</a>
      <a class="qa-tile" style="--c:#1e4e8c" routerLink="/catalog/products"><i class="fa-solid fa-barcode" aria-hidden="true"></i>المنتجات</a>
      <a class="qa-tile" style="--c:#6d28d9" routerLink="/reports"><i class="fa-solid fa-chart-column" aria-hidden="true"></i>التقارير</a>
    </div>

    <h2 class="sec-h">حسابك</h2>
    <div class="tiles" data-section="account">
      <section class="tile" data-tile="val" aria-label="الدور">
        <h2>الدور</h2>
        <p class="big-n">{{ roleLabel() }}</p>
      </section>
      <section class="tile" data-tile="avg" aria-label="الصلاحيات">
        <h2>الصلاحيات الممنوحة</h2>
        <p class="big-n">{{ auth.permissions().length }}</p>
      </section>
      @if (auth.licence(); as licence) {
        <section class="tile" data-tile="month" aria-label="المقاعد">
          <h2>المقاعد المستخدمة</h2>
          <p class="big-n">{{ licence.activeUsers }} / {{ licence.seats }}</p>
        </section>
      }
      <section class="tile" data-tile="sales" aria-label="آخر دخول">
        <h2>آخر دخول</h2>
        <p class="big-n">{{ lastLogin() }}</p>
      </section>
    </div>
  `,
})
export class DashboardPage {
  protected readonly auth = inject(AuthService);

  protected readonly lastLogin = computed(() => {
    const raw = this.auth.user()?.lastLoginAt;
    if (!raw) return '—';
    return new Date(raw).toLocaleString('ar-EG', { dateStyle: 'medium', timeStyle: 'short' });
  });

  protected roleLabel(): string {
    const r = this.auth.user()?.roleCode;
    return r === 'SuperAdmin' ? 'مدير المنصة' : r === 'Owner' ? 'المالك' : r === 'Administrator' ? 'مدير' : r === 'Cashier' ? 'كاشير' : (r ?? '');
  }
}
