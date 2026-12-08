import { Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Api } from '../../core/api';

interface UserRow { id: number; username: string; fullName: string; roleCode: string; isActive: boolean; lastLoginAt?: string | null }
interface UsersResponse { users: UserRow[]; seats: number; activeUsers: number }

const ROLES = [
  ['Administrator', 'مدير النظام'], ['GeneralManager', 'مدير عام'], ['Accountant', 'محاسب'],
  ['WarehouseManager', 'مدير مخازن'], ['WarehouseEmployee', 'موظف مخازن'], ['Cashier', 'كاشير'],
  ['PurchasingEmployee', 'موظف مشتريات'], ['Auditor', 'مراجع']
] as const;

@Component({
  selector: 'app-users',
  imports: [FormsModule],
  template: `
    <section class="card panel">
      <header>
        <h1>المستخدمون</h1>
        <span class="muted num">{{ data()?.activeUsers }} / {{ data()?.seats }} مقعد مستخدم</span>
      </header>
      @if (error()) { <p class="error">{{ error() }}</p> }
      <table>
        <thead><tr><th>الاسم</th><th>اسم المستخدم</th><th>الدور</th><th>الحالة</th><th></th></tr></thead>
        <tbody>
          @for (u of data()?.users ?? []; track u.id) {
            <tr>
              <td>{{ u.fullName }}</td>
              <td class="num">{{ u.username }}</td>
              <td>{{ roleLabel(u.roleCode) }}</td>
              <td><span class="badge" [class.badge-ok]="u.isActive" [class.badge-off]="!u.isActive">{{ u.isActive ? 'نشط' : 'موقوف' }}</span></td>
              <td>
                @if (u.roleCode !== 'Owner') {
                  <button class="btn" type="button" (click)="toggle(u)">{{ u.isActive ? 'إيقاف' : 'تنشيط' }}</button>
                }
              </td>
            </tr>
          }
        </tbody>
      </table>
      <h2>إضافة مستخدم</h2>
      <form class="form" (ngSubmit)="create()">
        <div class="field"><label for="fn">الاسم الكامل</label><input id="fn" [(ngModel)]="fullName" name="fn"></div>
        <div class="field"><label for="un">اسم المستخدم</label><input id="un" [(ngModel)]="username" name="un" required></div>
        <div class="field"><label for="pw">كلمة المرور</label><input id="pw" type="password" [(ngModel)]="password" name="pw" required></div>
        <div class="field"><label for="rl">الدور</label>
          <select id="rl" [(ngModel)]="roleCode" name="rl">
            @for (r of roles; track r[0]) { <option [value]="r[0]">{{ r[1] }}</option> }
          </select>
        </div>
        <button class="btn btn-primary" type="submit" [disabled]="busy() || !username || password.length < 8">إضافة</button>
      </form>
    </section>
  `,
  styles: [`
    .panel { padding: 1.5rem; }
    header { display: flex; align-items: baseline; justify-content: space-between; gap: 1rem; flex-wrap: wrap; }
    h1 { margin: 0; font-size: 1.3rem; }
    h2 { margin: 1.5rem 0 .75rem; font-size: 1.05rem; }
    .form { display: grid; grid-template-columns: repeat(auto-fit, minmax(180px, 1fr)); gap: .75rem; align-items: end; }
    .form .field { margin: 0; }
  `]
})
export class UsersPage {
  private api = inject(Api);
  readonly roles = ROLES;
  readonly data = signal<UsersResponse | null>(null);
  readonly error = signal('');
  readonly busy = signal(false);

  fullName = ''; username = ''; password = ''; roleCode = 'Cashier';

  constructor() { this.load(); }

  load() {
    this.api.get<UsersResponse>('/users').subscribe({
      next: (d) => this.data.set(d),
      error: (e) => this.error.set(e?.error?.detail ?? 'تعذر تحميل المستخدمين.')
    });
  }

  roleLabel(code: string) { return ROLES.find((r) => r[0] === code)?.[1] ?? code; }

  create() {
    this.busy.set(true); this.error.set('');
    this.api.post('/users', { username: this.username.trim(), password: this.password, fullName: this.fullName.trim(), roleCode: this.roleCode, email: null }).subscribe({
      next: () => { this.busy.set(false); this.username = ''; this.password = ''; this.fullName = ''; this.load(); },
      error: (e) => { this.busy.set(false); this.error.set(e?.error?.detail ?? e?.error?.title ?? 'تعذر إضافة المستخدم.'); }
    });
  }

  toggle(u: UserRow) {
    this.error.set('');
    this.api.put(`/users/${u.id}`, { fullName: u.fullName, email: null, isActive: !u.isActive, roleCode: u.roleCode }).subscribe({
      next: () => this.load(),
      error: (e) => this.error.set(e?.error?.detail ?? e?.error?.title ?? 'تعذر تحديث المستخدم.')
    });
  }
}
