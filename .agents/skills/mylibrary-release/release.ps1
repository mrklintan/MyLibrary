# Bygger en verifierad MyLibrary-release för Windows x64 till Release\. Avbryter vid första fel. Kör med pwsh.
param([string]$Root = (Resolve-Path (Join-Path $PSScriptRoot '..\..\..')).Path)
$ErrorActionPreference = 'Stop'
$release = Join-Path $Root 'Release'
$stage = Join-Path ([IO.Path]::GetTempPath()) ('mylibrary-release-' + [guid]::NewGuid())

function Step($name) { Write-Host "== $name" -ForegroundColor Cyan }
function Native { & $args[0] $args[1..($args.Count - 1)]; if ($LASTEXITCODE) { throw "$($args[0]) avslutades med kod $LASTEXITCODE" } }

# Varnar för lokala länkar och sökvägar i dokumenten som inte finns. Prosan uppdateras av agenten.
function Test-DocPaths {
    $docs = @(Get-ChildItem (Join-Path $Root 'Doc') -Filter *.md -Recurse) + @(Get-Item (Join-Path $Root 'Agents.md'), (Join-Path $Root 'Readme.md'), (Join-Path $Root 'src\MyLibrary_psd1.md'))
    $missing = 0
    foreach ($doc in $docs) {
        $text = [IO.File]::ReadAllText($doc.FullName)
        $links = [regex]::Matches($text, '\]\(([^)#\s]+)(#[^)]*)?\)') | ForEach-Object { @{ Path = [uri]::UnescapeDataString($_.Groups[1].Value); Base = $doc.DirectoryName } }
        $paths = [regex]::Matches($text, '`((?:src|Doc|\.agents)[\\/][^`*<>\s]+)`') | ForEach-Object { @{ Path = $_.Groups[1].Value; Base = $Root } }
        foreach ($ref in @($links) + @($paths)) {
            if ($ref.Path -match '^[a-z]+:') { continue }
            if (!(Test-Path -LiteralPath (Join-Path $ref.Base $ref.Path))) { Write-Warning "$($doc.Name): $($ref.Path) finns inte"; $missing++ }
        }
    }
    Write-Host "Dokumentkontroll: $missing saknade sökvägar"
}

function Test-Start($exe) {
    $data = Join-Path ([IO.Path]::GetTempPath()) ('mylibrary-start-' + [guid]::NewGuid())
    $current = Join-Path ([Environment]::GetFolderPath('LocalApplicationData')) 'MyLibrary'
    if (Test-Path $current) { Copy-Item $current $data -Recurse } else { New-Item $data -ItemType Directory | Out-Null }
    $process = Start-Process $exe -ArgumentList "--data-directory `"$data`"" -PassThru
    try {
        $watch = [Diagnostics.Stopwatch]::StartNew()
        while (!$process.HasExited -and $process.MainWindowHandle -eq 0 -and $watch.Elapsed.TotalSeconds -lt 60) { Start-Sleep -Milliseconds 250; $process.Refresh() }
        if ($process.HasExited -or $process.MainWindowHandle -eq 0) { throw 'Releasen visade inget huvudfönster.' }
        Write-Host "Startade på $([math]::Round($watch.Elapsed.TotalSeconds, 1)) s: $($process.MainWindowTitle)"
    } finally {
        if (!$process.HasExited) { $process.CloseMainWindow() | Out-Null; if (!$process.WaitForExit(15000)) { Stop-Process -Id $process.Id } }
        for ($i = 0; $i -lt 10 -and (Test-Path $data); $i++) { try { Remove-Item $data -Recurse -Force } catch { Start-Sleep 1 } }
    }
}

Push-Location $Root
try {
    Step 'Dokument'
    Test-DocPaths

    Step 'Hela C#-sviten'
    Native dotnet run --project src/Checks/Checks.csproj -c Release -- --all

    Step 'Publicering (en exe, self-contained, win-x64)'
    Native dotnet publish src/MyLibrary.csproj -c Release -r win-x64 --self-contained true -o $stage -nologo `
        -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -p:DebugType=embedded

    Step 'Byt ut Release\ (QuickPlay\ behålls, Handbok.html kopieras)'
    New-Item $release -ItemType Directory -Force | Out-Null
    Get-ChildItem $release -Force | Where-Object Name -ne 'QuickPlay' | Remove-Item -Recurse -Force
    Copy-Item (Join-Path $stage '*') $release -Recurse -Force
    $handbok = Join-Path $Root 'Doc\Handbok.html'
    Copy-Item $handbok $release -Force
    if ((Get-FileHash $handbok).Hash -ne (Get-FileHash (Join-Path $release 'Handbok.html')).Hash) { throw 'Release\Handbok.html stämmer inte med Doc\Handbok.html.' }
    if (!(Test-Path (Join-Path $release 'QuickPlay\QuickPlay.WinUI.exe'))) { Write-Warning 'Release\QuickPlay saknas. Publicera QuickPlay från C:\Git\QuickPlay för att Spela i QuickPlay ska fungera.' }

    Step 'PowerShell-modulen'
    $module = Join-Path $release 'PowerShell\MyLibrary.psd1'
    Native powershell -NoProfile -File src/Checks/SearchModule.ps1 -ModulePath $module
    Native pwsh -NoProfile -File src/Checks/SearchModule.ps1 -ModulePath $module

    Step 'Start av releasen'
    Test-Start (Join-Path $release 'MyLibrary.exe')

    Get-ChildItem $release -Force | ForEach-Object { if ($_.PSIsContainer) { "{0,14}  {1}\" -f '', $_.Name } else { '{0,14:N0}  {1}' -f $_.Length, $_.Name } }
    Write-Host 'Releasen är klar.' -ForegroundColor Green
} finally {
    Pop-Location
    if (Test-Path $stage) { Remove-Item $stage -Recurse -Force }
}
