# 0003. Modular monolith first

- **Status:** Accepted (template default, 2026-12-07)
- **Date:** 2026-12-07
- **Related:** [Architecture](../architecture/index.html)

## Context

Most internal platforms start with one team and moderate load. Microservices add network, deployment and consistency cost from day one.

## Decision

One host process (`Skeleton.Api`) runs business modules. Each module (`IModule`) owns its endpoints, services, permissions and database schema, and can be switched off with `Modules:<name>:Enabled`. Modules use each other only through `*.Contracts` projects. Architecture tests enforce the boundaries. A module may be extracted into a service later, only through a new ADR.

## Consequences

- Positive: one deployment, in-process calls, simple transactions per module.
- Negative: discipline needed to keep boundaries; enforced by tests.
- Follow-up: add an outbox when modules must react to each other's events.

## Alternatives considered

| Option | Why not |
|--------|---------|
| Microservices | operational cost before it is needed |
| Layered monolith | no business boundaries; becomes a big ball of mud |
