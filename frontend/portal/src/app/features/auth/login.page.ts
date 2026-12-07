import { ChangeDetectionStrategy, Component, OnInit, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, Router } from '@angular/router';
import { TranslatePipe } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { InputOtpModule } from 'primeng/inputotp';
import { InputTextModule } from 'primeng/inputtext';
import { MessageModule } from 'primeng/message';
import { PasswordModule } from 'primeng/password';
import { SelectButtonModule } from 'primeng/selectbutton';
import { environment } from '../../../environments/environment';
import { ApiError } from '../../core/api/api';
import { ProvidersResponse, SignInResponse } from '../../core/api/models';
import { AuthApi } from '../../core/auth/auth.api';
import { AuthStore } from '../../core/auth/auth.store';
import { LanguageService } from '../../core/i18n/language.service';
import { ThemeService } from '../../core/theme/theme.service';
import { QrCode } from '../../shared/qr-code';

type Step = 'password' | 'code' | 'totp' | 'enroll' | 'change' | 'recovery';

/**
 * Sign-in for every account kind: an external provider (iauth: password, then the e-mail OTP when required) or a local account
 * (password, then a required password change, then the authenticator app: enrolment with a QR code or a code / recovery code).
 */
@Component({
  selector: 'app-login',
  imports: [FormsModule, TranslatePipe, ButtonModule, InputTextModule, PasswordModule, InputOtpModule, MessageModule, SelectButtonModule, QrCode],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="login-page">
      <div class="login-tools">
        <p-button [label]="language.current() === 'ar' ? 'English' : 'العربية'" icon="pi pi-globe" [text]="true" (onClick)="language.toggle()" />
        <p-button [icon]="theme.mode() === 'dark' ? 'pi pi-sun' : 'pi pi-moon'" [text]="true" [rounded]="true" (onClick)="theme.toggle()" />
      </div>
      <div class="login-card app-card">
        <div class="login-brand">
          <img src="favicon.svg" alt="" width="44" height="44" />
          <h1>{{ productName }}</h1>
          <p class="muted">{{ 'login.subtitle' | translate }}</p>
        </div>

        @if (error()) {
          <p-message severity="error" [text]="error()! | translate" styleClass="mb-3" />
        }

        @switch (step()) {
          @case ('password') {
            @if (providerOptions().length > 1) {
              <p-selectbutton [options]="providerOptions()" [(ngModel)]="provider" optionLabel="label" optionValue="value" [allowEmpty]="false"
                              class="login-providers" />
            }
            <form (ngSubmit)="login()" class="form-stack">
              <label class="field"><span>{{ 'login.userName' | translate }}</span>
                <input pInputText name="userName" [(ngModel)]="userName" autocomplete="username" required autofocus />
              </label>
              <label class="field"><span>{{ 'login.password' | translate }}</span>
                <p-password name="password" [(ngModel)]="password" [feedback]="false" [toggleMask]="true" autocomplete="current-password" [fluid]="true" />
              </label>
              <p-button type="submit" [label]="'login.signIn' | translate" [loading]="busy()" [fluid]="true" />
            </form>
            @if (devHint()) {
              <p class="muted small mt-3">{{ devHint() }}</p>
            }
          }
          @case ('code') {
            <p>{{ 'login.codeSent' | translate: { destination: destination() } }}</p>
            <form (ngSubmit)="verify()" class="form-stack">
              <p-inputotp name="code" [(ngModel)]="code" [length]="6" [integerOnly]="true" />
              <p-button type="submit" [label]="'login.verify' | translate" [loading]="busy()" [fluid]="true" />
              <p-button [label]="'login.resend' | translate" [link]="true" (onClick)="resend()" />
            </form>
          }
          @case ('totp') {
            <p>{{ 'login.totpPrompt' | translate }}</p>
            <form (ngSubmit)="verify()" class="form-stack">
              <input pInputText name="code" [(ngModel)]="code" autocomplete="one-time-code" inputmode="numeric" autofocus />
              <p-button type="submit" [label]="'login.verify' | translate" [loading]="busy()" [fluid]="true" />
            </form>
          }
          @case ('enroll') {
            <p>{{ 'login.enrollPrompt' | translate }}</p>
            <div class="enroll">
              <app-qr-code [value]="authenticatorUri()" />
              <code class="secret">{{ authenticatorKey() }}</code>
            </div>
            <form (ngSubmit)="verify()" class="form-stack">
              <input pInputText name="code" [(ngModel)]="code" [placeholder]="'login.firstCode' | translate" inputmode="numeric" />
              <p-button type="submit" [label]="'login.confirm' | translate" [loading]="busy()" [fluid]="true" />
            </form>
          }
          @case ('change') {
            <p>{{ 'login.changePrompt' | translate }}</p>
            <form (ngSubmit)="changePassword()" class="form-stack">
              <label class="field"><span>{{ 'login.currentPassword' | translate }}</span>
                <p-password name="current" [(ngModel)]="password" [feedback]="false" [toggleMask]="true" [fluid]="true" />
              </label>
              <label class="field"><span>{{ 'login.newPassword' | translate }}</span>
                <p-password name="next" [(ngModel)]="newPassword" [toggleMask]="true" [fluid]="true" />
              </label>
              <small class="muted">{{ 'login.policy' | translate: policy() }}</small>
              @for (e of fieldErrors(); track e) { <small class="error-text">{{ e | translate }}</small> }
              <p-button type="submit" [label]="'login.save' | translate" [loading]="busy()" [fluid]="true" />
            </form>
          }
          @case ('recovery') {
            <p-message severity="warn" [text]="'login.recoveryPrompt' | translate" />
            <ul class="recovery">@for (c of recoveryCodes(); track c) { <li><code>{{ c }}</code></li> }</ul>
            <p-button [label]="'login.continue' | translate" [fluid]="true" (onClick)="finish()" />
          }
        }
      </div>
    </div>
  `
})
export class LoginPage implements OnInit {
  private readonly api = inject(AuthApi);
  private readonly auth = inject(AuthStore);
  private readonly router = inject(Router);
  private readonly route = inject(ActivatedRoute);
  protected readonly language = inject(LanguageService);
  protected readonly theme = inject(ThemeService);
  protected readonly productName = environment.productName;

  protected readonly providers = signal<ProvidersResponse | null>(null);
  protected readonly step = signal<Step>('password');
  protected readonly busy = signal(false);
  protected readonly error = signal<string | null>(null);
  protected readonly fieldErrors = signal<string[]>([]);
  protected readonly destination = signal('');
  protected readonly authenticatorUri = signal('');
  protected readonly authenticatorKey = signal('');
  protected readonly recoveryCodes = signal<string[]>([]);
  protected provider = 'local';
  protected userName = '';
  protected password = '';
  protected newPassword = '';
  protected code = '';
  private stepToken = '';
  private pending: SignInResponse | null = null;

  protected readonly providerOptions = computed(() =>
    (this.providers()?.providers ?? []).map(p => ({ value: p.name, label: this.language.current() === 'ar' ? p.displayNameAr : p.displayName })));
  protected readonly policy = computed(() => this.providers()?.passwordPolicy ?? { minimumLength: 12, requiredCharacterClasses: 3, passwordHistory: 5 });
  protected readonly devHint = computed(() => (location.hostname === 'localhost' ? 'Dev: admin / Change-Me-Dev-2026!  ·  iauth mock: dev.user / any password / OTP 123456' : ''));

  async ngOnInit(): Promise<void> {
    if (this.auth.user()) {
      await this.router.navigateByUrl(this.returnUrl());
      return;
    }
    try {
      const providers = await this.api.providers();
      this.providers.set(providers);
      this.provider = providers.defaultProvider ?? providers.providers[0]?.name ?? 'local';
    } catch (e) {
      this.error.set(ApiError.from(e).code);
    }
  }

  protected login(): Promise<void> {
    return this.run(() => this.api.login(this.provider, this.userName, this.password));
  }

  protected verify(): Promise<void> {
    return this.run(() => this.api.verifyCode(this.stepToken, this.code));
  }

  protected resend(): Promise<void> {
    return this.run(() => this.api.resendCode(this.stepToken));
  }

  protected changePassword(): Promise<void> {
    return this.run(() => this.api.changePassword(this.stepToken, this.password, this.newPassword));
  }

  protected async finish(): Promise<void> {
    if (this.pending) this.auth.apply(this.pending);
    await this.router.navigateByUrl(this.returnUrl());
  }

  private async run(call: () => Promise<SignInResponse>): Promise<void> {
    this.busy.set(true);
    this.error.set(null);
    this.fieldErrors.set([]);
    try {
      await this.next(await call());
    } catch (e) {
      const err = ApiError.from(e);
      this.error.set(err.code);
      this.fieldErrors.set(Object.values(err.errors).flat());
    } finally {
      this.busy.set(false);
    }
  }

  private async next(r: SignInResponse): Promise<void> {
    this.code = '';
    if (r.stepToken) this.stepToken = r.stepToken;
    switch (r.status) {
      case 'Succeeded':
        if (r.recoveryCodes?.length) {
          this.pending = r;
          this.recoveryCodes.set(r.recoveryCodes);
          this.step.set('recovery');
          return;
        }
        this.auth.apply(r);
        await this.router.navigateByUrl(this.returnUrl());
        return;
      case 'CodeRequired':
        this.destination.set(r.codeDestination ?? '');
        this.step.set('code');
        return;
      case 'TwoFactorRequired':
        this.step.set('totp');
        return;
      case 'TwoFactorEnrollmentRequired':
        this.authenticatorUri.set(r.authenticatorUri ?? '');
        this.authenticatorKey.set(r.authenticatorKey ?? '');
        this.step.set('enroll');
        return;
      case 'PasswordChangeRequired':
        this.step.set('change');
        return;
    }
  }

  private returnUrl(): string {
    return this.route.snapshot.queryParamMap.get('returnUrl') || '/';
  }
}
