import { ChangeDetectionStrategy, Component, computed, inject } from '@angular/core';
import { RouterLink } from '@angular/router';
import { TranslatePipe } from '@ngx-translate/core';
import { TagModule } from 'primeng/tag';
import { AuthStore } from '../../core/auth/auth.store';
import { FeaturesService } from '../../core/features/features.service';
import { LanguageService } from '../../core/i18n/language.service';

@Component({
  selector: 'app-home',
  imports: [RouterLink, TranslatePipe, TagModule],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="page-header">
      <div>
        <h1>{{ 'home.welcome' | translate: { name: name() } }}</h1>
        <p class="muted">{{ 'home.intro' | translate }}</p>
      </div>
    </div>
    <div class="tiles">
      @if (auth.can('sample.read')) {
        <a class="tile app-card" routerLink="/dashboard"><i class="pi pi-chart-bar"></i><strong>{{ 'nav.dashboard' | translate }}</strong>
          <span class="muted">{{ 'home.dashboardHint' | translate }}</span></a>
        <a class="tile app-card" routerLink="/requests"><i class="pi pi-list"></i><strong>{{ 'nav.requests' | translate }}</strong>
          <span class="muted">{{ 'home.requestsHint' | translate }}</span></a>
      }
      @if (auth.can('assistant.use') && features.enabled('ai')) {
        <a class="tile app-card" routerLink="/assistant"><i class="pi pi-sparkles"></i><strong>{{ 'nav.assistant' | translate }}</strong>
          <span class="muted">{{ 'home.assistantHint' | translate }}</span></a>
      }
    </div>
    <section class="app-card mt-4">
      <h2>{{ 'home.features' | translate }}</h2>
      <div class="feature-tags">
        @for (f of featureList(); track f.name) {
          <p-tag [value]="f.name" [severity]="f.enabled ? 'success' : 'secondary'" [icon]="f.enabled ? 'pi pi-check' : 'pi pi-minus'" />
        }
      </div>
    </section>
  `
})
export class HomePage {
  protected readonly auth = inject(AuthStore);
  protected readonly features = inject(FeaturesService);
  private readonly language = inject(LanguageService);
  protected readonly name = computed(() => {
    const u = this.auth.user();
    return this.language.current() === 'ar' && u?.displayNameAr ? u.displayNameAr : u?.displayName ?? '';
  });
  protected readonly featureList = computed(() =>
    Object.entries(this.features.value().features).map(([name, f]) => ({ name, enabled: f.enabled })));
}
