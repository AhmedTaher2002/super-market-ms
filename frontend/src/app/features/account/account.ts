import { Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Api } from '../../core/api';
import { AuthService } from '../../core/auth.service';

interface Session { accessToken: string; accessExpiresAt: string; refreshToken: string; user: unknown; permissions: string[] }

@Component({
  selector: 'app-account',
  imports: [FormsModule],
  template: `
    <section class="card panel">
      <h1>حسابي</h1>
      <p class="muted">{{ auth.user()?.fullName }} · {{ auth.user()?.username }}</p>

      <h2>تغيير كلمة المرور</h2>
      @if (error()) { <p class="error">{{ error() }}</p> }
      @if (done()) { <p class="notice">تم تغيير كلمة المرور، وتم إنهاء الجلسات الأخرى.</p> }
      <form (ngSubmit)="submit()">
        <div class="field">
          <label for="cur">كلمة المرور الحالية</label>
          <input id="cur" name="cur" type="password" [(ngModel)]="current" autocomplete="current-password" required>
        </div>
        <div class="field">
          <label for="nw">كلمة المرور الجديدة (٨ أحرف على الأقل)</label>
          <input id="nw" name="nw" type="password" [(ngModel)]="next" autocomplete="new-password" required>
        </div>
        <div class="field">
          <label for="cf">تأكيد كلمة المرور الجديدة</label>
          <input id="cf" name="cf" type="password" [(ngModel)]="confirm" autocomplete="new-password" required>
        </div>
        @if (mismatch()) { <p class="error">كلمتا المرور الجديدتان غير متطابقتين.</p> }
        <button class="btn btn-primary" type="submit" [disabled]="busy() || !current || next.length < 8 || mismatch()">
          {{ busy() ? 'جارٍ الحفظ…' : 'حفظ كلمة المرور' }}
        </button>
      </form>
      <p class="muted small">بعد التغيير تُنهى الجلسات الأخرى، وتبقى هذه الجلسة مفتوحة.</p>
    </section>
  `,
  styles: [`
    .panel { padding: 1.5rem; max-width: 520px; }
    h1 { margin: 0 0 .25rem; font-size: 1.3rem; }
    h2 { margin: 1.5rem 0 .75rem; font-size: 1.05rem; }
    form { display: grid; gap: .25rem; }
    button { justify-self: start; margin-top: .5rem; }
    .small { font-size: .8rem; margin-top: 1rem; }
  `]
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
