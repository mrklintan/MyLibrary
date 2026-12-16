# Bygger MyLibrary i Debug för Windows x64 till debug\ och kör de Checks-grupper som täcker ändrade filer. Kör med pwsh.
param(
    [string[]]$Files,        # Ändrade filer relativt projektroten. Utan värde används git status.
    [switch]$ListOnly,       # Visa bara vilka grupper som väljs.
    [string]$Root = (Resolve-Path (Join-Path $PSScriptRoot '..\..\..')).Path
)
$ErrorActionPreference = 'Stop'
$debug = Join-Path $Root 'debug'

function Step($name) { Write-Host "== $name" -ForegroundColor Cyan }
function Native { & $args[0] $args[1..($args.Count - 1)]; if ($LASTEXITCODE) { throw "$($args[0]) avslutades med kod $LASTEXITCODE" } }

# Första matchande mönster vinner. Grupperna beskrivs i AGENTS.md.
$map = [ordered]@{
    'src/App/ShellFile\.cs'                                = 'shell'
    'src/(App/RecycleBin|Shell/Dialogs/RecycleProgress)'   = 'duplicates'
    'src/Core/App/SearchApi\.cs|src/PowerShell/|SearchModule'= 'search', 'module'
    'CopyConflictChecks|src/Core/App/IssueLog'             = 'files', 'export'
    'src/Core/Undo/|\.Undo\.cs'                            = 'files', 'tags', 'main'
    'LibraryExport|\.Export\.cs|TagFile|TagToFile|FileToTag|src/TagFileNames/' = 'export'
    'src/Core/Data/CellEdit|\.CellEditor\.cs'              = 'tags', 'main'
    'src/Core/Data/(Move|Rename)'                          = 'files'
    'Collections|SearchLibraries|LibraryScope|LinkRepair'  = 'collections'
    'SavedViews|MarkSearch'                                = 'views'
    'WpfToolChecks'                                        = 'duplicates', 'genres', 'main'
    'GenreCleanup'                                         = 'genres'
    'Duplicate'                                            = 'duplicates', 'media'
    'DjSet|DjPlaylists|DjBadges'                           = 'djset'
    'src/Core/Search/Engine'                               = 'search', 'views', 'module'
    'src/Core/Scanning/ScanService|\.BackgroundScan\.cs'   = 'main', 'navigation', 'pause'
    'src/Core/Scanning/'                                   = 'media', 'index', 'pause'
    'src/Core/Data/(I?Library)\.cs'                        = 'index', 'search'
    'src/Core/Audio/'                                      = 'djset', 'main'
    'MediaColumns'                                         = 'media', 'main'
    'src/Shell/Navigation/'                                = 'navigation'
    'WpfDialogChecks'                                      = 'views', 'export', 'collections'
    'CoreChecks'                                           = 'search', 'index'
    'src/(App/Program|Core/App/Settings|Shell/)|src/Checks/Wpf' = 'main'
}

if (!$Files) {
    $Files = git -C $Root status --porcelain --untracked-files=all | ForEach-Object { ($_.Substring(3) -split ' -> ')[-1].Trim('"') }
}
$groups = [Collections.Generic.List[string]]::new()
$unmapped = @()
foreach ($file in $Files -replace '\\', '/') {
    if ($file -notmatch '^src/' -or $file -match '\.md$') { continue }
    $hit = $map.Keys | Where-Object { $file -match $_ } | Select-Object -First 1
    if ($hit) { foreach ($g in $map[$hit]) { if (!$groups.Contains($g)) { $groups.Add($g) } } } else { $unmapped += $file }
}
foreach ($file in $unmapped) { Write-Warning "Ingen grupp för $file. Välj grupper själv enligt AGENTS.md." }
$module = $groups.Remove('module')
Write-Host "Grupper: $(if ($groups.Count) { $groups -join ' ' } else { 'inga' })$(if ($module) { ' + modulkontroll' })"
if ($ListOnly) { return }

Push-Location $Root
try {
    Step 'Debugbygge till debug\'
    if (Test-Path $debug) { Get-ChildItem $debug -Force | Remove-Item -Recurse -Force }
    Native dotnet publish src/MyLibrary.csproj -c Debug -r win-x64 --self-contained false -o $debug -nologo

    if ($groups.Count) {
        Step 'Riktade tester'
        Native dotnet run --project src/Checks/Checks.csproj -- @groups
    }
    if ($module) {
        Step 'PowerShell-modulen'
        Native pwsh -NoProfile -File src/Checks/SearchModule.ps1 -ModulePath (Join-Path $debug 'PowerShell\MyLibrary.psd1')
    }
    Write-Host 'Debugbygget är klart.' -ForegroundColor Green
} finally { Pop-Location }
