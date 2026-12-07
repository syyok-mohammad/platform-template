# 0008. API versioning and REST conventions

- **Status:** Accepted (template default, 2026-12-07)
- **Date:** 2026-12-07
- **Related:** [Architecture](../architecture/index.html)

## Context

Portals, other platforms and scripts call the API. Breaking them silently costs more than any convenience gained.

## Decision

The major version is in the path (`/api/v{n}`, `ApiVersions.Current`). Changes inside a version are additive only; a breaking change creates `v{n+1}` next to the old one, and the old one is deprecated with `Deprecation`/`Sunset` headers for at least one release. Resources are plural kebab-case nouns; HTTP verbs and status codes keep their HTTP meaning (201 + Location on create, 204 on delete, 404 for not found or not visible); commands that are not CRUD are POST to a noun sub-resource (`/users/{id}/unlock`). Every growing collection is paged on the server (`page`, `pageSize` ≤ 100, `sort=-field` against a whitelist) and returns `{ items, total, page, pageSize }`. Errors are RFC 7807 problems with stable codes. `ApiConventionTests` enforce versioning, path style, verbs and explicit access on every endpoint.

## Consequences

- Positive: predictable API for every consumer; checks run automatically for new modules.
- Negative: renaming a field needs a new version.
- Follow-up: optimistic concurrency (ETag / If-Match) for resources edited by several people.

## Alternatives considered

| Option | Why not |
|--------|---------|
| Header or media-type versioning | invisible in logs and browser tools; path is simpler |
| No versioning | the first breaking change breaks everyone |
