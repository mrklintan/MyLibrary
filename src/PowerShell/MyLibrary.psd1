@{
    RootModule = 'MyLibrary.psm1'
    ModuleVersion = '1.5.0'
    FormatsToProcess = @('MyLibrary.format.ps1xml')
    GUID = 'be65b326-5c70-4782-8033-eef8f689e4fd'
    PowerShellVersion = '5.1'
    FunctionsToExport = @('Get-MyLibraryRoot','Remove-MyLibraryRoot','New-MyLibraryRule','New-MyLibraryQuery','Find-MyLibraryTrack','Get-MyLibraryVirtualFolder','New-MyLibraryVirtualFolder','Rename-MyLibraryVirtualFolder','Move-MyLibraryVirtualFolder','Remove-MyLibraryVirtualFolder','Add-MyLibraryVirtualTrack','Remove-MyLibraryVirtualTrack','Set-MyLibraryTag')
    CmdletsToExport = @()
    AliasesToExport = @()
    VariablesToExport = @()
}
