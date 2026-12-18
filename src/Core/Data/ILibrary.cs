using System.Data;

namespace MyLibrary.Data;

/// <summary>Library operations shared by the desktop shell and background work.</summary>
public interface ILibrary
{
    void PrepareTrackWidths(DataTable rows,long? playlist);
    DataTable Query(Library.SearchQuery query);
    List<string> Paths(string table, bool readOnly = false);
    List<string> MusicDirectories();
    void AddRoot(string path);
    bool RemoveRoot(string path);
    string Rename(string source, string newName, bool folder);
    /// <summary>Renames or moves a file to a full path without overwriting and keeps index and references in step.</summary>
    string MoveFile(string source, string destination);
    CellChange EditCell(string path, string field, string before, string after);
    /// <summary>Writes one tag of an indexed MP3 or AIF; with <paramref name="expected"/> it fails when the indexed value differs.</summary>
    Library.TagEdit SetIndexedTag(string path, string field, string value, string? expected = null);
    /// <summary>Writes several tags of one indexed MP3 or AIF in a single file replacement.</summary>
    BatchResult WriteBatch(BatchTagPlan plan,CancellationToken cancel=default,IProgress<BatchProgress>? progress=null,MyLibrary.Undo.UndoHistory? history=null);
    IReadOnlyList<Library.TagEdit> SetIndexedTags(string path, IReadOnlyList<(string Field, string Value, string? Expected)> changes);
    /// <summary>Undoes or redoes one recorded change after checking that the file still looks as it did; returns the file's new version.</summary>
    Undo.RevertResult Revert(Undo.UndoItem item, bool redo, Action<string> recycle);
    /// <summary>Moves a main-list file to the Recycle Bin if it still has the given version.</summary>
    string RecycleFile(string path, FileVersion version, Action<string> recycle);

    List<Library.CollectionNode> Collections();
    long NewCollection(string name, long? parent = null);
    void RenameCollection(long id, string name);
    void MoveCollection(long id, long? parent);
    void CollectionFiles(long id, string[] paths, bool add);
    void RemoveCollection(long id, bool allowLinks, bool allowChildren);
    List<Library.MissingLink> MissingLinks(long node);
    List<string> RepairCandidates(Library.MissingLink link, string root, string[] fields);
    void RepairLink(Library.MissingLink link, string root, string[] fields, string[] selected);
    HashSet<long> PlaylistIds();
    long SaveDjPlaylist(string name, string[] tracks, long? existing = null, string[]? original = null);

    List<(long Id,string Name,bool Duplicates,List<string> Dirs,long? Parent)> Views();
    long SaveSearchLibrary(Library.SearchQuery query, IReadOnlyDictionary<string,string> labels);
    Dictionary<(long View,string Directory),long> MigrateSearchLibraries(IReadOnlyDictionary<string,string> labels);
    long SaveDuplicates(IEnumerable<string> fields, string? root = null, Library.SearchQuery? source = null);
    void RemoveView(long id);
    void RenameView(long id, string name);
    void MoveView(long id, long? parent);
    string RecycleDuplicate(long view, long group, Library.DuplicateFile file, Action<string> recycle);
    List<string> ReviewMarks(long view);
    void SaveReviewMarks(long view, IEnumerable<string> paths);

    List<Library.GenreTrack> GenreTracks(Library.SearchQuery? source = null);
    List<string> CheckGenreFiles(IEnumerable<Library.GenreTrack> tracks, bool force = false);
    Library.TagEdit WriteGenreChange(Library.GenreChange change);
    List<(string Batch,string Path,string Before,string After,long Size,long Stamp)> LegacyGenreHistory();
}
