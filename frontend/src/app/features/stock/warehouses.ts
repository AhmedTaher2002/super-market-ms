import { Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Api } from '../../core/api';
import { AuthService } from '../../core/auth.service';

interface WarehouseRow { id: number; code: string; name: string; isDefault: boolean; isActive: boolean }

/** The places stock sits. One shop can keep several - a shop floor and a back store - and one of them is the default
 * that everything falls back to when nobody picks a warehouse. */
@Component({
  selector: 'app-warehouses',
  imports: [FormsModule],
  template: `
    <section class="ds-sec">
      <header class="page-head">
        <h1>المستودعات</h1>
        <span class="muted num">{{ rows().length }} مستودع</span>
      </header>
      @if (error()) { <p class="ds-error">{{ error() }}</p> }
      @if (notice()) { <p class="notice">{{ notice() }}</p> }

      <table class="ds-table">
        <thead><tr><th>الرمز</th><th>الاسم</th><th>الحالة</th><th>إجراءات</th></tr></thead>
        <tbody>
          @for (w of rows(); track w.id) {
            <tr>
              <td data-label="الرمز" class="num">{{ w.code }}</td>
              <td data-label="الاسم">
                {{ w.name }}
                @if (w.isDefault) { <span class="pill pill-active">افتراضي</span> }
              </td>
              <td data-label="الحالة">
                @if (w.isActive) { <span class="pill pill-active">يعمل</span> } @else { <span class="pill pill-inactive">موقوف</span> }
              </td>
              <td data-label="إجراءات">
                <div class="inline">
                  @if (!w.isDefault) {
                    <button class="ds-btn ds-secondary" type="button" (click)="makeDefault(w)">اجعله افتراضياً</button>
                  }
                  @if (w.isActive && !w.isDefault) {
                    <button class="ds-btn ds-secondary" type="button" (click)="setActive(w, false)">إيقاف</button>
                  }
                  @if (!w.isActive) {
                    <button class="ds-btn ds-secondary" type="button" (click)="setActive(w, true)">تشغيل</button>
                  }
                </div>
              </td>
            </tr>
          } @empty { <tr><td colspan="4" class="muted">لا توجد مستودعات بعد.</td></tr> }
        </tbody>
      </table>

      @if (canEdit()) {
        <h2>إضافة مستودع</h2>
        <form class="ds-card ds-fields" (ngSubmit)="create()">
          <div class="ds-field"><label for="wc">الرمز</label><input id="wc" [(ngModel)]="code" name="wc" placeholder="BACK" required></div>
          <div class="ds-field"><label for="wn">الاسم</label><input id="wn" [(ngModel)]="name" name="wn" placeholder="المخزن الخلفي" required></div>
          <button class="ds-btn ds-primary" type="submit" [disabled]="busy() || !code || !name">إضافة</button>
        </form>
        <p class="muted small">المستودع الافتراضي هو اللي بيستلم أي حركة مش محدّد لها مستودع. المستودع اللي فيه رصيد لا يُوقف قبل نقل الرصيد.</p>
      }
    </section>
  `
})
export class WarehousesPage {
  private api = inject(Api);
  private auth = inject(AuthService);
  readonly canEdit = computed(() => this.auth.isSuperAdmin() || this.auth.isOwner() || this.auth.can('warehouses.edit'));
  readonly rows = signal<WarehouseRow[]>([]);
  readonly error = signal('');
  readonly notice = signal('');
  readonly busy = signal(false);
  code = ''; name = '';

  constructor() { this.load(); }

  load() {
    this.api.get<WarehouseRow[]>('/warehouses').subscribe({
      next: (d) => this.rows.set(d),
      error: (e) => this.error.set(e?.error?.detail ?? 'تعذر تحميل المستودعات.')
    });
  }

  create() {
    this.busy.set(true); this.error.set(''); this.notice.set('');
    this.api.post<{ id: number }>('/warehouses', { code: this.code.trim(), name: this.name.trim() }).subscribe({
      next: () => { this.busy.set(false); this.notice.set('تمت إضافة المستودع.'); this.code = ''; this.name = ''; this.load(); },
      error: (e) => { this.busy.set(false); this.error.set(e?.error?.detail ?? e?.error?.title ?? 'تعذر إضافة المستودع.'); }
    });
  }

  makeDefault(w: WarehouseRow) {
    this.error.set(''); this.notice.set('');
    this.api.patch(`/warehouses/${w.id}`, { isDefault: true }).subscribe({
      next: () => { this.notice.set(`«${w.name}» بقى المستودع الافتراضي.`); this.load(); },
      error: (e) => this.error.set(e?.error?.detail ?? e?.error?.title ?? 'تعذر تعيين المستودع الافتراضي.')
    });
  }

  setActive(w: WarehouseRow, active: boolean) {
    this.error.set(''); this.notice.set('');
    this.api.patch(`/warehouses/${w.id}`, { isActive: active }).subscribe({
      next: () => { this.notice.set(active ? `تم تشغيل «${w.name}».` : `تم إيقاف «${w.name}».`); this.load(); },
      error: (e) => this.error.set(e?.error?.detail ?? e?.error?.title ?? 'تعذر تغيير حالة المستودع.')
    });
  }
}
