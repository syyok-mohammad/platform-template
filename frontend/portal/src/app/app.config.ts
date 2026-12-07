import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { ApplicationConfig, inject, provideAppInitializer, provideBrowserGlobalErrorListeners, provideZonelessChangeDetection } from '@angular/core';
import { provideRouter, withComponentInputBinding } from '@angular/router';
import { provideTranslateService } from '@ngx-translate/core';
import { provideTranslateHttpLoader } from '@ngx-translate/http-loader';
import { MessageService } from 'primeng/api';
import { providePrimeNG } from 'primeng/config';
import { routes } from './app.routes';
import { authInterceptor } from './core/auth/auth.guard';
import { AuthStore } from './core/auth/auth.store';
import { FeaturesService } from './core/features/features.service';
import { LanguageService } from './core/i18n/language.service';
import { AppPreset } from './core/theme/preset';
import { ThemeService } from './core/theme/theme.service';

export const appConfig: ApplicationConfig = {
  providers: [
    provideBrowserGlobalErrorListeners(),
    provideZonelessChangeDetection(),
    provideRouter(routes, withComponentInputBinding()),
    provideHttpClient(withInterceptors([authInterceptor])),
    providePrimeNG({ theme: { preset: AppPreset, options: { darkModeSelector: '.app-dark', cssLayer: false } }, ripple: false }),
    MessageService,
    provideTranslateService({ fallbackLang: 'en', loader: provideTranslateHttpLoader({ prefix: 'i18n/', suffix: '.json' }) }),
    provideAppInitializer(async () => {
      inject(ThemeService).initialize();
      await inject(LanguageService).initialize();
      await inject(FeaturesService).load();
      await inject(AuthStore).initialize();
    })
  ]
};
