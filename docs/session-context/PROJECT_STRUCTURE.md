# Project structure

```
backend/
  Skeleton.slnx
  src/BuildingBlocks/Skeleton.BuildingBlocks            kernel: IModule, permissions, paging, API versions, safety, audit
  src/BuildingBlocks/Skeleton.BuildingBlocks.Persistence provider adapters, AddModuleDbContext, migrator, paging
  src/BuildingBlocks/Skeleton.BuildingBlocks.AI          LLM gateway (optional)
  src/Modules/Platform/                                   identity, users, roles, audit, features
  src/Modules/Sample/                                     example business module (copy, then delete)
  src/Modules/Assistant/                                  AI chat (optional)
  src/Integrations/Skeleton.Integrations.Iauth           iauth adapter (optional)
  src/Hosts/Skeleton.Api                                  composition root
  tests/Skeleton.Api.Tests                                API, convention tests
  tests/Skeleton.ArchitectureTests                        boundary rules
frontend/portal/src/app/
  core/        api, auth, features, i18n, navigation, theme
  layout/      shell (sidebar, top bar)
  shared/      qr-code, error helpers
  features/    auth, home, sample (list, details, form, charts), assistant, admin, account
docs/  deploy/  tools/
```

## Review log

| Date | Change |
|---|---|
