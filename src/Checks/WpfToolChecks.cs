using MyLibrary.App;
using MyLibrary.Data;
using MyLibrary.Shell.Dialogs;
using MyLibrary.Shell.Workspace;
using SW = System.Windows;
using Controls = System.Windows.Controls;
using Input = System.Windows.Input;

// Area 6: the WPF duplicate review and Genre Cleanup, driven through routed events and awaited work, not posted keys.
internal partial class Checks
{
    static Controls.ContextMenu OpenMenu(Controls.Control owner,object source)
    {
        var args=(Controls.ContextMenuEventArgs)Activator.CreateInstance(typeof(Controls.ContextMenuEventArgs),Private,null,[source,true],null)!;
        args.RoutedEvent=SW.FrameworkElement.ContextMenuOpeningEvent;
        owner.RaiseEvent(args);
        return owner.ContextMenu!;
    }

    static Controls.MenuItem MenuEntryItem(Controls.ContextMenu menu,string header)=>menu.Items.OfType<Controls.MenuItem>().Single(i=>(string)i.Header==header);

    // A raised Click does not run a menu command, so command items are executed the way MenuItem.OnClick does.
    static void Choose(Controls.MenuItem item)
    {
        if(item.Command is {} command){Check(command.CanExecute(null),item.Header+" är aktiv");command.Execute(null);}
        else item.RaiseEvent(new SW.RoutedEventArgs(Controls.MenuItem.ClickEvent));
    }

    static void DoubleClick(SW.UIElement element)
    {
        var args=new Input.MouseButtonEventArgs(Input.Mouse.PrimaryDevice,Environment.TickCount,Input.MouseButton.Left){RoutedEvent=Input.Mouse.MouseDownEvent};
        typeof(Input.MouseButtonEventArgs).GetProperty("ClickCount")!.SetValue(args,2);
        element.RaiseEvent(args);
    }

    static void CheckReview(Library db,long view,string config)
    {
        using var owner=new WorkspaceHost(db,config);
        double scale=1;
        var review=OnWpfDialog("Granska dubletter",dialog=>{
            var window=(DuplicateReviewWindow)dialog;
            Templated(window);
            scale=SW.Media.VisualTreeHelper.GetDpi(window).DpiScaleX;
            var files=window.Files;var grid=files.List;
            var table=files.Rows.First().Row.Table;
            int Marked()=>files.Rows.Count(r=>((string)r["Markering"]).Contains("Markerad"));
            Check(files.Rows.Count()==6 && grid.Items.Groups.Count==2,"Dublettfönstret läser hela resultatet");
            Check(table.Columns.Cast<System.Data.DataColumn>().Where(c=>c.Expression=="").All(c=>files.Column(c.ColumnName)!=null),"Alla sökresultatets kolumner finns i dublettfönstret");
            grid.UpdateLayout();
            var header=WpfVisuals<Controls.Primitives.DataGridColumnHeader>(grid).First(h=>h.Column!=null);
            var chooser=OpenMenu(grid,header);
            Check(chooser.Items.OfType<Controls.MenuItem>().Any(i=>(string)i.Header=="Längd"),"Högerklick på kolumnrubrik öppnar kolumnväljaren");
            Choose(MenuEntryItem(chooser,"Kommentar"));
            Check(files.Column("Kommentar")!.Visibility==SW.Visibility.Collapsed,"Kolumnen döljs i dublettfönstret");
            var format=typeof(LibraryWorkspace).Assembly.GetType("MyLibrary.Shell.Tracks.MediaColumns")!.GetMethod("Format",System.Reflection.BindingFlags.Static|System.Reflection.BindingFlags.NonPublic)!;
            string Show(string field,long n)=>(string)format.Invoke(null,[field,n])!;
            Check(Show("Längd",363)=="6:03" && Show("Längd",3782)=="1:03:02" && Show("Längd",9)=="09","Dynamisk visning av speltid");
            var previousCulture=System.Globalization.CultureInfo.CurrentCulture;
            foreach(var (code,name) in new[]{("en","en-US"),("es","es-ES"),("sv","sv-SE")}){
                MyLibrary.Shell.UiText.Current.Apply(code);
                var culture=System.Globalization.CultureInfo.GetCultureInfo(name);
                Check(Show("Storlek",1023)==1023.ToString("N0",culture)+" B" && Show("Storlek",1024)==1.ToString("N1",culture)+" kB" &&
                    Show("Storlek",1048576)==1.ToString("N1",culture)+" MB" && Show("Storlek",1294467072)==1234.5m.ToString("N1",culture)+" MB" &&
                    Show("Storlek",1536)==1.5m.ToString("N1",culture)+" kB" && System.Globalization.CultureInfo.CurrentCulture==previousCulture,
                    $"Filstorlek följer {code} med en decimal för kB och MB och oförändrad datakultur");
            }
            foreach(var name in new[]{"Storlek","Längd"}){
                var column=files.Column(name)!;
                typeof(Controls.DataGrid).GetMethod("OnSorting",Private)!.Invoke(grid,[new Controls.DataGridSortingEventArgs(column)]);
                var sorts=grid.Items.SortDescriptions;
                Check(table.Columns[name]!.DataType==typeof(long) && sorts.Count==2 && sorts[0].PropertyName=="Dublettgrupp" && sorts[1].PropertyName==name,
                    "Numerisk dublettsortering inom grupperna "+name);
            }
            grid.SelectedItem=files.Rows.First();
            Check(WpfKey(grid,Input.Key.Space) && Marked()==1,"Mellanslag markerar filraden");
            var menu=OpenMenu(grid,grid);
            Check(menu.Items.OfType<Controls.MenuItem>().All(i=>i.Icon!=null) && menu.Items.OfType<Controls.MenuItem>().Any(i=>(string)i.InputGestureText=="Space"),
                "Dublettfönstrets egna meny har ikoner och kortkommandon");
            Choose(MenuEntryItem(menu,"Ångra markering"));
            Check(Marked()==0,"Ångra avmarkerar");
            var search=OnWpfDialog("Sök och markera dubletter",mark=>{
                WpfControl<Controls.ComboBox>(mark,"Fält").SelectedItem="Filnamn";
                WpfCheck(mark,"Regex",true);
                WpfControl<Controls.TextBox>(mark,"Söktext").Text="^(nested|sibling)";
                WpfClick(mark,"Förhandsgranska");
                Check(WpfControl<Controls.ListBox>(mark).Items.Count==2,"Regex förhandsgranskar två filer");
                WpfClick(mark,"Verkställ");
            });
            WpfClick(window,"Sök och markera…");
            search();
            Check(Marked()==2,"Sökningen markerar alla förhandsgranskade filer");
            var minus=OnWpfDialog("Sök och markera dubletter",mark=>{
                Check(WpfControl<Controls.ComboBox>(mark,"Markering").SelectedItem as string=="Ta bort markering","Minus öppnar borttagning av markeringar");
                WpfControl<Controls.ComboBox>(mark,"Fält").SelectedItem="Filnamn";WpfControl<Controls.TextBox>(mark,"Söktext").Text="nested";
                WpfClick(mark,"Förhandsgranska");
                Check(WpfControl<Controls.Primitives.ButtonBase>(mark,"Verkställ").IsEnabled,"Förhandsgranskning för avmarkering");
                WpfClick(mark,"Verkställ");
            });
            void Deferred(Input.Key key){
                bool done=false;
                WpfKey(grid,key);grid.Dispatcher.BeginInvoke(()=>done=true);
                PumpShell(()=>done && WpfDialog("Sök och markera dubletter")==null);
            }
            Deferred(Input.Key.Subtract);
            minus();
            Check(Marked()==1,"Borttagning bevarar övriga markeringar");
            WpfClick(window,"Ångra markering");
            Check(Marked()==2,"Ångra återställer borttagna markeringar");
            WpfClick(window,"Ångra markering");
            Check(Marked()==0,"Ångra återställer hela sökomgången");
            var pair=files.Rows.GroupBy(r=>(long)r["Dublettgrupp"]).Single(g=>g.Count()==2).ToArray();
            long groupNumber=(long)pair[0]["Dublettgrupp"];
            string expectedWarning=$"Alla filer i grupp {groupNumber} är markerade.";
            Task<string>? warning=null;
            for(int pass=0;pass<2;pass++){
                string target=(string)pair[pass]["Sökväg"];
                bool applied=false;
                var byPath=OnWpfDialog("Sök och markera dubletter",mark=>{
                    var field=WpfControl<Controls.ComboBox>(mark,"Fält");var input=WpfControl<Controls.TextBox>(mark,"Söktext");
                    PumpDispatcher();
                    if(pass==0){field.SelectedItem="Sökväg";WpfCheck(mark,"Regex",false);PumpDispatcher();}
                    Check(field.SelectedItem as string=="Sökväg" && Input.FocusManager.GetFocusedElement(mark)==input && input.Text=="","Sökväg förvald och tom sökruta har fokus");
                    input.Text=target;
                    Controls.Primitives.ButtonBase Default()=>Logical(mark).OfType<Controls.Button>().Single(b=>b.IsDefault);
                    WpfClick(mark,"Förhandsgranska");
                    var apply=WpfControl<Controls.Primitives.ButtonBase>(mark,"Verkställ");
                    Check(WpfControl<Controls.ListBox>(mark).Items.Count==1 && Default()==apply && Input.FocusManager.GetFocusedElement(mark)==apply,
                        "Första Enter förhandsgranskar sökvägen och flyttar fokus och standardknapp till Verkställ");
                    apply.RaiseEvent(new SW.RoutedEventArgs(Controls.Primitives.ButtonBase.ClickEvent));
                    applied=mark.DialogResult==true;
                });
                if(pass==1)warning=Answer("Helt markerade grupper",1,expectedWarning);
                Deferred(Input.Key.Add);
                byPath();
                Check(applied,"Andra Enter verkställer");
                Check(Marked()==pass+1,"Upprepad plussökning behåller markeringarna");
            }
            Check(warning!.GetAwaiter().GetResult()==expectedWarning,"Sökningen varnar med rätt gruppnummer");
            var first=Answer("Granska dubletter",6);
            var second=Answer("Bekräfta flytt av hela grupper",7);
            WpfClick(window,"Till papperskorgen (2)…");
            Task.WaitAll(first,second);
            Check(Marked()==2 && pair.All(r=>File.Exists((string)r["Sökväg"])),"Nej i extra bekräftelse behåller filerna och markeringarna");
            files.Column("Titel")!.Width=new Controls.DataGridLength(193/scale);
            window.Close();
        });
        Invoke(owner.Workspace,"ReviewDuplicateGroup",view,1L);
        review();
        var settings=Settings.Load(config);
        var titleWidth=settings.DuplicateColumns.Single(c=>c.Name=="Titel").Width;
        Check(!settings.DuplicateBounds.IsEmpty && titleWidth==193 && settings.DuplicateColumns.Single(c=>c.Name=="Kommentar").Hidden,
            $"Dublettfönstret sparar layout (skala {scale}, titel {titleWidth} px, väntat 193 px)");
        Check(db.ReviewMarks(view).Count==2,"Markeringarna sparas när fönstret stängs");
        using var reopened=new WorkspaceHost(db,config);
        bool restored=false;
        var inspect=OnWpfDialog("Granska dubletter",dialog=>{
            var files=((DuplicateReviewWindow)dialog).Files;
            restored=files.Column("Kommentar")!.Visibility==SW.Visibility.Collapsed && Math.Round(files.Column("Titel")!.Width.DisplayValue*scale)==193
                && files.Rows.Count(r=>((string)r["Markering"]).Length>0)==2;
            dialog.Close();
        });
        Invoke(reopened.Workspace,"ReviewDuplicateGroup",view,1L);
        inspect();
        Check(restored,"Sparade dublettkolumner och markeringar återställda i nytt fönster");
    }

    static void CheckGenreWindow(Library db,string config,string rare)
    {
        using var host=new WorkspaceHost(db,config);
        host.Workspace.History.Clear();
        string missingText="Filen finns inte: "+rare+"\n\nGenrelistan har uppdaterats.";
        var cleanup=OnWpfDialog("Genre Cleanup",dialog=>{
            var window=dialog;
            var source=WpfControl<Controls.ListBox>(window,"Källgenrer");
            var target=WpfControl<Controls.ComboBox>(window,"Målgenre");
            var grid=WpfControl<Controls.DataGrid>(window,"Låtar i förhandsvisningen");
            var filter=WpfControl<Controls.TextBox>(window,"Filtrera källgenrer");
            var apply=WpfControl<Controls.Primitives.ButtonBase>(window,"Verkställ");
            void Settle()=>PumpShell(()=>source.IsEnabled);
            Templated(window);Settle();
            Controls.ListBoxItem Selected(){
                source.ScrollIntoView(source.SelectedItem);source.UpdateLayout();
                return (Controls.ListBoxItem)source.ItemContainerGenerator.ContainerFromItem(source.SelectedItem);
            }
            bool SourceFocused()=>Input.FocusManager.GetFocusedElement(window) is SW.DependencyObject focused &&
                (focused==source || Controls.ItemsControl.ItemsControlFromItemContainer(focused)==source);
            string Cell(int column){grid.UpdateLayout();return ((Controls.TextBlock)grid.Columns[column].GetCellContent(grid.Items[0])).Text;}
            void Pick(string genre){source.SelectedItem=source.Items.Cast<Library.GenreCount>().Single(g=>g.Name==genre);}

            int totalGenres=source.Items.Count;
            filter.Text="oUs";
            Check(source.Items.Cast<Library.GenreCount>().Single().Name=="House" && target.Items.Count==2,
                "Snabbfiltret söker mitt i källgenrens namn oberoende av skiftläge och lämnar målgenrerna kvar");
            filter.Text="ingen träff";
            Check(source.Items.Count==0 && !apply.IsEnabled,"Tomt filterresultat kan inte verkställas");
            filter.Clear();
            Check(source.Items.Count==totalGenres,"Tömt snabbfilter visar alla källgenrer igen");
            Check(target.Items.Cast<string>().SequenceEqual(["Disco","House"]),"Målgenrer sorteras alfabetiskt");
            target.SelectedIndex=1;
            Check(target.Text=="House","Vald målgenre innehåller bara taggens namn");
            Pick(" Hosue ");
            Check(window.WindowState==SW.WindowState.Maximized && target.Text=="House" && !apply.IsEnabled,
                "Maximerat genreverktyg föreslår mål och kräver förhandsvisning");
            DoubleClick(Selected());Settle();
            Check(SourceFocused() && grid.Items.Count==1 && host.Workspace.History.Steps().Count==0,"Dubbelklick förhandsgranskar och behåller fokus i genrelistan");
            int original=source.SelectedIndex;
            Selected().Focus();
            WpfKey(Selected(),Input.Key.Down);
            Check(source.SelectedIndex==original+1 && grid.Items.Count==0 && !apply.IsEnabled,"Pil ned bläddrar och tömmer förhandsvisningen");
            WpfKey(Selected(),Input.Key.Up);
            Check(WpfKey(Selected(),Input.Key.Enter),"Enter i genrelistan hanteras av verktyget");
            Settle();
            Check(source.SelectedIndex==original && SourceFocused() && grid.Items.Count==1 && host.Workspace.History.Steps().Count==0,
                "Pil upp och första Enter förhandsgranskar utan att skriva");
            target.Text="Garage";
            Check(grid.Items.Count==0 && !apply.IsEnabled,"Ändrad målgenre kräver ny förhandsgranskning");
            target.Text="House";
            DoubleClick(Selected());Settle();
            var quotes=WpfControl<Controls.CheckBox>(window,"Visa med citat");
            string Label()=>WpfVisuals<Controls.TextBlock>(Selected()).First().Text;
            Check(quotes.IsChecked==true && Label()=="\" Hosue \" (1) → \"House\" (2)" && Cell(2)=="\" Hosue \" / \"Disco\"",
                "Citat visar inledande och avslutande blanksteg per genre");
            quotes.IsChecked=false;
            Check(source.SelectedItems.Count==1 && Cell(2)==" Hosue  / Disco" && apply.IsEnabled,"Visningsbytet behåller urvalet och förhandsvisningen");
            Check(!WpfControl<Controls.Primitives.ButtonBase>(window,"Avbryt").IsEnabled,"Avbryt är inaktiv utan pågående skrivning");
            int appliedRow=source.SelectedIndex;
            WpfKey(Selected(),Input.Key.Enter);Settle();
            Check(SourceFocused() && source.SelectedIndex==appliedRow && grid.Items.Count==0 && !apply.IsEnabled,
                "Verkställ lämnar fokus på samma rad i den uppdaterade genrelistan");
            var history=host.Workspace.History;
            Check(history.Steps().Single() is {Kind:"genre",Items:1} step && step.Title.StartsWith("Ändrade Genre") && history.Next(false)?.Id==step.Id,
                "Verkställ sparar ett steg i ångerhistoriken");
            host.Workspace.RunStep(history.Next(false),null,false);Settle();
            Check(history.Next(false)==null && history.Next(true)!=null && db.GenreTracks().Single(t=>t.Path==rare).Genre==" Hosue  / Disco",
                "Genreverktyget verkställer och Ångra återställer genren");
            source.SelectedIndex=source.Items.Count-1;
            appliedRow=source.SelectedIndex;
            target.Text="Disco";
            var reread=Answer("Genre Cleanup – uppdaterad genrelista",1);
            WpfClick(window,"Förhandsgranska");Settle();
            Check(reread.IsCompleted,"Genre Cleanup läser om en fil som ändrats efter ångring");
            source.SelectedIndex=source.Items.Count-1;
            appliedRow=source.SelectedIndex;
            target.Text="Disco";
            WpfClick(window,"Förhandsgranska");Settle();
            WpfClick(window,"Verkställ");Settle();
            Check(source.Items.Count<=appliedRow && source.SelectedIndex==source.Items.Count-1 && SourceFocused(),
                "När sista raden försvinner markeras sista kvarvarande genre");
            Pick(db.GenreTracks().Single(t=>t.Path==rare).Genre.Split(" / ")[0]);
            target.Text="Regressionstest";
            File.Delete(rare);
            var popup=Answer("Genre Cleanup – uppdaterad genrelista",1,missingText,requireDefaultOk:true);
            WpfClick(window,"Förhandsgranska");Settle();
            Check(popup.GetAwaiter().GetResult()==missingText && db.GenreTracks().All(t=>t.Path!=rare) && grid.Items.Count==0 && !apply.IsEnabled,
                "Saknad fil ger OK-dialog med sökväg, uppdaterar genreindex och tömmer förhandsvisningen");
            window.Close();
        });
        Invoke(host.Workspace,"OpenGenreCleanup");
        cleanup();
    }

    // Area 6 tool windows in the themed shell process, with the app's resources and accent: checks and review captures.
    static void CheckToolWindows(SW.Window shell,LibraryWorkspace workspace,Library db,string folder,bool dark)
    {
        string theme=dark?"dark":"light";
        var files=Directory.GetFiles(folder).Order().ToArray();
        db.AddRoot(folder);
        new MyLibrary.Scanning.Scanner(db).Run(folder,default);
        db.SetIndexedTag(files[0],"Genre","House");db.SetIndexedTag(files[1],"Genre","Hosue");
        long view=db.SaveDuplicates(["Filstorlek"],folder);
        try
        {
            var review=OnWpfDialog("Granska dubletter",dialog=>{
                var window=(DuplicateReviewWindow)dialog;
                var grid=window.Files.List;
                PumpShell(()=>grid.SelectedItem!=null && grid.ItemContainerGenerator.ContainerFromItem(grid.SelectedItem) is Controls.DataGridRow {IsSelected:true});
                CheckDarkTitle(window,dark,"Granska dubletter");
                CheckButtonLabels(window,"Granska dubletter");
                CaptureDialog(window,$"review-{theme}");
                window.Toggle();
                window.Files.SetCurrent(window.Files.Rows.ElementAt(1),"Filnamn",true);
                Check(window.Files.Rows.Count(r=>((string)r["Markering"]).Length>0)==1,"Mellanslag markerar aktuell rad i dublettfönstret");
                CaptureDialog(window,$"review-marked-{theme}");
                void Popup(object source,string name)
                {
                    var menu=OpenMenu(grid,source);
                    try
                    {
                        menu.PlacementTarget=grid;menu.IsOpen=true;
                        PumpShell(()=>SW.PresentationSource.FromVisual(menu) is {RootVisual:SW.FrameworkElement {ActualWidth:>0}});
                        CapturePopup(menu,$"{name}-{theme}");
                    }
                    finally{CloseMenu(menu);}
                }
                Popup(WpfVisuals<Controls.DataGridCell>(grid).First(),"review-menu");
                Popup(WpfVisuals<Controls.Primitives.DataGridColumnHeader>(grid).First(h=>h.Column!=null),"review-columns");
                var search=OnWpfDialog("Sök och markera dubletter",inner=>{
                    CheckDarkTitle(inner,dark,"Sök och markera dubletter");
                    CaptureDialog(inner,$"review-marksearch-{theme}");
                    inner.Close();
                });
                window.Search(true);
                search();
                window.Undo();
                window.Close();
            });
            Invoke(workspace,"ReviewDuplicateGroup",view,1L);
            review();

            var cleanup=OnWpfDialog("Genre Cleanup",window=>{
                var source=WpfControl<Controls.ListBox>(window,"Källgenrer");
                var apply=WpfControl<Wpf.Ui.Controls.Button>(window,"Verkställ");
                void Settle()=>PumpShell(()=>source.IsEnabled);
                Settle();
                CheckDarkTitle(window,dark,"Genre Cleanup");
                CheckButtonLabels(window,"Genre Cleanup");
                var progress=Logical(window).OfType<Controls.ProgressBar>().Single();
                Check(!apply.IsEnabled && progress.Visibility!=SW.Visibility.Visible,"Genre Cleanup döljer förloppslinjen i viloläge");
                var row=new SW.FrameworkElement[]{WpfControl<SW.FrameworkElement>(window,"Filtrera källgenrer"),WpfControl<Controls.ComboBox>(window,"Målgenre"),
                    WpfControl<Wpf.Ui.Controls.Button>(window,"Förhandsgranska"),WpfControl<Controls.ComboBox>(window,"Sök i bibliotek")};
                var tops=row.Select(control=>Math.Round(control.TranslatePoint(new SW.Point(),window).Y,1)).ToArray();
                var heights=row.Select(control=>Math.Round(control.ActualHeight,1)).ToArray();
                var clipped=row.Where(control=>{double shown=control.ActualHeight;control.Measure(new SW.Size(control.ActualWidth,double.PositiveInfinity));
                    bool cut=control.DesiredSize.Height>shown+.5;control.InvalidateMeasure();return cut;}).ToArray();
                window.UpdateLayout();
                Check(tops.Distinct().Count()==1 && heights.Distinct().Count()==1 && heights[0]>=32 && clipped.Length==0,
                    $"Genre Cleanup: filtret och verktygsraden ligger i linje med samma höjd utan klippt text ({string.Join(", ",tops)} / {string.Join(", ",heights)})");
                CaptureDialog(window,$"genre-{theme}");
                source.SelectedItem=source.Items.Cast<Library.GenreCount>().Single(g=>g.Name=="Hosue");
                WpfControl<Controls.ComboBox>(window,"Målgenre").Text="House";
                WpfClick(window,"Förhandsgranska");Settle();
                Check(apply.IsEnabled,"Genre Cleanup aktiverar Verkställ efter förhandsvisning");
                CheckSelectedText(window,source,"Genre Cleanup");
                foreach(var table in Descendants<Controls.DataGrid>(window))table.SelectedIndex=0;
                var pill=(window.TryFindResource("TreeViewItemSelectionIndicatorForeground") as SW.Media.SolidColorBrush)?.Color;
                Check(pill!=null && Descendants<Controls.DataGrid>(window).All(t=>SelectionPill(t.ItemContainerGenerator.ContainerFromIndex(0) as Controls.Control)==pill) &&
                    SelectionPill(source.ItemContainerGenerator.ContainerFromItem(source.SelectedItem) as Controls.Control)==pill,
                    $"Genre Cleanup: markerad källgenre och förhandsrad har bibliotekets accentlinje i {theme} tema");
                CaptureDialog(window,$"genre-ready-{theme}");
                CheckButtonFocus(window,"Genre Cleanup",$"genre-{theme}");
                WpfClick(window,"Verkställ");Settle();
                Check(workspace.History.Next(false)?.Kind=="genre","Genre Cleanup sparar ändringen i ångerhistoriken");
                CaptureDialog(window,$"genre-applied-{theme}");
                window.Close();
            });
            Invoke(workspace,"OpenGenreCleanup");
            cleanup();
            workspace.Undo();
            Check(workspace.History.Next(true)?.Kind=="genre","Genre Cleanup ångras från skalet");
        }
        finally{db.RemoveView(view);db.RemoveRoot(folder);}
    }

    // Samples the rendered fill at the selected row's right edge and compares it with the row text (WCAG 1.4.3).
    static void CheckSelectedText(SW.Window window,Controls.ListBox list,string title)
    {
        SettleWpfRender();
        var row=(Controls.ListBoxItem)list.ItemContainerGenerator.ContainerFromItem(list.SelectedItem);
        var text=WpfVisuals<Controls.TextBlock>(row).First();
        int width=(int)Math.Ceiling(row.ActualWidth),height=(int)Math.Ceiling(row.ActualHeight);
        var visual=new SW.Media.DrawingVisual();
        using(var context=visual.RenderOpen())context.DrawRectangle(new SW.Media.VisualBrush(row),null,new SW.Rect(0,0,width,height));
        var image=new SW.Media.Imaging.RenderTargetBitmap(width,height,96,96,SW.Media.PixelFormats.Pbgra32);
        image.Render(visual);
        var pixel=new byte[4];
        image.CopyPixels(new SW.Int32Rect(width-8,height/2,1,1),pixel,4,0);
        var background=((SW.Media.SolidColorBrush)window.FindResource("SolidBackgroundFillColorBaseBrush")).Color;
        byte Over(byte value,byte under)=>(byte)Math.Min(255,value+under*(255-pixel[3])/255);
        var fill=SW.Media.Color.FromRgb(Over(pixel[2],background.R),Over(pixel[1],background.G),Over(pixel[0],background.B));
        double contrast=Contrast(Blend(((SW.Media.SolidColorBrush)text.Foreground).Color,fill),fill);
        Check(row.IsSelected && contrast>=4.5,$"{title}: markerad rad har läsbar text med kontrast {contrast:0.0}:1");
    }
}
