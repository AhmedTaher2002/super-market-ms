import { DecimalPipe } from '@angular/common';
import { Component, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { Api } from '../../core/api';
import { AuthService } from '../../core/auth.service';

interface DayRow { dayUnix: number; count: number; total: number }
interface TopRow { productId: number; name: string; sku: string; quantity: number; revenue: number }
interface DashboardData {
  asOf: string; cairoDate: string;
  today: { total: number; count: number; avgBasket: number; cash: number; card: number; credit: number; yesterdayTotal: number; changeVsYesterdayPct: number | null };
  byDay: DayRow[];
  top5: TopRow[];
  alerts: { lowStockCount: number; lowStockTop5: { productId: number; sku: string; name: string; unit: string; quantity: number }[]; neverStockedCount: number };
}

@Component({
  host: { class: 'page-dashboard' },
  selector: 'app-dashboard',
  imports: [RouterLink, DecimalPipe],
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

    @if (error()) { <p class="ds-error">{{ error() }}</p> }
    @if (data(); as d) {
      <h2 class="sec-h">مبيعات اليوم — {{ d.cairoDate }} (القاهرة)</h2>
      <div class="tiles" data-section="today">
        <section class="tile" data-tile="sales" aria-label="مبيعات اليوم">
          <h2>مبيعات اليوم</h2>
          <p class="big-n num">{{ d.today.total | number: '1.2-2' }} ج.م</p>
          <p class="muted small">{{ d.today.count }} فاتورة · متوسط السلة {{ d.today.avgBasket | number: '1.2-2' }} ج.م</p>
        </section>
        <section class="tile" data-tile="cash" aria-label="نقدي">
          <h2>نقدي</h2>
          <p class="big-n num">{{ d.today.cash | number: '1.2-2' }} ج.م</p>
        </section>
        <section class="tile" data-tile="card" aria-label="بطاقة">
          <h2>بطاقة</h2>
          <p class="big-n num">{{ d.today.card | number: '1.2-2' }} ج.م</p>
        </section>
        <section class="tile" data-tile="credit" aria-label="آجل">
          <h2>آجل</h2>
          <p class="big-n num">{{ d.today.credit | number: '1.2-2' }} ج.م</p>
        </section>
        <section class="tile" data-tile="change" aria-label="مقارنة بأمس">
          <h2>مقارنة بأمس</h2>
          <p class="big-n num">@if (d.today.changeVsYesterdayPct === null) { — } @else { {{ d.today.changeVsYesterdayPct }}% }</p>
          <p class="muted small">أمس {{ d.today.yesterdayTotal | number: '1.2-2' }} ج.م</p>
        </section>
      </div>

      <h2 class="sec-h">آخر 7 أيام</h2>
      <div class="dash-bars">
        @for (row of d.byDay; track row.dayUnix) {
          <div class="dash-bar-col">
            <div class="dash-bar" [style.height.%]="barHeight(row.total, d.byDay)" [title]="row.total"></div>
            <div class="muted small num">{{ row.total | number: '1.0-0' }}</div>
            <div class="muted small">{{ dayLabel(row.dayUnix) }}</div>
          </div>
        } @empty { <p class="muted">لا مبيعات في آخر 7 أيام.</p> }
      </div>

      <h2 class="sec-h">الأكثر مبيعاً</h2>
      <div class="tiles" data-section="top">
        @for (t of d.top5; track t.productId) {
          <a class="tile dash-alert" routerLink="/reports">
            <h2>{{ t.name }}</h2>
            <p class="big-n num">{{ t.revenue | number: '1.2-2' }} ج.م</p>
            <p class="muted small">{{ t.quantity }} وحدة · {{ t.sku }}</p>
          </a>
        } @empty { <p class="muted">لا مبيعات بعد.</p> }
      </div>

      <h2 class="sec-h">تنبيهات</h2>
      <div class="tiles" data-section="alerts">
        <a class="tile dash-alert" routerLink="/stock">
          <h2>نواقص المخزون</h2>
          <p class="big-n num">{{ d.alerts.lowStockCount }}</p>
          <p class="muted small">@for (l of d.alerts.lowStockTop5; track l.productId) { {{ l.name }} ({{ l.quantity }}) · } @empty { لا نواقص. }</p>
        </a>
        <a class="tile dash-alert" routerLink="/stock">
          <h2>أصناف لم تُستلم بعد</h2>
          <p class="big-n num">{{ d.alerts.neverStockedCount }}</p>
          <p class="muted small">أصناف مسجلة بلا رصيد مستلم.</p>
        </a>
      </div>
    }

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
  private api = inject(Api);
  protected readonly auth = inject(AuthService);
  readonly data = signal<DashboardData | null>(null);
  readonly error = signal('');

  constructor() {
    this.api.get<DashboardData>('/reports/dashboard').subscribe({
      next: (d) => this.data.set(d),
      error: (e) => this.error.set(e?.error?.detail ?? 'تعذر تحميل لوحة التحكم.')
    });
  }

  protected barHeight(total: number, rows: DayRow[]): number {
    const max = Math.max(...rows.map((r) => r.total), 1);
    return Math.max(4, Math.round((total / max) * 100));
  }

  protected dayLabel(dayUnix: number): string {
    return new Date(dayUnix * 86400 * 1000).toLocaleDateString('ar-EG', { weekday: 'short', day: 'numeric', month: 'numeric' });
  }

  protected readonly lastLogin = () => {
    const raw = this.auth.user()?.lastLoginAt;
    if (!raw) return '—';
    return new Date(raw).toLocaleString('ar-EG', { dateStyle: 'medium', timeStyle: 'short' });
  };

  protected roleLabel(): string {
    const r = this.auth.user()?.roleCode;
    return r === 'SuperAdmin' ? 'مدير المنصة' : r === 'Owner' ? 'المالك' : r === 'Administrator' ? 'مدير' : r === 'Cashier' ? 'كاشير' : (r ?? '');
  }
}
