import { DatePipe, DecimalPipe } from '@angular/common';
import { Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Api } from '../../core/api';
import { AuthService } from '../../core/auth.service';

interface OpenShift { id: number; openedBy: string; openedAt: string; openingFloat: number; cashSales: number; expectedNow: number }
interface TillRow {
  id: number; code: string; name: string; warehouseId: number | null; warehouseName: string | null;
  isActive: boolean; openShift: OpenShift | null;
}
interface ShiftRow {
  id: number; tillId: number; tillName: string | null; openedBy: string; openedAt: string; closedBy: string | null;
  closedAt: string | null; openingFloat: number; cashSales: number; expectedCash: number | null;
  countedCash: number | null; difference: number | null; note: string | null; status: string;
}

/** The drawers. Each till has its own cashbox and its own shift: it opens with the float that is in it and closes with
 * what was counted, and the difference between the two is written down instead of being swallowed. */
@Component({
  selector: 'app-shifts',
  imports: [FormsModule, DecimalPipe, DatePipe],
  template: `
    <section class="ds-sec">
      <header class="page-head">
        <h1>الورديات</h1>
        <span class="muted num">{{ tills().length }} خزنة</span>
      </header>
      @if (error()) { <p class="ds-error">{{ error() }}</p> }
      @if (notice()) { <p class="notice">{{ notice() }}</p> }

      <table class="ds-table">
        <thead><tr><th>الخزنة</th><th>المستودع</th><th>الوردية الحالية</th><th>النقدية المتوقعة</th><th>إجراءات</th></tr></thead>
        <tbody>
          @for (t of tills(); track t.id) {
            <tr>
              <td data-label="الخزنة">
                {{ t.name }} <span class="muted small num">{{ t.code }}</span>
                @if (!t.isActive) { <span class="pill pill-inactive">موقوفة</span> }
              </td>
              <td data-label="المستودع">{{ t.warehouseName || 'الافتراضي' }}</td>
              <td data-label="الوردية الحالية" class="shift-cell">
                @if (t.openShift; as s) {
                  <div class="shift-user" dir="ltr" [title]="s.openedBy">{{ s.openedBy }}</div>
                  <div class="muted small">فتحها في <span class="shift-time" dir="ltr">{{ s.openedAt | date:'dd/MM HH:mm' }}</span></div>
                  <div class="muted small hide-sm">افتتاحي <span class="num">{{ s.openingFloat | number:'1.2-2' }}</span></div>
                  <div class="muted small hide-sm">مبيعات <span class="num">{{ s.cashSales | number:'1.2-2' }}</span></div>
                } @else { <span class="muted">مغلقة</span> }
              </td>
              <td data-label="النقدية المتوقعة" class="num">
                {{ t.openShift ? (t.openShift.expectedNow | number:'1.2-2') : '—' }}
              </td>
              <td data-label="إجراءات">
                <div class="shift-actions">
                  @if (t.openShift; as s) {
                    <input class="ds-input num" type="number" step="0.01" min="0"
                           [name]="'counted' + t.id" [(ngModel)]="counted[t.id]" placeholder="المعدود" aria-label="النقدية المعدودة">
                    <input class="ds-input" type="text"
                           [name]="'note' + t.id" [(ngModel)]="notes[t.id]" placeholder="ملاحظة (اختياري)" aria-label="ملاحظة">
                    <button class="ds-btn ds-primary" type="button" [disabled]="busy()" (click)="close(t, s)">إغلاق الوردية</button>
                  } @else {
                    <input class="ds-input num" type="number" step="0.01" min="0"
                           [name]="'float' + t.id" [(ngModel)]="floats[t.id]" placeholder="النقدية الافتتاحية" aria-label="النقدية الافتتاحية">
                    <button class="ds-btn ds-primary" type="button" [disabled]="busy() || !t.isActive" (click)="open(t)">فتح وردية</button>
                  }
                </div>
              </td>
            </tr>
          } @empty { <tr><td colspan="5" class="muted">لا توجد خزن بعد.</td></tr> }
        </tbody>
      </table>

      @if (canEdit()) {
        <h2>إضافة خزنة</h2>
        <form class="ds-card ds-fields" (ngSubmit)="createTill()">
          <div class="ds-field"><label for="tc">الرمز</label><input id="tc" [(ngModel)]="code" name="tc" placeholder="T2" required></div>
          <div class="ds-field"><label for="tn">الاسم</label><input id="tn" [(ngModel)]="name" name="tn" placeholder="خزنة الكاشير التاني" required></div>
          <button class="ds-btn ds-primary" type="submit" [disabled]="busy() || !code || !name">إضافة</button>
        </form>
      }

      <h2>آخر الورديات المغلقة</h2>
      <table class="ds-table">
        <thead><tr><th>الخزنة</th><th>الفتح</th><th>الإغلاق</th><th>الافتتاحي</th><th>نقدي</th><th>المتوقع</th><th>المعدود</th><th>الفرق</th></tr></thead>
        <tbody>
          @for (s of closed(); track s.id) {
            <tr>
              <td data-label="الخزنة">{{ s.tillName }}</td>
              <td data-label="الفتح">{{ s.openedBy }}<div class="muted small"><span class="shift-time" dir="ltr">{{ s.openedAt | date:'dd/MM HH:mm' }}</span></div></td>
              <td data-label="الإغلاق">{{ s.closedBy }}<div class="muted small"><span class="shift-time" dir="ltr">{{ s.closedAt | date:'dd/MM HH:mm' }}</span></div></td>
              <td data-label="الافتتاحي" class="num">{{ s.openingFloat | number:'1.2-2' }}</td>
              <td data-label="نقدي" class="num">{{ s.cashSales | number:'1.2-2' }}</td>
              <td data-label="المتوقع" class="num">{{ s.expectedCash | number:'1.2-2' }}</td>
              <td data-label="المعدود" class="num">{{ s.countedCash | number:'1.2-2' }}</td>
              <td data-label="الفرق" class="num">
                @if (s.difference === 0) { <span class="pill pill-active">مطابق</span> }
                @else if ((s.difference ?? 0) < 0) { <span class="pill pill-inactive">عجز {{ (s.difference ?? 0) * -1 | number:'1.2-2' }}</span> }
                @else { <span class="pill pill-active">زيادة {{ s.difference | number:'1.2-2' }}</span> }
                @if (s.note) { <div class="muted small">{{ s.note }}</div> }
              </td>
            </tr>
          } @empty { <tr><td colspan="8" class="muted">لا توجد ورديات مغلقة بعد.</td></tr> }
        </tbody>
      </table>
      <p class="muted small">المتوقع = النقدية الافتتاحية + المبيعات النقدية المسجلة على الخزنة خلال الوردية. الفرق يُسجَّل ولا يُخفى، والوردية المتروكة مفتوحة تفضل ظاهرة كمفتوحة.</p>
    </section>
  `
})
export class ShiftsPage {
  private api = inject(Api);
  private auth = inject(AuthService);
  readonly canEdit = computed(() => this.auth.isSuperAdmin() || this.auth.isOwner() || this.auth.can('warehouses.edit'));
  readonly tills = signal<TillRow[]>([]);
  readonly closed = signal<ShiftRow[]>([]);
  readonly error = signal('');
  readonly notice = signal('');
  readonly busy = signal(false);
  code = ''; name = '';
  floats: Record<number, number | null> = {};
  counted: Record<number, number | null> = {};
  notes: Record<number, string> = {};

  constructor() { this.load(); this.loadClosed(); }

  load() {
    this.api.get<TillRow[]>('/tills').subscribe({
      next: (d) => this.tills.set(d),
      error: (e) => this.error.set(e?.error?.detail ?? 'تعذر تحميل الخزن.')
    });
  }

  loadClosed() {
    this.api.get<ShiftRow[]>('/shifts?take=30').subscribe({
      next: (d) => this.closed.set(d.filter((s) => s.status === 'Closed')),
      error: () => this.closed.set([])
    });
  }

  createTill() {
    this.busy.set(true); this.error.set(''); this.notice.set('');
    this.api.post<{ id: number }>('/tills', { code: this.code.trim(), name: this.name.trim(), warehouseId: null }).subscribe({
      next: () => { this.busy.set(false); this.notice.set('تمت إضافة الخزنة.'); this.code = ''; this.name = ''; this.load(); },
      error: (e) => { this.busy.set(false); this.error.set(e?.error?.detail ?? e?.error?.title ?? 'تعذر إضافة الخزنة.'); }
    });
  }

  open(t: TillRow) {
    const amount = this.floats[t.id] ?? 0;
    if (amount === null || amount < 0) { this.error.set('اكتب النقدية الافتتاحية أولاً.'); return; }
    this.busy.set(true); this.error.set(''); this.notice.set('');
    this.api.post(`/tills/${t.id}/shifts`, { openingFloat: amount }).subscribe({
      next: () => { this.busy.set(false); this.notice.set(`تم فتح وردية على «${t.name}» بنقدية افتتاحية ${amount.toFixed(2)}.`); this.floats[t.id] = null; this.load(); },
      error: (e) => { this.busy.set(false); this.error.set(e?.error?.detail ?? e?.error?.title ?? 'تعذر فتح الوردية.'); }
    });
  }

  close(t: TillRow, s: OpenShift) {
    const counted = this.counted[t.id];
    if (counted === null || counted === undefined) { this.error.set('اكتب النقدية المعدودة أولاً.'); return; }
    this.busy.set(true); this.error.set(''); this.notice.set('');
    this.api.post<{ difference: number; expectedCash: number }>(`/shifts/${s.id}/close`, { countedCash: counted, note: this.notes[t.id] || null }).subscribe({
      next: (r) => {
        this.busy.set(false);
        const diff = r.difference;
        const tail = diff === 0 ? 'مطابق تماماً.' : diff < 0 ? `عجز ${Math.abs(diff).toFixed(2)}.` : `زيادة ${diff.toFixed(2)}.`;
        this.notice.set(`تم إغلاق وردية «${t.name}». المتوقع ${r.expectedCash.toFixed(2)} والمعدود ${counted.toFixed(2)}: ${tail}`);
        this.counted[t.id] = null; this.notes[t.id] = '';
        this.load(); this.loadClosed();
      },
      error: (e) => { this.busy.set(false); this.error.set(e?.error?.detail ?? e?.error?.title ?? 'تعذر إغلاق الوردية.'); }
    });
  }
}
