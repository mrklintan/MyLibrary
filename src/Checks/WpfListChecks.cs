using System.Data;
using MyLibrary.Shell;
using SW = System.Windows;

internal partial class Checks
{
    static readonly double[] SurfaceScales=[1,1.5,2];

    // Load and scroll timing for a large library, with row virtualization keeping the realised rows to one screen.
    static void CheckListScale(MyLibrary.Shell.Workspace.LibraryWorkspace workspace,int count=50_000)
    {
        var list=workspace.List;var grid=list.List;
        var original=list.Table!;var layout=list.CaptureLayout();
        var large=original.Clone();var template=original.Rows[0].ItemArray;
        large.BeginLoadData();
        for(int i=0;i<count;i++)
        {
            var row=large.NewRow();row.ItemArray=template;
            row["Filnamn"]=$"Spår {i:00000}.mp3";row["Sökväg"]=$@"C:\Musik\Spår {i:00000}.mp3";row["Titel"]=$"Titel {i:00000}";
            large.Rows.Add(row);
        }
        large.EndLoadData();
        try
        {
            var clock=System.Diagnostics.Stopwatch.StartNew();
            list.Bind(large);list.ApplyLayout(layout);grid.UpdateLayout();
            var load=clock.Elapsed;
            clock.Restart();
            var last=list.Rows.Last();grid.ScrollIntoView(last);grid.UpdateLayout();
            grid.ScrollIntoView(list.Rows.First());grid.UpdateLayout();
            var scroll=clock.Elapsed;
            int realised=Descendants<SW.Controls.DataGridRow>(grid).Count();
            Check(realised<200,$"Listan virtualiserar raderna ({realised} skapade av {count})");
            Check(load.TotalSeconds<10 && scroll.TotalSeconds<5,$"Listan laddar {count} rader på {load.TotalMilliseconds:0} ms och rullar till slutet och tillbaka på {scroll.TotalMilliseconds:0} ms");
        }
        finally
        {
            list.Bind(original);list.ApplyLayout(layout);list.SelectFirst();grid.UpdateLayout();
        }
    }

    // Key sorts in Camelot order 1A, 1B, 2A … 12B, with other values after the wheel, and the stored values stay unchanged.
    static void CheckKeySort(MyLibrary.Shell.Workspace.LibraryWorkspace workspace)
    {
        var list=workspace.List;
        var original=list.Table!;var layout=list.CaptureLayout();var sort=list.SortState;
        string[] keys=["12B","1a","2A","1B","Am","10A","9B",""];
        var table=original.Clone();var template=original.Rows[0].ItemArray;
        for(int i=0;i<keys.Length;i++){
            var row=table.NewRow();row.ItemArray=template;
            row["Sökväg"]=$@"C:\Musik\Key {i}.mp3";row["Key"]=keys[i];table.Rows.Add(row);
        }
        try
        {
            list.Bind(table);
            foreach(string field in new[]{"Spårnummer","Disknummer"}){
                table.Rows[0][field]="10";table.Rows[1][field]="01";table.Rows[2][field]="2";
                for(int i=3;i<table.Rows.Count;i++)table.Rows[i][field]="";
                string[] Numbers()=>list.Rows.Select(row=>row[field].ToString()!).Where(v=>v.Length>0).ToArray();
                list.Sort(field,false);
                Check(Numbers().SequenceEqual(["01","2","10"]) && list.SortState==(field,false),field+" numeriskt stigande");
                list.Sort(field,true);
                Check(Numbers().SequenceEqual(["10","2","01"]),field+" numeriskt fallande");
            }
            list.Sort("Key",false);
            var sorted=list.Rows.Select(row=>row["Key"].ToString()).ToArray();
            Check(sorted.SequenceEqual(["","1a","1B","2A","9B","10A","12B","Am"]) && list.SortState==("Key",false) && list.Column(MyLibrary.Shell.Tracks.LibraryList.KeyOrder)==null,
                $"Key sorteras 1A, 1B, 2A … 12B och sparas som Key ({string.Join(", ",sorted)})");
            list.Sort("Key",true);
            Check(list.Rows.First()["Key"].ToString()=="Am" && list.Rows.ElementAt(1)["Key"].ToString()=="12B","Key sorteras fallande i omvänd ordning");
        }
        finally
        {
            list.Bind(original);list.ApplyLayout(layout);
            if(sort is {} state)list.Sort(state.Name,state.Descending);
            list.SelectFirst();list.List.UpdateLayout();
        }
    }
    static IEnumerable<T> Descendants<T>(SW.DependencyObject parent) where T:SW.DependencyObject
    {
        for(int i=0;i<SW.Media.VisualTreeHelper.GetChildrenCount(parent);i++)
        {
            var child=SW.Media.VisualTreeHelper.GetChild(parent,i);
            if(child is T match)yield return match;
            foreach(var nested in Descendants<T>(child))yield return nested;
        }
    }
    // Selection, cell editor, context menu and dialogs of the WPF list, captured in the current theme at 100/150/200 %.
    static void CheckListSurfaces(ShellWindow window,MyLibrary.Shell.Workspace.LibraryWorkspace workspace,bool dark)
    {
        var list=workspace.List;var grid=list.List;
        string theme=dark?"dark":"light",themeName=dark?"mörkt":"ljust";
        var table=list.Table!;
        Check(list.SelectedRows.Length==1 && list.CurrentRow!=null,$"Listan startar med första raden markerad ({list.SelectedRows.Length}, {list.CurrentRow!=null})");
        double offset=Descendants<SW.Controls.ScrollViewer>(grid).First().HorizontalOffset;
        Check(offset==0,$"Listan startar utan sidledsrullning i {themeName} tema ({offset})");
        var first=list.Rows.First();
        var extra=Enumerable.Range(2,3).Select(i=>{
            var row=table.NewRow();row.ItemArray=first.Row.ItemArray;
            row["Filnamn"]=$"Wpf {i}.mp3";row["Sökväg"]=Path.Combine(Path.GetDirectoryName((string)first["Sökväg"])!,$"Wpf {i}.mp3");
            row["Titel"]=$"Ett exempel med en ganska lång titel {i}";
            table.Rows.Add(row);return row;}).ToArray();
        try
        {
            grid.ScrollIntoView(first,list.VisibleColumns.First());grid.UpdateLayout();
            AtListDpi(window,scale=>SaveCapture(list,$"select-one-{theme}-{scale*100:0}",SW.Media.VisualTreeHelper.GetDpi(window)));
            foreach(var row in list.Rows.Skip(1).Take(2))grid.SelectedItems.Add(row);
            Check(list.SelectedRows.Length==3,"Listan tillåter flera markerade rader");
            var cells=Descendants<SW.Controls.DataGridCell>(grid).Where(cell=>cell.Column==list.VisibleColumns.First())
                .ToLookup(cell=>SW.Controls.DataGridRow.GetRowContainingElement(cell).IsSelected,cell=>cell.TranslatePoint(new SW.Point(),grid).X);
            Check(cells[true].Any() && cells[false].Any() && cells[true].Concat(cells[false]).Distinct().Count()==1,
                $"Markerade och omarkerade rader har samma vänsterkant i {themeName} tema");
            AtListDpi(window,scale=>SaveCapture(list,$"select-many-{theme}-{scale*100:0}",SW.Media.VisualTreeHelper.GetDpi(window)));

            var model=workspace.ListCommands;
            list.SetCurrent(first,"Titel",true);
            model.Target=(MyLibrary.Shell.Tracks.ListTarget)Invoke(workspace,"Target",first,"Titel")!;
            model.EditCommand.Execute(null);
            PumpShell(()=>list.Editor!=null);
            list.Editor!.SelectAll();
            var editorBack=((SW.Media.SolidColorBrush)list.Editor.Background).Color;
            var themeBack=((SW.Media.SolidColorBrush)list.Editor.FindResource("TextControlBackgroundFocused")).Color;
            Check(editorBack==themeBack && (!dark || editorBack.R<0x80),$"Cellredigeraren följer {themeName} tema ({editorBack})");
            AtListDpi(window,scale=>SaveCapture(list,$"editor-{theme}-{scale*100:0}",SW.Media.VisualTreeHelper.GetDpi(window)));
            WpfKey(list.Editor!,SW.Input.Key.Escape);
            PumpShell(()=>list.Editor==null);

            var readOnly=list.VisibleColumns.Select(MyLibrary.Shell.Tracks.LibraryList.Name).First(field=>{
                model.Target=model.Target with {Field=field};return !model.EditCommand.CanExecute(null);});
                        var menu=grid.ContextMenu;
            Invoke(workspace,"AddFileItems",first,readOnly);
            int count=menu.Items.Count;
            Invoke(workspace,"AddFileItems",first,readOnly);
            var headers=menu.Items.OfType<SW.Controls.MenuItem>().Select(item=>item.Header).ToArray();
            Check(Equals(headers[0],"Lyssna") && Equals(headers[1],"Öppna") && Equals(headers[^1],"Radera (till papperskorgen)") &&
                ((SW.Controls.MenuItem)menu.Items[0]).InputGestureText=="Mellanslag","Filmenyn börjar med Lyssna och slutar med Radera");
            Check(menu.Items.Count==count && headers.Distinct().Count()==headers.Length,
                $"Listans snabbmeny har samma poster vid upprepad öppning i {themeName} tema ({count}, {menu.Items.Count})");
            menu.PlacementTarget=grid;menu.IsOpen=true;
            PumpShell(()=>SW.PresentationSource.FromVisual(menu) is {RootVisual:SW.FrameworkElement {ActualWidth:>0}});
            var items=menu.Items.OfType<SW.Controls.MenuItem>().ToArray();
            Check(items.Single(item=>Equals(item.Header,"Redigera…")).IsEnabled && !model.EditCommand.CanExecute(null) && menu.Items.OfType<SW.Controls.Separator>().Any(),
                "Batch kan öppnas även från en skrivskyddad cell");
            CapturePopup(menu,$"menu-{theme}");
            var highlighted=typeof(SW.Controls.MenuItem).GetProperty("IsHighlighted")!;
            var hover=items.First(item=>item.IsEnabled);
            highlighted.SetValue(hover,true);
            CapturePopup(menu,$"menu-hover-{theme}");
            highlighted.SetValue(hover,false);
            CloseMenu(menu);

            string missing=Path.Combine(Path.GetDirectoryName((string)first["Sökväg"])!,"Saknas.mp3");
            model.Target=model.Target with {Path=missing,Files=[missing],Missing=true,AnyMissing=true,Collection=null};
            var warning=Answer("MyLibrary",1,"Filen finns inte längre.");
            Check(model.Activate() && warning.Result=="Filen finns inte längre.","Enter på en saknad fil utanför ett eget bibliotek varnar att filen saknas");
        }
        finally
        {
            grid.ContextMenu.IsOpen=false;
            foreach(var row in extra)table.Rows.Remove(row);
            list.SelectFirst();
        }

        var owner=new SW.Interop.WindowInteropHelper(window).Handle;
        string name="Ett mycket långt filnamn för att se hur fältet hanterar text som inte ryms (Extended Remix).mp3";
        void Prompt(byte key)=>window.Dispatcher.BeginInvoke(()=>{
            PumpShell(()=>SW.Application.Current.Windows.OfType<MyLibrary.Shell.Dialogs.TextPrompt>().Any(item=>item.IsLoaded));
            var prompt=SW.Application.Current.Windows.OfType<MyLibrary.Shell.Dialogs.TextPrompt>().Single();
            if(key==0x0D)
            {
                CheckDarkTitle(prompt,dark,"Namndialogen");
                var label=Descendants<Wpf.Ui.Controls.Button>(prompt).Single(button=>button.IsDefault).Content as SW.Controls.TextBlock;
                Check((label?.Foreground as SW.Media.SolidColorBrush)?.Color==((SW.Media.SolidColorBrush)prompt.FindResource("TextOnAccentFillColorPrimaryBrush")).Color,$"Godkänn-knappen har text för accentfärg i {themeName} tema");
                CaptureDialog(prompt,$"prompt-{theme}");
            }
            PressKeys(prompt,()=>{},key);
        });
        Prompt(0x0D);
        bool accepted=MyLibrary.Shell.Dialogs.TextPrompt.Ask(owner,dark,"Döp om",name,"Döp om",name.Length-4)==name;
        Prompt(0x1B);
        Check(accepted && MyLibrary.Shell.Dialogs.TextPrompt.Ask(owner,dark,"Döp om",name,"Döp om",name.Length-4)==null,
            "Enter godkänner och Esc avbryter namndialogen");

        using var gate=new ManualResetEventSlim();
        string[] paths=[@"C:\Musik\En mycket lång mappsökväg\Med många nivåer\Album (Deluxe Edition)\01 Första spåret (Extended Remix).mp3",
            @"C:\Musik\Andra.mp3",@"C:\Musik\Tredje.mp3"];
        window.Dispatcher.BeginInvoke(()=>{
            PumpShell(()=>SW.Application.Current.Windows.OfType<MyLibrary.Shell.Dialogs.RecycleProgress>().Any(item=>item.Completed==1));
            var progress=SW.Application.Current.Windows.OfType<MyLibrary.Shell.Dialogs.RecycleProgress>().Single();
            CheckDarkTitle(progress,dark,"Förloppsdialogen");
            CaptureDialog(progress,$"recycle-{theme}");
            gate.Set();
        });
        var done=MyLibrary.Shell.Dialogs.RecycleProgress.Run(owner,dark,paths,(i,_)=>{if(i==1)gate.Wait(20000);});
        Check(done.Completed==paths.Length && done.Error==null,"Förloppsdialogen visas och stängs efter sista filen");
    }

    static void AtListDpi(SW.Window window,Action<double> capture)
    {
        if(string.IsNullOrEmpty(Environment.GetEnvironmentVariable("MYLIBRARY_CAPTURE_DIRECTORY")))return;
        var original=SW.Media.VisualTreeHelper.GetDpi(window);
        try
        {
            foreach(var scale in SurfaceScales)
            {
                SettleWpfRender();
                SW.Media.VisualTreeHelper.SetRootDpi(window,new SW.DpiScale(scale,scale));
                window.UpdateLayout();
                capture(scale);
            }
        }
        finally{SW.Media.VisualTreeHelper.SetRootDpi(window,original);window.UpdateLayout();}
    }
    // Popups have their own HWND, so the popup root is rendered at each scale.
    static void CapturePopup(SW.Media.Visual menu,string name)
    {
        var directory=Environment.GetEnvironmentVariable("MYLIBRARY_CAPTURE_DIRECTORY");
        if(string.IsNullOrEmpty(directory))return;
        SettleWpfRender();
        var root=(SW.FrameworkElement)SW.PresentationSource.FromVisual(menu)!.RootVisual;
        foreach(var scale in SurfaceScales)
        {
            SavePng(RenderWpf(root,root.ActualWidth,root.ActualHeight,new SW.DpiScale(scale,scale)),Path.Combine(directory,$"{name}-{scale*100:0}.png"));
        }
    }
    static void CaptureDialog(SW.Window dialog,string name)
    {
        var directory=Environment.GetEnvironmentVariable("MYLIBRARY_CAPTURE_DIRECTORY");
        if(string.IsNullOrEmpty(directory))return;
        SettleWpfRender();
        var original=SW.Media.VisualTreeHelper.GetDpi(dialog);
        try
        {
            foreach(var scale in SurfaceScales)
            {
                var dpi=new SW.DpiScale(scale,scale);
                SW.Media.VisualTreeHelper.SetRootDpi(dialog,dpi);
                dialog.UpdateLayout();
                SavePng(RenderWpf(dialog,dialog.ActualWidth,dialog.ActualHeight,dpi),Path.Combine(directory,$"{name}-{scale*100:0}.png"));
            }
        }
        finally{SW.Media.VisualTreeHelper.SetRootDpi(dialog,original);dialog.UpdateLayout();}
    }
    static void CheckDarkTitle(SW.Window dialog,bool dark,string name)
    {
        DwmGetWindowAttribute(new SW.Interop.WindowInteropHelper(dialog).Handle,20,out int value,sizeof(int));
        Check((value!=0)==dark,$"{name} har {(dark?"mörk":"ljus")} titelrad");
    }
    [System.Runtime.InteropServices.DllImport("dwmapi.dll")]
    static extern int DwmGetWindowAttribute(nint window,int attribute,out int value,int size);
}
