import { Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { AuthService } from '../../core/auth.service';

@Component({
  selector: 'app-login',
  imports: [FormsModule, RouterLink],
  template: `
    <main class="auth">
      <section class="card panel">
        <h1>نظام إدارة السوبر ماركت</h1>
        <p class="muted">سجّل الدخول للمتابعة</p>
        <form (ngSubmit)="submit()">
          <div class="field">
            <label for="u">اسم المستخدم أو البريد</label>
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
          <p class="muted" style="margin-top:1rem">لم يُنشأ حساب المزوّد بعد. <a routerLink="/setup">إعداد أول مرة</a></p>
        }
      </section>
    </main>
  `,
  styles: [`
    .auth { min-height: 100vh; display: grid; place-items: center; padding: 1.25rem; }
    .panel { width: min(420px, 100%); padding: 1.75rem; }
    h1 { margin: 0 0 .25rem; font-size: 1.35rem; }
    p { margin-top: 0; }
    form { margin-top: 1.25rem; }
    button { width: 100%; margin-top: .5rem; }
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
        this.auth.store(session);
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
