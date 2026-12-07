<#
.SYNOPSIS
  Creates a new business module by copying the Sample module (ADR 0003).

.DESCRIPTION
  Copies backend/src/Modules/Sample to backend/src/Modules/<Name>, renames Sample -> <Name> and sample -> <name> in file names and content,
  removes the copied migrations, adds the projects to the solution and the host, registers the module in Program.cs and appsettings.json,
  and (unless -NoMigrations) creates the initial migration for every database engine the project has.
  Then: model your entities, adjust endpoints/permissions, add tests, portal pages and translations (docs/guides/02-adding-a-module.html).

.EXAMPLE
  ./tools/new-module.ps1 -Name Inventory
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)][ValidatePattern('^[A-Z][A-Za-z0-9]{1,40}$')][string]$Name,
    [switch]$NoMigrations
)
$ErrorActionPreference = 'Stop'
$product = 'Skeleton'                       # replaced by the project name when the template is used
$lower = $Name.ToLowerInvariant()
$root = Split-Path -Parent $PSScriptRoot
$backend = Join-Path $root 'backend'
$source = (Resolve-Path (Join-Path $backend 'src/Modules/Sample') -ErrorAction SilentlyContinue).Path
$target = Join-Path $backend "src/Modules/$Name"

if (-not $source) { throw 'The Sample module (backend/src/Modules/Sample) is needed as the source.' }
if (Test-Path $target) { throw "$target already exists." }

Write-Host "Copying Sample -> $Name"
# File by file: Copy-Item -Exclude does not filter nested bin/obj folders.
Get-ChildItem $source -Recurse -File -Force | Where-Object { $_.FullName -notmatch '[\\/](bin|obj)[\\/]' } | ForEach-Object {
    $destination = Join-Path $target $_.FullName.Substring($source.Length).TrimStart([char]'\', [char]'/')
    New-Item -ItemType Directory -Force -Path (Split-Path -Parent $destination) | Out-Null
    Copy-Item $_.FullName $destination
}

# Generated migrations belong to Sample: drop them (keep .editorconfig and DesignTimeFactory).
Get-ChildItem $target -Recurse -File -Filter '*.cs' | Where-Object { $_.Directory.Name -eq 'Migrations' } | Remove-Item -Force

# Rename files and folders (deepest first), then replace content.
Get-ChildItem $target -Recurse | Sort-Object { $_.FullName.Length } -Descending | Where-Object { $_.Name -cmatch 'Sample' } |
    ForEach-Object { Rename-Item $_.FullName ($_.Name -creplace 'Sample', $Name) }
Get-ChildItem $target -Recurse -File -Include '*.cs', '*.csproj', '*.json' | ForEach-Object {
    $text = [IO.File]::ReadAllText($_.FullName)
    $new = $text -creplace 'Sample', $Name -creplace 'sample', $lower
    if ($new -ne $text) { [IO.File]::WriteAllText($_.FullName, $new) }
}

Push-Location $backend
try {
    $solution = Get-ChildItem -Filter '*.slnx' | Select-Object -First 1
    $api = Get-ChildItem 'src/Hosts' -Recurse -Filter '*.Api.csproj' | Select-Object -First 1
    $projects = Get-ChildItem $target -Recurse -Filter '*.csproj'
    foreach ($p in $projects) { dotnet sln $solution.Name add $p.FullName --solution-folder "src/Modules/$Name" | Out-Null }
    foreach ($p in $projects | Where-Object { $_.Name -notlike '*.Contracts.csproj' }) { dotnet add $api.FullName reference $p.FullName | Out-Null }

    # Register the module in Program.cs and appsettings.json.
    $program = Join-Path $api.DirectoryName 'Program.cs'
    $code = [IO.File]::ReadAllText($program)
    $code = $code -replace "(using $([regex]::Escape($product)).Modules.Platform;)", "`$1`nusing $product.Modules.$Name;"
    $code = $code -replace 'new PlatformModule\(\), ', "new PlatformModule(), new ${Name}Module(), "
    [IO.File]::WriteAllText($program, $code)
    $settings = Join-Path $api.DirectoryName 'appsettings.json'
    $json = [IO.File]::ReadAllText($settings)
    $json = $json -replace '("Modules": \{\s*\r?\n)', "`$1    `"$lower`": { `"Enabled`": true },`n"
    [IO.File]::WriteAllText($settings, $json)

    dotnet build $solution.Name --nologo -v q | Out-Host
    if ($LASTEXITCODE -ne 0) { throw 'Build failed. Fix the errors above, then add migrations.' }

    if (-not $NoMigrations) {
        dotnet tool restore | Out-Null
        foreach ($m in $projects | Where-Object { $_.Name -like '*.Migrations.*.csproj' }) {
            Write-Host "Initial migration: $($m.BaseName)"
            dotnet ef migrations add "Initial$Name" --project $m.FullName --startup-project $m.FullName --output-dir Migrations | Out-Host
        }
    }
}
finally { Pop-Location }

Write-Host ""
Write-Host "Module '$Name' created. Next:" -ForegroundColor Green
Write-Host "  1. Model entities in $Name`DbContext (schema '$lower') and re-create the migrations."
Write-Host "  2. Shape endpoints and permissions ($lower.read / $lower.write) - see docs/architecture/index.html#api-rules."
Write-Host "  3. Tests, portal pages (frontend/portal/src/app/features/$lower), translations (en.json, ar.json), docs."
