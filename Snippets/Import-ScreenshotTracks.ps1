[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$JsonPath,
    [string]$VirtualLibrary,
    [string]$SourceLibrary='Dropbox',
    [string]$ModulePath=(Join-Path $PSScriptRoot '..\Release\PowerShell\MyLibrary.psd1'),
    [switch]$Preview
)
$ErrorActionPreference='Stop'
Import-Module $ModulePath -ErrorAction Stop

function Normalize([string]$s) {
    (($s.Normalize().ToLowerInvariant() -replace "['’]",'' -replace '[^\p{L}\p{N}]+',' ').Trim())
}
function ArtistKey([string]$s) {
    ((Normalize $s) -split ' ' | Where-Object { $_ -and $_ -notin 'ft','feat','featuring' } | Sort-Object) -join ' '
}
function Match-Recording($entry,$track) {
    if((ArtistKey $entry.artist) -ne (ArtistKey $track.Artist)){return $false}
    $base=Normalize ($entry.title -replace '\s*[\(\[].*$', '')
    $full=Normalize $entry.title
    if(!$base){$base=$full}
    $tag=Normalize $track.Titel
    $mix=Normalize $entry.mix
    $ep=$entry.title -match '\(EP\)$'
    # ZIPDJ sometimes uses the EP title in its filename and the track title in ID3.
    if($ep -and (Normalize $track.Album) -eq $full){
        $file=' '+(Normalize $track.Filnamn)+' '
        return $file.Contains(" $full ") -and (!$mix -or $file.Contains(" $mix "))
    }
    if(!$base -or ($tag -ne $base -and !$tag.StartsWith("$base "))){return $false}
    if($full -ne $base -and $tag -ne $full -and !$tag.StartsWith("$full ")){return $false}
    if(!$mix){return $tag -eq $full -or ($full -ne $base -and $tag.StartsWith("$full "))}
    if($tag -eq "$full $mix" -or $tag -eq "$base $mix" -or ($tag -eq $full -and $full.EndsWith(" $mix"))){return $true}
    if($entry.mix -match '(…|\.\.\.)$'){return $tag.StartsWith("$full $mix")}
    return $mix -eq 'original mix' -and $tag -eq $base
}

$roots=@(Get-MyLibraryRoot | Where-Object { $_.Name -eq $SourceLibrary -or $_.Path -eq $SourceLibrary })
if($roots.Count -ne 1){throw "Källbiblioteket '$SourceLibrary' måste finnas med entydigt namn eller sökväg."}
$existing=@()
if($VirtualLibrary){
    $target=@(Get-MyLibraryVirtualFolder | Where-Object { $null -eq $_.ParentId -and $_.Name -eq $VirtualLibrary })
    if($target.Count -ne 1){throw "Målbiblioteket '$VirtualLibrary' saknas eller är inte entydigt."}
    $existing=@(Find-MyLibraryTrack -VirtualFolderId $target[0].Id)
}
$entries=@(Get-Content -LiteralPath $JsonPath -Raw -Encoding UTF8 | ConvertFrom-Json)
foreach($entry in $entries){
    if(!$entry.artist -or !$entry.title){throw 'Varje rad behöver artist och title.'}
    $base=($entry.title -replace '\s*[\(\[].*$','').Trim()
    if(!$base){$base=$entry.title.Trim()}
    $rules=@((New-MyLibraryRule Titel $base),(New-MyLibraryRule Filnamn $base -Join ELLER))
    $hits=@(Find-MyLibraryTrack -Folder $roots[0].Path -Rule $rules | Where-Object {Match-Recording $entry $_})
    $prior=@($existing | Where-Object {Match-Recording $entry $_})
    $path=$null
    if($prior.Count){$status='Finns redan'; $path=$prior[0].Sökväg}
    elseif(!$hits.Count){$status='Ingen säker träff'}
    elseif(@($hits | ForEach-Object {Normalize $_.Titel} | Sort-Object -Unique).Count -gt 1){$status='Flera versioner'}
    else{
        $best=$hits | Sort-Object @{Expression={if($_.Filnamn -match '_pn\.aif$'){0}elseif($_.Filnamn -match '\.aif$'){1}else{2}}},Sökväg | Select-Object -First 1
        $path=$best.Sökväg
        $status='Träff'
        if($VirtualLibrary -and !$Preview){
            Add-MyLibraryVirtualTrack -Id $target[0].Id -Path $path
            $existing+=@($best)
            $status='Länkad'
        }
    }
    [pscustomobject]@{Artist=$entry.artist;Titel=$entry.title;Status=$status;Sökväg=$path}
}
