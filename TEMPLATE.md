# platform-starter – the template itself

This repository is the source of the `dotnet new` template **platform-starter**, published as the NuGet template package
**Platform.Starter.Templates** on GitHub Packages.
**Full developer guide (new machine → first feature, every option): [TEMPLATE_GUIDE.html](TEMPLATE_GUIDE.html).**
Online: https://syyok-mohammad.github.io/platform-template/ (published by `.github/workflows/pages.yml`; setup script: https://syyok-mohammad.github.io/platform-template/setup-windows.ps1).

## Use it (developers)

The repository is **public**: cloning needs no account. The package feed (GitHub Packages) still needs a classic token: GitHub → Settings → Developer settings → Personal access tokens → **Tokens (classic)** → scope `read:packages`
Fine-grained tokens do not work with the GitHub Packages NuGet feed.

**Windows (recommended):** one script installs the tools (.NET SDK, Node.js LTS, Git, VS Code; optionally Docker, Ollama, PowerShell 7),
applies the settings, adds the feed and installs the template. Get `setup-windows.ps1` from this repository (or copy it from
[TEMPLATE_GUIDE.html](TEMPLATE_GUIDE.html), section "Windows setup with PowerShell"), then in a normal PowerShell window:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\setup-windows.ps1 -DryRun -SkipTemplate   # preview, changes nothing
powershell -NoProfile -ExecutionPolicy Bypass -File .\setup-windows.ps1                         # add -WithDocker / -WithOllama / -WithPwsh
```

**By hand (any OS):**

```powershell
dotnet nuget add source https://nuget.pkg.github.com/syyok-mohammad/index.json --name platform-template --username <your-github-user> --password <token>
#   macOS/Linux: add --store-password-in-clear-text
dotnet new install Platform.Starter.Templates
dotnet new platform-starter --help
dotnet new platform-starter -n Acme.Inventory -o acme-inventory [options]
```

| Task | Command |
|---|---|
| Specific version | `dotnet new install Platform.Starter.Templates::1.2.0` |
| Check / apply updates | `dotnet new update --check-only` · `dotnet new update` |
| Remove | `dotnet new uninstall Platform.Starter.Templates` |
| Without the feed (from source, no token) | `git clone https://github.com/syyok-mohammad/platform-template.git; dotnet new install .\platform-template` |

## Options

| Option | Values (default first) | Effect |
|---|---|---|
| `--database` / `-db` | `Both` · `SqlServer` · `PostgreSql` | migration projects and default `Database:Provider` |
| `--iauth` | `true` · `false` | iauth integration project, vendored packages, sign-in option |
| `--iauth-otp` | `Server` · `Required` · `Disabled` | default `Identity:Iauth:Otp` |
| `--local-accounts` | `true` · `false` | default `Identity:Local:Enabled` (always on when iauth is off) |
| `--totp` | `true` · `false` | default `Identity:Local:TwoFactor:Enabled` |
| `--ai` | `true` · `false` | LLM gateway, Assistant module, its tests |
| `--frontend` | `true` · `false` | Angular portal |

`-n` replaces `Skeleton` everywhere (namespaces, projects, files, cookie and storage names). Do not use identifiers containing
`Skeleton` that are not ours (for example PrimeNG `SkeletonModule`): they would be renamed too.

## Maintain and release (maintainers)

Work here as a normal solution (it builds and tests as `Skeleton`), through pull requests. To release:

```powershell
git switch main; git pull
git tag v1.2.0
git push origin v1.2.0
```

The tag runs `.github/workflows/publish-template.yml`: tests the template, packs `Platform.Starter.Templates 1.2.0`, installs it in an
isolated hive, generates a full and a minimal project, tests both, then pushes the package to GitHub Packages.
(Re-run a version by hand: Actions → publish-template → Run workflow.) Use semantic versions: breaking changes to generated projects → major.

Local check before tagging:

```powershell
dotnet pack pack/Platform.Starter.Templates.csproj -c Release -p:Version=0.0.0-local -o artifacts
dotnet new install artifacts/Platform.Starter.Templates.0.0.0-local.nupkg --debug:custom-hive $env:TEMP\hive
dotnet new platform-starter -n Try.Full -o $env:TEMP\try-full --debug:custom-hive $env:TEMP\hive
```
