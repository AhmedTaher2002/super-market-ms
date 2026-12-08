import { Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { AuthService } from '../../core/auth.service';
import { AuthHeroComponent } from '../../shared/auth-hero';

@Component({
  selector: 'app-login',
  imports: [FormsModule, RouterLink, AuthHeroComponent],
  template: `
    <div class="auth-split">
      <app-auth-hero />
      <div class="auth-pane">
        <form class="card login-card" (ngSubmit)="submit()">
          <span class="eyebrow"><i class="fa-solid fa-cart-shopping" aria-hidden="true"></i>مرحبًا بعودتك</span>
          <div class="brand" aria-hidden="true"><img class="brand-logo" src="logo.svg" alt="" width="52" height="52"></div>
          <h1>تسجيل دخول السوبر ماركت</h1>

          <label>اسم المستخدم أو البريد الإلكتروني
            <input name="u" [(ngModel)]="username" autocomplete="username" required>
          </label>
          <label>كلمة المرور
            <span class="pw-wrap">
              <input name="p" [type]="showPw() ? 'text' : 'password'" [(ngModel)]="password" autocomplete="current-password" required>
              <span role="button" tabindex="0" class="pw-eye" (click)="showPw.set(!showPw())" (keydown.enter)="showPw.set(!showPw()); $event.preventDefault()" (keydown.space)="showPw.set(!showPw()); $event.preventDefault()" [attr.aria-label]="showPw() ? 'إخفاء كلمة المرور' : 'إظهار كلمة المرور'" [attr.aria-pressed]="showPw()">
                <i class="fa-solid" [class.fa-eye]="!showPw()" [class.fa-eye-slash]="showPw()" aria-hidden="true"></i>
              </span>
            </span>
          </label>

          @if (error()) { <p class="err" role="alert">{{ error() }}</p> }
          <button [disabled]="busy() || !username || !password">{{ busy() ? 'جارٍ الدخول…' : 'دخول' }}</button>

          @if (needsSetup()) {
            <p class="setup-hint">لم تُنشئ حساب المزوّد بعد؟ <a routerLink="/setup">أعد الإعداد من هنا</a></p>
          }
        </form>

        <footer class="login-foot">
          <img src="logo.svg" alt="Dev Squad Solutions" width="34" height="34">
          <div><strong>Dev Squad Solutions</strong> · برمج. حُلّ. ابتكر.</div>
          <div class="ds-links">
            <a href="https://www.facebook.com/DEVSquadSolutions" target="_blank" rel="noopener noreferrer">فيسبوك</a>
            <a href="https://www.linkedin.com/company/dev-squad-solutions/" target="_blank" rel="noopener noreferrer">لينكدإن</a>
            <a href="https://dev-squad-orpin.vercel.app/" target="_blank" rel="noopener noreferrer">الموقع الإلكتروني</a>
            <a href="mailto:devsquadsolutions@gmail.com">devsquadsolutions&#64;gmail.com</a>
          </div>
        </footer>
      </div>
    </div>
  `,
})
export class LoginPage {
  private auth = inject(AuthService);
  private router = inject(Router);

  username = '';
  password = '';
  readonly showPw = signal(false);
  readonly busy = signal(false);
  readonly error = signal('');
  readonly needsSetup = signal(false);

  constructor() {
    this.auth.setupStatus().subscribe({
      next: (s) => this.needsSetup.set(s.needsSuperAdmin),
      error: () => this.needsSetup.set(false),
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
          error: () => void this.router.navigateByUrl('/'),
        });
      },
      error: (err) => {
        this.busy.set(false);
        this.error.set(err?.error?.detail ?? 'تعذر تسجيل الدخول. تحقق من البيانات.');
      },
    });
  }
}
