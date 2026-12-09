import { DecimalPipe } from '@angular/common';
import { Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Api } from '../../core/api';

interface DayRow { dayUnix: number; count: number; total: number }
interface Summary { from: string; to: string; count: number; total: number; discount: number; cash: number; card: number; credit: number; cost: number; profit: number; linesWithoutCost: number; costComplete: boolean; byDay: DayRow[] }
interface TopRow { productId: number; name: string; sku: string; quantity: number; revenue: number; cost: number; profit: number; costKnown: boolean }
interface LowStock { threshold: number; low: { productId: number; sku: string; name: string; unit: string; quantity: number }[]; neverStocked: { productId: number; sku: string; name: string; quantity: number }[] }
interface Warehouse { id: number; name: string; isDefault: boolean }

type Preset = 'today' | 'yesterday' | 'last7' | 'month' | 'custom';

@Component({
  selector: 'app-reports',
  imports: [FormsModule, DecimalPipe],
  template: `
    <section class="ds-sec">
      <header class="page-head"><h1>التقارير</h1></header>
      @if (error()) { <p class="ds-error">{{ error() }}</p> }

      <div class="filter-bar" role="group" aria-label="فلاتر التقارير">
        <label>الفترة
          <select [(ngModel)]="preset" name="preset" (ngModelChange)="applyPreset()">
            <option value="today">اليوم</option>
            <option value="yesterday">أمس</option>
            <option value="last7">آخر 7 أيام</option>
            <option value="month">هذا الشهر</option>
            <option value="custom">مخصص</option>
          </select>
        </label>
        @if (preset === 'custom') {
          <label>من <input type="date" [(ngModel)]="fromDate" name="fromDate" (ngModelChange)="load()"></label>
          <label>إلى <input type="date" [(ngModel)]="toDate" name="toDate" (ngModelChange)="load()"></label>
        }
        <label>الفرع
          <select [(ngModel)]="warehouseId" name="warehouse" (ngModelChange)="load()">
            <option [ngValue]="0">كل الفروع</option>
            @for (w of warehouses(); track w.id) { <option [ngValue]="w.id">{{ w.name }}</option> }
          </select>
        </label>
        <label>الكاشير
          <input type="text" [(ngModel)]="cashier" name="cashier" placeholder="اسم الكاشير" (ngModelChange)="load()">
        </label>
        <button class="ds-btn ds-secondary" type="button" (click)="exportCsv()" [disabled]="!summary()">تصدير CSV</button>
      </div>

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
  readonly warehouses = signal<Warehouse[]>([]);

  preset: Preset = 'today';
  fromDate = '';
  toDate = '';
  warehouseId = 0;
  cashier = '';

  constructor() {
    this.applyPreset();
    this.api.get<Warehouse[]>('/warehouses').subscribe({ next: (d) => this.warehouses.set(d), error: () => {} });
    this.api.get<LowStock>('/reports/low-stock').subscribe({ next: (d) => this.low.set(d), error: () => {} });
  }

  /** Offset of Africa/Cairo from UTC at a given instant, in ms (handles DST changes). */
  private cairoOffsetMs(at: Date): number {
    const parts = new Intl.DateTimeFormat('en-US', { timeZone: 'Africa/Cairo', hour12: false, year: 'numeric', month: '2-digit', day: '2-digit', hour: '2-digit', minute: '2-digit', second: '2-digit' }).formatToParts(at);
    const get = (t: string) => Number(parts.find((p) => p.type === t)?.value ?? 0);
    const asUtc = Date.UTC(get('year'), get('month') - 1, get('day'), get('hour') % 24, get('minute'), get('second'));
    return asUtc - at.getTime();
  }

  /** Cairo day boundaries as UTC ISO strings, so "Today" means today in Africa/Cairo, not UTC. */
  private cairoDayRange(date: Date): [string, string] {
    const dateStr = new Intl.DateTimeFormat('en-CA', { timeZone: 'Africa/Cairo', year: 'numeric', month: '2-digit', day: '2-digit' }).format(date);
    const [y, m, d] = dateStr.split('-').map(Number);
    let startUtc = new Date(Date.UTC(y, m - 1, d) - this.cairoOffsetMs(new Date(Date.UTC(y, m - 1, d))));
    startUtc = new Date(startUtc.getTime() - this.cairoOffsetMs(startUtc) + this.cairoOffsetMs(new Date(Date.UTC(y, m - 1, d))));
    const endUtc = new Date(startUtc.getTime() + 24 * 3600 * 1000 - 1000);
    return [startUtc.toISOString(), endUtc.toISOString()];
  }

  /** A "YYYY-MM-DD" date input means that whole Cairo day. */
  private cairoDateToRange(dateStr: string, endOfDay: boolean): string {
    const [y, m, d] = dateStr.split('-').map(Number);
    const guess = new Date(Date.UTC(y, m - 1, d));
    const startUtc = new Date(guess.getTime() - this.cairoOffsetMs(guess));
    return new Date(startUtc.getTime() + (endOfDay ? 24 * 3600 * 1000 - 1000 : 0)).toISOString();
  }

  applyPreset() {
    const now = new Date();
    if (this.preset === 'today') {
      [this.fromDate, this.toDate] = this.cairoDayRange(now);
    } else if (this.preset === 'yesterday') {
      const y = new Date(now); y.setDate(y.getDate() - 1);
      [this.fromDate, this.toDate] = this.cairoDayRange(y);
    } else if (this.preset === 'last7') {
      const start = new Date(now); start.setDate(start.getDate() - 6);
      [this.fromDate] = this.cairoDayRange(start);
      [, this.toDate] = this.cairoDayRange(now);
    } else if (this.preset === 'month') {
      const first = new Date(now.getFullYear(), now.getMonth(), 1);
      [this.fromDate] = this.cairoDayRange(first);
      [, this.toDate] = this.cairoDayRange(now);
    }
    // 'custom' keeps the dates the user picked; coming from a preset, start from today.
    if (this.preset === 'custom' && !/^\d{4}-\d{2}-\d{2}$/.test(this.fromDate)) {
      const today = new Intl.DateTimeFormat('en-CA', { timeZone: 'Africa/Cairo', year: 'numeric', month: '2-digit', day: '2-digit' }).format(now);
      this.fromDate = today;
      this.toDate = today;
    }
    this.load();
  }

  private params(): Record<string, string | number> {
    const p: Record<string, string | number> = {};
    if (this.fromDate) p['from'] = /^\d{4}-\d{2}-\d{2}$/.test(this.fromDate) ? this.cairoDateToRange(this.fromDate, false) : this.fromDate;
    if (this.toDate) p['to'] = /^\d{4}-\d{2}-\d{2}$/.test(this.toDate) ? this.cairoDateToRange(this.toDate, true) : this.toDate;
    if (this.warehouseId) p['warehouseId'] = this.warehouseId;
    if (this.cashier.trim()) p['cashier'] = this.cashier.trim();
    return p;
  }

  load() {
    const params = this.params();
    this.api.get<Summary>('/reports/sales-summary', params).subscribe({ next: (d) => this.summary.set(d), error: (e) => this.error.set(e?.error?.detail ?? 'تعذر تحميل التقرير.') });
    this.api.get<TopRow[]>('/reports/top-products', params).subscribe({ next: (d) => this.top.set(d), error: () => {} });
  }

  exportCsv() {
    const s = this.summary();
    if (!s) return;
    const esc = (v: string | number) => `"${String(v).replaceAll('"', '""')}"`;
    const lines = [
      'sales-summary',
      `from,${esc(s.from)},to,${esc(s.to)},count,${s.count},total,${s.total},cash,${s.cash},card,${s.card},credit,${s.credit},discount,${s.discount},cost,${s.cost},profit,${s.profit}`,
      '',
      'top-products',
      'name,sku,quantity,revenue,cost,profit',
      ...this.top().map((t) => [esc(t.name), esc(t.sku), t.quantity, t.revenue, t.cost, t.profit].join(','))
    ];
    const blob = new Blob(['\uFEFF' + lines.join('\n')], { type: 'text/csv;charset=utf-8' });
    const a = document.createElement('a');
    a.href = URL.createObjectURL(blob);
    a.download = `sales-report-${this.fromDate.slice(0, 10)}-to-${this.toDate.slice(0, 10)}.csv`;
    a.click();
    URL.revokeObjectURL(a.href);
  }
}
