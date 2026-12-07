# Security considerations

The full table of controls is in [architecture/index.html#security](architecture/index.html#security). This page is the production checklist and the threat list.

## Production checklist

- [ ] `ASPNETCORE_ENVIRONMENT=Production`; the API starts (startup safety rules passed).
- [ ] `Identity:Tokens:SigningKey`: random, at least 32 bytes, from a vault or environment variable, unique per installation.
- [ ] `ConnectionStrings__Default` from a vault; the database login owns only this database; TLS to the database.
- [ ] Data Protection key ring on persistent, backed-up storage (`DataProtection:KeysPath`), access limited to the service account.
- [ ] HTTPS with a trusted certificate; HSTS; the portal served with a CSP (`default-src 'self'`).
- [ ] `Cors:Origins` lists only the portal origin(s).
- [ ] iauth `Mode=Remote`, secret in `IAUTH_CLIENT_SECRET`; OTP mode agreed with security.
- [ ] Local accounts: only break-glass and accounts without AD; TOTP required for `PlatformAdmin` (`RequireForRoles`).
- [ ] `Llm:Provider` is `Local` or `Vllm` on an on-prem host listed in `Llm:OnPremHosts`; no cloud endpoints reachable from the server.
- [ ] Migrations applied by the pipeline (`migrate`), not by the web process (`MigrateOnStartup=false`).
- [ ] Logs shipped to the SIEM; audit table retention defined.
- [ ] `dotnet list package --vulnerable` and `npm audit --omit=dev` clean.

## Threats and controls

| Threat | Control |
|---|---|
| Credential stuffing / brute force | rate limit on `/auth/*`, lockout, OTP / TOTP, same answer for unknown users |
| Token theft (XSS) | access token in memory only, 15 min; refresh token HttpOnly `__Host-` SameSite=Strict cookie; no `innerHTML` with server text |
| Refresh token replay | rotation with reuse detection revokes every session of the user |
| Privilege escalation | deny-by-default, permissions per endpoint, roles kept by the platform (never from the identity provider), cannot remove own admin role |
| Injection (SQL) | EF Core parameterized queries; no raw SQL from input; sort/filter whitelists |
| Prompt injection | fixed system prompt; user text only in user messages; model output untrusted; no tools with side effects |
| Data exfiltration through AI | on-prem models only (host guard); data filtered by the caller's permissions before it reaches a prompt; no prompts in logs |
| Misconfiguration | startup safety rules refuse dev keys, InMemory, Mock iauth, fake/non-local LLM outside Development |
| Supply chain | central versions, licence policy (ADR 0007), vulnerability scans in CI |
| Information leakage | RFC 7807 problems with codes only; no stack traces; health endpoint shows status only |
