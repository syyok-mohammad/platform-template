# Architecture rules and enforcement

Source of truth: [../architecture/index.html](../architecture/index.html). This table says how each rule is enforced.

| Rule | Enforced by |
|---|---|
| Modules use each other only through `*.Contracts` | `ArchitectureRules` test |
| Contracts projects stay plain (no EF, no ASP.NET) | `ArchitectureRules` test |
| AI code never touches the database, files or processes | `ArchitectureRules` test |
| Building blocks do not depend on modules | `ArchitectureRules` test |
| Every endpoint is under `/api/v{n}`, kebab-case nouns | `ApiConventionTests` |
| Every endpoint declares access (permission / authorization / anonymous) | `ApiConventionTests` |
| Only GET/POST/PUT/PATCH/DELETE | `ApiConventionTests` |
| Collections paged on the server, sort whitelists | review + endpoint tests (see `SampleTests`) |
| No breaking change inside a version | review (ADR 0008) |
| Unsafe production configuration refused | `IStartupSafetyRule` implementations |
| Licence policy | review (ADR 0007) |
| 0 warnings | `TreatWarningsAsErrors` |
| AR/EN for every string | review; key check script |

## Checklists

**New module**: `tools/new-module.ps1 -Name X` → permissions → DbContext in schema `x` → migrations per engine → endpoints with permissions →
tests → register in `Program.cs` and the solution → roles in `appsettings.json` → pages, nav item, translations → docs.

**New endpoint**: route under the module group, verb and status codes per ADR 0008, permission, validation with codes, audit for changes, test.

**New screen**: lazy route with guard, OnPush + signals, translations, logical CSS, checked in AR/EN and light/dark.

**New dependency**: licence check, `Directory.Packages.props` / `package.json`, add to the library table, ADR if significant.
