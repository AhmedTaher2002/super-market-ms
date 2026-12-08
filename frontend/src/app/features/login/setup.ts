import { Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { AuthService } from '../../core/auth.service';

@Component({
  selector: 'app-setup',
  imports: [FormsModule, RouterLink],
  template: `
    <main class="auth">
      <section class="card panel">
        <h1>إعداد أول مرة</h1>
        <p class="muted">يُنشئ هذا الحساب حساب المزوّد (Super Admin) فقط. المالك يُنشأ بعده من شاشة الترخيص.</p>
        <form (ngSubmit)="submit()">
          <div class="field"><label for="n">الاسم</label><input id="n" name="n" [(ngModel)]="fullName"></div>
          <div class="field"><label for="u">اسم المستخدم</label><input id="u" name="u" [(ngModel)]="username" required></div>
          <div class="field"><label for="p">كلمة المرور (8 أحرف على الأقل)</label><input id="p" name="p" type="password" [(ngModel)]="password" required></div>
          @if (error()) { <p class="error">{{ error() }}</p> }
          <button class="btn btn-primary" type="submit" [disabled]="busy() || !username || password.length < 8">
            {{ busy() ? 'جارٍ الإنشاء…' : 'إنشاء حساب المزوّد' }}
          </button>
        </form>
        <p class="muted" style="margin-top:1rem"><a routerLink="/login">عودة لتسجيل الدخول</a></p>
      </section>
    </main>
  `,
  styles: [`
    .auth { min-height: 100vh; display: grid; place-items: center; padding: 1.25rem; }
    .panel { width: min(460px, 100%); padding: 1.75rem; }
    h1 { margin: 0 0 .25rem; font-size: 1.35rem; }
    form { margin-top: 1.25rem; }
    button { width: 100%; margin-top: .5rem; }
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

  submit() {
    this.busy.set(true);
    this.error.set('');
    this.auth.setup(this.username.trim(), this.password, this.fullName.trim() || 'Super Admin').subscribe({
      next: (session) => { this.auth.store(session); void this.router.navigateByUrl('/'); },
      error: (err) => { this.busy.set(false); this.error.set(err?.error?.detail ?? 'تعذر إنشاء الحساب.'); }
    });
  }
}
