<#
.SYNOPSIS
  Prepares a Windows 10/11 machine for the platform-starter template: tools, settings, GitHub Packages feed, template.

.DESCRIPTION
  Safe to run more than once: anything already installed or configured is skipped.
    1. Installs with winget (if missing): .NET 10 SDK, Node.js LTS, Git, VS Code; optional Docker Desktop, Ollama, PowerShell 7.
    2. Refreshes PATH in this session, checks versions.
    3. Execution policy (CurrentUser = RemoteSigned), Git identity and long paths, Windows long paths (asks for elevation once),
       ASP.NET Core development certificate, VS Code extensions.
    4. Adds the GitHub Packages feed "platform-template" with your GitHub user and a classic token (read:packages), or updates it.
    5. Installs or updates the template Platform.Starter.Templates and lists it.

  Run from a normal (not administrator) PowerShell window:
    powershell -NoProfile -ExecutionPolicy Bypass -File .\setup-windows.ps1
  Options:
    -WithDocker -WithOllama -WithPwsh   also install Docker Desktop / Ollama / PowerShell 7
    -SkipTools                          only settings, feed and template
    -SkipTemplate                       only tools and settings (no GitHub token needed)
    -GitHubUser <name>                  skip the user-name prompt
    -DryRun                             show what would be done, change nothing

.LINK
  https://github.com/syyok-mohammad/platform-template (TEMPLATE_GUIDE.html, section "Windows setup with PowerShell")
#>
[CmdletBinding()]
param(
    [switch]$WithDocker,
    [switch]$WithOllama,
    [switch]$WithPwsh,
    [switch]$SkipTools,
    [switch]$SkipTemplate,
    [string]$GitHubUser,
    [switch]$DryRun
)

$ErrorActionPreference = 'Stop'
$FeedName = 'platform-template'
$FeedUrl = 'https://nuget.pkg.github.com/syyok-mohammad/index.json'
$TemplatePackage = 'Platform.Starter.Templates'
$Results = New-Object System.Collections.Generic.List[object]

function Write-Step([string]$Text) { Write-Host ''; Write-Host "== $Text" -ForegroundColor Cyan }
function Write-Ok([string]$Text) { Write-Host "   OK   $Text" -ForegroundColor Green }
function Write-Skip([string]$Text) { Write-Host "   --   $Text" -ForegroundColor DarkGray }
function Write-Done([string]$Text) { if (-not $DryRun) { Write-Ok $Text } }
function Write-Warn2([string]$Text) { Write-Host "   !!   $Text" -ForegroundColor Yellow }
function Add-Result([string]$Item, [string]$State) { $Results.Add([pscustomobject]@{ Item = $Item; State = $State }) }

function Invoke-Action([string]$Description, [scriptblock]$Action) {
    if ($DryRun) { Write-Host "   DRY  $Description" -ForegroundColor Magenta; return }
    & $Action
}

function Update-SessionPath {
    $machine = [Environment]::GetEnvironmentVariable('Path', 'Machine')
    $user = [Environment]::GetEnvironmentVariable('Path', 'User')
    $env:Path = "$machine;$user"
}

function Test-Command([string]$Name) { [bool](Get-Command $Name -ErrorAction SilentlyContinue) }

function Install-WingetPackage([string]$Id, [string]$Label, [string]$Command) {
    if ($Command -and (Test-Command $Command)) { Write-Skip "$Label already installed"; Add-Result $Label 'present'; return }
    & winget list --id $Id -e --accept-source-agreements *> $null
    if ($LASTEXITCODE -eq 0) { Write-Skip "$Label already installed"; Add-Result $Label 'present'; return }
    Invoke-Action "winget install $Id" {
        & winget install --id $Id -e --silent --accept-source-agreements --accept-package-agreements
        if ($LASTEXITCODE -ne 0) { throw "winget could not install $Id (exit $LASTEXITCODE)." }
    }
    Write-Done "$Label installed"
    Add-Result $Label $(if ($DryRun) { 'would install' } else { 'installed' })
}

function Test-DotnetSdk10OrLater {
    if (-not (Test-Command 'dotnet')) { return $false }
    [bool](& dotnet --list-sdks | Where-Object { $_ -match '^(\d+)\.' -and [int]$Matches[1] -ge 10 })
}

function ConvertTo-PlainText([Security.SecureString]$Secure) {
    $ptr = [Runtime.InteropServices.Marshal]::SecureStringToBSTR($Secure)
    try { [Runtime.InteropServices.Marshal]::PtrToStringBSTR($ptr) } finally { [Runtime.InteropServices.Marshal]::ZeroFreeBSTR($ptr) }
}

# ---------------------------------------------------------------------------------------------- checks
Write-Step 'Checks'
if ($DryRun) { Write-Warn2 'Dry run: nothing will be changed.' }
if ([Environment]::OSVersion.Platform -ne 'Win32NT') { throw 'This script is for Windows. On macOS/Linux follow the guide.' }
$isAdmin = ([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
if ($isAdmin) { Write-Warn2 'Running as administrator: tools and settings would be set for the admin account. Prefer a normal window.' }
Write-Ok "PowerShell $($PSVersionTable.PSVersion) on Windows $([Environment]::OSVersion.Version)"

# ---------------------------------------------------------------------------------------------- tools
if (-not $SkipTools) {
    Write-Step 'Tools (winget)'
    if (-not (Test-Command 'winget')) {
        throw 'winget is missing. Install "App Installer" from the Microsoft Store (or ask IT), then run this script again.'
    }
    if (Test-DotnetSdk10OrLater) { Write-Skip '.NET SDK 10 or later already installed'; Add-Result '.NET SDK' 'present' }
    else { Install-WingetPackage 'Microsoft.DotNet.SDK.10' '.NET 10 SDK' $null }
    Install-WingetPackage 'OpenJS.NodeJS.LTS' 'Node.js LTS' 'node'
    Install-WingetPackage 'Git.Git' 'Git' 'git'
    Install-WingetPackage 'Microsoft.VisualStudioCode' 'VS Code' 'code'
    if ($WithPwsh) { Install-WingetPackage 'Microsoft.PowerShell' 'PowerShell 7' 'pwsh' }
    if ($WithDocker) { Install-WingetPackage 'Docker.DockerDesktop' 'Docker Desktop' 'docker' }
    if ($WithOllama) { Install-WingetPackage 'Ollama.Ollama' 'Ollama' 'ollama' }
    Update-SessionPath
}

Write-Step 'Versions'
$dotnetOk = $false
if (Test-Command 'dotnet') {
    $sdks = & dotnet --list-sdks
    $dotnetOk = Test-DotnetSdk10OrLater
    if ($dotnetOk) { Write-Ok ".NET SDK $((& dotnet --version))" } else { Write-Warn2 ".NET SDK 10 or later not found (installed: $($sdks -join ', '))" }
} else { Write-Warn2 'dotnet not found (open a new PowerShell window after installing, then run again)' }
Add-Result '.NET SDK 10+ on PATH' ($(if ($dotnetOk) { 'ok' } else { 'MISSING' }))
foreach ($tool in @(@{ Name = 'node'; Arg = '--version'; Label = 'Node.js' }, @{ Name = 'npm'; Arg = '--version'; Label = 'npm' }, @{ Name = 'git'; Arg = '--version'; Label = 'Git' })) {
    if (Test-Command $tool.Name) { Write-Ok "$($tool.Label) $((& $tool.Name $tool.Arg) -join ' ')"; Add-Result "$($tool.Label) on PATH" 'ok' }
    else { Write-Warn2 "$($tool.Label) not found"; Add-Result "$($tool.Label) on PATH" 'MISSING' }
}
if (Test-Command 'node') {
    $major = [int]((& node --version).TrimStart('v').Split('.')[0])
    if ($major -lt 22) { Write-Warn2 "Node.js $major is older than 22: install the LTS (winget upgrade OpenJS.NodeJS.LTS)" }
    elseif ($major % 2 -eq 1) { Write-Warn2 "Node.js $major is not an LTS release; LTS (22, 24, ...) is recommended" }
}

# ---------------------------------------------------------------------------------------------- settings
Write-Step 'Settings'
$policy = Get-ExecutionPolicy -Scope CurrentUser
if ($policy -in @('RemoteSigned', 'Unrestricted', 'Bypass')) { Write-Skip "Execution policy (CurrentUser) is $policy" }
else {
    Invoke-Action 'Set-ExecutionPolicy -Scope CurrentUser RemoteSigned' { Set-ExecutionPolicy -Scope CurrentUser RemoteSigned -Force }
    Write-Done 'Execution policy (CurrentUser) = RemoteSigned'
}

if (Test-Command 'git') {
    foreach ($key in @('user.name', 'user.email')) {
        $current = & git config --global $key
        if ($current) { Write-Skip "git $key = $current" }
        else {
            $value = Read-Host "Git $key (used in your commits)"
            if ($value) { Invoke-Action "git config --global $key" { & git config --global $key $value }; Write-Done "git $key set" }
        }
    }
    Invoke-Action 'git config --global core.longpaths true' { & git config --global core.longpaths true }
    Write-Done 'git core.longpaths = true'
}

$longPaths = (Get-ItemProperty -Path 'HKLM:\SYSTEM\CurrentControlSet\Control\FileSystem' -Name LongPathsEnabled -ErrorAction SilentlyContinue).LongPathsEnabled
if ($longPaths -eq 1) { Write-Skip 'Windows long paths already enabled'; Add-Result 'Windows long paths' 'ok' }
else {
    Write-Host '   Windows long paths need administrator rights once; accept the UAC prompt (or press Cancel to skip).'
    try {
        Invoke-Action 'enable LongPathsEnabled (elevated)' {
            Start-Process powershell -Verb RunAs -Wait -ArgumentList '-NoProfile', '-Command',
                "New-ItemProperty -Path 'HKLM:\SYSTEM\CurrentControlSet\Control\FileSystem' -Name LongPathsEnabled -Value 1 -PropertyType DWORD -Force"
        }
        Write-Done 'Windows long paths enabled'; Add-Result 'Windows long paths' $(if ($DryRun) { 'would enable' } else { 'enabled' })
    } catch { Write-Warn2 'Skipped (no elevation). npm or git may fail on very long paths; keep projects in a short folder like C:\src.'; Add-Result 'Windows long paths' 'skipped' }
}

if ($dotnetOk) {
    Invoke-Action 'dotnet dev-certs https --trust' { & dotnet dev-certs https --trust *> $null }
    Write-Done 'ASP.NET Core development certificate trusted'
}

if (Test-Command 'code') {
    $installed = & code --list-extensions
    foreach ($ext in @('ms-dotnettools.csdevkit', 'angular.ng-template', 'editorconfig.editorconfig')) {
        if ($installed -contains $ext) { Write-Skip "VS Code extension $ext" }
        else { Invoke-Action "code --install-extension $ext" { & code --install-extension $ext *> $null }; Write-Done "VS Code extension $ext" }
    }
}

# ---------------------------------------------------------------------------------------------- feed + template
if (-not $SkipTemplate) {
    if (-not $dotnetOk) { throw '.NET SDK 10 or later is required for the template. Open a new PowerShell window and run this script again.' }

    Write-Step "GitHub Packages feed '$FeedName'"
    Write-Host '   You need: access to github.com/syyok-mohammad/platform-template (ask the owner to add you as a collaborator)'
    Write-Host '   and a classic token with read:packages: GitHub > Settings > Developer settings > Personal access tokens > Tokens (classic).'
    $sources = (& dotnet nuget list source) -join "`n"
    $feedExists = $sources -match [regex]::Escape($FeedUrl)
    if (-not $GitHubUser) { $GitHubUser = Read-Host 'GitHub user name' }
    $secure = Read-Host 'GitHub token (classic, read:packages) - input hidden' -AsSecureString
    $token = ConvertTo-PlainText $secure
    if (-not $GitHubUser -or -not $token) { throw 'GitHub user and token are required for the feed (or run with -SkipTemplate).' }
    if ($feedExists) {
        Invoke-Action "dotnet nuget update source $FeedName" {
            & dotnet nuget update source $FeedName --source $FeedUrl --username $GitHubUser --password $token | Out-Null
            if ($LASTEXITCODE -ne 0) { throw 'Could not update the feed.' }
        }
        Write-Done "Feed $FeedName updated (new credentials)"
    } else {
        Invoke-Action "dotnet nuget add source $FeedUrl --name $FeedName" {
            & dotnet nuget add source $FeedUrl --name $FeedName --username $GitHubUser --password $token | Out-Null
            if ($LASTEXITCODE -ne 0) { throw 'Could not add the feed.' }
        }
        Write-Done "Feed $FeedName added (token stored encrypted for your Windows user)"
    }
    $token = $null
    Add-Result 'GitHub Packages feed' 'configured'

    Write-Step "Template $TemplatePackage"
    Invoke-Action "dotnet new install $TemplatePackage --force" {
        & dotnet new install $TemplatePackage --force
        if ($LASTEXITCODE -ne 0) {
            throw "Install failed. 401/403: token wrong, expired, missing read:packages or not SSO-authorized. 404/not found: you have no access to the repository yet."
        }
    }
    if (-not $DryRun) { & dotnet new list platform-starter }
    Write-Done 'Template installed: dotnet new platform-starter --help'
    Add-Result 'Template platform-starter' 'installed'
}

# ---------------------------------------------------------------------------------------------- summary
Write-Step 'Summary'
$Results | Format-Table -AutoSize | Out-String | Write-Host
Write-Host 'Next:' -ForegroundColor Cyan
Write-Host '  mkdir C:\src; cd C:\src'
Write-Host '  dotnet new platform-starter -n Acme.Demo -o demo'
Write-Host '  cd demo\backend;          dotnet tool restore; dotnet run --project src/Hosts/Acme.Demo.Api'
Write-Host '  cd demo\frontend\portal;  npm ci; npm start          (second window)  ->  http://localhost:4200'
if ($WithDocker) { Write-Warn2 'Docker Desktop: restart Windows, start Docker Desktop once and accept its terms.' }
