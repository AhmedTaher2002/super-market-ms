import { DecimalPipe } from '@angular/common';
import { Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Api } from '../../core/api';

interface DayRow { dayUnix: number; count: number; total: number }
interface Summary { from: string; to: string; count: number; total: number; discount: number; cash: number; card: number; credit: number; byDay: DayRow[] }
interface TopRow { productId: number; name: string; sku: string; quantity: number; revenue: number }
interface LowStock { threshold: number; low: { productId: number; sku: string; name: string; unit: string; quantity: number }[]; neverStocked: { productId: number; sku: string; name: string; quantity: number }[] }

@Component({
  selector: 'app-reports',
  imports: [FormsModule, DecimalPipe],
  template: `
    <section class="card panel">
      <header><h1>التقارير</h1></header>
      @if (error()) { <p class="error">{{ error() }}</p> }
      <div class="grid">
        <div class="tile"><span class="muted">إجمالي المبيعات</span><strong class="num">{{ summary()?.total | number: '1.2-2' }}</strong></div>
        <div class="tile"><span class="muted">عدد الفواتير</span><strong class="num">{{ summary()?.count ?? 0 }}</strong></div>
        <div class="tile"><span class="muted">نقدي</span><strong class="num">{{ summary()?.cash | number: '1.2-2' }}</strong></div>
        <div class="tile"><span class="muted">بطاقة</span><strong class="num">{{ summary()?.card | number: '1.2-2' }}</strong></div>
        <div class="tile"><span class="muted">آجل</span><strong class="num">{{ summary()?.credit | number: '1.2-2' }}</strong></div>
        <div class="tile"><span class="muted">خصومات</span><strong class="num">{{ summary()?.discount | number: '1.2-2' }}</strong></div>
      </div>

      <h2>الأكثر مبيعاً</h2>
      <table>
        <thead><tr><th>الصنف</th><th>الكمية</th><th>الإيراد</th></tr></thead>
        <tbody>
          @for (t of top(); track t.productId) {
            <tr><td>{{ t.name }} <span class="muted num">· {{ t.sku }}</span></td><td class="num">{{ t.quantity }}</td><td class="num">{{ t.revenue | number: '1.2-2' }}</td></tr>
          } @empty { <tr><td colspan="3" class="muted">لا مبيعات في هذه الفترة.</td></tr> }
        </tbody>
      </table>

      <h2>نواقص المخزون</h2>
      <table>
        <thead><tr><th>الصنف</th><th>المتاح</th></tr></thead>
        <tbody>
          @for (l of low()?.low ?? []; track l.productId) {
            <tr><td>{{ l.name }} <span class="muted num">· {{ l.sku }}</span></td><td class="num">{{ l.quantity }}</td></tr>
          } @empty { <tr><td colspan="2" class="muted">لا نواقص.</td></tr> }
        </tbody>
      </table>
      @if ((low()?.neverStocked ?? []).length) {
        <p class="muted small">أصناف مسجّلة ولم تُستلم بعد: {{ (low()?.neverStocked ?? []).length }}</p>
      }
    </section>
  `,
  styles: [`
    .panel { padding: 1.5rem; }
    h1 { margin: 0; font-size: 1.3rem; }
    h2 { margin: 1.5rem 0 .75rem; font-size: 1.05rem; }
    .grid { display: grid; grid-template-columns: repeat(auto-fit, minmax(150px, 1fr)); gap: .75rem; margin-top: 1rem; }
    .tile { display: grid; gap: .25rem; padding: .75rem; border: 1px solid var(--border); border-radius: var(--radius-sm); }
    .tile strong { font-size: 1.15rem; }
    .small { font-size: .8rem; }
  `]
})
export class ReportsPage {
  private api = inject(Api);
  readonly summary = signal<Summary | null>(null);
  readonly top = signal<TopRow[]>([]);
  readonly low = signal<LowStock | null>(null);
  readonly error = signal('');

  constructor() { this.load(); }

  load() {
    this.api.get<Summary>('/reports/sales-summary').subscribe({ next: (d) => this.summary.set(d), error: (e) => this.error.set(e?.error?.detail ?? 'تعذر تحميل التقرير.') });
    this.api.get<TopRow[]>('/reports/top-products').subscribe({ next: (d) => this.top.set(d), error: () => {} });
    this.api.get<LowStock>('/reports/low-stock').subscribe({ next: (d) => this.low.set(d), error: () => {} });
  }
}
