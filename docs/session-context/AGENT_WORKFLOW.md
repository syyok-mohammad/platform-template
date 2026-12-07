# Agent / developer workflow

Resume → Pick → Research → Plan → Build in slices → Verify → Document → Update RESUME → Report.

1. **Resume**: read TEAM_SYNC, RESUME_HERE, SESSION_HANDOFF.
2. **Pick** one task from the implementation plan; claim it in TEAM_SYNC.
3. **Research** the code and ADRs it touches; read `ARCHITECTURE_RULES.md`.
4. **Plan** the slices (API → tests → UI → translations → docs).
5. **Build** one slice at a time; keep the build green.
6. **Verify**: `dotnet test`, `npx ng build`, `npm test`; try it in the browser in AR and EN.
7. **Document**: guides, error codes, ADR if a decision was made, architecture page if a rule changed.
8. **Update** RESUME_HERE and SESSION_HANDOFF.
9. **Report**: what changed, what was verified, what is left.

## Definition of done

- 0 warnings, all tests green, API convention and architecture tests green.
- Endpoint follows the API rules (versioned, REST, paged, problem codes) and has a permission.
- Every new string translated in `en.json` and `ar.json`.
- Docs updated.
