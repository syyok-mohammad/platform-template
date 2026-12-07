# P0 – Foundation

| Id | Task | Acceptance criteria | Status |
|---|---|---|---|
| P0-01 | Create the project from `platform-starter` with the right options | builds with 0 warnings; tests green; portal builds | todo |
| P0-02 | Register the iauth client (if used) and agree the OTP mode | Remote sign-in works in the test environment | todo |
| P0-03 | Choose the database engine; create test database; apply migrations with `migrate` | `/health/ready` is Healthy | todo |
| P0-04 | Replace product name, logo (`public/favicon.svg`), colours (`core/theme/preset.ts`) | AR/EN, light/dark checked | todo |
| P0-05 | CI pipeline (`.github/workflows/ci.yml` or Azure DevOps equivalent) | runs on every pull request | todo |
| P0-06 | First business module from `tools/new-module.ps1`; delete the Sample module when no longer needed | module has permissions, endpoints, migrations, tests, pages, translations | todo |
| P0-07 | Production configuration and secrets in the vault | SECURITY_CONSIDERATIONS checklist complete | todo |
