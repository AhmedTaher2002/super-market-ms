import { Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Api } from '../../core/api';

interface LicenceInfo { seats: number; activeUsers: number; note?: string | null }
interface CeilingInfo { allowed: string[]; catalogue: { key: string; area: string; labelAr: string; allowed: boolean }[] }

@Component({
  selector: 'app-licence',
  imports: [FormsModule],
  template: `
    <section class="card panel">
      <h1>الترخيص</h1>
      <p class="muted">شاشة المزوّد: عدد المقاعد، وحدود الصلاحيات التي يجوز للمالك منحها، وإنشاء حساب المالك.</p>
      @if (error()) { <p class="error">{{ error() }}</p> }
      @if (licence(); as l) {
        <div class="row">
          <div class="tile"><span class="label">المقاعد</span><strong class="num">{{ l.seats }}</strong></div>
          <div class="tile"><span class="label">المستخدمون النشطون</span><strong class="num">{{ l.activeUsers }}</strong></div>
        </div>
        <form class="inline" (ngSubmit)="saveSeats()">
          <div class="field"><label for="seats">عدد المقاعد</label><input id="seats" type="number" min="1" [(ngModel)]="seats" name="seats"></div>
          <button class="btn btn-primary" type="submit">حفظ المقاعد</button>
        </form>
      }
      <h2>إنشاء حساب المالك</h2>
      <form class="inline" (ngSubmit)="createOwner()">
        <div class="field"><label for="on">الاسم</label><input id="on" [(ngModel)]="ownerName" name="on"></div>
        <div class="field"><label for="ou">اسم المستخدم</label><input id="ou" [(ngModel)]="ownerUser" name="ou"></div>
        <div class="field"><label for="op">كلمة المرور</label><input id="op" type="password" [(ngModel)]="ownerPass" name="op"></div>
        <button class="btn btn-primary" type="submit" [disabled]="!ownerUser || ownerPass.length < 8">إنشاء</button>
      </form>
      <h2>حدود الصلاحيات</h2>
      <p class="muted">ما لا يُعلَّم هنا لا يستطيع المالك منحه لأي مستخدم.</p>
      <div class="grid">
        @for (p of ceiling()?.catalogue ?? []; track p.key) {
          <label class="check"><input type="checkbox" [checked]="p.allowed" (change)="toggle(p.key)" [attr.aria-label]="p.labelAr"> {{ p.labelAr }}</label>
        }
      </div>
      <button class="btn btn-primary" type="button" (click)="saveCeiling()">حفظ الحدود</button>
    </section>
  `,
  styles: [`
    .panel { padding: 1.5rem; }
    h1 { margin: 0 0 .25rem; font-size: 1.3rem; }
    h2 { margin: 1.5rem 0 .5rem; font-size: 1.05rem; }
    .row { display: grid; grid-template-columns: repeat(auto-fit, minmax(150px, 1fr)); gap: .75rem; margin: 1rem 0; }
    .tile { background: var(--surface-2); border-radius: var(--radius-sm); padding: .8rem 1rem; display: flex; flex-direction: column; gap: .25rem; }
    .label { font-size: .8rem; color: var(--text-muted); font-weight: 600; }
    .inline { display: grid; grid-template-columns: repeat(auto-fit, minmax(160px, 1fr)); gap: .75rem; align-items: end; }
    .inline .field { margin: 0; }
    .grid { display: grid; grid-template-columns: repeat(auto-fit, minmax(200px, 1fr)); gap: .35rem; margin: .5rem 0 1rem; }
    .check { display: flex; align-items: center; gap: .45rem; font-size: .9rem; }
  `]
})
export class LicencePage {
  private api = inject(Api);
  readonly licence = signal<LicenceInfo | null>(null);
  readonly ceiling = signal<CeilingInfo | null>(null);
  readonly error = signal('');

  seats = 10; ownerName = ''; ownerUser = ''; ownerPass = '';

  constructor() { this.load(); }

  load() {
    this.api.get<LicenceInfo>('/platform/license').subscribe({ next: (l) => { this.licence.set(l); this.seats = l.seats; }, error: (e) => this.error.set(e?.error?.detail ?? 'تعذر تحميل الترخيص.') });
    this.api.get<CeilingInfo>('/platform/permission-ceiling').subscribe({ next: (c) => this.ceiling.set(c), error: () => {} });
  }

  saveSeats() {
    this.api.put('/platform/license', { seatCount: this.seats, note: null }).subscribe({
      next: () => this.load(),
      error: (e) => this.error.set(e?.error?.detail ?? e?.error?.title ?? 'تعذر حفظ المقاعد.')
    });
  }

  createOwner() {
    this.error.set('');
    this.api.post('/platform/owner', { username: this.ownerUser.trim(), password: this.ownerPass, fullName: this.ownerName.trim(), email: null }).subscribe({
      next: () => { this.ownerUser = ''; this.ownerPass = ''; this.ownerName = ''; this.load(); },
      error: (e) => this.error.set(e?.error?.detail ?? e?.error?.title ?? 'تعذر إنشاء المالك.')
    });
  }

  toggle(key: string) {
    const c = this.ceiling();
    if (!c) return;
    const allowed = c.allowed.includes(key) ? c.allowed.filter((k) => k !== key) : [...c.allowed, key];
    this.ceiling.set({ allowed, catalogue: c.catalogue.map((p) => ({ ...p, allowed: allowed.includes(p.key) })) });
  }

  saveCeiling() {
    const c = this.ceiling();
    if (!c) return;
    this.api.put('/platform/permission-ceiling', { keys: c.allowed }).subscribe({
      next: () => this.load(),
      error: (e) => this.error.set(e?.error?.detail ?? 'تعذر حفظ الحدود.')
    });
  }
}
