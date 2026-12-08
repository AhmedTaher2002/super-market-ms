import { Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Api } from '../../core/api';

interface BusinessSetting {
  legalName: string; tradeName: string; currency: string; defaultTaxRate: number;
  allowNegativeStock: boolean; shadowModeEnabled: boolean; defaultLanguage: string;
}

@Component({
  selector: 'app-settings',
  imports: [FormsModule],
  template: `
    <section class="card panel">
      <h1>إعدادات المنشأة</h1>
      @if (error()) { <p class="error">{{ error() }}</p> }
      @if (model(); as m) {
        <form (ngSubmit)="save()">
          <div class="field"><label for="ln">الاسم القانوني</label><input id="ln" [(ngModel)]="m.legalName" name="ln"></div>
          <div class="field"><label for="tn">الاسم التجاري</label><input id="tn" [(ngModel)]="m.tradeName" name="tn"></div>
          <div class="field"><label for="cu">العملة</label><input id="cu" [(ngModel)]="m.currency" name="cu"></div>
          <div class="field"><label for="tx">نسبة الضريبة الافتراضية %</label><input id="tx" type="number" step="0.01" [(ngModel)]="m.defaultTaxRate" name="tx"></div>
          <label class="check"><input type="checkbox" [(ngModel)]="m.allowNegativeStock" name="neg"> السماح بالرصيد السالب</label>
          <label class="check"><input type="checkbox" [(ngModel)]="m.shadowModeEnabled" name="sh"> تشغيل البيع الاحتياطي (shadow mode)</label>
          <div class="field"><label for="lg">اللغة الافتراضية</label>
            <select id="lg" [(ngModel)]="m.defaultLanguage" name="lg"><option value="ar">العربية</option><option value="en">English</option></select>
          </div>
          <button class="btn btn-primary" type="submit">حفظ</button>
        </form>
      }
    </section>
  `,
  styles: [`
    .panel { padding: 1.5rem; max-width: 620px; }
    h1 { margin: 0 0 1rem; font-size: 1.3rem; }
    .check { display: flex; align-items: center; gap: .5rem; margin: .35rem 0 .9rem; font-size: .925rem; }
    button { margin-top: .5rem; }
  `]
})
export class SettingsPage {
  private api = inject(Api);
  readonly model = signal<BusinessSetting | null>(null);
  readonly error = signal('');

  constructor() {
    this.api.get<{ settings: BusinessSetting | null }>('/settings').subscribe({
      next: (r) => this.model.set(r.settings ?? { legalName: '', tradeName: '', currency: 'EGP', defaultTaxRate: 14, allowNegativeStock: false, shadowModeEnabled: false, defaultLanguage: 'ar' }),
      error: (e) => this.error.set(e?.error?.detail ?? 'تعذر تحميل الإعدادات.')
    });
  }

  save() {
    const m = this.model();
    if (!m) return;
    this.api.put('/settings', m).subscribe({
      next: () => this.error.set(''),
      error: (e) => this.error.set(e?.error?.detail ?? 'تعذر حفظ الإعدادات.')
    });
  }
}
