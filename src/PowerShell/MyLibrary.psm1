function New-MyLibraryRule {
    <#
    .SYNOPSIS
    Skapar ett steg för avancerad sökning. Join kombinerar steget med föregående uttryck.
    .PARAMETER Value
    TOM, NULL, en tom sträng eller $null söker efter saknade värden i ett valt fält.
    .PARAMETER Mode
    Standard är Är exakt för Storlek, Längd, Ändrad och Skapad, annars Innehåller.
    .PARAMETER Join
    OCH, ELLER eller INTE. INTE utesluter träffar på steget.
    .EXAMPLE
    Find-MyLibraryTrack -Rule (New-MyLibraryRule År '')
    .EXAMPLE
    Find-MyLibraryTrack -Rule (New-MyLibraryRule Ändrad '2026-01-01' -Mode 'Nyare än')
    #>
    [CmdletBinding()]
    param(
        [Parameter(Mandatory,Position=0)]
        [ValidateSet('Alla vanliga','Filnamn','Artist','Titel','Album','Albumartist','Kommentar','År','Genre','Spårnummer','Kompositör','BPM','Key','Energi','Sökväg','Storlek','Längd','Ändrad','Skapad','Läsfel')]
        [string]$Field,
        [Parameter(Mandatory,Position=1)][AllowNull()][AllowEmptyString()][string]$Value,
        [ValidateSet('Innehåller','Innehåller inte','Börjar med','Är exakt','Större än','Mindre än','Nyare än','Äldre än')][string]$Mode='Innehåller',
        [ValidateSet('OCH','ELLER','INTE')][string]$Join='OCH'
    )
    # Match the canonical labels even for case-insensitive PowerShell input.
    $labels=$MyInvocation.MyCommand.Parameters
    $canonical=@{}
    foreach($name in 'Field','Mode','Join'){
        $choices=($labels[$name].Attributes | Where-Object { $_ -is [System.Management.Automation.ValidateSetAttribute] }).ValidValues
        $canonical[$name]=$choices | Where-Object { $_ -eq (Get-Variable $name -ValueOnly) } | Select-Object -First 1
    }
    if(!$PSBoundParameters.ContainsKey('Mode') -and $canonical.Field -in 'Storlek','Längd','Ändrad','Skapad'){
        $canonical.Mode='Är exakt'
    }
    # PowerShell removes the quotes in both '' and "" before binding the argument.
    if([string]::IsNullOrEmpty($Value)){
        if($canonical.Field -eq 'Alla vanliga' -or $canonical.Mode -notin 'Innehåller','Innehåller inte','Är exakt'){
            throw 'Välj ett enskilt fält och Innehåller, Innehåller inte eller Är exakt för ett tomt värde.'
        }
        $Value='TOM'
    } elseif([string]::IsNullOrWhiteSpace($Value)){
        throw 'Ange ett sökvärde eller använd TOM för ett tomt fält.'
    }
    [pscustomobject]@{Field=$canonical.Field;Value=$Value.Trim();Mode=$canonical.Mode;Join=$canonical.Join}
}

function Invoke-LibrarySearch {
    param($Action,$Text,$Rule,$Folder,$NoRecurse,$Database,$Library,[hashtable]$Options=@{})
    $root=Split-Path -Parent $PSScriptRoot
    $exe=Join-Path $root 'MyLibrary.exe'
    if (!(Test-Path -LiteralPath $exe)) { $exe=Join-Path $root '..\Release\MyLibrary.exe' }
    if (!(Test-Path -LiteralPath $exe)) { throw 'MyLibrary.exe saknas. Använd modulen från releasemappen.' }
    if ($Folder) { $Folder=[IO.Path]::GetFullPath($ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Folder))
        if ($Folder.Length -gt [IO.Path]::GetPathRoot($Folder).Length) { $Folder=$Folder.TrimEnd('\','/') }
    }
    if ($Database) { $Database=$ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Database) }
    $request=@{Action=$Action;Text=[string]$Text;Rules=@($Rule);Folder=[string]$Folder;Recursive=!$NoRecurse;Database=[string]$Database;Library=[string]$Library}
    foreach($key in $Options.Keys){$request[$key]=$Options[$key]}
    $info=New-Object System.Diagnostics.ProcessStartInfo
    $info.FileName=$exe
    $info.Arguments='--search-api'
    $info.UseShellExecute=$false
    $info.CreateNoWindow=$true
    $info.RedirectStandardInput=$true
    $info.RedirectStandardOutput=$true
    $info.RedirectStandardError=$true
    $info.StandardOutputEncoding=[Text.UTF8Encoding]::new($false)
    $info.StandardErrorEncoding=$info.StandardOutputEncoding
    $process=[Diagnostics.Process]::Start($info)
    try {
        $errors=$process.StandardError.ReadToEndAsync()
        $json=ConvertTo-Json -Depth 6 -Compress -InputObject $request
        $bytes=[Text.Encoding]::UTF8.GetBytes($json)
        $process.StandardInput.BaseStream.Write($bytes,0,$bytes.Length)
        $process.StandardInput.BaseStream.Close()
        while ($null -ne ($line=$process.StandardOutput.ReadLine())) { ConvertFrom-Json -InputObject $line }
        $process.WaitForExit()
        if ($process.ExitCode -ne 0) { throw $errors.GetAwaiter().GetResult() }
    } finally { $process.Dispose() }
}

function New-MyLibraryQuery {
    <#
    .SYNOPSIS
    Bygger samma parametriserade SQLite-fråga som MyLibrary och visar Sql och Parameters.
    .EXAMPLE
    New-MyLibraryQuery -Rule (New-MyLibraryRule Artist 'Alice' -Mode 'Börjar med')
    #>
    [CmdletBinding()]
    param([Parameter(Position=0)][string]$Text,[object[]]$Rule=@(),[string]$Folder,[switch]$NoRecurse,
        [ValidateNotNullOrEmpty()][string]$Library,[string]$Database=(Join-Path ([Environment]::GetFolderPath('LocalApplicationData')) 'MyLibrary\library.sqlite'),[Nullable[long]]$VirtualFolderId)
    Invoke-LibrarySearch Build $Text $Rule $Folder $NoRecurse $Database $Library @{Node=$VirtualFolderId}
}

function Find-MyLibraryTrack {
    <#
    .SYNOPSIS
    Söker i MyLibrarys SQLite-bibliotek och ger ett PowerShell-objekt per fil.
    .EXAMPLE
    Find-MyLibraryTrack 'Alice ft. Bob' | Select-Object Artist,Titel,Sökväg
    .EXAMPLE
    Find-MyLibraryTrack -Folder 'D:\Musik' -NoRecurse -Rule (New-MyLibraryRule År 2026 -Mode 'Är exakt')
    #>
    [CmdletBinding()]
    param([Parameter(Position=0)][string]$Text,[object[]]$Rule=@(),[string]$Folder,[switch]$NoRecurse,
        [string]$Database=(Join-Path ([Environment]::GetFolderPath('LocalApplicationData')) 'MyLibrary\library.sqlite'),[ValidateNotNullOrEmpty()][string]$Library,[Nullable[long]]$VirtualFolderId)
    Invoke-LibrarySearch Find $Text $Rule $Folder $NoRecurse $Database $Library @{Node=$VirtualFolderId}
}
function Get-MyLibraryRoot {
    <#
    .SYNOPSIS
    Listar registrerade fysiska bibliotek med visningsnamn (Name) och sökväg (Path).
    #>
    [CmdletBinding()]
    param([string]$Database=(Join-Path ([Environment]::GetFolderPath('LocalApplicationData')) 'MyLibrary\library.sqlite'))
    Invoke-LibrarySearch Roots '' @() '' $false $Database
}
function Remove-MyLibraryRoot {
    [CmdletBinding(SupportsShouldProcess,ConfirmImpact='High')]
    param([Parameter(Mandatory)][string]$Library,[string]$Database=(Join-Path ([Environment]::GetFolderPath('LocalApplicationData')) 'MyLibrary\library.sqlite'))
    if($PSCmdlet.ShouldProcess($Library,'Avregistrera bibliotek och rensa dess indexposter')){
        Invoke-LibrarySearch RemoveRoot '' @() '' $false $Database $Library
    }
}
function Get-MyLibraryVirtualFolder {
    [CmdletBinding()]
    param([string]$Database=(Join-Path ([Environment]::GetFolderPath('LocalApplicationData')) 'MyLibrary\library.sqlite'))
    Invoke-LibrarySearch CollectionList '' @() '' $false $Database '' @{}
}
function New-MyLibraryVirtualFolder {
    [CmdletBinding()]
    param([Parameter(Mandatory)][string]$Name,[Nullable[long]]$ParentId,[string]$Database=(Join-Path ([Environment]::GetFolderPath('LocalApplicationData')) 'MyLibrary\library.sqlite'))
    Invoke-LibrarySearch CollectionCreate '' @() '' $false $Database '' @{Name=$Name;Parent=$ParentId}
}
function Rename-MyLibraryVirtualFolder {
    [CmdletBinding()]
    param([Parameter(Mandatory)][long]$Id,[Parameter(Mandatory)][string]$Name,[string]$Database=(Join-Path ([Environment]::GetFolderPath('LocalApplicationData')) 'MyLibrary\library.sqlite'))
    Invoke-LibrarySearch CollectionRename '' @() '' $false $Database '' @{Name=$Name;Node=$Id}
}
function Move-MyLibraryVirtualFolder {
    [CmdletBinding()]
    param([Parameter(Mandatory)][long]$Id,[Parameter(Mandatory)][long]$ParentId,[string]$Database=(Join-Path ([Environment]::GetFolderPath('LocalApplicationData')) 'MyLibrary\library.sqlite'))
    Invoke-LibrarySearch CollectionMove '' @() '' $false $Database '' @{Node=$Id;Parent=$ParentId}
}
function Remove-MyLibraryVirtualFolder {
    [CmdletBinding(SupportsShouldProcess)]
    param([Parameter(Mandatory)][long]$Id,[switch]$Recurse,[switch]$Force,[string]$Database=(Join-Path ([Environment]::GetFolderPath('LocalApplicationData')) 'MyLibrary\library.sqlite'))
    $node=Get-MyLibraryVirtualFolder -Database $Database | Where-Object Id -eq $Id
    if(!$node){throw 'Biblioteket eller mappen finns inte.'}
    if($node.Children -gt 0 -and !$Recurse){throw 'Mappen har undermappar. Ange -Recurse för att ta bort hela underträdet.'}
    if(!$PSCmdlet.ShouldProcess($node.Name,'Ta bort ur biblioteksträdet')){return}
    if(!$Force -and ($node.Children -or $node.Links)){
        $question=if($node.Children){'Ta bort alla undermappar och deras fillänkar?'}else{'Ta bort mappen och dess fillänkar?'}
        if(!$PSCmdlet.ShouldContinue($question,$node.Name)){return}
    }
    Invoke-LibrarySearch CollectionRemove '' @() '' $false $Database '' @{Node=$Id;AllowLinks=[bool]($Force -or $node.Links -or $node.Children);AllowChildren=[bool]($Recurse -and ($node.Children -or $Force))}
}
function Add-MyLibraryVirtualTrack {
    [CmdletBinding()]
    param([Parameter(Mandatory)][long]$Id,[Parameter(Mandatory)][string[]]$Path,[string]$Database=(Join-Path ([Environment]::GetFolderPath('LocalApplicationData')) 'MyLibrary\library.sqlite'))
    $resolved=@(foreach($file in $Path){$ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($file)})
    Invoke-LibrarySearch CollectionLink '' @() '' $false $Database '' @{Node=$Id;Paths=$resolved}
}
function Remove-MyLibraryVirtualTrack {
    [CmdletBinding()]
    param([Parameter(Mandatory)][long]$Id,[Parameter(Mandatory)][string[]]$Path,[string]$Database=(Join-Path ([Environment]::GetFolderPath('LocalApplicationData')) 'MyLibrary\library.sqlite'))
    $resolved=@(foreach($file in $Path){$ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($file)})
    Invoke-LibrarySearch CollectionUnlink '' @() '' $false $Database '' @{Node=$Id;Paths=$resolved}
}
function Set-MyLibraryTag {
    [CmdletBinding(SupportsShouldProcess)]
    param(
        [Parameter(Mandatory,ValueFromPipelineByPropertyName)][Alias('Sökväg','FullName')][string[]]$Path,
        [Parameter(Mandatory)][ValidateSet('Artist','Titel','Album','Albumartist','Kommentar','År','Genre','Spårnummer','Kompositör','BPM','Key','Energi')][string]$Field,
        [Parameter(Mandatory)][AllowEmptyString()][string]$Value,
        [string]$Database=(Join-Path ([Environment]::GetFolderPath('LocalApplicationData')) 'MyLibrary\library.sqlite')
    )
    process {
        $fields=($MyInvocation.MyCommand.Parameters['Field'].Attributes | Where-Object { $_ -is [System.Management.Automation.ValidateSetAttribute] }).ValidValues
        $canonical=$fields | Where-Object { $_ -eq $Field }
        foreach($file in $Path){
            $resolved=$ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($file)
            if($PSCmdlet.ShouldProcess($resolved,"Skriv ID3-fältet $canonical")){
                Invoke-LibrarySearch SetTag $Value @() '' $false $Database '' @{Name=$canonical;Paths=@($resolved)}
            }
        }
    }
}
Export-ModuleMember -Function Get-MyLibraryRoot,Remove-MyLibraryRoot,New-MyLibraryRule,New-MyLibraryQuery,Find-MyLibraryTrack,Get-MyLibraryVirtualFolder,New-MyLibraryVirtualFolder,Rename-MyLibraryVirtualFolder,Move-MyLibraryVirtualFolder,Remove-MyLibraryVirtualFolder,Add-MyLibraryVirtualTrack,Remove-MyLibraryVirtualTrack,Set-MyLibraryTag
