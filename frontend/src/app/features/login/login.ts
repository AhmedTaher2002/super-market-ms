import { Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { AuthService } from '../../core/auth.service';
import { AuthLayout } from './auth-layout';

@Component({
  selector: 'app-login',
  imports: [FormsModule, RouterLink, AuthLayout],
  template: `
    <app-auth-layout>
      <section class="card panel">
        <p class="eyebrow">مرحبًا بعودتك 👋</p>
        <h1>تسجيل دخول السوبر ماركت</h1>
        <form (ngSubmit)="submit()">
          <div class="field">
            <label for="u">اسم المستخدم أو البريد الإلكتروني</label>
            <input id="u" name="u" [(ngModel)]="username" autocomplete="username" required>
          </div>
          <div class="field">
            <label for="p">كلمة المرور</label>
            <input id="p" name="p" type="password" [(ngModel)]="password" autocomplete="current-password" required>
          </div>
          @if (error()) { <p class="error">{{ error() }}</p> }
          <button class="btn btn-primary" type="submit" [disabled]="busy() || !username || !password">
            {{ busy() ? 'جارٍ الدخول…' : 'دخول' }}
          </button>
        </form>
        @if (needsSetup()) {
          <p class="setup-hint">لم تُنشئ حساب المزوّد بعد؟ <a routerLink="/setup">أعد الإعداد من هنا</a></p>
        }
      </section>
    </app-auth-layout>
  `,
  styles: [`
    .panel { padding: 1.9rem; }
    .eyebrow { margin: 0 0 .35rem; font-size: .8rem; color: var(--text-muted); font-weight: 600; }
    h1 { margin: 0 0 1.25rem; font-size: 1.3rem; line-height: 1.4; }
    button { width: 100%; margin-top: .35rem; }
    .setup-hint { margin: 1.1rem 0 0; font-size: .875rem; color: var(--text-muted); }
    @media (max-width: 420px) { .panel { padding: 1.35rem; } }
  `]
})
export class LoginPage {
  private auth = inject(AuthService);
  private router = inject(Router);

  username = '';
  password = '';
  readonly busy = signal(false);
  readonly error = signal('');
  readonly needsSetup = signal(false);

  constructor() {
    this.auth.setupStatus().subscribe({
      next: (s) => this.needsSetup.set(s.needsSuperAdmin),
      error: () => this.needsSetup.set(false)
    });
  }

  submit() {
    this.busy.set(true);
    this.error.set('');
    this.auth.login(this.username.trim(), this.password).subscribe({
      next: (session) => {
        try {
          this.auth.store(session);
        } catch {
          this.busy.set(false);
          this.error.set('تعذر حفظ الجلسة في المتصفح. اسمح بالتخزين لهذا الموقع وأعد المحاولة.');
          return;
        }
        this.auth.loadMe().subscribe({
          next: (me) => { this.auth.applyMe(me); void this.router.navigateByUrl('/'); },
          error: () => void this.router.navigateByUrl('/')
        });
      },
      error: (err) => {
        this.busy.set(false);
        this.error.set(err?.error?.detail ?? 'تعذر تسجيل الدخول. تحقق من البيانات.');
      }
    });
  }
}
