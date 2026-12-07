import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { Router, RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { TranslatePipe } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { MenuModule } from 'primeng/menu';
import { MenuItem } from 'primeng/api';
import { TooltipModule } from 'primeng/tooltip';
import { environment } from '../../environments/environment';
import { AuthStore } from '../core/auth/auth.store';
import { FeaturesService } from '../core/features/features.service';
import { LanguageService } from '../core/i18n/language.service';
import { NAVIGATION } from '../core/navigation/workspaces';
import { ThemeService } from '../core/theme/theme.service';
import { TranslateService } from '@ngx-translate/core';

/** App frame: side navigation (filtered by permission and module), top bar with language, theme and user menu. */
@Component({
  selector: 'app-shell',
  imports: [RouterOutlet, RouterLink, RouterLinkActive, TranslatePipe, ButtonModule, MenuModule, TooltipModule],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="app-shell" [class.collapsed]="collapsed()">
      <aside class="app-sidebar">
        <div class="app-brand">
          <img src="favicon.svg" alt="" width="28" height="28" />
          <span class="app-brand-name">{{ productName }}</span>
        </div>
        <nav>
          @for (section of sections(); track section.labelKey) {
            <div class="app-nav-section">{{ section.labelKey | translate }}</div>
            @for (item of section.items; track item.route) {
              <a class="app-nav-item" [routerLink]="item.route" routerLinkActive="active" [routerLinkActiveOptions]="{ exact: !!item.exact }"
                 [pTooltip]="collapsed() ? (item.labelKey | translate) : ''" tooltipPosition="right">
                <i [class]="item.icon"></i><span>{{ item.labelKey | translate }}</span>
              </a>
            }
          }
        </nav>
      </aside>
      <div class="app-main">
        <header class="app-topbar">
          <p-button icon="pi pi-bars" [text]="true" [rounded]="true" severity="secondary" (onClick)="collapsed.set(!collapsed())"
                    [ariaLabel]="'shell.toggleMenu' | translate" />
          <span class="app-spacer"></span>
          <p-button [label]="language.current() === 'ar' ? 'English' : 'العربية'" icon="pi pi-globe" [text]="true" severity="secondary"
                    (onClick)="language.toggle()" />
          <p-button [icon]="theme.mode() === 'dark' ? 'pi pi-sun' : 'pi pi-moon'" [text]="true" [rounded]="true" severity="secondary"
                    (onClick)="theme.toggle()" [ariaLabel]="'shell.theme' | translate" />
          <button type="button" class="app-user" (click)="userMenu.toggle($event)">
            <span class="app-avatar">{{ auth.initials() }}</span>
            <span class="app-user-name">{{ displayName() }}</span>
            <i class="pi pi-angle-down"></i>
          </button>
          <p-menu #userMenu [model]="userItems()" [popup]="true" appendTo="body" />
        </header>
        <main class="app-content">
          <router-outlet />
        </main>
      </div>
    </div>
  `
})
export class Shell {
  protected readonly auth = inject(AuthStore);
  protected readonly language = inject(LanguageService);
  protected readonly theme = inject(ThemeService);
  private readonly features = inject(FeaturesService);
  private readonly router = inject(Router);
  private readonly translate = inject(TranslateService);
  protected readonly productName = environment.productName;
  protected readonly collapsed = signal(false);

  protected readonly sections = computed(() => {
    this.auth.user();
    this.features.value();
    return NAVIGATION.map(s => ({
      ...s,
      items: s.items.filter(i => (!i.permission || this.auth.can(i.permission)) && (!i.module || this.features.hasModule(i.module)))
    })).filter(s => s.items.length > 0);
  });

  protected readonly displayName = computed(() => {
    const user = this.auth.user();
    return this.language.current() === 'ar' && user?.displayNameAr ? user.displayNameAr : user?.displayName ?? '';
  });

  protected readonly userItems = computed<MenuItem[]>(() => {
    this.language.current();
    return [
      { label: this.translate.instant('shell.account'), icon: 'pi pi-user', command: () => this.router.navigate(['/account']) },
      { separator: true },
      { label: this.translate.instant('shell.signOut'), icon: 'pi pi-sign-out', command: () => this.signOut() }
    ];
  });

  private async signOut(): Promise<void> {
    await this.auth.signOut();
    await this.router.navigate(['/login']);
  }
}
