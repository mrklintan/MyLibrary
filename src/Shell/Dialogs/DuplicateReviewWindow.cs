using System.Data;
using MyLibrary.App;
using MyLibrary.Data;
using MyLibrary.Shell.Navigation;
using MyLibrary.Shell.Settings;
using MyLibrary.Shell.Theme;
using MyLibrary.Shell.Tracks;
using MyLibrary.Shell.Workspace;
using SW = System.Windows;
using Controls = System.Windows.Controls;
using Input = System.Windows.Input;
using WData = System.Windows.Data;
using Ui = Wpf.Ui.Controls;

namespace MyLibrary.Shell.Dialogs;

// Reviews one saved duplicate search: marks copies to remove and moves them to the recycle bin.
internal sealed class DuplicateReviewWindow : Ui.FluentWindow
{
    const string Marked="● Markerad";
    static readonly string[] First=["Markering","Filnamn","Artist","Titel","Album","Storlek","Längd","Ändrad","Sökväg"];

    readonly ILibrary db;
    readonly long view;
    readonly long group;
    readonly App.Settings state;
    readonly string settingsPath;
    readonly bool dark;
    readonly Action<string> open;
    readonly Action<IReadOnlyList<Library.DuplicateFile>> recycled;
    readonly HashSet<string> savedMarks;
    readonly Controls.TextBox path=new(){IsReadOnly=true,Margin=new SW.Thickness(0,8,0,0)};
    readonly Controls.TextBlock total=new(){VerticalAlignment=SW.VerticalAlignment.Center,Margin=new SW.Thickness(0,8,0,0)};
    readonly Ui.Button listen=DialogFrame.Secondary("Lyssna");
    readonly Ui.Button search=DialogFrame.Secondary("Sök och markera…");
    readonly Ui.Button undo=DialogFrame.Secondary("Ångra markering");
    readonly Ui.Button recycle=DialogFrame.Secondary("Till papperskorgen…");
    DataTable rows=new();

    internal LibraryList Files {get;}=new();
    internal DuplicateMarks Marks {get;}
    DataRowView? Selected=>Files.List.SelectedItem as DataRowView;
    static string FileOf(DataRowView row)=>(string)row["Sökväg"];

    DuplicateReviewWindow(ILibrary db,long view,long group,App.Settings state,string settingsPath,bool dark,Action<string> open,Action<IReadOnlyList<Library.DuplicateFile>> recycled)
    {
        this.db=db;this.view=view;this.group=group;this.state=state;this.settingsPath=settingsPath;this.dark=dark;this.open=open;this.recycled=recycled;
        Title="Granska dubletter";
        Width=1040;Height=530;MinWidth=540;MinHeight=300;
        if(!state.DuplicateBounds.IsEmpty)WindowLayout.Restore(this,state.DuplicateBounds,null,state.DuplicateMaximized);
        savedMarks=db.ReviewMarks(view).ToHashSet(StringComparer.OrdinalIgnoreCase);
        Marks=new DuplicateMarks(savedMarks);

        var grid=Files.List;
        grid.SelectionMode=Controls.DataGridSelectionMode.Single;
        // Single selection disables the select-all corner, whose disabled template shows a stray arrow.
        grid.Resources[new SW.ComponentResourceKey(typeof(Controls.DataGrid),"DataGridSelectAllButtonStyle")]=new SW.Style(typeof(Controls.Button)){Setters={new SW.Setter(TemplateProperty,new Controls.ControlTemplate(typeof(Controls.Button))),new SW.Setter(FocusableProperty,false)}};
        grid.CanUserSortColumns=true;
        Controls.VirtualizingPanel.SetIsVirtualizingWhenGrouping(grid,true);
        grid.GroupStyle.Add(new Controls.GroupStyle{HeaderTemplate=GroupHeader()});
        grid.Sorting+=(_,e)=>{e.Handled=true;SortBy(LibraryList.Name(e.Column),e.Column.SortDirection==System.ComponentModel.ListSortDirection.Ascending);};
        grid.SelectionChanged+=(_,_)=>UpdateActions();
        grid.PreviewKeyDown+=OnKey;
        grid.MouseDoubleClick+=(_,e)=>{if(LibraryList.CellAt(e.OriginalSource)!=null)Listen();};
        grid.ContextMenu=new Controls.ContextMenu();
        grid.ContextMenuOpening+=OnMenu;
        Files.Loaded+=(_,_)=>MarkRows();

        listen.Click+=(_,_)=>Listen();
        search.Click+=(_,_)=>Search(true);
        undo.Click+=(_,_)=>Undo();
        recycle.Click+=(_,_)=>Recycle();
        var footer=new Controls.DockPanel();
        Controls.DockPanel.SetDock(path,Controls.Dock.Top);
        footer.Children.Add(path);footer.Children.Add(total);
        SW.Automation.AutomationProperties.SetName(path,"Sökväg");
        SW.Automation.AutomationProperties.SetLiveSetting(total,SW.Automation.AutomationLiveSetting.Polite);
        var body=new Controls.DockPanel();
        Controls.DockPanel.SetDock(footer,Controls.Dock.Bottom);
        body.Children.Add(footer);body.Children.Add(Files);
        DialogFrame.Compose(this,body,true,listen,search,undo,recycle,DialogFrame.Secondary("Stäng",true)).ShowMaximize=true;

        Load(false);
        SourceInitialized+=(_,_)=>ApplyColumns();
        ContentRendered+=(_,_)=>SelectStart();
        Closing+=OnClosing;
    }

    static SW.DataTemplate GroupHeader()
    {
        var text=new SW.FrameworkElementFactory(typeof(Controls.TextBlock));
        var label=new WData.MultiBinding{StringFormat="Grupp {0}   ·   {1} filer"};
        label.Bindings.Add(new WData.Binding("Name"));label.Bindings.Add(new WData.Binding("ItemCount"));
        text.SetBinding(Controls.TextBlock.TextProperty,label);
        text.SetValue(Controls.TextBlock.FontWeightProperty,SW.FontWeights.SemiBold);
        text.SetValue(SW.FrameworkElement.MarginProperty,new SW.Thickness(8,10,0,4));
        return new SW.DataTemplate{VisualTree=text};
    }

    // Marked copies keep a red row, also while selected, like the critical colour in the folder list.
    void MarkRows()
    {
        var grid=Files.List;
        var style=new SW.Style(typeof(Controls.DataGridRow),grid.RowStyle);
        var marked=new SW.DataTrigger{Binding=new WData.Binding("[Markering]"),Value=Marked};
        marked.Setters.Add(new SW.Setter(Controls.Control.BackgroundProperty,new SW.DynamicResourceExtension("SystemFillColorCriticalBackgroundBrush")));
        style.Triggers.Add(marked);
        grid.RowStyle=style;
    }

    void Load(bool refresh)
    {
        double scale=SW.Media.VisualTreeHelper.GetDpi(this).DpiScaleX;
        var layout=refresh?Files.CaptureLayout(scale):null;
        var sort=Files.SortState;
        rows=db.Query(Library.BuildQuery("",true,[],viewId:view,groups:true,fileDetails:true));
        foreach(var single in rows.AsEnumerable().GroupBy(r=>r.Field<long>("Dublettgrupp")).Where(g=>g.Count()==1).Select(g=>g.First()).ToList())
            rows.Rows.Remove(single);
        rows.Columns.Add("Markering",typeof(string)).SetOrdinal(0);
        rows.AcceptChanges();
        Files.Bind(rows);
        Files.List.Items.GroupDescriptions.Add(new WData.PropertyGroupDescription("Dublettgrupp"));
        if(layout!=null)Files.ApplyLayout(layout,scale);
        if(sort is var (name,descending))SortBy(name,descending);
        Marks.Reconcile(rows.AsEnumerable().Select(r=>(string)r["Sökväg"]));
        PaintMarks();
    }

    // Saved widths are physical pixels, like the WinForms review, so settings.json stays compatible.
    void ApplyColumns()
    {
        double scale=SW.Media.VisualTreeHelper.GetDpi(this).DpiScaleX;
        var names=First.Concat(Files.List.Columns.Select(LibraryList.Name)).Distinct().Where(n=>Files.Column(n)!=null).ToList();
        var layout=names.Select((name,index)=>new ColumnState(name,(int)Math.Round(scale*(name switch{
            "Filnamn"=>210,"Sökväg"=>420,"Titel"=>170,"Artist" or "Album" or "Ändrad"=>135,_=>95})),index)).ToList();
        foreach(var saved in state.DuplicateColumns){
            string name=saved.Name=="Byte"?"Storlek":saved.Name;
            int index=layout.FindIndex(c=>c.Name==name);
            if(index>=0)layout[index]=new(name,Math.Max(25,saved.Width),saved.Position,saved.Hidden);
        }
        Files.ApplyLayout(layout,scale);
    }

    void SortBy(string name,bool descending)
    {
        if(Files.Column(name) is not {} column)return;
        var direction=descending?System.ComponentModel.ListSortDirection.Descending:System.ComponentModel.ListSortDirection.Ascending;
        var items=Files.List.Items;
        foreach(var other in Files.List.Columns)other.SortDirection=null;
        items.SortDescriptions.Clear();
        items.SortDescriptions.Add(new("Dublettgrupp",System.ComponentModel.ListSortDirection.Ascending));
        items.SortDescriptions.Add(new(column.SortMemberPath,direction));
        column.SortDirection=direction;
    }

    void SelectStart()
    {
        var start=Files.Rows.FirstOrDefault(r=>(long)r["Dublettgrupp"]==group)??Files.Rows.FirstOrDefault();
        if(start!=null && Files.VisibleColumns.FirstOrDefault() is {} column)Files.SetCurrent(start,LibraryList.Name(column),true);
        Files.List.Focus();
    }

    void PaintMarks()
    {
        foreach(DataRow row in rows.Rows){
            string value=Marks.Contains((string)row["Sökväg"])?Marked:"";
            if(!Equals(row["Markering"],value))row["Markering"]=value;
        }
        UpdateActions();
    }

    void UpdateActions()
    {
        var item=Selected;
        path.Text=item==null?"":FileOf(item);
        listen.IsEnabled=item!=null;
        recycle.IsEnabled=item!=null || Marks.Count>0;
        DialogFrame.Relabel(recycle,Marks.Count>0?$"Till papperskorgen ({Marks.Count})…":"Till papperskorgen…");
        undo.IsEnabled=Marks.CanUndo;
        total.Text=$"{rows.AsEnumerable().Select(r=>r["Dublettgrupp"]).Distinct().Count()} grupper · {Marks.Count} markerade";
    }

    void OnKey(object sender,Input.KeyEventArgs e)
    {
        if(Files.Editor!=null)return;
        var modifiers=Input.Keyboard.Modifiers;
        Action? action=(e.Key,modifiers) switch{
            (Input.Key.Enter,Input.ModifierKeys.None)=>Listen,
            (Input.Key.Space,Input.ModifierKeys.None)=>Toggle,
            (Input.Key.Delete,Input.ModifierKeys.None)=>Recycle,
            (Input.Key.Z,Input.ModifierKeys.Control)=>Undo,
            (Input.Key.Add or Input.Key.OemPlus,Input.ModifierKeys.None)=>()=>Dispatcher.BeginInvoke(()=>Search(true)),
            (Input.Key.Subtract or Input.Key.OemMinus,Input.ModifierKeys.None)=>()=>Dispatcher.BeginInvoke(()=>Search(false)),
            _=>null};
        if(action==null)return;
        e.Handled=true;
        action();
    }

    void OnMenu(object sender,Controls.ContextMenuEventArgs e)
    {
        var menu=Files.List.ContextMenu!;
        menu.Items.Clear();
        if(LibraryList.InHeader(e.OriginalSource)){ColumnItems(menu);return;}
        if(LibraryList.CellAt(e.OriginalSource) is var (row,column))Files.SetCurrent(row,LibraryList.Name(column),true);
        else if(Selected==null){e.Handled=true;return;}
        var item=Selected;
        bool chosen=item!=null;
        FolderPane.Fill(menu.Items,[
            new("Lyssna",Ui.SymbolRegular.Play24,Listen,chosen,Shortcut:"Enter"),
            new("Visa i Utforskaren",Ui.SymbolRegular.FolderOpen24,()=>Try(()=>ShellFile.Reveal(FileOf(Selected!))),chosen),
            MenuEntry.Separator,
            new(chosen && Marks.Contains(FileOf(item!))?"Avmarkera fil":"Markera fil",Ui.SymbolRegular.Checkmark24,Toggle,chosen,Shortcut:"Space"),
            new("Sök och lägg till markeringar…",Ui.SymbolRegular.Add24,()=>Search(true),Shortcut:"+"),
            new("Sök och ta bort markeringar…",Ui.SymbolRegular.Subtract24,()=>Search(false),Shortcut:"−"),
            new("Ångra markering",Ui.SymbolRegular.ArrowUndo24,Undo,Marks.CanUndo,Shortcut:"Ctrl+Z"),
            MenuEntry.Separator,
            new(Marks.Count>0?$"Flytta {Marks.Count} markerade till papperskorgen…":"Flytta vald fil till papperskorgen…",
                Ui.SymbolRegular.Delete24,Recycle,recycle.IsEnabled,Shortcut:"Delete")]);
    }

    // The header menu shows or hides columns; the last visible column stays.
    void ColumnItems(Controls.ContextMenu menu)
    {
        int visible=Files.VisibleColumns.Count();
        foreach(var column in Files.List.Columns.OrderBy(c=>c.DisplayIndex)){
            bool shown=column.Visibility==SW.Visibility.Visible;
            var item=new Controls.MenuItem{Header=LibraryList.Name(column),IsCheckable=true,IsChecked=shown,IsEnabled=!shown || visible>1};
            item.Click+=(_,_)=>column.Visibility=shown?SW.Visibility.Collapsed:SW.Visibility.Visible;
            menu.Items.Add(item);
        }
    }

    void Try(Action action)
    {
        try{action();}
        catch(Exception ex){MessageDialog.Show(this,dark,ex.Message,"MyLibrary",SW.MessageBoxButton.OK,SW.MessageBoxImage.Warning);}
    }

    internal void Listen(){if(Selected is {} item)Try(()=>open(FileOf(item)));}
    internal void Toggle(){if(Selected is {} item){string file=FileOf(item);Marks.Apply([file],!Marks.Contains(file));PaintMarks();}}
    internal void Undo(){Marks.Undo();PaintMarks();}

    long[] FullGroups()=>rows.AsEnumerable().GroupBy(r=>r.Field<long>("Dublettgrupp"))
        .Where(g=>g.All(r=>Marks.Contains((string)r["Sökväg"]))).Select(g=>g.Key).Order().ToArray();
    static string Warning(long[] groups)=>groups.Length==1
        ? $"Alla filer i grupp {groups[0]} är markerade."
        : $"Alla filer i grupperna {string.Join(", ",groups)} är markerade.";

    internal void Search(bool add)
    {
        var before=FullGroups();
        (state.DuplicateSearchField,state.DuplicateSearchRegex)=MarkSearchDialog.Run(new SW.Interop.WindowInteropHelper(this).Handle,dark,
            rows,Marks,add,state.DuplicateSearchField,state.DuplicateSearchRegex);
        PaintMarks();
        var newlyFull=FullGroups().Except(before).ToArray();
        if(newlyFull.Length>0)MessageDialog.Show(this,dark,Warning(newlyFull),"Helt markerade grupper",SW.MessageBoxButton.OK,SW.MessageBoxImage.Warning);
        Files.List.Focus();
    }

    internal void Recycle()=>Try(()=>{
        var chosen=Marks.Count>0?Files.Rows.Where(r=>Marks.Contains(FileOf(r))).ToArray():Selected is {} one?[one]:[];
        if(chosen.Length==0)return;
        var complete=FullGroups();
        string question=chosen.Length==1?FileOf(chosen[0]):$"{chosen.Length} markerade filer i {chosen.Select(r=>r["Dublettgrupp"]).Distinct().Count()} grupper";
        if(MessageDialog.Show(this,dark,$"Flytta till papperskorgen?\n\n{question}",Title,SW.MessageBoxButton.YesNo,SW.MessageBoxImage.Question,
            SW.MessageBoxResult.No)!=SW.MessageBoxResult.Yes)return;
        if(complete.Length>0 && MessageDialog.Show(this,dark,Warning(complete)+"\n\nVill du flytta även den sista kopian i varje sådan grupp till papperskorgen?",
            "Bekräfta flytt av hela grupper",SW.MessageBoxButton.YesNo,SW.MessageBoxImage.Warning,SW.MessageBoxResult.No)!=SW.MessageBoxResult.Yes)return;
        var batch=chosen.Select(row=>(Group:(long)row["Dublettgrupp"],File:new Library.DuplicateFile(FileOf(row),(string)row["Artist"],
            (string)row["Titel"],(string)row["Album"],(long)row["Storlek"],(long)row["Ändrad"]))).ToArray();
        var paths=batch.Select(entry=>entry.File.Path).ToArray();
        var progress=RecycleProgress.Run(new SW.Interop.WindowInteropHelper(this).Handle,dark,paths,(index,owner)=>
            db.RecycleDuplicate(view,batch[index].Group,batch[index].File,p=>RecycleBin.Send(p,owner)));
        recycled(batch.Take(progress.Completed).Select(entry=>entry.File).ToArray());
        Load(true);
        if(progress.Error is {} error)MessageDialog.Show(this,dark,$"{progress.Completed} av {paths.Length} filer flyttades.\n{error.Message}",Title,icon:SW.MessageBoxImage.None);
    });

    void OnClosing(object? sender,System.ComponentModel.CancelEventArgs e)
    {
        if(!savedMarks.SetEquals(Marks.Paths)){
            try{db.SaveReviewMarks(view,Marks.Paths);}
            catch(Microsoft.Data.Sqlite.SqliteException ex){
                e.Cancel=true;
                MessageDialog.Show(this,dark,"Markeringarna kunde inte sparas. De finns kvar i fönstret.\n"+ex.Message,Title,
                    SW.MessageBoxButton.OK,SW.MessageBoxImage.Warning);
                return;
            }
        }
        double scale=SW.Media.VisualTreeHelper.GetDpi(this).DpiScaleX;
        state.DuplicateColumns=Files.CaptureLayout(scale);
        state.DuplicateMaximized=WindowState==SW.WindowState.Maximized;
        state.DuplicateBounds=WindowLayout.Capture(this);
        state.Save(settingsPath);
    }

    internal static void Run(nint owner,bool dark,ILibrary db,long view,long group,App.Settings state,string settingsPath,
        Action<string> open,Action<IReadOnlyList<Library.DuplicateFile>> recycled)
    {
        var window=new DuplicateReviewWindow(db,view,group,state,settingsPath,dark,open,recycled);
        WindowTheme.ShowDialog(window,owner,dark,!state.DuplicateBounds.IsEmpty);
    }
}
