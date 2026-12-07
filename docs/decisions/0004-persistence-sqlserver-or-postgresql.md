# 0004. Persistence: SQL Server or PostgreSQL

- **Status:** Accepted (template default, 2026-12-07)
- **Date:** 2026-12-07
- **Related:** [Architecture](../architecture/index.html)

## Context

Some installations run SQL Server, others PostgreSQL. The product must support either without code changes.

## Decision

EF Core 10 with a provider chosen per installation by `Database:Provider` (`SqlServer`, `PostgreSql`; `InMemory` only in Development). One schema per module, migration history per module. Migrations live in one assembly per module and provider (`*.Migrations.SqlServer`, `*.Migrations.PostgreSql`). The template option `--database` keeps one or both. Production applies migrations with the `migrate` command or idempotent scripts in `deploy/sql`.

## Consequences

- Positive: same code on both engines; modules can be extracted with their schema.
- Negative: every migration is generated twice; no engine-specific SQL in modules.
- Follow-up: Testcontainers tests for both engines in CI.

## Alternatives considered

| Option | Why not |
|--------|---------|
| Dapper + hand SQL | two SQL dialects to maintain |
| One shared schema | couples modules |
