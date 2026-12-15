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

    TagFileNameWindow(IReadOnlyList<DataRow> rows,string? playlist,string saved,bool import)
    {
        this.rows=rows;this.playlist=playlist;this.import=import;
        Title=import?"Läs taggar från filnamn":"Döp om filer från taggar";
        Width=900;Height=640;MinWidth=640;MinHeight=480;
        template=import
            ? new("Filnamnets mall",TemplatePanel.Read(saved,FileNameTemplate.ReadDefault,t=>t.MatchError),TagFields.Match,
                "Skriv den fria text som skiljer fälten åt i namnet. Ett \\ i mallen matchar mappen ovanför. Ignorera hoppar över en del av namnet. Bara fälten i mallen skrivs.")
            : new("Filnamn och undermappar",TemplatePanel.Read(saved,FileNameTemplate.Default,t=>t.Error),TagFields.All,
                "Skriv fri text mellan fälten. Ett \\ i mallen skapar en undermapp under filens mapp. Filändelsen behålls.");
        preview=TemplatePanel.Preview(import?"Förhandsvisning av taggar":"Förhandsvisning av nya namn");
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
        if(!import)foreach(var (property,title,weight) in new[]{("Original","Original",30),("Target","Nytt namn",40),("Note","Anmärkning",30)})
            preview.Columns.Add(TemplatePanel.Column(title,property,weight));
        run=DialogFrame.Primary(import?"Skriv taggar":"Döp om");

        var body=new Controls.DockPanel();
        Controls.DockPanel.SetDock(template,Controls.Dock.Top);
        body.Children.Add(template);body.Children.Add(preview);
        DialogFrame.Compose(this,body,true,run,DialogFrame.Secondary("Avbryt",true));

        delay.Tick+=(_,_)=>Refresh();
        template.Editor.Changed+=Validate;
        Closed+=(_,_)=>delay.Stop();
        run.Click+=(_,_)=>{accepted=true;Close();};
        Loaded+=(_,_)=>template.Editor.Focus();
        Refresh();
    }

    string? Problem=>import?template.Editor.Template.MatchError:template.Editor.Template.Error;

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
        var current=template.Editor.Template;
        if(import)ShowImport(TagFileTargets.PlanImport(rows,current),current);
        else{
            var plans=TagFileTargets.PlanRename(rows,playlist,current);
            preview.ItemsSource=plans.Select(plan=>new RenameRow(Path.GetFileName(plan.Source.Path),plan.RelativePath??"–",
                plan.Error??string.Join(" ",plan.Notes),Unchanged(plan))).ToList();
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
        table.Columns.Add("Fil");table.Columns.Add("Anmärkning");table.Columns.Add("Skipped",typeof(bool));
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
            var notes=plan.Fields.Select(read=>read.Note).OfType<string>().ToList();
            row["Anmärkning"]=plan.Error ?? string.Join(" ",plan.Changes?notes:[TagFileTargets.Unchanged,..notes]);
            row["Skipped"]=!plan.Changes;
            table.Rows.Add(row);
        }
        preview.Columns.Clear();
        // The field columns share the width; an empty Anmärkning column stays narrow.
        bool noted=table.Rows.Cast<DataRow>().Any(row=>((string)row["Anmärkning"]).Length>0);
        double share=(noted?45.0:65.0)/Math.Max(1,fields.Count);
        preview.Columns.Add(TemplatePanel.Column("Fil","[Fil]",25));
        foreach(var id in fields)preview.Columns.Add(TemplatePanel.ChangeColumn(TagFields.Name(id)!,id,Before+id,After+id,share));
        preview.Columns.Add(TemplatePanel.Column("Anmärkning","[Anmärkning]",noted?30:10));
        preview.ItemsSource=table.DefaultView;
        run.IsEnabled=plans.Any(plan=>plan.Changes);
    }

    /// <summary>The accepted template, or null when cancelled. <paramref name="import"/> chooses Läs taggar från filnamn.</summary>
    internal static FileNameTemplate? Run(nint owner,bool dark,IReadOnlyList<DataRow> rows,string? playlist,string saved,bool import)
    {
        var dialog=new TagFileNameWindow(rows,playlist,saved,import);
        WindowTheme.ShowDialog(dialog,owner,dark);
        return dialog.accepted?dialog.template.Editor.Template:null;
    }
}
