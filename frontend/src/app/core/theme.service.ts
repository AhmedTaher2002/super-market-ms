import { Injectable, signal } from '@angular/core';

export type Theme = 'light' | 'dark';
export type Mode = 'light' | 'dark' | 'auto';

const clamp = (v: number, lo: number, hi: number) => Math.min(hi, Math.max(lo, v));
function hexToHsl(hex: string): [number, number, number] {
  const r = parseInt(hex.slice(1, 3), 16) / 255, g = parseInt(hex.slice(3, 5), 16) / 255, b = parseInt(hex.slice(5, 7), 16) / 255;
  const max = Math.max(r, g, b), min = Math.min(r, g, b); const l = (max + min) / 2;
  if (max === min) return [0, 0, Math.round(l * 100)];
  const d = max - min; const s = l > 0.5 ? d / (2 - max - min) : d / (max + min);
  const h = max === r ? (g - b) / d + (g < b ? 6 : 0) : max === g ? (b - r) / d + 2 : (r - g) / d + 4;
  return [Math.round(h * 60), Math.round(s * 100), Math.round(l * 100)];
}
function hslToHex(h: number, s: number, l: number): string {
  s /= 100; l /= 100; const k = (n: number) => (n + h / 30) % 12;
  const a = s * Math.min(l, 1 - l);
  const f = (n: number) => Math.round(255 * (l - a * Math.max(-1, Math.min(k(n) - 3, Math.min(9 - k(n), 1)))));
  return '#' + [f(0), f(8), f(4)].map((x) => x.toString(16).padStart(2, '0')).join('');
}
/** Derives the full palette scale (primary, hover, gradient, sidebar) from one base colour. */
export function derivePalette(base: string) {
  const [h, s, l] = hexToHsl(base);
  const dark = (amt: number, satCap = 60) => hslToHex(h, Math.min(s, satCap), clamp(l - amt, 4, 30));
  return {
    pri: base,
    pri2: hslToHex(h, s, clamp(l - 12, 6, 60)),
    link: base,
    ring: base + '59',
    grad: `linear-gradient(135deg,${hslToHex(h, clamp(s + 8, 0, 100), clamp(l + 13, 20, 74))},${base} 60%,${hslToHex(h, s, clamp(l - 27, 5, 45))})`,
    sideGrad: `linear-gradient(180deg,${dark(50)},${dark(58)} 70%,${dark(64)})`,
    darkPri: hslToHex(h, clamp(s + 8, 0, 92), clamp(l + 26, 40, 76)),
    darkLink: hslToHex(h, clamp(s + 12, 0, 92), clamp(l + 40, 55, 86)),
  };
}

/**
 * Light/dark theme and colour palette. Green is the house palette; the others are there for anyone who wants them.
 * A custom palette derives its whole scale from one picked colour. The choice is kept in this browser.
 */
@Injectable({ providedIn: 'root' })
export class ThemeService {
  private mq = matchMedia('(prefers-color-scheme: dark)');
  readonly mode = signal<Mode>((() => {
    const v = localStorage.getItem('themeMode');
    return v === 'light' || v === 'dark' || v === 'auto' ? v : 'auto';
  })());
  readonly theme = signal<Theme>(this.effective());
  readonly palettes = ['green', 'blue', 'teal', 'indigo', 'burgundy', 'graphite'];
  readonly palette = signal<string>(ThemeService.norm(localStorage.getItem('palette')));
  readonly customColor = signal<string>(
    /^#[0-9a-f]{6}$/i.test(localStorage.getItem('customColor') || '') ? localStorage.getItem('customColor')!.toLowerCase() : '#0f5f4e',
  );

  private static norm(v: string | null): string {
    v = v === 'emerald' ? 'green' : v === 'purple' ? 'indigo' : v;
    return ['green', 'blue', 'teal', 'indigo', 'burgundy', 'graphite', 'custom'].includes(v || '') ? v! : 'green';
  }

  constructor() {
    this.apply();
    this.mq.addEventListener?.('change', () => {
      if (this.mode() === 'auto') { this.theme.set(this.effective()); this.apply(); }
    });
  }

  setMode(m: Mode) {
    this.mode.set(m);
    localStorage.setItem('themeMode', m);
    this.theme.set(this.effective());
    this.apply();
  }

  setPalette(v: string) {
    this.palette.set(v);
    localStorage.setItem('palette', v);
    this.apply();
  }

  /** Pick the custom colour: applies live; pass persist=false while the picker is still being dragged. */
  setCustomColor(hex: string, persist = true) {
    hex = hex.toLowerCase();
    this.customColor.set(hex);
    this.palette.set('custom');
    localStorage.setItem('customColor', hex);
    localStorage.setItem('palette', 'custom');
    this.apply();
    if (!persist) return;
  }

  private effective(): Theme {
    const m = this.mode();
    return m === 'auto' ? (this.mq.matches ? 'dark' : 'light') : m;
  }

  private apply() {
    const root = document.documentElement;
    root.dataset['theme'] = this.theme();
    root.dataset['palette'] = this.palette();
    const st = root.style;
    if (this.palette() === 'custom') {
      const v = derivePalette(this.customColor());
      const dk = this.theme() === 'dark';
      st.setProperty('--pri', dk ? v.darkPri : v.pri);
      st.setProperty('--pri2', v.pri2);
      st.setProperty('--link', dk ? v.darkLink : v.link);
      st.setProperty('--ring', v.ring);
      st.setProperty('--grad', v.grad);
      st.setProperty('--side-grad', v.sideGrad);
    } else {
      ['--pri', '--pri2', '--link', '--ring', '--grad', '--side-grad'].forEach((k) => st.removeProperty(k));
    }
  }
}
