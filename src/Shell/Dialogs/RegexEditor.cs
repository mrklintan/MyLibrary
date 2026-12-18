using MyLibrary.TagFileNames;
using System.Text;
using System.Text.RegularExpressions;
using SW=System.Windows;
using C=System.Windows.Controls;

namespace MyLibrary.Shell.Dialogs;

internal sealed class RegexEditor : C.StackPanel
{
    readonly C.TextBox pattern=new(){FontFamily=new SW.Media.FontFamily("Consolas"),TextWrapping=SW.TextWrapping.Wrap};
    readonly C.TextBox sample=new(){IsReadOnly=true,IsReadOnlyCaretVisible=true,TextWrapping=SW.TextWrapping.Wrap};
    readonly C.WrapPanel groups=new();
    readonly Dictionary<string,string> mapping=new();
    readonly SortedDictionary<int,(int Length,string Field)> selections=new();
    readonly C.ComboBox files=new(){MaxWidth=320};
    readonly string[] paths;
    int folders;
    internal Action? Changed;
    internal FileNameTemplate Template=>new(new RegexTemplate(pattern.Text,new(mapping),folders));

    internal RegexEditor(string[] paths)
    {
        this.paths=paths;
        var tools=new C.WrapPanel();
        Children.Add(new C.TextBlock{Text=UiText.Current["RegexGuide"],TextWrapping=SW.TextWrapping.Wrap});
        files.ItemsSource=paths.Select(Path.GetFileName).ToArray();
        files.SelectionChanged+=(_,_)=>{UpdateSample();RefreshGroups();};
        tools.Children.Add(files);
        var field=DialogFrame.Secondary(UiText.Current["AddField"]);
        field.ContextMenu=new(){PlacementTarget=field};
        foreach(var (id,name) in TagFields.Match){
            var item=new C.MenuItem{Header=UiLabels.Label(name)};
            item.Click+=(_,_)=>Capture(id);
            field.ContextMenu.Items.Add(item);
        }
        field.Click+=(_,_)=>field.ContextMenu.IsOpen=true;
        tools.Children.Add(field);
        var insert=DialogFrame.Secondary(UiText.Current["RegexTools"]);
        insert.ContextMenu=new(){PlacementTarget=insert};
        int index=0;
        foreach(var label in UiText.Current["RegexOptions"].Split('|')){
            int tool=index++;
            var item=new C.MenuItem{Header=label};
            item.Click+=(_,_)=>{
                string literal=Regex.Escape(sample.SelectedText);
                pattern.SelectedText=tool switch{0=>literal,1=>"(.+?)",2=>"([0-9]+)",3=>"([0-9]{"+Math.Max(1,sample.SelectionLength)+"})",
                    4=>@"\s+",5=>"(?:"+literal+")?",6=>".*?",7=>"^",_=>"$"};
                pattern.Focus();
            };
            insert.ContextMenu.Items.Add(item);
        }
        insert.Click+=(_,_)=>insert.ContextMenu.IsOpen=true;
        tools.Children.Add(insert);
        Children.Add(tools);Children.Add(sample);Children.Add(pattern);Children.Add(groups);
        SW.Automation.AutomationProperties.SetName(pattern,UiText.Current["RegexMode"]);
        SW.Automation.AutomationProperties.SetName(sample,UiText.Current["File"]);
        SW.Automation.AutomationProperties.SetName(files,UiText.Current["File"]);
        pattern.TextChanged+=(_,_)=>{if(!building)selections.Clear();RefreshGroups();Changed?.Invoke();};
        files.SelectedIndex=0;
    }

    bool building;
    void UpdateSample()
    {
        selections.Clear();
        if(files.SelectedIndex>=0)sample.Text=Template.Regex!.Input(paths[files.SelectedIndex]);
    }

    internal void Load(RegexTemplate value)
    {
        folders=value.Folders;
        mapping.Clear();
        foreach(var pair in value.Fields)mapping[pair.Key]=pair.Value;
        UpdateSample();
        pattern.Text=value.Pattern;
        RefreshGroups();
        Changed?.Invoke();
    }

    internal void Capture(string id)
    {
        if(sample.SelectionLength==0){sample.Focus();return;}
        int start=sample.SelectionStart,end=start+sample.SelectionLength;
        foreach(var entry in selections.ToArray())
            if(entry.Key<end && entry.Key+entry.Value.Length>start || id!=TagFields.Ignore && entry.Value.Field==id)
                selections.Remove(entry.Key);
        selections[start]=(end-start,id);
        var output=new StringBuilder("^");
        int at=0;
        mapping.Clear();
        foreach(var (position,(length,field)) in selections){
            output.Append(Regex.Escape(sample.Text[at..position]));
            at=position+length;
            if(field==TagFields.Ignore){output.Append(".+?");continue;}
            string token=TagFields.Numeric(field)?"[0-9]{"+length+"}":".+?";
            output.Append("(?<").Append(field).Append('>').Append(token).Append(')');
            mapping[field]=field;
        }
        building=true;
        try{pattern.Text=output.Append(Regex.Escape(sample.Text[at..])).Append('$').ToString();}
        finally{building=false;}
    }

    void RefreshGroups()
    {
        groups.Children.Clear();
        Regex regex;
        try{regex=Template.Regex!.Compile();}
        catch(ArgumentException){return;}
        var names=regex.GetGroupNames().Skip(1).ToArray();
        foreach(var gone in mapping.Keys.Except(names).ToArray())mapping.Remove(gone);
        Match? match=null;
        try{match=regex.Match(sample.Text);}
        catch(RegexMatchTimeoutException){return;}
        foreach(string name in names){
            mapping.TryAdd(name,RegexTemplate.Suggest(name));
            string value=match.Groups[name].Value;
            groups.Children.Add(new C.TextBlock{Text=name+" · "+value,ToolTip=value,MaxWidth=165,TextTrimming=SW.TextTrimming.CharacterEllipsis,
                VerticalAlignment=SW.VerticalAlignment.Center,Margin=new SW.Thickness(6)});
            var box=new C.ComboBox{ItemsSource=TagFields.Match.Select(t=>new{t.Id,Label=UiLabels.Label(t.Name)}).ToArray(),
                DisplayMemberPath="Label",SelectedValuePath="Id",SelectedValue=mapping[name],MinWidth=115};
            SW.Automation.AutomationProperties.SetName(box,name);
            box.SelectionChanged+=(_,_)=>{if(box.SelectedValue is string id){mapping[name]=id;Changed?.Invoke();}};
            groups.Children.Add(box);
        }
    }
}
