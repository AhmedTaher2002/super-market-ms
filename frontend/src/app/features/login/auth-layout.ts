import { Component } from '@angular/core';

@Component({
  selector: 'app-auth-layout',
  template: `
    <main class="auth">
      <section class="story">
        <div class="story-top">
          <span class="mark">SM</span>
          <span class="story-brand">
            <strong>السوبر ماركت</strong>
            <small>إدارة سوبر ماركت متكاملة</small>
          </span>
        </div>

        <div class="story-body">
          <svg class="art" viewBox="0 0 260 180" role="img" aria-label="سلة مشتريات">
            <defs>
              <linearGradient id="basket" x1="0" y1="0" x2="0" y2="1">
                <stop offset="0" stop-color="#ffffff" stop-opacity=".95" />
                <stop offset="1" stop-color="#d7e9e1" stop-opacity=".9" />
              </linearGradient>
            </defs>
            <ellipse cx="130" cy="150" rx="88" ry="12" fill="#000" opacity=".14" />
            <circle cx="52" cy="46" r="17" fill="#e9a23b" opacity=".85" />
            <circle cx="214" cy="60" r="11" fill="#8fd3bb" opacity=".8" />
            <circle cx="196" cy="30" r="7" fill="#e9a23b" opacity=".7" />
            <rect x="74" y="52" width="30" height="42" rx="7" fill="#8fd3bb" />
            <rect x="112" y="40" width="26" height="54" rx="7" fill="#ffffff" opacity=".92" />
            <rect x="146" y="56" width="30" height="38" rx="7" fill="#e9a23b" />
            <path d="M58 92h146l-16 46a12 12 0 0 1-11 8H85a12 12 0 0 1-11-8z" fill="url(#basket)" />
            <path d="M96 92c0-18 14-30 34-30s34 12 34 30" fill="none" stroke="#ffffff" stroke-width="6" stroke-linecap="round" opacity=".85" />
            <path d="M76 112h112M82 128h100" stroke="#0f5f4e" stroke-width="4" stroke-linecap="round" opacity=".35" />
          </svg>

          <h2>سوقك، منظّم وتحت السيطرة.</h2>
          <p class="lede">المبيعات والمخزون والمشتريات والتقارير في مكان واحد، مع سجل واضح لكل إجراء.</p>

          <ul class="features">
            <li>
              <span class="tile" aria-hidden="true">
                <svg viewBox="0 0 24 24" width="20" height="20"><path d="M3 5v14M7 5v14M11 5v14M15 5v14M19 5v14" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" /></svg>
              </span>
              <span>نقطة بيع سريعة بالباركود</span>
            </li>
            <li>
              <span class="tile" aria-hidden="true">
                <svg viewBox="0 0 24 24" width="20" height="20"><path d="M3 7h11v9H3zM14 10h4l3 3v3h-7z" fill="none" stroke="currentColor" stroke-width="1.7" stroke-linejoin="round" /><circle cx="7" cy="18" r="1.7" fill="currentColor" /><circle cx="17" cy="18" r="1.7" fill="currentColor" /></svg>
              </span>
              <span>مشتريات واستلام بضبط الفائض</span>
            </li>
            <li>
              <span class="tile" aria-hidden="true">
                <svg viewBox="0 0 24 24" width="20" height="20"><path d="M4 19V9M10 19V5M16 19v-7M22 19H2" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" /></svg>
              </span>
              <span>مخزون وتقارير لحظية</span>
            </li>
          </ul>
        </div>

        <p class="story-foot">© 2026 Dev Squad Solutions · برمج. حُلّ. ابتكر.</p>
      </section>

      <section class="pane">
        <div class="card-slot">
          <ng-content />
        </div>
        <footer class="site">
          <span class="mark small">SM</span>
          <div class="site-lines">
            <p class="site-brand">Dev Squad Solutions · برمج. حُلّ. ابتكر.</p>
            <p class="site-links">
              <span>فيسبوك</span>
              <span>لينكدإن</span>
              <span>الموقع الإلكتروني</span>
              <a href="mailto:devsquadsolutions@gmail.com">devsquadsolutions&#64;gmail.com</a>
            </p>
          </div>
        </footer>
      </section>
    </main>
  `,
  styles: [`
    :host { display: block; }
    .auth { min-height: 100vh; display: grid; grid-template-columns: minmax(0, 1fr) minmax(0, 1fr); background: var(--bg); }

    .story {
      position: relative; overflow: hidden; padding: 2rem 2.5rem 1.75rem;
      display: flex; flex-direction: column; gap: 1.5rem;
      background: radial-gradient(120% 90% at 85% 8%, #16705b 0%, #0f5f4e 42%, #0a3b31 100%);
      color: #eaf5f0;
    }
    .story::after {
      content: ""; position: absolute; inset-inline-start: -140px; bottom: -160px; width: 420px; height: 420px;
      border-radius: 50%; background: rgba(233,162,59,.14);
    }
    .story-top { display: flex; align-items: center; gap: .75rem; }
    .mark {
      display: grid; place-items: center; width: 2.6rem; height: 2.6rem; border-radius: 12px;
      background: rgba(255,255,255,.14); border: 1px solid rgba(255,255,255,.22);
      font-weight: 800; font-size: .9rem; letter-spacing: .04em; color: #fff;
    }
    .mark.small { width: 2.1rem; height: 2.1rem; border-radius: 10px; background: var(--brand); border-color: var(--brand); color: var(--brand-text); font-size: .75rem; }
    .story-brand { display: grid; line-height: 1.25; }
    .story-brand strong { font-size: 1.05rem; }
    .story-brand small { color: rgba(234,245,240,.72); font-size: .8rem; }

    .story-body { margin-top: auto; margin-bottom: auto; display: grid; gap: 1rem; }
    .art { width: min(260px, 70%); height: auto; align-self: end; }
    h2 { margin: 0; font-size: clamp(1.35rem, 2.2vw, 1.9rem); line-height: 1.35; }
    .lede { margin: 0; max-width: 40ch; color: rgba(234,245,240,.82); font-size: .95rem; line-height: 1.7; }

    .features { list-style: none; margin: .5rem 0 0; padding: 0; display: grid; gap: .6rem; }
    .features li {
      display: flex; align-items: center; gap: .75rem; padding: .7rem .85rem;
      background: rgba(255,255,255,.07); border: 1px solid rgba(255,255,255,.12);
      border-radius: 10px; font-size: .95rem; font-weight: 600;
    }
    .tile { display: grid; place-items: center; width: 2rem; height: 2rem; border-radius: 8px; background: rgba(233,162,59,.22); color: #f3c07a; flex: none; }
    .story-foot { margin: 0; font-size: .78rem; color: rgba(234,245,240,.6); }

    .pane { display: flex; flex-direction: column; justify-content: center; align-items: center; gap: 1.5rem; padding: 2rem 1.5rem; }
    .card-slot { width: min(430px, 100%); }

    .site { display: flex; align-items: center; gap: .75rem; width: min(430px, 100%); }
    .site-lines { display: grid; gap: .15rem; }
    .site-brand { margin: 0; font-size: .78rem; color: var(--text-muted); }
    .site-links { margin: 0; display: flex; flex-wrap: wrap; gap: .55rem; font-size: .75rem; color: var(--text-muted); }
    .site-links a { color: var(--text-muted); text-decoration: none; }
    .site-links a:hover { color: var(--brand); }

    @media (max-width: 900px) {
      .auth { grid-template-columns: 1fr; }
      .pane { order: 1; padding: 1.5rem 1rem 1.75rem; }
      .story { order: 2; padding: 1.5rem 1.25rem; gap: 1rem; }
      .art { display: none; }
      .story-body { gap: .75rem; }
      .story-foot { display: none; }
    }
    @media (max-width: 420px) {
      .features li { font-size: .875rem; padding: .6rem .7rem; }
    }
  `]
})
export class AuthLayout {}
