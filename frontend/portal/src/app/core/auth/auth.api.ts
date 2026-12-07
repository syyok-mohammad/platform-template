import { Injectable, inject } from '@angular/core';
import { Api } from '../api/api';
import { Me, ProvidersResponse, SignInResponse } from '../api/models';

/** /api/v1/auth/* and /me. The refresh token lives in an HttpOnly cookie the browser sends itself. */
@Injectable({ providedIn: 'root' })
export class AuthApi {
  private readonly api = inject(Api);

  providers = () => this.api.get<ProvidersResponse>('/auth/providers');
  login = (provider: string, userName: string, password: string) => this.api.post<SignInResponse>('/auth/login', { provider, userName, password });
  verifyCode = (stepToken: string, code: string) => this.api.post<SignInResponse>('/auth/otp/verify', { stepToken, code });
  resendCode = (stepToken: string) => this.api.post<SignInResponse>('/auth/otp/resend', { stepToken });
  changePassword = (stepToken: string, currentPassword: string, newPassword: string) =>
    this.api.post<SignInResponse>('/auth/password', { stepToken, currentPassword, newPassword });
  sso = (provider: string, code: string) => this.api.post<SignInResponse>('/auth/sso', { provider, code });
  refresh = () => this.api.post<SignInResponse>('/auth/refresh');
  logout = () => this.api.post<void>('/auth/logout');
  me = () => this.api.get<Me>('/me');
  changeOwnPassword = (currentPassword: string, newPassword: string) => this.api.post<void>('/me/password', { currentPassword, newPassword });
  startTwoFactor = () => this.api.post<{ authenticatorUri: string; authenticatorKey: string }>('/me/two-factor/setup');
  confirmTwoFactor = (code: string) => this.api.post<{ recoveryCodes: string[] }>('/me/two-factor/confirm', { code });
}
