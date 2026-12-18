using System.Data;
using MyLibrary.App;
using MyLibrary.Shell.Theme;
using MyLibrary.TagFileNames;
using SW = System.Windows;
using Controls = System.Windows.Controls;
using Ui = Wpf.Ui.Controls;

namespace MyLibrary.Shell.Dialogs;

// Exportera → Kopiera till mapp. Copies keep their original names unless Döp om filer is checked; the originals are never changed.
internal sealed class CopyToFolderWindow : Ui.FluentWindow
{
    sealed record PreviewRow(string Original,string Target,string Note);

    readonly DataTable rows;
    readonly string? playlist;
    readonly Controls.TextBox folder=new();
    readonly Controls.CheckBox rename=new(){Content=UiText.Current["RenameFiles"],Margin=new SW.Thickness(0,16,0,0)};
    readonly TemplatePanel naming;
    readonly Controls.TextBlock folderError=DialogFrame.ErrorLine();
    readonly SW.Threading.DispatcherTimer delay=new(){Interval=TimeSpan.FromMilliseconds(200)};
    readonly Controls.DataGrid preview=TemplatePanel.Preview(UiText.Current["PreviewNewNames"]);

    readonly Ui.Button copy=DialogFrame.Primary(UiText.Current["Copy"]);
    bool accepted;

    CopyToFolderWindow(DataTable rows,string? playlist,string template)
    {
        this.rows=rows;this.playlist=playlist;
        Title=UiText.Current["CopyToFolderText"];
        Width=900;Height=640;MinWidth=640;MinHeight=480;
        naming=new(UiText.Current["FileNameAndSubfolders"],TemplatePanel.Read(template,FileNameTemplate.Default),TagFields.All,
            UiText.Current["CopyTemplateHelp"]);
        SW.Automation.AutomationProperties.SetName(folder,UiText.Current["DestinationFolder"]);

        var browse=DialogFrame.Secondary(UiText.Current["Browse"]);browse.Margin=new SW.Thickness(8,0,0,0);
        var folderRow=new Controls.DockPanel();
        Controls.DockPanel.SetDock(browse,Controls.Dock.Right);
        folderRow.Children.Add(browse);folderRow.Children.Add(folder);

        foreach(var (property,title,weight) in new[]{("Original","Original",30),("Target",UiText.Current["NewPath"],40),("Note","Anmärkning",30)})
            preview.Columns.Add(TemplatePanel.Column(title,property,weight));


        var top=new Controls.StackPanel{Margin=new SW.Thickness(0,0,16,0)};
        top.Children.Add(new Controls.TextBlock{Text=UiText.Current["DestinationFolder"],Margin=new SW.Thickness(0,0,0,4)});
        top.Children.Add(folderRow);top.Children.Add(folderError);top.Children.Add(rename);top.Children.Add(naming);
        var body=new Controls.DockPanel();
        var options=new Controls.ScrollViewer{Content=top,VerticalScrollBarVisibility=Controls.ScrollBarVisibility.Auto,Focusable=false};
        // Reserve room for the preview header and at least one complete file row.
        body.SizeChanged+=(_,_)=>options.MaxHeight=Math.Max(0,body.ActualHeight-124);
        Controls.DockPanel.SetDock(options,Controls.Dock.Top);
        body.Children.Add(options);body.Children.Add(preview);
        DialogFrame.Compose(this,body,true,copy,DialogFrame.Secondary(UiText.Current["Cancel"],true));

        browse.Click+=(_,_)=>{
            var picker=new Microsoft.Win32.OpenFolderDialog{Title=UiText.Current["ChooseDestinationFolder"]};
            if(Directory.Exists(folder.Text))picker.InitialDirectory=folder.Text;
            if(picker.ShowDialog(this)==true)folder.Text=picker.FolderName;
        };
        // Typing only validates at once; the preview, which checks the disk per row, waits until typing pauses.
        delay.Tick+=(_,_)=>Refresh();
        folder.TextChanged+=(_,_)=>Validate(true);
        DialogFrame.OnToggle(rename,Refresh);
        naming.Editor.Changed+=()=>Validate(true);
        Closed+=(_,_)=>delay.Stop();
        copy.Click+=(_,_)=>{accepted=true;Close();};
        Loaded+=(_,_)=>browse.Focus();
        Refresh();
    }

    internal string Destination=>folder.Text.Trim();
    bool ValidFolder=>FolderProblem==null;

    string? FolderProblem=>Destination.Length==0?UiText.Current["ChooseADestinationFolder"]
        : !Path.IsPathFullyQualified(Destination)?UiText.Current["EnterTheFullDestinationPath"]
        : !Directory.Exists(Destination)?UiText.Current["FolderNotFound"]:null;

    // Updates the error lines and Kopiera at once; with later the preview follows after a short pause.
    string? Validate(bool later)
    {
        bool on=rename.IsChecked==true;
        naming.IsEnabled=on;
        string? problem=on?naming.Editor.Template.Error:null;
        naming.Error=problem;
        folderError.Text=FolderProblem??"";
        copy.IsEnabled=FolderProblem==null && problem==null && !(on && later);
        if(later){delay.Stop();delay.Start();}
        return problem;
    }

    void Refresh()
    {
        delay.Stop();
        string? problem=Validate(false);
        // Without Döp om filer the copies keep their names; the preview still shows which rows are dead links.
        preview.ItemsSource=rename.IsChecked!=true
            ? rows.Rows.Cast<DataRow>().Select(row=>(string)row["Sökväg"]).Select((path,i)=>LibraryExport.Missing(rows.Rows[i])
                ? new PreviewRow(Path.GetFileName(path),"–",UiLabels.Label("Död länk")) : new PreviewRow(Path.GetFileName(path),Path.GetFileName(path),"")).ToList()
            : problem==null
            ? TagFileTargets.PlanCopy(rows,playlist,naming.Editor.Template,ValidFolder?Destination:"").Select(plan=>new PreviewRow(
                Path.GetFileName(plan.Source.Path),plan.RelativePath??"–",plan.Error is {} issue?UiLabels.TemplateMessage(issue):string.Join(" ",plan.Notes.Select(UiLabels.TemplateMessage)))).ToList()
            : null;
    }

    /// <summary>The chosen folder and, when Döp om filer is checked, the template; null when cancelled.</summary>
    internal static (string Destination,FileNameTemplate? Template)? Run(nint owner,bool dark,DataTable rows,string? playlist,string template,MyLibrary.App.Settings? state=null,Action? save=null)
    {
        var dialog=new CopyToFolderWindow(rows,playlist,template);
        if(state!=null && save!=null)dialog.naming.Children.Insert(0,TemplatePanel.Saved(dialog,dark,state,save,false,()=>dialog.naming.Editor.Template,dialog.naming.Editor.Load));
        WindowTheme.ShowDialog(dialog,owner,dark);
        return dialog.accepted?(dialog.Destination,dialog.rename.IsChecked==true?dialog.naming.Editor.Template:null):null;
    }
}
