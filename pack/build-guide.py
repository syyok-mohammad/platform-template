"""Builds TEMPLATE_GUIDE.html (standalone, CSS inlined) at the template root. Usage (from the repo root): python pack/build-guide.py ."""
import html
import pathlib
import sys

root = pathlib.Path(sys.argv[1])
css = (root / 'docs/assets/docs.css').read_text(encoding='utf-8')
E = html.escape


def code(t):
    return f'<pre><code>{E(t.strip(chr(10)))}</code></pre>'


def rows(header, data):
    h = ''.join(f'<th>{c}</th>' for c in header)
    b = ''.join('<tr>' + ''.join(f'<td>{c}</td>' for c in r) + '</tr>' for r in data)
    return f'<table><tr>{h}</tr>{b}</table>'


P = []


def sec(id_, label, group, body):
    P.append((id_, label, group, body))


REQ = '<span class="badge bad">required</span>'
REC = '<span class="badge">recommended</span>'
OPT = '<span class="badge">optional</span>'

# =========================================================== overview
sec('overview', 'What you get', 'Start', f'''
<p>The <strong>platform-starter</strong> template creates a complete, working solution in one command: code that already builds, has tests,
signs users in and shows real pages, instead of an empty folder.</p>
<div class="grid-3">
<div class="card"><h3>Backend</h3>.NET 10 modular monolith: Platform module (users, roles, sign-in, audit), Sample module (complete CRUD example),
Assistant module (AI chat). SQL Server and/or PostgreSQL. API, convention and architecture tests.</div>
<div class="card"><h3>Portal</h3>Angular 21 + PrimeNG 21: sign-in, list, details, form, charts, AI chat, user admin and account pages.
Arabic and English (right-to-left), light and dark.</div>
<div class="card"><h3>Docs &amp; tooling</h3>Setup guide, architecture page with mandatory rules, decision records, guides, plan, session context,
CI workflow, docker-compose, module generator.</div>
</div>
<h3>Which part do you need?</h3>
{rows(['You are…', 'Read'], [
 ['New to the team, new laptop', '<a href="#quickstart"><strong>New machine: quick path</strong></a> (one page, top to bottom) or the one-script <a href="#windows">Windows setup with PowerShell</a>; details in <a href="#machine">Set up the machine</a> and <a href="#install">Install the template</a>'],
 ['Starting a new platform or tool', '<a href="#options">Choose the options</a> → <a href="#create">Create</a> → <a href="#after-create">First hour</a> → <a href="#feature">Build a feature</a>'],
 ['Configuring an installation', '<a href="#settings">All run-time settings</a> → <a href="#how-to-set">How to set them</a>'],
 ['Joining a project that already exists', '<a href="#machine">Set up the machine</a> → <a href="#join">Join an existing project</a>'],
 ['Maintaining the template', '<a href="#maintain">Maintain the template</a>'],
])}
<div class="callout"><strong>Time needed:</strong> machine setup 30–60 minutes (mostly downloads) · creating and running a project 10 minutes ·
first feature end to end about half a day.</div>
''')

# =========================================================== quick path
sec('quickstart', 'New machine: quick path', 'Start', f'''
<p>Follow these steps in order on a fresh Windows 11 machine. Each step links to the detailed section if something goes wrong.
When you finish you have the tools, the template, a generated project running in the browser and green tests.</p>
<div class="callout"><strong>You need:</strong> a GitHub account with access to the private repository, internet access to github.com, nuget.org and
registry.npmjs.org (or your company mirrors), and permission to install software (or the IT software centre).</div>
<div class="callout ok"><strong>Fastest:</strong> steps 2–6 are done by one PowerShell script, <code>setup-windows.ps1</code>: see
<a href="#windows">Windows setup with PowerShell</a>. Do step 1, run the script, then continue at step 7.</div>

<ol class="steps">
<li><strong>Get access to the repository</strong>. The repository <code>syyok-mohammad/platform-template</code> is <strong>private</strong>: send your GitHub
user name to the owner, who adds you under <em>Settings → Collaborators → Add people</em>. Accept the invitation from the e-mail or from
<a href="https://github.com/notifications">github.com/notifications</a>. Without access, installing the template fails with <em>not found</em>.</li>

<li><strong>Install the tools</strong> (normal PowerShell; accept the prompts). <a href="#machine">Details</a>
{code("""
winget install --id Microsoft.DotNet.SDK.10 -e
winget install --id OpenJS.NodeJS.LTS -e
winget install --id Git.Git -e
winget install --id Microsoft.VisualStudioCode -e
winget install --id Docker.DockerDesktop -e      # optional: real databases, Ollama
""")}
Then <strong>close and reopen</strong> the terminal (Docker Desktop also needs a restart of Windows).</li>

<li><strong>One-time settings</strong>
{code("""
Set-ExecutionPolicy -Scope CurrentUser RemoteSigned
git config --global user.name  "Your Name"
git config --global user.email "you@example.org"
git config --global core.longpaths true
dotnet dev-certs https --trust
code --install-extension ms-dotnettools.csdevkit
code --install-extension angular.ng-template
""")}</li>

<li><strong>Check the versions</strong>
{code("""
dotnet --version     # 10.0.x or later
node --version       # v22 or later (an LTS version: 22, 24, ...)
npm --version        # 10.x or later
git --version
""")}</li>

<li><strong>Create a GitHub token</strong> for the template feed (GitHub Packages always asks for one):
GitHub → your picture → <em>Settings → Developer settings → Personal access tokens → <strong>Tokens (classic)</strong> → Generate new token (classic)</em>.
Tick only <code>read:packages</code>, choose an expiry, generate, and copy the token (it is shown once).
<span class="muted">Fine-grained tokens do not work with the NuGet registry of GitHub Packages.</span></li>

<li><strong>Add the feed and install the template</strong>
{code("""
$ghUser  = Read-Host "GitHub user name"
$ghToken = Read-Host "GitHub token (classic, read:packages)"
dotnet nuget add source https://nuget.pkg.github.com/syyok-mohammad/index.json `
  --name platform-template --username $ghUser --password $ghToken
dotnet new install Platform.Starter.Templates
dotnet new list platform-starter                 # shows: platform-starter  [C#]  Web/Platform/...
""")}
<span class="muted">The token is stored encrypted for your Windows user in <code>%APPDATA%\\NuGet\\NuGet.Config</code>. No token at hand?
<a href="#install-source">Install from source</a> instead.</span></li>

<li><strong>Create a project</strong> (choose the options with your lead: <a href="#options">all options</a>)
{code("""
mkdir C:\\src; cd C:\\src
dotnet new platform-starter -n Acme.Demo -o demo
cd demo
""")}</li>

<li><strong>Start the backend</strong> (terminal 1)
{code("""
cd C:\\src\\demo\\backend
dotnet tool restore
dotnet run --project src/Hosts/Acme.Demo.Api      # wait for: Now listening on: http://localhost:5080
""")}</li>

<li><strong>Start the portal</strong> (terminal 2)
{code("""
cd C:\\src\\demo\\frontend\\portal
npm ci
npm start                                          # http://localhost:4200
""")}</li>

<li><strong>Sign in</strong> at <code>http://localhost:4200</code>: <em>Local account</em> <code>admin</code> / <code>Change-Me-Dev-2026!</code> (scan the QR code with an
authenticator app), or <em>Organization account</em> <code>dev.gm</code>, any password, OTP <code>123456</code>. Open Requests, Dashboard and the AI assistant;
switch to العربية and dark mode.</li>

<li><strong>Run the tests</strong> (stop the backend first or use a third terminal)
{code("""
cd C:\\src\\demo\\backend;           dotnet test Acme.Demo.slnx
cd C:\\src\\demo\\frontend\\portal;   npm test
""")}</li>

<li><strong>Read the rules</strong> of the generated project once: <code>AGENTS.md</code>, then <code>docs/architecture/index.html</code>
(must / must-not, API rules, AI rules) and <code>docs/SETUP_GUIDE.html</code>.</li>
</ol>

<h3>Done when</h3>
{rows(['Check', 'Expected'], [
 ['<code>dotnet new list platform-starter</code>', 'one line, template <code>platform-starter</code>'],
 ['<code>dotnet build</code> in <code>backend</code>', '<code>0 Warning(s)</code>, <code>0 Error(s)</code>'],
 ['<code>http://localhost:5080/health/live</code>', '<code>{"status":"live"}</code>'],
 ['<code>http://localhost:4200</code>', 'sign-in page; after sign-in the home page with the menu'],
 ['<code>dotnet test</code> / <code>npm test</code>', 'all tests passed'],
])}
<p>Next: <a href="#after-create">First hour on a new project</a> (if you start a real product) or <a href="#feature">Build a feature end to end</a> (to learn the patterns).
Joining an existing project instead? Skip steps 7–11 and follow <a href="#join">Join an existing project</a>.</p>
''')

# =========================================================== windows powershell
ps_script = (root / 'setup-windows.ps1').read_text(encoding='utf-8')
sec('windows', 'Windows setup with PowerShell', 'Machine', f"""
<p><code>setup-windows.ps1</code> prepares a Windows 10/11 machine in one run: tools, settings, the GitHub Packages feed and the template.
It works in the built-in <strong>Windows PowerShell 5.1</strong> and in PowerShell 7, skips anything already done, and can be run again at any time
(for example with a new token).</p>

<h3>1. Get access</h3>
<p>The repository is <strong>private</strong>. Ask the owner to add your GitHub user as a collaborator, accept the invitation, and create a classic token with
<code>read:packages</code> (<a href="#quickstart">quick path</a> steps 1 and 5). The script asks for the token; it is not shown on screen and is stored
encrypted for your Windows user only.</p>

<h3>2. Get the script</h3>
{rows(['Way', 'How'], [
 ['Copy it from this guide', 'Open <a href="#ps-script-listing">the script listing</a> below → <em>Copy</em> → paste into Notepad → <em>Save as</em> <code>C:\\src\\setup-windows.ps1</code> (Save as type: <em>All files</em>). The script is plain ASCII, so any encoding works.'],
 ['Download from GitHub', 'Signed in to GitHub, open the repository → <code>setup-windows.ps1</code> → <em>Download raw file</em>, then in PowerShell: <code>Unblock-File $HOME\\Downloads\\setup-windows.ps1</code>'],
 ['Clone the repository', 'If Git is already installed: <code>git clone https://github.com/syyok-mohammad/platform-template.git</code> (Git Credential Manager opens the browser to sign in the first time). The script is in the root folder.'],
])}

<h3>3. Run it</h3>
<p>Open <strong>Windows Terminal</strong> or <strong>PowerShell</strong> as your normal user (not "Run as administrator"; the script asks for elevation
only once, for Windows long paths).</p>
{code("""
cd C:\\src
# preview: shows what would be installed or changed, changes nothing
powershell -NoProfile -ExecutionPolicy Bypass -File .\\setup-windows.ps1 -DryRun -SkipTemplate

# run it (add -WithDocker / -WithOllama / -WithPwsh if you want those too)
powershell -NoProfile -ExecutionPolicy Bypass -File .\\setup-windows.ps1 -WithDocker
""")}
<div class="callout warn">If the script installed tools and then reports <em>dotnet not found</em>, open a <strong>new</strong> PowerShell window and run it again:
Windows only adds new programs to <code>PATH</code> for new windows. Everything already done is skipped.</div>

<h3>Parameters</h3>
{rows(['Parameter', 'Effect'], [
 ['<code>-DryRun</code>', 'Print what would be done; change nothing. Combine with <code>-SkipTemplate</code> to avoid the token prompt.'],
 ['<code>-WithDocker</code>', 'Also install Docker Desktop (restart Windows afterwards, then start Docker Desktop once).'],
 ['<code>-WithOllama</code>', 'Also install Ollama (local LLM).'],
 ['<code>-WithPwsh</code>', 'Also install PowerShell 7.'],
 ['<code>-SkipTools</code>', 'Do not install tools; only settings, feed and template.'],
 ['<code>-SkipTemplate</code>', 'Only tools and settings; no GitHub token needed.'],
 ['<code>-GitHubUser &lt;name&gt;</code>', 'Use this GitHub user name instead of asking.'],
])}

<h3>What it does</h3>
{rows(['Step', 'Details', 'Skipped when'], [
 ['Checks', 'Windows, PowerShell version, administrator warning, <code>winget</code> present', '—'],
 ['Tools', '<code>winget install</code>: .NET 10 SDK, Node.js LTS, Git, VS Code (+ Docker Desktop, Ollama, PowerShell 7 on request)', 'already installed (.NET: any SDK 10 or later)'],
 ['PATH', 'reloads <code>PATH</code> in the running window', '—'],
 ['Versions', 'prints .NET SDK, Node.js, npm and Git versions; warns about Node.js older than 22 or a non-LTS version', '—'],
 ['Execution policy', '<code>Set-ExecutionPolicy -Scope CurrentUser RemoteSigned</code>', 'already RemoteSigned/Unrestricted/Bypass'],
 ['Git', 'asks for <code>user.name</code> / <code>user.email</code>; sets <code>core.longpaths</code>', 'values already set'],
 ['Windows long paths', '<code>LongPathsEnabled=1</code> through one UAC prompt (Cancel = skip)', 'already enabled'],
 ['HTTPS certificate', '<code>dotnet dev-certs https --trust</code>', 'no .NET SDK'],
 ['VS Code', 'extensions C# Dev Kit, Angular Language Service, EditorConfig', 'already installed / no VS Code'],
 ['Feed', '<code>dotnet nuget add source</code> (or <code>update source</code>) <code>platform-template</code> with your user and token', '<code>-SkipTemplate</code>'],
 ['Template', '<code>dotnet new install Platform.Starter.Templates --force</code>, then lists it', '<code>-SkipTemplate</code>'],
 ['Summary', 'table of every item and the next commands to run', '—'],
])}

<h3 id="ps-tips">PowerShell essentials for this project</h3>
{rows(['Task', 'PowerShell'], [
 ['Reload PATH in this window after installing something', '<code>$env:Path = [Environment]::GetEnvironmentVariable("Path","Machine") + ";" + [Environment]::GetEnvironmentVariable("Path","User")</code>'],
 ['Which program runs', '<code>Get-Command dotnet</code> · <code>where.exe node</code>'],
 ['Environment variable for this window only', '<code>$env:ASPNETCORE_ENVIRONMENT = "Development"</code>'],
 ['Environment variable for your user (new windows)', '<code>[Environment]::SetEnvironmentVariable("IAUTH_CLIENT_SECRET", "&lt;secret&gt;", "User")</code>'],
 ['Remove it again', '<code>[Environment]::SetEnvironmentVariable("IAUTH_CLIENT_SECRET", $null, "User")</code>'],
 ['Type a secret without showing it', '<code>$t = Read-Host "Token" -AsSecureString</code>'],
 ['Run the next command only if the previous one worked', 'PowerShell 5.1: <code>dotnet build; if ($?) { dotnet test }</code> · PowerShell 7: <code>dotnet build &amp;&amp; dotnet test</code>'],
 ['Continue a long command on the next line', 'end the line with a backtick <code>`</code> (no space after it)'],
 ['Open the portal in a second window', '<code>Start-Process powershell -ArgumentList "-NoExit","-Command","cd C:\\src\\demo\\frontend\\portal; npm start"</code>'],
 ['Who is using port 5080', '<code>Get-NetTCPConnection -LocalPort 5080 | Select-Object OwningProcess</code> then <code>Stop-Process -Id &lt;pid&gt;</code>'],
 ['Call the API', '<code>Invoke-RestMethod http://localhost:5080/health/live</code> (in 5.1 <code>curl</code> is an alias: use <code>curl.exe</code>)'],
 ['Execution policy settings', '<code>Get-ExecutionPolicy -List</code>'],
 ['Files downloaded from the internet refuse to run', '<code>Get-ChildItem -Recurse -Filter *.ps1 | Unblock-File</code>'],
 ['NuGet feeds and template installs', '<code>dotnet nuget list source</code> · <code>dotnet new uninstall</code>'],
 ['Containers', '<code>docker compose -f deploy\\docker-compose.yml up -d postgres</code> · <code>docker ps</code> · <code>docker compose -f deploy\\docker-compose.yml down</code>'],
])}

<h3 id="ps-script-listing">The script</h3>
<details class="listing"><summary><code>setup-windows.ps1</code> ({len(ps_script.splitlines())} lines) – click to show</summary>
<button type="button" class="copybtn" data-target="ps-script">Copy</button>
<pre id="ps-script"><code>{E(ps_script)}</code></pre>
</details>
""")

# =========================================================== machine
sec('machine', 'Set up the machine', 'Machine', f'''
<div class="callout ok">On Windows the <a href="#windows">PowerShell setup script</a> does everything in this section for you. Use this section to
understand it, to install by hand, or for macOS and Linux.</div>
<p>Commands are for <strong>Windows 11</strong> in PowerShell (Windows Terminal, as your normal user; an administrator terminal only where noted).
macOS and Linux: see <a href="#other-os">other operating systems</a>.</p>
<h3>Tools</h3>
{rows(['Tool', 'Version', 'Why', ''], [
 ['.NET SDK', '10.0.100+', 'build and run the backend, <code>dotnet new</code>', REQ],
 ['Node.js LTS + npm', '22.x or 24.x / npm 10+', 'build and run the portal', REQ],
 ['Git', '2.40+', 'source control', REQ],
 ['Editor', 'VS Code, Visual Studio 2026 or Rider', 'editing and debugging', REQ],
 ['Docker Desktop', 'current (WSL 2)', 'SQL Server, PostgreSQL and Ollama containers', REC],
 ['Ollama', '0.6+', 'local LLM without Docker', OPT],
 ['Authenticator app (phone)', 'Microsoft / Google Authenticator', 'TOTP of the dev admin', OPT],
 ['Database tool', 'Azure Data Studio, SSMS, DBeaver, pgAdmin', 'inspect tables', OPT],
])}
<h3>Install with winget</h3>
{code("""
winget install --id Microsoft.DotNet.SDK.10 -e
winget install --id OpenJS.NodeJS.LTS -e
winget install --id Git.Git -e
winget install --id Microsoft.VisualStudioCode -e
# optional
winget install --id Docker.DockerDesktop -e        # restart Windows, then start Docker Desktop once
winget install --id Ollama.Ollama -e
""")}
<p class="muted">No winget or it is blocked? Use the installers from the official sites (dot.net, nodejs.org, git-scm.com, code.visualstudio.com,
docker.com, ollama.com) or the company software centre. Reopen the terminal afterwards so <code>PATH</code> is refreshed.</p>
<h3>One-time settings</h3>
{code("""
# allow local scripts (tools/new-module.ps1, npm.ps1) for your user
Set-ExecutionPolicy -Scope CurrentUser RemoteSigned

# Git
git config --global user.name  "Your Name"
git config --global user.email "you@example.org"
git config --global core.longpaths true
git config --global init.defaultBranch main

# Windows long paths (administrator PowerShell, once per machine)
New-ItemProperty -Path HKLM:\\SYSTEM\\CurrentControlSet\\Control\\FileSystem -Name LongPathsEnabled -Value 1 -PropertyType DWORD -Force

# trust the ASP.NET Core development certificate
dotnet dev-certs https --trust
""")}
<h3>Company proxy or closed network</h3>
<ul>
<li><strong>Proxy</strong>: user environment variables <code>HTTPS_PROXY</code> / <code>HTTP_PROXY</code> (and <code>NO_PROXY=localhost,127.0.0.1</code>).</li>
<li><strong>npm mirror</strong>: <code>npm config set registry https://&lt;internal-npm-mirror&gt;/</code></li>
<li><strong>NuGet mirror</strong>: add it to <code>backend/nuget.config</code> of the project; keep the <code>vendored</code> source (iauth packages).</li>
<li><strong>Container images</strong>: if Docker Hub / MCR are blocked, point the <code>image:</code> lines of <code>deploy/docker-compose.yml</code> to the internal registry.</li>
</ul>
<h3>Editor</h3>
{code("""
code --install-extension ms-dotnettools.csdevkit
code --install-extension angular.ng-template
code --install-extension editorconfig.editorconfig
code --install-extension ms-azuretools.vscode-docker
""")}
<p><strong>Visual Studio 2026</strong>: workload <em>ASP.NET and web development</em>; open <code>backend/&lt;Name&gt;.slnx</code>; run the portal from a terminal.
<strong>Rider</strong>: open the <code>.slnx</code>; Angular support is built in.</p>
<h3 id="verify-machine">Check</h3>
{code("""
dotnet --version     # 10.0.x
node --version       # v22.x or v24.x
npm --version        # 10.x+
git --version
docker version       # optional: Client and Server both answer
ollama --version     # optional
""")}
<h3 id="other-os">Other operating systems</h3>
{rows(['', 'macOS (Homebrew)', 'Ubuntu / Debian'], [
 ['.NET 10', '<code>brew install --cask dotnet-sdk</code>', '<code>sudo apt install dotnet-sdk-10.0</code> (Microsoft feed if missing)'],
 ['Node LTS', '<code>brew install node@22</code>', '<code>nvm install 22</code>'],
 ['Docker', 'Docker Desktop or Colima', '<code>sudo apt install docker.io docker-compose-v2</code>'],
 ['Ollama', '<code>brew install ollama</code>', '<code>curl -fsSL https://ollama.com/install.sh | sh</code>'],
 ['Module script', 'PowerShell 7: <code>brew install powershell</code>, then <code>pwsh tools/new-module.ps1</code>', '<code>sudo snap install powershell --classic</code>'],
])}
<p class="muted">SQL Server images are x64 only: on Apple Silicon use PostgreSQL or Rosetta emulation in Docker Desktop.</p>
''')

# =========================================================== install
sec('install', 'Install the template', 'Template', f'''
<p>The template is published as the NuGet template package <strong>Platform.Starter.Templates</strong> on GitHub Packages
(source: <a href="https://github.com/syyok-mohammad/platform-template">github.com/syyok-mohammad/platform-template</a>).
The repository and the package are <strong>private</strong>: you need to be a collaborator (ask the owner; accept the invitation) before anything below works.
On Windows, <a href="#windows">setup-windows.ps1</a> does steps 1–2 for you after you create the token.</p>
<h3>1. Create a GitHub token (once)</h3>
<ol class="steps">
<li>GitHub → <em>Settings → Developer settings → Personal access tokens → Tokens (classic) → Generate new token</em>.</li>
<li>Tick only <code>read:packages</code>, set an expiry; if your organization uses SSO, click <em>Configure SSO → Authorize</em> next to the token.</li>
<li>Copy the token (shown once) and treat it like a password. If installing later fails with <em>403</em> although you are a collaborator,
create the token again with <code>repo</code> in addition to <code>read:packages</code>.</li>
<li><span class="muted">Use a <strong>classic</strong> token: fine-grained tokens are not supported by the NuGet registry of GitHub Packages.</span></li>
</ol>
<h3>2. Add the feed and install</h3>
{code("""
dotnet nuget add source https://nuget.pkg.github.com/syyok-mohammad/index.json `
  --name platform-template --username <your-github-user> --password <token>
#   macOS / Linux: add --store-password-in-clear-text

dotnet new install Platform.Starter.Templates
dotnet new list platform-starter
dotnet new platform-starter --help
""")}
{rows(['Task', 'Command'], [
 ['Install a specific version', '<code>dotnet new install Platform.Starter.Templates::1.2.0</code>'],
 ['Check for / apply updates', '<code>dotnet new update --check-only</code> · <code>dotnet new update</code>'],
 ['List installed templates', '<code>dotnet new uninstall</code> (without an argument)'],
 ['Remove', '<code>dotnet new uninstall Platform.Starter.Templates</code>'],
 ['Token expired / 401', '<code>dotnet nuget update source platform-template --username &lt;user&gt; --password &lt;new token&gt;</code>'],
 ['Feed already added (<em>name already exists</em>)', 'use <code>dotnet nuget update source platform-template …</code>; check with <code>dotnet nuget list source</code>'],
 ['Releases and versions', '<a href="https://github.com/syyok-mohammad/platform-template/pkgs/nuget/Platform.Starter.Templates">package page</a> · <a href="https://github.com/syyok-mohammad/platform-template/actions">workflow runs</a>'],
])}
<h3 id="install-source">Alternative: install from source</h3>
<p>Useful to try a branch or when the feed is not reachable. You still need access to the private repository; the first <code>git clone</code> opens
the browser to sign in (Git Credential Manager) and remembers you. Update with <code>git pull</code> and the install command again with <code>--force</code>.</p>
{code("""
git clone https://github.com/syyok-mohammad/platform-template.git
dotnet new install .\\platform-template            # keep the folder: the install points to it
""")}
''')

# =========================================================== options (template)
sec('options', 'All template options', 'Template', f'''
<p>Options are chosen once, when the project is created. Options that <em>remove code</em> (<code>--iauth false</code>, <code>--ai false</code>,
one database, <code>--frontend false</code>) are hard to undo; options that only set a <em>default value</em> can be changed later in configuration.</p>
<h3>Standard <code>dotnet new</code> options</h3>
{rows(['Option', 'Meaning', 'Example'], [
 ['<code>-n</code>, <code>--name</code>', 'Product name in PascalCase with dots. Replaces <code>Skeleton</code> in every namespace, project, folder and file name; the lower-case form (<code>saso.inventory</code>) replaces <code>skeleton</code> in issuer, audience, cookie, storage keys, user-secrets id, iauth client id.', '<code>-n Saso.Inventory</code>'],
 ['<code>-o</code>, <code>--output</code>', 'Target folder (created). Without it: a folder named after <code>-n</code>.', '<code>-o inventory</code>'],
 ['<code>--dry-run</code>', 'Show what would be created; write nothing.', ''],
 ['<code>--force</code>', 'Allow writing into a folder that has files (overwrites!).', ''],
 ['<code>-h</code>, <code>--help</code>', 'List the options below with their defaults.', ''],
])}
<h3>Template options</h3>
{rows(['Option', 'Values (default <strong>bold</strong>)', 'What it changes in the generated project', 'Change later?'], [
 ['<code>--database</code>, <code>-db</code>', '<strong>Both</strong> · SqlServer · PostgreSql',
  'Keeps the <code>*.Migrations.SqlServer</code> and/or <code>*.Migrations.PostgreSql</code> projects (and their solution entries, Api references, docker-compose service, <code>deploy/sql</code> folder, provider adapter code). Sets <code>Database:Provider</code> (Both → SqlServer).',
  'Provider at run time: yes (among kept engines). Adding an engine later: create its migrations projects by hand.'],
 ['<code>--iauth</code>', '<strong>true</strong> · false',
  'false removes <code>src/Integrations/*.Iauth</code>, <code>packages/vendored</code>, the vendored NuGet source, iauth tests, <code>InternalAuthClient</code> and <code>Identity:Iauth</code> settings, and sets <code>Identity:DefaultProvider</code> to <code>local</code>.',
  'Off at run time: <code>Identity:Iauth:Enabled=false</code>. Adding back: copy from a fresh project.'],
 ['<code>--iauth-otp</code>', '<strong>Server</strong> · Required · Disabled',
  'Sets <code>Identity:Iauth:Otp</code>. Server = follow iauth\'s <em>RequireOtp</em> for the client; Required = always ask for the e-mail code; Disabled = never (iauth must also have RequireOtp=false for the client).',
  'Yes, setting.'],
 ['<code>--local-accounts</code>', '<strong>true</strong> · false',
  'Sets <code>Identity:Local:Enabled</code>. Code stays (always on when <code>--iauth false</code>, otherwise nobody could sign in).',
  'Yes, setting.'],
 ['<code>--totp</code>', '<strong>true</strong> · false',
  'Sets <code>Identity:Local:TwoFactor:Enabled</code> (authenticator-app second factor for local accounts). Code stays.',
  'Yes, setting.'],
 ['<code>--ai</code>', '<strong>true</strong> · false',
  'false removes <code>BuildingBlocks.AI</code>, the Assistant module, its tests and the <code>Llm</code> settings and the Ollama container. The portal hides the assistant page.',
  'Off at run time: <code>Llm:Enabled=false</code>. Adding back: copy from a fresh project.'],
 ['<code>--frontend</code>', '<strong>true</strong> · false',
  'false removes <code>frontend/</code> and the frontend CI job (API-only services).',
  'Copy <code>frontend/</code> from a fresh project with the same name.'],
])}
<h3>Recipes</h3>
{rows(['Scenario', 'Command'], [
 ['Everything (AD sign-in, both engines, AI, portal)', '<code>dotnet new platform-starter -n Saso.Inventory -o inventory</code>'],
 ['SQL Server shop, OTP always', '<code>dotnet new platform-starter -n Saso.Contracts -o contracts -db SqlServer --iauth-otp Required</code>'],
 ['PostgreSQL, AD sign-in without OTP, no AI', '<code>dotnet new platform-starter -n Saso.Survey -o survey -db PostgreSql --iauth-otp Disabled --ai false</code>'],
 ['Small team tool: local users only, no TOTP, no AI', '<code>dotnet new platform-starter -n Saso.Rota -o rota -db PostgreSql --iauth false --totp false --ai false</code>'],
 ['AD only (no local accounts in the sign-in page)', '<code>dotnet new platform-starter -n Saso.Hub -o hub --local-accounts false</code> (break-glass admin: <code>create-admin</code> command)'],
 ['API-only service', '<code>dotnet new platform-starter -n Saso.Sync -o sync --frontend false --ai false</code>'],
 ['See the result first', 'add <code>--dry-run</code> to any of the above'],
])}
''')

# =========================================================== create
sec('create', 'Create the project', 'Template', f'''
{code("""
cd C:\\Users\\<you>\\source\\repos
dotnet new platform-starter -n Saso.Inventory -o inventory
cd inventory
git init
git add .
git commit -m "Create from platform-starter"
""")}
<h3>What you get</h3>
{code("""
inventory/
├─ AGENTS.md, CLAUDE.md          rules for developers and coding agents
├─ README.md
├─ backend/
│  ├─ Saso.Inventory.slnx        the solution
│  ├─ Directory.Build.props      .NET 10, nullable, warnings are errors
│  ├─ Directory.Packages.props   every NuGet version in one place
│  ├─ nuget.config, packages/vendored/          (--iauth)
│  ├─ src/BuildingBlocks/        kernel, persistence, AI gateway (--ai)
│  ├─ src/Modules/Platform|Sample|Assistant/    Assistant: (--ai)
│  ├─ src/Integrations/          iauth adapter (--iauth)
│  ├─ src/Hosts/Saso.Inventory.Api/             Program.cs, appsettings*.json
│  └─ tests/                     API, convention and architecture tests
├─ frontend/portal/              Angular 21 workspace (--frontend)
├─ docs/                         SETUP_GUIDE.html, architecture/, decisions/, guides/, …
├─ deploy/                       docker-compose.yml, sql/
├─ tools/new-module.ps1
└─ .github/workflows/ci.yml
""")}
''')

# =========================================================== try
sec('try', 'Run it the first time', 'Run', f'''
<p>No database, iauth or model is needed: Development uses an in-memory database, the iauth mock and a fake model.</p>
<ol class="steps">
<li><strong>Backend</strong> (terminal 1)
{code("""
cd backend
dotnet tool restore
dotnet build Saso.Inventory.slnx                 # 0 Warning(s), 0 Error(s)
dotnet run --project src/Hosts/Saso.Inventory.Api
""")}
Wait for <code>Now listening on: http://localhost:5080</code>; check <code>http://localhost:5080/health/live</code>.</li>
<li><strong>Portal</strong> (terminal 2)
{code("""
cd frontend/portal
npm ci           # first time 1–3 minutes
npm start        # http://localhost:4200
""")}</li>
<li><strong>Sign in</strong>
{rows(['Sign-in option', 'Credentials'], [
 ['Local account', '<code>admin</code> / <code>Change-Me-Dev-2026!</code> → scan the QR code, enter the code, keep the recovery codes (when TOTP is on).'],
 ['Organization account (iauth mock)', '<code>dev.gm</code> (admin) · <code>dev.manager</code> / <code>dev.user</code> (member) · any password · OTP <code>123456</code>.'],
])}</li>
<li><strong>Explore</strong>: Requests (list → details → edit), New request (complete form), Dashboard (charts), AI assistant, Users &amp; roles, My account; switch
<em>العربية</em> and dark mode in the top bar.</li>
<li><strong>Tests</strong>
{code("""
cd backend;          dotnet test Saso.Inventory.slnx
cd frontend/portal;  npm test
""")}</li>
</ol>
<h3>Debugging</h3>
<ul>
<li><strong>Visual Studio / Rider</strong>: startup project <code>Saso.Inventory.Api</code>, <kbd>F5</kbd>; keep <code>npm start</code> in a terminal.</li>
<li><strong>VS Code</strong>: <em>Run and Debug → C#</em> → the Api project; portal in the browser DevTools (source maps on).</li>
<li><strong>Hot reload</strong>: <code>dotnet watch --project src/Hosts/Saso.Inventory.Api</code>; the portal reloads by itself.</li>
<li><strong>API exploration</strong>: <code>http://localhost:5080/openapi/v1.json</code> (Development) in Postman, Bruno or an <code>.http</code> file.</li>
</ul>
''')

# =========================================================== after create
sec('after-create', 'First hour on a new project', 'Run', f'''
{rows(['#', 'Task', 'Where'], [
 ['1', 'Product name, browser title, logo', '<code>frontend/portal/src/environments/environment.ts</code> (<code>productName</code>), <code>src/index.html</code>, <code>public/favicon.svg</code>'],
 ['2', 'Brand colours', '<code>src/app/core/theme/preset.ts</code>, <code>src/styles/_tokens.scss</code>'],
 ['3', 'iauth client (if used)', 'register a client with the iauth team; set <code>InternalAuthClient:ClientId</code> and <code>Identity:Iauth:ClientId</code>'],
 ['4', 'First administrators', '<code>Identity:SeedRoles</code>, e.g. <code>{ "first.admin": [ "PlatformAdmin" ] }</code>'],
 ['5', 'Describe the product and plan', '<code>docs/session-context/RESUME_HERE.md</code>, <code>docs/implementation-plan/</code>'],
 ['6', 'Push and enable CI', '<code>.github/workflows/ci.yml</code> (or the same steps in Azure DevOps)'],
 ['7', 'Read the rules once', '<code>docs/architecture/index.html</code>: Must / must not, API design rules, AI rules'],
])}
<div class="callout">Keep the <strong>Sample</strong> module as the reference until your first real module works, then remove it: its folder, solution entries,
Api project references, <code>new SampleModule()</code> in <code>Program.cs</code>, <code>Modules:sample</code>, portal <code>features/sample</code>,
its routes and menu entries, and the <code>requests.*</code>, <code>form.*</code>, <code>charts.*</code> translations.</div>
''')

# =========================================================== settings reference
S = lambda k: f'<code>{k}</code>'
sec('settings', 'All run-time settings', 'Configure', f'''
<p>Every setting of the API, with its default and when to change it. Section names are JSON paths in <code>appsettings.json</code>; as environment
variables use <code>__</code> instead of <code>:</code> (<code>Identity__Local__Enabled=false</code>). Items marked with a template option exist only
when that option was on.</p>

<h3 id="set-host">Host and environment</h3>
{rows(['Setting', 'Default', 'Meaning'], [
 [S('ASPNETCORE_ENVIRONMENT') + ' (env var)', '<code>Development</code> via launchSettings', '<code>Development</code> enables dev conveniences (in-memory DB, dev admin, OpenAPI, mock, fake model). Anything else turns on the startup safety rules.'],
 [S('ASPNETCORE_URLS') + ' (env var)', '<code>http://localhost:5080</code> (launchSettings)', 'Listen addresses.'],
 [S('Logging:LogLevel:*'), 'Information / Warning', 'Log levels per category.'],
 [S('AllowedHosts'), '<code>*</code>', 'Host header filter; set the real host names in production.'],
 [S('Cors:Origins'), '<code>[]</code> (dev: <code>http://localhost:4200</code>)', 'Browser origins allowed to call the API with credentials.'],
 [S('DataProtection:KeysPath'), 'empty → <code>data/keys</code> beside the app', 'Key ring that encrypts TOTP secrets. Persistent and backed up in production.'],
])}

<h3 id="set-db">Database</h3>
{rows(['Setting', 'Default', 'Meaning'], [
 [S('Database:Provider'), 'from <code>--database</code> (dev: <code>InMemory</code>)', '<code>SqlServer</code> · <code>PostgreSql</code> · <code>InMemory</code> (Development only).'],
 [S('ConnectionStrings:Default'), '—', 'Connection string; wins over <code>Database:ConnectionString</code>. From user secrets, environment or vault only.'],
 [S('Database:ConnectionString'), 'empty', 'Alternative place for the connection string (do not commit a real one).'],
 [S('Database:CommandTimeoutSeconds'), '30', 'SQL command timeout.'],
 [S('Database:MigrateOnStartup'), '<code>false</code> (dev: <code>true</code>)', 'Apply migrations when the web app starts. Production: keep false and run <code>migrate</code> in the pipeline.'],
])}

<h3 id="set-modules">Modules</h3>
{rows(['Setting', 'Default', 'Meaning'], [
 [S('Modules:&lt;name&gt;:Enabled'), '<code>true</code>', 'Switch a module (services, endpoints, migrations, menu items) off without a rebuild. Names: <code>sample</code>, <code>assistant</code> (--ai), your modules.'],
])}

<h3 id="set-identity">Identity (all providers)</h3>
{rows(['Setting', 'Default', 'Meaning'], [
 [S('Identity:DefaultProvider'), '<code>iauth</code> (or <code>local</code> with --iauth false)', 'Sign-in option selected first in the portal.'],
 [S('Identity:DefaultRoles'), '<code>["Member"]</code>', 'Roles for users created on first sign-in through iauth.'],
 [S('Identity:SeedRoles'), '<code>{}</code> (dev: <code>dev.gm → PlatformAdmin</code>)', 'Roles by user name, applied when that user is first provisioned (first administrators).'],
 [S('Identity:Roles'), '<code>{}</code> = defaults', 'Role → permissions (<code>*</code> = all). Defaults: PlatformAdmin <code>*</code>; Auditor <code>platform.audit.read</code>; Member all non-platform permissions. When set, it replaces the defaults.'],
 [S('Identity:SignInRateLimitPerMinute'), '30', 'Requests to <code>/auth/*</code> per client IP per minute (then 429).'],
 [S('Identity:Tokens:Issuer') + ' / ' + S('Audience'), '<code>&lt;name&gt;</code> / <code>&lt;name&gt;-api</code>', 'JWT issuer and audience.'],
 [S('Identity:Tokens:AccessTokenMinutes'), '15', 'Access token lifetime (kept in memory by the portal).'],
 [S('Identity:Tokens:RefreshTokenHours'), '8', 'Refresh cookie lifetime (rotated on every use).'],
 [S('Identity:Tokens:StepTokenMinutes'), '10', 'Time to finish OTP / TOTP / password-change steps.'],
 [S('Identity:Tokens:SigningKey'), 'empty = random per process (dev only)', 'Base64 HMAC key ≥ 32 bytes. <strong>Required in production</strong>, from the vault (<code>Identity__Tokens__SigningKey</code>).'],
])}

<h3 id="set-local">Local accounts and TOTP</h3>
{rows(['Setting', 'Default', 'Meaning'], [
 [S('Identity:Local:Enabled'), 'from <code>--local-accounts</code>', 'Accept local sign-ins.'],
 [S('Identity:Local:ShowOnSignIn'), '<code>true</code>', 'Show the option on the sign-in page (false: break-glass only, via API <code>provider=local</code>).'],
 [S('Identity:Local:DisplayName') + ' / ' + S('DisplayNameAr'), 'Local account / حساب محلي', 'Labels in the portal.'],
 [S('Identity:Local:MinimumLength'), '12', 'Password length.'],
 [S('Identity:Local:RequiredCharacterClasses'), '3', 'Of upper, lower, digit, symbol.'],
 [S('Identity:Local:PasswordHistory'), '5', 'Last N passwords cannot be reused (0 = off).'],
 [S('Identity:Local:MaxFailedAttempts') + ' / ' + S('LockoutMinutes'), '5 / 15', 'Lockout after failures, and for how long.'],
 [S('Identity:Local:PasswordExpiryDays'), '0', 'Force a change after N days (0 = never).'],
 [S('Identity:Local:TwoFactor:Enabled'), 'from <code>--totp</code>', 'Authenticator-app second factor.'],
 [S('Identity:Local:TwoFactor:RequireForRoles'), '<code>["PlatformAdmin"]</code>', 'Roles that must enrol at sign-in; everyone else may enrol under My account.'],
 [S('Identity:Local:TwoFactor:Issuer'), '<code>&lt;Name&gt;</code>', 'Name shown in the authenticator app.'],
 [S('Identity:Local:DevAdmin:UserName') + ' / ' + S('Password'), 'dev: <code>admin</code> / <code>Change-Me-Dev-2026!</code>', 'Development only: created when no local account exists. The password must pass the policy (not containing the user name).'],
])}

<h3 id="set-iauth">iauth (--iauth)</h3>
{rows(['Setting', 'Default', 'Meaning'], [
 [S('Identity:Iauth:Enabled'), '<code>true</code>', 'Offer organization sign-in.'],
 [S('Identity:Iauth:ClientId'), '<code>&lt;name&gt;</code>', 'Client id at iauth (same as <code>InternalAuthClient:ClientId</code>).'],
 [S('Identity:Iauth:DisplayName') + ' / ' + S('DisplayNameAr'), 'Organization account / حساب الجهة', 'Labels in the portal.'],
 [S('Identity:Iauth:BrowserBaseUrl'), 'empty', 'Public iauth URL for browser SSO when it differs from the server-to-server <code>BaseUrl</code>.'],
 [S('Identity:Iauth:Otp'), 'from <code>--iauth-otp</code>', '<code>Server</code> · <code>Required</code> · <code>Disabled</code>.'],
 [S('Identity:Iauth:Features:Sso'), '<code>true</code>', 'Browser single sign-on with other iauth apps (needs Remote mode).'],
 [S('Identity:Iauth:Features:Directory'), '<code>false</code>', 'People search (<code>/platform/users/directory</code>).'],
 [S('Identity:Iauth:Features:Notifications'), '<code>false</code>', 'Send e-mail through iauth (<code>IEmailSender</code>); otherwise e-mails are only logged.'],
 [S('InternalAuthClient:Mode'), '<code>Remote</code> (dev: <code>Mock</code>)', '<code>Remote</code> calls iauth over HTTPS; <code>Mock</code> runs an in-process engine with personas (refused in production).'],
 [S('InternalAuthClient:BaseUrl'), 'the organization iauth URL', 'iauth API address.'],
 [S('InternalAuthClient:ClientId'), '<code>&lt;name&gt;</code>', 'Registered client id.'],
 [S('IAUTH_CLIENT_SECRET') + ' (env var)', '—', 'Client secret (name configurable with <code>InternalAuthClient:ClientSecretEnvironmentVariable</code>). Never in a file.'],
 [S('InternalAuthClient:TimeoutSeconds'), '30', 'HTTP timeout.'],
 [S('InternalAuthClient:MockOtpCode'), '<code>123456</code>', 'Mock: the OTP that always works.'],
 [S('InternalAuthClient:MockAllowOtpBypass'), 'dev: <code>false</code>', 'Mock: accept any code.'],
 [S('InternalAuthClient:MockUseHrDirectory') + ' / ' + S('MockUseAlmajlisDirectory'), '<code>false</code>', 'Mock: simulate HR / almajlis lookups.'],
 [S('InternalAuthClient:MockPersonasPath'), 'empty = built-in personas', 'Mock: your own personas JSON.'],
])}
<p class="muted">In Mock mode the OTP behaviour follows <code>Identity:Iauth:Otp</code>, so you can test each OTP mode locally.</p>

<h3 id="set-llm">AI / LLM (--ai)</h3>
{rows(['Setting', 'Default', 'Meaning'], [
 [S('Llm:Enabled'), '<code>true</code>', 'false: no model calls; the portal hides AI features.'],
 [S('Llm:Provider'), '<code>Local</code> (dev: <code>Fake</code>)', '<code>Fake</code> (no model, tests) · <code>Local</code> (Ollama, llama.cpp, LM Studio) · <code>Vllm</code> (GPU server). Fake is refused in production.'],
 [S('Llm:BaseUrl'), '<code>http://localhost:11434/v1</code>', 'OpenAI-compatible endpoint.'],
 [S('Llm:OnPremHosts'), '<code>[]</code>', 'Hosts besides localhost that may serve models (<code>.corp.internal</code> allows subdomains). Any other host stops the API at startup.'],
 [S('Llm:ApiKey') + ' / ' + S('LLM_API_KEY') + ' (env var)', '—', 'Only if the runtime needs a key; use the environment variable (name: <code>Llm:ApiKeyEnvironmentVariable</code>).'],
 [S('Llm:AttemptTimeoutSeconds'), '240', 'Per call attempt (CPU-only laptops may need ~900).'],
 [S('Llm:MaxRetries'), '2', 'Retries on transient errors.'],
 [S('Llm:QueueTimeoutSeconds'), '60', 'Maximum wait for a free slot in a profile before failing with <code>ai.unavailable</code>.'],
 [S('Llm:Profiles:&lt;profile&gt;:Model'), 'Default: <code>qwen3:8b</code>', 'Model name on the server. Code asks for a profile (<code>Default</code>, …), never a model.'],
 [S('Llm:Profiles:&lt;profile&gt;:Provider') + ' / ' + S('BaseUrl'), 'inherit', 'Per-profile override (e.g. a reasoning model on another server).'],
 [S('Llm:Profiles:&lt;profile&gt;:ContextWindowTokens'), '32768', 'Requests bigger than this fail with <code>ai.too_long</code>.'],
 [S('Llm:Profiles:&lt;profile&gt;:MaxConcurrency'), '2', 'Concurrent calls into that model (bulkhead).'],
 [S('Llm:Profiles:&lt;profile&gt;:DefaultMaxOutputTokens'), '2048', 'Answer length limit.'],
])}

<h3 id="set-portal">Portal (build-time)</h3>
{rows(['Setting', 'Default', 'Meaning'], [
 ['<code>src/environments/environment.ts</code> → <code>apiBase</code>', '<code>/api/v1</code>', 'API prefix (relative: served behind the same host, or proxied in dev).'],
 ['<code>environment.ts</code> → <code>productName</code>', '<code>&lt;Name&gt;</code>', 'Name in the sign-in page and top bar.'],
 ['<code>proxy.conf.json</code>', '<code>/api → http://localhost:5080</code>', 'Dev proxy for <code>npm start</code>.'],
 ['<code>public/i18n/en.json</code>, <code>ar.json</code>', '—', 'All UI texts and error-code messages.'],
 ['<code>core/theme/preset.ts</code>, <code>styles/_tokens.scss</code>', 'Aura, blue', 'Brand colours, fonts, radius.'],
 ['<code>core/navigation/workspaces.ts</code>', 'sample menu', 'Menu items with permission and module filters.'],
])}
<p>The portal learns at run time which features are on from <code>GET /api/v1/platform/features</code> (sign-in options, TOTP, AI, modules),
so switching a setting on the server is enough.</p>
''')

sec('how-to-set', 'How to set options', 'Configure', f'''
{rows(['Where', 'Use for', 'Example'], [
 ['<code>appsettings.json</code>', 'Defaults for every environment (committed, no secrets)', '<code>"Identity": { "Local": { "MinimumLength": 14 } }</code>'],
 ['<code>appsettings.Development.json</code>', 'Developer defaults (committed)', 'InMemory, Mock iauth, Fake LLM'],
 ['<code>appsettings.&lt;Environment&gt;.json</code>', 'Non-secret settings of Test/Staging/Production', '<code>Database:Provider</code>, <code>Cors:Origins</code>'],
 ['User secrets (developer machine)', 'Your local connection strings, Remote iauth, Local LLM', '<code>dotnet user-secrets set "Llm:Provider" "Local"</code>'],
 ['Environment variables', 'Servers, containers, CI; secrets from the vault', '<code>Identity__Tokens__SigningKey</code>, <code>ConnectionStrings__Default</code>, <code>IAUTH_CLIENT_SECRET</code>'],
 ['Command line', 'One-off runs', '<code>dotnet run --project src/Hosts/X.Api -- --Database:Provider=PostgreSql</code>'],
])}
<p>Later rows override earlier ones. Check what you set locally: <code>dotnet user-secrets list</code> (in the Api project folder).</p>
<h3>Common switches, ready to paste</h3>
{code("""
cd backend/src/Hosts/Saso.Inventory.Api

# turn TOTP off / require it for more roles
dotnet user-secrets set "Identity:Local:TwoFactor:Enabled" "false"
dotnet user-secrets set "Identity:Local:TwoFactor:RequireForRoles:0" "PlatformAdmin"
dotnet user-secrets set "Identity:Local:TwoFactor:RequireForRoles:1" "Auditor"

# iauth OTP always / never
dotnet user-secrets set "Identity:Iauth:Otp" "Required"
dotnet user-secrets set "Identity:Iauth:Otp" "Disabled"

# hide local accounts from the sign-in page / switch iauth off
dotnet user-secrets set "Identity:Local:ShowOnSignIn" "false"
dotnet user-secrets set "Identity:Iauth:Enabled" "false"

# iauth directory search and e-mail
dotnet user-secrets set "Identity:Iauth:Features:Directory" "true"
dotnet user-secrets set "Identity:Iauth:Features:Notifications" "true"

# module off
dotnet user-secrets set "Modules:sample:Enabled" "false"

# AI off / local model
dotnet user-secrets set "Llm:Enabled" "false"
dotnet user-secrets set "Llm:Provider" "Local"
""")}
<div class="callout warn">Production values (signing key, connection string, iauth secret) never go into a committed file. Use the vault or environment variables;
see <code>docs/SECURITY_CONSIDERATIONS.md</code> of the project.</div>
''')

# =========================================================== feature
sec('feature', 'Build a feature end to end', 'Develop', f'''
<p>Example: an <strong>Inventory</strong> module with <strong>assets</strong>. The same steps apply to any feature.</p>
<h3>1. Generate the module</h3>
{code("""
./tools/new-module.ps1 -Name Inventory              # -NoMigrations: skip creating migrations
""")}
<p>The script copies the Sample module to <code>src/Modules/Inventory</code> (module, Contracts, one migrations project per engine) and renames everything.
It adds the projects to the solution and the Api, registers <code>new InventoryModule()</code> and <code>Modules:inventory</code>, builds, and creates
the first migrations. The copy still contains the sample "service request" code; replace it in the next steps.</p>

<h3>2. Model the data</h3>
{code("""
// src/Modules/Inventory/Saso.Inventory.Modules.Inventory/InventoryDbContext.cs
public sealed class InventoryDbContext(DbContextOptions<InventoryDbContext> options) : DbContext(options)
{
    public const string Schema = "inventory";

    public DbSet<Asset> Assets => Set<Asset>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);
        modelBuilder.Entity<Asset>(e =>
        {
            e.ToTable("Assets");
            e.HasKey(x => x.Id);
            e.Property(x => x.Tag).HasMaxLength(32);
            e.HasIndex(x => x.Tag).IsUnique();
            e.Property(x => x.Name).HasMaxLength(200);
            e.Property(x => x.Location).HasMaxLength(100);
            e.Property(x => x.Value).HasPrecision(18, 2);
        });
    }
}

public sealed class Asset
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public string Tag { get; set; } = "";
    public string Name { get; set; } = "";
    public string? Location { get; set; }
    public decimal? Value { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}
""")}
<p>The model changed completely, so delete the generated <code>Migrations/*.cs</code> (keep <code>.editorconfig</code>) in each migrations project and recreate:</p>
{code("""
cd backend
dotnet ef migrations add InitialInventory --project src/Modules/Inventory/Saso.Inventory.Modules.Inventory.Migrations.SqlServer  --startup-project src/Modules/Inventory/Saso.Inventory.Modules.Inventory.Migrations.SqlServer
dotnet ef migrations add InitialInventory --project src/Modules/Inventory/Saso.Inventory.Modules.Inventory.Migrations.PostgreSql --startup-project src/Modules/Inventory/Saso.Inventory.Modules.Inventory.Migrations.PostgreSql
""")}
<p class="muted">After a migration has been applied anywhere, never delete it: add a new one (e.g. <code>AddAssetLocation</code>) for each engine.</p>

<h3>3. Endpoints (follow the API rules)</h3>
{code("""
// InventoryModule.cs
public static class InventoryPermissions
{
    public const string Read = "inventory.read";
    public const string Write = "inventory.write";
}

public sealed record AssetDto(Guid Id, string Tag, string Name, string? Location, decimal? Value, DateTimeOffset CreatedAt);
public sealed record AssetInput(string? Tag, string? Name, string? Location, decimal? Value);

public sealed class InventoryModule : IModule
{
    public string Name => "inventory";
    public IReadOnlyList<string> Permissions => [InventoryPermissions.Read, InventoryPermissions.Write];

    public void Register(IServiceCollection services, IConfiguration configuration, IHostEnvironment environment) =>
        services.AddModuleDbContext<InventoryDbContext>(configuration, Name, InventoryDbContext.Schema);

    public void MapEndpoints(IEndpointRouteBuilder api)
    {
        var assets = api.MapGroup("/inventory/assets").WithTags("inventory");   // plural noun, kebab-case

        // GET /api/v1/inventory/assets?search=&page=1&pageSize=20&sort=-createdAt -> { items, total, page, pageSize }
        assets.MapGet("/", async (string? search, [AsParameters] PageQuery page, InventoryDbContext db, CancellationToken ct) =>
        {
            var query = db.Assets.AsNoTracking();
            if (!string.IsNullOrWhiteSpace(search)) query = query.Where(a => a.Name.Contains(search) || a.Tag.Contains(search));
            var desc = page.Descending(fallback: true);
            IOrderedQueryable<Asset>? sorted = page.SortField("createdat") switch      // sort whitelist
            {
                "createdat" => query.SortBy(a => a.CreatedAt, desc),
                "tag" => query.SortBy(a => a.Tag, desc),
                "name" => query.SortBy(a => a.Name, desc),
                _ => null
            };
            if (sorted is null) return ApiProblem.Of("common.invalid_sort", StatusCodes.Status400BadRequest);
            return Results.Ok(await sorted.ThenBy(a => a.Id).ToPagedAsync(page, ToDto, ct));
        }).RequirePermission(InventoryPermissions.Read);

        // GET /api/v1/inventory/assets/{id} -> 200, or 404 inventory.asset_not_found
        assets.MapGet("/{id:guid}", async (Guid id, InventoryDbContext db, CancellationToken ct) =>
            await db.Assets.AsNoTracking().FirstOrDefaultAsync(a => a.Id == id, ct) is { } row
                ? Results.Ok(ToDto(row))
                : ApiProblem.NotFound("inventory.asset_not_found"))
            .RequirePermission(InventoryPermissions.Read);

        // POST /api/v1/inventory/assets -> 201 + Location, or 400 validation with field codes
        assets.MapPost("/", async (AssetInput input, InventoryDbContext db, ICurrentUser user, IAuditWriter audit, TimeProvider time, CancellationToken ct) =>
        {
            var errors = new Dictionary<string, string[]>();
            if (string.IsNullOrWhiteSpace(input.Tag)) errors["tag"] = ["validation.required"];
            if (string.IsNullOrWhiteSpace(input.Name)) errors["name"] = ["validation.required"];
            if (errors.Count > 0) return ApiProblem.Of("validation", StatusCodes.Status400BadRequest, errors: errors);

            var row = new Asset { Tag = input.Tag!.Trim(), Name = input.Name!.Trim(), Location = input.Location, Value = input.Value, CreatedAt = time.GetUtcNow() };
            db.Assets.Add(row);
            await db.SaveChangesAsync(ct);
            await audit.WriteAsync(new AuditEvent(user.UserName, AuditActorType.User, "inventory.asset_created", row.Tag, null), ct);
            return Results.Created($"{ApiVersions.Prefix(ApiVersions.Current)}/inventory/assets/{row.Id}", ToDto(row));
        }).RequirePermission(InventoryPermissions.Write);

        // PUT /{id} -> 200 and DELETE /{id} -> 204: same patterns as the Sample module.
    }

    private static AssetDto ToDto(Asset a) => new(a.Id, a.Tag, a.Name, a.Location, a.Value, a.CreatedAt);
}
""")}
<div class="callout bad"><strong>Every endpoint</strong>: versioned path, plural kebab-case nouns, a permission (these three are checked by the convention tests);
paged lists with a sort whitelist; 201 / 204 / 404 used correctly; problem codes; an audit entry for changes; DTOs, never EF entities, in responses.</div>
<p>Permissions reach roles automatically (<code>Member</code> gets every non-platform permission) unless <code>Identity:Roles</code> is configured.
Add new error codes to <code>docs/error-codes.md</code>.</p>

<h3>4. Tests</h3>
{code("""
// tests/Saso.Inventory.Api.Tests/InventoryTests.cs
public sealed class InventoryTests
{
    [Fact]
    public async Task Asset_is_validated_created_and_listed()
    {
        await using var factory = new ApiFactory();
        var client = factory.CreateClient();
        client.UseToken(await TestClient.SignInAsAdminAsync(client));

        var invalid = await client.PostJsonAsync("/api/v1/inventory/assets", new { tag = "" }, 400);
        Assert.NotNull(invalid["errors"]!["tag"]);

        await client.PostJsonAsync("/api/v1/inventory/assets", new { tag = "LT-001", name = "Laptop" }, 201);
        var page = await client.GetJsonAsync("/api/v1/inventory/assets?sort=tag");
        Assert.Equal(1, page["total"]!.GetValue<int>());
    }
}
""")}

<h3>5. Portal: API service and page</h3>
{code("""
// frontend/portal/src/app/features/inventory/inventory.api.ts
import { Injectable, inject } from '@angular/core';
import { Api } from '../../core/api/api';
import { PageQuery, PagedResult } from '../../core/api/models';

export interface Asset { id: string; tag: string; name: string; location?: string | null; value?: number | null; createdAt: string; }
export interface AssetInput { tag: string; name: string; location?: string | null; value?: number | null; }

@Injectable({ providedIn: 'root' })
export class InventoryApi {
  private readonly api = inject(Api);
  list = (query: PageQuery & { search?: string }) => this.api.get<PagedResult<Asset>>('/inventory/assets', { ...query });
  get = (id: string) => this.api.get<Asset>(`/inventory/assets/${id}`);
  create = (input: AssetInput) => this.api.post<Asset>('/inventory/assets', input);
}
""")}
{code("""
// frontend/portal/src/app/features/inventory/assets.page.ts  (for search, actions and dialogs copy features/sample/requests.page.ts)
import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { TranslatePipe } from '@ngx-translate/core';
import { TableLazyLoadEvent, TableModule } from 'primeng/table';
import { toPageQuery } from '../../core/api/models';
import { Asset, InventoryApi } from './inventory.api';

@Component({
  selector: 'app-assets',
  imports: [TranslatePipe, TableModule],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="page-header"><div><h1>{{ 'inventory.title' | translate }}</h1></div></div>
    <div class="app-card">
      <p-table [value]="rows()" [lazy]="true" (onLazyLoad)="load($event)" [totalRecords]="total()" [loading]="loading()"
               [paginator]="true" [rows]="10" sortField="createdAt" [sortOrder]="-1">
        <ng-template #header>
          <tr>
            <th pSortableColumn="tag">{{ 'inventory.tag' | translate }} <p-sortIcon field="tag" /></th>
            <th pSortableColumn="name">{{ 'inventory.name' | translate }} <p-sortIcon field="name" /></th>
            <th>{{ 'inventory.location' | translate }}</th>
          </tr>
        </ng-template>
        <ng-template #body let-a>
          <tr><td>{{ a.tag }}</td><td>{{ a.name }}</td><td>{{ a.location ?? '—' }}</td></tr>
        </ng-template>
      </p-table>
    </div>
  `
})
export class AssetsPage {
  private readonly api = inject(InventoryApi);
  protected readonly rows = signal<Asset[]>([]);
  protected readonly total = signal(0);
  protected readonly loading = signal(false);

  protected async load(event: TableLazyLoadEvent): Promise<void> {
    this.loading.set(true);
    try {
      const page = await this.api.list(toPageQuery(event));
      this.rows.set(page.items);
      this.total.set(page.total);
    } finally {
      this.loading.set(false);
    }
  }
}
""")}

<h3>6. Route, menu and translations</h3>
{code("""
// app.routes.ts – inside the shell's children
{
  path: 'assets',
  canActivate: [permissionGuard('inventory.read')],
  loadComponent: () => import('./features/inventory/assets.page').then(m => m.AssetsPage)
},

// core/navigation/workspaces.ts – in a section's items
{ labelKey: 'nav.assets', icon: 'pi pi-box', route: '/assets', permission: 'inventory.read', module: 'inventory' },
""")}
{code("""
// public/i18n/en.json                       // public/i18n/ar.json
"nav": { …, "assets": "Assets" },            "nav": { …, "assets": "الأصول" },
"inventory": {                               "inventory": {
  "title": "Assets",                           "title": "الأصول",
  "tag": "Asset tag",                          "tag": "رقم الأصل",
  "name": "Name",                              "name": "الاسم",
  "location": "Location",                      "location": "الموقع",
  "asset_not_found": "Asset not found."        "asset_not_found": "الأصل غير موجود."
}                                            }
""")}

<h3>7. Verify and document</h3>
{code("""
cd backend;          dotnet test Saso.Inventory.slnx
cd frontend/portal;  npx ng build; npm test
""")}
<ul class="must">
<li>Check the page in Arabic and English, light and dark, and in a narrow window.</li>
<li>Sign in as <code>dev.user</code> (Member) and as a user without the permission: menu and API behave correctly.</li>
<li>Update <code>docs/error-codes.md</code>; add a guide in <code>docs/guides</code>; write an ADR if you decided something.</li>
</ul>
''')

# =========================================================== services
sec('services', 'Real database, LLM and iauth', 'Develop', f'''
<p>Switch one service at a time, with user secrets of the Api project.</p>
{code("""
cd backend/src/Hosts/Saso.Inventory.Api

# SQL Server in Docker
docker compose -f ../../../../deploy/docker-compose.yml up -d sqlserver
dotnet user-secrets set "Database:Provider" "SqlServer"
dotnet user-secrets set "ConnectionStrings:Default" "Server=localhost,1433;Database=inventory;User Id=sa;Password=Dev-Only-Passw0rd!;TrustServerCertificate=True"

# PostgreSQL in Docker
docker compose -f ../../../../deploy/docker-compose.yml up -d postgres
dotnet user-secrets set "Database:Provider" "PostgreSql"
dotnet user-secrets set "ConnectionStrings:Default" "Host=localhost;Port=5432;Database=inventory;Username=app;Password=Dev-Only-Passw0rd!"

# Local LLM
ollama pull qwen3:8b
dotnet user-secrets set "Llm:Provider" "Local"

# iauth Remote (client registered by the iauth team)
dotnet user-secrets set "InternalAuthClient:Mode" "Remote"
$env:IAUTH_CLIENT_SECRET = "<secret from the iauth team>"   # current terminal only

# migrations and break-glass admin
cd ../../..
dotnet run --project src/Hosts/Saso.Inventory.Api -- migrate
dotnet run --project src/Hosts/Saso.Inventory.Api -- create-admin --user ops.admin
""")}
''')

# =========================================================== daily
sec('daily', 'Daily workflow', 'Develop', f'''
<ol class="steps">
<li><strong>Start</strong>: <code>git pull --rebase</code>; read <code>docs/session-context/TEAM_SYNC.md</code>; claim your task.</li>
<li><strong>Branch</strong>: <code>git switch -c feature/inventory-assets</code></li>
<li><strong>Run</strong>: <code>dotnet watch --project src/Hosts/Saso.Inventory.Api</code> and <code>npm start</code>.</li>
<li><strong>Commit small</strong>, keep 0 warnings.</li>
<li><strong>Before the pull request</strong>:
{code("""
cd backend;          dotnet build Saso.Inventory.slnx; dotnet test Saso.Inventory.slnx
cd frontend/portal;  npx ng build; npm test
""")}
and the review checklist at the end of <code>docs/architecture/index.html</code>.</li>
<li><strong>End of session</strong>: update <code>RESUME_HERE.md</code> and <code>SESSION_HANDOFF.md</code>, release the claim, push.</li>
</ol>
<h3>Packages</h3>
<ul>
<li>NuGet: change versions only in <code>backend/Directory.Packages.props</code>; check the licence first (ADR 0007).</li>
<li>npm: <code>npm install &lt;pkg&gt;@&lt;version&gt;</code> in <code>frontend/portal</code>, commit <code>package-lock.json</code>; Angular upgrades with <code>npx ng update</code>.</li>
</ul>
''')

# =========================================================== join
sec('join', 'Join an existing project', 'Develop', f'''
<p>Someone else created the project. You need the machine set up (<a href="#machine">section 2</a>), not the template.</p>
{code("""
git clone <project-repository-url> inventory
cd inventory/backend
dotnet tool restore
dotnet build *.slnx
dotnet test *.slnx
dotnet run --project src/Hosts/<Name>.Api

cd ../frontend/portal
npm ci
npm start
""")}
<ul>
<li>Ask which user secrets the team uses (shared dev database, iauth Remote); never commit them.</li>
<li>Read <code>docs/session-context/README.md</code> and <code>AGENTS.md</code> before the first change.</li>
<li>The project's own <code>docs/SETUP_GUIDE.html</code> is the reference for running it.</li>
</ul>
''')

# =========================================================== updates
sec('updates', 'When the template improves', 'Template', f'''
<p>A project does not follow the template automatically; it is your code from the first commit. To bring an improvement over:</p>
<ol class="steps">
<li>Update the template: <code>dotnet new update</code>.</li>
<li>Generate a throw-away project with the <strong>same name and options</strong>:
{code("""
dotnet new platform-starter -n Saso.Inventory -o $env:TEMP\\inventory-new -db Both
""")}</li>
<li>Compare (<code>git diff --no-index</code>, WinMerge) the parts you care about, copy the changes, run the tests.</li>
<li>Note it in <code>docs/session-context/RESUME_HERE.md</code>.</li>
</ol>
''')

# =========================================================== maintain
sec('maintain', 'Maintain the template', 'Template', f'''
<p>The template folder is a buildable solution named <code>Skeleton</code>. Change it like any project, then check the variants.</p>
{rows(['Mechanism', 'How it works'], [
 ['Renaming', '<code>sourceName: Skeleton</code>: <code>Skeleton</code> and <code>skeleton</code> are replaced everywhere. Avoid third-party identifiers containing the word (e.g. PrimeNG <code>SkeletonModule</code>).'],
 ['Options', '<code>.template.config/template.json</code> (symbols) and <code>dotnetcli.host.json</code> (CLI names such as <code>--iauth-otp</code>).'],
 ['Conditional code', 'C# / JSON: <code>//#if (UseIauth)</code> … <code>//#endif</code>; XML (csproj, slnx, nuget.config): <code>&lt;!--#if (UseAi) --&gt;</code>; YAML: <code>#if (UseSqlServer)</code>. Symbols: <code>UseSqlServer</code>, <code>UsePostgreSql</code>, <code>UseIauth</code>, <code>UseAi</code>, <code>frontend</code>.'],
 ['Values in JSON', 'Markers keep the template JSON valid: <code>"SqlServer" /*db-provider*/</code>, <code>"iauth" /*default-provider*/</code>, <code>"Server" /*iauth-otp*/</code>, <code>true /*local-accounts*/</code>, <code>true /*totp*/</code>.'],
 ['Removing files', '<code>sources[0].modifiers</code>: exclude folders per option; <code>exclude</code>: build output, <code>node_modules</code>, <code>TEMPLATE.md</code>, this guide, <code>pack/</code>, the publish workflow.'],
])}
<h3>Release</h3>
<p>The source is <a href="https://github.com/syyok-mohammad/platform-template">github.com/syyok-mohammad/platform-template</a>; change it through pull requests
(CI builds and tests the template solution). A version tag publishes it:</p>
{code("""
git switch main; git pull
git tag v1.2.0
git push origin v1.2.0
""")}
<p><code>.github/workflows/publish-template.yml</code> then tests the solution, packs <code>Platform.Starter.Templates 1.2.0</code>
(<code>pack/Platform.Starter.Templates.csproj</code>), installs it in an isolated hive, generates and tests a full and a minimal project,
and pushes it to GitHub Packages. Use semantic versions; a change that breaks generated projects is a major version.</p>
<h3>Check locally before tagging</h3>
{code("""
cd backend;          dotnet test Skeleton.slnx
cd frontend/portal;  npx ng build; npm test
cd ../..
dotnet pack pack/Platform.Starter.Templates.csproj -c Release -p:Version=0.0.0-local -o artifacts
dotnet new install artifacts/Platform.Starter.Templates.0.0.0-local.nupkg --debug:custom-hive $env:TEMP\\hive
dotnet new platform-starter -n Try.Full -o $env:TEMP\\try-full --debug:custom-hive $env:TEMP\\hive
dotnet new platform-starter -n Try.Min -o $env:TEMP\\try-min -db PostgreSql --iauth false --ai false --totp false --frontend false --debug:custom-hive $env:TEMP\\hive
cd $env:TEMP\\try-full\\backend; dotnet test Try.Full.slnx
cd $env:TEMP\\try-full;          ./tools/new-module.ps1 -Name Demo; cd frontend/portal; npm ci; npx ng build
""")}

''')

# =========================================================== trouble
sec('trouble', 'Troubleshooting', 'Help', rows(['Symptom', 'Fix'], [
 ["<code>No templates or subcommands found matching: 'platform-starter'</code>", 'Install it: <code>dotnet new install Platform.Starter.Templates</code> (feed added? see <a href="#install">Install</a>); check <code>dotnet new list platform-starter</code>.'],
 ['<code>dotnet</code> / <code>node</code> not recognized', 'Reopen the terminal; check <code>where.exe dotnet</code>; reinstall.'],
 ['Wrong .NET SDK version used', '<code>dotnet --list-sdks</code>; remove a <code>global.json</code> pinning an older SDK in a parent folder.'],
 ['<code>npm.ps1 cannot be loaded</code>', '<code>Set-ExecutionPolicy -Scope CurrentUser RemoteSigned</code>'],
 ['Install says <em>not found</em> / 404, or <code>git clone</code> says <em>Repository not found</em>', 'The repository is private: you are not a collaborator yet, or the invitation is not accepted, or you are signed in with another GitHub account (Windows: <em>Credential Manager → Windows Credentials → git:https://github.com</em> → remove, then clone again).'],
 ['<code>setup-windows.ps1 cannot be loaded</code> / <em>not digitally signed</em>', 'Run it with <code>powershell -NoProfile -ExecutionPolicy Bypass -File .\\setup-windows.ps1</code>, or <code>Unblock-File .\\setup-windows.ps1</code> after downloading.'],
 ['<code>winget</code> is not recognized', 'Install <em>App Installer</em> from the Microsoft Store (or ask IT), or install the tools by hand (<a href="#machine">machine setup</a>).'],
 ['<code>401 Unauthorized</code> / package not found on install', 'Token missing, expired, without <code>read:packages</code>, or not SSO-authorized: <code>dotnet nuget update source platform-template --password &lt;new token&gt;</code>.'],
 ['Restore fails for <code>SASO.InternalAuth.*</code>', 'Restore from <code>backend/</code> so its <code>nuget.config</code> is used.'],
 ['NuGet / npm time out', 'Proxy or mirror settings (<a href="#machine">machine setup</a>).'],
 ['Filename too long', 'Long paths in Git and Windows; keep repos in a short path such as <code>C:\\src</code>.'],
 ['Build fails on a warning', 'By design: fix it, do not suppress it.'],
 ['API stops: <code>Unsafe configuration: …</code>', 'Dev settings outside Development: set <code>ASPNETCORE_ENVIRONMENT=Development</code> locally, or fix the listed setting.'],
 ['Port 5080 / 4200 in use', '<code>Get-NetTCPConnection -LocalPort 5080</code>; or change <code>launchSettings.json</code>, <code>ng serve --port</code> and <code>proxy.conf.json</code>.'],
 ['Portal: "The server cannot be reached"', 'Backend not running on 5080.'],
 ['CORS error in the browser', 'Add your portal origin to <code>Cors:Origins</code>.'],
 ['<code>admin</code> cannot sign in', 'Seeded only in Development with local accounts on and no local account yet; otherwise <code>-- create-admin --user admin2</code>.'],
 ['TOTP codes rejected', 'Sync PC and phone clocks; use a recovery code.'],
 ['TOTP lost after moving the project', 'Keep the Data Protection keys (<code>data/keys</code> or <code>DataProtection:KeysPath</code>).'],
 ['SQL Server container exits', 'Give Docker ≥ 2 GB RAM; strong <code>MSSQL_SA_PASSWORD</code>; <code>docker compose logs sqlserver</code>.'],
 ['"The AI model is not available"', '<code>ollama list</code> shows the model? <code>Llm:Provider=Local</code>? Ollama on 11434? Slow CPU: raise <code>Llm:AttemptTimeoutSeconds</code>.'],
 ['API refuses to start: LLM host not on-prem', 'Add the host to <code>Llm:OnPremHosts</code> (cloud hosts are never allowed).'],
 ['<code>new-module.ps1</code>: already exists', 'Choose another name, or delete the half-created folder and its solution entries.'],
 ['<code>dotnet ef</code> not found', '<code>dotnet tool restore</code> in <code>backend/</code>.'],
 ['400 <code>common.invalid_sort</code>', 'The sort field is not in the endpoint\'s whitelist.'],
]))

# =========================================================== cheat
sec('cheat', 'Cheat sheet', 'Help', code("""
# template
dotnet new install Platform.Starter.Templates     dotnet new update     dotnet new platform-starter --help
dotnet new platform-starter -n Co.Product -o folder
   [-db Both|SqlServer|PostgreSql] [--iauth true|false] [--iauth-otp Server|Required|Disabled]
   [--local-accounts true|false] [--totp true|false] [--ai true|false] [--frontend true|false] [--dry-run]

# backend (in backend/)
dotnet tool restore        dotnet build *.slnx        dotnet test *.slnx
dotnet run   --project src/Hosts/<Name>.Api        dotnet watch --project src/Hosts/<Name>.Api
dotnet run   --project src/Hosts/<Name>.Api -- migrate
dotnet run   --project src/Hosts/<Name>.Api -- create-admin --user ops.admin
dotnet ef migrations add <Name> --project <migrations project> --startup-project <same>

# portal (in frontend/portal/)
npm ci        npm start        npx ng build        npm test

# modules, services, settings
./tools/new-module.ps1 -Name Inventory [-NoMigrations]
docker compose -f deploy/docker-compose.yml up -d sqlserver|postgres|ollama
dotnet user-secrets set "<Section:Key>" "<value>"   |  list  |  clear      (in the Api folder)

# dev sign-in
admin / Change-Me-Dev-2026!  (local + TOTP)        dev.gm | dev.manager | dev.user, any password, OTP 123456 (iauth mock)

# URLs
portal http://localhost:4200   api http://localhost:5080/api/v1   health /health/live, /health/ready   openapi /openapi/v1.json
""") + '<p>Project docs: <code>docs/SETUP_GUIDE.html</code> (run) · <code>docs/architecture/index.html</code> (rules) · <code>docs/decisions/</code> · <code>AGENTS.md</code></p>')

# =========================================================== assemble
groups = []
nav = ''
for id_, label, group, _ in P:
    if group not in groups:
        groups.append(group)
        nav += f'<div class="group">{group}</div>'
    nav += f'<a href="#{id_}">{label}</a>'
body = ''.join(f'<h2 id="{i}">{n + 1}. {l}</h2>{b}' for n, (i, l, g, b) in enumerate(P))
doc = f'''<!doctype html>
<html lang="en">
<head>
<meta charset="utf-8">
<meta name="viewport" content="width=device-width, initial-scale=1">
<title>platform-starter – Developer guide</title>
<style>
{css}
h2, h3 {{ scroll-margin-top: 1rem; }}
a.card {{ color: inherit; text-decoration: none; }}
details.listing {{ background: var(--surface); border: 1px solid var(--border); border-radius: 10px; padding: .6rem 1rem; position: relative; }}
details.listing summary {{ cursor: pointer; font-weight: 600; }}
.copybtn {{ position: absolute; top: .5rem; inset-inline-end: .75rem; border: 1px solid var(--border); background: var(--primary); color: #fff;
  border-radius: 6px; padding: .25rem .8rem; cursor: pointer; font: inherit; font-size: .85rem; }}
@media print {{ nav.toc {{ display: none; }} .layout {{ display: block; }} pre {{ white-space: pre-wrap; }} }}
</style>
</head>
<body>
<div class="layout">
<nav class="toc"><a class="title" href="#top">Developer guide</a>{nav}</nav>
<main id="top">
<header class="hero">
<h1>platform-starter – developer guide</h1>
<p>New machine → template → running project → first feature, with every template option and run-time setting.
.NET 10 · Angular 21 · PrimeNG 21 · SQL Server / PostgreSQL · iauth · local LLM.</p>
</header>
{body}
</main>
</div>
<script>
document.querySelectorAll('.copybtn').forEach(function (button) {{
  button.addEventListener('click', function () {{
    var text = document.getElementById(button.dataset.target).innerText;
    var done = function () {{ button.textContent = 'Copied'; setTimeout(function () {{ button.textContent = 'Copy'; }}, 2000); }};
    if (navigator.clipboard) {{ navigator.clipboard.writeText(text).then(done, function () {{ fallback(text); done(); }}); }} else {{ fallback(text); done(); }}
  }});
}});
function fallback(text) {{
  var area = document.createElement('textarea'); area.value = text; document.body.appendChild(area); area.select();
  document.execCommand('copy'); document.body.removeChild(area);
}}
</script>
</body>
</html>
'''
(root / 'TEMPLATE_GUIDE.html').write_text(doc, encoding='utf-8')
print('written', len(doc), 'chars,', len(P), 'sections')
