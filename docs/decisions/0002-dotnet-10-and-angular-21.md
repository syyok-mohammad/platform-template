# 0002. Stack: .NET 10 and Angular 21

- **Status:** Accepted (template default, 2026-12-07)
- **Date:** 2026-12-07
- **Related:** [Architecture](../architecture/index.html)

## Context

The organization's platforms (DMP, SDLC, iauth, dp, GoldenRecordMDM) run on .NET and Angular. A starter must match the supported LTS versions.

## Decision

Backend: .NET 10 (LTS), ASP.NET Core minimal APIs, EF Core 10, C# latest, nullable on, warnings as errors, central package management. Frontend: Angular 21 standalone components, zoneless change detection, signals, OnPush; PrimeNG 21 (Aura preset), Chart.js, ngx-translate.

## Consequences

- Positive: one skill set across teams; long support window.
- Negative: upgrades every LTS cycle (plan one per year).
- Follow-up: keep `Directory.Packages.props` and `package.json` current monthly.

## Alternatives considered

| Option | Why not |
|--------|---------|
| Controllers (MVC) | more ceremony; minimal APIs are enough for module endpoints |
| Angular Material | PrimeNG has richer data components (table, charts) and is used by DMP |
