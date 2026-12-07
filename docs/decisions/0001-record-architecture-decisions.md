# 0001. Record architecture decisions

- **Status:** Accepted (template default, 2026-12-07)
- **Date:** 2026-12-07
- **Related:** [Architecture](../architecture/index.html)

## Context

Teams created from this template make decisions that outlive the people who made them. Without a record, rules erode and the same debates repeat.

## Decision

Every significant decision (new dependency, new pattern, exception to a rule in `docs/architecture/index.html`, change of a default) is written as an ADR in `docs/decisions`, numbered, using `0000-template.md`. An ADR is never edited after acceptance except its status; a later ADR supersedes it.

## Consequences

- Positive: reviewers can point to the reason behind a rule.
- Negative: small overhead per decision.
- Follow-up: link ADRs from pull requests that implement them.

## Alternatives considered

| Option | Why not |
|--------|---------|
| Wiki pages | drift from the code; not reviewed with the change |
| Nothing | decisions get re-litigated |
