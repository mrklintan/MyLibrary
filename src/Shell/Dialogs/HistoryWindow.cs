using MyLibrary.Shell.Workspace;
using MyLibrary.Undo;
using SW = System.Windows;
using Controls = System.Windows.Controls;
using WData = System.Windows.Data;
using Ui = Wpf.Ui.Controls;

namespace MyLibrary.Shell.Dialogs;

// Inställningar → Ångra → Visa historik…: every recorded step, its files, and undo or redo of a whole step or chosen files.
internal sealed class HistoryWindow : Ui.FluentWindow
{
    internal sealed class FileRow(UndoItem item,Action changed)
    {
        bool selected;
        public UndoItem Item=>item;
        public bool Selected { get=>selected; set{selected=value;changed();} }
        public string File=>Path.GetFileName(item.NewPath.Length>0?item.NewPath:item.OldPath);
        public string Field=>UiLabels.Label(item.Field);
        public string Before=>item.Before;
        public string After=>item.Kind==UndoItem.RecycleKind && item.After.Length==0?UiText.Current["RecycleBin"]:item.After;
        public string Status=>item.Undone?UiText.Current["Undone"]:UiText.Current["Completed"];
    }

    readonly LibraryWorkspace workspace;
    readonly bool dark;
    readonly Controls.DataGrid steps=Grid();
    readonly Controls.DataGrid files=Grid();
    readonly Ui.TextBox filter=new(){PlaceholderText=UiText.Current["FilterByFileName"],Margin=new SW.Thickness(0,0,0,8)};
    readonly Controls.TextBlock hint=new(){TextWrapping=SW.TextWrapping.Wrap,Margin=new SW.Thickness(0,8,0,0)};
    readonly Ui.Button run=DialogFrame.Secondary(UiText.Current["UndoStepText"]);
    readonly Ui.Button remove=DialogFrame.Secondary(UiText.Current["RemoveFromHistory"]);
    List<FileRow> rows=[];

    internal HistoryWindow(LibraryWorkspace workspace,bool dark)
    {
        this.workspace=workspace;this.dark=dark;
        Title=UiText.Current["UndoHistory"];
        Width=960;Height=680;MinWidth=640;MinHeight=480;
        AddColumn(steps,UiText.Current["Step"],"Title",60);AddColumn(steps,UiText.Current["Date"],"Created",20,"g");AddColumn(steps,UiText.Current["Status"],"Status",20);
        files.IsReadOnly=false;
        // The column's own checkbox style is the plain system one; base it on the themed CheckBox instead.
        var check=new SW.Style(typeof(Controls.CheckBox),SW.Application.Current.TryFindResource(typeof(Controls.CheckBox)) as SW.Style);
        check.Setters.Add(new SW.Setter(SW.FrameworkElement.HorizontalAlignmentProperty,SW.HorizontalAlignment.Center));
        check.Setters.Add(new SW.Setter(SW.FrameworkElement.MinWidthProperty,0.0));
        files.Columns.Add(new Controls.DataGridCheckBoxColumn{Header=UiText.Current["Select"],Width=56,ElementStyle=check,EditingElementStyle=check,
            Binding=new WData.Binding(nameof(FileRow.Selected)){UpdateSourceTrigger=WData.UpdateSourceTrigger.PropertyChanged}});
        foreach(var (title,property,weight) in new[]{(UiText.Current["File"],"File",30),(UiText.Current["Field"],"Field",12),(UiText.Current["Before"],"Before",24),(UiText.Current["After"],"After",24),(UiText.Current["Status"],"Status",10)})
            AddColumn(files,title,property,weight);
        foreach(var column in files.Columns.Skip(1))column.IsReadOnly=true;
        SW.Automation.AutomationProperties.SetName(steps,UiText.Current["Step"]);
        SW.Automation.AutomationProperties.SetName(files,UiText.Current["FilesInThisStep"]);
        SW.Automation.AutomationProperties.SetName(filter,UiText.Current["FilterByFileName"]);
        SW.Automation.AutomationProperties.SetLiveSetting(hint,SW.Automation.AutomationLiveSetting.Polite);

        var layout=new Controls.Grid();
        layout.RowDefinitions.Add(new(){Height=new SW.GridLength(2,SW.GridUnitType.Star)});
        layout.RowDefinitions.Add(new(){Height=SW.GridLength.Auto});
        layout.RowDefinitions.Add(new(){Height=new SW.GridLength(3,SW.GridUnitType.Star)});
        var stepButtons=new Controls.StackPanel{Orientation=Controls.Orientation.Horizontal,Margin=new SW.Thickness(0,8,0,0)};
        remove.Margin=new SW.Thickness(8,0,0,0);
        stepButtons.Children.Add(run);stepButtons.Children.Add(remove);
        var middle=new Controls.StackPanel();
        middle.Children.Add(stepButtons);middle.Children.Add(hint);
        middle.Children.Add(DialogFrame.Caption(UiText.Current["FilesInThisStep"]));middle.Children.Add(filter);
        Controls.Grid.SetRow(middle,1);Controls.Grid.SetRow(files,2);
        layout.Children.Add(steps);layout.Children.Add(middle);layout.Children.Add(files);
        DialogFrame.Compose(this,layout,true,DialogFrame.CloseButton(this));

        steps.SelectionChanged+=(_,_)=>LoadFiles();
        filter.TextChanged+=(_,_)=>files.Items.Filter=Matches;
        run.Click+=(_,_)=>RunSelected();
        remove.Click+=(_,_)=>{if(Selected is {} step)workspace.RemoveStep(step);};
        workspace.HistoryChanged+=Reload;
        Closed+=(_,_)=>workspace.HistoryChanged-=Reload;
        Loaded+=(_,_)=>steps.Focus();
        Reload();
    }

    static Controls.DataGrid Grid()=>new(){IsReadOnly=true,AutoGenerateColumns=false,CanUserAddRows=false,CanUserDeleteRows=false,
        SelectionMode=Controls.DataGridSelectionMode.Single,SelectionUnit=Controls.DataGridSelectionUnit.FullRow};

    static void AddColumn(Controls.DataGrid grid,string title,string property,int weight,string? format=null)
    {
        var column=TemplatePanel.Column(title,property,weight,format);
        if(property==nameof(UndoStep.Status))column.MinWidth=72;
        if(property==nameof(UndoStep.Title)){
            var binding=(WData.Binding)column.Binding;
            binding.Path=new SW.PropertyPath(".");
            binding.Converter=new StepTitle();
        }
        if(property==nameof(UndoStep.Status) && grid.IsReadOnly)
            ((WData.Binding)column.Binding).Converter=UiLabels.Instance;
        grid.Columns.Add(column);
    }

    sealed class StepTitle : WData.IValueConverter
    {
        public object Convert(object value,Type type,object parameter,System.Globalization.CultureInfo culture)
            =>value is UndoStep step?LibraryWorkspace.HistoryTitle(step):"";
        public object ConvertBack(object value,Type type,object parameter,System.Globalization.CultureInfo culture)=>WData.Binding.DoNothing;
    }

    UndoStep? Selected=>steps.SelectedItem as UndoStep;

    bool Matches(object row)=>filter.Text.Length==0 || ((FileRow)row).File.Contains(filter.Text,StringComparison.OrdinalIgnoreCase);

    // The chosen files, or the whole step when none is chosen. Only files that are all undone can be redone.
    IReadOnlyList<FileRow> Chosen=>rows.Any(r=>r.Selected)?rows.Where(r=>r.Selected).ToList():rows;
    bool Redo=>Chosen.Count>0 && Chosen.All(r=>r.Item.Undone);

    void Reload()
    {
        long? keep=Selected?.Id;
        var list=workspace.History.Steps();
        steps.ItemsSource=list;
        steps.SelectedItem=list.FirstOrDefault(s=>s.Id==keep)??list.FirstOrDefault();
        if(steps.SelectedItem==null)LoadFiles();
    }

    void LoadFiles()
    {
        rows=Selected is {} step ? workspace.History.Items(step.Id).Select(item=>new FileRow(item,Buttons)).ToList() : [];
        files.ItemsSource=rows;
        files.Items.Filter=Matches;
        Buttons();
    }

    void Buttons()
    {
        bool any=Selected!=null;
        run.IsEnabled=remove.IsEnabled=any;
        DialogFrame.Relabel(run,Redo?UiText.Current["RedoStep"]:UiText.Current["UndoStepText"]);
        int chosen=rows.Count(r=>r.Selected);
        hint.Text=!any?UiText.Current["HistoryIsEmpty"]
            : chosen==0?UiText.Current["SelectFilesToUndoOrRedoOnlyThoseFilesLea"]
            : chosen==1?UiText.Current["SelectedFile"]:UiText.Format("SelectedFiles",chosen);
    }

    void RunSelected()
    {
        if(Selected is not {} step)return;
        bool redo=Redo;
        var chosen=rows.Any(r=>r.Selected)?rows.Where(r=>r.Selected).Select(r=>r.Item.Id).ToArray():null;
        string question=redo?UiText.Format("AskRedo",LibraryWorkspace.HistoryTitle(step)):UiText.Format("AskUndo",LibraryWorkspace.HistoryTitle(step));
        if(chosen!=null)question+=chosen.Length==1?UiText.Current["AppliesToFile"]:UiText.Format("AppliesToFiles",chosen.Length);
        if(MessageDialog.Show(new SW.Interop.WindowInteropHelper(this).Handle,dark,question,redo?UiText.Current["Redo"]:UiText.Current["Undo"],
            SW.MessageBoxButton.YesNo,SW.MessageBoxImage.Question,SW.MessageBoxResult.No)!=SW.MessageBoxResult.Yes)return;
        workspace.RunStep(step,chosen,redo);
    }
}
