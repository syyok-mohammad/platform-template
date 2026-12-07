# 0009. Arabic and English, RTL first-class

- **Status:** Accepted (template default, 2026-12-07)
- **Date:** 2026-12-07
- **Related:** [Architecture](../architecture/index.html)

## Context

Users work in Arabic and English. Retro-fitting RTL is expensive.

## Decision

Every string goes through ngx-translate with keys in `en.json` and `ar.json`. `html[dir]` and `lang` switch with the language; styles use logical CSS properties only; icons that point forward flip in RTL. Dates and numbers use the active locale. Error codes from the API are translated on the client.

## Consequences

- Positive: both languages work from the first screen.
- Negative: every UI change needs two translations.
- Follow-up: a key-coverage check in CI.

## Alternatives considered

| Option | Why not |
|--------|---------|
| Separate RTL stylesheet | doubles maintenance |
