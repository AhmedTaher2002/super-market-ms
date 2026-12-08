import { Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Api } from '../../core/api';

interface CustomerRow { id: number; name: string; phone?: string | null; creditLimit: number }

@Component({
  selector: 'app-customers',
  imports: [FormsModule],
  template: `
    <section class="ds-sec">
      <header class="page-head"><h1>العملاء</h1><span class="muted num">{{ rows().length }}</span></header>
      @if (error()) { <p class="ds-error">{{ error() }}</p> }
      <form class="search" (ngSubmit)="load()">
        <input [(ngModel)]="q" name="q" placeholder="ابحث باسم العميل…" aria-label="بحث">
        <button class="ds-btn ds-secondary" type="submit">بحث</button>
      </form>
      <table class="ds-table">
        <thead><tr><th>العميل</th><th>الهاتف</th><th>حد الائتمان</th></tr></thead>
        <tbody>
          @for (c of rows(); track c.id) {
            <tr><td data-label="العميل">{{ c.name }}</td><td data-label="الهاتف" class="num">{{ c.phone || '—' }}</td><td data-label="حد الائتمان" class="num">{{ c.creditLimit }}</td></tr>
          } @empty { <tr><td colspan="3" class="muted">لا يوجد عملاء بعد.</td></tr> }
        </tbody>
      </table>
      <h2>إضافة عميل</h2>
      <form class="ds-card ds-fields" (ngSubmit)="create()">
        <div class="ds-field"><label for="cn">اسم العميل</label><input id="cn" [(ngModel)]="name" name="cn" required></div>
        <div class="ds-field"><label for="ph">الهاتف</label><input id="ph" [(ngModel)]="phone" name="ph" inputmode="tel"></div>
        <div class="ds-field"><label for="cl">حد الائتمان</label><input id="cl" type="number" step="0.01" [(ngModel)]="creditLimit" name="cl"></div>
        <button class="ds-btn ds-primary" type="submit" [disabled]="busy() || !name">إضافة</button>
      </form>
    </section>
  `
})
export class CustomersPage {
  private api = inject(Api);
  readonly rows = signal<CustomerRow[]>([]);
  readonly error = signal('');
  readonly busy = signal(false);
  q = ''; name = ''; phone = ''; creditLimit = 0;

  constructor() { this.load(); }

  load() {
    const term = this.q ? `?q=${encodeURIComponent(this.q)}` : '';
    this.api.get<CustomerRow[]>(`/customers${term}`).subscribe({
      next: (d) => this.rows.set(d),
      error: (e) => this.error.set(e?.error?.detail ?? 'تعذر تحميل العملاء.')
    });
  }

  create() {
    this.busy.set(true); this.error.set('');
    this.api.post('/customers', { name: this.name, phone: this.phone || null, creditLimit: Number(this.creditLimit) }).subscribe({
      next: () => { this.busy.set(false); this.name = ''; this.phone = ''; this.creditLimit = 0; this.load(); },
      error: (e) => { this.busy.set(false); this.error.set(e?.error?.detail ?? e?.error?.title ?? 'تعذر إضافة العميل.'); }
    });
  }
}
