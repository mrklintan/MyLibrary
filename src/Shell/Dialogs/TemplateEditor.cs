using MyLibrary.TagFileNames;
using SW = System.Windows;
using Controls = System.Windows.Controls;
using Input = System.Windows.Input;
using Ui = Wpf.Ui.Controls;

namespace MyLibrary.Shell.Dialogs;

// A one-line template editor: free text boxes with field chips between them. A \ in the text is a folder separator.
internal sealed class TemplateEditor : Controls.Border
{
    readonly Controls.WrapPanel panel=new();
    Controls.TextBox last=null!;
    readonly bool import;
    readonly Dictionary<Ui.Button,string> options=new();

    internal event Action? Changed;

    internal TemplateEditor(FileNameTemplate template,bool import=false)
    {
        this.import=import;
        BorderThickness=new SW.Thickness(1);CornerRadius=new SW.CornerRadius(4);Padding=new SW.Thickness(4);
        SetResourceReference(BorderBrushProperty,"ControlStrokeColorDefaultBrush");
        Child=panel;
        // Chips are dragged within the line; the tunnelling handlers keep the text boxes from treating them as text.
        panel.Background=SW.Media.Brushes.Transparent;panel.AllowDrop=true;
        panel.PreviewDragOver+=(_,e)=>{e.Effects=Dragged(e) is null?SW.DragDropEffects.None:SW.DragDropEffects.Move;e.Handled=true;};
        panel.PreviewDrop+=(_,e)=>{if(Dragged(e) is {} chip){var (box,caret)=DropAt(e,chip);Move(chip,box,caret);}e.Handled=true;};
        Load(template);
    }

    internal void Load(FileNameTemplate template)
    {
        panel.Children.Clear();options.Clear();
        last=AddText("",0);
        foreach(var part in template.Parts){
            if(part.Kind==PartKind.Field){AddChip(part.Value,panel.Children.Count,part.Option);last=AddText("",panel.Children.Count);}
            else last.Text+=part.Kind==PartKind.Folder?"\\":part.Value;
        }
        NameTexts();
        Changed?.Invoke();
    }

    internal FileNameTemplate Template=>new(panel.Children.Cast<SW.UIElement>().SelectMany(child=>child switch{
        Controls.TextBox text=>text.Text.Split('\\').SelectMany((piece,i)=>i==0?[new TemplatePart(PartKind.Text,piece)]:
            new[]{TemplatePart.Folder,new TemplatePart(PartKind.Text,piece)}),
        _=>[new TemplatePart(PartKind.Field,(string)((Ui.Button)child).Tag,options.GetValueOrDefault((Ui.Button)child,""))]}));

    // Splits the last focused text at its caret and puts the chip between the halves.
    internal void Insert(string field)
    {
        int index=Split(last,last.CaretIndex);
        AddChip(field,index);
        var next=(Controls.TextBox)panel.Children[index+1];
        next.Focus();next.CaretIndex=0;
        NameTexts();
        Changed?.Invoke();
    }

    // Moves the same chip to a caret position in a text box; the texts on both sides of its old place are joined.
    internal void Move(SW.UIElement chip,Controls.TextBox target,int caret)
    {
        int at=panel.Children.IndexOf(chip);
        var before=(Controls.TextBox)panel.Children[at-1];
        if(target==panel.Children[at+1]){target=before;caret+=before.Text.Length;}
        Join(chip);
        panel.Children.Insert(Split(target,caret),chip);
        chip.Focus();
        NameTexts();
        Changed?.Invoke();
    }

    // Cuts a text at the caret; the second half becomes a new text box. Returns the index between the halves.
    int Split(Controls.TextBox box,int caret)
    {
        int index=panel.Children.IndexOf(box);
        string rest=box.Text[caret..];
        box.Text=box.Text[..caret];
        AddText(rest,index+1);
        return index+1;
    }

    // Takes a chip out and joins the texts on both sides. Returns the joined box and the caret at the joint.
    (Controls.TextBox box,int caret) Join(SW.UIElement chip)
    {
        int at=panel.Children.IndexOf(chip);
        var before=(Controls.TextBox)panel.Children[at-1];var after=(Controls.TextBox)panel.Children[at+1];
        int caret=before.Text.Length;
        panel.Children.Remove(chip);panel.Children.Remove(after);
        before.Text+=after.Text;
        if(last==after)last=before;
        return (before,caret);
    }

    // Ctrl+Left/Right swaps a chip with the neighbouring chip; the free text stays where it is.
    internal void Swap(SW.UIElement chip,int step)
    {
        int at=panel.Children.IndexOf(chip),other=at+2*step;
        if(other<1 || other>panel.Children.Count-2)return;
        int low=Math.Min(at,other),high=Math.Max(at,other);
        var (first,second)=(panel.Children[low],panel.Children[high]);
        panel.Children.RemoveAt(high);panel.Children.RemoveAt(low);
        panel.Children.Insert(low,second);panel.Children.Insert(high,first);
        chip.Focus();
        NameTexts();
        Changed?.Invoke();
    }

    SW.UIElement? Dragged(SW.DragEventArgs e)=>e.Data.GetData(typeof(TemplateEditor)) is SW.UIElement chip && panel.Children.Contains(chip)?chip:null;

    // A drop on text lands at the nearest character; on a chip, before or after it by the half that was hit.
    (Controls.TextBox box,int caret) DropAt(SW.DragEventArgs e,SW.UIElement dragged)
    {
        var hit=panel.InputHitTest(e.GetPosition(panel)) as SW.DependencyObject;
        while(hit!=null && SW.Media.VisualTreeHelper.GetParent(hit)!=panel)hit=SW.Media.VisualTreeHelper.GetParent(hit);
        Controls.TextBox Text(int index)=>(Controls.TextBox)panel.Children[index];
        if(hit is Controls.TextBox box){
            var point=e.GetPosition(box);
            int index=box.GetCharacterIndexFromPoint(point,true);
            if(index<0)return (box,box.Text.Length);
            var rect=box.GetRectFromCharacterIndex(index);
            return (box,point.X>(rect.Left+box.GetRectFromCharacterIndex(index,true).Left)/2?index+1:index);
        }
        if(hit is SW.FrameworkElement chip && chip!=dragged){
            int at=panel.Children.IndexOf(chip);
            return e.GetPosition(chip).X<chip.ActualWidth/2?(Text(at-1),Text(at-1).Text.Length):(Text(at+1),0);
        }
        if(hit==dragged){int at=panel.Children.IndexOf(dragged);return (Text(at+1),0);}
        return (Text(panel.Children.Count-1),Text(panel.Children.Count-1).Text.Length);
    }

    Controls.TextBox AddText(string text,int index)
    {
        var box=new Controls.TextBox{Text=text,MinWidth=24,BorderThickness=new SW.Thickness(0),Background=SW.Media.Brushes.Transparent,
            VerticalAlignment=SW.VerticalAlignment.Center};
        // The free text reads as part of one line: frame and fill show only on focus or hover.
        foreach(string key in new[]{"ControlStrokeColorDefaultBrush","TextControlBackgroundDisabled","TextControlBorderBrushDisabled"})
            box.Resources[key]=SW.Media.Brushes.Transparent;
        box.TextChanged+=(_,_)=>Changed?.Invoke();
        box.GotKeyboardFocus+=(_,_)=>last=box;
        box.PreviewKeyDown+=(_,e)=>{
            int at=panel.Children.IndexOf(box);
            bool start=box.CaretIndex==0 && box.SelectionLength==0,end=box.CaretIndex==box.Text.Length && box.SelectionLength==0;
            if(e.Key==Input.Key.Back && start && at>0){Remove(panel.Children[at-1]);e.Handled=true;}
            else if(e.Key==Input.Key.Delete && end && at<panel.Children.Count-1){Remove(panel.Children[at+1]);e.Handled=true;}
            else if(e.Key==Input.Key.Left && start && at>0){panel.Children[at-1].Focus();e.Handled=true;}
            else if(e.Key==Input.Key.Right && end && at<panel.Children.Count-1){panel.Children[at+1].Focus();e.Handled=true;}
        };
        panel.Children.Insert(index,box);
        return box;
    }

    void AddChip(string field,int index,string option="")
    {
        string name=UiLabels.Label(TagFields.Name(field)!);
        Ui.Button chip=null!;
        if(!TagFields.Numeric(field))chip=DialogFrame.Chip(name,UiText.Current["FieldText"]+name,()=>Remove(chip));
        else{
            chip=DialogFrame.Secondary(name);
            chip.MinWidth=0;
            void Set(string value){
                options[chip]=value;
                chip.Content=name+" "+(value==""?"":value+" ")+"▾";
                SW.Automation.AutomationProperties.SetName(chip,UiText.Current["FieldText"]+name);
                Changed?.Invoke();
            }
            options[chip]=option;
            chip.Content=name+" "+(option==""?"":option+" ")+"▾";
            SW.Automation.AutomationProperties.SetName(chip,UiText.Current["FieldText"]+name);
            var menu=new Controls.ContextMenu{PlacementTarget=chip};
            void Choice(string label,Action choose){
                var item=new Controls.MenuItem{Header=label};
                item.Click+=(_,_)=>choose();
                menu.Items.Add(item);
            }
            Choice(UiText.Current["NumberDefault"],()=>Set(""));
            if(import){
                Choice(UiText.Current["NumberAny"]+" (*#)",()=>Set("*#"));
                foreach(string pattern in new[]{"#","?#","??#"})
                    Choice(pattern+"   "+new string('0',pattern.Length-1)+"1",()=>Set(pattern));
                var custom=new Controls.TextBox{MinWidth=100,Text=option,ToolTip=UiText.Current["NumberCustom"]};
                SW.Automation.AutomationProperties.SetName(custom,UiText.Current["NumberCustom"]);
                custom.KeyDown+=(_,e)=>{if(e.Key==Input.Key.Enter){Set(custom.Text);menu.IsOpen=false;e.Handled=true;}};
                menu.Items.Add(custom);
                Choice(UiText.Current["NumberCustom"],()=>Set(custom.Text));
            }else foreach(string width in new[]{"1","2","3"})
                Choice("1".PadLeft(int.Parse(width),'0'),()=>Set(width));
            Choice(UiText.Current["NumberRemove"],()=>Remove(chip));
            chip.ContextMenu=menu;
            chip.Click+=(_,_)=>menu.IsOpen=true;
        }
        chip.Tag=field;chip.Margin=new SW.Thickness(2,0,2,0);
        SW.Automation.AutomationProperties.SetHelpText(chip,UiText.Current["DragTheFieldOrPressCtrlLeftOrCtrlRightTo"]);
        SW.Point? press=null;
        chip.PreviewMouseLeftButtonDown+=(_,e)=>press=e.GetPosition(this);
        chip.PreviewMouseMove+=(_,e)=>{
            if(press is not {} start || e.LeftButton!=Input.MouseButtonState.Pressed){press=null;return;}
            var moved=e.GetPosition(this)-start;
            if(Math.Abs(moved.X)<SW.SystemParameters.MinimumHorizontalDragDistance && Math.Abs(moved.Y)<SW.SystemParameters.MinimumVerticalDragDistance)return;
            press=null;
            chip.ReleaseMouseCapture(); // the button then never sees the release, so a drag does not remove the chip
            SW.DragDrop.DoDragDrop(chip,new SW.DataObject(typeof(TemplateEditor),chip),SW.DragDropEffects.Move);
        };
        chip.PreviewKeyDown+=(_,e)=>{
            int at=panel.Children.IndexOf(chip);
            bool ctrl=Input.Keyboard.Modifiers==Input.ModifierKeys.Control;
            if(e.Key is Input.Key.Back or Input.Key.Delete){Remove(chip);e.Handled=true;}
            else if(ctrl && e.Key is Input.Key.Left or Input.Key.Right){Swap(chip,e.Key==Input.Key.Left?-1:1);e.Handled=true;}
            else if(e.Key==Input.Key.Left){Edge((Controls.TextBox)panel.Children[at-1],true);e.Handled=true;}
            else if(e.Key==Input.Key.Right){Edge((Controls.TextBox)panel.Children[at+1],false);e.Handled=true;}
        };
        panel.Children.Insert(index,chip);
    }

    static void Edge(Controls.TextBox box,bool atEnd){box.Focus();box.CaretIndex=atEnd?box.Text.Length:0;}

    // Removing a chip joins the text on both sides and keeps the caret at the joint.
    void Remove(SW.UIElement chip)
    {
        options.Remove((Ui.Button)chip);
        var (before,caret)=Join(chip);
        before.Focus();before.CaretIndex=caret;
        NameTexts();
        Changed?.Invoke();
    }

    // Each text box is named by its place so a screen reader can tell them apart.
    void NameTexts()
    {
        string? field=null;
        foreach(SW.FrameworkElement child in panel.Children)
            if(child is Controls.TextBox box)SW.Automation.AutomationProperties.SetName(box,field==null?UiText.Current["LeadingText"]:UiText.Current["TextAfter"]+field);
            else field=UiLabels.Label(TagFields.Name((string)child.Tag)!);
    }
}
