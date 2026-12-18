using MyLibrary.Data;
using SW=System.Windows;
using C=System.Windows.Controls;
using Ui=Wpf.Ui.Controls;

namespace MyLibrary.Shell.Dialogs;

internal sealed partial class BatchEditWindow
{
    readonly Ui.TextBox search=new(){PlaceholderText=UiText.Current["BatchSearch"]};
    readonly C.StackPanel list=new();
    readonly C.TextBlock error=DialogFrame.ErrorLine();
    readonly List<Row> rows=[];
    BatchTagPlan plan=null!;
    internal static string Label(BatchKey key)
    {
        if(key.Frame=="")return key.Name switch{
            "Totalt antal spår"=>UiText.Current["BatchTracks"],
            "Totalt antal diskar"=>UiText.Current["BatchDiscs"],
            _=>UiLabels.Label(key.Name)
        };
        string? name=key.Frame switch{
            "GEOB" or "TXXX" when !string.IsNullOrWhiteSpace(key.Name)=>key.Name,
            _ when key.Name!=key.Frame && key.Frame is not ("GEOB" or "TXXX")=>UiLabels.Label(key.Name),
            _=>UiText.Resources.GetString("Id3"+key.Frame,UiText.DisplayCulture)
        };
        string label=name==null?key.Frame:name+" · "+key.Frame;
        return key.Occurrence==0?label:$"{label} ({key.Occurrence+1})";
    }

    static C.Grid Line(SW.UIElement name,SW.UIElement action,SW.UIElement value)
    {
        var grid=new C.Grid{Margin=new(3,3,3,3)};
        grid.ColumnDefinitions.Add(new(){Width=new(1,SW.GridUnitType.Star)});
        grid.ColumnDefinitions.Add(new(){Width=new(190)});
        grid.ColumnDefinitions.Add(new(){Width=new(1.35,SW.GridUnitType.Star)});
        foreach(var element in new[]{name,action,value}){
            C.Grid.SetColumn(element,grid.Children.Count);
            grid.Children.Add(element);
        }
        return grid;
    }

    sealed class Row
    {
        public readonly BatchKey Key;
        public readonly C.Grid View;
        public readonly C.CheckBox Check=new(){VerticalAlignment=SW.VerticalAlignment.Center};
        public readonly C.ComboBox Actions=new(){Margin=new(0,0,8,0),IsEnabled=false};
        public readonly C.TextBox Value=new(){IsEnabled=false};
        readonly BatchAction[] choices;
        readonly Dictionary<BatchAction,string> drafts=[];
        BatchAction action;
        public BatchInput Input=>new(Key,action,Value.Text,Check.IsChecked==true);

        public void Reset(string? text)
        {
            Check.IsChecked=false;
            Actions.SelectedIndex=0;
            drafts.Clear();
            Value.Text=text??"";
        }

        public Row(BatchSummary summary,Action changed)
        {
            Key=summary.Field.Key;
            string label=Label(Key);
            bool locked=summary.Field.Type==BatchFieldType.ReadOnly;
            Check.Content=new C.TextBlock{Text=label,TextWrapping=SW.TextWrapping.Wrap,Margin=new(0,0,5,0)};
            Check.IsEnabled=!locked;
            Check.ToolTip=locked?UiText.Current["BatchProtected"]:label;
            C.ToolTipService.SetShowOnDisabled(Check,true);
            choices=summary.Field.Type==BatchFieldType.Number?[BatchAction.Replace,BatchAction.Clear]:Enum.GetValues<BatchAction>();
            var labels=UiText.Current["BatchActions"].Split('|');
            Actions.ItemsSource=locked?new[]{UiText.Current["BatchProtected"].Split(" · ")[0]}:choices.Select(a=>labels[(int)a]).ToArray();
            Actions.SelectedIndex=0;
            Value.Text=summary.CommonValue??"";
            var hint=new C.TextBlock{Text=UiText.Current["BatchMixed"],FontStyle=SW.FontStyles.Italic,
                VerticalAlignment=SW.VerticalAlignment.Center,Margin=new(10,0,4,0),IsHitTestVisible=false};
            hint.SetResourceReference(C.TextBlock.ForegroundProperty,"AccentTextFillColorPrimaryBrush");
            View=Line(Check,Actions,new C.Grid{Children={Value,hint}});
            SW.Automation.AutomationProperties.SetName(Check,label);
            SW.Automation.AutomationProperties.SetName(Actions,label+" · "+UiText.Current["BatchAction"]);
            SW.Automation.AutomationProperties.SetName(Value,label);
            void Hint()=>hint.Visibility=summary.Mixed && action==BatchAction.Replace && Value.Text.Length==0?SW.Visibility.Visible:SW.Visibility.Collapsed;
            Hint();
            Value.TextChanged+=(_,_)=>{Hint();changed();};
            DialogFrame.OnToggle(Check,()=>{
                Actions.IsEnabled=Check.IsChecked==true;
                Value.IsEnabled=Actions.IsEnabled && action!=BatchAction.Clear;
                if(Value.IsEnabled){Value.Focus();Value.SelectAll();}
                changed();
            });
            Actions.SelectionChanged+=(_,_)=>{
                drafts[action]=Value.Text;
                action=choices[Actions.SelectedIndex];
                Value.IsEnabled=Actions.IsEnabled && action!=BatchAction.Clear;
                Value.Text=action==BatchAction.Clear?"":drafts.GetValueOrDefault(action,"");
                Hint();changed();
            };
        }
    }

    void ShowFields()
    {
        void Dock(SW.UIElement control,C.Dock side){
            C.DockPanel.SetDock(control,side);
            body.Children.Add(control);
        }
        var original=selection;
        var add=DialogFrame.Secondary(UiText.Current["BatchAdd"]);
        var reset=DialogFrame.Secondary(UiText.Current["BatchReset"]);
        add.Click+=(_,_)=>AddTag();
        reset.Click+=(_,_)=>{
            search.Focus();
            var defaults=original.Fields.ToDictionary(f=>f.Field.Key);
            foreach(var row in rows.ToArray()){
                if(defaults.TryGetValue(row.Key,out var field))row.Reset(field.CommonValue);
                else{
                    // Keep the visual attached until close while its theme animations finish.
                    rows.Remove(row);
                    row.View.Visibility=SW.Visibility.Collapsed;
                    row.Check.IsChecked=false;
                    row.Value.Clear();
                }
            }
            selection=original;
            search.Clear();
            Filter();
        };
        var tools=new C.DockPanel{Margin=new(0,8,0,0),LastChildFill=false};
        C.DockPanel.SetDock(reset,C.Dock.Right);
        tools.Children.Add(add);tools.Children.Add(reset);
        Dock(error,C.Dock.Bottom);
        Dock(tools,C.Dock.Bottom);
        SW.Automation.AutomationProperties.SetName(search,UiText.Current["BatchSearch"]);
        Dock(search,C.Dock.Top);
        C.TextBlock Head(string key)=>new(){Text=UiText.Current[key],FontWeight=SW.FontWeights.SemiBold,Margin=new(0,8,0,3)};
        Dock(Line(Head("BatchTag"),Head("BatchAction"),Head("Value")),C.Dock.Top);
        body.Children.Add(new C.ScrollViewer{Content=list,VerticalScrollBarVisibility=C.ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility=C.ScrollBarVisibility.Disabled});
        search.TextChanged+=(_,_)=>Filter();
        PreviewKeyDown+=(_,e)=>{
            if(System.Windows.Input.Keyboard.Modifiers==System.Windows.Input.ModifierKeys.Control && e.Key==System.Windows.Input.Key.F){
                search.Focus();search.SelectAll();e.Handled=true;
            }
        };
        Populate();
        search.Focus();
    }

    void Populate()
    {
        foreach(var summary in selection.Fields.OrderBy(s=>Label(s.Field.Key),StringComparer.Create(UiText.DisplayCulture,true))){
            var row=new Row(summary,RefreshPlan);
            rows.Add(row);
            list.Children.Add(row.View);
        }
        Filter();
    }

    void Filter()
    {
        foreach(var row in rows)row.View.Visibility=UiText.DisplayCulture.CompareInfo.IndexOf(Label(row.Key),search.Text,System.Globalization.CompareOptions.IgnoreCase)>=0
            ?SW.Visibility.Visible:SW.Visibility.Collapsed;
        RefreshPlan();
    }

    void RefreshPlan()
    {
        plan=BatchTagPlan.Calculate(selection,rows.Select(r=>r.Input));
        int hidden=rows.Count(r=>r.Check.IsChecked==true && r.View.Visibility==SW.Visibility.Collapsed);
        status.Text=UiText.Format("BatchStatus",plan.Selected,plan.Changed,plan.Unchanged,plan.Skipped)
            +(hidden==0?"":UiText.Format("BatchHidden",hidden));
        error.Text=plan.Valid?"":Problem(plan.Problems.Keys.First(),plan.Problems.Values.First());
        write.IsEnabled=plan.Valid && plan.Changed>0;
    }
}
