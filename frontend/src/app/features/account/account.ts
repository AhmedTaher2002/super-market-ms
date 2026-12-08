import { Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Api } from '../../core/api';
import { AuthService } from '../../core/auth.service';

interface Session { accessToken: string; accessExpiresAt: string; refreshToken: string; user: unknown; permissions: string[] }

@Component({
  selector: 'app-account',
  imports: [FormsModule],
  template: `
    <section class="ds-sec">
      <h1>حسابي</h1>
      <p class="muted">{{ auth.user()?.fullName }} · {{ auth.user()?.username }}</p>

      <h2>تغيير كلمة المرور</h2>
      @if (error()) { <p class="ds-error">{{ error() }}</p> }
      @if (done()) { <p class="notice">تم تغيير كلمة المرور، وتم إنهاء الجلسات الأخرى.</p> }
      <form (ngSubmit)="submit()">
        <div class="ds-field">
          <label for="cur">كلمة المرور الحالية</label>
          <input id="cur" name="cur" type="password" [(ngModel)]="current" autocomplete="current-password" required>
        </div>
        <div class="ds-field">
          <label for="nw">كلمة المرور الجديدة (٨ أحرف على الأقل)</label>
          <input id="nw" name="nw" type="password" [(ngModel)]="next" autocomplete="new-password" required>
        </div>
        <div class="ds-field">
          <label for="cf">تأكيد كلمة المرور الجديدة</label>
          <input id="cf" name="cf" type="password" [(ngModel)]="confirm" autocomplete="new-password" required>
        </div>
        @if (mismatch()) { <p class="ds-error">كلمتا المرور الجديدتان غير متطابقتين.</p> }
        <button class="ds-btn ds-primary" type="submit" [disabled]="busy() || !current || next.length < 8 || mismatch()">
          {{ busy() ? 'جارٍ الحفظ…' : 'حفظ كلمة المرور' }}
        </button>
      </form>
      <p class="muted small">بعد التغيير تُنهى الجلسات الأخرى، وتبقى هذه الجلسة مفتوحة.</p>
    </section>
  `
})
export class AccountPage {
  protected readonly auth = inject(AuthService);
  private api = inject(Api);

  current = '';
  next = '';
  confirm = '';
  readonly busy = signal(false);
  readonly error = signal('');
  readonly done = signal(false);

  mismatch() { return this.confirm.length > 0 && this.next !== this.confirm; }

  submit() {
    if (this.mismatch()) return;
    this.busy.set(true); this.error.set(''); this.done.set(false);
    this.api.post<Session>('/auth/change-password', { currentPassword: this.current, newPassword: this.next }).subscribe({
      next: (session) => {
        this.busy.set(false);
        if (session?.accessToken) this.auth.store(session as never);
        this.current = ''; this.next = ''; this.confirm = '';
        this.done.set(true);
      },
      error: (e) => { this.busy.set(false); this.error.set(e?.error?.detail ?? e?.error?.title ?? 'تعذر تغيير كلمة المرور.'); }
    });
  }
}
