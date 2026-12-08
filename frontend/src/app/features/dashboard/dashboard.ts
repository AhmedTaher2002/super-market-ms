import { Component, computed, inject } from '@angular/core';
import { AuthService } from '../../core/auth.service';

@Component({
  selector: 'app-dashboard',
  template: `
    <section class="card panel">
      <h1>مرحباً {{ auth.user()?.fullName }}</h1>
      <p class="muted">هذه نسخة الأساس: تسجيل الدخول، الصلاحيات، الترخيص، النسخ الاحتياطي وسجل النشاط. شاشات البيع والمخزون تأتي في المراحل التالية.</p>
      <div class="grid">
        <div class="tile">
          <span class="label">الدور</span>
          <strong>{{ auth.user()?.roleCode }}</strong>
        </div>
        <div class="tile">
          <span class="label">الصلاحيات الممنوحة</span>
          <strong class="num">{{ auth.permissions().length }}</strong>
        </div>
        @if (auth.licence(); as licence) {
          <div class="tile">
            <span class="label">المقاعد</span>
            <strong class="num">{{ licence.activeUsers }} / {{ licence.seats }}</strong>
          </div>
        }
        <div class="tile">
          <span class="label">آخر دخول</span>
          <strong class="num">{{ lastLogin() }}</strong>
        </div>
      </div>
    </section>
  `,
  styles: [`
    .panel { padding: 1.5rem; }
    h1 { margin: 0 0 .35rem; font-size: 1.4rem; }
    .grid { display: grid; grid-template-columns: repeat(auto-fit, minmax(160px, 1fr)); gap: .75rem; margin-top: 1.25rem; }
    .tile { background: var(--surface-2); border-radius: var(--radius-sm); padding: .9rem 1rem; display: flex; flex-direction: column; gap: .3rem; }
    .label { font-size: .8rem; color: var(--text-muted); font-weight: 600; }
    strong { font-size: 1.1rem; }
  `]
})
export class DashboardPage {
  protected readonly auth = inject(AuthService);
  protected readonly lastLogin = computed(() => {
    const raw = this.auth.user()?.lastLoginAt;
    if (!raw) return '—';
    return new Date(raw).toLocaleString('ar-EG', { dateStyle: 'medium', timeStyle: 'short' });
  });
}
