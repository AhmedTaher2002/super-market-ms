import { Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Api } from '../../core/api';

interface CategoryRow { id: number; name: string; parentId?: number | null; isActive: boolean }

@Component({
  selector: 'app-categories',
  imports: [FormsModule],
  template: `
    <section class="ds-sec">
      <header class="page-head"><h1>الأقسام</h1><span class="muted num">{{ rows().length }}</span></header>
      @if (error()) { <p class="ds-error">{{ error() }}</p> }
      <form class="search" (ngSubmit)="load()">
        <input [(ngModel)]="q" name="q" placeholder="ابحث في الأقسام…" aria-label="بحث">
        <button class="ds-btn ds-secondary" type="submit">بحث</button>
      </form>
      <table class="ds-table">
        <thead><tr><th>القسم</th><th>القسم الأب</th><th>الحالة</th></tr></thead>
        <tbody>
          @for (c of rows(); track c.id) {
            <tr><td data-label="القسم">{{ c.name }}</td><td data-label="القسم الأب">{{ parentName(c) }}</td><td data-label="الحالة">{{ c.isActive ? 'نشط' : 'موقوف' }}</td></tr>
          } @empty { <tr><td colspan="3" class="muted">لا توجد أقسام بعد.</td></tr> }
        </tbody>
      </table>
      <h2>إضافة قسم</h2>
      <form class="ds-card ds-fields" (ngSubmit)="create()">
        <div class="ds-field"><label for="cn">اسم القسم</label><input id="cn" [(ngModel)]="name" name="cn" required></div>
        <div class="ds-field"><label for="cp">القسم الأب</label>
          <select id="cp" [(ngModel)]="parentId" name="cp">
            <option [ngValue]="null">بدون</option>
            @for (c of rows(); track c.id) { <option [ngValue]="c.id">{{ c.name }}</option> }
          </select>
        </div>
        <button class="ds-btn ds-primary" type="submit" [disabled]="busy() || !name">إضافة</button>
      </form>
    </section>
  `
})
export class CategoriesPage {
  private api = inject(Api);
  readonly rows = signal<CategoryRow[]>([]);
  readonly error = signal('');
  readonly busy = signal(false);
  q = ''; name = ''; parentId: number | null = null;

  constructor() { this.load(); }

  parentName(c: CategoryRow) { return this.rows().find((x) => x.id === c.parentId)?.name ?? '—'; }

  load() {
    const term = this.q ? `?q=${encodeURIComponent(this.q)}` : '';
    this.api.get<CategoryRow[]>(`/categories${term}`).subscribe({
      next: (d) => this.rows.set(d),
      error: (e) => this.error.set(e?.error?.detail ?? 'تعذر تحميل الأقسام.')
    });
  }

  create() {
    this.busy.set(true); this.error.set('');
    this.api.post('/categories', { name: this.name, parentId: this.parentId }).subscribe({
      next: () => { this.busy.set(false); this.name = ''; this.parentId = null; this.load(); },
      error: (e) => { this.busy.set(false); this.error.set(e?.error?.detail ?? e?.error?.title ?? 'تعذر إضافة القسم.'); }
    });
  }
}
