import { DecimalPipe } from '@angular/common';
import { Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Api } from '../../core/api';

interface DayRow { dayUnix: number; count: number; total: number }
interface Summary { from: string; to: string; count: number; total: number; discount: number; cash: number; card: number; credit: number; cost: number; profit: number; linesWithoutCost: number; costComplete: boolean; byDay: DayRow[] }
interface TopRow { productId: number; name: string; sku: string; quantity: number; revenue: number; cost: number; profit: number; costKnown: boolean }
interface LowStock { threshold: number; low: { productId: number; sku: string; name: string; unit: string; quantity: number }[]; neverStocked: { productId: number; sku: string; name: string; quantity: number }[] }

@Component({
  selector: 'app-reports',
  imports: [FormsModule, DecimalPipe],
  template: `
    <section class="ds-sec">
      <header class="page-head"><h1>التقارير</h1></header>
      @if (error()) { <p class="ds-error">{{ error() }}</p> }
      <div class="grid">
        <div class="tile"><span class="muted">إجمالي المبيعات</span><strong class="num">{{ summary()?.total | number: '1.2-2' }}</strong></div>
        <div class="tile"><span class="muted">عدد الفواتير</span><strong class="num">{{ summary()?.count ?? 0 }}</strong></div>
        <div class="tile"><span class="muted">نقدي</span><strong class="num">{{ summary()?.cash | number: '1.2-2' }}</strong></div>
        <div class="tile"><span class="muted">بطاقة</span><strong class="num">{{ summary()?.card | number: '1.2-2' }}</strong></div>
        <div class="tile"><span class="muted">آجل</span><strong class="num">{{ summary()?.credit | number: '1.2-2' }}</strong></div>
        <div class="tile"><span class="muted">خصومات</span><strong class="num">{{ summary()?.discount | number: '1.2-2' }}</strong></div>
        <div class="tile"><span class="muted">تكلفة المبيعات</span><strong class="num">{{ summary()?.cost | number: '1.2-2' }}</strong></div>
        <div class="tile"><span class="muted">الربح</span><strong class="num">{{ summary()?.profit | number: '1.2-2' }}</strong></div>
      </div>

      @if (!(summary()?.costComplete ?? true)) {
        <p class="muted small">
          {{ summary()?.linesWithoutCost }} بند بيع مسجّل بلا تكلفة، فالربح المعروض أعلى من الحقيقي بمقدارها.
          التكلفة تُحفظ مع كل بند وقت البيع، فما يُباع بعد تحديد التكلفة يظهر بدقة.
        </p>
      }

      <h2>الأكثر مبيعاً</h2>
      <table class="ds-table">
        <thead><tr><th>الصنف</th><th>الكمية</th><th>الإيراد</th><th>التكلفة</th><th>الربح</th></tr></thead>
        <tbody>
          @for (t of top(); track t.productId) {
            <tr>
              <td data-label="الصنف">{{ t.name }} <span class="muted num">· {{ t.sku }}</span></td>
              <td data-label="الكمية" class="num">{{ t.quantity }}</td>
              <td data-label="الإيراد" class="num">{{ t.revenue | number: '1.2-2' }}</td>
              <td data-label="التكلفة" class="num">{{ t.costKnown ? (t.cost | number: '1.2-2') : '—' }}</td>
              <td data-label="الربح" class="num">{{ t.costKnown ? (t.profit | number: '1.2-2') : '—' }}</td>
            </tr>
          } @empty { <tr><td colspan="5" class="muted">لا مبيعات في هذه الفترة.</td></tr> }
        </tbody>
      </table>
      @if ((top()?.length ?? 0) > 0) {
        <p class="muted small">— تعني أن بعض بنود هذا الصنف بيعت قبل تسجيل تكلفته، فالربح غير مكتمل.</p>
      }

      <h2>نواقص المخزون</h2>
      <table class="ds-table">
        <thead><tr><th>الصنف</th><th>المتاح</th></tr></thead>
        <tbody>
          @for (l of low()?.low ?? []; track l.productId) {
            <tr><td data-label="الصنف">{{ l.name }} <span class="muted num">· {{ l.sku }}</span></td><td data-label="المتاح" class="num">{{ l.quantity }}</td></tr>
          } @empty { <tr><td colspan="2" class="muted">لا نواقص.</td></tr> }
        </tbody>
      </table>
      @if ((low()?.neverStocked ?? []).length) {
        <p class="muted small">أصناف مسجّلة ولم تُستلم بعد: {{ (low()?.neverStocked ?? []).length }}</p>
      }
    </section>
  `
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
