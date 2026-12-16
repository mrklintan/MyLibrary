<#
.SYNOPSIS
  Tar skärmbilder av MyLibrary och bygger Doc\Handbok.html med inbäddade bilder.
.DESCRIPTION
  Fångsten startar Release\MyLibrary.exe mot en temporär kopia av datamappen, en gång per scen.
  Den styr appen med UI Automation och meddelanden till appens egna fönster och fångar bara dessa
  fönster med PrintWindow. Originaldatat läses bara och kontrolleras med hash efteråt.
  Bygget läser Doc\Handbok\innehall.html, sätter in den i mall.html, bygger innehållsförteckningen
  från h2/h3, bäddar in alla <img> som data-URI och stoppar vid saknade bilder, saknad alt-text,
  externa resurser, dubbla id:n eller trasiga ankarlänkar.
.EXAMPLE
  .\.agents\skills\mylibrary-handbok\handbok.ps1                 # fånga bilder och bygg
  .\.agents\skills\mylibrary-handbok\handbok.ps1 -SkipCapture    # bygg om med befintliga bilder
  .\.agents\skills\mylibrary-handbok\handbok.ps1 -Only djset     # fånga en scen och bygg
#>
param(
    [switch]$SkipCapture,
    [switch]$CaptureOnly,
    [string[]]$Only,
    [string]$Exe,
    [string]$Data = (Join-Path $env:LOCALAPPDATA 'MyLibrary')
)
$ErrorActionPreference = 'Stop'
$Repo = (Resolve-Path (Join-Path $PSScriptRoot '..\..\..')).Path
if (-not $Exe) { $Exe = Join-Path $Repo 'Release\MyLibrary.exe' }
$Source = Join-Path $Repo 'Doc\Handbok'
$Images = Join-Path $Source 'bilder'
$Output = Join-Path $Repo 'Doc\Handbok.html'

function Invoke-Capture {
    Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes, System.Drawing
    Add-Type @'
using System;using System.Collections.Generic;using System.Runtime.InteropServices;
public static class HbWin{
 public struct RECT{public int L,T,R,B;}
 public delegate bool EnumProc(IntPtr h,IntPtr l);
 [DllImport("user32.dll")]public static extern bool PrintWindow(IntPtr h,IntPtr dc,uint f);
 [DllImport("user32.dll")]public static extern bool GetWindowRect(IntPtr h,out RECT r);
 [DllImport("user32.dll")]public static extern bool PostMessage(IntPtr h,uint m,IntPtr w,IntPtr l);
 [DllImport("user32.dll")]public static extern bool SetForegroundWindow(IntPtr h);
 [DllImport("user32.dll")]public static extern IntPtr GetForegroundWindow();
 [DllImport("user32.dll")]static extern bool EnumWindows(EnumProc p,IntPtr l);
 [DllImport("user32.dll")]static extern uint GetWindowThreadProcessId(IntPtr h,out uint p);
 [DllImport("user32.dll")]static extern bool IsWindowVisible(IntPtr h);
 [DllImport("dwmapi.dll")]public static extern int DwmGetWindowAttribute(IntPtr h,int a,out RECT r,int s);
 public static List<IntPtr> Visible(uint pid){var r=new List<IntPtr>();EnumWindows((h,l)=>{uint p;GetWindowThreadProcessId(h,out p);if(p==pid&&IsWindowVisible(h))r.Add(h);return true;},IntPtr.Zero);return r;}
}
'@
    $AE = [Windows.Automation.AutomationElement]; $TS = [Windows.Automation.TreeScope]
    function Cond($p, $v) { New-Object Windows.Automation.PropertyCondition($p, $v) }
    function Wait-For([scriptblock]$probe, [int]$seconds = 20) {
        for ($i = 0; $i -lt $seconds * 4; $i++) { $r = & $probe; if ($r) { return $r }; Start-Sleep -Milliseconds 250 }
        throw "Tidsgräns: $probe"
    }
    function Find($root, $name, $type) {
        $c = Cond $AE::NameProperty $name
        if ($type) { $c = New-Object Windows.Automation.AndCondition($c, (Cond $AE::ControlTypeProperty ([Windows.Automation.ControlType]::$type))) }
        Wait-For { $root.FindFirst($TS::Descendants, $c) } 10
    }
    function All($root, $type) { $root.FindAll($TS::Descendants, (Cond $AE::ControlTypeProperty ([Windows.Automation.ControlType]::$type))) }
    function Invoke-El($el) { $el.GetCurrentPattern([Windows.Automation.InvokePattern]::Pattern).Invoke() }
    function Select-El($el) { $el.GetCurrentPattern([Windows.Automation.SelectionItemPattern]::Pattern).Select() }
    # Under start kan ett tidigt fönster ha samma titel men ett tomt automationsträd; vänta på ett fönster med innehåll.
    # Ägda dialoger ligger under sin ägare i automationsträdet, även i flera nivåer.
    function Window-Of($id, $name, $min = 20) {
        Wait-For { $AE::RootElement.FindAll($TS::Children, (Cond $AE::ProcessIdProperty $id)) | ForEach-Object {
                $_; $_.FindAll($TS::Descendants, (Cond $AE::ControlTypeProperty ([Windows.Automation.ControlType]::Window))) } | Where-Object {
                $_.Current.Name -like $name -and $_.FindAll($TS::Descendants, [Windows.Automation.Condition]::TrueCondition).Count -gt $min } | Select-Object -First 1 } 40
    }
    function Shot([IntPtr]$h) {
        $r = New-Object HbWin+RECT; [void][HbWin]::GetWindowRect($h, [ref]$r)
        $b = New-Object Drawing.Bitmap ($r.R - $r.L), ($r.B - $r.T); $g = [Drawing.Graphics]::FromImage($b)
        $dc = $g.GetHdc(); [void][HbWin]::PrintWindow($h, $dc, 2); $g.ReleaseHdc($dc); $g.Dispose()
        @{ Bitmap = $b; Rect = $r }
    }
    # Fångar ett fönster beskuret till DWM-ramen. En öppen snabbmeny ritas in på sin plats, även om den sticker ut.
    function Snap($el, $name, [IntPtr]$popup = [IntPtr]::Zero) {
        $h = [IntPtr]$el.Current.NativeWindowHandle; $s = Shot $h; $r = $s.Rect
        $f = New-Object HbWin+RECT; if ([HbWin]::DwmGetWindowAttribute($h, 9, [ref]$f, 16) -ne 0) { $f = $r }
        $u = @{ L = $f.L; T = $f.T; R = $f.R; B = $f.B }; $p = $null
        if ($popup -ne [IntPtr]::Zero) {
            $p = Shot $popup; $p.Bitmap.MakeTransparent([Drawing.Color]::Black)
            $u = @{ L = [Math]::Min($f.L, $p.Rect.L); T = [Math]::Min($f.T, $p.Rect.T); R = [Math]::Max($f.R, $p.Rect.R); B = [Math]::Max($f.B, $p.Rect.B) }
        }
        $out = New-Object Drawing.Bitmap ($u.R - $u.L), ($u.B - $u.T); $g = [Drawing.Graphics]::FromImage($out)
        $g.DrawImage($s.Bitmap, (New-Object Drawing.Rectangle ($f.L - $u.L), ($f.T - $u.T), ($f.R - $f.L), ($f.B - $f.T)),
            (New-Object Drawing.Rectangle ($f.L - $r.L), ($f.T - $r.T), ($f.R - $f.L), ($f.B - $f.T)), [Drawing.GraphicsUnit]::Pixel)
        if ($p) { $g.DrawImage($p.Bitmap, $p.Rect.L - $u.L, $p.Rect.T - $u.T); $p.Bitmap.Dispose() }
        $g.Dispose(); $out.Save((Join-Path $Images "$name.png"), [Drawing.Imaging.ImageFormat]::Png); $out.Dispose(); $s.Bitmap.Dispose()
        Write-Host "  $name.png"
    }
    # WPF öppnar snabbmenyn på Apps-tangenten när fönstret är i förgrunden; menyn blir ett eget popup-fönster.
    # Mappträdet öppnar menyn på KeyDown, listan först på KeyUp.
    function Open-Menu($app, $main, [switch]$KeyUp) {
        $h = [IntPtr]$main.Current.NativeWindowHandle; $before = [HbWin]::Visible($app.Id)
        [void][HbWin]::PostMessage($h, 0x100, [IntPtr]0x5D, [IntPtr]0x015D0001); Start-Sleep -Milliseconds 60
        if ($KeyUp) { [void][HbWin]::PostMessage($h, 0x101, [IntPtr]0x5D, [IntPtr]0xC15D0001) }
        $popup = Wait-For { [HbWin]::Visible($app.Id) | Where-Object { $before -notcontains $_ } | Select-Object -First 1 } 5
        Start-Sleep -Milliseconds 400; $popup
    }
    function Focus-Main($main) { [void][HbWin]::SetForegroundWindow([IntPtr]$main.Current.NativeWindowHandle); Start-Sleep -Milliseconds 300 }
    function Focus-Row($main, $index) {
        $row = (All $main DataItem).Item($index); Select-El $row
        ($row.FindAll($TS::Children, [Windows.Automation.Condition]::TrueCondition) | Where-Object { $_.Current.IsKeyboardFocusable } | Select-Object -First 1).SetFocus()
        Start-Sleep -Milliseconds 300
    }

    # Varje scen: egen datakopia, inställningar för en ren och återupprepbar bild, och en åtgärd som fångar.
    $root = (Get-Content (Join-Path $Data 'settings.json') -Raw | ConvertFrom-Json).RootNames.PSObject.Properties | Select-Object -First 1
    $peak = Join-Path $root.Name 'Peak'
    $scenes = [ordered]@{
        oversikt          = @{ Settings = @{ Tab = 0 }; Run = { param($app, $main) Snap $main 'oversikt' } }
        'bibliotek-meny'  = @{ Settings = @{ Tab = 0 }; Run = { param($app, $main)
                Focus-Main $main; $item = Find $main $root.Value TreeItem; Select-El $item; $item.SetFocus(); Start-Sleep -Milliseconds 500
                Snap $main 'bibliotek-meny' (Open-Menu $app $main) } }
        'musikbibliotek-meny' = @{ Settings = @{ Tab = 2; Folder = $peak }; Run = { param($app, $main)
                Focus-Main $main; Focus-Row $main 1; Snap $main 'musikbibliotek-meny' (Open-Menu $app $main -KeyUp) } }
        'avancerad-sokning' = @{ Settings = @{ Tab = 1; Folder = ''; Text = ''; ColumnsInDip = $true
                Columns = @(@{ Name='Storlek'; Width=110; Position=0 }, @{ Name='Artist'; Width=190; Position=1 }, @{ Name='Titel'; Width=280; Position=2 }, @{ Name='Sökväg'; Width=300; Position=15; Hidden=$true })
                Rules = @(@{ Field = 'Storlek'; Mode = 'Större än'; Value = '10 MB'; Join = 'OCH' }, @{ Field = 'Ändrad'; Mode = 'Nyare än'; Value = '2026-01-31'; Join = 'OCH' }) }
            Run = { param($app, $main) Snap $main 'avancerad-sokning' } }
        dockning          = @{ Settings = @{ Tab = 2; AutoHideFolders = $true }; Run = { param($app, $main) Snap $main 'dockning' } }
        dubletter         = @{ Settings = @{ Tab = 0 }; Run = { param($app, $main)
                Invoke-El (Find $main 'Sök dubletter…' Button); $w = Window-Of $app.Id 'Sök dubletter' 3
                foreach ($field in 'Artist', 'Titel') { (Find $w $field CheckBox).GetCurrentPattern([Windows.Automation.TogglePattern]::Pattern).Toggle() }
                Start-Sleep 1; Snap $w 'dubletter-steg1'
                Invoke-El (Find $w 'Nästa' Button); Start-Sleep 1; Snap $w 'dubletter-steg2'
                Invoke-El (Find $w 'Avbryt' Button) } }
        # Använder användarens sparade dublettsökning 'Dublett sök 2026-12-09' i datakopian. Kopiorna är redan markerade där, så
        # Sök och markera tar först bort markeringen och lägger sedan till den med Fält Filnamn och söktexten "copy.".
        # Markeringen sparas bara i kopian och inga filer flyttas.
        'dubletter-granska' = @{ Settings = @{ Tab = 0; DuplicateMaximized = $false }; Run = { param($app, $main)
                $item = Find $main 'Dublett sök 2026-12-09' TreeItem
                Focus-Main $main; Select-El $item; $item.SetFocus(); Start-Sleep -Milliseconds 500
                Invoke-El (Find ($AE::FromHandle((Open-Menu $app $main))) 'Öppna dubletter…' MenuItem)
                $r = Window-Of $app.Id 'Granska dubletter' 3
                $r.GetCurrentPattern([Windows.Automation.TransformPattern]::Pattern).Resize(1280, 640); Start-Sleep 2
                function Pick($m, $combo, $value) {
                    $c = Find $m $combo ComboBox; $p = $c.GetCurrentPattern([Windows.Automation.ExpandCollapsePattern]::Pattern)
                    $p.Expand(); Start-Sleep -Milliseconds 500; Select-El (Find $c $value ListItem); $p.Collapse()
                }
                function Mark-Search($mode, $snap) {
                    Invoke-El (Find $r 'Sök och markera…' Button); $m = Window-Of $app.Id 'Sök och markera dubletter' 3
                    Pick $m 'Fält' 'Filnamn'; Pick $m 'Markering' $mode
                    (Find $m 'Söktext' Edit).GetCurrentPattern([Windows.Automation.ValuePattern]::Pattern).SetValue('copy.')
                    Invoke-El (Find $m 'Förhandsgranska' Button); Start-Sleep 2; if ($snap) { Snap $m $snap }
                    # Verkställ stänger dialogen under anropet, vilket UIA rapporterar som fel.
                    try { Invoke-El (Find $m 'Verkställ' Button) } catch { }; Start-Sleep 2
                }
                Mark-Search 'Ta bort markering'
                Mark-Search 'Lägg till markering' 'dubletter-markera'; Snap $r 'dubletter-granska' } }
        # Öppnar Exportera → Kopiera till mapp… på den sparade dublettsökningen, slår på Döp om filer och avbryter utan att kopiera.
        'kopiera-till-mapp' = @{ Settings = @{ Tab = 0 }; Run = { param($app, $main)
                $item = Find $main 'Dublett sök 2026-12-09' TreeItem
                Focus-Main $main; Select-El $item; $item.SetFocus(); Start-Sleep -Milliseconds 500
                $export = Find ($AE::FromHandle((Open-Menu $app $main))) 'Exportera' MenuItem; $before = [HbWin]::Visible($app.Id)
                $export.GetCurrentPattern([Windows.Automation.ExpandCollapsePattern]::Pattern).Expand()
                $sub = Wait-For { [HbWin]::Visible($app.Id) | Where-Object { $before -notcontains $_ } | Select-Object -First 1 } 5
                Start-Sleep -Milliseconds 400; Invoke-El (Find ($AE::FromHandle($sub)) 'Kopiera till mapp…' MenuItem)
                $w = Window-Of $app.Id 'Kopiera till mapp' 3
                (Find $w 'Målmapp' Edit).GetCurrentPattern([Windows.Automation.ValuePattern]::Pattern).SetValue('C:\Users\Public\Music')
                (Find $w 'Döp om filer' CheckBox).GetCurrentPattern([Windows.Automation.TogglePattern]::Pattern).Toggle()
                Start-Sleep 2; Snap $w 'kopiera-till-mapp'
                Invoke-El (Find $w 'Avbryt' Button) } }
        installningar     = @{ Settings = @{ Tab = 2 }; Run = { param($app, $main)
                Invoke-El (Find $main 'Inställningar…' Button); $w = Window-Of $app.Id 'Inställningar' 3
                Start-Sleep 1; Snap $w 'installningar'
                Invoke-El (Find $w 'Stäng' Button) } }
        'genre-cleanup'   = @{ Settings = @{ Tab = 0 }; Run = { param($app, $main)
                Invoke-El (Find $main 'Genre Cleanup…' Button); $w = Window-Of $app.Id 'Genre Cleanup' 3
                $w.GetCurrentPattern([Windows.Automation.WindowPattern]::Pattern).SetWindowVisualState('Normal')
                $w.GetCurrentPattern([Windows.Automation.TransformPattern]::Pattern).Resize(1600, 800)
                $list = Find $w 'Källgenrer' List; Start-Sleep 1
                Select-El ((All $list ListItem).Item(0)); Start-Sleep 1
                Invoke-El (Find $w 'Förhandsgranska' Button); Start-Sleep 2; Snap $w 'genre-cleanup' } }
        # Startlåten ska ha genren House. Vissa låtar ger ett tomt sökresultat, så de första House-träffarna provas tills en ger förslag.
        djset             = @{ Settings = @{ Tab = 0; Folder = $root.Name; Rules = @(@{ Field = 'Genre'; Mode = 'Innehåller'; Value = 'House'; Join = 'OCH' }) }
            Run = { param($app, $main)
                foreach ($i in 0..9) {
                    Focus-Main $main; Focus-Row $main $i; $popup = Open-Menu $app $main -KeyUp
                    Invoke-El (Find ($AE::FromHandle($popup)) 'Skapa DJ set' MenuItem)
                    $w = Window-Of $app.Id 'Skapa DJ set' 3; Start-Sleep 3
                    if (-not (All $w Text | Where-Object { $_.Current.Name -like 'Inga träffar*' })) {
                        Snap $w 'djset'
                        # Genrelistan öppnas när texten ändras med fokus i rutan; listan blir ett eget popup-fönster.
                        [void][HbWin]::SetForegroundWindow([IntPtr]$w.Current.NativeWindowHandle); Start-Sleep -Milliseconds 300
                        $combo = Find $w 'Genre' ComboBox; $combo.SetFocus(); $before = [HbWin]::Visible($app.Id)
                        $combo.GetCurrentPattern([Windows.Automation.ValuePattern]::Pattern).SetValue('house')
                        $popup = Wait-For { [HbWin]::Visible($app.Id) | Where-Object { $before -notcontains $_ } | Select-Object -First 1 } 5
                        Start-Sleep -Milliseconds 400; Snap $w 'djset-genre' $popup; return }
                    $w.GetCurrentPattern([Windows.Automation.WindowPattern]::Pattern).Close(); Start-Sleep 1
                }
                throw 'Ingen av de första House-låtarna gav träffar i Skapa DJ set.' } }
    }

    $Only = $Only -split ','
    $hash = { Get-ChildItem $Data -File | Sort-Object Name | ForEach-Object { (Get-FileHash $_.FullName).Hash } }
    $original = (& $hash) -join ','
    New-Item -ItemType Directory -Force $Images | Out-Null
    foreach ($name in $scenes.Keys) {
        if ($Only -and $Only -notcontains $name) { continue }
        $scene = $scenes[$name]; Write-Host "Scen $name"
        $copy = Join-Path $env:TEMP ("mlhb-" + [guid]::NewGuid().ToString('N'))
        Copy-Item $Data $copy -Recurse
        $settings = Get-Content (Join-Path $copy 'settings.json') -Raw | ConvertFrom-Json
        # Bounds och DockLayout tas bort i stället för att nollställas: appen startar då med standardlayout.
        foreach ($drop in 'Bounds', 'DockLayout') { $settings.PSObject.Properties.Remove($drop) }
        $base = @{ Maximized = $false; RibbonMinimized = $false; AutoHideFolders = $false; Floating = $false; Recursive = $true; BackgroundScan = $false
            ShellPlacement = @{ Screen = $settings.ShellPlacement.Screen; Left = 60; Top = 40; Width = 1280; Height = 800 } }
        foreach ($set in $base, $scene.Settings) { foreach ($k in $set.Keys) { $settings | Add-Member -Force -NotePropertyName $k -NotePropertyValue $set[$k] } }
        [IO.File]::WriteAllText((Join-Path $copy 'settings.json'), ($settings | ConvertTo-Json -Depth 8), (New-Object Text.UTF8Encoding $false))
        $app = Start-Process $Exe -ArgumentList '--data-directory', "`"$copy`"" -PassThru
        try {
            $main = Window-Of $app.Id 'MyLibrary*'
            Start-Sleep 2
            & $scene.Run $app $main
        }
        finally {
            if (-not $app.HasExited) { [void]$app.CloseMainWindow(); if (-not $app.WaitForExit(8000)) { Stop-Process -Id $app.Id } }
            $app.WaitForExit(); Start-Sleep -Milliseconds 500
            Remove-Item $copy -Recurse -Force
        }
    }
    if (((& $hash) -join ',') -ne $original) { throw 'Originaldatat har ändrats under fångsten.' }
    Write-Host 'Originaldatat är oförändrat.'
}

function Invoke-Build {
    Add-Type -AssemblyName System.Web
    $utf8 = New-Object Text.UTF8Encoding $false
    $content = [IO.File]::ReadAllText((Join-Path $Source 'innehall.html'), $utf8)
    $errors = [Collections.Generic.List[string]]::new()
    $ids = [regex]::Matches($content, '\sid="([^"]+)"') | ForEach-Object { $_.Groups[1].Value }
    $ids | Group-Object | Where-Object Count -gt 1 | ForEach-Object { $errors.Add("Dubbelt id: $($_.Name)") }
    [regex]::Matches($content, 'href="#([^"]+)"') | ForEach-Object { if ($ids -notcontains $_.Groups[1].Value) { $errors.Add("Trasig ankarlänk: #$($_.Groups[1].Value)") } }
    if ($content -match '<(script|link|iframe)\b' -or $content -match '\s(src|srcset)="https?:') { $errors.Add('Externa resurser är inte tillåtna i innehållet.') }

    $toc = [Text.StringBuilder]::new()
    $open = $false
    foreach ($m in [regex]::Matches($content, '<h([23]) id="([^"]+)">(.*?)</h\1>')) {
        $text = [regex]::Replace($m.Groups[3].Value, '<[^>]+>', '')
        if ($m.Groups[1].Value -eq '2') {
            if ($open) { [void]$toc.Append('</ul></li>') }
            [void]$toc.Append("<li><a href=`"#$($m.Groups[2].Value)`">$text</a><ul>"); $open = $true
        }
        else { [void]$toc.Append("<li><a href=`"#$($m.Groups[2].Value)`">$text</a></li>") }
    }
    if ($open) { [void]$toc.Append('</ul></li>') }
    $toc = ($toc.ToString() -replace '<ul></ul>', '')

    $script:count = 0
    $content = [regex]::Replace($content, '<img\b[^>]*>', {
            param($m)
            $tag = $m.Value
            if ($tag -notmatch '\salt="[^"]+"') { $errors.Add("Bild utan alt-text: $tag") }
            if ($tag -notmatch '\ssrc="([^"]+)"') { $errors.Add("Bild utan src: $tag"); return $tag }
            $file = Join-Path $Source $Matches[1]
            if (-not (Test-Path $file)) { $errors.Add("Bild saknas: $($Matches[1])"); return $tag }
            $mime = @{ '.png' = 'image/png'; '.webp' = 'image/webp'; '.jpg' = 'image/jpeg' }[[IO.Path]::GetExtension($file).ToLowerInvariant()]
            $script:count++
            $tag.Replace("src=`"$($Matches[1])`"", "src=`"data:$mime;base64,$([Convert]::ToBase64String([IO.File]::ReadAllBytes($file)))`"")
        })
    if ($errors.Count) { $errors | ForEach-Object { Write-Host "FEL: $_" -ForegroundColor Red }; throw "Handboken byggdes inte ($($errors.Count) fel)." }

    $page = [IO.File]::ReadAllText((Join-Path $PSScriptRoot 'mall.html'), $utf8).Replace('{{TOC}}', $toc).Replace('{{CONTENT}}', $content)
    [IO.File]::WriteAllText($Output, $page, $utf8)
    Write-Host ("{0}: {1:N0} kB, {2} inbäddade bilder" -f $Output, ((Get-Item $Output).Length / 1KB), $script:count)
    # Release\ levererar den senaste handboken bredvid exe:n.
    $releaseDir = Join-Path $Repo 'Release'
    if (Test-Path $releaseDir) { Copy-Item $Output (Join-Path $releaseDir 'Handbok.html') -Force; Write-Host "Kopierad till $releaseDir\Handbok.html" }
}

# UI Automation hittar inte WPF-fönstren från PowerShell 7, så fångsten körs i Windows PowerShell 5.1.
if (-not $SkipCapture) {
    if ($PSVersionTable.PSEdition -eq 'Core') {
        $relaunch = @('-NoProfile', '-File', $PSCommandPath, '-CaptureOnly', '-Exe', $Exe, '-Data', $Data)
        if ($Only) { $relaunch += @('-Only', ($Only -join ',')) }
        & powershell.exe @relaunch; if ($LASTEXITCODE) { throw 'Fångsten misslyckades.' }
    }
    else { Invoke-Capture }
}
if (-not $CaptureOnly) { Invoke-Build }
