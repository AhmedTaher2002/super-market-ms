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
      <section class="ds-sec">
        <h1>نقطة البيع</h1>
        <div class="pos-wh">
          <label for="wh">المستودع</label>
          <select id="wh" [(ngModel)]="warehouseId" name="wh" aria-label="المستودع">
            @for (w of warehouses(); track w.id) { <option [ngValue]="w.id">{{ w.name }}</option> }
          </select>
          <select id="till" [(ngModel)]="tillId" name="till" aria-label="الخزنة" (ngModelChange)="pickTill()">
            @if (!openTillId()) { <option [ngValue]="0">بدون خزنة</option> }
            @for (t of tills(); track t.id) { <option [ngValue]="t.id">{{ t.name }}</option> }
          </select>
        </div>
        @if (error()) { <p class="ds-error">{{ error() }}</p> }
        @if (last()) {
          <div class="receipt">
            <div><strong>تم البيع</strong> · {{ last()!.number }}</div>
            <div class="num">الإجمالي {{ last()!.total | number: '1.2-2' }} · المدفوع {{ last()!.paid | number: '1.2-2' }} · الباقي {{ last()!.change | number: '1.2-2' }}</div>
          </div>
        }
        <form class="scan" (ngSubmit)="scan()">
          <input [(ngModel)]="barcode" name="barcode" placeholder="امسح الباركود ثم Enter" aria-label="باركود" autofocus>
          <button class="ds-btn ds-primary" type="submit" [disabled]="busy()">إضافة</button>
        </form>

        <table class="ds-table">
          <thead><tr><th>الصنف</th><th>الكمية</th><th>السعر</th><th>الإجمالي</th><th></th></tr></thead>
          <tbody>
            @for (l of cart(); track l.productId) {
              <tr>
                <td data-label="الصنف">{{ l.name }}<span class="muted num"> · {{ l.sku }}</span></td>
                <td data-label="الكمية"><input class="qty num" type="number" step="0.001" [ngModel]="l.quantity" (ngModelChange)="setQty(l.productId, $event)" [name]="'q' + l.productId"></td>
                <td data-label="السعر" class="num">{{ l.unitPrice | number: '1.2-2' }}</td>
                <td data-label="الإجمالي" class="num">{{ lineTotal(l) | number: '1.2-2' }}</td>
                <td data-label=""><button class="ds-btn ds-secondary" type="button" (click)="remove(l.productId)" aria-label="حذف">✕</button></td>
              </tr>
            } @empty {
              <tr><td colspan="5" class="muted">السلة فارغة. امسح صنفاً للبدء.</td></tr>
            }
          </tbody>
        </table>
      </section>

      <aside class="ds-card totals">
        <div class="row"><span>المجموع</span><span class="num">{{ subtotal() | number: '1.2-2' }}</span></div>
        <div class="row"><label for="inv">خصم الفاتورة</label><input id="inv" class="num" type="number" step="0.01" [ngModel]="invoiceDiscount()" (ngModelChange)="invoiceDiscount.set($event ?? 0)" name="inv"></div>
        <div class="row big"><span>الإجمالي</span><span class="num">{{ total() | number: '1.2-2' }}</span></div>
        <div class="row"><label for="pm">الدفع</label>
          <select id="pm" [ngModel]="paymentMethod()" (ngModelChange)="paymentMethod.set($event)" name="pm">
            <option value="Cash">نقدي</option><option value="Card">بطاقة</option><option value="Credit">آجل</option>
          </select>
        </div>
        @if (paymentMethod() !== 'Credit') {
          <div class="row"><label for="paid">المدفوع</label><input id="paid" class="num" type="number" step="0.01" [ngModel]="paid()" (ngModelChange)="paid.set($event ?? 0)" name="paid"></div>
          <div class="row"><span>الباقي</span><span class="num">{{ change() | number: '1.2-2' }}</span></div>
        } @else {
          <div class="row"><label for="cust">العميل</label><input id="cust" class="num" type="number" [ngModel]="customerId()" (ngModelChange)="customerId.set($event)" name="cust" placeholder="رقم العميل"></div>
        }
        <button class="ds-btn ds-primary wide" type="button" [disabled]="busy() || cart().length === 0 || !canPay()" (click)="checkout()">إتمام البيع</button>
        <button class="ds-btn ds-secondary wide" type="button" (click)="clear()" [disabled]="cart().length === 0">إفراغ السلة</button>
        <p class="muted small">الأسعار من بطاقة الصنف. تعديل الكمية مسموح، والسعر ثابت هنا لحماية البيع.</p>
      </aside>
    </div>
  `
})
export class PosPage {
  private api = inject(Api);
  readonly cart = signal<CartLine[]>([]);
  readonly error = signal('');
  readonly busy = signal(false);
  readonly last = signal<SaleResult | null>(null);

  barcode = '';
  // The money fields are signals, not plain properties. A computed() only recomputes when a signal it read changes,
  // so a plain `paid` left the checkout button disabled after the cashier typed the amount.
  readonly invoiceDiscount = signal(0);
  readonly paid = signal(0);
  readonly paymentMethod = signal('Cash');
  readonly customerId = signal<number | null>(null);

  readonly warehouses = signal<{ id: number; name: string; isDefault: boolean }[]>([]);
  warehouseId = 0;
  readonly tills = signal<{ id: number; name: string; openShift: { id: number } | null }[]>([]);
  /** The drawer that has a shift open right now, if any. While one is open the POS cannot sell without a till. */
  readonly openTillId = computed(() => this.tills().find((t) => t.openShift)?.id ?? 0);
  tillId = 0;

  constructor() {
    // The drawer this device is. It is remembered per device, so the cashier picks it once, not on every sale.
    this.api.get<{ id: number; name: string; openShift: { id: number } | null }[]>('/tills').subscribe({
      next: (d) => {
        this.tills.set(d);
        const saved = Number(localStorage.getItem('sm.till') || 0);
        // A till with an open shift is the drawer this sale belongs in, so it wins over the device's memory.
        // Only when no shift is open anywhere does the cashier fall back to the remembered till or none.
        const open = d.find((t) => t.openShift);
        if (open) {
          this.tillId = open.id;
          localStorage.setItem('sm.till', String(open.id));
        } else if (saved && d.some((t) => t.id === saved)) {
          this.tillId = saved;
        }
      },
      error: () => this.tills.set([])
    });
    // The till sells from the default warehouse unless the cashier picks another one for this sale.
    this.api.get<{ id: number; name: string; isDefault: boolean }[]>('/warehouses').subscribe({
      next: (d) => {
        this.warehouses.set(d);
        const def = d.find((w) => w.isDefault) ?? d[0];
        if (def) this.warehouseId = def.id;
      },
      error: () => {}
    });
  }

  readonly subtotal = computed(() => this.cart().reduce((s, l) => s + this.lineTotal(l), 0));
  readonly total = computed(() => Math.max(0, Math.round((this.subtotal() - Number(this.invoiceDiscount() || 0)) * 100) / 100));
  readonly change = computed(() => Math.max(0, Math.round((Number(this.paid() || 0) - this.total()) * 100) / 100));
  readonly canPay = computed(() => this.paymentMethod() === 'Credit' ? this.customerId() !== null : Number(this.paid() || 0) >= this.total());

  pickTill() { localStorage.setItem('sm.till', String(this.tillId || 0)); }

  lineTotal(l: CartLine) { return Math.round((l.unitPrice * l.quantity - l.discount) * 100) / 100; }

  scan() {
    const code = this.barcode.trim();
    if (!code) return;
    this.error.set('');
    this.busy.set(true);
    this.api.get<Resolved>(`/pos/resolve?value=${encodeURIComponent(code)}`).subscribe({
      next: (r) => {
        this.busy.set(false);
        if (!(r.price > 0)) {
          this.barcode = '';
          this.error.set(`الصنف «${r.name}» بلا سعر بيع، ولا يمكن إضافته للفاتورة قبل تحديد سعره. حدّد السعر من شاشة المنتجات.`);
          return;
        }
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

  clear() { this.cart.set([]); this.invoiceDiscount.set(0); this.paid.set(0); this.customerId.set(null); }

  checkout() {
    this.busy.set(true); this.error.set('');
    const body = {
      customerId: this.paymentMethod() === 'Credit' ? this.customerId() : null,
      paymentMethod: this.paymentMethod(),
      paid: this.paymentMethod() === 'Credit' ? 0 : Number(this.paid() || 0),
      discount: Number(this.invoiceDiscount() || 0),
      warehouseId: this.warehouseId || null,
      tillId: this.tillId || null,
      lines: this.cart().map((l) => ({ barcode: null, productId: l.productId, quantity: l.quantity, unitPrice: l.unitPrice, discount: l.discount }))
    };
    this.api.post<SaleResult>('/sales', body).subscribe({
      next: (r) => { this.busy.set(false); this.last.set(r); this.clear(); },
      error: (e) => { this.busy.set(false); this.error.set(e?.error?.detail ?? e?.error?.title ?? 'تعذر إتمام البيع.'); }
    });
  }
}
