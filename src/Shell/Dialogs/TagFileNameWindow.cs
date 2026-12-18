using System.Data;
using MyLibrary.App;
using MyLibrary.Shell.Theme;
using MyLibrary.TagFileNames;
using SW = System.Windows;
using Controls = System.Windows.Controls;
using Ui = Wpf.Ui.Controls;

namespace MyLibrary.Shell.Dialogs;

// Taggar och filnamn: Döp om filer från taggar (tag to name) and Läs taggar från filnamn (name to tag). Nothing changes until the
// primary button is pressed; rows that will not change are dimmed and say why.
internal sealed class TagFileNameWindow : Ui.FluentWindow
{
    sealed record RenameRow(string Original,string Target,string Note,bool Skipped);

    readonly IReadOnlyList<DataRow> rows;
    readonly string? playlist;
    readonly bool import;
    readonly TemplatePanel template;
    readonly Controls.DataGrid preview;
    readonly Ui.Button run;
    readonly SW.Threading.DispatcherTimer delay=new(){Interval=TimeSpan.FromMilliseconds(200)};
    bool accepted;
    IReadOnlyList<FileTagPlan> imports=[];
    readonly Controls.WrapPanel toolbar=new();
    readonly Controls.CheckBox advanced=new(){Content=UiText.Current["RegexMode"],VerticalAlignment=SW.VerticalAlignment.Center};
    readonly Controls.ComboBox filter=new(){ItemsSource=UiText.Current["PlanFilter"].Split('|'),SelectedIndex=0,MaxWidth=220};
    readonly RegexEditor? regex;
    readonly Controls.CheckBox spaces=new(){Content=UiText.Current["ReplaceUnderscores"],
        VerticalAlignment=SW.VerticalAlignment.Center,Margin=new SW.Thickness(8,0,8,0),ToolTip=UiText.Current["ReplaceUnderscoresHelp"]};
    FileNameTemplate Current
    {
        get{
            var result=advanced.IsChecked==true?regex!.Template:template.Editor.Template;
            result.ReplaceUnderscores=spaces.IsChecked==true;
            return result;
        }
    }
    void LoadTemplate(FileNameTemplate next)
    {
        spaces.IsChecked=next.ReplaceUnderscores;
        if(next.Regex is {} value){regex!.Load(value);advanced.IsChecked=true;}
        else{advanced.IsChecked=false;template.Editor.Load(next);}
        Validate();
    }

    TagFileNameWindow(IReadOnlyList<DataRow> rows,string? playlist,string saved,bool import)
    {
        this.rows=rows;this.playlist=playlist;this.import=import;
        Title=import?UiText.Current["ReadTagsFromFileNamesText"]:UiText.Current["RenameFilesFromTagsText"];
        Width=900;Height=640;MinWidth=640;MinHeight=480;
        var initial=import?TemplatePanel.Read(saved,FileNameTemplate.ReadDefault,t=>t.MatchError):null;
        template=import
            ? new(UiText.Current["FileNameTemplate"],initial!.Regex==null?initial:FileNameTemplate.Parse(FileNameTemplate.ReadDefault),TagFields.Match,
                UiText.Current["ImportTemplateHelp"])
            : new(UiText.Current["FileNameAndSubfolders"],TemplatePanel.Read(saved,FileNameTemplate.Default,t=>t.Error),TagFields.All,
                UiText.Current["RenameTemplateHelp"]);
        preview=TemplatePanel.Preview(import?UiText.Current["PreviewTags"]:UiText.Current["PreviewNewNames"]);
        // Rows that will not change read as dimmed, on top of the grid's themed row style, which exists once the grid is styled.
        void DimSkipped(object sender,SW.RoutedEventArgs e)
        {
            preview.Loaded-=DimSkipped;
            var style=new SW.Style(typeof(Controls.DataGridRow),preview.RowStyle);
            var skipped=new SW.DataTrigger{Binding=new SW.Data.Binding(import?"[Skipped]":"Skipped"),Value=true};
            skipped.Setters.Add(new SW.Setter(OpacityProperty,0.55));
            style.Triggers.Add(skipped);
            preview.RowStyle=style;
        }
        preview.Loaded+=DimSkipped;
        if(!import)foreach(var (property,title,weight) in new[]{("Original","Original",30),("Target",UiText.Current["NewName"],40),("Note","Anmärkning",30)})
            preview.Columns.Add(TemplatePanel.Column(title,property,weight));
        run=DialogFrame.Primary(import?UiText.Current["WriteTags"]:UiText.Current["Rename"]);

        var body=new Controls.DockPanel();
        var top=new Controls.StackPanel();
        top.Children.Add(toolbar);
        top.Children.Add(template);
        if(import){
            regex=new RegexEditor(rows.Select(r=>(string)r["Sökväg"]).ToArray()){Visibility=SW.Visibility.Collapsed};
            regex.Changed=Validate;
            var convert=DialogFrame.Secondary(UiText.Current["FromSimple"]);
            convert.Click+=(_,_)=>{
                var simple=template.Editor.Template;
                if(simple.MatchError==null)LoadTemplate(new(RegexTemplate.From(simple)){ReplaceUnderscores=spaces.IsChecked==true});
            };
            toolbar.Children.Add(advanced);toolbar.Children.Add(convert);
            top.Children.Add(regex);
            DialogFrame.OnToggle(advanced,()=>{
                bool on=advanced.IsChecked==true;
                regex.Visibility=on?SW.Visibility.Visible:SW.Visibility.Collapsed;
                foreach(SW.UIElement child in template.Children)
                    if(child!=template.Children[template.Children.Count-1])child.Visibility=on?SW.Visibility.Collapsed:SW.Visibility.Visible;
                convert.Visibility=on?SW.Visibility.Collapsed:SW.Visibility.Visible;
                Validate();
            });
            spaces.IsChecked=initial!.ReplaceUnderscores;
            DialogFrame.OnToggle(spaces,Validate);
            toolbar.Children.Add(spaces);
            toolbar.Children.Add(filter);
            filter.SelectionChanged+=(_,_)=>ApplyFilter();
            SW.Automation.AutomationProperties.SetName(filter,UiText.Current["PreviewTags"]);
            if(initial!.Regex!=null)LoadTemplate(initial);
        }
        var options=new Controls.ScrollViewer{Content=top,VerticalScrollBarVisibility=Controls.ScrollBarVisibility.Auto,Focusable=false};
        body.SizeChanged+=(_,_)=>options.MaxHeight=Math.Max(0,body.ActualHeight-124);
        Controls.DockPanel.SetDock(options,Controls.Dock.Top);
        body.Children.Add(options);body.Children.Add(preview);
        DialogFrame.Compose(this,body,true,run,DialogFrame.Secondary(UiText.Current["Cancel"],true));

        delay.Tick+=(_,_)=>Refresh();
        template.Editor.Changed+=Validate;
        Closed+=(_,_)=>delay.Stop();
        run.Click+=(_,_)=>{accepted=true;Close();};
        Loaded+=(_,_)=>template.Editor.Focus();
        Refresh();
    }

    string? Problem=>import?Current.MatchError:Current.Error;

    void ApplyFilter()
    {
        if(preview.ItemsSource is DataView view)view.RowFilter=filter.SelectedIndex>0?"Status = "+filter.SelectedIndex:"";
    }

    // The error shows at once; the preview, which reads the disk per row, waits until typing pauses.
    void Validate()
    {
        template.Error=Problem;
        run.IsEnabled=false;
        delay.Stop();delay.Start();
    }

    void Refresh()
    {
        delay.Stop();
        string? problem=Problem;
        template.Error=problem;
        if(problem!=null){preview.ItemsSource=null;run.IsEnabled=false;return;}
        var current=Current;
        if(import)ShowImport(TagFileTargets.PlanImport(rows,current),current);
        else{
            var plans=TagFileTargets.PlanRename(rows,playlist,current);
            preview.ItemsSource=plans.Select(plan=>new RenameRow(Path.GetFileName(plan.Source.Path),plan.RelativePath??"–",
                plan.Error is {} issue?UiLabels.TemplateMessage(issue):string.Join(" ",plan.Notes.Select(UiLabels.TemplateMessage)),Unchanged(plan))).ToList();
            run.IsEnabled=plans.Any(plan=>!Unchanged(plan));
        }
    }

    internal static bool Unchanged(TagFilePlan plan)=>plan.Error!=null || plan.RelativePath==null || plan.Notes.Contains(TagFileTargets.Unchanged);

    const string Before="före ",After="efter ";

    // One column per tag field in the template; a cell shows the new value, or old → new when an existing value is replaced.
    void ShowImport(IReadOnlyList<FileTagPlan> plans,FileNameTemplate current)
    {
        var fields=current.Parts.Where(part=>part.Kind==PartKind.Field && part.Value!=TagFields.Ignore).Select(part=>part.Value).Distinct().ToList();
        var table=new DataTable();
        table.Columns.Add("Fil");table.Columns.Add("Resultat");table.Columns.Add("Skipped",typeof(bool));table.Columns.Add("Status",typeof(int));
        foreach(var id in fields){table.Columns.Add(id);table.Columns.Add(Before+id);table.Columns.Add(After+id);}
        foreach(var plan in plans){
            var row=table.NewRow();
            row["Fil"]=Path.GetFileName(plan.Source.Path);
            foreach(var read in plan.Fields){
                bool replaced=read.Value!=null && read.Changes && read.Old.Length>0;
                row[read.Id]=read.Value==null?"":replaced?$"{read.Old} → {read.Value}":read.Value;
                row[Before+read.Id]=replaced?read.Old:"";
                row[After+read.Id]=read.Value==null?"":replaced?$" → {read.Value}":read.Value;
            }
            string status=plan.Error switch{
                FileToTag.NoMatch=>UiText.Current["ImportSkipName"],
                string problem=>UiLabels.TemplateMessage(problem),
                _ when plan.Changes=>UiText.Current["ImportUpdate"],
                _ when plan.Fields.Any(field=>field.Value!=null)=>UiText.Current["ImportSame"],
                _=>UiText.Current["ImportEmpty"]
            };
            var notes=plan.Fields.Select(field=>field.Note).OfType<string>().Select(UiLabels.TemplateMessage);
            row["Resultat"]=plan.Error!=null?status:string.Join(" · ",notes.Prepend(status));
            row["Skipped"]=!plan.Changes;
            row["Status"]=plan.Error==FileToTag.NoMatch?3:plan.Error!=null?4:plan.Changes?1:2;
            table.Rows.Add(row);
        }
        preview.Columns.Clear();
        double share=45.0/Math.Max(1,fields.Count);
        preview.Columns.Add(TemplatePanel.Column(UiText.Current["File"],"[Fil]",25));
        foreach(var id in fields)preview.Columns.Add(TemplatePanel.ChangeColumn(UiLabels.Label(TagFields.Name(id)!),id,Before+id,After+id,share));
        preview.Columns.Add(TemplatePanel.Column(UiText.Current["Status"],"[Resultat]",30));
        preview.ItemsSource=table.DefaultView;
        ApplyFilter();
        // Keep the accepted preview independent of the display filter. A mismatch is an expected skip.
        imports=plans.Where(plan=>plan.Changes || plan.Error is not (null or FileToTag.NoMatch)).ToList();
        run.IsEnabled=plans.Count>0;
    }

    /// <summary>The accepted template, or null when cancelled. <paramref name="import"/> chooses Läs taggar från filnamn.</summary>
    internal static (FileNameTemplate Template,IReadOnlyList<FileTagPlan> Imports)? Run(nint owner,bool dark,IReadOnlyList<DataRow> rows,string? playlist,string saved,bool import,MyLibrary.App.Settings? state=null,Action? save=null)
    {
        var dialog=new TagFileNameWindow(rows,playlist,saved,import);
        if(state!=null && save!=null)dialog.toolbar.Children.Add(TemplatePanel.Saved(dialog,dark,state,save,import,()=>dialog.Current,dialog.LoadTemplate));
        WindowTheme.ShowDialog(dialog,owner,dark);
        return dialog.accepted?(dialog.Current,dialog.imports):null;
    }
}
