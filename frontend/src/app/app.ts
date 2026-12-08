import { Component, HostListener, computed, effect, inject, signal } from '@angular/core';
import { NavigationEnd, Router, RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { AuthService } from './core/auth.service';
import { ThemeService } from './core/theme.service';
import { Crumb, crumbFor, visibleNav } from './core/navigation';

@Component({
  selector: 'app-root',
  imports: [RouterOutlet, RouterLink, RouterLinkActive],
  template: `
    @if (auth.isSignedIn() && !isAuthRoute()) {
      <div class="shell" [class.hz]="layout() === 'horizontal'" [class.mini]="layout() === 'mini'">
        <div class="scrim" [class.show]="menuOpen()" (click)="menuOpen.set(false)"></div>
        <aside class="side" [class.open]="menuOpen()">
          <a class="brand" routerLink="/"><img src="logo.svg" alt="" width="34" height="34"><span>السوبر ماركت</span></a>
          <nav aria-label="القائمة الرئيسية" (click)="menuOpen.set(false); openGrp.set(null)">
            @for (s of nav(); track s.label) {
              <div class="grp" [class.open]="openGrp() === s.label" [class.closed]="!hz() && closed().includes(s.label)">
                <div class="sec" role="button" tabindex="0" [attr.aria-expanded]="hz() ? openGrp() === s.label : !closed().includes(s.label)"
                     (click)="toggleGrp(s.label, $event)" (keydown.enter)="toggleGrp(s.label, $event)" (keydown.space)="toggleGrp(s.label, $event)"
                     (mouseenter)="hoverGrp(s.label)">
                  <i class="fa-solid grp-ico" [class]="s.icon" aria-hidden="true"></i>{{ s.label }}
                  <i class="chev fa-solid fa-chevron-down" aria-hidden="true"></i>
                </div>
                <div class="grp-links">
                  @for (l of s.links; track l.path) {
                    <a [routerLink]="l.path" routerLinkActive="on" [routerLinkActiveOptions]="{ exact: l.path === '/' || !!l.exact }" [attr.title]="layout() === 'mini' ? l.label : null">
                      <i class="fa-solid" [class]="l.icon" aria-hidden="true"></i><span>{{ l.label }}</span>
                    </a>
                  }
                </div>
              </div>
            }
          </nav>
          <footer class="side-foot">
            <div class="ds-head"><img src="logo.svg" alt="" width="26" height="26"><strong>Dev Squad Solutions</strong></div>
            <div class="ds-tag">برمج. حُلّ. ابتكر.</div>
            <div class="ds-links">
              <a href="https://www.facebook.com/DEVSquadSolutions" target="_blank" rel="noopener noreferrer">فيسبوك</a>
              <a href="https://www.linkedin.com/company/dev-squad-solutions/" target="_blank" rel="noopener noreferrer">لينكدإن</a>
              <a href="https://dev-squad-orpin.vercel.app/" target="_blank" rel="noopener noreferrer">الموقع الإلكتروني</a>
            </div>
          </footer>
        </aside>

        <div class="body">
          <header class="topbar">
            <button class="burger" (click)="menuOpen.set(!menuOpen())" aria-label="القائمة" [attr.aria-expanded]="menuOpen()">
              <i class="fa-solid fa-bars" aria-hidden="true"></i>
            </button>
            <span class="sp"></span>
            <div class="tb-pop">
              <button class="user-btn" (click)="togglePop('user', $event)" aria-haspopup="menu" [attr.aria-expanded]="pop() === 'user'" title="قائمة المستخدم">
                <span class="u-avatar" aria-hidden="true"><i class="fa-solid fa-user"></i></span>
                <span class="u-name">{{ auth.user()?.fullName || roleLabel() }}</span>
                <i class="fa-solid fa-chevron-down u-chev" aria-hidden="true"></i>
              </button>
              @if (pop() === 'user') {
                <div class="tb-menu user-menu" role="menu" (click)="$event.stopPropagation()" aria-label="قائمة المستخدم">
                  <div class="um-head"><strong>{{ auth.user()?.fullName }}</strong><span class="muted">{{ roleLabel() }}</span></div>
                  <a role="menuitem" class="um-item ic" routerLink="/account" (click)="pop.set(null)">
                    <i class="fa-solid fa-id-card" aria-hidden="true"></i><span>بيانات الحساب</span>
                  </a>
                  <div class="um-sec" role="group" aria-label="الوضع">
                    <span class="um-lbl">الوضع</span>
                    <div class="um-seg">
                      <button type="button" role="menuitemradio" class="mode-opt" data-mode="light" [attr.aria-checked]="theme.mode() === 'light'" [class.on]="theme.mode() === 'light'" (click)="theme.setMode('light')"><i class="fa-solid fa-sun" aria-hidden="true"></i><span>فاتح</span></button>
                      <button type="button" role="menuitemradio" class="mode-opt" data-mode="dark" [attr.aria-checked]="theme.mode() === 'dark'" [class.on]="theme.mode() === 'dark'" (click)="theme.setMode('dark')"><i class="fa-solid fa-moon" aria-hidden="true"></i><span>داكن</span></button>
                      <button type="button" role="menuitemradio" class="mode-opt" data-mode="auto" [attr.aria-checked]="theme.mode() === 'auto'" [class.on]="theme.mode() === 'auto'" title="يتبع إعداد الجهاز" (click)="theme.setMode('auto')"><i class="fa-solid fa-circle-half-stroke" aria-hidden="true"></i><span>تلقائي</span></button>
                    </div>
                  </div>
                  <div class="um-sec" role="group" aria-label="لون الواجهة">
                    <span class="um-lbl">لون الواجهة</span>
                    <div class="um-pal">
                      @for (p of theme.palettes; track p) {
                        <button type="button" role="menuitemradio" [attr.aria-checked]="p === theme.palette()" class="tb-sw pal-opt" [class.on]="p === theme.palette()" [attr.data-pal]="p" [attr.aria-label]="paletteLabel(p)" [title]="paletteLabel(p)" (click)="theme.setPalette(p)"><i class="dot" [attr.data-pal]="p" aria-hidden="true"></i></button>
                      }
                      <label class="tb-sw pal-opt custom-sw" [class.on]="theme.palette() === 'custom'" role="menuitemradio" [attr.aria-checked]="theme.palette() === 'custom'" title="لون مخصص">
                        <i class="dot" data-pal="custom" aria-hidden="true"></i>
                        <input type="color" class="sr-only" data-pal-input aria-label="لون مخصص" [value]="theme.customColor()" (input)="theme.setCustomColor($any($event.target).value, false)" (change)="theme.setCustomColor($any($event.target).value)">
                      </label>
                    </div>
                  </div>
                  <button type="button" role="menuitem" class="um-item ic" (click)="toggleLayout(); pop.set(null)">
                    <i class="fa-solid" [class.fa-table-columns]="layout() === 'vertical'" [class.fa-grip-lines]="layout() === 'horizontal'" [class.fa-bars-staggered]="layout() === 'mini'" aria-hidden="true"></i>
                    <span>{{ layout() === 'vertical' ? 'قائمة أفقية' : layout() === 'horizontal' ? 'شريط أيقونات' : 'قائمة جانبية' }}</span>
                  </button>
                  <button type="button" role="menuitem" class="um-item danger" (click)="auth.logout()">
                    <i class="fa-solid fa-right-from-bracket" aria-hidden="true"></i><span>تسجيل الخروج</span>
                  </button>
                </div>
              }
            </div>
          </header>

          @if (crumb(); as c) {
            <nav class="crumbs" aria-label="مسار الصفحة">
              <ol>
                <li><a routerLink="/">السوبر ماركت</a></li>
                @if (c.section) { <li>{{ c.section }}</li> }
                <li aria-current="page">{{ c.label }}</li>
              </ol>
            </nav>
          }
          <main><router-outlet /></main>
        </div>
      </div>
    } @else {
      <main><router-outlet /></main>
    }
  `,
  styleUrl: './app.css',
})
export class App {
  protected readonly auth = inject(AuthService);
  protected readonly theme = inject(ThemeService);
  private router = inject(Router);

  readonly nav = computed(() => visibleNav(this.auth));
  readonly crumb = signal<Crumb | null>(null);
  readonly url = signal('');
  readonly isAuthRoute = computed(() => this.url() === '/login' || this.url() === '/setup');
  readonly menuOpen = signal(false);
  readonly pop = signal<'user' | null>(null);
  readonly openGrp = signal<string | null>(null);
  readonly closed = signal<string[]>(this.readClosed());
  readonly layout = signal<'vertical' | 'horizontal' | 'mini'>(
    (['vertical', 'horizontal', 'mini'].find((v) => v === localStorage.getItem('layout')) as 'vertical' | 'horizontal' | 'mini') ?? 'vertical',
  );

  constructor() {
    this.setUrl(this.router.url);
    this.router.events.subscribe((e) => {
      if (e instanceof NavigationEnd) this.setUrl(e.urlAfterRedirects);
    });
    effect(() => {
      const c = this.crumb();
      document.title = c ? `${c.label} - السوبر ماركت` : 'نظام إدارة السوبر ماركت';
    });
  }

  private setUrl(url: string) {
    this.url.set(url.split('?')[0]);
    this.crumb.set(crumbFor(url));
    this.revealGroup(this.url());
  }

  roleLabel(): string {
    const r = this.auth.user()?.roleCode;
    return r === 'SuperAdmin' ? 'مدير المنصة' : r === 'Owner' ? 'المالك' : r === 'Administrator' ? 'مدير' : r === 'Cashier' ? 'كاشير' : (r ?? '');
  }

  paletteLabel(p: string): string {
    return ({ green: 'أخضر', blue: 'أزرق', teal: 'تركوازي', indigo: 'نيلي', burgundy: 'نبيتي', graphite: 'رمادي' } as Record<string, string>)[p] ?? p;
  }

  hz(): boolean {
    return this.layout() === 'horizontal' && matchMedia('(min-width:1024px)').matches;
  }

  toggleGrp(k: string, e: Event) {
    e.stopPropagation();
    if (e.type === 'keydown') e.preventDefault();
    if (this.hz()) { this.openGrp.set(this.openGrp() === k ? null : k); return; }
    const next = this.closed().includes(k) ? this.closed().filter((x) => x !== k) : [...this.closed(), k];
    this.closed.set(next);
    localStorage.setItem('navClosed', JSON.stringify(next));
  }

  /** The group holding the page you are on is always open, so a remembered collapse never hides the current screen. */
  private revealGroup(url: string) {
    const g = this.nav().find((s) => s.links.some((l) => (l.path === '/' ? url === '/' : url.startsWith(l.path))));
    if (g && this.closed().includes(g.label)) {
      const next = this.closed().filter((x) => x !== g.label);
      this.closed.set(next);
      localStorage.setItem('navClosed', JSON.stringify(next));
    }
  }

  hoverGrp(k: string) {
    if (this.hz() && this.openGrp() && this.openGrp() !== k) this.openGrp.set(k);
  }

  togglePop(k: 'user', e: Event) {
    e.stopPropagation();
    this.pop.set(this.pop() === k ? null : k);
  }

  toggleLayout() {
    this.openGrp.set(null);
    const v = this.layout() === 'vertical' ? 'horizontal' : this.layout() === 'horizontal' ? 'mini' : 'vertical';
    this.layout.set(v);
    localStorage.setItem('layout', v);
  }

  @HostListener('document:click') closeGrp() {
    this.openGrp.set(null);
    this.pop.set(null);
  }

  @HostListener('document:keydown.escape') escGrp() {
    this.openGrp.set(null);
    this.pop.set(null);
    this.menuOpen.set(false);
  }

  private readClosed(): string[] {
    try { return JSON.parse(localStorage.getItem('navClosed') ?? '[]') as string[]; } catch { return []; }
  }
}
