using MyLibrary.Data;

namespace MyLibrary.UI;

public partial class Desk
{
    readonly System.Windows.Forms.Timer hold = new() { Interval = 600 };
    DataGridViewCell? pressed;
    Point pressOrigin;
    sealed class CellInputBox : TextBox
    {
        internal Action<Keys>? Command;
        protected override bool ProcessCmdKey(ref Message msg,Keys keys)
        {
            if (keys is Keys.Enter or Keys.Escape or Keys.Tab) { Command?.Invoke(keys); return true; }
            if (keys == (Keys.Control | Keys.C)) { Copy(); return true; }
            if (keys == Keys.F2) return true;
            return base.ProcessCmdKey(ref msg,keys);
        }
    }

    sealed class LibraryGrid : DataGridView
    {
        internal Func<Keys,bool>? ListCommand;
        internal Action<MouseEventArgs>? BeforeMouseDown;
        DataGridViewRow? selectionAnchor;
        bool handledSelection;
        protected override void OnMouseDown(MouseEventArgs e)
        {
            BeforeMouseDown?.Invoke(e);
            handledSelection=false;
            var hit=HitTest(e.X,e.Y);
            if(e.Button==MouseButtons.Left && hit.RowIndex>=0 && hit.ColumnIndex>=0){
                var row=Rows[hit.RowIndex];
                var modifiers=ModifierKeys;
                if((modifiers & (Keys.Control|Keys.Shift))!=0){
                    bool range=modifiers.HasFlag(Keys.Shift), additive=modifiers.HasFlag(Keys.Control);
                    var anchor=selectionAnchor?.DataGridView==this ? selectionAnchor : CurrentRow ?? row;
                    bool toggleOn=!row.Selected;
                    var previous=additive ? SelectedRows.Cast<DataGridViewRow>().ToArray() : [];
                    Focus();CurrentCell=row.Cells[hit.ColumnIndex];ClearSelection();
                    foreach(var old in previous)old.Selected=true;
                    if(range){
                        for(int i=Math.Min(anchor.Index,row.Index);i<=Math.Max(anchor.Index,row.Index);i++)Rows[i].Selected=true;
                        selectionAnchor=anchor;
                    }else{row.Selected=toggleOn;selectionAnchor=row;}
                    handledSelection=true;
                    return;
                }
                selectionAnchor=row;
            }
            base.OnMouseDown(e);
        }
        protected override void OnMouseUp(MouseEventArgs e)
        {
            if(handledSelection && e.Button==MouseButtons.Left){handledSelection=false;return;}
            base.OnMouseUp(e);
        }
        protected override bool ProcessCmdKey(ref Message msg, Keys keys) =>
            (Focused && ListCommand?.Invoke(keys) == true) || base.ProcessCmdKey(ref msg,keys);
    }

    sealed record CellAddress(string Path,string Field);
    CellAddress? pendingEditor;
    string? pendingText;

    void EditAt(CellAddress address, string? draft = null)
    {
        if (closing || writing || renaming || grid.Columns[address.Field] is not { Visible:true } column ||
            !Library.Editable(column.Name,address.Path)) return;
        foreach (DataGridViewRow row in grid.Rows)
        {
            if (!StringComparer.OrdinalIgnoreCase.Equals(FilePath(row),address.Path)) continue;
            var cell=row.Cells[column.Index];
            grid.CurrentCell=cell;
            OpenCellEditor(cell);
            if (draft != null && cellInput != null) { cellInput.Text=draft; cellInput.SelectAll(); }
            return;
        }
    }

    CellAddress? NextCell(DataGridViewCell cell)
    {
        if(cell.OwningColumn is not {} current)return null;
        var columns=grid.Columns.Cast<DataGridViewColumn>().Where(c=>c.Visible).OrderBy(c=>c.DisplayIndex).ToArray();
        for(int r=cell.RowIndex;r<grid.Rows.Count;r++){
            var path=FilePath(grid.Rows[r]);
            foreach(var col in columns)
                if((r!=cell.RowIndex || col.DisplayIndex>current.DisplayIndex) && Library.Editable(col.Name,path))
                    return new(path,col.Name);
        }
        return null;
    }

    bool ListCommand(Keys key)
    {
        if (cellInput!=null || key is not (Keys.Enter or Keys.F2 or (Keys.Control | Keys.C))) return false;
        if (writing || renaming || grid.CurrentCell is not {} cell) return true;
        TryCommand(()=>{
            if(key==Keys.Enter && IsMissingLink(cell.OwningRow!) && CollectionId(tree.SelectedNode) is long id){OpenLinkRepair(id,FilePath(cell.OwningRow!));return;}
            if (key==(Keys.Control|Keys.C) && !grid.SelectedRows.Cast<DataGridViewRow>().Any(IsMissingLink)) CopyFiles(grid.SelectedRows.Cast<DataGridViewRow>().Select(FilePath).ToArray());
            else if (key==Keys.F2 && cell.OwningColumn is {} col && Library.Editable(col.Name,FilePath(grid.Rows[cell.RowIndex]))) OpenCellEditor(cell);
            else if (key==Keys.Enter && grid.SelectedRows.Count==1) OpenFile(FilePath(grid.SelectedRows[0]));
        });
        return true;
    }

    readonly Dictionary<string,System.Data.DataRow> movedRows = new(StringComparer.OrdinalIgnoreCase);
    int folderGeneration;
    void ReloadFolderView() { folderGeneration++; pendingEditor=null; bool moved=movedRows.Count>0; movedRows.Clear(); if(moved)BuildTree(); Schedule(); }

    void IncludeMovedRows(System.Data.DataTable rows)
    {
        if(movedRows.Count==0)return;
        var present=rows.Rows.Cast<System.Data.DataRow>().Select(r=>(string)r["Sökväg"]).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach(var entry in movedRows) if(!present.Contains(entry.Key)) rows.ImportRow(entry.Value);
    }
    TextBox? cellInput;
    CellChange? lastChange;
    bool writing;
    string? restorePath, restoreField;

    void InstallCellEditor()
    {
        grid.ListCommand=ListCommand;
        tree.NodeMouseClick += (_,e) => { if (e.Button==MouseButtons.Left && movedRows.Count>0) ReloadFolderView(); };
        grid.CellMouseDown += (_, e) => {
            StopHold();
            if (writing || renaming || e.Button != MouseButtons.Left || e.Clicks != 1 || e.RowIndex < 0 || e.ColumnIndex < 0) return;
            var cell = grid.Rows[e.RowIndex].Cells[e.ColumnIndex];
            if (ModifierKeys!=Keys.None || grid.SelectedRows.Count>1 || dragTracks.Length>1 ||
                !Library.Editable(grid.Columns[e.ColumnIndex].Name,FilePath(grid.Rows[e.RowIndex]))) return;
            pressed = cell;
            pressOrigin = grid.PointToClient(Cursor.Position);
            hold.Start();
        };
        grid.MouseUp += (_, _) => StopHold();
        grid.MouseLeave += (_, _) => StopHold();
        grid.MouseMove += (_, e) => {
            var tolerance = SystemInformation.DragSize;
            if (Math.Abs(e.X-pressOrigin.X)>tolerance.Width/2 || Math.Abs(e.Y-pressOrigin.Y)>tolerance.Height/2) StopHold();
        };
        grid.Scroll += (_, _) => { StopHold(); CloseCellEditor(); };
        Deactivate += (_, _) => { StopHold(); CloseCellEditor(); };
        hold.Tick += (_, _) => {
            var cell = pressed;
            StopHold();
            if (cell?.DataGridView == grid && cell.RowIndex >= 0 && cell == grid.CurrentCell) OpenCellEditor(cell);
        };
        Disposed += (_, _) => { hold.Dispose(); lastChange?.Dispose(); };
    }

    void StopHold() { hold.Stop(); pressed = null; }

    void OpenCellEditor(DataGridViewCell cell)
    {
        CloseCellEditor();
        if (cell.OwningRow is not {} row || cell.OwningColumn is not {} column) return;
        if(IsMissingLink(row))return;
        string path = FilePath(row);
        string field = column.Name;
        string before = field=="Sökväg" ? Path.GetDirectoryName(path)! : Convert.ToString(cell.Value) ?? "";
        var bounds = grid.GetCellDisplayRectangle(cell.ColumnIndex,cell.RowIndex,true);
        var input = new CellInputBox { Bounds = bounds, AutoSize = false, Text = before, Font = grid.Font,
            BackColor = Palette.Surface, ForeColor = Palette.Text, BorderStyle = BorderStyle.FixedSingle };
        cellInput = input;
        grid.Controls.Add(input);
        input.BringToFront();
        input.Focus();
        input.Select(0, field == "Filnamn" ? Path.GetFileNameWithoutExtension(before).Length : before.Length);
        input.Leave += (_, _) => CloseCellEditor();
        input.Command = key => {
            var next = key==Keys.Tab ? NextCell(cell) : null;
            string value = input.Text;
            CloseCellEditor();
            grid.Focus();
            if (key == Keys.Escape) return;
            if (before != value) ApplyCellChange(path,field,before,value,false,next);
            else if (next != null) EditAt(next);
        };
    }

    void CloseCellEditor()
    {
        if (cellInput == null) return;
        var input = cellInput;
        cellInput = null;
        input.Dispose();
        if (!closing) Schedule();
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if(keyData==Keys.F5 && cellInput==null) { BuildTree(); ReloadFolderView(); QueueSelectedFolder(true); return true; }
        if (keyData == (Keys.Control | Keys.Z) && grid.Focused && cellInput==null && lastChange is {} change)
        {
            CloseCellEditor();
            ApplyCellChange(change.Path,change.Field,change.After,change.Before,true);
            return true;
        }
        return base.ProcessCmdKey(ref msg,keyData);
    }

    async void ApplyCellChange(string path,string field,string before,string value,bool undo,CellAddress? next=null)
    {
        if (writing || renaming || closing) return;
        int generation = folderGeneration;
        System.Data.DataRow? snapshot=null;
        if(field=="Sökväg" || movedRows.ContainsKey(path))
        {
            var current=grid.Rows.Cast<DataGridViewRow>().FirstOrDefault(r=>string.Equals(FilePath(r),path,StringComparison.OrdinalIgnoreCase));
            if(current?.DataBoundItem is System.Data.DataRowView bound){
                var table=bound.Row.Table.Clone();
                snapshot=table.Rows.Add(bound.Row.ItemArray);
            }
        }
        writing = true;
        try
        {
            restart = false;
            scanPass?.Cancel();
            if (activePass != null) {
                try { await activePass; } catch (OperationCanceledException) { }
            }
            var previous = lastChange;
            if (undo && previous != null)
            {
                restorePath = await Task.Run(() => db.UndoCell(previous));
                lastChange = null;
            }
            else
            {
                var change = await Task.Run(() => db.EditCell(path,field,before,value));
                lastChange = change;
                restorePath = change.Path;
            }
            if(snapshot!=null && generation==folderGeneration)
            {
                movedRows.Remove(path);
                snapshot["Sökväg"]=restorePath;
                snapshot["Filnamn"]=Path.GetFileName(restorePath);
                if(field is not ("Sökväg" or "Filnamn"))snapshot[field]=undo ? value : lastChange!.After;
                movedRows[restorePath!]=snapshot;
            }
            if (next!=null && generation==folderGeneration && grid.Focused)
                pendingEditor = StringComparer.OrdinalIgnoreCase.Equals(path,next.Path) ? next with { Path=restorePath! } : next;
            pendingText=null;
            restoreField = field;
            previous?.Dispose();
            status.Text = undo ? $"Ångrade ändringen i {field}." : $"Sparade {field}. Ctrl+Z ångrar.";
        }
        catch (Exception ex)
        {
            MessageBox.Show(this,ex.Message,undo ? "Ångra" : "Redigera cell",MessageBoxButtons.OK,MessageBoxIcon.Warning);
            if (next!=null && generation==folderGeneration) { pendingEditor=new(path,field); pendingText=value; }
        }
        finally { writing = false; revision++; refresh.Stop(); await LoadRows(); }
    }

    void RestoreEditedCell()
    {
        if (pendingEditor is {} target)
        {
            pendingEditor=null;
            if (grid.Focused) EditAt(target,pendingText);
            pendingText=null;
        }
        if (restorePath == null) return;
        if (cellInput != null) { restorePath=restoreField=null; return; }
        foreach (DataGridViewRow row in grid.Rows)
        {
            if (!string.Equals(FilePath(row),restorePath,StringComparison.OrdinalIgnoreCase)) continue;
            if (restoreField != null && grid.Columns[restoreField] is { Visible:true }) grid.CurrentCell = row.Cells[restoreField];
            break;
        }
        restorePath = restoreField = null;
    }
}

