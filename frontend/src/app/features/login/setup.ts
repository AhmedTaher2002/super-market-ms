import { Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { AuthService } from '../../core/auth.service';
import { AuthLayout } from './auth-layout';

@Component({
  selector: 'app-setup',
  imports: [FormsModule, RouterLink, AuthLayout],
  template: `
    <app-auth-layout>
      <section class="card panel">
        <p class="eyebrow">الخطوة الأولى</p>
        <h1>إعداد حساب المزوّد</h1>
        <p class="lede">هذا الحساب يُنشئ المزوّد فقط، ويُضاف المالك بعده من شاشة الترخيص.</p>
        <form (ngSubmit)="submit()">
          <div class="field"><label for="n">الاسم الكامل</label><input id="n" name="n" [(ngModel)]="fullName" autocomplete="name"></div>
          <div class="field"><label for="u">اسم المستخدم</label><input id="u" name="u" [(ngModel)]="username" autocomplete="username" required></div>
          <div class="field"><label for="p">كلمة المرور (٨ أحرف على الأقل)</label><input id="p" name="p" type="password" [(ngModel)]="password" autocomplete="new-password" required></div>
          @if (error()) { <p class="error">{{ error() }}</p> }
          <button class="btn btn-primary" type="submit" [disabled]="busy() || alreadyDone() || !username || password.length < 8">
            {{ busy() ? 'جارٍ الإنشاء…' : 'إنشاء حساب المزوّد' }}
          </button>
        </form>
        @if (alreadyDone()) {
          <p class="notice">حساب المزوّد موجود بالفعل. <a routerLink="/login">تسجيل الدخول</a></p>
        }
        <p class="back"><a routerLink="/login">العودة إلى تسجيل الدخول</a></p>
      </section>
    </app-auth-layout>
  `,
  styles: [`
    .panel { padding: 1.9rem; }
    .eyebrow { margin: 0 0 .35rem; font-size: .8rem; color: var(--text-muted); font-weight: 600; }
    h1 { margin: 0 0 .4rem; font-size: 1.3rem; line-height: 1.4; }
    .lede { margin: 0 0 1.15rem; font-size: .875rem; color: var(--text-muted); line-height: 1.7; }
    button { width: 100%; margin-top: .35rem; }
    .back { margin: 1.1rem 0 0; font-size: .875rem; }
    @media (max-width: 420px) { .panel { padding: 1.35rem; } }
  `]
})
export class SetupPage {
  private auth = inject(AuthService);
  private router = inject(Router);

  fullName = '';
  username = '';
  password = '';
  readonly busy = signal(false);
  readonly error = signal('');
  readonly alreadyDone = signal(false);

  constructor() {
    this.auth.setupStatus().subscribe({
      next: (s) => this.alreadyDone.set(!s.needsSuperAdmin),
      error: () => this.alreadyDone.set(false)
    });
  }

  submit() {
    this.busy.set(true);
    this.error.set('');
    this.auth.setup(this.username.trim(), this.password, this.fullName.trim() || 'Super Admin').subscribe({
      next: (session) => {
        try {
          this.auth.store(session);
        } catch {
          this.busy.set(false);
          this.error.set('تم إنشاء الحساب، لكن المتصفح منع حفظ الجلسة. اسمح بالتخزين لهذا الموقع ثم سجّل الدخول.');
          return;
        }
        this.router.navigateByUrl('/').catch(() => { this.busy.set(false); this.error.set('تم إنشاء الحساب. سجّل الدخول للمتابعة.'); });
      },
      error: (err) => { this.busy.set(false); this.error.set(err?.error?.detail ?? 'تعذر إنشاء الحساب.'); }
    });
  }
}
