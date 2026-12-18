using System.Text.Json;
using MyLibrary.App;
using MyLibrary.Data;

namespace MyLibrary.Scanning;

public enum ScanPhase { Starting, Progress, Empty, Completed, Paused, Cancelled, Failed }
public sealed record ScanStatus(ScanPhase Phase,string Detail="",ScanResult? Result=null);

/// <summary>What the view tells the scan service about its own state.</summary>
/// <param name="Busy">A write or rename is in progress, so no scan may start.</param>
/// <param name="RowsPending">The list has not finished its full reload, so background jobs wait.</param>
/// <param name="Folder">Directory scanned by a manual pass.</param>
/// <param name="LibraryEmpty">The library has no folders, which changes the finished status text.</param>
public sealed record ScanHooks(Func<bool> Busy,Func<bool> RowsPending,Func<string> Folder,Func<bool> LibraryEmpty);

/// <summary>
/// Owns background and manual scanning: the folder queue, pause with a saved checkpoint and resumption.
/// Call it from the UI thread; committed paths and status are reported on that thread.
/// </summary>
public sealed class ScanService : IDisposable
{
    const int MaxFolderJobs=11;
    readonly IScanner scanner;
    readonly ILibrary db;
    readonly Settings state;
    readonly string settingsPath;
    readonly ScanHooks hooks;
    readonly CancellationTokenSource stop=new();
    string CheckpointPath=>settingsPath+".scan";

    // Only the UI thread changes the order. The running job keeps its place until commit or preemption.
    sealed class FolderJob(string path,bool recursive)
    {
        public string Path {get;}=path;
        public bool Recursive {get;}=recursive;
        public ScanCheckpoint? Checkpoint {get;set;}
    }
    readonly List<FolderJob> folderJobs=[];
    FolderJob? activeFolder;
    ScanCheckpoint? deferredFull, resumeCheckpoint;
    bool deferCurrentFull, manualScan, restart, restartManual, closing;
    volatile bool saveInterruptedPass;
    CancellationTokenSource? scanPass;
    Task<ScanResult>? activePass;

    public ScanService(IScanner scanner,ILibrary db,Settings state,string settingsPath,ScanHooks hooks)
    {
        this.scanner=scanner;this.db=db;this.state=state;this.settingsPath=settingsPath;this.hooks=hooks;
    }

    /// <summary>Paths written by the scanner and whether the folder tree changed, after each database commit.</summary>
    public event Action<IReadOnlyCollection<string>,bool>? Committed;
    /// <summary>Progress and result text for the status bar.</summary>
    public event Action<string>? StatusChanged;
    /// <summary>Structured progress for views that supply their own localized messages.</summary>
    public event Action<ScanStatus>? ProgressChanged;
    /// <summary>Raised when <see cref="Running"/>, <see cref="Label"/> or <see cref="CanToggle"/> changes.</summary>
    public event Action? Changed;
    public bool Running { get; private set; }
    public string Label=>state.ScanPaused?"Återuppta skanning":Running?"Pausa skanning":"Skanna nu";
    public bool CanToggle=>!(Running && state.ScanPaused);

    void SetStatus(ScanPhase phase,string detail="",ScanResult? result=null)
    {
        ProgressChanged?.Invoke(new(phase,detail,result));
        StatusChanged?.Invoke(phase switch {
            ScanPhase.Starting=>"Skannar biblioteket …",
            ScanPhase.Progress=>"Skannar "+detail,
            ScanPhase.Empty=>"Välj Lägg till mapp för att börja.",
            ScanPhase.Completed when result!=null=>$"Senaste skanning {DateTime.Now:t}   ·   {result.Changed} ändringar   ·   {result.Errors} läsfel   {result.LastError}",
            ScanPhase.Paused=>"Skanningen är pausad.",
            ScanPhase.Cancelled=>"Skanningen avbröts.",
            _=>"Skanning: "+detail
        });
    }

    /// <summary>Puts a folder first in the background queue and preempts a scan of another folder.</summary>
    public void Queue(string path,bool recursive,bool force)
    {
        if(state.ScanPaused || closing || (!force && !state.BackgroundScan))return;
        var existing=folderJobs.FirstOrDefault(j=>StringComparer.OrdinalIgnoreCase.Equals(j.Path,path));
        if(existing!=null)folderJobs.Remove(existing);
        var job=existing!=null && existing.Recursive==recursive && !force ? existing : new FolderJob(path,recursive);
        folderJobs.Insert(0,job);
        if(folderJobs.Count>MaxFolderJobs)folderJobs.RemoveAt(MaxFolderJobs);
        if(Running && job!=activeFolder){
            deferCurrentFull=manualScan && !restartManual;
            scanPass?.Cancel();
        }
    }

    /// <summary>Drops queued folders when background scanning is turned off; a manual pass keeps running.</summary>
    public void StopBackground()
    {
        folderJobs.Clear();
        if(Running && !manualScan && !restartManual)scanPass?.Cancel();
    }

    /// <summary>The scan command: start, pause with a saved checkpoint, or resume a paused pass.</summary>
    public void Toggle()
    {
        if(hooks.Busy())return;
        if(state.ScanPaused){
            if(Running)return;
            var saved=File.Exists(CheckpointPath)?JsonSerializer.Deserialize<ScanCheckpoint>(File.ReadAllText(CheckpointPath)):null;
            if(saved is {Folder:null}){
                var known=saved.Pending.Concat(saved.Visited).ToHashSet(StringComparer.OrdinalIgnoreCase);
                saved=saved with {Pending=saved.Pending.Concat(db.Paths("roots").Where(r=>!known.Contains(r))).ToArray()};
            }
            ClearPause(); resumeCheckpoint=saved;
            Start(true,true); return;
        }
        if(Running){
            saveInterruptedPass=true; state.ScanPaused=true; state.Save(settingsPath);
            restart=restartManual=false; scanPass?.Cancel(); Changed?.Invoke(); return;
        }
        Start(true,true);
    }

    public void ClearPause()
    {
        saveInterruptedPass=false; resumeCheckpoint=null;
        if(state.ScanPaused){state.ScanPaused=false; state.Save(settingsPath);}
        File.Delete(CheckpointPath);
        Changed?.Invoke();
    }

    /// <summary>Stops the running pass before a write and waits for it; queued work can be dropped too.</summary>
    public async Task Interrupt(bool clearQueue)
    {
        if(clearQueue){folderJobs.Clear(); deferredFull=null; deferCurrentFull=false;}
        restart=restartManual=false;
        scanPass?.Cancel();
        if(activePass!=null)
            try { await activePass; } catch(OperationCanceledException) { }
    }

    /// <summary>Starts the next queued folder, a deferred full pass, or a manual pass.</summary>
    public async void Start(bool priority,bool manual=false)
    {
        if(state.ScanPaused || closing || hooks.Busy())return;
        if(Running){
            if(priority && manual){restart=true; restartManual=true; scanPass?.Cancel();}
            return;
        }
        if(!manual && hooks.RowsPending())return;
        var job=manual ? null : folderJobs.FirstOrDefault();
        var checkpoint=resumeCheckpoint;
        if(!manual && job==null && deferredFull==null)return;
        if(!manual && job==null){checkpoint=deferredFull; deferredFull=null; manual=true;}
        else if(manual)resumeCheckpoint=null;
        else checkpoint=job!.Checkpoint;
        ScanCheckpoint? interrupted=null;
        activeFolder=job;
        var changedPaths=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        bool foldersChanged=false;
        manualScan=manual;
        Running=true; Changed?.Invoke(); scanPass=CancellationTokenSource.CreateLinkedTokenSource(stop.Token); var token=scanPass.Token;
        SetStatus(ScanPhase.Starting);
        try
        {
            var dir=job?.Path ?? hooks.Folder(); var last=Environment.TickCount64; long lastFlush=last;
            IProgress<(string[] Paths,bool Folders)> committed=new Progress<(string[] Paths,bool Folders)>(delta=>Commit(delta.Paths,delta.Folders));
            IProgress<string> progress=new Progress<string>(p=>{ if(!closing && !token.IsCancellationRequested)SetStatus(ScanPhase.Progress,p); });
            void Collect(List<string> paths,bool folders)
            {
                changedPaths.UnionWith(paths);
                foldersChanged|=folders;
                if(Environment.TickCount64-lastFlush<1500)return;
                committed.Report((changedPaths.ToArray(),foldersChanged));
                changedPaths.Clear();
                foldersChanged=false;
                lastFlush=Environment.TickCount64;
            }
            var result=await (activePass=Task.Run(()=>scanner.Run(dir,token,p=>{
                if(Environment.TickCount64-last<1800)return;
                last=Environment.TickCount64;
                if(!token.IsCancellationRequested)progress.Report(p);
            },Collect,checkpoint,cp=>{interrupted=cp; SaveInterruptedPass(cp);},job?.Path,job?.Recursive ?? true)));
            if(!closing)SetStatus(hooks.LibraryEmpty()?ScanPhase.Empty:ScanPhase.Completed,result:result);
        }
        catch(OperationCanceledException){ if(!closing && !restart)SetStatus(state.ScanPaused?ScanPhase.Paused:ScanPhase.Cancelled); }
        catch(Exception ex){ if(!closing)SetStatus(ScanPhase.Failed,ex.Message); }
        finally
        {
            if(job!=null){
                if(interrupted!=null && !state.ScanPaused)job.Checkpoint=interrupted;
                else folderJobs.Remove(job);
            } else if(interrupted!=null && deferCurrentFull && !state.ScanPaused)deferredFull=interrupted;
            deferCurrentFull=false;
            activeFolder=null;
            Running=false; scanPass.Dispose(); scanPass=null;
            if(!closing)
            {
                Changed?.Invoke();
                Commit(changedPaths,foldersChanged);
                bool again=restart, explicitScan=restartManual;
                restart=restartManual=false;
                Start(false,again && explicitScan);
            }
        }
    }

    void Commit(IReadOnlyCollection<string> paths,bool foldersChanged)
    {
        if(!closing && (paths.Count>0 || foldersChanged))Committed?.Invoke(paths,foldersChanged);
    }

    void SaveInterruptedPass(ScanCheckpoint checkpoint)
    {
        if(!saveInterruptedPass)return;
        File.WriteAllText(CheckpointPath+".tmp",JsonSerializer.Serialize(checkpoint));
        File.Move(CheckpointPath+".tmp",CheckpointPath,true);
    }

    /// <summary>Cancels scanning for shutdown; a paused pass is awaited so its checkpoint is saved.</summary>
    public void Close()
    {
        closing=true; stop.Cancel();
        if(state.ScanPaused && activePass!=null)
            try { activePass.GetAwaiter().GetResult(); } catch(OperationCanceledException) { }
    }

    public void Dispose()=>stop.Dispose();
}
