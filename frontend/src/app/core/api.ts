import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';

export const API_BASE = '/api/v1';

@Injectable({ providedIn: 'root' })
export class Api {
  private http = inject(HttpClient);
  get<T>(path: string, params?: Record<string, string | number>) {
    let p = new HttpParams();
    for (const [k, v] of Object.entries(params ?? {})) p = p.set(k, String(v));
    return this.http.get<T>(`${API_BASE}${path}`, { params: p });
  }
  post<T>(path: string, body: unknown) { return this.http.post<T>(`${API_BASE}${path}`, body); }
  patch<T>(path: string, body: unknown) { return this.http.patch<T>(`${API_BASE}${path}`, body); }
  put<T>(path: string, body: unknown) { return this.http.put<T>(`${API_BASE}${path}`, body); }
  del<T>(path: string) { return this.http.delete<T>(`${API_BASE}${path}`); }
}

export interface SessionUser { id: number; username: string; fullName: string; roleCode: string; email?: string | null; lastLoginAt?: string | null }
export interface Session { accessToken: string; accessExpiresAt: string; refreshToken: string; user: SessionUser; permissions: string[] }
export interface MeResponse {
  user: SessionUser;
  permissions: string[];
  hiddenScreens: string[];
  licence: { seats: number; activeUsers: number; canManage: boolean };
}
