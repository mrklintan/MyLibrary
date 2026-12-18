param([string]$ModulePath = (Join-Path $PSScriptRoot '..\..\Release\PowerShell\MyLibrary.psd1'))
$ErrorActionPreference='Stop'
Import-Module $ModulePath -Force
$dir=[IO.Directory]::CreateDirectory((Join-Path ([IO.Path]::GetTempPath()) ("mylibrary-"+[guid]::NewGuid()))).FullName
$db=Join-Path $dir 'library.sqlite'
try {
    $fixture=@"
import sqlite3,sys
with sqlite3.connect(sys.argv[1]) as c:
    c.execute("CREATE TABLE folders(path TEXT,parent TEXT)")
    c.execute("CREATE TABLE roots(path TEXT PRIMARY KEY COLLATE NOCASE)")
    c.executemany("INSERT INTO roots VALUES (?)", [(r"C:\Musik",),(r"C:\Musik\Sub",),(r"C:\Tom",)])
    c.execute("CREATE TABLE songs (name,artist,title,album,year,genre,comment,albumartist,track,composer,bpm,path,error,dir,common)")
    c.executemany("INSERT INTO songs VALUES(?,?,?,?,?,?,?,?,?,?,?,?,?,?,?)", [
        ("a.mp3","Alice ft. Bob","Sommarnatt","Skiva",None,"","","","","","",r"C:\Musik\a.mp3","",r"C:\Musik","a mp3 alice bob sommarnatt skiva"),
        ("b.aif","Anna","Natt","Album","2025","","","","","","",r"C:\Musik\Sub\b.aif","",r"C:\Musik\Sub","b aif anna natt album")])
    c.execute("ALTER TABLE songs ADD COLUMN disc TEXT DEFAULT '2'")
    for column in ("stamp","created","duration","size"):
        c.execute("ALTER TABLE songs ADD COLUMN "+column+" INTEGER")
    c.execute("UPDATE songs SET stamp=638713296000000000,created=638713296000000000,duration=210,size=1572864 WHERE name='a.mp3'")
"@
    $fixture | python - $db
    if($LASTEXITCODE){throw 'Kunde inte skapa testbibliotek'}
    'import sqlite3,sys; c=sqlite3.connect(sys.argv[1]); c.execute("ALTER TABLE songs ADD COLUMN musical_key TEXT DEFAULT ''8A''"); c.execute("ALTER TABLE songs ADD COLUMN energy TEXT DEFAULT ''7''"); c.commit()' | python - $db
    if($LASTEXITCODE){throw 'Kunde inte skapa DJ-kolumner'}
    # Redirect the module's default lookup as well as -Database to disposable data.
    $settings=Join-Path $dir 'settings.json'
    $appSettings=Join-Path $dir 'app-settings.json'
    $module=Get-Module MyLibrary
    $previousSettings=& $module { $script:AppSettings }
    $messages=Import-PowerShellDataFile -LiteralPath (Join-Path $module.ModuleBase 'Messages.psd1')
    foreach($entry in $messages.Values){
        if($entry -eq $messages.Labels){continue}
        foreach($code in 'en','es','sv'){
            if(!$entry[$code] -or ([regex]::Matches($entry[$code],'\{0\}').Count -ne [regex]::Matches($entry.sv,'\{0\}').Count)){
                throw "Incomplete message for $code / $($entry.sv)"
            }
        }
    }
    & $module { param($file) $script:AppSettings=$file } $appSettings
    try {
        foreach($json in @($null,'{bad','{}','{"UiLanguage":"xx"}','{"UiLanguage":"sv"}','{"UiLanguage":"es"}')){
            if($null -ne $json){[IO.File]::WriteAllText($appSettings,$json)}
            $expect=if($json -match '"sv"'){'Ange ett sökvärde'}elseif($json -match '"es"'){'Escribe un valor'}else{'Enter a search'}
            try {New-MyLibraryRule Titel ' ';throw 'Blank rule was accepted'}
            catch {if(!$_.Exception.Message.StartsWith($expect)){throw}}
        }
        try {Remove-MyLibraryVirtualFolder -Database $db -Id 99 -WhatIf; throw 'Missing folder was accepted'}
        catch {if($_.Exception.Message -notlike '*carpeta no existe*'){throw}}
        $baseline=$null
        foreach($case in @(
            @('en','does not exist','Invalid value for Modified','Title','Contains','And','Path','Parameters','Subfolders','Before'),
            @('es','no existe','Valor no válido para Modificado','Título','Contiene','Y','Ruta','Parámetros','Subcarpetas','Antes'),
            @('sv','finns inte','Ogiltigt värde för Ändrad','Titel','Innehåller','Och','Sökväg','Parametrar','Undermappar','Före')
        )){
            $code,$missing,$invalid,$title,$mode,$join,$pathLabel,$parameters,$children,$beforeLabel=$case
            [IO.File]::WriteAllText($settings,(@{UiLanguage=$code}|ConvertTo-Json))
            $before=[IO.File]::ReadAllText($settings)
            # Deliberately disagree with the database to check precedence.
            [IO.File]::WriteAllText($appSettings,'{"UiLanguage":"es"}')
            $rootView=Get-MyLibraryRoot -Database $db | Out-String -Width 300
            if(!$rootView.Contains($pathLabel)){throw "Wrong settings file for $code"}
            [IO.File]::WriteAllText($appSettings,$before)
            foreach($property in 'Field','Mode','Join'){
                $valid=((Get-Command New-MyLibraryRule).Parameters[$property].Attributes |
                    Where-Object {$_ -is [System.Management.Automation.ValidateSetAttribute]}).ValidValues
                foreach($key in $valid){
                    $arguments=@{Field='Titel';Value='OCH'}
                    $arguments[$property]=$key
                    $view=New-MyLibraryRule @arguments | Out-String -Width 300
                    $caption=$messages.Labels[$key][$code]
                    if(!$caption -or !$view.Contains($caption)){throw "Missing $code label for $key / $view"}
                }
            }
            $rule=New-MyLibraryRule Titel 'OCH'
            $formatted=$rule | Out-String -Width 300
            foreach($expected in @($title,$mode,$join,'OCH')){
                if($formatted -cnotmatch ('(?<!\S)'+[regex]::Escape($expected)+'(?!\S)')){throw "Rule $code / $expected / $formatted"}
            }
            if($rule.Field -cne 'Titel' -or $rule.Value -cne 'OCH' -or $rule.Mode -cne 'Innehåller' -or $rule.Join -cne 'OCH'){
                throw "Rule data $code"
            }
            $combined=@((New-MyLibraryRule Titel natt),(New-MyLibraryRule Artist Anna -Join INTE))
            $query=New-MyLibraryQuery -Database $db -Rule $combined
            $track=Find-MyLibraryTrack -Database $db -Rule $combined
            $list=$track | Out-String -Width 300
            $table=$track | Format-Table | Out-String -Width 300
            if(!$list.Contains($title) -or !$list.Contains($pathLabel) -or !$table.Contains($title) -or
                $track.Titel -cne 'Sommarnatt' -or $track.Sökväg -cne 'C:\Musik\a.mp3' -or $track.Storlek -is [string]){
                throw "Track $code / $list / $table"
            }
            if(!($query | Out-String -Width 300).Contains($parameters) -or
                !(Get-MyLibraryRoot -Database $db | Out-String -Width 300).Contains($pathLabel)){throw "Query or roots $code"}
            $data=ConvertTo-Json -Compress -Depth 6 -InputObject @($rule,$query,$track)
            if($null -eq $baseline){$baseline=$data}elseif($data -cne $baseline){throw "Pipeline data changed for $code"}
            $folder=New-MyLibraryVirtualFolder -Database $db -Name "OCH $code"
            if(!(Get-MyLibraryVirtualFolder -Database $db | Out-String -Width 300).Contains($children) -or
                $folder.Name -cne "OCH $code"){throw "Folder $code"}
            Remove-MyLibraryVirtualFolder -Database $db -Id $folder.Id -Force
            $tag=[pscustomobject]@{Path='a.mp3';Field='Titel';Before='OCH';After='INTE';Version=1}
            $tag.PSObject.TypeNames.Insert(0,"MyLibrary.Tag.$code")
            $formatted=$tag | Out-String -Width 300
            if(!$formatted.Contains($beforeLabel) -or !$formatted.Contains($title) -or !$formatted.Contains('OCH')){throw "Tag $code"}
            try {Find-MyLibraryTrack -Database $db -Library "OCH 'x' {0}"; throw 'Missing library was accepted'}
            catch {if(!$_.Exception.Message.Contains($missing) -or !$_.Exception.Message.Contains("OCH 'x' {0}")){throw}}
            try {New-MyLibraryQuery -Database $db -Rule (New-MyLibraryRule Ändrad 2025-02-29); throw 'Invalid date was accepted'}
            catch {if(!$_.Exception.Message.Contains($invalid)){throw}}
            Set-MyLibraryTag -Database $db -Path (Join-Path $dir 'test.mp3') -Field Titel -Value 'OCH' -WhatIf
            if([IO.File]::ReadAllText($settings) -cne $before){throw 'Module changed settings.json'}
        }
        [IO.File]::WriteAllText($settings,'{invalid')
        try {Get-MyLibraryVirtualFolder -Database (Join-Path $dir 'missing.sqlite');throw 'Missing database was accepted'}
        catch {if($_.Exception.Message -notlike '*Library index not found*'){throw}}
    } finally {
        & $module { param($file) $script:AppSettings=$file } $previousSettings
        [IO.File]::Delete($appSettings)
    }
    @{UiLanguage="sv";RootNames=@{'C:\Musik'='Dans';'C:\Musik\Sub'='Remixer'}} | ConvertTo-Json | Set-Content (Join-Path $dir 'settings.json') -Encoding UTF8
    $roots=@(Get-MyLibraryRoot -Database $db)
    if($roots.Count -ne 3 -or $roots[0].Name -ne 'Dans' -or $roots[0].Path -ne 'C:\Musik'){throw 'Registrerade bibliotek'}
    if(@(Find-MyLibraryTrack -Database $db -Library Alla).Count -ne 2){throw 'Alla bibliotek'}
    $local=@(Find-MyLibraryTrack -Database $db -Library Dans -Text natt)
    if($local.Count -ne 1 -or $local[0].Filnamn -ne 'a.mp3'){throw 'Överlappande biblioteksrötter'}
    $sub=@(Find-MyLibraryTrack -Database $db -Library 'C:\Musik\Sub' -Rule (New-MyLibraryRule Artist Anna))
    if($sub.Count -ne 1 -or $sub[0].Filnamn -ne 'b.aif'){throw 'Sökregel i underbibliotek'}
    if(@(Find-MyLibraryTrack -Database $db -Library 'C:\Tom').Count -ne 0){throw 'Tom rot'}
    if((New-MyLibraryQuery -Database $db -Library Dans).Parameters.'$root' -ne 'C:\Musik'){throw 'SQL för valt bibliotek'}
    try { Find-MyLibraryTrack -Database $db -Library Saknas -ErrorAction Stop; throw 'Okänt bibliotek accepterades' }
    catch { if($_.Exception.Message -notlike '*finns inte*'){throw} }
    $discs=@(Find-MyLibraryTrack -Rule (New-MyLibraryRule Disknummer 1 -Mode 'Större än') -Database $db)
    if($discs.Count -ne 2 -or $discs[0].Disknummer -ne '2'){throw 'Disknummer'}
    $dj=@(Find-MyLibraryTrack -Rule @((New-MyLibraryRule Key 8A -Mode 'Är exakt'),(New-MyLibraryRule Energi 7 -Mode 'Är exakt')) -Database $db)
    if($dj.Count -ne 2 -or $dj[0].Energi -ne '7' -or $dj[0].Key -ne '8A'){throw 'DJ-fält'}
    $fileRules=@((New-MyLibraryRule Sökväg 'C:\Musik\' -Mode 'Börjar med'),
        (New-MyLibraryRule Storlek '1,5 MB'),(New-MyLibraryRule Längd '3:29' -Mode 'Större än'),
        (New-MyLibraryRule Ändrad '2025-01-05' -Mode 'Äldre än'),(New-MyLibraryRule Skapad '2024-12-28' -Mode 'Nyare än'))
    $files=@(Find-MyLibraryTrack -Database $db -Rule $fileRules)
    if($files.Count -ne 1 -or $files[0].Filnamn -ne 'a.mp3'){throw 'Filfält, storlek, längd och datum'}
    if(@(Find-MyLibraryTrack -Database $db -Rule (New-MyLibraryRule Storlek '1,5' -Mode 'Mindre än')).Count){throw 'Storleksgräns'}
    try{New-MyLibraryQuery -Rule (New-MyLibraryRule Ändrad '2025-02-29') -Database $db -ErrorAction Stop;throw 'Felaktigt datum godtogs'}
    catch{if($_.Exception.Message -notlike '*Ogiltigt värde*'){throw}}
    $without=@(Find-MyLibraryTrack -Database $db -Rule (New-MyLibraryRule Artist Anna -Join inte))
    $negative=@(Find-MyLibraryTrack -Database $db -Rule (New-MyLibraryRule Artist '"Alice ft. Bob"' -Mode 'Innehåller inte'))
    if($without.Count -ne 1 -or $without[0].Filnamn -ne 'a.mp3' -or
       $negative.Count -ne 1 -or $negative[0].Filnamn -ne 'b.aif'){throw 'INTE eller Innehåller inte med citerad fras'}
    $day=[datetime]::new(638713296000000000,[DateTimeKind]::Utc).ToLocalTime().ToString('yyyy-MM-dd')
    if($files[0].Storlek -ne 1572864 -or $files[0].Längd -ne 210 -or $files[0].Ändrad -ne $day -or $files[0].Skapad -ne $day){
        throw 'Sökbara filuppgifter saknas i resultatraden'
    }
    foreach($empty in @('', $null, 'TOM', 'NULL', '""', "''")){
        $rule=New-MyLibraryRule År $empty -Mode 'Är exakt'
        $emptyYear=@(Find-MyLibraryTrack -Database $db -Rule $rule)
        if($emptyYear.Count -ne 1 -or $emptyYear[0].Filnamn -ne 'a.mp3'){throw "Tomt år med $empty"}
    }
    $emptyRules=@((New-MyLibraryRule Genre ''),(New-MyLibraryRule Skapad $null),(New-MyLibraryRule Längd TOM))
    $missing=@(Find-MyLibraryTrack -Database $db -Rule $emptyRules)
    if($missing.Count -ne 1 -or $missing[0].Filnamn -ne 'b.aif' -or $null -ne $missing[0].Skapad -or $null -ne $missing[0].Längd){
        throw 'Tom sträng, saknat datum och okänd längd'
    }
    $filled=@((New-MyLibraryRule Titel '' -Mode 'Innehåller inte'),(New-MyLibraryRule Längd TOM -Join INTE))
    if((Find-MyLibraryTrack -Database $db -Rule $filled).Filnamn -ne 'a.mp3'){throw 'Ifyllda fält'}
    $simple=@(Find-MyLibraryTrack 'Bob & Alice' -Database $db)
    if($simple.Count -ne 1 -or $simple[0].Filnamn -ne 'a.mp3'){throw 'Enkel sökning'}
    $rules=@((New-MyLibraryRule År 2025 -Mode 'är exakt'),(New-MyLibraryRule Artist 'alice feat. bob' -Mode 'Är exakt' -Join eller))
    $advanced=@(Find-MyLibraryTrack -Rule $rules -Text natt -Database $db)
    if($advanced.Count -ne 2){throw 'ELLER och enkel sökning'}
    $scoped=@(Find-MyLibraryTrack -Rule $rules -Database $db -Folder 'C:\Musik' -NoRecurse)
    if($scoped.Count -ne 1){throw 'Mappfilter'}
    $query=New-MyLibraryQuery -Rule $rules -Folder 'C:\Musik'
    if(!$query.Sql.Contains(' OR ') -or $query.Parameters.'$p1' -ne 'alice bob' -or $query.Parameters.'$dir' -ne 'C:\Musik'){throw 'SQL med parametrar'}
    if(@(Find-MyLibraryTrack 'saknas' -Database $db).Count -ne 0){throw 'Tom träfflista'}
    'import sqlite3,sys; c=sqlite3.connect(sys.argv[1]); c.execute("UPDATE songs SET artist=?, common=? WHERE name=?",("2 Unlimited","a mp3 2 unlimited","a.mp3")); c.execute("UPDATE songs SET name=?, common=? WHERE name=?",("02 - Technotronic - Move It To The Rhythm (unlimited rhythm mix).aif","02 technotronic move it to the rhythm unlimited rhythm mix","b.aif")); c.commit()' | python - $db
    if(@(Find-MyLibraryTrack '2 Unlimited' -Database $db).Count -ne 2){throw 'Separata sökord'}
    $phrase=@(Find-MyLibraryTrack '"2 Unlimited"' -Database $db)
    if($phrase.Count -ne 1 -or $phrase[0].Artist -ne '2 Unlimited'){throw 'Citerad fras'}
    if(@(Find-MyLibraryTrack -Rule (New-MyLibraryRule Artist '"2 unlimited"') -Database $db).Count -ne 1){throw 'Fras i avancerat söksteg'}
    $v=@{Database=$db}
    $src=New-MyLibraryVirtualFolder @v -Name 'Pump up the jam'
    $dst=New-MyLibraryVirtualFolder @v -Name 'Set'
    $child=New-MyLibraryVirtualFolder @v -Name 'House' -ParentId $src.Id
    $sub=New-MyLibraryVirtualFolder @v -Name 'Warmup' -ParentId $child.Id
    Add-MyLibraryVirtualTrack @v -Id $sub.Id -Path 'C:\Musik\a.mp3','C:\Musik\Sub\b.aif'
    Add-MyLibraryVirtualTrack @v -Id $sub.Id -Path 'C:\Musik\a.mp3'
    if(@(Find-MyLibraryTrack @v -VirtualFolderId $src.Id).Count -ne 2 -or
        @(Find-MyLibraryTrack @v -VirtualFolderId $src.Id -NoRecurse).Count -ne 0){throw 'Rekursivt virtuellt urval'}
    try {Move-MyLibraryVirtualFolder @v -Id $child.Id -ParentId $sub.Id; throw 'Cykel accepterades'}
    catch {if($_.Exception.Message -notlike '*underträdet*'){throw}}
    Move-MyLibraryVirtualFolder @v -Id $child.Id -ParentId $dst.Id
    Rename-MyLibraryVirtualFolder @v -Id $sub.Id -Name Intro
    if(@(Find-MyLibraryTrack @v -VirtualFolderId $src.Id).Count -ne 0 -or
        @(Find-MyLibraryTrack @v -VirtualFolderId $dst.Id).Count -ne 2){throw 'Flytt av underträd'}
    Remove-MyLibraryVirtualTrack @v -Id $sub.Id -Path 'C:\Musik\a.mp3'
    $leaf=Get-MyLibraryVirtualFolder @v | Where-Object Id -eq $sub.Id
    if($leaf.Name -ne 'Intro' -or $leaf.Links -ne 1){throw 'Namnbyte och borttagen länk'}
    try {Remove-MyLibraryVirtualFolder @v -Id $dst.Id -Force;throw 'Borttagning utan Recurse accepterades'}
    catch {if($_.Exception.Message -notlike '*undermappar*'){throw}}
    Remove-MyLibraryVirtualFolder @v -Id $dst.Id -Force -Recurse
    Remove-MyLibraryVirtualFolder @v -Id $src.Id
    if(@(Get-MyLibraryVirtualFolder @v).Count -ne 0 -or @(Find-MyLibraryTrack @v).Count -ne 2){throw 'Rensning ska bevara låtarna'}
    Remove-MyLibraryRoot @v -Library "C:\Tom" -Confirm:$false
    if(@(Get-MyLibraryRoot @v).Count -ne 2){throw "Avregistrering av bibliotek"}
    $track=Join-Path $dir 'Låt [mix].mp3'
    $tagFixture=@"
import sqlite3,sys,os
path=sys.argv[2]
with open(path,"wb") as f:
    f.write((bytes.fromhex("fffb9000")+bytes(413))*100)
st=os.stat(path)
with sqlite3.connect(sys.argv[1]) as c:
    c.execute("INSERT INTO songs(path,name,dir,genre,error,size,stamp) VALUES(?,?,?,'','',?,?)",(path,os.path.basename(path),os.path.dirname(path),st.st_size,st.st_mtime_ns//100+621355968000000000))
"@
    $tagFixture | python - $db $track
    if($LASTEXITCODE){throw 'Kunde inte skapa temporär MP3'}
    Set-MyLibraryTag @v -Path $track -Field Genre -Value 'Prov' -WhatIf
    $write=Set-MyLibraryTag @v -Path $track -Field genre -Value 'Hårdrock / House'
    if(!($write | Out-String -Width 300).Contains('Före')){throw 'Taggvisning efter skrivning'}
    if($write.Before -ne '' -or $write.After -cne 'Hårdrock / House'){throw 'ID3, WhatIf eller UTF-8'}
    $row=Find-MyLibraryTrack @v -Rule (New-MyLibraryRule Genre 'Hårdrock / House' -Mode 'Är exakt')
    if($row.Sökväg -ne $track){throw 'Index efter taggredigering'}
    $clear=$row | Set-MyLibraryTag @v -Field Genre -Value ''
    if($clear.Before -cne $write.After -or $clear.After -ne ''){throw 'Pipeline eller tömning av ID3'}
    "Godkänt i PowerShell $($PSVersionTable.PSVersion)"
} finally { foreach($file in ($db,(Join-Path $dir 'settings.json'),(Join-Path $dir 'Låt [mix].mp3'))){[IO.File]::Delete($file)}; [IO.Directory]::Delete($dir) }
