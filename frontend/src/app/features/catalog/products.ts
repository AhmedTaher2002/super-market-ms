import { DecimalPipe } from '@angular/common';
import { Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Api } from '../../core/api';
import { AuthService } from '../../core/auth.service';

interface ProductRow { id: number; sku: string; name: string; categoryId?: number | null; unit: string; basePrice: number; cost: number; isWeighed: boolean }
interface ProductsResponse { total: number; unpriced: number; page: number; size: number; rows: ProductRow[] }
interface CategoryRow { id: number; name: string }

const UNITS = [['piece', 'قطعة'], ['kg', 'كيلو'], ['gram', 'جرام'], ['liter', 'لتر'], ['pack', 'باكت']] as const;

@Component({
  selector: 'app-products',
  imports: [FormsModule, DecimalPipe],
  template: `
    <section class="ds-sec">
      <header class="page-head">
        <h1>المنتجات</h1>
        <span class="muted num">{{ data()?.total ?? 0 }} منتج</span>
        @if ((data()?.unpriced ?? 0) > 0) {
          <span class="pill pill-open num">{{ data()?.unpriced }} بلا سعر</span>
        }
        @if (canLoad()) {
          <button class="ds-btn ds-secondary" type="button" [disabled]="busy()" (click)="loadCatalogue()">
            تحميل الكتالوج الافتراضي
          </button>
          <button class="ds-btn ds-secondary" type="button" [disabled]="busy()" (click)="repairNames()">
            إصلاح أسماء الكتالوج
          </button>
        }
      </header>
      @if (error()) { <p class="ds-error">{{ error() }}</p> }
      @if (notice()) { <p class="notice">{{ notice() }}</p> }

      <form class="search-inline" (ngSubmit)="search()">
        <input [(ngModel)]="q" name="q" placeholder="ابحث بالاسم أو الرمز…" aria-label="بحث">
        <button class="go" type="submit" aria-label="بحث"><i class="fa-solid fa-magnifying-glass"></i></button>
      </form>

      <div class="filters" role="group" aria-label="تصفية حسب السعر">
        <button type="button" class="ds-btn" [class.ds-primary]="priceFilter() === 'all'" [class.ds-secondary]="priceFilter() !== 'all'" (click)="setFilter('all')">الكل</button>
        <button type="button" class="ds-btn" [class.ds-primary]="priceFilter() === 'unpriced'" [class.ds-secondary]="priceFilter() !== 'unpriced'" (click)="setFilter('unpriced')">بلا سعر</button>
        <button type="button" class="ds-btn" [class.ds-primary]="priceFilter() === 'priced'" [class.ds-secondary]="priceFilter() !== 'priced'" (click)="setFilter('priced')">مسعّرة</button>
      </div>

      <table class="ds-table">
        <thead><tr><th>الرمز</th><th>الاسم</th><th>الوحدة</th><th>سعر البيع</th><th>التكلفة</th><th>باركود</th></tr></thead>
        <tbody>
          @for (p of data()?.rows ?? []; track p.id) {
            <tr>
              <td data-label="الرمز" class="num">{{ p.sku }}</td>
              <td data-label="الاسم">{{ p.name }}</td>
              <td data-label="الوحدة">{{ unitLabel(p.unit) }}{{ p.isWeighed ? ' (ميزان)' : '' }}</td>
              <td data-label="سعر البيع" class="num">
                @if (p.basePrice > 0) {
                  {{ p.basePrice | number: '1.2-2' }}
                } @else {
                  <div class="price-set">
                    <span class="pill pill-open">بلا سعر</span>
                    <div class="inline">
                      <input type="number" step="0.01" min="0" [(ngModel)]="priceFor[p.id]" [name]="'pr' + p.id" placeholder="السعر" aria-label="سعر البيع">
                      <button class="ds-btn ds-secondary" type="button" (click)="savePrice(p.id)">حفظ</button>
                    </div>
                  </div>
                }
              </td>
              <td data-label="التكلفة" class="num">{{ p.cost | number: '1.2-2' }}</td>
              <td data-label="باركود">
                <div class="inline">
                  <input [(ngModel)]="barcodeFor[p.id]" [name]="'bc' + p.id" placeholder="امسح الباركود" aria-label="باركود">
                  <button class="ds-btn ds-secondary" type="button" (click)="addBarcode(p.id)">إضافة</button>
                </div>
              </td>
            </tr>
          } @empty {
            <tr><td colspan="6" class="muted">لا توجد منتجات بعد.</td></tr>
          }
        </tbody>
      </table>

      @if ((data()?.total ?? 0) > (data()?.size ?? 50)) {
        <div class="pager">
          <button class="ds-btn ds-secondary" type="button" [disabled]="page() <= 1" (click)="go(page() - 1)">السابق</button>
          <span class="num">صفحة {{ page() }}</span>
          <button class="ds-btn ds-secondary" type="button" (click)="go(page() + 1)">التالي</button>
        </div>
      }

      <h2>إضافة منتج</h2>
      <form class="ds-card ds-fields" (ngSubmit)="create()">
        <div class="ds-field"><label for="sku">الرمز</label><input id="sku" [(ngModel)]="sku" name="sku" required></div>
        <div class="ds-field"><label for="nm">الاسم</label><input id="nm" [(ngModel)]="name" name="nm" required></div>
        <div class="ds-field"><label for="ct">القسم</label>
          <select id="ct" [(ngModel)]="categoryId" name="ct">
            <option [ngValue]="null">بدون قسم</option>
            @for (c of categories(); track c.id) { <option [ngValue]="c.id">{{ c.name }}</option> }
          </select>
        </div>
        <div class="ds-field"><label for="un">الوحدة</label>
          <select id="un" [(ngModel)]="unit" name="un">
            @for (u of units; track u[0]) { <option [value]="u[0]">{{ u[1] }}</option> }
          </select>
        </div>
        <div class="ds-field"><label for="pr">سعر البيع</label><input id="pr" type="number" step="0.01" [(ngModel)]="basePrice" name="pr"></div>
        <div class="ds-field"><label for="cs">التكلفة</label><input id="cs" type="number" step="0.01" [(ngModel)]="cost" name="cs"></div>
        <div class="field check"><label><input type="checkbox" [(ngModel)]="isWeighed" name="wg"> منتج ميزان</label></div>
        <button class="ds-btn ds-primary" type="submit" [disabled]="busy() || !sku || !name">إضافة</button>
      </form>
    </section>
  `
})
export class ProductsPage {
  private api = inject(Api);
  private auth = inject(AuthService);
  readonly canLoad = computed(() => this.auth.isSuperAdmin() || this.auth.isOwner() || this.auth.can('products.import'));
  readonly units = UNITS;
  readonly data = signal<ProductsResponse | null>(null);
  readonly categories = signal<CategoryRow[]>([]);
  readonly error = signal('');
  readonly notice = signal('');
  readonly busy = signal(false);
  readonly page = signal(1);
  readonly priceFilter = signal<'all' | 'unpriced' | 'priced'>('all');

  q = ''; barcodeFor: Record<number, string> = {}; priceFor: Record<number, number | null> = {};
  sku = ''; name = ''; categoryId: number | null = null; unit = 'piece'; basePrice = 0; cost = 0; isWeighed = false;

  constructor() { this.load(); this.loadCategories(); }

  unitLabel(u: string) { return UNITS.find((x) => x[0] === u)?.[1] ?? u; }

  load() {
    const term = this.q ? `&q=${encodeURIComponent(this.q)}` : '';
    const filter = this.priceFilter() === 'all' ? '' : `&price=${this.priceFilter()}`;
    this.api.get<ProductsResponse>(`/products?page=${this.page()}${term}${filter}`).subscribe({
      next: (d) => this.data.set(d),
      error: (e) => this.error.set(e?.error?.detail ?? 'تعذر تحميل المنتجات.')
    });
  }

  setFilter(f: 'all' | 'unpriced' | 'priced') { this.priceFilter.set(f); this.page.set(1); this.load(); }

  savePrice(productId: number) {
    const value = Number(this.priceFor[productId]);
    if (!Number.isFinite(value) || value <= 0) { this.error.set('اكتب سعراً أكبر من صفر.'); return; }
    this.error.set(''); this.notice.set('');
    this.api.patch(`/products/${productId}`, { basePrice: value }).subscribe({
      next: () => { this.priceFor[productId] = null; this.notice.set('تم تحديد السعر.'); this.load(); },
      error: (e) => this.error.set(e?.error?.detail ?? e?.error?.title ?? 'تعذر تحديد السعر.')
    });
  }

  loadCategories() {
    this.api.get<CategoryRow[]>('/categories').subscribe({ next: (d) => this.categories.set(d), error: () => {} });
  }

  search() { this.page.set(1); this.load(); }
  go(p: number) { this.page.set(p); this.load(); }

  create() {
    this.busy.set(true); this.error.set(''); this.notice.set('');
    this.api.post<{ id: number }>('/products', {
      sku: this.sku, name: this.name, categoryId: this.categoryId, unit: this.unit,
      basePrice: Number(this.basePrice), cost: Number(this.cost), isWeighed: this.isWeighed, tareWeightGrams: null
    }).subscribe({
      next: () => { this.busy.set(false); this.notice.set('تمت إضافة المنتج.'); this.sku = ''; this.name = ''; this.basePrice = 0; this.cost = 0; this.isWeighed = false; this.load(); },
      error: (e) => { this.busy.set(false); this.error.set(e?.error?.detail ?? e?.error?.title ?? 'تعذر إضافة المنتج.'); }
    });
  }

  repairNames() {
    if (!confirm('سيتم تحديث أسماء أصناف الكتالوج فقط، بدون تغيير الأسعار أو الأقسام أو الأرصدة. هل تريد المتابعة؟')) return;
    this.busy.set(true); this.error.set(''); this.notice.set('');
    this.api.post<{ message: string }>('/catalog/default/names', {}).subscribe({
      next: (r) => { this.busy.set(false); this.notice.set(r.message); this.load(); this.loadCategories(); },
      error: (e) => { this.busy.set(false); this.error.set(e?.error?.detail ?? e?.error?.title ?? 'تعذر إصلاح الأسماء.'); }
    });
  }

  loadCatalogue() {
    if (!confirm('سيتم إضافة منتجات الكتالوج الافتراضي غير الموجودة عندك. المنتجات التي لديك لن تتغير. هل تريد المتابعة؟')) return;
    this.busy.set(true); this.error.set(''); this.notice.set('');
    this.api.post<{ added: number; skipped: number; message: string }>('/catalog/default', {}).subscribe({
      next: (r) => { this.busy.set(false); this.notice.set(r.message); this.load(); this.loadCategories(); },
      error: (e) => { this.busy.set(false); this.error.set(e?.error?.detail ?? e?.error?.title ?? 'تعذر تحميل الكتالوج الافتراضي.'); }
    });
  }

  addBarcode(productId: number) {
    const value = (this.barcodeFor[productId] ?? '').trim();
    if (!value) return;
    this.error.set(''); this.notice.set('');
    this.api.post(`/products/${productId}/barcodes`, { value, unit: 'piece', quantityInUnit: 1 }).subscribe({
      next: () => { this.barcodeFor[productId] = ''; this.notice.set(`تم ربط الباركود ${value}.`); },
      error: (e) => this.error.set(e?.error?.detail ?? e?.error?.title ?? 'تعذر إضافة الباركود.')
    });
  }
}
