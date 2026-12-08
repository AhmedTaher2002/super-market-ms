import { Injectable, computed, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { Api, MeResponse, Session, SessionUser } from './api';

const TOKEN_KEY = 'sm.access';
const REFRESH_KEY = 'sm.refresh';

@Injectable({ providedIn: 'root' })
export class AuthService {
  private api = inject(Api);
  private router = inject(Router);

  readonly user = signal<SessionUser | null>(null);
  readonly permissions = signal<string[]>([]);
  readonly hiddenScreens = signal<string[]>([]);
  readonly licence = signal<{ seats: number; activeUsers: number; canManage: boolean } | null>(null);
  readonly isSignedIn = computed(() => this.user() !== null);
  readonly isSuperAdmin = computed(() => this.user()?.roleCode === 'SuperAdmin');
  readonly isOwner = computed(() => this.user()?.roleCode === 'Owner');

  get token(): string | null { return localStorage.getItem(TOKEN_KEY); }
  get refreshToken(): string | null { return localStorage.getItem(REFRESH_KEY); }

  can(permission: string): boolean { return this.permissions().includes(permission); }
  sees(screen: string): boolean { return !this.hiddenScreens().includes(screen); }

  store(session: Session) {
    localStorage.setItem(TOKEN_KEY, session.accessToken);
    localStorage.setItem(REFRESH_KEY, session.refreshToken);
    this.user.set(session.user);
    this.permissions.set(session.permissions);
  }

  login(usernameOrEmail: string, password: string) {
    return this.api.post<Session>('/auth/login', { usernameOrEmail, password });
  }

  setup(username: string, password: string, fullName: string) {
    return this.api.post<Session>('/auth/setup', { username, password, fullName, setupToken: null });
  }

  setupStatus() { return this.api.get<{ needsSuperAdmin: boolean; needsOwner: boolean }>('/auth/setup/status'); }

  loadMe() { return this.api.get<MeResponse>('/auth/me'); }

  applyMe(me: MeResponse) {
    this.user.set(me.user);
    this.permissions.set(me.permissions);
    this.hiddenScreens.set(me.hiddenScreens ?? []);
    this.licence.set(me.licence);
  }

  refresh() {
    const token = this.refreshToken;
    if (!token) return null;
    return this.api.post<Session>('/auth/refresh', { refreshToken: token });
  }

  async logout() {
    this.clear();
    await this.router.navigateByUrl('/login');
  }

  clear() {
    localStorage.removeItem(TOKEN_KEY);
    localStorage.removeItem(REFRESH_KEY);
    this.user.set(null);
    this.permissions.set([]);
    this.hiddenScreens.set([]);
  }
}
