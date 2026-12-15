namespace MyLibrary.Scanning;

/// <summary>Indexes music files and reports changes only after each directory is committed.</summary>
public interface IScanner
{
    /// <summary>Runs a new or resumed scan, optionally limited to a directory.</summary>
    ScanResult Run(string selected, CancellationToken token, Action<string>? progress = null, Action<List<string>,bool>? committed = null,
        ScanCheckpoint? resume = null, Action<ScanCheckpoint>? interrupted = null, string? folder = null, bool recursive = true);
}
