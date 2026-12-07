# 0005. Identity: platform-owned users and tokens; iauth and local accounts

- **Status:** Accepted (template default, 2026-12-07)
- **Date:** 2026-12-07
- **Related:** [Architecture](../architecture/index.html)

## Context

Users sign in with organization accounts through iauth (AD, e-mail OTP, SSO), but some users have no directory account and an administrator must always be able to sign in.

## Decision

The platform owns users, roles and its own JWT (15 minutes, in memory) plus a rotating HttpOnly refresh cookie. Identity providers only prove who the user is: iauth (switchable; OTP mode Server/Required/Disabled; SSO, directory and e-mail features switchable) and local accounts (switchable; PBKDF2, policy, history, lockout, forced change; optional TOTP with recovery codes, required for chosen roles). Roles map to permissions in configuration; endpoints check permissions.

## Consequences

- Positive: works with or without iauth; break-glass admin; same authorization everywhere.
- Negative: the platform must protect its signing key and Data Protection key ring.
- Follow-up: move signing to asymmetric keys if other services must validate tokens.

## Alternatives considered

| Option | Why not |
|--------|---------|
| Use iauth tokens directly | ties every API to iauth's claims and lifetime |
| ASP.NET Core Identity | heavier than needed; we keep only what we use |
