# Platform.Starter.Templates

`dotnet new` template **platform-starter**: .NET 10 modular monolith (SQL Server / PostgreSQL), Angular 21 + PrimeNG portal (Arabic/English),
iauth sign-in, local accounts with optional TOTP, local-LLM gateway, docs (architecture rules, setup guide, ADRs) and CI.

```
dotnet nuget add source https://nuget.pkg.github.com/syyok-mohammad/index.json --name platform-template --username <github-user> --password <token with read:packages>
dotnet new install Platform.Starter.Templates
dotnet new platform-starter -n Company.Product -o product
dotnet new platform-starter --help
```

Source, `setup-windows.ps1` and `TEMPLATE_GUIDE.html`: https://github.com/syyok-mohammad/platform-template (public). Installing from this feed needs a classic GitHub token with `read:packages`.
