namespace MyLibrary.UI;

// A managed tab strip keeps the ribbon background and focus cues legible in both themes.
sealed class RibbonStrip : UserControl
{
    readonly FlowLayoutPanel strip = new() { Dock = DockStyle.Top, Height = 32, WrapContents = false, Margin = Padding.Empty };
    readonly Panel content = new() { Dock = DockStyle.Fill };
    readonly List<Button> buttons = [];
    readonly List<Control> pages = [];
    int selected;
    [System.ComponentModel.DefaultValue(0)] internal int SelectedIndex {
        get => selected;
        set {
            selected = value;
            for(int i=0;i<pages.Count;i++){
                pages[i].Visible=i==selected;
                buttons[i].AccessibleDescription=i==selected?"Vald flik":"Flik";
            }
            strip.Invalidate(true);
        }
    }
    public RibbonStrip() { Controls.Add(content); Controls.Add(strip); }
    public void AddPage(string title,Control page)
    {
        int index=pages.Count;
        var button=new Button { Text=title, AutoSize=true, AutoSizeMode=AutoSizeMode.GrowAndShrink,
            FlatStyle=FlatStyle.Flat, Padding=new Padding(6,0,6,0), Margin=Padding.Empty, AccessibleRole=AccessibleRole.PageTab };
        button.FlatAppearance.BorderSize=0;
        button.Click+=(_,_)=>SelectedIndex=index;
        button.Paint+=(_,e)=>{
            if(index!=selected)return;
            using var pen=new Pen(AppTheme.Accent,3);
            e.Graphics.DrawLine(pen,2,button.Height-2,button.Width-2,button.Height-2);
        };
        pages.Add(page);buttons.Add(button);content.Controls.Add(page);strip.Controls.Add(button);
        page.Visible=index==selected;
    }
}


