import { DecimalPipe, SlicePipe } from '@angular/common';
import { Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Api } from '../../core/api';

interface OrderRow { id: number; number: string; supplierId: number; status: string; orderedAt: string; lineCount: number }
interface OrderLine { id: number; productId: number; quantity: number; unitCost: number; receivedQuantity: number }
interface OrderDetail { id: number; number: string; supplierId: number; status: string; orderedAt: string; notes?: string; lines: OrderLine[] }
interface SupplierRow { id: number; name: string }
interface ProductRow { id: number; sku: string; name: string; basePrice: number; cost: number }
interface ReceiptRow { id: number; number: string; supplierId: number; purchaseOrderId?: number | null; receivedAt: string; lineCount: number }

const STATUS: Record<string, string> = {
  Draft: 'مسودة', Ordered: 'مطلوب', PartiallyReceived: 'مستلم جزئياً', Received: 'مستلم', Cancelled: 'ملغى'
};

@Component({
  selector: 'app-purchasing',
  imports: [FormsModule, DecimalPipe, SlicePipe],
  template: `
    <section class="ds-sec">
      <header class="page-head">
        <h1>المشتريات والاستلام</h1>
        <div class="tabs">
          <button class="ds-btn ds-secondary" [class.btn-primary]="tab() === 'orders'" type="button" (click)="tab.set('orders')">أوامر الشراء</button>
          <button class="ds-btn ds-secondary" [class.btn-primary]="tab() === 'receipts'" type="button" (click)="tab.set('receipts')">أذون الاستلام</button>
        </div>
      </header>
      @if (error()) { <p class="ds-error">{{ error() }}</p> }
      @if (notice()) { <p class="notice">{{ notice() }}</p> }

      @if (tab() === 'orders') {
        <table class="ds-table">
          <thead><tr><th>الرقم</th><th>المورد</th><th>الحالة</th><th>البنود</th><th></th></tr></thead>
          <tbody>
            @for (o of orders(); track o.id) {
              <tr>
                <td data-label="الرقم" class="num">{{ o.number }}</td>
                <td data-label="المورد">{{ supplierName(o.supplierId) }}</td>
                <td data-label="الحالة"><span class="badge" [class.badge-ok]="o.status === 'Received'">{{ statusLabel(o.status) }}</span></td>
                <td data-label="البنود" class="num">{{ o.lineCount }}</td>
                <td data-label=""><button class="ds-btn ds-secondary" type="button" (click)="open(o.id)">استلام</button></td>
              </tr>
            } @empty { <tr><td colspan="5" class="muted">لا توجد أوامر شراء بعد.</td></tr> }
          </tbody>
        </table>

        @if (selected(); as order) {
          <h2>استلام على {{ order.number }}</h2>
          <table class="ds-table">
            <thead><tr><th>الصنف</th><th>المطلوب</th><th>المستلم</th><th>كمية الاستلام</th><th>سعر الوحدة</th></tr></thead>
            <tbody>
              @for (l of order.lines; track l.id) {
                <tr>
                  <td data-label="الصنف">{{ productName(l.productId) }}</td>
                  <td data-label="المطلوب" class="num">{{ l.quantity }}</td>
                  <td data-label="المستلم" class="num">{{ l.receivedQuantity }}</td>
                  <td data-label="كمية الاستلام"><input class="num qty" type="number" step="0.001" [(ngModel)]="receiveQty[l.productId]" [name]="'rq' + l.id" placeholder="0"></td>
                  <td data-label="سعر الوحدة"><input class="num qty" type="number" step="0.01" [(ngModel)]="receiveCost[l.productId]" [name]="'rc' + l.id"></td>
                </tr>
              }
            </tbody>
          </table>
          <div class="actions">
            <button class="ds-btn ds-primary" type="button" [disabled]="busy()" (click)="receive()">تسجيل الاستلام</button>
            <button class="ds-btn ds-secondary" type="button" (click)="selected.set(null)">إلغاء</button>
          </div>
        }

        <h2>أمر شراء جديد</h2>
        <div class="form">
          <div class="ds-field"><label for="sup">المورد</label>
            <select id="sup" [(ngModel)]="newSupplierId" name="sup">
              <option [ngValue]="null">اختر مورداً</option>
              @for (s of suppliers(); track s.id) { <option [ngValue]="s.id">{{ s.name }}</option> }
            </select>
          </div>
          <div class="ds-field"><label for="prd">الصنف</label>
            <select id="prd" [(ngModel)]="newProductId" name="prd">
              <option [ngValue]="null">اختر صنفاً</option>
              @for (p of products(); track p.id) { <option [ngValue]="p.id">{{ p.name }} · {{ p.sku }}</option> }
            </select>
          </div>
          <div class="ds-field"><label for="qty">الكمية</label><input id="qty" class="num" type="number" step="0.001" [(ngModel)]="newQty" name="qty"></div>
          <div class="ds-field"><label for="cost">سعر الوحدة</label><input id="cost" class="num" type="number" step="0.01" [(ngModel)]="newCost" name="cost"></div>
          <button class="ds-btn ds-secondary" type="button" (click)="addLine()" [disabled]="!newProductId || newQty <= 0">إضافة بند</button>
        </div>

        @if (draftLines().length) {
          <table class="ds-table">
            <thead><tr><th>الصنف</th><th>الكمية</th><th>السعر</th><th>الإجمالي</th><th></th></tr></thead>
            <tbody>
              @for (l of draftLines(); track l.productId) {
                <tr>
                  <td data-label="الصنف">{{ productName(l.productId) }}</td>
                  <td data-label="الكمية" class="num">{{ l.quantity }}</td>
                  <td data-label="السعر" class="num">{{ l.unitCost | number: '1.2-2' }}</td>
                  <td data-label="الإجمالي" class="num">{{ l.quantity * l.unitCost | number: '1.2-2' }}</td>
                  <td data-label=""><button class="ds-btn ds-secondary" type="button" (click)="removeLine(l.productId)">✕</button></td>
                </tr>
              }
            </tbody>
          </table>
          <div class="actions">
            <strong class="num">الإجمالي {{ draftTotal() | number: '1.2-2' }}</strong>
            <button class="ds-btn ds-primary" type="button" [disabled]="busy() || !newSupplierId" (click)="createOrder()">حفظ أمر الشراء</button>
          </div>
        }
      } @else {
        <table class="ds-table">
          <thead><tr><th>الرقم</th><th>المورد</th><th>أمر الشراء</th><th>البنود</th><th>التاريخ</th></tr></thead>
          <tbody>
            @for (r of receipts(); track r.id) {
              <tr>
                <td data-label="الرقم" class="num">{{ r.number }}</td>
                <td data-label="المورد">{{ supplierName(r.supplierId) }}</td>
                <td data-label="أمر الشراء" class="num">{{ r.purchaseOrderId ?? '—' }}</td>
                <td data-label="البنود" class="num">{{ r.lineCount }}</td>
                <td data-label="التاريخ" class="num">{{ r.receivedAt | slice: 0:10 }}</td>
              </tr>
            } @empty { <tr><td colspan="5" class="muted">لا توجد أذون استلام بعد.</td></tr> }
          </tbody>
        </table>
      }
    </section>
  `
})
export class PurchasingPage {
  private api = inject(Api);
  readonly tab = signal<'orders' | 'receipts'>('orders');
  readonly orders = signal<OrderRow[]>([]);
  readonly receipts = signal<ReceiptRow[]>([]);
  readonly suppliers = signal<SupplierRow[]>([]);
  readonly products = signal<ProductRow[]>([]);
  readonly selected = signal<OrderDetail | null>(null);
  readonly draftLines = signal<{ productId: number; quantity: number; unitCost: number }[]>([]);
  readonly error = signal('');
  readonly notice = signal('');
  readonly busy = signal(false);

  newSupplierId: number | null = null; newProductId: number | null = null; newQty = 1; newCost = 0;
  receiveQty: Record<number, number> = {}; receiveCost: Record<number, number> = {};

  constructor() { this.load(); }

  statusLabel(s: string) { return STATUS[s] ?? s; }
  supplierName(id: number) { return this.suppliers().find((s) => s.id === id)?.name ?? `#${id}`; }
  productName(id: number) { return this.products().find((p) => p.id === id)?.name ?? `#${id}`; }
  draftTotal() { return this.draftLines().reduce((s, l) => s + l.quantity * l.unitCost, 0); }

  load() {
    this.api.get<OrderRow[]>('/purchase-orders').subscribe({ next: (d) => this.orders.set(d), error: (e) => this.error.set(e?.error?.detail ?? 'تعذر تحميل أوامر الشراء.') });
    this.api.get<ReceiptRow[]>('/goods-receipts').subscribe({ next: (d) => this.receipts.set(d), error: () => {} });
    this.api.get<SupplierRow[]>('/suppliers').subscribe({ next: (d) => this.suppliers.set(d), error: () => {} });
    this.api.get<{ rows: ProductRow[] }>('/products?size=200').subscribe({ next: (d) => this.products.set(d.rows), error: () => {} });
  }

  open(id: number) {
    this.error.set(''); this.notice.set('');
    this.api.get<OrderDetail>(`/purchase-orders/${id}`).subscribe({
      next: (d) => {
        this.selected.set(d);
        this.receiveQty = {}; this.receiveCost = {};
        for (const l of d.lines) this.receiveCost[l.productId] = l.unitCost;
      },
      error: (e) => this.error.set(e?.error?.detail ?? 'تعذر تحميل أمر الشراء.')
    });
  }

  addLine() {
    if (!this.newProductId || this.newQty <= 0) return;
    const existing = this.draftLines().find((l) => l.productId === this.newProductId);
    if (existing) {
      this.draftLines.set(this.draftLines().map((l) => l.productId === this.newProductId ? { ...l, quantity: l.quantity + this.newQty } : l));
    } else {
      this.draftLines.set([...this.draftLines(), { productId: this.newProductId!, quantity: this.newQty, unitCost: Number(this.newCost || 0) }]);
    }
    this.newProductId = null; this.newQty = 1; this.newCost = 0;
  }

  removeLine(productId: number) { this.draftLines.set(this.draftLines().filter((l) => l.productId !== productId)); }

  createOrder() {
    this.busy.set(true); this.error.set(''); this.notice.set('');
    this.api.post<{ number: string }>('/purchase-orders', { supplierId: this.newSupplierId, notes: null, lines: this.draftLines() }).subscribe({
      next: (r) => { this.busy.set(false); this.notice.set(`تم إنشاء أمر الشراء ${r.number}.`); this.draftLines.set([]); this.newSupplierId = null; this.load(); },
      error: (e) => { this.busy.set(false); this.error.set(e?.error?.detail ?? e?.error?.title ?? 'تعذر إنشاء أمر الشراء.'); }
    });
  }

  receive() {
    const order = this.selected();
    if (!order) return;
    const lines = order.lines
      .filter((l) => Number(this.receiveQty[l.productId] ?? 0) > 0)
      .map((l) => ({ productId: l.productId, quantity: Number(this.receiveQty[l.productId]), unitCost: Number(this.receiveCost[l.productId] ?? l.unitCost), supplierBarcode: null }));
    if (!lines.length) { this.error.set('أدخل كمية استلام لبند واحد على الأقل.'); return; }
    this.busy.set(true); this.error.set(''); this.notice.set('');
    this.api.post<{ number: string; orderStatus: string }>('/goods-receipts', { purchaseOrderId: order.id, supplierId: order.supplierId, notes: null, lines }).subscribe({
      next: (r) => {
        this.busy.set(false);
        this.notice.set(`تم تسجيل الاستلام ${r.number} · حالة الأمر: ${this.statusLabel(r.orderStatus)}`);
        this.selected.set(null); this.receiveQty = {}; this.load();
      },
      error: (e) => { this.busy.set(false); this.error.set(e?.error?.detail ?? e?.error?.title ?? 'تعذر تسجيل الاستلام.'); }
    });
  }
}
