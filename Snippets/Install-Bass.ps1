# Hämtar BASS från un4seen och installerar x64-DLL:en som MyLibrary.Core länkar in (src\Core\Audio\bass.dll).
[CmdletBinding()]
param(
    [string]$Url='https://www.un4seen.com/files/bass24.zip'
)
$ErrorActionPreference='Stop'

$target=Join-Path $PSScriptRoot '..\src\Core\Audio\bass.dll'
if(!(Test-Path (Split-Path $target))){ throw "Hittar inte målmappen $(Split-Path $target). Kör skriptet från Snippets i en MyLibrary-kopia." }

function Get-PeMachine([string]$path) {
    $bytes=[IO.File]::ReadAllBytes($path)
    $pe=[BitConverter]::ToInt32($bytes,0x3c)
    [BitConverter]::ToUInt16($bytes,$pe+4)
}

$work=Join-Path ([IO.Path]::GetTempPath()) ("bass-"+[guid]::NewGuid())
New-Item -ItemType Directory $work | Out-Null
try {
    $zip=Join-Path $work 'bass24.zip'
    try { Invoke-WebRequest $Url -OutFile $zip -UseBasicParsing }
    catch { throw "Nedladdningen av $Url misslyckades: $($_.Exception.Message)" }

    Expand-Archive $zip (Join-Path $work 'x')
    $dll=Join-Path $work 'x\x64\bass.dll'
    if(!(Test-Path $dll)){ throw "Arkivet saknar x64\bass.dll." }
    $machine=Get-PeMachine $dll
    if($machine -ne 0x8664){ throw ("x64\bass.dll har oväntad arkitektur 0x{0:X4}, förväntade x64 (0x8664)." -f $machine) }

    Copy-Item $dll $target -Force
    $installed=Get-Item $target
    "Installerade BASS $($installed.VersionInfo.FileVersion) (x64) i $($installed.FullName)"
}
finally { Remove-Item $work -Recurse -Force -ErrorAction SilentlyContinue }
