<#
.SYNOPSIS
  Owner only: makes the repository pull-only for collaborators (personal account, private repository).

.DESCRIPTION
  On a personal-account repository every collaborator has write access. This script creates (or updates) two rulesets
  so that nobody but the repository admin (the owner) can push:
    read-only-branches  all branches: restrict creations, updates, deletions; block force pushes
    read-only-tags      all tags:     restrict creations, updates, deletions (a v* tag publishes the template)
  The owner is on the bypass list ("Repository admin", always). Collaborators keep read access: clone, pull, install the package.

  Rulesets on a PRIVATE personal repository need GitHub Pro; without it the API answers 403 or 404 ("Upgrade to GitHub Pro").

  Needs the GitHub CLI, signed in as the owner:
    winget install --id GitHub.cli -e
    gh auth login            (GitHub.com, HTTPS, login with a web browser)

  Usage (from any folder):
    powershell -NoProfile -ExecutionPolicy Bypass -File .\pack\set-repo-rules.ps1 -Check   # show rulesets and collaborators, change nothing
    powershell -NoProfile -ExecutionPolicy Bypass -File .\pack\set-repo-rules.ps1          # create or update the rulesets
    powershell -NoProfile -ExecutionPolicy Bypass -File .\pack\set-repo-rules.ps1 -Remove  # delete both rulesets again
#>
[CmdletBinding()]
param(
    [string]$Repo = 'syyok-mohammad/platform-template',
    [switch]$Check,
    [switch]$Remove
)

$ErrorActionPreference = 'Stop'
$AdminRoleId = 5   # built-in repository role "admin" (bypass actor)

function Invoke-Gh {
    param([string[]]$Arguments, [string]$Body)
    if ($Body) { $out = $Body | & gh @Arguments --input - 2>&1 } else { $out = & gh @Arguments 2>&1 }
    if ($LASTEXITCODE -ne 0) {
        $text = ($out | Out-String).Trim()
        if ($text -match 'Upgrade to GitHub Pro|403|404') {
            throw "GitHub refused ($text). Rulesets on a private personal repository need GitHub Pro, and you must be signed in as the owner (gh auth status)."
        }
        throw "gh $($Arguments -join ' ') failed: $text"
    }
    ($out | Out-String)
}

function New-RulesetBody([string]$Name, [string]$Target) {
    $rules = @(@{ type = 'creation' }, @{ type = 'update' }, @{ type = 'deletion' })
    if ($Target -eq 'branch') { $rules += @{ type = 'non_fast_forward' } }
    @{
        name          = $Name
        target        = $Target
        enforcement   = 'active'
        bypass_actors = @(@{ actor_id = $AdminRoleId; actor_type = 'RepositoryRole'; bypass_mode = 'always' })
        conditions    = @{ ref_name = @{ include = @('~ALL'); exclude = @() } }
        rules         = $rules
    } | ConvertTo-Json -Depth 6 -Compress
}

if (-not (Get-Command gh -ErrorAction SilentlyContinue)) {
    throw 'GitHub CLI (gh) not found: winget install --id GitHub.cli -e, open a new window, gh auth login, then run again.'
}
& gh auth status *> $null
if ($LASTEXITCODE -ne 0) { throw 'Not signed in: run gh auth login first.' }

$me = (Invoke-Gh @('api', 'user', '--jq', '.login')).Trim()
$owner = $Repo.Split('/')[0]
if ($me -ne $owner) { Write-Warning "Signed in as '$me', repository owner is '$owner'. Only the owner can change rulesets." }

$existing = Invoke-Gh @('api', "repos/$Repo/rulesets") | ConvertFrom-Json
$wanted = @(@{ Name = 'read-only-branches'; Target = 'branch' }, @{ Name = 'read-only-tags'; Target = 'tag' })

if ($Check) {
    Write-Host "Rulesets on ${Repo}:" -ForegroundColor Cyan
    if (-not $existing) { Write-Host '  (none): collaborators can push!' -ForegroundColor Yellow }
    foreach ($r in $existing) { Write-Host ("  {0,-22} target={1,-7} enforcement={2}" -f $r.name, $r.target, $r.enforcement) }
    Write-Host 'Collaborators (role):' -ForegroundColor Cyan
    Invoke-Gh @('api', "repos/$Repo/collaborators", '--jq', '.[] | "  \(.login)  \(.role_name)"') | Write-Host
    Write-Host 'Pending invitations:' -ForegroundColor Cyan
    Invoke-Gh @('api', "repos/$Repo/invitations", '--jq', '.[] | "  \(.invitee.login)  \(.permissions)"') | Write-Host
    return
}

foreach ($w in $wanted) {
    $found = $existing | Where-Object { $_.name -eq $w.Name } | Select-Object -First 1
    if ($Remove) {
        if ($found) { Invoke-Gh @('api', '-X', 'DELETE', "repos/$Repo/rulesets/$($found.id)") | Out-Null; Write-Host "removed  $($w.Name)" -ForegroundColor Yellow }
        else { Write-Host "absent   $($w.Name)" }
        continue
    }
    $body = New-RulesetBody $w.Name $w.Target
    if ($found) {
        Invoke-Gh @('api', '-X', 'PUT', "repos/$Repo/rulesets/$($found.id)") $body | Out-Null
        Write-Host "updated  $($w.Name)" -ForegroundColor Green
    } else {
        Invoke-Gh @('api', '-X', 'POST', "repos/$Repo/rulesets") $body | Out-Null
        Write-Host "created  $($w.Name)" -ForegroundColor Green
    }
}
if (-not $Remove) {
    Write-Host ''
    Write-Host 'Done. Only you can push branches and tags. Verify with a collaborator (REPO_ACCESS_GUIDE.html, "Verify read-only"),'
    Write-Host 'and see blocked pushes under Settings > Rules > Insights.'
}
