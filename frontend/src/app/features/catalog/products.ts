import { DecimalPipe } from '@angular/common';
import { Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Api } from '../../core/api';

interface ProductRow { id: number; sku: string; name: string; categoryId?: number | null; unit: string; basePrice: number; cost: number; isWeighed: boolean }
interface ProductsResponse { total: number; page: number; size: number; rows: ProductRow[] }
interface CategoryRow { id: number; name: string }

const UNITS = [['piece', 'قطعة'], ['kg', 'كيلو'], ['gram', 'جرام'], ['liter', 'لتر'], ['pack', 'باكت']] as const;

@Component({
  selector: 'app-products',
  imports: [FormsModule, DecimalPipe],
  template: `
    <section class="card panel">
      <header>
        <h1>المنتجات</h1>
        <span class="muted num">{{ data()?.total ?? 0 }} منتج</span>
      </header>
      @if (error()) { <p class="error">{{ error() }}</p> }
      @if (notice()) { <p class="notice">{{ notice() }}</p> }

      <form class="search" (ngSubmit)="search()">
        <input [(ngModel)]="q" name="q" placeholder="ابحث بالاسم أو الرمز…" aria-label="بحث">
        <button class="btn" type="submit">بحث</button>
      </form>

      <table>
        <thead><tr><th>الرمز</th><th>الاسم</th><th>الوحدة</th><th>سعر البيع</th><th>التكلفة</th><th>باركود</th></tr></thead>
        <tbody>
          @for (p of data()?.rows ?? []; track p.id) {
            <tr>
              <td class="num">{{ p.sku }}</td>
              <td>{{ p.name }}</td>
              <td>{{ unitLabel(p.unit) }}{{ p.isWeighed ? ' (ميزان)' : '' }}</td>
              <td class="num">{{ p.basePrice | number: '1.2-2' }}</td>
              <td class="num">{{ p.cost | number: '1.2-2' }}</td>
              <td>
                <div class="inline">
                  <input [(ngModel)]="barcodeFor[p.id]" [name]="'bc' + p.id" placeholder="امسح الباركود" aria-label="باركود">
                  <button class="btn" type="button" (click)="addBarcode(p.id)">إضافة</button>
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
          <button class="btn" type="button" [disabled]="page() <= 1" (click)="go(page() - 1)">السابق</button>
          <span class="num">صفحة {{ page() }}</span>
          <button class="btn" type="button" (click)="go(page() + 1)">التالي</button>
        </div>
      }

      <h2>إضافة منتج</h2>
      <form class="form" (ngSubmit)="create()">
        <div class="field"><label for="sku">الرمز</label><input id="sku" [(ngModel)]="sku" name="sku" required></div>
        <div class="field"><label for="nm">الاسم</label><input id="nm" [(ngModel)]="name" name="nm" required></div>
        <div class="field"><label for="ct">القسم</label>
          <select id="ct" [(ngModel)]="categoryId" name="ct">
            <option [ngValue]="null">بدون قسم</option>
            @for (c of categories(); track c.id) { <option [ngValue]="c.id">{{ c.name }}</option> }
          </select>
        </div>
        <div class="field"><label for="un">الوحدة</label>
          <select id="un" [(ngModel)]="unit" name="un">
            @for (u of units; track u[0]) { <option [value]="u[0]">{{ u[1] }}</option> }
          </select>
        </div>
        <div class="field"><label for="pr">سعر البيع</label><input id="pr" type="number" step="0.01" [(ngModel)]="basePrice" name="pr"></div>
        <div class="field"><label for="cs">التكلفة</label><input id="cs" type="number" step="0.01" [(ngModel)]="cost" name="cs"></div>
        <div class="field check"><label><input type="checkbox" [(ngModel)]="isWeighed" name="wg"> منتج ميزان</label></div>
        <button class="btn btn-primary" type="submit" [disabled]="busy() || !sku || !name">إضافة</button>
      </form>
    </section>
  `,
  styles: [`
    .panel { padding: 1.5rem; }
    header { display: flex; align-items: baseline; justify-content: space-between; gap: 1rem; flex-wrap: wrap; }
    h1 { margin: 0; font-size: 1.3rem; }
    h2 { margin: 1.5rem 0 .75rem; font-size: 1.05rem; }
    .search { display: flex; gap: .5rem; margin: 1rem 0; }
    .search input { flex: 1; }
    .form { display: grid; grid-template-columns: repeat(auto-fit, minmax(160px, 1fr)); gap: .75rem; align-items: end; }
    .form .field { margin: 0; }
    .inline { display: flex; gap: .35rem; }
    .inline input { min-width: 130px; }
    .pager { display: flex; gap: .75rem; align-items: center; margin-top: .75rem; }
    .check { align-self: center; }
  `]
})
export class ProductsPage {
  private api = inject(Api);
  readonly units = UNITS;
  readonly data = signal<ProductsResponse | null>(null);
  readonly categories = signal<CategoryRow[]>([]);
  readonly error = signal('');
  readonly notice = signal('');
  readonly busy = signal(false);
  readonly page = signal(1);

  q = ''; barcodeFor: Record<number, string> = {};
  sku = ''; name = ''; categoryId: number | null = null; unit = 'piece'; basePrice = 0; cost = 0; isWeighed = false;

  constructor() { this.load(); this.loadCategories(); }

  unitLabel(u: string) { return UNITS.find((x) => x[0] === u)?.[1] ?? u; }

  load() {
    const term = this.q ? `&q=${encodeURIComponent(this.q)}` : '';
    this.api.get<ProductsResponse>(`/products?page=${this.page()}${term}`).subscribe({
      next: (d) => this.data.set(d),
      error: (e) => this.error.set(e?.error?.detail ?? 'تعذر تحميل المنتجات.')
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
