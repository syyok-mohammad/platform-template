import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { MessageService } from 'primeng/api';
import { ButtonModule } from 'primeng/button';
import { InputTextModule } from 'primeng/inputtext';
import { MessageModule } from 'primeng/message';
import { PasswordModule } from 'primeng/password';
import { TagModule } from 'primeng/tag';
import { ApiError } from '../../core/api/api';
import { AuthApi } from '../../core/auth/auth.api';
import { AuthStore } from '../../core/auth/auth.store';
import { FeaturesService } from '../../core/features/features.service';
import { QrCode } from '../../shared/qr-code';

/** My account: profile, and for local accounts: change password and (when enabled) set up the authenticator app. */
@Component({
  selector: 'app-account',
  imports: [FormsModule, TranslatePipe, ButtonModule, PasswordModule, InputTextModule, MessageModule, TagModule, QrCode],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="page-header"><div><h1>{{ 'account.title' | translate }}</h1></div></div>
    @if (auth.user(); as u) {
      <div class="details-grid">
        <section class="app-card">
          <h2>{{ 'account.profile' | translate }}</h2>
          <dl class="fields">
            <dt>{{ 'users.userName' | translate }}</dt><dd><bdi>{{ u.userName }}</bdi></dd>
            <dt>{{ 'users.displayName' | translate }}</dt><dd>{{ u.displayName }}</dd>
            <dt>{{ 'users.email' | translate }}</dt><dd><bdi>{{ u.email || '—' }}</bdi></dd>
            <dt>{{ 'users.provider' | translate }}</dt><dd><p-tag [value]="u.provider" severity="secondary" /></dd>
            <dt>{{ 'users.roles' | translate }}</dt><dd>@for (r of u.roles; track r) { <span class="chip">{{ r }}</span> }</dd>
            <dt>{{ 'account.signedInWith' | translate }}</dt><dd>{{ u.amr.join(' + ') }}</dd>
          </dl>
        </section>
        @if (u.provider === 'local') {
          <aside class="side-stack">
            <section class="app-card">
              <h2>{{ 'account.changePassword' | translate }}</h2>
              <form class="form-stack" (ngSubmit)="changePassword()">
                <p-password name="current" [(ngModel)]="current" [feedback]="false" [toggleMask]="true" [fluid]="true" [placeholder]="'login.currentPassword' | translate" />
                <p-password name="next" [(ngModel)]="next" [toggleMask]="true" [fluid]="true" [placeholder]="'login.newPassword' | translate" />
                @for (e of passwordErrors(); track e) { <small class="error-text">{{ e | translate }}</small> }
                <p-button type="submit" [label]="'common.save' | translate" />
              </form>
            </section>
            @if (features.setting('localAccounts', 'twoFactor') === true) {
              <section class="app-card">
                <h2>{{ 'account.twoFactor' | translate }}</h2>
                @if (codes().length) {
                  <p-message severity="warn" [text]="'login.recoveryPrompt' | translate" />
                  <ul class="recovery">@for (c of codes(); track c) { <li><code>{{ c }}</code></li> }</ul>
                } @else if (u.twoFactorEnabled) {
                  <p-tag severity="success" icon="pi pi-check" [value]="'account.twoFactorOn' | translate" />
                } @else if (setupUri()) {
                  <p>{{ 'login.enrollPrompt' | translate }}</p>
                  <div class="enroll"><app-qr-code [value]="setupUri()" /><code class="secret">{{ setupKey() }}</code></div>
                  <form class="form-stack" (ngSubmit)="confirm()">
                    <input pInputText name="code" [(ngModel)]="code" inputmode="numeric" [placeholder]="'login.firstCode' | translate" />
                    <p-button type="submit" [label]="'login.confirm' | translate" />
                  </form>
                } @else {
                  <p class="muted">{{ 'account.twoFactorOff' | translate }}</p>
                  <p-button [label]="'account.enableTwoFactor' | translate" icon="pi pi-mobile" (onClick)="start()" />
                }
              </section>
            }
          </aside>
        }
      </div>
    }
  `
})
export class AccountPage {
  private readonly api = inject(AuthApi);
  private readonly messages = inject(MessageService);
  private readonly translate = inject(TranslateService);
  protected readonly auth = inject(AuthStore);
  protected readonly features = inject(FeaturesService);
  protected readonly passwordErrors = signal<string[]>([]);
  protected readonly setupUri = signal('');
  protected readonly setupKey = signal('');
  protected readonly codes = signal<string[]>([]);
  protected current = '';
  protected next = '';
  protected code = '';

  protected async changePassword(): Promise<void> {
    this.passwordErrors.set([]);
    try {
      await this.api.changeOwnPassword(this.current, this.next);
      this.current = this.next = '';
      this.messages.add({ severity: 'success', summary: this.translate.instant('account.passwordChanged') });
    } catch (e) {
      const err = ApiError.from(e);
      this.passwordErrors.set(Object.values(err.errors).flat().length ? Object.values(err.errors).flat() : [err.code]);
    }
  }

  protected async start(): Promise<void> {
    const setup = await this.api.startTwoFactor();
    this.setupUri.set(setup.authenticatorUri);
    this.setupKey.set(setup.authenticatorKey);
  }

  protected async confirm(): Promise<void> {
    try {
      const result = await this.api.confirmTwoFactor(this.code);
      this.setupUri.set('');
      this.codes.set(result.recoveryCodes);
      await this.auth.reloadMe();
    } catch (e) {
      this.messages.add({ severity: 'error', summary: this.translate.instant(ApiError.from(e).code) });
    }
  }
}
