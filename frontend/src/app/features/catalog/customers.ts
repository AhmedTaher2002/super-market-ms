import { Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Api } from '../../core/api';

interface CustomerRow { id: number; name: string; phone?: string | null; creditLimit: number }

@Component({
  selector: 'app-customers',
  imports: [FormsModule],
  template: `
    <section class="card panel">
      <header><h1>العملاء</h1><span class="muted num">{{ rows().length }}</span></header>
      @if (error()) { <p class="error">{{ error() }}</p> }
      <form class="search" (ngSubmit)="load()">
        <input [(ngModel)]="q" name="q" placeholder="ابحث باسم العميل…" aria-label="بحث">
        <button class="btn" type="submit">بحث</button>
      </form>
      <table>
        <thead><tr><th>العميل</th><th>الهاتف</th><th>حد الائتمان</th></tr></thead>
        <tbody>
          @for (c of rows(); track c.id) {
            <tr><td>{{ c.name }}</td><td class="num">{{ c.phone || '—' }}</td><td class="num">{{ c.creditLimit }}</td></tr>
          } @empty { <tr><td colspan="3" class="muted">لا يوجد عملاء بعد.</td></tr> }
        </tbody>
      </table>
      <h2>إضافة عميل</h2>
      <form class="form" (ngSubmit)="create()">
        <div class="field"><label for="cn">اسم العميل</label><input id="cn" [(ngModel)]="name" name="cn" required></div>
        <div class="field"><label for="ph">الهاتف</label><input id="ph" [(ngModel)]="phone" name="ph" inputmode="tel"></div>
        <div class="field"><label for="cl">حد الائتمان</label><input id="cl" type="number" step="0.01" [(ngModel)]="creditLimit" name="cl"></div>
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
