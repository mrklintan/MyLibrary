using MyLibrary.TagFileNames;
using SW = System.Windows;
using Controls = System.Windows.Controls;

namespace MyLibrary.Shell.Dialogs;

// The template part shared by Kopiera till mapp and Taggar och filnamn: caption, chip editor with Lägg till fält, help text and error line.
internal sealed class TemplatePanel : Controls.StackPanel
{
    readonly Controls.TextBlock error=DialogFrame.ErrorLine();

    internal TemplateEditor Editor { get; }
    internal string? Error { set=>error.Text=UiLabels.TemplateMessage(value??""); }

    internal TemplatePanel(string caption,FileNameTemplate template,IReadOnlyList<(string Id,string Name)> fields,string help)
    {
        Editor=new(template,fields==TagFields.Match);
        SW.Automation.AutomationProperties.SetName(Editor,caption);
        var add=DialogFrame.Secondary(UiText.Current["AddField"]);add.Margin=new SW.Thickness(8,0,0,0);add.VerticalAlignment=SW.VerticalAlignment.Top;
        add.ContextMenu=new Controls.ContextMenu();
        foreach(var (id,name) in fields){
            var item=new Controls.MenuItem{Header=UiLabels.Label(name)};
            item.Click+=(_,_)=>Editor.Insert(id);
            add.ContextMenu.Items.Add(item);
        }
        add.Click+=(_,_)=>{add.ContextMenu.PlacementTarget=add;add.ContextMenu.IsOpen=true;};
        var row=new Controls.DockPanel();
        Controls.DockPanel.SetDock(add,Controls.Dock.Right);
        row.Children.Add(add);row.Children.Add(Editor);
        Children.Add(DialogFrame.Caption(caption));
        Children.Add(row);
        Children.Add(new Controls.TextBlock{TextWrapping=SW.TextWrapping.Wrap,Margin=new SW.Thickness(0,4,0,0),Text=help});
        Children.Add(error);
    }

    internal static Controls.Button Saved(SW.Window window,bool dark,MyLibrary.App.Settings state,Action save,bool import,
        Func<FileNameTemplate> current,Action<FileNameTemplate> load)
    {
        var button=DialogFrame.Secondary(UiText.Current["TemplateList"]+" ▾");
        string prefix=import?"read:":"write:";
        var templates=state.NamedTemplates??=new();
        string? active=null;
        void Store(bool rename){
            string initial=active??"";
            string? name=TextPrompt.Ask(new SW.Interop.WindowInteropHelper(window).Handle,dark,
                UiText.Current[rename?"TemplateRename":"TemplateNew"],initial,UiText.Current["Save"],initial.Length)?.Trim();
            if(string.IsNullOrEmpty(name))return;
            string key=prefix+name;
            if(templates.ContainsKey(key) && name!=active){
                SW.MessageBox.Show(window,UiText.Current["TemplateExists"],window.Title);
                return;
            }
            string value=rename?templates[prefix+active]:current().Format();
            if(rename)templates.Remove(prefix+active);
            templates[key]=value;active=name;save();
        }
        button.Click+=(_,_)=>{
            var menu=new Controls.ContextMenu{PlacementTarget=button};
            void Add(string label,Action action,bool enabled=true){
                var item=new Controls.MenuItem{Header=label,IsEnabled=enabled};
                item.Click+=(_,_)=>action();menu.Items.Add(item);
            }
            Add(UiText.Current["TemplateNew"],()=>Store(false),(import?current().MatchError:current().Error)==null);
            Add(UiText.Current["TemplateRename"],()=>Store(true),active!=null);
            foreach(var pair in templates.Where(p=>p.Key.StartsWith(prefix,StringComparison.Ordinal)).OrderBy(p=>p.Key)){
                string name=pair.Key[prefix.Length..];
                Add(name,()=>{active=name;load(Read(pair.Value,import?FileNameTemplate.ReadDefault:FileNameTemplate.Default,t=>import?t.MatchError:t.Error));});
            }
            button.ContextMenu=menu;
            menu.IsOpen=true;
        };
        return button;
    }

    /// <summary>The saved template, or <paramref name="fallback"/> when it cannot be read or <paramref name="problem"/> finds an error.</summary>
    internal static FileNameTemplate Read(string saved,string fallback,Func<FileNameTemplate,string?>? problem=null)
    {
        try{var template=FileNameTemplate.Parse(saved);if(problem?.Invoke(template)==null)return template;}
        catch(FormatException){}
        return FileNameTemplate.Parse(fallback);
    }

    // The read-only preview below the template.
    internal static Controls.DataGrid Preview(string name)
    {
        var grid=new Controls.DataGrid{IsReadOnly=true,AutoGenerateColumns=false,CanUserAddRows=false,CanUserDeleteRows=false,
            SelectionMode=Controls.DataGridSelectionMode.Single,SelectionUnit=Controls.DataGridSelectionUnit.FullRow,
            Margin=new SW.Thickness(0,12,0,0)};
        SW.Automation.AutomationProperties.SetName(grid,name);
        return grid;
    }

    /// <summary>A star-width read-only column whose long texts end in an ellipsis and show in full as a tooltip.</summary>
    internal static Controls.DataGridTextColumn Column(string title,string path,double weight,string? format=null)
    {
        var text=Tracks.LibraryList.CellStyle();
        return new(){Header=UiLabels.Label(title),Binding=new SW.Data.Binding(path){StringFormat=format,ConverterCulture=UiText.DisplayCulture},ElementStyle=text,
            Width=new Controls.DataGridLength(weight,Controls.DataGridLengthUnitType.Star)};
    }

    /// <summary>Like <see cref="Column"/> for a DataRowView cell that may replace a value: the old value is shortened first so "→ new" stays visible.</summary>
    internal static Controls.DataGridTemplateColumn ChangeColumn(string title,string full,string old,string now,double weight)
    {
        static SW.FrameworkElementFactory Text(string column)
        {
            var text=new SW.FrameworkElementFactory(typeof(Controls.TextBlock));
            text.SetBinding(Controls.TextBlock.TextProperty,new SW.Data.Binding($"[{column}]"));
            text.SetValue(Controls.TextBlock.TextTrimmingProperty,SW.TextTrimming.CharacterEllipsis);
            return text;
        }
        // The docked new value is measured first and keeps its width; the old value fills what is left.
        var cell=new SW.FrameworkElementFactory(typeof(Controls.DockPanel));
        cell.SetValue(SW.FrameworkElement.HorizontalAlignmentProperty,SW.HorizontalAlignment.Left);
        cell.SetBinding(SW.FrameworkElement.ToolTipProperty,new SW.Data.Binding($"[{full}]"));
        var after=Text(now);after.SetValue(Controls.DockPanel.DockProperty,Controls.Dock.Right);
        cell.AppendChild(after);cell.AppendChild(Text(old));
        return new(){Header=title,CellTemplate=new SW.DataTemplate{VisualTree=cell},SortMemberPath=$"[{full}]",
            Width=new Controls.DataGridLength(weight,Controls.DataGridLengthUnitType.Star)};
    }
}
