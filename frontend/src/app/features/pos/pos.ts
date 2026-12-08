import { DecimalPipe } from '@angular/common';
import { Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Api } from '../../core/api';

interface Resolved { kind: string; value: string; unit: string; quantityInUnit: number; productId: number; sku: string; name: string; price: number; isWeighed: boolean }
interface CartLine { productId: number; name: string; sku: string; quantity: number; unitPrice: number; discount: number }
interface SaleResult { id: number; number: string; subtotal: number; discount: number; total: number; paid: number; change: number; paymentMethod: string }

@Component({
  selector: 'app-pos',
  imports: [FormsModule, DecimalPipe],
  template: `
    <div class="pos">
      <section class="card panel">
        <h1>نقطة البيع</h1>
        @if (error()) { <p class="error">{{ error() }}</p> }
        @if (last()) {
          <div class="receipt">
            <div><strong>تم البيع</strong> · {{ last()!.number }}</div>
            <div class="num">الإجمالي {{ last()!.total | number: '1.2-2' }} · المدفوع {{ last()!.paid | number: '1.2-2' }} · الباقي {{ last()!.change | number: '1.2-2' }}</div>
          </div>
        }
        <form class="scan" (ngSubmit)="scan()">
          <input [(ngModel)]="barcode" name="barcode" placeholder="امسح الباركود ثم Enter" aria-label="باركود" autofocus>
          <button class="btn btn-primary" type="submit" [disabled]="busy()">إضافة</button>
        </form>

        <table>
          <thead><tr><th>الصنف</th><th>الكمية</th><th>السعر</th><th>الإجمالي</th><th></th></tr></thead>
          <tbody>
            @for (l of cart(); track l.productId) {
              <tr>
                <td>{{ l.name }}<span class="muted num"> · {{ l.sku }}</span></td>
                <td><input class="qty num" type="number" step="0.001" [ngModel]="l.quantity" (ngModelChange)="setQty(l.productId, $event)" [name]="'q' + l.productId"></td>
                <td class="num">{{ l.unitPrice | number: '1.2-2' }}</td>
                <td class="num">{{ lineTotal(l) | number: '1.2-2' }}</td>
                <td><button class="btn" type="button" (click)="remove(l.productId)" aria-label="حذف">✕</button></td>
              </tr>
            } @empty {
              <tr><td colspan="5" class="muted">السلة فارغة. امسح صنفاً للبدء.</td></tr>
            }
          </tbody>
        </table>
      </section>

      <aside class="card panel totals">
        <div class="row"><span>المجموع</span><span class="num">{{ subtotal() | number: '1.2-2' }}</span></div>
        <div class="row"><label for="inv">خصم الفاتورة</label><input id="inv" class="num" type="number" step="0.01" [(ngModel)]="invoiceDiscount" name="inv"></div>
        <div class="row big"><span>الإجمالي</span><span class="num">{{ total() | number: '1.2-2' }}</span></div>
        <div class="row"><label for="pm">الدفع</label>
          <select id="pm" [(ngModel)]="paymentMethod" name="pm">
            <option value="Cash">نقدي</option><option value="Card">بطاقة</option><option value="Credit">آجل</option>
          </select>
        </div>
        @if (paymentMethod !== 'Credit') {
          <div class="row"><label for="paid">المدفوع</label><input id="paid" class="num" type="number" step="0.01" [(ngModel)]="paid" name="paid"></div>
          <div class="row"><span>الباقي</span><span class="num">{{ change() | number: '1.2-2' }}</span></div>
        } @else {
          <div class="row"><label for="cust">العميل</label><input id="cust" class="num" type="number" [(ngModel)]="customerId" name="cust" placeholder="رقم العميل"></div>
        }
        <button class="btn btn-primary wide" type="button" [disabled]="busy() || cart().length === 0 || !canPay()" (click)="checkout()">إتمام البيع</button>
        <button class="btn wide" type="button" (click)="clear()" [disabled]="cart().length === 0">إفراغ السلة</button>
        <p class="muted small">الأسعار من بطاقة الصنف. تعديل الكمية مسموح، والسعر ثابت هنا لحماية البيع.</p>
      </aside>
    </div>
  `,
  styles: [`
    .pos { display: grid; grid-template-columns: minmax(0, 1.6fr) minmax(260px, .9fr); gap: 1rem; align-items: start; }
    .panel { padding: 1.25rem; }
    h1 { margin: 0 0 1rem; font-size: 1.3rem; }
    .scan { display: flex; gap: .5rem; margin-bottom: 1rem; }
    .scan input { flex: 1; font-size: 1.05rem; }
    .qty { width: 90px; }
    .receipt { background: var(--brand-soft); border-radius: var(--radius-sm); padding: .6rem .8rem; margin-bottom: 1rem; display: grid; gap: .25rem; }
    .totals { display: grid; gap: .6rem; position: sticky; top: 1rem; }
    .row { display: flex; align-items: center; justify-content: space-between; gap: .5rem; }
    .row.big { font-size: 1.25rem; font-weight: 700; border-top: 1px solid var(--border); padding-top: .6rem; }
    .row input, .row select { max-width: 130px; }
    .wide { width: 100%; }
    .small { font-size: .8rem; margin: 0; }
    @media (max-width: 860px) { .pos { grid-template-columns: 1fr; } .totals { position: static; } }
  `]
})
export class PosPage {
  private api = inject(Api);
  readonly cart = signal<CartLine[]>([]);
  readonly error = signal('');
  readonly busy = signal(false);
  readonly last = signal<SaleResult | null>(null);

  barcode = ''; invoiceDiscount = 0; paid = 0; paymentMethod = 'Cash'; customerId: number | null = null;

  readonly subtotal = computed(() => this.cart().reduce((s, l) => s + this.lineTotal(l), 0));
  readonly total = computed(() => Math.max(0, Math.round((this.subtotal() - Number(this.invoiceDiscount || 0)) * 100) / 100));
  readonly change = computed(() => Math.max(0, Math.round((Number(this.paid || 0) - this.total()) * 100) / 100));
  readonly canPay = computed(() => this.paymentMethod === 'Credit' ? this.customerId !== null : Number(this.paid || 0) >= this.total());

  lineTotal(l: CartLine) { return Math.round((l.unitPrice * l.quantity - l.discount) * 100) / 100; }

  scan() {
    const code = this.barcode.trim();
    if (!code) return;
    this.error.set('');
    this.busy.set(true);
    this.api.get<Resolved>(`/pos/resolve?value=${encodeURIComponent(code)}`).subscribe({
      next: (r) => {
        this.busy.set(false);
        this.barcode = '';
        const existing = this.cart().find((l) => l.productId === r.productId);
        if (existing) {
          this.cart.set(this.cart().map((l) => l.productId === r.productId ? { ...l, quantity: l.quantity + 1 } : l));
        } else {
          this.cart.set([...this.cart(), { productId: r.productId, name: r.name, sku: r.sku, quantity: 1, unitPrice: r.price, discount: 0 }]);
        }
      },
      error: (e) => { this.busy.set(false); this.error.set(e?.status === 404 ? `باركود غير معروف: ${code}` : (e?.error?.detail ?? 'تعذر قراءة الباركود.')); }
    });
  }

  setQty(productId: number, value: number) {
    const q = Number(value);
    if (!(q > 0)) return;
    this.cart.set(this.cart().map((l) => l.productId === productId ? { ...l, quantity: q } : l));
  }

  remove(productId: number) { this.cart.set(this.cart().filter((l) => l.productId !== productId)); }

  clear() { this.cart.set([]); this.invoiceDiscount = 0; this.paid = 0; this.customerId = null; }

  checkout() {
    this.busy.set(true); this.error.set('');
    const body = {
      customerId: this.paymentMethod === 'Credit' ? this.customerId : null,
      paymentMethod: this.paymentMethod,
      paid: this.paymentMethod === 'Credit' ? 0 : Number(this.paid || 0),
      discount: Number(this.invoiceDiscount || 0),
      lines: this.cart().map((l) => ({ barcode: null, productId: l.productId, quantity: l.quantity, unitPrice: l.unitPrice, discount: l.discount }))
    };
    this.api.post<SaleResult>('/sales', body).subscribe({
      next: (r) => { this.busy.set(false); this.last.set(r); this.clear(); },
      error: (e) => { this.busy.set(false); this.error.set(e?.error?.detail ?? e?.error?.title ?? 'تعذر إتمام البيع.'); }
    });
  }
}
