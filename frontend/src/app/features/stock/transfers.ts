import { Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Api } from '../../core/api';
import { AuthService } from '../../core/auth.service';

interface WarehouseRow { id: number; code: string; name: string; isDefault: boolean; isActive: boolean }
interface ProductRow { id: number; sku: string; name: string; unit: string }
interface StockRow { productId: number; sku: string; name: string; unit: string; quantity: number }
interface TransferRow {
  id: number; number: string; note?: string | null; createdAt: string; createdBy?: string | null;
  lineCount: number; totalQuantity: number; fromWarehouse: string; toWarehouse: string;
}
interface Line { productId: number; sku: string; name: string; unit: string; quantity: number }

/** Moving stock between the shop's warehouses. It posts immediately: the source loses the quantity and the
 * destination gains it in the same transaction, each side with its own ledger row. No approval step - it is one shop. */
@Component({
  selector: 'app-transfers',
  imports: [FormsModule],
  template: `
    <section class="ds-sec">
      <header class="page-head">
        <h1>التحويل بين المستودعات</h1>
        <span class="muted num">{{ rows().length }} تحويل</span>
      </header>
      @if (error()) { <p class="ds-error">{{ error() }}</p> }
      @if (notice()) { <p class="notice">{{ notice() }}</p> }

      @if (canTransfer()) {
        <div class="ds-card ds-fields">
          <div class="ds-field"><label for="fw">من مستودع</label>
            <select id="fw" [(ngModel)]="fromId" name="fw" (ngModelChange)="loadSourceStock()">
              @for (w of warehouses(); track w.id) { <option [ngValue]="w.id">{{ w.name }}{{ w.isDefault ? ' (افتراضي)' : '' }}</option> }
            </select>
          </div>
          <div class="ds-field"><label for="tw">إلى مستودع</label>
            <select id="tw" [(ngModel)]="toId" name="tw">
              @for (w of warehouses(); track w.id) { <option [ngValue]="w.id">{{ w.name }}</option> }
            </select>
          </div>
          <div class="ds-field"><label for="nt">ملاحظة</label><input id="nt" [(ngModel)]="note" name="nt" placeholder="سبب التحويل (اختياري)"></div>
        </div>

        <form class="search-inline" (ngSubmit)="searchProducts()">
          <input [(ngModel)]="q" name="q" placeholder="ابحث عن صنف لإضافته…" aria-label="بحث عن صنف">
          <button class="go" type="submit" aria-label="بحث"><i class="fa-solid fa-magnifying-glass"></i></button>
        </form>
        @if (results().length) {
          <ul class="similar">
            @for (p of results(); track p.id) {
              <li><span>{{ p.name }} · {{ p.sku }}</span>
                <button class="ds-btn ds-secondary" type="button" (click)="addLine(p)">إضافة</button></li>
            }
          </ul>
        }

        @if (lines().length) {
          <table class="ds-table">
            <thead><tr><th>الصنف</th><th>الكمية</th><th>المتاح في المصدر</th><th></th></tr></thead>
            <tbody>
              @for (l of lines(); track l.productId) {
                <tr>
                  <td data-label="الصنف">{{ l.name }} <span class="muted num">· {{ l.sku }}</span></td>
                  <td data-label="الكمية"><input type="number" min="0.001" step="0.001" [(ngModel)]="l.quantity" [name]="'q' + l.productId"></td>
                  <td data-label="المتاح في المصدر" class="num">{{ available(l.productId) }}</td>
                  <td data-label=""><button class="ds-btn ds-secondary" type="button" (click)="remove(l.productId)">حذف</button></td>
                </tr>
              }
            </tbody>
          </table>
          <button class="ds-btn ds-primary" type="button" [disabled]="busy() || fromId === toId" (click)="post()">تنفيذ التحويل</button>
          @if (fromId === toId) { <p class="muted small">اختر مستودعين مختلفين.</p> }
        }
      }

      <h2>آخر التحويلات</h2>
      <table class="ds-table">
        <thead><tr><th>الرقم</th><th>من</th><th>إلى</th><th>الأصناف</th><th>الكمية</th><th>بواسطة</th><th>التاريخ</th></tr></thead>
        <tbody>
          @for (t of rows(); track t.id) {
            <tr>
              <td data-label="الرقم" class="num">{{ t.number }}</td>
              <td data-label="من">{{ t.fromWarehouse }}</td>
              <td data-label="إلى">{{ t.toWarehouse }}</td>
              <td data-label="الأصناف" class="num">{{ t.lineCount }}</td>
              <td data-label="الكمية" class="num">{{ t.totalQuantity }}</td>
              <td data-label="بواسطة">{{ t.createdBy }}</td>
              <td data-label="التاريخ" class="num">{{ when(t.createdAt) }}</td>
            </tr>
          } @empty { <tr><td colspan="7" class="muted">لا توجد تحويلات بعد.</td></tr> }
        </tbody>
      </table>
    </section>
  `
})
export class TransfersPage {
  private api = inject(Api);
  private auth = inject(AuthService);
  readonly canTransfer = computed(() => this.auth.isSuperAdmin() || this.auth.isOwner() || this.auth.can('transfers.create'));
  readonly warehouses = signal<WarehouseRow[]>([]);
  readonly rows = signal<TransferRow[]>([]);
  readonly results = signal<ProductRow[]>([]);
  readonly lines = signal<Line[]>([]);
  readonly sourceStock = signal<StockRow[]>([]);
  readonly error = signal('');
  readonly notice = signal('');
  readonly busy = signal(false);

  q = ''; note = ''; fromId = 0; toId = 0;

  constructor() { this.loadWarehouses(); this.load(); }

  loadWarehouses() {
    this.api.get<WarehouseRow[]>('/warehouses').subscribe({
      next: (d) => {
        this.warehouses.set(d);
        const def = d.find((w) => w.isDefault) ?? d[0];
        if (def) { this.fromId = def.id; this.toId = d.find((w) => w.id !== def.id)?.id ?? def.id; }
        this.loadSourceStock();
      },
      error: (e) => this.error.set(e?.error?.detail ?? 'تعذر تحميل المستودعات.')
    });
  }

  load() {
    this.api.get<TransferRow[]>('/transfers').subscribe({
      next: (d) => this.rows.set(d),
      error: (e) => this.error.set(e?.error?.detail ?? 'تعذر تحميل التحويلات.')
    });
  }

  loadSourceStock() {
    if (!this.fromId) return;
    this.api.get<StockRow[]>(`/stock?warehouseId=${this.fromId}&take=500`).subscribe({
      next: (d) => this.sourceStock.set(d), error: () => this.sourceStock.set([])
    });
  }

  /** Local date and time, short: the ledger line, not a timestamp dump. */
  when(iso: string) {
    const d = new Date(iso);
    const pad = (n: number) => String(n).padStart(2, '0');
    return `${d.getFullYear()}-${pad(d.getMonth() + 1)}-${pad(d.getDate())} ${pad(d.getHours())}:${pad(d.getMinutes())}`;
  }

  available(productId: number) {
    const row = this.sourceStock().find((s) => s.productId === productId);
    return row ? row.quantity : 0;
  }

  searchProducts() {
    const term = this.q.trim();
    if (!term) return;
    this.api.get<{ rows: ProductRow[] }>(`/products?size=20&q=${encodeURIComponent(term)}`).subscribe({
      next: (d) => this.results.set(d.rows ?? []),
      error: (e) => this.error.set(e?.error?.detail ?? 'تعذر البحث.')
    });
  }

  addLine(p: ProductRow) {
    if (!this.lines().some((l) => l.productId === p.id)) {
      this.lines.set([...this.lines(), { productId: p.id, sku: p.sku, name: p.name, unit: p.unit, quantity: 1 }]);
    }
    this.results.set([]); this.q = '';
  }

  remove(productId: number) { this.lines.set(this.lines().filter((l) => l.productId !== productId)); }

  post() {
    if (this.fromId === this.toId) return;
    this.busy.set(true); this.error.set(''); this.notice.set('');
    this.api.post<{ number: string }>('/transfers', {
      fromWarehouseId: this.fromId, toWarehouseId: this.toId, note: this.note || null,
      lines: this.lines().map((l) => ({ productId: l.productId, quantity: Number(l.quantity) }))
    }).subscribe({
      next: (r) => {
        this.busy.set(false); this.lines.set([]); this.note = '';
        this.notice.set(`تم التحويل ${r.number}.`);
        this.load(); this.loadSourceStock();
      },
      error: (e) => { this.busy.set(false); this.error.set(e?.error?.detail ?? e?.error?.title ?? 'تعذر تنفيذ التحويل.'); }
    });
  }
}
