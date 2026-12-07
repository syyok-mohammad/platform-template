# Error codes

Every failure is an RFC 7807 problem (`application/problem+json`) with a stable `code`; validation problems add `errors: { field: [codes] }`.
Codes are part of the API contract (ADR 0008): never change the meaning of a code; add a new one. Every code has a translation in
`frontend/portal/public/i18n/en.json` and `ar.json` (the portal shows `translate(code)`).

Naming: `<module or area>.<reason>` in snake_case. Add new codes here in the same pull request.

| Code | HTTP | Meaning |
|------|------|---------|
| `validation` | 400 | Field validation failed; see `errors: { field: [codes] }` (codes below). |
| `validation.required` | 400 | Field is required. |
| `validation.email` | 400 | Not a valid e-mail address. |
| `validation.max_length` | 400 | Text too long. |
| `validation.min` | 400 | Value below the minimum. |
| `validation.range` | 400 | Value out of range. |
| `validation.max_items` | 400 | Too many items in a list. |
| `common.invalid_sort` | 400 | `sort` names a field that is not in the endpoint's whitelist. |
| `common.not_found` | 404 | Resource not found. |
| `auth.invalid_credentials` | 401 | Wrong user name or password (same answer for unknown users). |
| `auth.invalid_code` | 401 | OTP, TOTP or recovery code not valid. |
| `auth.step_expired` | 401 | The sign-in step token expired; start again. |
| `auth.session_expired` | 401 | Refresh token missing, expired or reused. |
| `auth.locked_out` | 423 | Local account locked after too many failures. |
| `auth.account_disabled` | 403 | Account disabled by an administrator. |
| `auth.provider_unavailable` | 503 | iauth (or another provider) is unreachable. |
| `auth.sso_unavailable` | 400 / 401 | SSO is off or the SSO code is invalid. |
| `auth.unknown_provider` | 400 | Sign-in provider not enabled. |
| `auth.password_rejected` | 400 | New password refused; see `errors`. |
| `password.too_short` | 400 | Below `MinimumLength`. |
| `password.character_classes` | 400 | Not enough character classes. |
| `password.contains_user_name` | 400 | Contains the user name. |
| `password.common` | 400 | On the common-password list. |
| `password.reused` | 400 | One of the last `PasswordHistory` passwords. |
| `password.current_wrong` | 400 | Current password wrong. |
| `two_factor.disabled` | 400 | TOTP is switched off. |
| `two_factor.already_enabled` | 409 | TOTP already set up. |
| `user.name_invalid` | 400 | User name format. |
| `user.name_taken` | 409 | User name exists. |
| `user.display_name_required` | 400 | Display name missing. |
| `user.unknown_role` | 400 | Role not in the role catalog. |
| `user.not_found` | 404 | User not found. |
| `user.cannot_disable_self` | 409 | Administrators cannot disable themselves. |
| `user.cannot_remove_own_admin` | 409 | Administrators cannot drop their own admin role. |
| `user.local_disabled` | 400 | Local accounts are switched off. |
| `directory.unavailable` | 404 | People directory (iauth Directory feature) is off. |
| `sample.not_found` | 404 | Service request not found. |
| `ai.disabled` | 404 | AI is switched off. |
| `ai.too_long` | 400 | Message or context exceeds the profile's token budget. |
| `ai.unavailable` | 503 | The model runtime is down or timed out. |

Audit actions (`auth.signed_in`, `auth.sign_in_failed`, `user.created`, `sample.request_created`, …) use the same naming but are not error codes.
