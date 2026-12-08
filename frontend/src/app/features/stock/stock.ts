import { Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Api } from '../../core/api';
import { AuthService } from '../../core/auth.service';

interface StockRow { productId: number; sku: string; name: string; unit: string; quantity: number; lastCost: number; updatedAt: string }
interface MovementRow { id: number; productId: number; kind: string; quantityDelta: number; quantityAfter: number; reference?: string | null; note?: string | null; createdBy?: string | null; createdAt: string }
interface ProductRow { id: number; sku: string; name: string }
interface CategoryRow { id: number; name: string }

const UNITS = [['piece', 'قطعة'], ['kg', 'كيلو'], ['gram', 'جرام'], ['liter', 'لتر'], ['pack', 'باكت']] as const;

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

      <div class="pos-wh">
        <label for="swh">المستودع</label>
        <select id="swh" [(ngModel)]="warehouseId" name="swh" (ngModelChange)="load()" aria-label="المستودع">
          @for (w of warehouses(); track w.id) { <option [ngValue]="w.id">{{ w.name }}</option> }
        </select>
      </div>

      <form class="search-inline" (ngSubmit)="load()">
        <input [(ngModel)]="q" name="q" placeholder="ابحث بالاسم أو الرمز…" aria-label="بحث">
        <button class="go" type="submit" aria-label="بحث"><i class="fa-solid fa-magnifying-glass"></i></button>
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

      @if (nothingFound()) {
        <div class="ds-card inline-create">
          <p class="muted small">لا يوجد صنف مطابق لـ «{{ q }}».</p>
          @if (similar().length) {
            <p class="small">أصناف مشابهة موجودة بالفعل، اختر واحداً بدل إنشاء صنف مكرر:</p>
            <ul class="similar">
              @for (s of similar(); track s.id) {
                <li><span>{{ s.name }} · {{ s.sku }}</span>
                  <button class="ds-btn ds-secondary" type="button" (click)="pick(s.id)">اختيار</button></li>
              }
            </ul>
          }
          @if (!showCreate()) {
            <button class="ds-btn ds-primary" type="button" (click)="startCreate()">إضافة صنف جديد</button>
          } @else {
            <div class="ds-fields">
              <div class="ds-field"><label for="nb">الباركود</label>
                <input id="nb" [(ngModel)]="newBarcode" name="nb" placeholder="امسح الباركود أو اكتبه"></div>
              <div class="ds-field"><label for="nn">الاسم</label><input id="nn" [(ngModel)]="newName" name="nn" required></div>
              <div class="ds-field"><label for="nu">الوحدة</label>
                <select id="nu" [(ngModel)]="newUnit" name="nu">
                  @for (u of units; track u[0]) { <option [value]="u[0]">{{ u[1] }}</option> }
                </select></div>
              <div class="ds-field"><label for="nc">القسم</label>
                <select id="nc" [(ngModel)]="newCategoryId" name="nc">
                  <option [ngValue]="null">بدون قسم</option>
                  @for (c of categories(); track c.id) { <option [ngValue]="c.id">{{ c.name }}</option> }
                </select></div>
            </div>
            <div class="inline">
              <button class="ds-btn ds-primary" type="button" [disabled]="creating() || !newName.trim()" (click)="createAndPick()">إضافة واختيار</button>
              <button class="ds-btn ds-secondary" type="button" (click)="showCreate.set(false)">إلغاء</button>
            </div>
          }
        </div>
      }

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

  readonly units = UNITS;
  readonly categories = signal<CategoryRow[]>([]);
  readonly similar = signal<ProductRow[]>([]);
  readonly showCreate = signal(false);
  readonly creating = signal(false);

  readonly warehouses = signal<{ id: number; name: string; isDefault: boolean }[]>([]);
  warehouseId = 0;

  q = ''; adjustProductId: number | null = null; counted: number | null = null; reason = '';
  newName = ''; newBarcode = ''; newUnit = 'piece'; newCategoryId: number | null = null;

  constructor() {
    this.api.get<{ id: number; name: string; isDefault: boolean }[]>('/warehouses').subscribe({
      next: (d) => {
        this.warehouses.set(d);
        const def = d.find((w) => w.isDefault) ?? d[0];
        if (def) this.warehouseId = def.id;
        this.load();
      },
      error: () => this.load()
    });
    this.api.get<CategoryRow[]>('/categories').subscribe({ next: (d) => this.categories.set(d), error: () => {} });
  }

  private looksLikeBarcode(v: string) { return /^\d{8,14}$/.test(v.trim()); }

  startCreate() {
    this.error.set('');
    const term = this.q.trim();
    this.newBarcode = this.looksLikeBarcode(term) ? term : '';
    this.newName = this.looksLikeBarcode(term) ? '' : term;
    this.newUnit = 'piece'; this.newCategoryId = null;
    this.showCreate.set(true);
  }

  pick(id: number) {
    this.adjustProductId = id;
    this.showCreate.set(false);
    this.notice.set('تم اختيار الصنف. اكتب الكمية المعدودة.');
    setTimeout(() => (document.getElementById('cnt') as HTMLInputElement | null)?.focus(), 50);
  }

  createAndPick() {
    const name = this.newName.trim();
    if (!name) return;
    this.creating.set(true); this.error.set(''); this.notice.set('');
    const code = this.newBarcode.trim();
    const generated = () => `P-${Date.now().toString().slice(-6)}`;
    const create = (sku: string, retry: boolean) => {
      this.api.post<{ id: number }>('/products', {
        sku, name, categoryId: this.newCategoryId, unit: this.newUnit,
        basePrice: 0, cost: 0, isWeighed: false, tareWeightGrams: null
      }).subscribe({
        next: (created) => {
          const select = () => { this.creating.set(false); this.pick(created.id); this.load(); };
          if (code) {
            this.api.post(`/products/${created.id}/barcodes`, { value: code, unit: this.newUnit, quantityInUnit: 1 })
              .subscribe({ next: select, error: (e) => { this.creating.set(false); this.pick(created.id); this.error.set(e?.error?.detail ?? 'أضيف الصنف لكن تعذر ربط الباركود.'); } });
          } else select();
        },
        error: (e) => {
          // A code used as an SKU can already be taken by another product; fall back to a free code
          // rather than leaving him stuck on the stock screen.
          if (retry && e?.status === 409) { create(generated(), false); return; }
          this.creating.set(false); this.error.set(e?.error?.detail ?? e?.error?.title ?? 'تعذر إضافة الصنف.');
        }
      });
    };
    const finish = () => create(code || generated(), code.length > 0);
    if (code) {
      this.api.get<{ productId: number; name: string; sku: string }>(`/pos/resolve?value=${encodeURIComponent(code)}`).subscribe({
        next: (r) => { this.creating.set(false); this.error.set(`هذا الباركود مسجل بالفعل للصنف «${r.name}» (${r.sku}). اختره بدل إنشاء صنف جديد.`); this.pick(r.productId); },
        error: () => finish()
      });
    } else finish();
  }

  nothingFound() { return this.q.trim().length > 0 && this.rows().length === 0; }

  canAdjust() { return ['SuperAdmin', 'Owner', 'Administrator'].includes(this.auth.user()?.roleCode ?? ''); }
  kindLabel(k: string) { return KINDS[k] ?? k; }

  load() {
    const term = this.q ? `&q=${encodeURIComponent(this.q)}` : '';
    const wh = this.warehouseId ? `&warehouseId=${this.warehouseId}` : '';
    this.api.get<StockRow[]>(`/stock?take=200${term}${wh}`).subscribe({
      next: (d) => this.rows.set(d),
      error: (e) => this.error.set(e?.error?.detail ?? 'تعذر تحميل المخزون.')
    });
    this.api.get<{ rows: ProductRow[] }>('/products?size=200').subscribe({ next: (d) => this.products.set(d.rows), error: () => {} });
    if (this.q.trim().length >= 3) {
      const loose = this.q.trim().slice(0, Math.max(3, Math.ceil(this.q.trim().length / 2)));
      this.api.get<{ rows: ProductRow[] }>(`/products?size=5&q=${encodeURIComponent(loose)}`).subscribe({
        next: (d) => this.similar.set(this.rows().length === 0 ? d.rows.slice(0, 5) : []),
        error: () => this.similar.set([])
      });
    } else this.similar.set([]);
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
      productId: this.adjustProductId, countedQuantity: this.counted === null ? null : Number(this.counted), delta: null, reason: this.reason,
      warehouseId: this.warehouseId || null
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
