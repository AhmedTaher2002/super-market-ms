import { Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Api } from '../../core/api';
import { AuthService } from '../../core/auth.service';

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
    <section class="ds-sec">
      <header class="page-head">
        <h1>المستخدمون</h1>
        <span class="muted num">{{ data()?.activeUsers }} / {{ data()?.seats }} مقعد مستخدم</span>
      </header>
      @if (error()) { <p class="ds-error">{{ error() }}</p> }
      <table class="ds-table">
        <thead><tr><th>الاسم</th><th>اسم المستخدم</th><th>الدور</th><th>الحالة</th><th></th></tr></thead>
        <tbody>
          @for (u of data()?.users ?? []; track u.id) {
            <tr>
              <td data-label="الاسم">{{ u.fullName }}</td>
              <td data-label="اسم المستخدم" class="num">{{ u.username }}</td>
              <td data-label="الدور">{{ roleLabel(u.roleCode) }}</td>
              <td data-label="الحالة"><span class="badge" [class.badge-ok]="u.isActive" [class.badge-off]="!u.isActive">{{ u.isActive ? 'نشط' : 'موقوف' }}</span></td>
              <td data-label="">
                @if (u.roleCode !== 'Owner') {
                  <button class="ds-btn ds-secondary" type="button" (click)="toggle(u)">{{ u.isActive ? 'إيقاف' : 'تنشيط' }}</button>
                }
              </td>
            </tr>
          }
        </tbody>
      </table>
      @if (isSuperAdmin() && !hasOwner()) {
        <h2>إنشاء حساب المالك</h2>
        <p class="muted small">المالك يُنشأ مرة واحدة من حساب المزوّد، وله كل صلاحيات المنشأة.</p>
        <form class="ds-card ds-fields" (ngSubmit)="createOwner()">
          <div class="ds-field"><label for="ofn">الاسم الكامل</label><input id="ofn" [(ngModel)]="ownerFullName" name="ofn"></div>
          <div class="ds-field"><label for="oun">اسم المستخدم</label><input id="oun" [(ngModel)]="ownerUsername" name="oun" required></div>
          <div class="ds-field"><label for="opw">كلمة المرور</label><input id="opw" type="password" [(ngModel)]="ownerPassword" name="opw" required></div>
          <div class="ds-field"><label for="oem">البريد الإلكتروني</label><input id="oem" type="email" [(ngModel)]="ownerEmail" name="oem"></div>
          <button class="ds-btn ds-primary" type="submit" [disabled]="busy() || !ownerUsername || ownerPassword.length < 8">إنشاء المالك</button>
        </form>
      }

      <h2>إضافة مستخدم</h2>
      <form class="ds-card ds-fields" (ngSubmit)="create()">
        <div class="ds-field"><label for="fn">الاسم الكامل</label><input id="fn" [(ngModel)]="fullName" name="fn"></div>
        <div class="ds-field"><label for="un">اسم المستخدم</label><input id="un" [(ngModel)]="username" name="un" required></div>
        <div class="ds-field"><label for="pw">كلمة المرور</label><input id="pw" type="password" [(ngModel)]="password" name="pw" required></div>
        <div class="ds-field"><label for="rl">الدور</label>
          <select id="rl" [(ngModel)]="roleCode" name="rl">
            @for (r of roles; track r[0]) { <option [value]="r[0]">{{ r[1] }}</option> }
          </select>
        </div>
        <button class="ds-btn ds-primary" type="submit" [disabled]="busy() || !username || password.length < 8">إضافة</button>
      </form>
    </section>
  `
})
export class UsersPage {
  private api = inject(Api);
  private auth = inject(AuthService);
  readonly roles = ROLES;
  readonly isSuperAdmin = computed(() => this.auth.isSuperAdmin());
  /** The owner is created once, from the vendor account, so the form disappears as soon as one exists. */
  readonly hasOwner = computed(() => (this.data()?.users ?? []).some((u) => u.roleCode === 'Owner'));
  readonly data = signal<UsersResponse | null>(null);
  readonly error = signal('');
  readonly busy = signal(false);

  fullName = ''; username = ''; password = ''; roleCode = 'Cashier';
  ownerFullName = ''; ownerUsername = ''; ownerPassword = ''; ownerEmail = '';

  constructor() { this.load(); }

  load() {
    this.api.get<UsersResponse>('/users').subscribe({
      next: (d) => this.data.set(d),
      error: (e) => this.error.set(e?.error?.detail ?? 'تعذر تحميل المستخدمين.')
    });
  }

  roleLabel(code: string) { return code === 'Owner' ? 'المالك' : (ROLES.find((r) => r[0] === code)?.[1] ?? code); }

  create() {
    this.busy.set(true); this.error.set('');
    this.api.post('/users', { username: this.username.trim(), password: this.password, fullName: this.fullName.trim(), roleCode: this.roleCode, email: null }).subscribe({
      next: () => { this.busy.set(false); this.username = ''; this.password = ''; this.fullName = ''; this.load(); },
      error: (e) => { this.busy.set(false); this.error.set(e?.error?.detail ?? e?.error?.title ?? 'تعذر إضافة المستخدم.'); }
    });
  }

  createOwner() {
    this.busy.set(true); this.error.set('');
    this.api.post('/platform/owner', {
      username: this.ownerUsername.trim(), password: this.ownerPassword,
      fullName: this.ownerFullName.trim(), email: this.ownerEmail.trim() || null
    }).subscribe({
      next: () => { this.busy.set(false); this.ownerUsername = ''; this.ownerPassword = ''; this.ownerFullName = ''; this.ownerEmail = ''; this.load(); },
      error: (e) => { this.busy.set(false); this.error.set(e?.error?.detail ?? e?.error?.title ?? 'تعذر إنشاء حساب المالك.'); }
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
