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
    <section class="ds-sec">
      <header class="page-head">
        <h1>المخزون</h1>
        <span class="muted num">{{ rows().length }} صنف</span>
      </header>
      @if (error()) { <p class="ds-error">{{ error() }}</p> }
      @if (notice()) { <p class="notice">{{ notice() }}</p> }

      <form class="search" (ngSubmit)="load()">
        <input [(ngModel)]="q" name="q" placeholder="ابحث بالاسم أو الرمز…" aria-label="بحث">
        <button class="ds-btn ds-secondary" type="submit">بحث</button>
      </form>

      <table class="ds-table">
        <thead><tr><th>الرمز</th><th>الصنف</th><th>المتاح</th><th>آخر تكلفة</th><th>الحركة</th></tr></thead>
        <tbody>
          @for (s of rows(); track s.productId) {
            <tr>
              <td data-label="الرمز" class="num">{{ s.sku }}</td>
              <td data-label="الصنف">{{ s.name }}</td>
              <td data-label="المتاح" class="num">{{ s.quantity }}</td>
              <td data-label="آخر تكلفة" class="num">{{ s.lastCost }}</td>
              <td data-label="الحركة"><button class="ds-btn ds-secondary" type="button" (click)="showMovements(s.productId)">السجل</button></td>
            </tr>
          } @empty { <tr><td colspan="5" class="muted">لا يوجد رصيد بعد.</td></tr> }
        </tbody>
      </table>

      @if (canAdjust()) {
        <h2>تسوية مخزون</h2>
        <p class="muted small">التسوية تُسجَّل باسمك وسببها، ولا يمكن أن تجعل الرصيد سالباً.</p>
        <div class="form">
          <div class="ds-field"><label for="pd">الصنف</label>
            <select id="pd" [(ngModel)]="adjustProductId" name="pd">
              <option [ngValue]="null">اختر صنفاً</option>
              @for (p of products(); track p.id) { <option [ngValue]="p.id">{{ p.name }} · {{ p.sku }}</option> }
            </select>
          </div>
          <div class="ds-field"><label for="cnt">الكمية المعدودة</label><input id="cnt" class="num" type="number" step="0.001" [(ngModel)]="counted" name="cnt"></div>
          <div class="ds-field"><label for="rsn">السبب</label><input id="rsn" [(ngModel)]="reason" name="rsn" placeholder="جرد، تلف، فرق…"></div>
          <button class="ds-btn ds-primary" type="button" [disabled]="busy() || !adjustProductId || !reason" (click)="adjust()">تسجيل التسوية</button>
        </div>
      }

      @if (movements().length) {
        <h2>حركة الصنف</h2>
        <table class="ds-table">
          <thead><tr><th>النوع</th><th>الفرق</th><th>الرصيد بعدها</th><th>المرجع</th><th>السبب</th><th>بواسطة</th></tr></thead>
          <tbody>
            @for (m of movements(); track m.id) {
              <tr>
                <td data-label="النوع">{{ kindLabel(m.kind) }}</td>
                <td data-label="الفرق" class="num">{{ m.quantityDelta }}</td>
                <td data-label="الرصيد بعدها" class="num">{{ m.quantityAfter }}</td>
                <td data-label="المرجع" class="num">{{ m.reference || '—' }}</td>
                <td data-label="السبب">{{ m.note || '—' }}</td>
                <td data-label="بواسطة">{{ m.createdBy || '—' }}</td>
              </tr>
            }
          </tbody>
        </table>
      }
    </section>
  `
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
