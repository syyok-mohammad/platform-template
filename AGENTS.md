# AGENTS.md – rules for every developer and coding agent

Read with [docs/session-context/README.md](docs/session-context/README.md). The full rules are on the architecture page:
[docs/architecture/index.html](docs/architecture/index.html).

## Non-negotiables

1. **Build clean**: 0 warnings (`TreatWarningsAsErrors`), `dotnet test backend/Skeleton.slnx` and `npx ng build` green before you stop.
2. **Modular monolith**: a module owns its schema; other modules use only its `*.Contracts`. No cross-module table access.
3. **API rules (ADR 0008)**: `/api/v{n}`, plural kebab-case nouns, HTTP verbs and status codes with their HTTP meaning, server-side paging
   (`PageQuery` → `PagedResult<T>`), sort whitelists, RFC 7807 problems with stable codes, no breaking change inside a version.
4. **Security**: every endpoint has `RequirePermission` / `RequireAuthorization` / `AllowAnonymous`; permissions, not role names;
   no secrets in files; no tokens in browser storage.
5. **AI (ADR 0006)**: only through `ILlmGateway`; on-prem models only; the LLM never touches the database, files or processes;
   fixed system prompts; model output is untrusted; no prompts in logs.
6. **Both databases**: no engine-specific SQL in modules; migrations for every engine the project keeps.
7. **Arabic and English**: every string in `en.json` and `ar.json`; logical CSS only (RTL).
8. **Licences (ADR 0007)**: MIT/Apache/BSD/MPL/PostgreSQL only; check before adding a package.
9. **Docs before stopping**: guides, error codes, ADRs, architecture page, session-context files.

## Commands

```
cd backend && dotnet build Skeleton.slnx && dotnet test Skeleton.slnx
cd backend && dotnet run --project src/Hosts/Skeleton.Api        # http://localhost:5080
cd frontend/portal && npm start                                    # http://localhost:4200
./tools/new-module.ps1 -Name Inventory                             # new module from the Sample module
```
