# Skeleton

Created from the **platform-starter** template: a .NET 10 modular monolith with an Angular 21 + PrimeNG portal (Arabic/English),
SQL Server or PostgreSQL, iauth sign-in, local accounts with optional TOTP, and a local-LLM gateway.

| Start here | |
|---|---|
| Run it locally | [docs/SETUP_GUIDE.html](docs/SETUP_GUIDE.html) |
| Architecture, libraries and **rules** | [docs/architecture/index.html](docs/architecture/index.html) |
| Rules for developers and agents | [AGENTS.md](AGENTS.md) |
| All docs | [docs/README.md](docs/README.md) |

```
backend/          .NET 10 solution (Skeleton.slnx): building blocks, modules, iauth integration, API host, tests
frontend/portal/  Angular 21 portal
docs/             setup guide, architecture, ADRs, guides, plan, session context
deploy/           docker-compose for dev databases and Ollama, SQL scripts
tools/            new-module.ps1
```

Quick start: `cd backend; dotnet run --project src/Hosts/Skeleton.Api` and `cd frontend/portal; npm ci; npm start`, then open
http://localhost:4200 and sign in as `admin` / `Change-Me-Dev-2026!`.
