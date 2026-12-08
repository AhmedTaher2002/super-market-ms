import { Component } from '@angular/core';

/** Brand panel for the sign-in and first-run setup screens: supermarket illustration, headline and three feature cards. Decorative art is hidden from assistive tech. */
@Component({
  selector: 'app-auth-hero',
  template: `
    <section class="auth-hero" aria-labelledby="hero-title">
      <div class="hero-top">
        <img src="logo.svg" alt="" width="40" height="40">
        <div><strong>السوبر ماركت</strong><small>إدارة سوبر ماركت متكاملة</small></div>
      </div>

      <div class="hero-art" aria-hidden="true">
        <svg viewBox="0 0 440 300" role="presentation" focusable="false">
          <defs>
            <linearGradient id="hg1" x1="0" y1="0" x2="1" y2="1"><stop offset="0" stop-color="#3fbf9f" /><stop offset="1" stop-color="#0f5f4e" /></linearGradient>
            <linearGradient id="hg2" x1="0" y1="0" x2="1" y2="1"><stop offset="0" stop-color="#f0c76a" /><stop offset="1" stop-color="#c58a1a" /></linearGradient>
          </defs>
          <circle cx="220" cy="150" r="118" fill="#ffffff12" />
          <circle cx="220" cy="150" r="84" fill="#ffffff14" />

          <!-- shopping basket -->
          <g transform="translate(220 168)">
            <path d="M-96 -34h192l-22 74a16 16 0 0 1-15 11H-59a16 16 0 0 1-15-11z" fill="#ffffff" fill-opacity=".94" />
            <path d="M-96 -34h192l-6 20H-90z" fill="url(#hg1)" opacity=".9" />
            <path d="M-46 -34c0-30 20-50 46-50s46 20 46 50" fill="none" stroke="#fff" stroke-width="9" stroke-linecap="round" opacity=".9" />
            <path d="M-74 4h148M-66 22h132" stroke="#0f5f4e" stroke-width="5" stroke-linecap="round" opacity=".28" />
          </g>

          <!-- goods going in -->
          <g transform="translate(132 96) rotate(-12)">
            <rect x="-26" y="-32" width="52" height="64" rx="8" fill="#fff" />
            <rect x="-26" y="-8" width="52" height="18" fill="url(#hg2)" />
            <path d="M-14 -40h28l6 8h-40z" fill="#dbe6ee" />
          </g>
          <g transform="translate(306 88) rotate(10)">
            <rect x="-24" y="-30" width="48" height="60" rx="8" fill="#fff" />
            <circle cx="0" cy="-4" r="13" fill="url(#hg1)" />
          </g>

          <!-- price tag -->
          <g transform="translate(330 214) rotate(-8)">
            <path d="M-40 -22h50l24 22-24 22h-50z" fill="url(#hg2)" />
            <circle cx="6" cy="0" r="6" fill="#fff" opacity=".9" />
          </g>

          <!-- scale and coins -->
          <g transform="translate(96 224)">
            <rect x="-34" y="-10" width="68" height="12" rx="6" fill="#ffffffd9" />
            <path d="M-18 -10v-16h36v16" fill="none" stroke="#ffffffd9" stroke-width="5" stroke-linejoin="round" />
            <circle cx="-46" cy="14" r="10" fill="#fff" opacity=".85" />
            <circle cx="-24" cy="18" r="7" fill="url(#hg2)" />
          </g>

          <g fill="none" stroke="#ffffffd9" stroke-width="5" stroke-linecap="round" opacity=".8">
            <path d="M60 60c14-10 30-10 44 0" />
            <path d="M352 138c16 6 26 20 26 38" />
          </g>
          <circle cx="64" cy="52" r="8" fill="#fff" opacity=".8" />
          <circle cx="384" cy="186" r="9" fill="url(#hg2)" />
        </svg>
      </div>

      <p class="hero-title" id="hero-title">سوقك، منظّم وتحت السيطرة.</p>
      <p class="hero-sub">المبيعات والمخزون والمشتريات والتقارير في مكان واحد، مع سجل واضح لكل إجراء.</p>
      <ul class="hero-feats">
        <li><i class="fa-solid fa-barcode" aria-hidden="true"></i><span>نقطة بيع سريعة بالباركود</span></li>
        <li><i class="fa-solid fa-truck-ramp-box" aria-hidden="true"></i><span>مشتريات واستلام بضبط الفائض</span></li>
        <li><i class="fa-solid fa-chart-column" aria-hidden="true"></i><span>مخزون وتقارير لحظية</span></li>
      </ul>
      <div class="hero-foot">© 2026 Dev Squad Solutions · برمج. حُلّ. ابتكر.</div>
    </section>
  `,
})
export class AuthHeroComponent {}
