import { Injectable, computed, inject, signal } from '@angular/core';
import { Me, SignInResponse } from '../api/models';
import { AuthApi } from './auth.api';

/**
 * The signed-in user. The access token stays in memory only (never localStorage); a reload restores the session through the HttpOnly
 * refresh cookie.
 */
@Injectable({ providedIn: 'root' })
export class AuthStore {
  private readonly api = inject(AuthApi);
  private refreshing: Promise<boolean> | null = null;

  readonly user = signal<Me | null>(null);
  readonly accessToken = signal<string | null>(null);
  readonly initials = computed(() =>
    (this.user()?.displayName ?? '?').split(' ').filter(Boolean).slice(0, 2).map(p => p[0]).join('').toUpperCase());

  async initialize(): Promise<void> {
    await this.refresh();
  }

  can(permission: string): boolean {
    return this.user()?.permissions.includes(permission) ?? false;
  }

  apply(response: SignInResponse): void {
    if (response.status === 'Succeeded' && response.user) {
      this.user.set(response.user);
      this.accessToken.set(response.accessToken ?? null);
    }
  }

  /** One refresh at a time; concurrent 401s wait for the same attempt. */
  refresh(): Promise<boolean> {
    this.refreshing ??= this.api.refresh()
      .then(r => { this.apply(r); return true; })
      .catch(() => { this.clear(); return false; })
      .finally(() => (this.refreshing = null));
    return this.refreshing;
  }

  async reloadMe(): Promise<void> {
    this.user.set(await this.api.me());
  }

  async signOut(): Promise<void> {
    try {
      await this.api.logout();
    } finally {
      this.clear();
    }
  }

  private clear(): void {
    this.user.set(null);
    this.accessToken.set(null);
  }
}
