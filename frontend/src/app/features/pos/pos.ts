import { DecimalPipe } from '@angular/common';
import { Component, computed, ElementRef, inject, OnDestroy, signal, viewChild } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Api } from '../../core/api';

interface Resolved { kind: string; value: string; unit: string; quantityInUnit: number; productId: number; sku: string; name: string; price: number; isWeighed: boolean }
interface CartLine { productId: number; name: string; sku: string; quantity: number; unitPrice: number; discount: number }
interface SaleResult { id: number; number: string; subtotal: number; discount: number; total: number; paid: number; change: number; paymentMethod: string }
interface QueuedSale { clientSaleId: string; body: unknown; queuedAt: string }

const CACHE_KEY = 'sm.posCache.v1';
const QUEUE_KEY = 'sm.offlineQueue.v1';

@Component({
  selector: 'app-pos',
  imports: [FormsModule, DecimalPipe],
  template: `
    <div class="pos">
      <section class="ds-sec">
        <h1>نقطة البيع</h1>
        @if (!online()) {
          <p class="offline-banner" role="status">دون اتصال — البيع النقدي فقط يُحفظ في الطابور، والبطاقة/الآجل متوقفان حتى عودة الاتصال.</p>
        } @else if (queued().length > 0) {
          <p class="offline-banner" role="status">{{ queued().length }} بيع في الطابور — ستُزامَن عند عودة الاتصال.</p>
        }
        @if (syncNotice()) { <p class="notice">{{ syncNotice() }}</p> }
        <div class="pos-wh">
          <label for="wh">المستودع</label>
          <select id="wh" [(ngModel)]="warehouseId" name="wh" aria-label="المستودع">
            @for (w of warehouses(); track w.id) { <option [ngValue]="w.id">{{ w.name }}</option> }
          </select>
          <select id="till" [(ngModel)]="tillId" name="till" aria-label="الخزنة" (ngModelChange)="pickTill()">
            <option [ngValue]="0">بدون خزنة</option>
            @for (t of tills(); track t.id) { <option [ngValue]="t.id">{{ t.name }}</option> }
          </select>
        </div>
        @if (error()) { <p class="ds-error">{{ error() }}</p> }
        @if (last()) {
          <div class="sale-success" role="status">
            <div class="sale-success-title">✅ تم البيع</div>
            <div>فاتورة {{ last()!.number }}</div>
            <div class="num">الإجمالي {{ last()!.total | number: '1.2-2' }} ج.م · المدفوع {{ last()!.paid | number: '1.2-2' }} ج.م</div>
            @if (last()!.paymentMethod === 'Cash') {
              <div class="sale-change num">الباقي {{ last()!.change | number: '1.2-2' }} ج.م</div>
            } @else if (last()!.paymentMethod === 'Card') {
              <div>تم الدفع بالبطاقة — لا باقي.</div>
            } @else {
              <div>بيع آجل — يُحصَّل لاحقاً.</div>
            }
            <div class="sale-actions">
              <button class="ds-btn ds-primary" type="button" (click)="printReceipt()">طباعة الإيصال</button>
              <button class="ds-btn ds-secondary" type="button" (click)="newSale()">بيع جديد</button>
            </div>
          </div>
          <div class="receipt">
            <div><strong>تم البيع</strong> · {{ last()!.number }}</div>
            <div class="num">الإجمالي {{ last()!.total | number: '1.2-2' }} · المدفوع {{ last()!.paid | number: '1.2-2' }} · الباقي {{ last()!.change | number: '1.2-2' }}</div>
          </div>
        }
        <form class="scan" (ngSubmit)="scan()">
          <input #barcodeInput [(ngModel)]="barcode" name="barcode" placeholder="امسح الباركود ثم Enter" aria-label="باركود" autofocus>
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
        <button class="ds-btn ds-primary wide" type="button" [disabled]="busy() || cart().length === 0 || !canPay() || (!online() && paymentMethod !== 'Cash')" (click)="checkout()">إتمام البيع</button>
        <button class="ds-btn ds-secondary wide" type="button" (click)="clear()" [disabled]="cart().length === 0">إفراغ السلة</button>
        <p class="muted small">الأسعار من بطاقة الصنف. تعديل الكمية مسموح، والسعر ثابت هنا لحماية البيع.</p>
        @if (!online()) { <p class="muted small">دون اتصال: البيع النقدي يُحفظ في الطابور ويُزامَن عند عودة الاتصال، دون تكرار.</p> }
      </aside>
    </div>
  `
})
export class PosPage implements OnDestroy {
  private api = inject(Api);
  private barcodeInput = viewChild<ElementRef<HTMLInputElement>>('barcodeInput');
  readonly cart = signal<CartLine[]>([]);
  readonly error = signal('');
  readonly busy = signal(false);
  readonly last = signal<SaleResult | null>(null);
  readonly online = signal(typeof navigator !== 'undefined' ? navigator.onLine : true);
  readonly queued = signal<QueuedSale[]>(this.loadQueue());
  readonly syncNotice = signal('');

  barcode = ''; invoiceDiscount = 0; paid = 0; paymentMethod = 'Cash'; customerId: number | null = null;

  readonly warehouses = signal<{ id: number; name: string; isDefault: boolean }[]>([]);
  warehouseId = 0;
  readonly tills = signal<{ id: number; name: string; openShift: { id: number } | null }[]>([]);
  tillId = 0;

  private onOnline = () => { this.online.set(true); this.flushQueue(); };
  private onOffline = () => { this.online.set(false); };

  constructor() {
    window.addEventListener('online', this.onOnline);
    window.addEventListener('offline', this.onOffline);
    // The drawer this device is. It is remembered per device, so the cashier picks it once, not on every sale.
    this.api.get<{ id: number; name: string; openShift: { id: number } | null }[]>('/tills').subscribe({
      next: (d) => {
        this.tills.set(d);
        const saved = Number(localStorage.getItem('sm.till') || 0);
        if (saved && d.some((t) => t.id === saved)) this.tillId = saved;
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
    if (this.online() && this.queued().length > 0) this.flushQueue();
  }

  ngOnDestroy() {
    window.removeEventListener('online', this.onOnline);
    window.removeEventListener('offline', this.onOffline);
  }

  readonly subtotal = computed(() => this.cart().reduce((s, l) => s + this.lineTotal(l), 0));
  readonly total = computed(() => Math.max(0, Math.round((this.subtotal() - Number(this.invoiceDiscount || 0)) * 100) / 100));
  readonly change = computed(() => Math.max(0, Math.round((Number(this.paid || 0) - this.total()) * 100) / 100));
  readonly canPay = computed(() => this.paymentMethod === 'Credit' ? this.customerId !== null : Number(this.paid || 0) >= this.total());

  pickTill() { localStorage.setItem('sm.till', String(this.tillId || 0)); }

  lineTotal(l: CartLine) { return Math.round((l.unitPrice * l.quantity - l.discount) * 100) / 100; }

  // --- Mini offline: product cache + cash-only queue (P0-5) ---
  private loadQueue(): QueuedSale[] {
    try { return JSON.parse(localStorage.getItem(QUEUE_KEY) || '[]') as QueuedSale[]; } catch { return []; }
  }

  private saveQueue(q: QueuedSale[]) {
    this.queued.set(q);
    localStorage.setItem(QUEUE_KEY, JSON.stringify(q));
  }

  private readCache(): Record<string, Resolved> {
    try { return JSON.parse(localStorage.getItem(CACHE_KEY) || '{}') as Record<string, Resolved>; } catch { return {}; }
  }

  private cacheResolved(r: Resolved) {
    const cache = this.readCache();
    cache[r.value] = r;
    const keys = Object.keys(cache);
    if (keys.length > 500) delete cache[keys[0]];
    try { localStorage.setItem(CACHE_KEY, JSON.stringify(cache)); } catch { /* storage full: keep selling online */ }
  }

  private addResolved(r: Resolved) {
    if (!(r.price > 0)) {
      this.error.set(`الصنف «${r.name}» بلا سعر بيع، ولا يمكن إضافته للفاتورة قبل تحديد سعره. حدّد السعر من شاشة المنتجات.`);
      return;
    }
    const existing = this.cart().find((l) => l.productId === r.productId);
    if (existing) {
      this.cart.set(this.cart().map((l) => l.productId === r.productId ? { ...l, quantity: l.quantity + 1 } : l));
    } else {
      this.cart.set([...this.cart(), { productId: r.productId, name: r.name, sku: r.sku, quantity: 1, unitPrice: r.price, discount: 0 }]);
    }
  }

  scan() {
    const code = this.barcode.trim();
    if (!code) return;
    this.error.set('');
    if (!this.online()) {
      const hit = this.readCache()[code];
      this.barcode = '';
      if (hit) this.addResolved(hit);
      else this.error.set(`دون اتصال — الباركود ${code} غير محفوظ في كاش المنتجات.`);
      return;
    }
    this.busy.set(true);
    this.api.get<Resolved>(`/pos/resolve?value=${encodeURIComponent(code)}`).subscribe({
      next: (r) => {
        this.busy.set(false);
        this.barcode = '';
        this.cacheResolved(r);
        this.addResolved(r);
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

  printReceipt() { window.print(); }

  newSale() {
    this.last.set(null);
    this.clear();
    this.barcodeInput()?.nativeElement.focus();
  }

  checkout() {
    this.busy.set(true); this.error.set('');
    const body = {
      customerId: this.paymentMethod === 'Credit' ? this.customerId : null,
      paymentMethod: this.paymentMethod,
      paid: this.paymentMethod === 'Credit' ? 0 : Number(this.paid || 0),
      discount: Number(this.invoiceDiscount || 0),
      warehouseId: this.warehouseId || null,
      tillId: this.tillId || null,
      lines: this.cart().map((l) => ({ barcode: null, productId: l.productId, quantity: l.quantity, unitPrice: l.unitPrice, discount: l.discount }))
    };
    if (!this.online()) {
      this.busy.set(false);
      if (this.paymentMethod !== 'Cash') {
        this.error.set('الدفع بالبطاقة/الآجل غير متاح دون اتصال — البيع النقدي فقط يُحفظ في الطابور.');
        return;
      }
      const item: QueuedSale = {
        clientSaleId: typeof crypto !== 'undefined' && 'randomUUID' in crypto ? crypto.randomUUID() : `q-${Date.now()}`,
        body, queuedAt: new Date().toISOString()
      };
      this.saveQueue([...this.queued(), item]);
      this.clear();
      this.syncNotice.set(`حُفظ البيع في الطابور دون اتصال (${this.queued().length} في الانتظار) — سيُزامَن عند عودة الاتصال.`);
      return;
    }
    this.api.post<SaleResult>('/sales', body).subscribe({
      next: (r) => { this.busy.set(false); this.last.set(r); this.clear(); },
      error: (e) => { this.busy.set(false); this.error.set(e?.error?.detail ?? e?.error?.title ?? 'تعذر إتمام البيع.'); }
    });
  }

  /** Sends the offline queue in order; only synced sales leave the queue, so a retry never duplicates a sale. */
  flushQueue() {
    const queue = this.queued();
    if (queue.length === 0 || !this.online()) return;
    let synced = 0;
    const failed: string[] = [];
    const remaining: QueuedSale[] = [];
    const sendNext = (i: number) => {
      if (i >= queue.length) {
        this.saveQueue(remaining);
        this.syncNotice.set(`تمت مزامنة ${synced} بيع من الطابور${failed.length ? ` — فشل ${failed.length}: ${failed.join('؛ ')}` : ''}.`);
        return;
      }
      const item = queue[i];
      this.api.post<SaleResult>('/sales', item.body).subscribe({
        next: () => { synced++; sendNext(i + 1); },
        error: (e) => { failed.push(e?.error?.detail ?? e?.error?.title ?? 'خطأ غير معروف'); remaining.push(item); sendNext(i + 1); }
      });
    };
    sendNext(0);
  }
}
