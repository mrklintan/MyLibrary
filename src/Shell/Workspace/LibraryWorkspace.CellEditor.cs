using System.Data;
using MyLibrary.Data;
using MyLibrary.Undo;
using SW = System.Windows;
using WInput = System.Windows.Input;
using WControls = System.Windows.Controls;

namespace MyLibrary.Shell.Workspace;

partial class LibraryWorkspace
{
    readonly SW.Threading.DispatcherTimer hold = new() { Interval = TimeSpan.FromMilliseconds(600) };
    CellAddress? pressed;
    SW.Point pressOrigin;
    sealed record CellAddress(string Path,string Field);
    CellAddress? pendingEditor;
    string? pendingText;
    string? editDraft;

    static string FilePath(DataRowView row) => (string)row["Sökväg"];
    static bool IsMissingLink(DataRowView row) => Equals(row["Läsfel"],"Död länk");
    DataRowView? FindRow(string path) => list.Rows.FirstOrDefault(r=>string.Equals(FilePath(r),path,StringComparison.OrdinalIgnoreCase));
    bool Editable(DataRowView row,string field) => list.Column(field) is {Visibility:SW.Visibility.Visible} && !IsMissingLink(row) && Library.Editable(field,FilePath(row));

    void EditAt(CellAddress address, string? draft = null)
    {
        if (closing || writing || renaming || FindRow(address.Path) is not {} row || !Editable(row,address.Field)) return;
        CloseCellEditor();
        editDraft=draft;
        list.BeginEdit(row,address.Field);
        editDraft=null;
    }

    CellAddress? NextCell(string path,string field)
    {
        var columns=list.VisibleColumns.Select(Tracks.LibraryList.Name).ToArray();
        bool after=false;
        foreach(var row in list.Rows){
            bool current=string.Equals(FilePath(row),path,StringComparison.OrdinalIgnoreCase);
            if(!after && !current)continue;
            foreach(var name in current && !after ? columns.SkipWhile(c=>c!=field).Skip(1) : columns)
                if(Editable(row,name))return new(FilePath(row),name);
            after=true;
        }
        return null;
    }

    void ToggleSelectedTrack()
    {
        if(list.CurrentRow is not {} row || !list.List.SelectedItems.Contains(row) || IsMissingLink(row)){player.Toggle();return;}
        string path=FilePath(row);
        if(string.Equals(player.Track,path,StringComparison.OrdinalIgnoreCase))player.Toggle();
        else {player.LoadTrack(path);player.StartAt(0);}
    }
    // List keys run the list commands; the cell editor handles its own keys before they reach the list.
    void OnListKey(object sender,WInput.KeyEventArgs e)
    {
        if(cellInput!=null || e.OriginalSource is WControls.TextBox)return;
        var key=e.Key==WInput.Key.System ? e.SystemKey : e.Key;
        var modifiers=WInput.Keyboard.Modifiers;
        var model=ListCommands;
        if(modifiers==WInput.ModifierKeys.None && key==WInput.Key.Space){e.Handled=Tracks.LibraryListViewModel.Execute(model.TogglePlaybackCommand);return;}
        if(modifiers==WInput.ModifierKeys.None && key==WInput.Key.F5){e.Handled=true;model.RefreshCommand.Execute(null);return;}
        bool copy=modifiers==WInput.ModifierKeys.Control && key==WInput.Key.C;
        bool delete=modifiers==WInput.ModifierKeys.None && key==WInput.Key.Delete;
        if(!copy && !delete && (modifiers!=WInput.ModifierKeys.None || key is not (WInput.Key.Enter or WInput.Key.F2)))return;
        e.Handled=true;
        if(writing || renaming || list.CurrentRow is not {} row || list.CurrentField is not {} field)return;
        model.Target=Target(row,field);
        if(copy)Tracks.LibraryListViewModel.Execute(model.CopyCommand);
        else if(delete)Tracks.LibraryListViewModel.Execute(model.DeleteCommand);
        else if(key==WInput.Key.F2)Tracks.LibraryListViewModel.Execute(model.EditCommand);
        else model.Activate();
    }
    readonly Dictionary<string,DataRow> movedRows = new(StringComparer.OrdinalIgnoreCase);
    int folderGeneration;
    void ReloadFolderView() { folderGeneration++; pendingEditor=null; bool moved=movedRows.Count>0; movedRows.Clear(); if(moved)BuildTree(); Schedule(); }

    void IncludeMovedRows(DataTable rows)
    {
        if(movedRows.Count==0)return;
        var present=rows.Rows.Cast<DataRow>().Select(r=>(string)r["Sökväg"]).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach(var entry in movedRows) if(!present.Contains(entry.Key)) rows.ImportRow(entry.Value);
    }

    void KeepMovedRow(DataRow snapshot,string path)
    {
        snapshot["Sökväg"]=path;
        snapshot["Filnamn"]=Path.GetFileName(path);
        movedRows[path]=snapshot;
    }

    // An undone or redone move takes a kept row along to the file's new path.
    void RebaseMovedRow(string from,string to)
    {
        if(movedRows.Remove(from,out var snapshot))KeepMovedRow(snapshot,to);
    }
    WControls.TextBox? cellInput;
    bool writing;
    string? restorePath, restoreField;

    void InstallCellEditor()
    {
        var grid=list.List;
        grid.PreviewKeyDown+=OnListKey;
        list.EditorOpened+=OpenCellEditor;
        // Runs after the DataGrid has updated the selection.
        grid.AddHandler(SW.UIElement.MouseLeftButtonDownEvent,new WInput.MouseButtonEventHandler((_,e)=>{
            StopHold();
            if (writing || renaming || e.ClickCount != 1 || WInput.Keyboard.Modifiers!=WInput.ModifierKeys.None ||
                Tracks.LibraryList.CellAt(e.OriginalSource) is not var (row,column)) return;
            string field=Tracks.LibraryList.Name(column);
            if (list.SelectedRows.Length>1 || dragTracks.Length>1 || !Editable(row,field)) return;
            pressed = new(FilePath(row),field);
            pressOrigin = e.GetPosition(grid);
            hold.Start();
        }),true);
        grid.PreviewMouseLeftButtonUp += (_, _) => StopHold();
        grid.MouseLeave += (_, _) => StopHold();
        grid.PreviewMouseMove += (_, e) => {
            var at=e.GetPosition(grid);
            if (Math.Abs(at.X-pressOrigin.X)>SW.SystemParameters.MinimumHorizontalDragDistance/2 ||
                Math.Abs(at.Y-pressOrigin.Y)>SW.SystemParameters.MinimumVerticalDragDistance/2) StopHold();
        };
        grid.AddHandler(WControls.ScrollViewer.ScrollChangedEvent,new WControls.ScrollChangedEventHandler((_,e)=>{
            if (e.VerticalChange==0 && e.HorizontalChange==0) return;
            StopHold(); CloseCellEditor();
        }));
        hold.Tick += (_, _) => {
            var cell = pressed;
            StopHold();
            if (cell != null && list.CurrentRow is {} row && string.Equals(FilePath(row),cell.Path,StringComparison.OrdinalIgnoreCase) &&
                list.CurrentField==cell.Field) EditAt(cell);
        };
    }

    void StopHold() { hold.Stop(); pressed = null; }

    void OpenCellEditor(WControls.TextBox input,DataRowView row,string field)
    {
        string path = FilePath(row);
        string before = field=="Sökväg" ? Path.GetDirectoryName(path)! : Convert.ToString(row[field]) ?? "";
        string? draft = editDraft;
        cellInput = input;
        input.Text = draft ?? before;
        SW.Automation.AutomationProperties.SetName(input,field);
        input.Dispatcher.BeginInvoke(()=>{
            if (cellInput != input) return;
            input.Focus();
            if (draft != null) input.SelectAll();
            else input.Select(0, field == "Filnamn" ? Path.GetFileNameWithoutExtension(before).Length : before.Length);
        },SW.Threading.DispatcherPriority.Input);
        input.LostKeyboardFocus += (_, _) => { if (cellInput == input) CloseCellEditor(); };
        input.PreviewKeyDown += (_, e) => {
            if (cellInput != input) return;
            var modifiers=WInput.Keyboard.Modifiers;
            if (e.Key == WInput.Key.F2) { e.Handled = true; return; }
            if (e.Key is not (WInput.Key.Enter or WInput.Key.Tab or WInput.Key.Escape)) return;
            e.Handled = true;
            bool accept = modifiers==WInput.ModifierKeys.None && e.Key != WInput.Key.Escape;
            var next = accept && e.Key==WInput.Key.Tab ? NextCell(path,field) : null;
            string value = input.Text;
            CloseCellEditor();
            list.List.Focus();
            if (!accept) return;
            if (before != value) ApplyCellChange(path,field,before,value,next);
            else if (next != null) EditAt(next);
        };
    }

    void CloseCellEditor()
    {
        if (cellInput == null) return;
        cellInput = null;
        list.CancelEdit();
        if (!closing) Schedule();
    }

    async void ApplyCellChange(string path,string field,string before,string value,CellAddress? next=null)
    {
        if (writing || renaming || closing) return;
        int generation = folderGeneration;
        DataRow? snapshot=null;
        if((field=="Sökväg" || movedRows.ContainsKey(path)) && FindRow(path) is {} bound)
        {
            var table=bound.Row.Table.Clone();
            snapshot=table.Rows.Add(bound.Row.ItemArray);
        }
        writing = true;
        try
        {
            await Scan.Interrupt(false);
            var change = await Task.Run(() => db.EditCell(path,field,before,value));
            restorePath = change.Path;
            var item = UndoItem.From(path,change);
            Record(item.Kind,CellTitle(item),[item]);
            if(snapshot!=null && generation==folderGeneration)
            {
                movedRows.Remove(path);
                if(field is not ("Sökväg" or "Filnamn"))snapshot[field]=change.After;
                KeepMovedRow(snapshot,restorePath);
            }
            if (next!=null && generation==folderGeneration && list.List.IsKeyboardFocusWithin)
                pendingEditor = StringComparer.OrdinalIgnoreCase.Equals(path,next.Path) ? next with { Path=restorePath } : next;
            pendingText=null;
            restoreField = field;
            SetStatus($"Sparade {field}. Ctrl+Z ångrar.");
        }
        catch (Exception ex)
        {
            ShowMessage(ex.Message,"Redigera cell");
            if (next!=null && generation==folderGeneration) { pendingEditor=new(path,field); pendingText=value; }
        }
        finally { writing = false; revision++; refresh.Stop(); await LoadRows(); }
    }

    void RestoreEditedCell()
    {
        if (pendingEditor is {} target)
        {
            pendingEditor=null;
            if (list.List.IsKeyboardFocusWithin) EditAt(target,pendingText);
            pendingText=null;
        }
        if (restorePath == null) return;
        if (cellInput == null && FindRow(restorePath) is {} row && restoreField != null &&
            list.Column(restoreField) is {Visibility:SW.Visibility.Visible})
            list.SetCurrent(row,restoreField,!list.List.SelectedItems.Contains(row));
        restorePath = restoreField = null;
    }
}