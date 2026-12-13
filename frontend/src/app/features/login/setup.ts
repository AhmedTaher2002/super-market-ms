import { Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { AuthService } from '../../core/auth.service';
import { AuthHeroComponent } from '../../shared/auth-hero';

type SetupState = 'checking' | 'open' | 'closed' | 'unreachable';

@Component({
  selector: 'app-setup',
  imports: [FormsModule, RouterLink, AuthHeroComponent],
  template: `
    <div class="auth-split">
      <app-auth-hero />
      <div class="auth-pane">
        @switch (state()) {
          @case ('checking') {
            <section class="card login-card setup-card" aria-busy="true">
              <div class="ds-loading" role="status" aria-live="polite">
                <span class="ds-skel"></span>
                <span class="ds-skel ds-skel-short"></span>
                <span class="ds-skel"></span>
              </div>
              <p class="muted setup-note">جارٍ التحقق من حالة الإعداد…</p>
            </section>
          }

          @case ('closed') {
            <section class="card login-card setup-card">
              <span class="eyebrow"><i class="fa-solid fa-circle-check" aria-hidden="true"></i>تم الإعداد</span>
              <div class="brand" aria-hidden="true"><img class="brand-logo" src="logo.svg" alt="" width="52" height="52"></div>
              <h1>حساب المزوّد موجود بالفعل</h1>
              <p class="muted setup-note">هذه الشاشة تعمل مرة واحدة على تثبيت جديد. سجّل الدخول بحسابك للمتابعة.</p>
              <a class="ds-btn ds-primary auth-submit" routerLink="/login">تسجيل الدخول</a>
            </section>
          }

          @case ('unreachable') {
            <section class="card login-card setup-card">
              <span class="eyebrow"><i class="fa-solid fa-triangle-exclamation" aria-hidden="true"></i>تعذر التحقق</span>
              <h1>لم نتمكن من قراءة حالة الإعداد</h1>
              <p class="muted setup-note">تعذر الوصول إلى الخادم. تحقق من الاتصال ثم أعد المحاولة.</p>
              <button class="ds-btn ds-primary auth-submit" type="button" (click)="check()">أعد المحاولة</button>
            </section>
          }

          @default {
            <form class="card login-card setup-card" (ngSubmit)="submit()">
              <span class="eyebrow"><i class="fa-solid fa-key" aria-hidden="true"></i>الخطوة الأولى</span>
              <div class="brand" aria-hidden="true"><img class="brand-logo" src="logo.svg" alt="" width="52" height="52"></div>
              <h1>إعداد حساب المزوّد</h1>
              <p class="muted setup-note">هذا الحساب يُنشئ المزوّد فقط، ويُضاف المالك بعده من شاشة الترخيص.</p>

              <div class="ds-field">
                <label class="ds-label" for="fullName">الاسم الكامل</label>
                <input class="ds-input" id="fullName" name="n" [(ngModel)]="fullName" maxlength="120" autocomplete="name" required>
              </div>
              <div class="ds-field">
                <label class="ds-label" for="username">اسم المستخدم</label>
                <input class="ds-input" id="username" name="u" [(ngModel)]="username" maxlength="120" autocomplete="username" required>
              </div>
              <div class="ds-field">
                <label class="ds-label" for="password">كلمة المرور</label>
                <span class="pw-wrap">
                  <input class="ds-input" id="password" name="p" [type]="showPw() ? 'text' : 'password'" [(ngModel)]="password" minlength="8" autocomplete="new-password" required aria-describedby="pw-rule">
                  <span role="button" tabindex="0" class="pw-eye" (click)="showPw.set(!showPw())" (keydown.enter)="showPw.set(!showPw()); $event.preventDefault()" (keydown.space)="showPw.set(!showPw()); $event.preventDefault()" [attr.aria-label]="showPw() ? 'إخفاء كلمة المرور' : 'إظهار كلمة المرور'" [attr.aria-pressed]="showPw()">
                    <i class="fa-solid" [class.fa-eye]="!showPw()" [class.fa-eye-slash]="showPw()" aria-hidden="true"></i>
                  </span>
                </span>
                <small class="ds-hint" id="pw-rule">٨ أحرف على الأقل.</small>
              </div>
              <div class="ds-field">
                <label class="ds-label" for="confirm">تأكيد كلمة المرور</label>
                <input class="ds-input" id="confirm" name="c" type="password" [(ngModel)]="confirm" autocomplete="new-password" required>
              </div>

              @if (mismatch()) { <p class="err" role="alert">كلمتا المرور غير متطابقتين.</p> }
              @if (error()) { <p class="err" role="alert">{{ error() }}</p> }

              <button class="ds-btn ds-primary auth-submit" [disabled]="busy() || !username || !fullName || password.length < 8 || mismatch()">
                {{ busy() ? 'جارٍ الإنشاء…' : 'إنشاء حساب المزوّد' }}
              </button>

              <p class="setup-hint">لديك حساب؟ <a routerLink="/login">سجّل الدخول</a></p>
            </form>
          }
        }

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
export class SetupPage {
  private auth = inject(AuthService);
  private router = inject(Router);

  fullName = '';
  username = '';
  password = '';
  confirm = '';
  readonly showPw = signal(false);
  readonly busy = signal(false);
  readonly error = signal('');
  /** Nothing interactive is shown until the server has answered: an install that is already set up must never paint a form it will refuse. */
  readonly state = signal<SetupState>('checking');
  // A method, not a computed(): `confirm` and `password` are plain properties, and a computed only recomputes when
  // a signal it read changes, so the mismatch warning would keep whatever it first saw.
  mismatch(): boolean { return this.confirm.length > 0 && this.confirm !== this.password; }

  constructor() {
    this.check();
  }

  check() {
    this.state.set('checking');
    this.auth.setupStatus().subscribe({
      next: (s) => this.state.set(s.needsSuperAdmin ? 'open' : 'closed'),
      error: () => this.state.set('unreachable'),
    });
  }

  submit() {
    if (this.state() !== 'open') return;
    this.busy.set(true);
    this.error.set('');
    this.auth.setup(this.username.trim(), this.password, this.fullName.trim()).subscribe({
      next: (session) => {
        try {
          this.auth.store(session);
        } catch {
          this.busy.set(false);
          this.error.set('تم إنشاء الحساب، لكن المتصفح منع حفظ الجلسة. اسمح بالتخزين لهذا الموقع ثم سجّل الدخول.');
          return;
        }
        this.router.navigateByUrl('/').catch(() => {
          this.busy.set(false);
          this.error.set('تم إنشاء الحساب. سجّل الدخول للمتابعة.');
        });
      },
      error: (err) => {
        this.busy.set(false);
        const detail = String(err?.error?.detail ?? '');
        // Someone else finished the setup while this form was open: show the finished state, not a failing form.
        if (err?.status === 409 || /already|موجود|منشأ|created/i.test(detail)) {
          this.state.set('closed');
          return;
        }
        this.error.set(detail || 'تعذر إنشاء الحساب.');
      },
    });
  }
}
