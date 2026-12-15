using System.Data;
using MyLibrary.TagFileNames;

namespace MyLibrary.App;

/// <summary>Exports a whole library node or saved result, independently of the visible rows.</summary>
public interface ILibraryExport
{
    /// <summary>Writes the selection to a playlist, CSV file, or flat destination directory.</summary>
    LibraryExport.Result Run(long node,bool saved,ExportFormat format,string destination);

    /// <summary>The node's rows in export order and whether the node is a playlist.</summary>
    (DataTable Rows,bool Playlist) Rows(long node,bool saved);

    /// <summary>Copies the rows with names from a template; the originals are left untouched.</summary>
    LibraryExport.Result CopyNamed(DataTable rows,string? playlist,FileNameTemplate template,string destination);
}
