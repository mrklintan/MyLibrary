using System.Globalization;
using MyLibrary.Data;
using MyLibrary.Shell.Theme;
using MyLibrary.Undo;
using SW = System.Windows;
using Controls = System.Windows.Controls;
using Input = System.Windows.Input;
using WData = System.Windows.Data;
using Ui = Wpf.Ui.Controls;

namespace MyLibrary.Shell.Dialogs;

// Renames genres in bulk: pick source genres and a target genre, preview the affected tracks and write the change to the files.
internal sealed class GenreCleanupWindow : Ui.FluentWindow
{
    const double ToolbarHeight=32;
    static string ResetHint=>UiText.Current["SelectSourceGenresAndATargetGenreToPrevi"];
    static readonly StringComparer Swedish=StringComparer.Create(CultureInfo.GetCultureInfo("sv-SE"),true);

    readonly ILibrary db;
    readonly UndoHistory undoHistory;
    readonly Func<object,Library.SearchQuery?> query;
    readonly Ui.TextBox filter=new(){PlaceholderText=UiText.Current["FilterSourceGenres"],};
    readonly Ui.ListView source=DialogFrame.List(Controls.SelectionMode.Extended);
    readonly Controls.ComboBox target=new(){IsEditable=true,MinWidth=260};
    readonly Controls.ComboBox scope=new(){MinWidth=260};
    readonly Controls.CheckBox quotes=new(){Content=UiText.Current["ShowQuotes"],IsChecked=true,VerticalAlignment=SW.VerticalAlignment.Center,Margin=new SW.Thickness(12,0,0,0)};
    readonly Ui.Button preview=DialogFrame.Secondary(UiText.Current["Preview"]);
    readonly Controls.DataGrid changesGrid=new(){IsReadOnly=true,AutoGenerateColumns=false,CanUserAddRows=false,CanUserDeleteRows=false,
        SelectionMode=Controls.DataGridSelectionMode.Single,SelectionUnit=Controls.DataGridSelectionUnit.FullRow};
    readonly Controls.TextBlock hint=new(){Text=UiText.Current["LoadingGenres"],TextWrapping=SW.TextWrapping.Wrap,Margin=new SW.Thickness(0,12,0,0)};
    readonly Controls.ProgressBar progress=new(){Width=200,Height=4,Minimum=0,Margin=new SW.Thickness(0,12,0,0),HorizontalAlignment=SW.HorizontalAlignment.Left};
    readonly Ui.Button apply=DialogFrame.Primary(UiText.Current["Apply"]);
    readonly Ui.Button cancel=DialogFrame.Secondary(UiText.Current["Cancel"]);

    List<Library.GenreTrack> tracks=[];
    List<Library.GenreCount> genres=[];
    Dictionary<string,int> targetCounts=[];
    Dictionary<string,Library.GenreCount> suggestions=[];
    List<Library.GenreChange> plan=[];
    CancellationTokenSource? cancellation;
    bool busy=true,filling;

    internal bool Updated {get;private set;}
    internal IReadOnlyList<Library.GenreChange> Plan=>plan;
    internal string Hint=>hint.Text;
    internal Controls.ListBox Sources=>source;
    internal Controls.ComboBox Target=>target;
    internal Controls.DataGrid Changes=>changesGrid;

    readonly bool dark;

    GenreCleanupWindow(ILibrary db,UndoHistory undoHistory,bool dark,IReadOnlyList<object> sources,object selected,Func<object,Library.SearchQuery?> query)
    {
        this.db=db;this.undoHistory=undoHistory;this.dark=dark;this.query=query;
        Title=UiText.Current["GenreCleanupText"];
        Width=1100;Height=700;MinWidth=780;MinHeight=440;WindowState=SW.WindowState.Maximized;
        scope.ItemsSource=sources;scope.SelectedItem=selected;
        SW.Automation.AutomationProperties.SetName(filter,UiText.Current["FilterSourceGenresText"]);
        SW.Automation.AutomationProperties.SetName(source,UiText.Current["SourceGenres"]);
        SW.Automation.AutomationProperties.SetName(target,UiText.Current["TargetGenre"]);
        SW.Automation.AutomationProperties.SetName(scope,UiText.Current["SearchInLibrary"]);
        SW.Automation.AutomationProperties.SetName(changesGrid,UiText.Current["TracksInPreview"]);
        SW.Automation.AutomationProperties.SetLiveSetting(hint,SW.Automation.AutomationLiveSetting.Polite);

        source.ItemTemplate=TextTemplate(new WData.Binding{Converter=new Label(item=>SourceLabel((Library.GenreCount)item))});
        target.ItemTemplate=TargetTemplate();
        foreach(var (property,title,weight) in new[]{("Artist","Artist",14),("Title","Titel",19),("Before",UiText.Current["PreviousGenre"],16),("After",UiText.Current["NewGenre"],16),("Path","Sökväg",35)}){
            var binding=new WData.Binding(property);
            if(property is "Before" or "After")binding.Converter=new Label(value=>string.Join(" / ",((string)value).Split(" / ").Select(Display)));
            changesGrid.Columns.Add(new Controls.DataGridTextColumn{Header=UiLabels.Label(title),Binding=binding,
                ElementStyle=Tracks.LibraryList.CellStyle(),MinWidth=property is "Before" or "After"?128:64,
                Width=new Controls.DataGridLength(weight,Controls.DataGridLengthUnitType.Star)});
        }

        // One grid keeps the filter in line with the toolbar and the genre caption in line with the preview's column headers.
        var caption=DialogFrame.Caption(UiText.Current["SourceGenresTracks"]);caption.Margin=new SW.Thickness(0,8,0,4);
        var toolbar=new Controls.WrapPanel{Margin=new SW.Thickness(16,0,0,0)};
        preview.Margin=new SW.Thickness(8,0,0,0);
        // The toolbar line takes the combo boxes' own height so no text is clipped; the filter follows that height even when the toolbar wraps.
        foreach(var control in new SW.FrameworkElement[]{filter,target,scope,preview}){control.MinHeight=ToolbarHeight;control.VerticalAlignment=SW.VerticalAlignment.Stretch;}
        filter.VerticalAlignment=SW.VerticalAlignment.Top;
        filter.SetBinding(HeightProperty,new WData.Binding(nameof(ActualHeight)){Source=target});
        toolbar.Children.Add(Caption(UiText.Current["TargetGenre"],0));toolbar.Children.Add(target);toolbar.Children.Add(preview);toolbar.Children.Add(quotes);
        toolbar.Children.Add(Caption(UiText.Current["Source"],16));toolbar.Children.Add(scope);
        changesGrid.Margin=new SW.Thickness(16,8,0,0);
        var columns=new Controls.Grid();
        columns.ColumnDefinitions.Add(new(){MinWidth=204,Width=new SW.GridLength(1,SW.GridUnitType.Star)});
        columns.ColumnDefinitions.Add(new(){Width=new SW.GridLength(3,SW.GridUnitType.Star)});
        foreach(var height in new[]{SW.GridLength.Auto,SW.GridLength.Auto,new SW.GridLength(1,SW.GridUnitType.Star)})columns.RowDefinitions.Add(new(){Height=height});
        foreach(var (cell,row,column) in new (SW.UIElement,int,int)[]{(filter,0,0),(caption,1,0),(source,2,0),(toolbar,0,1),(changesGrid,1,1)}){
            Controls.Grid.SetRow(cell,row);Controls.Grid.SetColumn(cell,column);columns.Children.Add(cell);
        }
        Controls.Grid.SetRowSpan(changesGrid,2);
        var status=new Controls.StackPanel();
        status.Children.Add(hint);status.Children.Add(progress);
        var body=new Controls.DockPanel();
        Controls.DockPanel.SetDock(status,Controls.Dock.Bottom);
        body.Children.Add(status);body.Children.Add(columns);
        DialogFrame.Compose(this,body,true,apply,cancel);

        quotes.Checked+=(_,_)=>Requote();quotes.Unchecked+=(_,_)=>Requote();
        filter.TextChanged+=(_,_)=>{FilterSources();target.Text="";ResetPreview();};
        source.SelectionChanged+=(_,_)=>{if(busy || filling)return;ResetPreview();SuggestTarget();};
        target.AddHandler(Controls.Primitives.TextBoxBase.TextChangedEvent,new Controls.TextChangedEventHandler((_,_)=>{if(!busy && !filling)ResetPreview();}));
        target.SelectionChanged+=(_,_)=>{if(!busy && !filling)Dispatcher.BeginInvoke(Buttons);};
        source.PreviewKeyDown+=(_,e)=>{
            if(e.Key is Input.Key.Up or Input.Key.Down){ResetPreview();return;}
            if(e.Key!=Input.Key.Enter || Input.Keyboard.Modifiers!=Input.ModifierKeys.None)return;
            e.Handled=true;
            if(!e.IsRepeat)_=apply.IsEnabled?Apply():Preview();
        };
        source.MouseDoubleClick+=(_,e)=>{
            if(e.ChangedButton==Input.MouseButton.Left && Controls.ItemsControl.ContainerFromElement(source,(SW.DependencyObject)e.OriginalSource)!=null)_=Preview();
        };
        changesGrid.PreviewKeyDown+=(_,e)=>{if(e.Key==Input.Key.Enter){e.Handled=true;_=Apply();}};
        preview.Click+=async (_,_)=>await Preview();
        apply.Click+=async (_,_)=>await Apply();
        cancel.Click+=(_,_)=>cancellation?.Cancel();
        scope.SelectionChanged+=async (_,_)=>{if(!busy)await LoadSource();};
        ContentRendered+=async (_,_)=>await LoadSource();
        Closing+=(_,e)=>e.Cancel=busy;
        Buttons();
    }

    static Controls.TextBlock Caption(string text,double left)=>new(){Text=text,VerticalAlignment=SW.VerticalAlignment.Center,Margin=new SW.Thickness(left,0,8,0)};

    static SW.DataTemplate TextTemplate(WData.BindingBase text)
    {
        var block=new SW.FrameworkElementFactory(typeof(Controls.TextBlock));
        block.SetBinding(Controls.TextBlock.TextProperty,text);
        return new SW.DataTemplate{VisualTree=block};
    }

    // The target list shows the genre name with its count right-aligned.
    SW.DataTemplate TargetTemplate()
    {
        var row=new SW.FrameworkElementFactory(typeof(Controls.DockPanel));
        var count=new SW.FrameworkElementFactory(typeof(Controls.TextBlock));
        count.SetValue(Controls.DockPanel.DockProperty,Controls.Dock.Right);
        count.SetValue(SW.FrameworkElement.MarginProperty,new SW.Thickness(16,0,0,0));
        count.SetBinding(Controls.TextBlock.TextProperty,new WData.Binding{Converter=new Label(name=>$"({targetCounts.GetValueOrDefault((string)name):N0})")});
        var name=new SW.FrameworkElementFactory(typeof(Controls.TextBlock));
        name.SetValue(Controls.TextBlock.TextTrimmingProperty,SW.TextTrimming.CharacterEllipsis);
        name.SetBinding(Controls.TextBlock.TextProperty,new WData.Binding{Converter=new Label(value=>Display((string)value))});
        row.AppendChild(count);row.AppendChild(name);
        return new SW.DataTemplate{VisualTree=row};
    }

    string Display(string name)=>quotes.IsChecked==true?"\""+name.Replace("\"","\"\"")+"\"":name;
    string CountLabel(Library.GenreCount genre)=>$"{Display(genre.Name)} ({genre.Count:N0})";
    string SourceLabel(Library.GenreCount genre)=>suggestions.TryGetValue(genre.Name,out var match)?$"{CountLabel(genre)} → {CountLabel(match)}":CountLabel(genre);

    void Requote()
    {
        filling=true;
        try{source.Items.Refresh();target.Items.Refresh();changesGrid.Items.Refresh();}
        finally{filling=false;}
    }

    void Buttons()
    {
        scope.IsEnabled=filter.IsEnabled=source.IsEnabled=target.IsEnabled=!busy;
        preview.IsEnabled=!busy && source.SelectedItems.Count>0 && target.Text.Trim().Length>0;
        apply.IsEnabled=!busy && plan.Count>0;
        cancel.IsEnabled=cancellation!=null;
        progress.Visibility=cancellation!=null || progress.Value>0?SW.Visibility.Visible:SW.Visibility.Hidden;
    }

    void ResetPreview()
    {
        plan=[];changesGrid.ItemsSource=null;progress.Value=0;
        hint.Text=ResetHint;
        Buttons();
    }

    void FilterSources()
    {
        filling=true;
        try{
            source.ItemsSource=genres.Where(g=>g.Name.Contains(filter.Text,StringComparison.OrdinalIgnoreCase))
                .OrderByDescending(g=>suggestions.ContainsKey(g.Name)).ToList();
        }finally{filling=false;}
    }

    async Task RefreshGenres()
    {
        var selection=query(scope.SelectedItem);
        (tracks,genres,suggestions)=await Task.Run(()=>{
            var rows=db.GenreTracks(selection);
            var counts=Library.GenreCounts(rows);
            return (rows,counts,Library.GenreSuggestions(counts));
        });
        FilterSources();
        filling=true;
        try{
            targetCounts=genres.Where(g=>g.Name==g.Name.Trim()).ToDictionary(g=>g.Name,g=>g.Count);
            target.ItemsSource=targetCounts.Keys.Order(Swedish).ToList();
            target.Text="";
        }finally{filling=false;}
    }

    void ShowPlan(List<Library.GenreChange> changes)
    {
        plan=changes;changesGrid.ItemsSource=plan;
        hint.Text=plan.Count==1?UiText.Current["GenreTrack"]:UiText.Format("GenreTracks",plan.Count);
        Buttons();
        FocusSource();
    }

    void FocusSource()
    {
        if(source.ItemContainerGenerator.ContainerFromItem(source.SelectedItem) is SW.UIElement item)item.Focus();
        else source.Focus();
    }

    void SuggestTarget()
    {
        if(source.SelectedItems.Count==1 && source.SelectedItem is Library.GenreCount genre)
            target.Text=suggestions.GetValueOrDefault(genre.Name)?.Name??"";
    }

    void RestoreRow(int row)
    {
        if(row<0 || source.Items.Count==0)return;
        source.SelectedIndex=Math.Min(row,source.Items.Count-1);
        source.ScrollIntoView(source.SelectedItem);
        SuggestTarget();
    }

    void ShowUpdated(List<string> notices)
    {
        string details=string.Join(Environment.NewLine,notices.Take(10).Select(UiLabels.Diagnostic));
        if(notices.Count>10)details+=UiText.Format("MoreFiles",notices.Count-10);
        MessageDialog.Show(this,dark,details+UiText.Current["NNTheGenreListHasBeenUpdated"],UiText.Current["GenreCleanupUpdatedList"],SW.MessageBoxButton.OK,SW.MessageBoxImage.Information);
    }

    internal async Task LoadSource()
    {
        busy=true;ResetPreview();tracks=[];genres=[];FilterSources();target.ItemsSource=null;target.Text="";
        try{await RefreshGenres();ResetPreview();}
        catch(Exception ex){hint.Text=UiLabels.Diagnostic(ex.Message);}
        finally{busy=false;Buttons();}
    }

    internal async Task Preview()
    {
        if(busy || !preview.IsEnabled)return;
        int row=source.SelectedIndex;
        var names=source.SelectedItems.Cast<Library.GenreCount>().Select(g=>g.Name).ToArray();
        string destination=target.Text;
        busy=true;ResetPreview();
        try{
            var affected=Library.GenreSources(tracks,names);
            var changes=Library.PreviewGenres(affected,names,destination);
            var notices=await Task.Run(()=>db.CheckGenreFiles(affected,force:changes.Count==0));
            if(notices.Count>0){
                Updated=true;await RefreshGenres();RestoreRow(row);
                ShowUpdated(notices);
            }else{
                ShowPlan(changes);
                if(changes.Count==0)hint.Text=UiText.Current["TheSelectedTracksAlreadyHaveTheTargetGen"];
            }
        }catch(Exception ex){hint.Text=UiLabels.Diagnostic(ex.Message);}
        finally{busy=false;Buttons();FocusSource();}
    }

    internal async Task Apply()
    {
        if(busy || plan.Count==0)return;
        int resumeRow=source.SelectedIndex;
        busy=true;
        using var stopBatch=new CancellationTokenSource();cancellation=stopBatch;
        var changes=plan;
        progress.Value=0;progress.Maximum=changes.Count;Buttons();
        int completed=0,processed=0;
        var failures=new List<string>();
        IProgress<int> report=new Progress<int>(n=>{if(busy)progress.Value=Math.Min(n,progress.Maximum);});
        try{
            await Task.Run(()=>{
                // One step in the undo history per run; what was written is kept even when the run stops halfway.
                using var recorder=undoHistory.Begin("genre",UiText.Current["GenreCleanupText"]);
                var done=new List<UndoItem>();
                long next=0;
                foreach(var change in changes){
                    if(stopBatch.IsCancellationRequested)break;
                    try{
                        var edit=db.WriteGenreChange(change);
                        var item=UndoItem.Tag(edit.Path,"Genre",edit.Before,edit.After,edit.Version);
                        recorder.Add(item);done.Add(item);completed++;
                    }
                    catch(Exception ex){
                        var track=new Library.GenreTrack(change.Path,change.Artist,change.Title,change.Before);
                        failures.Add(db.CheckGenreFiles([track],force:true).FirstOrDefault()??change.Path+" — "+UiLabels.Diagnostic(ex.Message));
                    }
                    processed++;
                    if(Environment.TickCount64>=next){report.Report(processed);next=Environment.TickCount64+100;}
                }
                if(done.Count>0)recorder.Complete(UndoHistory.TagTitle("Genre",done));
            });
            Updated|=completed>0 || failures.Count>0;
            ResetPreview();
            await RefreshGenres();
            RestoreRow(resumeRow);
            progress.Value=processed;
            hint.Text=UiText.Format("GenreResult",completed,changes.Count,failures.Count);
            if(failures.Count>0)ShowUpdated(failures);
        }catch(Exception ex){hint.Text=UiLabels.Diagnostic(ex.Message);}
        finally{
            busy=false;cancellation=null;Buttons();
            if(resumeRow>=0 && source.SelectedIndex>=0)FocusSource();
        }
    }

    sealed class Label(Func<object,string> format):WData.IValueConverter
    {
        public object Convert(object value,Type targetType,object parameter,CultureInfo culture)=>value==null?"":format(value);
        public object ConvertBack(object value,Type targetType,object parameter,CultureInfo culture)=>WData.Binding.DoNothing;
    }

    internal static bool Run(nint owner,bool dark,ILibrary db,UndoHistory undoHistory,IReadOnlyList<object> sources,object selected,Func<object,Library.SearchQuery?> query)
    {
        var window=new GenreCleanupWindow(db,undoHistory,dark,sources,selected,query);
        WindowTheme.ShowDialog(window,owner,dark);
        return window.Updated;
    }
}
