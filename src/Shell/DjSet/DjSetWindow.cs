using System.ComponentModel;
using System.Data;
using MyLibrary.App;
using MyLibrary.Audio;
using MyLibrary.Data;
using MyLibrary.Search;
using MyLibrary.Shell.Dialogs;
using MyLibrary.Shell.Navigation;
using MyLibrary.Shell.Player;
using MyLibrary.Shell.Tracks;
using MyLibrary.Shell.Workspace;
using AppSettings = MyLibrary.App.Settings;
using SW = System.Windows;
using Controls = System.Windows.Controls;
using Primitives = System.Windows.Controls.Primitives;
using Input = System.Windows.Input;
using Media = System.Windows.Media;
using WData = System.Windows.Data;
using Ui = Wpf.Ui.Controls;

namespace MyLibrary.Shell.DjSet;

// Builds a DJ set: matches for the last track, the set itself and a shared audition player.
internal sealed class DjSetWindow : Ui.FluentWindow
{
    internal sealed record SetRow(int Index,int Number,object Artist,object Titel,object BPM,object Key,object Energi);

    readonly ILibrary db;
    readonly List<DataRow> set=[];
    readonly DataRow? first;
    readonly List<ColumnState> initialColumns;
    readonly Ui.Button sources=DialogFrame.Secondary(UiText.Current["All"]);
    readonly Controls.TreeView sourceTree=new(){MinWidth=360,MaxHeight=420};
    // The BPM slider steps through these percentages; the default is ±4 %.
    static readonly int[] TolerancePercents=[2,4,6,8,16,50];
    readonly Controls.Slider tolerance=new(){Minimum=0,Maximum=5,Value=1,Width=132,TickFrequency=1,IsSnapToTickEnabled=true,
        TickPlacement=Primitives.TickPlacement.BottomRight,VerticalAlignment=SW.VerticalAlignment.Center};
    readonly Controls.TextBlock range=Label("");
    readonly Controls.CheckBox half=new(){Content=UiText.Current["HalfDoubleTime"],VerticalAlignment=SW.VerticalAlignment.Center,Margin=new SW.Thickness(8,0,0,0)};
    readonly Controls.CheckBox noBpm=new(){Content=UiText.Current["NoBPM"],ToolTip=UiText.Current["IncludeTracksWithoutBPM"],VerticalAlignment=SW.VerticalAlignment.Center,Margin=new SW.Thickness(8,0,0,0)};
    readonly Ui.Button mixes=DialogFrame.Secondary(UiText.Current["MixStyle"]);
    readonly Ui.Button energy=DialogFrame.Secondary(UiText.Current["Energy"]);
    readonly Controls.ComboBox genre=new(){IsEditable=true,IsTextSearchEnabled=false,StaysOpenOnEdit=true,MinWidth=200,VerticalAlignment=SW.VerticalAlignment.Center};
    readonly Controls.WrapPanel chips=new(){VerticalAlignment=SW.VerticalAlignment.Center};
    readonly LibraryList hits=new();
    readonly Ui.Button add=DialogFrame.Secondary(UiText.Current["Add"]);
    readonly Ui.Button columns=DialogFrame.Secondary(UiText.Current["Columns"]);
    readonly Ui.Button restart=DialogFrame.Secondary(UiText.Current["ResetToFirstTrack"]);
    readonly Controls.TextBlock message=Label("",16);
    readonly Controls.DataGrid setGrid=new(){IsReadOnly=true,AutoGenerateColumns=false,CanUserAddRows=false,CanUserDeleteRows=false,
        CanUserReorderColumns=false,SelectionMode=Controls.DataGridSelectionMode.Single,SelectionUnit=Controls.DataGridSelectionUnit.FullRow,
        AllowDrop=true};
    readonly Controls.TextBlock total=Label("",0);
    readonly Ui.TextBox playlistName=new(){PlaceholderText=UiText.Current["PlaylistName"],MinWidth=220,Margin=new SW.Thickness(16,0,8,0)};
    readonly Ui.Button save=DialogFrame.Primary(UiText.Current["SavePlaylist"]);
    readonly PreviewPlayer player;
    readonly HashSet<MixStyle> styles=MixStyle.All.Where(s=>s.Basic).ToHashSet();
    readonly HashSet<int> energies=[];
    readonly HashSet<string> genres=new(StringComparer.CurrentCultureIgnoreCase);
    readonly Primitives.Popup popup=new(){StaysOpen=false,Placement=Primitives.PlacementMode.Bottom};
    static readonly HashSet<long> NoIds=[];
    FolderNode source=null!;
    string[] genreChoices=[];
    string[] original;
    string? cued;
    long? savedId;
    DataTable? library;
    bool customEnergy,updatingGenres,closed,setDescending,noKey,noEnergy,cueFresh;
    int energyMargin=1;
    int revision,matchRevision;
    (SW.UIElement? Owner,long Tick) lastClosed;
    internal event Action<long>? PlaylistSaved;

    internal LibraryList Hits=>hits;
    internal Controls.DataGrid SetList=>setGrid;
    internal PreviewPlayer Player=>player;
    internal Controls.ComboBox Genre=>genre;
    internal Controls.CheckBox NoBpm=>noBpm;
    internal Controls.TextBlock Range=>range;
    internal Controls.Panel Chips=>chips;
    internal Ui.Button SourceButton=>sources;
    internal Controls.TreeView SourceTree=>sourceTree;
    internal Ui.Button MixesButton=>mixes;
    internal Ui.Button EnergyButton=>energy;
    internal Primitives.Popup Flyout=>popup;
    internal Controls.TextBox PlaylistName=>playlistName;
    internal Ui.Button SaveButton=>save;
    internal string Message=>message.Text;
    internal FolderNode Selected=>source;
    internal bool Ready=>library!=null && hits.IsEnabled;

    // folders is the library tree of the main window and selectedKey its selected node.
    readonly string[] hiddenRoots;
    internal DjSetWindow(ILibrary db,string path,IReadOnlyList<FolderEntry> folders,string selectedKey,AppSettings state,Func<IPreviewAudio> createAudio,long? playlistId=null,string name="")
    {
        hiddenRoots=state.HiddenLibraries.Where(key=>LibraryScope.Parse(key).Id==null).ToArray();
        this.db=db;initialColumns=[..state.Columns];savedId=playlistId;
        var request=playlistId is long id
            ? Library.InPlaylistOrder(Library.BuildQuery("",false,[],collection:id,media:true,showMissing:true),id)
            : Library.BuildQuery("",true,[],paths:[path],media:true);
        var start=db.Query(request);
        if(!playlistId.HasValue && start.Rows.Count==0)throw new InvalidOperationException(UiText.Current["TheTrackIsNoLongerIndexed"]);
        set.AddRange(start.AsEnumerable());first=set.FirstOrDefault();
        if(first!=null)genres.UnionWith(DjSetMatcher.Genres(first));
        original=Paths();
        playlistName.Text=name;playlistName.IsReadOnly=playlistId.HasValue;
        Title=playlistId.HasValue?UiText.Current["EditPlaylistText"]+name:UiText.Current["CreateDJSet"];
        Width=1160;Height=800;MinWidth=790;MinHeight=640;
        WindowStartupLocation=SW.WindowStartupLocation.CenterOwner;
        player=new PreviewPlayer(createAudio());
        player.Failed+=error=>message.Text=error;
        hits.ShowPlayerStatus(player);
        PlayingIndicator.Attach(setGrid,player,item=>item is SetRow row && row.Index<set.Count?(string)set[row.Index]["Sökväg"]:null);

        sources.MinWidth=220;sources.MaxWidth=360;sources.HorizontalContentAlignment=SW.HorizontalAlignment.Left;
        ((Controls.TextBlock)sources.Content).TextTrimming=SW.TextTrimming.CharacterEllipsis;
        SW.Automation.AutomationProperties.SetName(tolerance,UiText.Current["BPMTolerance"]);
        SW.Automation.AutomationProperties.SetName(genre,UiText.Current["Genre"]);
        SW.Automation.AutomationProperties.SetName(hits.List,UiText.Current["SearchResults"]);
        SW.Automation.AutomationProperties.SetName(setGrid,UiText.Current["Playlist"]);
        SW.Automation.AutomationProperties.SetName(playlistName,UiText.Current["PlaylistName"]);
        SW.Automation.AutomationProperties.SetLiveSetting(message,SW.Automation.AutomationLiveSetting.Polite);
        hits.List.SelectionMode=Controls.DataGridSelectionMode.Single;
        hits.List.IsReadOnly=true;

        var filters=Row(Label(UiText.Current["Library"],0),sources,Label("BPM",16),tolerance,range,half,noBpm,Spaced(mixes,16),Spaced(energy,8));
        var genreBar=Row(Label(UiText.Current["Genre"],0),genre,chips);
        var actions=Row(add,Spaced(columns,8),Spaced(restart,8),message);
        var footer=Row(total,playlistName,save);
        var body=new Controls.Grid{Margin=new SW.Thickness(16,8,16,8)};
        foreach(var height in new[]{0,0,0,3,0,2,0})
            body.RowDefinitions.Add(new Controls.RowDefinition{Height=height==0?SW.GridLength.Auto:new SW.GridLength(height,SW.GridUnitType.Star)});
        SW.UIElement[] rows=[filters,genreBar,DialogFrame.Caption(UiText.Current["SearchResults"]),hits,actions,setGrid,footer];
        for(int i=0;i<rows.Length;i++){Controls.Grid.SetRow(rows[i],i);body.Children.Add(rows[i]);}
        genreBar.Margin=actions.Margin=footer.Margin=new SW.Thickness(0,8,0,8);

        var layout=new Controls.DockPanel();
        var titleBar=new Ui.TitleBar{ShowMinimize=false};
        titleBar.SetBinding(Ui.TitleBar.TitleProperty,new WData.Binding(nameof(Title)){Source=this});
        Controls.DockPanel.SetDock(titleBar,Controls.Dock.Top);layout.Children.Add(titleBar);
        Controls.DockPanel.SetDock(player,Controls.Dock.Bottom);layout.Children.Add(player);
        layout.Children.Add(body);
        Content=layout;

        InstallSetList();
        hits.List.PreviewKeyDown+=(_,e)=>{
            if(Input.Keyboard.Modifiers!=Input.ModifierKeys.None)return;
            if(e.Key==Input.Key.Space){e.Handled=true;if(library!=null)Audition(SelectedHit);}
            else if(e.Key==Input.Key.Enter){e.Handled=true;Append();}
        };
        hits.List.MouseDoubleClick+=(_,e)=>{if(LibraryList.CellAt(e.OriginalSource)!=null)Append();};
        hits.List.PreviewMouseRightButtonUp+=(_,e)=>{if(LibraryList.InHeader(e.OriginalSource)){e.Handled=true;ShowColumns(hits.List);}};
        columns.Click+=(_,_)=>ShowColumns(columns);
        add.Click+=(_,_)=>Append();
        restart.Click+=(_,_)=>{if(first!=null)set.Add(first);RefreshSet();};
        save.Click+=(_,_)=>SavePlaylist();
        genre.DropDownClosed+=(_,_)=>{if(!updatingGenres && genre.SelectedItem!=null)ChooseGenre(genre.SelectedItem);};
        genre.AddHandler(Primitives.TextBoxBase.TextChangedEvent,new Controls.TextChangedEventHandler((_,_)=>{
            if(updatingGenres || genre.SelectedItem!=null)return;
            SetGenreChoices(genre.Text);
            genre.IsDropDownOpen=genre.IsKeyboardFocusWithin && genre.Items.Count>0;
        }));
        genre.PreviewKeyDown+=(_,e)=>{if(e.Key==Input.Key.Enter){e.Handled=true;ChooseGenre(genre.SelectedItem);}};
        DialogFrame.OnToggle(noBpm,RefreshMatches);
        // A selected playlist track is shown in an idle player and one Play starts it, also over a playing hit; Space still auditions from 30 %.
        setGrid.SelectionChanged+=(_,_)=>{
            cued=setGrid.SelectedItem is SetRow row?(string)set[row.Index]["Sökväg"]:null;
            if(cued==null || player.IsPlaying || string.Equals(player.Track,cued,StringComparison.OrdinalIgnoreCase))return;
            try{player.LoadTrack(cued);cueFresh=true;}catch(Exception ex){message.Text=UiLabels.Diagnostic(ex.Message);}
        };
        player.Playing+=()=>cueFresh=false;
        player.UseTrackSelection(()=>{
            if(cued!=null && !string.Equals(player.Track,cued,StringComparison.OrdinalIgnoreCase)){player.LoadTrack(cued);player.StartAt(0);}
            else player.Toggle();
        });
        tolerance.ValueChanged+=(_,_)=>RefreshMatches();
        DialogFrame.OnToggle(half,RefreshMatches);
        mixes.Click+=(_,_)=>Toggle(mixes,MixesPanel);
        energy.Click+=(_,_)=>Toggle(energy,EnergyPanel);
        sources.Click+=(_,_)=>Toggle(sources,()=>sourceTree);
        popup.PreviewKeyDown+=(_,e)=>{
            if(e.Key!=Input.Key.Escape)return;
            e.Handled=true;var owner=popup.PlacementTarget;popup.IsOpen=false;owner?.Focus();
        };
        popup.Closed+=(_,_)=>{
            lastClosed=(popup.PlacementTarget,Environment.TickCount64);
            if(popup.Child is Controls.Border border)border.Child=null;
            popup.Child=null;
        };
        PopulateSources(folders,selectedKey);
        player.SeekWithArrows(this);
        Loaded+=async (_,_)=>await LoadSource();
        Closed+=(_,_)=>{closed=true;popup.IsOpen=false;player.Dispose();};
        RefreshSet();RefreshChips();
    }

    static Controls.TextBlock Label(string text,double left=8)=>new(){Text=text,VerticalAlignment=SW.VerticalAlignment.Center,Margin=new SW.Thickness(left,0,8,0)};
    static T Spaced<T>(T element,double left) where T:SW.FrameworkElement{element.Margin=new SW.Thickness(left,0,0,0);return element;}
    static Controls.WrapPanel Row(params SW.UIElement[] children)
    {
        var row=new Controls.WrapPanel{VerticalAlignment=SW.VerticalAlignment.Center};
        foreach(var child in children)row.Children.Add(child);
        return row;
    }
    static T? Ancestor<T>(object? source) where T:SW.DependencyObject
    {
        for(var node=source as SW.DependencyObject;node!=null;
            node=node is Media.Visual or Media.Media3D.Visual3D?Media.VisualTreeHelper.GetParent(node):SW.LogicalTreeHelper.GetParent(node))
            if(node is T match)return match;
        return null;
    }

    // One flyout at a time below its button. A click outside or Escape closes it; a click on its own button toggles it.
    void Toggle(Ui.Button owner,Func<SW.FrameworkElement> content)
    {
        if(popup.IsOpen){bool same=popup.PlacementTarget==owner;popup.IsOpen=false;if(same)return;}
        else if(lastClosed.Owner==owner && Environment.TickCount64-lastClosed.Tick<300)return;
        var child=content();
        var border=new Controls.Border{Child=child,Padding=new SW.Thickness(8),BorderThickness=new SW.Thickness(1),CornerRadius=new SW.CornerRadius(6)};
        border.SetResourceReference(Controls.Border.BackgroundProperty,"SolidBackgroundFillColorBaseBrush");
        border.SetResourceReference(Controls.Border.BorderBrushProperty,"ControlStrokeColorDefaultBrush");
        border.SetResourceReference(SW.Documents.TextElement.ForegroundProperty,"TextFillColorPrimaryBrush");
        popup.PlacementTarget=owner;popup.Child=border;popup.IsOpen=true;
        Dispatcher.BeginInvoke(()=>{
            if(child==sourceTree && Container(source) is {} item){item.BringIntoView();item.Focus();}
            else child.MoveFocus(new Input.TraversalRequest(Input.FocusNavigationDirection.First));
        },SW.Threading.DispatcherPriority.Input);
    }

    // The tree reuses the folder pane's nodes and templates; the default is the nearest library or root above the main window's selection.
    void PopulateSources(IReadOnlyList<FolderEntry> folders,string selectedKey)
    {
        var roots=folders.Select(entry=>new FolderNode(entry,"")).ToArray();
        sourceTree.ItemsSource=roots;
        sourceTree.SetResourceReference(Controls.ItemsControl.ItemTemplateProperty,"ShellFolderTemplate");
        sourceTree.SetResourceReference(Controls.ItemsControl.ItemContainerStyleProperty,"ShellFolderItem");
        SW.Automation.AutomationProperties.SetName(sourceTree,UiText.Current["Library"]);
        var all=roots[0];
        var tops=all.Children.Where(n=>LibraryScope.Parse(n.Key).Id==null).ToArray();
        var chosen=(PathTo(selectedKey)??[]).Skip(1).Reverse().FirstOrDefault(n=>tops.Contains(n) || LibraryScope.Parse(n.Key) is ({},""));
        if(chosen==null && first!=null)chosen=tops.Where(n=>Library.UnderRoot((string)first["Sökväg"],n.Key)).MaxBy(n=>n.Key.Length);
        all.IsExpanded=true;source=all;
        SelectSource(chosen??all);
        sourceTree.PreviewMouseLeftButtonUp+=(_,e)=>{
            if(Ancestor<Primitives.ToggleButton>(e.OriginalSource)==null && Ancestor<Controls.TreeViewItem>(e.OriginalSource) is {DataContext:FolderNode node})Commit(node);
        };
        sourceTree.KeyDown+=(_,e)=>{
            if(e.Key==Input.Key.Enter && sourceTree.SelectedItem is FolderNode node){e.Handled=true;Commit(node);}
        };
    }
    // The chain from Alla Bibliotek down to the node with the key, or null.
    FolderNode[]? PathTo(string key)
    {
        static FolderNode[]? Find(FolderNode node,string key)=>string.Equals(node.Key,key,StringComparison.OrdinalIgnoreCase) ? [node] :
            node.Children.Select(child=>Find(child,key)).FirstOrDefault(path=>path!=null) is {} below ? [node,..below] : null;
        return ((IEnumerable<FolderNode>)sourceTree.ItemsSource).Select(node=>Find(node,key)).FirstOrDefault(path=>path!=null);
    }
    Controls.TreeViewItem? Container(FolderNode node)
    {
        Controls.ItemsControl parent=sourceTree;
        foreach(var step in PathTo(node.Key)??[]){
            if(parent.ItemContainerGenerator.ContainerFromItem(step) is not Controls.TreeViewItem item)return null;
            parent=item;
        }
        return parent as Controls.TreeViewItem;
    }
    void SelectSource(FolderNode node)
    {
        var path=PathTo(node.Key)??[node];
        foreach(var parent in path[..^1])parent.IsExpanded=true;
        source.IsSelected=false;
        source=node;node.IsSelected=true;
        string hint=node.Hint.Length>0?node.Hint:string.Join("\\",path.Skip(1).Select(n=>n.Name).DefaultIfEmpty(node.Name));
        DialogFrame.Relabel(sources,node.Name+"  ▾");
        SW.Automation.AutomationProperties.SetName(sources,UiText.Current["ChooseLibrary"]);
        SW.Automation.AutomationProperties.SetHelpText(sources,hint);
        sources.ToolTip=hint;
    }
    internal async void Commit(FolderNode node)
    {
        SelectSource(node);
        popup.IsOpen=false;
        sources.Focus();
        await LoadSource();
    }

    async Task LoadSource()
    {
        var selected=source;
        int version=++revision;
        library=null;hits.IsEnabled=false;add.IsEnabled=false;message.Text=UiText.Current["LoadingLibrary"];
        try{
            var (rows,choices)=await Task.Run(()=>{
                var data=db.Query(LibraryScope.Query(selected.Key,"",true,[],NoIds,NoIds,hiddenRoots:hiddenRoots));
                var names=data.AsEnumerable().SelectMany(DjSetMatcher.Genres).Distinct(StringComparer.CurrentCultureIgnoreCase).OrderBy(s=>s).ToArray();
                return (data,names);
            });
            if(closed || version!=revision)return;
            library=rows;genreChoices=choices;SetGenreChoices("");RefreshMatches();
        }catch(Exception ex){if(!closed && version==revision)message.Text=UiLabels.Diagnostic(ex.Message);}
    }

    void SetGenreChoices(string typed)
    {
        updatingGenres=true;
        try{
            var matches=genreChoices.Where(s=>s.Contains(typed,StringComparison.CurrentCultureIgnoreCase)).ToArray();
            genre.ItemsSource=typed.Trim().Length>0 && matches.Length>1?(object[])[new AllMatches(matches.Length),..matches]:matches;
            genre.SelectedItem=null;
            genre.Text=typed;
            if(genre.Template?.FindName("PART_EditableTextBox",genre) is Controls.TextBox box)box.CaretIndex=typed.Length;
        }finally{updatingGenres=false;}
    }
    // Like Excel's "add current selection to filter": the first choice adds every genre in the filtered list.
    internal sealed record AllMatches(int Count){public override string ToString()=>UiText.Format("AddMatches",Count);}
    void ChooseGenre(object? choice)
    {
        if(choice is not AllMatches){AddGenre(choice as string ?? genre.Text);return;}
        var names=genre.Items.OfType<string>().ToArray();
        Dispatcher.BeginInvoke(()=>{if(!closed)SetGenreChoices("");});
        if(names.Count(genres.Add)>0){RefreshChips();RefreshMatches();}
    }
    void AddGenre(string choice)
    {
        var name=genre.Items.OfType<string>().FirstOrDefault(s=>genres.Comparer.Equals(s,choice.Trim()));
        if(name==null)return;
        Dispatcher.BeginInvoke(()=>{if(!closed)SetGenreChoices("");});
        if(genres.Add(name)){RefreshChips();RefreshMatches();}
    }
    void RefreshChips()
    {
        chips.Children.Clear();
        foreach(var name in genres)
            chips.Children.Add(DialogFrame.Chip(name,UiText.Current["Remove"]+name,()=>{genres.Remove(name);RefreshChips();RefreshMatches();}));
    }

    void RefreshSet()
    {
        setGrid.ItemsSource=set.Select((row,i)=>new SetRow(i,i+1,row["Artist"],row["Titel"],row["BPM"],row["Key"],row["Energi"])).ToList();
        if(setDescending)SortSet(ListSortDirection.Descending);
        long seconds=set.Sum(r=>r["Längd"] is long n?Math.Max(0,n):0);
        total.Text=set.Count==1?UiText.Format("SingleTrackTotal",TimeSpan.FromSeconds(seconds)):UiText.Format("PlaylistTotal",set.Count,TimeSpan.FromSeconds(seconds));
        restart.Visibility=set.Count==0 && first!=null?SW.Visibility.Visible:SW.Visibility.Collapsed;
        save.IsEnabled=set.Count>0 || savedId.HasValue;
        if(!customEnergy){
            int baseEnergy=set.Count==0?0:DjSetMatcher.Energy(set[^1]);
            energies.Clear();energies.UnionWith(Enumerable.Range(1,10).Where(n=>baseEnergy==0 || Math.Abs(n-baseEnergy)<=energyMargin));
        }
        RefreshMatches();
    }
    internal void SortSet(ListSortDirection direction)
    {
        setGrid.Items.SortDescriptions.Clear();
        setGrid.Items.SortDescriptions.Add(new SortDescription(nameof(SetRow.Number),direction));
        setGrid.Columns.Single(c=>c.SortMemberPath==nameof(SetRow.Number)).SortDirection=direction;
        setDescending=direction==ListSortDirection.Descending;
    }

    async void RefreshMatches()
    {
        int percent=TolerancePercents[(int)tolerance.Value];
        decimal bpm=set.Count==0?0:DjSetMatcher.Bpm(set[^1]);
        var include=new DjSetMissing(noBpm.IsChecked==true,noKey,noEnergy);
        range.Text=bpm==0?$"±{percent} %":$"±{percent} % · {bpm*(100-percent)/100:0.#}–{bpm*(100+percent)/100:0.#} BPM";
        DialogFrame.Relabel(energy,UiText.Current["EnergyText"]+(energies.Count==10?UiText.Current["All"]:string.Join(", ",energies.Order()))+(include.Energy?UiText.Current["NoEnergy"]:"")+" ▾");
        DialogFrame.Relabel(mixes,UiText.Format("MixCount",styles.Count,include.Key?UiText.Current["NoKey"]:""));
        if(library==null)return;
        var layout=hits.List.Columns.Count>0?hits.CaptureLayout():initialColumns;
        var sort=hits.SortState;
        int current=++matchRevision;
        var data=library;
        var tracks=set.ToArray();
        var mixStyles=styles.ToHashSet();
        var levels=energies.ToHashSet();
        var tags=genres.ToHashSet(genres.Comparer);
        bool halfTime=half.IsChecked==true;
        add.IsEnabled=false;
        message.Text=UiText.Current["FindingTracks"];
        (DataTable,int) Match(){
            var matches=DjSetMatcher.Match(data,tracks,percent,halfTime,mixStyles,levels,tags,out int skipped,include);
            if(tracks.Length==0)foreach(DataRow row in data.Rows)matches.Rows.Add(row.ItemArray);
            return (matches,skipped);
        }
        try{
            if(data.Rows.Count<512){var (rows,excluded)=Match();Apply(rows,excluded);}
            else{
                hits.IsEnabled=false;
                var (rows,excluded)=await Task.Run(Match);
                Apply(rows,excluded);
            }
        }catch(Exception ex){if(!closed && current==matchRevision && data==library)message.Text=UiLabels.Diagnostic(ex.Message);}
        void Apply(DataTable rows,int excluded)
        {
            if(closed || current!=matchRevision || data!=library)return;
            hits.IsEnabled=true;
            hits.Bind(rows);
            hits.ApplyLayout(layout);
            if(layout.Count==0)
                foreach(var name in new[]{"Energi","BPM","Key","Titel","Artist"})hits.Column(name)!.DisplayIndex=0;
            if(!layout.Any(c=>c.Name=="Mix-stil"))
                foreach(var name in new[]{"Energiskillnad","BPM-skillnad","Mix-stil"})hits.Column(name)!.DisplayIndex=0;
            if(sort is var (field,descending))hits.Sort(field,descending);
            hits.SelectFirst();
            add.IsEnabled=rows.Rows.Count>0;
            bool keyMissing=set.Count>0 && Camelot.Parse(set[^1]["Key"].ToString())==null,bpmMissing=set.Count>0 && bpm==0;
            bool energyMissing=set.Count>0 && DjSetMatcher.Energy(set[^1])==0;
            string[] blocked=[..keyMissing && !include.Key?[UiText.Current["KeyEnableIncludeTracksWithoutAKeyUnderMi"]]:Array.Empty<string>(),
                ..bpmMissing && !include.Bpm?[UiText.Current["BPMEnableNoBPM"]]:Array.Empty<string>()];
            if(set.Count==0){message.Text=UiText.Current["ChooseAStartingTrack"];return;}
            if(blocked.Length>0){message.Text=UiText.Current["TheReferenceTrackIsMissing"]+Join(blocked)+".";return;}
            string[] notCompared=[..keyMissing?[UiText.Current["KeyText"]]:Array.Empty<string>(),..bpmMissing?["BPM"]:Array.Empty<string>(),..energyMissing?[UiText.Current["EnergyTextText"]]:Array.Empty<string>()];
            string[] strict=[..include.Key?Array.Empty<string>():[UiText.Current["KeyText"]],..include.Bpm?Array.Empty<string>():["BPM"],..include.Energy?Array.Empty<string>():[UiText.Current["EnergyTextText"]]];
            string status=(rows.Rows.Count==0?UiText.Current["NoMatchesIncreaseBPMToleranceOrSelectMor"]:rows.Rows.Count==1?UiText.Current["SingleMatch"]:UiText.Format("MatchCount",rows.Rows.Count))
                +(notCompared.Length>0?UiText.Format("NotCompared",Join(notCompared)):"");
            message.Text=excluded==0?status:excluded==1?UiText.Format("ExcludedTrack",status,string.Join("/",strict))
                :UiText.Format("ExcludedTracks",status,excluded,string.Join("/",strict));
        }
    }

    static string Join(string[] parts)=>parts.Length<2?string.Concat(parts):string.Join(", ",parts[..^1])+UiText.Current["And"]+parts[^1];
    string[] Paths()=>set.Select(row=>(string)row["Sökväg"]).ToArray();
    void SavePlaylist()
    {
        if(string.IsNullOrWhiteSpace(playlistName.Text)){message.Text=UiText.Current["EnterAPlaylistName"];playlistName.Focus();return;}
        var tracks=Paths();
        try{
            long id=db.SaveDjPlaylist(playlistName.Text,tracks,savedId,original);
            savedId=id;original=tracks;playlistName.IsReadOnly=true;
            Title=UiText.Current["EditPlaylistText"]+playlistName.Text.Trim();
            PlaylistSaved?.Invoke(id);
            message.Text=UiText.Current["PlaylistSavedInLibrary"];
        }catch(Microsoft.Data.Sqlite.SqliteException ex) when(ex.SqliteExtendedErrorCode==2067){
            message.Text=UiText.Current["NameAlreadyInUseChooseAnother"];playlistName.Focus();
        }catch(Exception ex){message.Text=UiLabels.Diagnostic(ex.Message);}
    }
    DataRow? SelectedHit=>(hits.List.SelectedItem as DataRowView)?.Row;
    void Append(){if(hits.IsEnabled && library!=null && SelectedHit is {} row){set.Add(row);RefreshSet();}}
    // Space toggles the loaded track, or starts another one from 30 %.
    void Audition(DataRow? row)
    {
        if(row==null)return;
        try{
            var path=(string)row["Sökväg"];
            bool loaded=string.Equals(player.Track,path,StringComparison.OrdinalIgnoreCase);
            if(loaded && !cueFresh)player.Toggle();
            else{if(!loaded)player.LoadTrack(path);player.StartAt(.30);}
            cued=null;
        }catch(Exception ex){message.Text=UiLabels.Diagnostic(ex.Message);}
    }

    void ShowColumns(SW.FrameworkElement owner)
    {
        if(hits.List.Columns.Count==0)return;
        var menu=new Controls.ContextMenu{PlacementTarget=owner,Placement=owner==columns?Primitives.PlacementMode.Bottom:Primitives.PlacementMode.MousePoint};
        int visible=hits.VisibleColumns.Count();
        foreach(var column in hits.List.Columns.OrderBy(c=>c.DisplayIndex)){
            bool shown=column.Visibility==SW.Visibility.Visible;
            var item=new Controls.MenuItem{Header=UiLabels.Label(LibraryList.Name(column)),IsCheckable=true,IsChecked=shown,IsEnabled=!shown || visible>1};
            item.Click+=(_,_)=>column.Visibility=item.IsChecked?SW.Visibility.Visible:SW.Visibility.Collapsed;
            menu.Items.Add(item);
        }
        menu.IsOpen=true;
    }

    SW.FrameworkElement MixesPanel()
    {
        var body=new Controls.StackPanel{MinWidth=280};
        body.Children.Add(MissingBox(UiText.Current["IncludeTracksWithoutAKey"],noKey,value=>noKey=value));
        var key=set.Count==0?null:Camelot.Parse(set[^1]["Key"].ToString());
        foreach(bool basic in new[]{true,false}){
            var members=MixStyle.All.Where(s=>s.Basic==basic).ToArray();
            var group=new Controls.CheckBox{Content=basic?UiText.Current["Basic"]:UiText.Current["Advanced"],IsThreeState=true,Margin=new SW.Thickness(0,4,0,2)};
            var boxes=new List<(Controls.CheckBox Box,MixStyle Style)>();
            void Sync(){
                int count=members.Count(styles.Contains);
                group.IsChecked=count==0?false:count==members.Length?true:null;
                foreach(var (box,style) in boxes)box.IsChecked=styles.Contains(style);
            }
            group.Click+=(_,_)=>{
                if(members.All(styles.Contains))styles.ExceptWith(members);else styles.UnionWith(members);
                Sync();RefreshMatches();
            };
            body.Children.Add(group);
            foreach(var style in members){
                var rule=UiLabels.Label(style.Name)+" · "+string.Join("/",style.Steps.Select(step=>step.ToString("+0;-0;0")))+
                    (style.Swap?UiText.Current["AndSwitchLetter"]:UiText.Current["WithTheSameLetter"]);
                if(style==MixStyle.All[0])rule+=UiText.Current["ConsecutiveTracksInTheSameKeyFormAPowerB"];
                var box=new Controls.CheckBox{Content=UiLabels.Label(style.Name),MinWidth=170,VerticalAlignment=SW.VerticalAlignment.Center};
                var line=new Controls.StackPanel{Orientation=Controls.Orientation.Horizontal,Margin=new SW.Thickness(24,1,0,1),ToolTip=rule};
                line.Children.Add(box);
                if(key is {} from)foreach(var target in style.Targets(from))line.Children.Add(KeyBadge(target));
                box.Click+=(_,_)=>{if(!styles.Add(style))styles.Remove(style);Sync();RefreshMatches();};
                boxes.Add((box,style));
                body.Children.Add(line);
            }
            Sync();
        }
        return body;
    }
    static SW.FrameworkElement KeyBadge(Camelot key)=>new Controls.Border{
        Background=DjBadges.Frozen(DjBadges.KeyColor(key)),CornerRadius=new SW.CornerRadius(3),Padding=new SW.Thickness(6,1,6,1),
        Margin=new SW.Thickness(4,0,0,0),VerticalAlignment=SW.VerticalAlignment.Center,
        Child=new Controls.TextBlock{Text=key.ToString(),Foreground=DjBadges.Text}};

    // The flyouts are rebuilt on every open, so their "without value" choice lives in a field.
    Controls.CheckBox MissingBox(string text,bool value,Action<bool> changed)
    {
        var box=new Controls.CheckBox{Content=text,IsChecked=value,Margin=new SW.Thickness(0,0,0,6)};
        DialogFrame.OnToggle(box,()=>{changed(box.IsChecked==true);RefreshMatches();});
        return box;
    }

    SW.FrameworkElement EnergyPanel()
    {
        var body=new Controls.StackPanel{MinWidth=160};
        body.Children.Add(MissingBox(UiText.Current["IncludeTracksWithoutEnergy"],noEnergy,value=>noEnergy=value));
        var margins=new Controls.StackPanel{Orientation=Controls.Orientation.Horizontal};
        void Mark()
        {
            foreach(var button in margins.Children.OfType<Ui.Button>())
                button.Appearance=!customEnergy && (int)button.Tag==energyMargin?Ui.ControlAppearance.Primary:Ui.ControlAppearance.Secondary;
        }
        var boxes=new List<(Controls.CheckBox Box,int Value)>();
        foreach(int value in Enumerable.Range(1,10)){
            var box=new Controls.CheckBox{Content=value.ToString(),IsChecked=energies.Contains(value),Margin=new SW.Thickness(0,1,0,1)};
            box.Click+=(_,_)=>{customEnergy=true;Mark();if(box.IsChecked==true)energies.Add(value);else energies.Remove(value);RefreshMatches();};
            boxes.Add((box,value));body.Children.Add(box);
        }
        body.Children.Add(DialogFrame.Caption(UiText.Current["FollowReferenceTrack"]));
        foreach(int margin in new[]{1,2,3}){
            var reset=DialogFrame.Secondary($"±{margin}");
            reset.Margin=new SW.Thickness(0,0,6,0);
            reset.Tag=margin;
            SW.Automation.AutomationProperties.SetName(reset,UiText.Format("FollowMargin",margin));
            reset.Click+=(_,_)=>{
                customEnergy=false;energyMargin=margin;RefreshSet();
                foreach(var (box,value) in boxes)box.IsChecked=energies.Contains(value);
                Mark();
            };
            margins.Children.Add(reset);
        }
        body.Children.Add(margins);
        Mark();
        return body;
    }

    void InstallSetList()
    {
        setGrid.Columns.Add(IconColumn(UiText.Current["Move"],Ui.SymbolRegular.ReOrderDotsVertical24,false));
        foreach(var (field,header,width) in new[]{(nameof(SetRow.Number),"#",56.0),("Artist","Artist",0),("Titel","Titel",0),("BPM","BPM",75),("Key","Key",88),("Energi","Energi",75)}){
            var text=LibraryList.CellStyle();
            text.Setters.Add(new SW.Setter(SW.FrameworkElement.VerticalAlignmentProperty,SW.VerticalAlignment.Center));
            if(field==nameof(SetRow.Number))text.Setters.Add(new SW.Setter(Controls.TextBlock.TextAlignmentProperty,SW.TextAlignment.Right));
            if(field=="Key"){
                text.Setters.Add(new SW.Setter(Controls.TextBlock.BackgroundProperty,new WData.Binding(field){Converter=KeyBrush.Fill}));
                text.Setters.Add(new SW.Setter(Controls.TextBlock.ForegroundProperty,new WData.Binding(field){Converter=KeyBrush.Label}));
                text.Setters.Add(new SW.Setter(Controls.TextBlock.PaddingProperty,new SW.Thickness(6,2,6,2)));
                text.Setters.Add(new SW.Setter(SW.FrameworkElement.HorizontalAlignmentProperty,SW.HorizontalAlignment.Left));
            }
            setGrid.Columns.Add(new Controls.DataGridTextColumn{Header=UiLabels.Label(header),Binding=new WData.Binding(field),SortMemberPath=field,
                CanUserSort=field==nameof(SetRow.Number),ElementStyle=text,
                Width=width==0?new Controls.DataGridLength(1,Controls.DataGridLengthUnitType.Star):new Controls.DataGridLength(width)});
        }
        setGrid.Columns.Add(IconColumn(UiText.Current["RemoveText"],Ui.SymbolRegular.Delete24,true));
        setGrid.Sorting+=(_,e)=>{
            e.Handled=true;
            SortSet(e.Column.SortDirection==ListSortDirection.Ascending?ListSortDirection.Descending:ListSortDirection.Ascending);
        };
        setGrid.PreviewKeyDown+=(_,e)=>{
            if(e.Key==Input.Key.Space && Input.Keyboard.Modifiers==Input.ModifierKeys.None && setGrid.SelectedItem is SetRow row){
                e.Handled=true;Audition(set[row.Index]);
            }
        };
        const string format="MyLibrary.DjSetRow";
        int drag=-1;SW.Point down=default;
        setGrid.PreviewMouseLeftButtonDown+=(_,e)=>{
            drag=Ancestor<Controls.DataGridCell>(e.OriginalSource) is {DataContext:SetRow row,Column.DisplayIndex:0}?row.Index:-1;
            down=e.GetPosition(setGrid);
        };
        setGrid.PreviewMouseMove+=(_,e)=>{
            if(drag<0 || e.LeftButton!=Input.MouseButtonState.Pressed ||
                Math.Abs(e.GetPosition(setGrid).Y-down.Y)<SW.SystemParameters.MinimumVerticalDragDistance)return;
            int from=drag;drag=-1;
            SW.DragDrop.DoDragDrop(setGrid,new SW.DataObject(format,from),SW.DragDropEffects.Move);
        };
        setGrid.DragOver+=(_,e)=>{e.Effects=e.Data.GetDataPresent(format)?SW.DragDropEffects.Move:SW.DragDropEffects.None;e.Handled=true;};
        setGrid.Drop+=(_,e)=>{
            if(e.Data.GetData(format) is not int from)return;
            MoveInSet(from,Ancestor<Controls.DataGridRow>(e.OriginalSource)?.Item is SetRow target?target.Index:set.Count-1);
        };
    }
    Controls.DataGridTemplateColumn IconColumn(string header,Ui.SymbolRegular symbol,bool remove)
    {
        var factory=new SW.FrameworkElementFactory(remove?typeof(Ui.Button):typeof(Ui.SymbolIcon));
        if(remove){
            // Each row needs its own icon element, so the icon is a child of the button template rather than a shared Icon value.
            var icon=new SW.FrameworkElementFactory(typeof(Ui.SymbolIcon));
            icon.SetValue(Ui.SymbolIcon.SymbolProperty,symbol);
            factory.AppendChild(icon);
            factory.SetValue(Ui.Button.AppearanceProperty,Ui.ControlAppearance.Transparent);
            factory.SetValue(Controls.Control.PaddingProperty,new SW.Thickness(4));
            factory.SetValue(SW.FrameworkElement.ToolTipProperty,UiText.Current["RemoveFromPlaylist"]);
            factory.SetValue(SW.Automation.AutomationProperties.NameProperty,UiText.Current["RemoveFromPlaylist"]);
            factory.AddHandler(Primitives.ButtonBase.ClickEvent,new SW.RoutedEventHandler((sender,_)=>{
                if(((SW.FrameworkElement)sender).DataContext is SetRow row)RemoveFromSet(row.Index);
            }));
        }else{
            factory.SetValue(Ui.SymbolIcon.SymbolProperty,symbol);
            factory.SetValue(SW.FrameworkElement.CursorProperty,Input.Cursors.SizeNS);
            factory.SetValue(SW.FrameworkElement.ToolTipProperty,UiText.Current["DragToMove"]);
        }
        return new Controls.DataGridTemplateColumn{Header=header,Width=80,CellTemplate=new SW.DataTemplate{VisualTree=factory},CanUserSort=false};
    }
    internal void MoveInSet(int from,int to){var row=set[from];set.RemoveAt(from);set.Insert(Math.Clamp(to,0,set.Count),row);RefreshSet();}
    internal void RemoveFromSet(int index){set.RemoveAt(index);RefreshSet();}

    sealed class KeyBrush(bool label):WData.IValueConverter
    {
        internal static readonly KeyBrush Fill=new(false),Label=new(true);
        public object Convert(object value,Type targetType,object parameter,System.Globalization.CultureInfo culture)=>
            DjBadges.BadgeColor("Key",value) is {} color ? label?DjBadges.Text:DjBadges.Frozen(color) : SW.DependencyProperty.UnsetValue;
        public object ConvertBack(object value,Type targetType,object parameter,System.Globalization.CultureInfo culture)=>WData.Binding.DoNothing;
    }
}
