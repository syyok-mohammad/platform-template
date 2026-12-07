import { Injectable, inject, signal } from '@angular/core';
import { Api } from '../api/api';
import { Features } from '../api/models';

/** What the backend has switched on (modules, AI, iauth, local accounts, TOTP). Read at start-up, never baked into the build. */
@Injectable({ providedIn: 'root' })
export class FeaturesService {
  private readonly api = inject(Api);
  readonly value = signal<Features>({ modules: [], features: {} });

  async load(): Promise<void> {
    try {
      this.value.set(await this.api.get<Features>('/platform/features'));
    } catch {
      // Backend not reachable yet: the login page shows the error.
    }
  }

  enabled(name: string): boolean {
    return this.value().features[name]?.enabled ?? false;
  }

  hasModule(name: string): boolean {
    return this.value().modules.includes(name);
  }

  setting<T>(feature: string, key: string): T | undefined {
    return this.value().features[feature]?.settings[key] as T | undefined;
  }
}
