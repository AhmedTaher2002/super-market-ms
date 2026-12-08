import { Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Api } from '../../core/api';
import { AuthService } from '../../core/auth.service';

interface StockRow { productId: number; sku: string; name: string; unit: string; quantity: number; lastCost: number; updatedAt: string }
interface MovementRow { id: number; productId: number; kind: string; quantityDelta: number; quantityAfter: number; reference?: string | null; note?: string | null; createdBy?: string | null; createdAt: string }
interface ProductRow { id: number; sku: string; name: string }

const KINDS: Record<string, string> = { Receipt: 'استلام', Sale: 'بيع', Adjustment: 'تسوية' };

@Component({
  selector: 'app-stock',
  imports: [FormsModule],
  template: `
    <section class="card panel">
      <header>
        <h1>المخزون</h1>
        <span class="muted num">{{ rows().length }} صنف</span>
      </header>
      @if (error()) { <p class="error">{{ error() }}</p> }
      @if (notice()) { <p class="notice">{{ notice() }}</p> }

      <form class="search" (ngSubmit)="load()">
        <input [(ngModel)]="q" name="q" placeholder="ابحث بالاسم أو الرمز…" aria-label="بحث">
        <button class="btn" type="submit">بحث</button>
      </form>

      <table>
        <thead><tr><th>الرمز</th><th>الصنف</th><th>المتاح</th><th>آخر تكلفة</th><th>الحركة</th></tr></thead>
        <tbody>
          @for (s of rows(); track s.productId) {
            <tr>
              <td class="num">{{ s.sku }}</td>
              <td>{{ s.name }}</td>
              <td class="num">{{ s.quantity }}</td>
              <td class="num">{{ s.lastCost }}</td>
              <td><button class="btn" type="button" (click)="showMovements(s.productId)">السجل</button></td>
            </tr>
          } @empty { <tr><td colspan="5" class="muted">لا يوجد رصيد بعد.</td></tr> }
        </tbody>
      </table>

      @if (canAdjust()) {
        <h2>تسوية مخزون</h2>
        <p class="muted small">التسوية تُسجَّل باسمك وسببها، ولا يمكن أن تجعل الرصيد سالباً.</p>
        <div class="form">
          <div class="field"><label for="pd">الصنف</label>
            <select id="pd" [(ngModel)]="adjustProductId" name="pd">
              <option [ngValue]="null">اختر صنفاً</option>
              @for (p of products(); track p.id) { <option [ngValue]="p.id">{{ p.name }} · {{ p.sku }}</option> }
            </select>
          </div>
          <div class="field"><label for="cnt">الكمية المعدودة</label><input id="cnt" class="num" type="number" step="0.001" [(ngModel)]="counted" name="cnt"></div>
          <div class="field"><label for="rsn">السبب</label><input id="rsn" [(ngModel)]="reason" name="rsn" placeholder="جرد، تلف، فرق…"></div>
          <button class="btn btn-primary" type="button" [disabled]="busy() || !adjustProductId || !reason" (click)="adjust()">تسجيل التسوية</button>
        </div>
      }

      @if (movements().length) {
        <h2>حركة الصنف</h2>
        <table>
          <thead><tr><th>النوع</th><th>الفرق</th><th>الرصيد بعدها</th><th>المرجع</th><th>السبب</th><th>بواسطة</th></tr></thead>
          <tbody>
            @for (m of movements(); track m.id) {
              <tr>
                <td>{{ kindLabel(m.kind) }}</td>
                <td class="num">{{ m.quantityDelta }}</td>
                <td class="num">{{ m.quantityAfter }}</td>
                <td class="num">{{ m.reference || '—' }}</td>
                <td>{{ m.note || '—' }}</td>
                <td>{{ m.createdBy || '—' }}</td>
              </tr>
            }
          </tbody>
        </table>
      }
    </section>
  `,
  styles: [`
    .panel { padding: 1.5rem; }
    header { display: flex; align-items: baseline; justify-content: space-between; }
    h1 { margin: 0; font-size: 1.3rem; }
    h2 { margin: 1.5rem 0 .5rem; font-size: 1.05rem; }
    .search { display: flex; gap: .5rem; margin: 1rem 0; }
    .search input { flex: 1; }
    .form { display: grid; grid-template-columns: repeat(auto-fit, minmax(170px, 1fr)); gap: .75rem; align-items: end; margin-top: .75rem; }
    .form .field { margin: 0; }
    .small { font-size: .8rem; margin: .25rem 0 0; }
  `]
})
export class StockPage {
  private api = inject(Api);
  private auth = inject(AuthService);
  readonly rows = signal<StockRow[]>([]);
  readonly movements = signal<MovementRow[]>([]);
  readonly products = signal<ProductRow[]>([]);
  readonly error = signal('');
  readonly notice = signal('');
  readonly busy = signal(false);

  q = ''; adjustProductId: number | null = null; counted: number | null = null; reason = '';

  constructor() { this.load(); }

  canAdjust() { return ['SuperAdmin', 'Owner', 'Administrator'].includes(this.auth.user()?.roleCode ?? ''); }
  kindLabel(k: string) { return KINDS[k] ?? k; }

  load() {
    const term = this.q ? `&q=${encodeURIComponent(this.q)}` : '';
    this.api.get<StockRow[]>(`/stock?take=200${term}`).subscribe({
      next: (d) => this.rows.set(d),
      error: (e) => this.error.set(e?.error?.detail ?? 'تعذر تحميل المخزون.')
    });
    this.api.get<{ rows: ProductRow[] }>('/products?size=200').subscribe({ next: (d) => this.products.set(d.rows), error: () => {} });
  }

  showMovements(productId: number) {
    this.api.get<MovementRow[]>(`/stock/movements?productId=${productId}`).subscribe({
      next: (d) => this.movements.set(d),
      error: (e) => this.error.set(e?.error?.detail ?? 'تعذر تحميل الحركة.')
    });
  }

  adjust() {
    if (!this.adjustProductId || !this.reason.trim()) return;
    this.busy.set(true); this.error.set(''); this.notice.set('');
    this.api.post<{ quantity: number; delta: number }>('/stock/adjust', {
      productId: this.adjustProductId, countedQuantity: this.counted === null ? null : Number(this.counted), delta: null, reason: this.reason
    }).subscribe({
      next: (r) => {
        this.busy.set(false);
        this.notice.set(`تم تسجيل التسوية. الرصيد الآن ${r.quantity}.`);
        this.reason = ''; this.counted = null; this.adjustProductId = null;
        this.load();
      },
      error: (e) => { this.busy.set(false); this.error.set(e?.error?.detail ?? e?.error?.title ?? 'تعذر تسجيل التسوية.'); }
    });
  }
}
