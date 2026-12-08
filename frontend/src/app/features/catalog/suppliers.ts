import { Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Api } from '../../core/api';

interface SupplierRow { id: number; name: string; phone?: string | null; overReceiptTolerancePercent: number }

@Component({
  selector: 'app-suppliers',
  imports: [FormsModule],
  template: `
    <section class="ds-sec">
      <header class="page-head"><h1>الموردون</h1><span class="muted num">{{ rows().length }}</span></header>
      @if (error()) { <p class="ds-error">{{ error() }}</p> }
      <form class="search" (ngSubmit)="load()">
        <input [(ngModel)]="q" name="q" placeholder="ابحث باسم المورد…" aria-label="بحث">
        <button class="ds-btn ds-secondary" type="submit">بحث</button>
      </form>
      <table class="ds-table">
        <thead><tr><th>المورد</th><th>الهاتف</th><th>سماحية الاستلام الزائد</th></tr></thead>
        <tbody>
          @for (s of rows(); track s.id) {
            <tr><td data-label="المورد">{{ s.name }}</td><td data-label="الهاتف" class="num">{{ s.phone || '—' }}</td><td data-label="سماحية الاستلام الزائد" class="num">{{ s.overReceiptTolerancePercent }}%</td></tr>
          } @empty { <tr><td colspan="3" class="muted">لا يوجد موردون بعد.</td></tr> }
        </tbody>
      </table>
      <h2>إضافة مورد</h2>
      <form class="ds-card ds-fields" (ngSubmit)="create()">
        <div class="ds-field"><label for="sn">اسم المورد</label><input id="sn" [(ngModel)]="name" name="sn" required></div>
        <div class="ds-field"><label for="ph">الهاتف</label><input id="ph" [(ngModel)]="phone" name="ph" inputmode="tel"></div>
        <div class="ds-field"><label for="ot">سماحية الزيادة في الاستلام (%)</label><input id="ot" type="number" step="0.5" [(ngModel)]="tolerance" name="ot"></div>
        <button class="ds-btn ds-primary" type="submit" [disabled]="busy() || !name">إضافة</button>
      </form>
    </section>
  `
})
export class SuppliersPage {
  private api = inject(Api);
  readonly rows = signal<SupplierRow[]>([]);
  readonly error = signal('');
  readonly busy = signal(false);
  q = ''; name = ''; phone = ''; tolerance = 0;

  constructor() { this.load(); }

  load() {
    const term = this.q ? `?q=${encodeURIComponent(this.q)}` : '';
    this.api.get<SupplierRow[]>(`/suppliers${term}`).subscribe({
      next: (d) => this.rows.set(d),
      error: (e) => this.error.set(e?.error?.detail ?? 'تعذر تحميل الموردين.')
    });
  }

  create() {
    this.busy.set(true); this.error.set('');
    this.api.post('/suppliers', { name: this.name, phone: this.phone || null, overReceiptTolerancePercent: Number(this.tolerance) }).subscribe({
      next: () => { this.busy.set(false); this.name = ''; this.phone = ''; this.tolerance = 0; this.load(); },
      error: (e) => { this.busy.set(false); this.error.set(e?.error?.detail ?? e?.error?.title ?? 'تعذر إضافة المورد.'); }
    });
  }
}
