import { Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Api } from '../../core/api';

interface SupplierRow { id: number; name: string; phone?: string | null; overReceiptTolerancePercent: number }

@Component({
  selector: 'app-suppliers',
  imports: [FormsModule],
  template: `
    <section class="card panel">
      <header><h1>الموردون</h1><span class="muted num">{{ rows().length }}</span></header>
      @if (error()) { <p class="error">{{ error() }}</p> }
      <form class="search" (ngSubmit)="load()">
        <input [(ngModel)]="q" name="q" placeholder="ابحث باسم المورد…" aria-label="بحث">
        <button class="btn" type="submit">بحث</button>
      </form>
      <table>
        <thead><tr><th>المورد</th><th>الهاتف</th><th>سماحية الاستلام الزائد</th></tr></thead>
        <tbody>
          @for (s of rows(); track s.id) {
            <tr><td>{{ s.name }}</td><td class="num">{{ s.phone || '—' }}</td><td class="num">{{ s.overReceiptTolerancePercent }}%</td></tr>
          } @empty { <tr><td colspan="3" class="muted">لا يوجد موردون بعد.</td></tr> }
        </tbody>
      </table>
      <h2>إضافة مورد</h2>
      <form class="form" (ngSubmit)="create()">
        <div class="field"><label for="sn">اسم المورد</label><input id="sn" [(ngModel)]="name" name="sn" required></div>
        <div class="field"><label for="ph">الهاتف</label><input id="ph" [(ngModel)]="phone" name="ph" inputmode="tel"></div>
        <div class="field"><label for="ot">سماحية الزيادة في الاستلام (%)</label><input id="ot" type="number" step="0.5" [(ngModel)]="tolerance" name="ot"></div>
        <button class="btn btn-primary" type="submit" [disabled]="busy() || !name">إضافة</button>
      </form>
    </section>
  `,
  styles: [`
    .panel { padding: 1.5rem; }
    header { display: flex; align-items: baseline; justify-content: space-between; }
    h1 { margin: 0; font-size: 1.3rem; }
    h2 { margin: 1.5rem 0 .75rem; font-size: 1.05rem; }
    .search { display: flex; gap: .5rem; margin: 1rem 0; }
    .search input { flex: 1; }
    .form { display: grid; grid-template-columns: repeat(auto-fit, minmax(180px, 1fr)); gap: .75rem; align-items: end; }
    .form .field { margin: 0; }
  `]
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
