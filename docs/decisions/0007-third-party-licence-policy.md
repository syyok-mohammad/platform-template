# 0007. Third-party licence policy

- **Status:** Accepted (template default, 2026-12-07)
- **Date:** 2026-12-07
- **Related:** [Architecture](../architecture/index.html)

## Context

Platforms may be shared with other entities or commercialized. Some popular packages moved to commercial or copyleft licences.

## Decision

Allowed: MIT, Apache-2.0, BSD-2/3, MPL-2.0 (unmodified), PostgreSQL, ISC, MS-PL. Not allowed: GPL, AGPL, SSPL, BSL, RSAL, licences with revenue limits or per-developer fees (e.g. AutoMapper ≥ 15, MediatR ≥ 13, MassTransit ≥ 9, FluentAssertions ≥ 8, QuestPDF community limits). Every new package is checked before it is added to `Directory.Packages.props` or `package.json`, and recorded in the library table of the architecture page.

## Consequences

- Positive: no legal surprises at release.
- Negative: some convenient libraries are off-limits.
- Follow-up: add an SBOM and licence scan in CI.

## Alternatives considered

| Option | Why not |
|--------|---------|
| Check at release time | too late to replace a dependency |
