using System.Runtime.InteropServices;

namespace MyLibrary.UI;

// All application-defined colors live here. Both palettes use the same control and menu renderers.
internal sealed class AppTheme(bool dark)
{
    public static AppTheme Light { get; }=new(false);
    public static AppTheme Dark { get; }=new(true);
    public Color Background => dark ? Color.FromArgb(32,36,43) : Color.FromArgb(245,247,250);
    public Color Surface => dark ? Color.FromArgb(43,48,57) : Color.White;
    public Color Text => dark ? Color.WhiteSmoke : Color.FromArgb(30,43,59);
    public Color DisabledText => dark ? Color.Silver : Color.DimGray;
    public Color Border => dark ? Color.DimGray : Color.Gainsboro;
    public Color Selection => Color.FromArgb(37,91,148);
    public Color SelectedText => Color.White;
    public Color InactiveSelection => Color.FromArgb(43,89,137);
    public Color DropTarget => dark ? Color.FromArgb(28,95,75) : Color.FromArgb(11,108,77);
    public Color MissingLink => dark ? Color.LightSalmon : Color.DarkRed;
    public Color Marked => Color.FromArgb(151,39,46);
    public Color MarkedSelection => Color.DarkRed;
    public static Color Accent => Color.FromArgb(57,146,211);

    public static void SetWindowsMode(bool dark)
    {
        var mode=dark?SystemColorMode.Dark:SystemColorMode.Classic;
        if(Application.ColorMode!=mode)Application.SetColorMode(mode);
    }

    [DllImport("uxtheme.dll",CharSet=CharSet.Unicode)]
    static extern int SetWindowTheme(nint handle,string? theme,string? classes);

    void ApplyNative(object? sender,EventArgs e)
    {
        if(sender is not Control control)return;
        if(control is ProgressBar bar && bar.Style!=ProgressBarStyle.Marquee){
            SetWindowTheme(bar.Handle,"","");
            bar.BackColor=Surface;
            bar.ForeColor=Accent;
            // The native progress control ignores managed colors while visual styles are active.
            SendMessage(bar.Handle,0x2001,0,ColorTranslator.ToWin32(Surface)); // PBM_SETBKCOLOR
            SendMessage(bar.Handle,0x0409,0,ColorTranslator.ToWin32(Accent));  // PBM_SETBARCOLOR
        }else{
            SetWindowTheme(control.Handle,dark?"DarkMode_Explorer":"Explorer",null);
        }
    }

    [DllImport("user32.dll",CharSet=CharSet.Unicode)]
    static extern nint SendMessage(nint hwnd,int message,nint wParam,nint lParam);

    void PaintDisabledButton(object? sender,PaintEventArgs e)
    {
        if(sender is not Button {Enabled:false,Image:null} button || button.Text.Length==0)return;
        var area=button.ClientRectangle;
        area.Inflate(-button.FlatAppearance.BorderSize,-button.FlatAppearance.BorderSize);
        using var brush=new SolidBrush(Surface);
        e.Graphics.FillRectangle(brush,area);
        TextRenderer.DrawText(e.Graphics,button.Text,button.Font,area,DisabledText,
            TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.WordBreak|
            (button.UseMnemonic?TextFormatFlags.HidePrefix:TextFormatFlags.NoPrefix));
    }

    public void Apply(Control control)
    {
        control.ForeColor=Text;
        control.BackColor=control is TextBoxBase or ComboBox or TreeView or ListBox or ListView or Button ? Surface : Background;
        if(control is Button button){
            button.FlatStyle=FlatStyle.Flat;
            button.FlatAppearance.BorderColor=Border;
            button.UseVisualStyleBackColor=false;
            button.Paint-=Dark.PaintDisabledButton;
            if(dark)button.Paint+=PaintDisabledButton;
        }
        if(control is ComboBox combo)combo.FlatStyle=FlatStyle.Flat;
        if(control is DataGridView grid){
            grid.EnableHeadersVisualStyles=false;
            grid.BackgroundColor=Background;grid.GridColor=Border;
            grid.DefaultCellStyle.BackColor=Surface;grid.DefaultCellStyle.ForeColor=Text;
            grid.DefaultCellStyle.SelectionBackColor=Selection;grid.DefaultCellStyle.SelectionForeColor=SelectedText;
            grid.ColumnHeadersDefaultCellStyle.BackColor=Background;grid.ColumnHeadersDefaultCellStyle.ForeColor=Text;
            grid.ColumnHeadersDefaultCellStyle.SelectionBackColor=Background;grid.ColumnHeadersDefaultCellStyle.SelectionForeColor=Text;
        }
        if(control is ListBox or TreeView or ListView or ComboBox or ScrollBar or ProgressBar or TextBoxBase){
            control.HandleCreated-=Light.ApplyNative;
            control.HandleCreated-=Dark.ApplyNative;
            control.HandleCreated+=ApplyNative;
            if(control.IsHandleCreated)ApplyNative(control,EventArgs.Empty);
        }
        foreach(Control child in control.Controls)Apply(child);
    }

    public void ApplyMenu(ToolStrip menu)
    {
        menu.BackColor=Surface;
        menu.ForeColor=Text;
        menu.Renderer=renderer??=new MenuRenderer(this);
        foreach(var item in menu.Items.OfType<ToolStripDropDownItem>())
        {
            if(item.Tag is string glyph){
                var previous=item.Image;
                var size=menu.ImageScalingSize;
                var icon=new Bitmap(size.Width,size.Height);
                using(var g=Graphics.FromImage(icon))DrawGlyph(g,glyph,new Rectangle(Point.Empty,size),Text);
                if(previous==null)item.Disposed+=(_,_)=>item.Image?.Dispose();
                item.Image=icon;
                previous?.Dispose();
            }
            if(item.HasDropDownItems)ApplyMenu(item.DropDown);
        }
    }
    static void DrawGlyph(Graphics g,string glyph,Rectangle bounds,Color color)
    {
        using var font=new Font("Segoe MDL2 Assets",Math.Max(1,bounds.Height-2),GraphicsUnit.Pixel);
        using var brush=new SolidBrush(color);
        using var format=new StringFormat {Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center};
        g.DrawString(glyph,font,brush,bounds,format);
    }
    MenuRenderer? renderer;

    sealed class MenuRenderer(AppTheme theme):ToolStripProfessionalRenderer(new MenuColors(theme))
    {
        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            e.TextColor=Ink(e.Item);
            base.OnRenderItemText(e);
        }
        protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e)
        {
            e.ArrowColor=Ink(e.Item);
            base.OnRenderArrow(e);
        }
        protected override void OnRenderItemImage(ToolStripItemImageRenderEventArgs e)
        {
            if(e.Item.Tag is string glyph && (e.Item.Selected || e.Item.Pressed || !e.Item.Enabled))DrawGlyph(e.Graphics,glyph,e.ImageRectangle,Ink(e.Item));
            else base.OnRenderItemImage(e);
        }
        protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e)
        {
            var r=e.ImageRectangle;
            using var pen=new Pen(Ink(e.Item),Math.Max(2f,r.Width/8f));
            e.Graphics.DrawLines(pen,new Point[]{
                new(r.Left+r.Width/5,r.Top+r.Height/2),
                new(r.Left+2*r.Width/5,r.Top+3*r.Height/4),
                new(r.Left+4*r.Width/5,r.Top+r.Height/4)});
        }
        Color Ink(ToolStripItem? item)=>item?.Enabled==false ? theme.DisabledText :
            item is {Selected:true} or {Pressed:true} ? theme.SelectedText : theme.Text;
    }

    sealed class MenuColors(AppTheme theme):ProfessionalColorTable
    {
        public override Color ToolStripDropDownBackground=>theme.Surface;
        public override Color ImageMarginGradientBegin=>theme.Surface;
        public override Color ImageMarginGradientMiddle=>theme.Surface;
        public override Color ImageMarginGradientEnd=>theme.Surface;
        public override Color MenuItemSelected=>theme.Selection;
        public override Color MenuItemSelectedGradientBegin=>theme.Selection;
        public override Color MenuItemSelectedGradientEnd=>theme.Selection;
        public override Color MenuItemPressedGradientBegin=>theme.Selection;
        public override Color MenuItemPressedGradientMiddle=>theme.Selection;
        public override Color MenuItemPressedGradientEnd=>theme.Selection;
        public override Color MenuItemBorder=>theme.Selection;
        public override Color MenuBorder=>theme.Border;
        public override Color SeparatorDark=>theme.Border;
        public override Color SeparatorLight=>theme.Surface;
        public override Color CheckBackground=>theme.Surface;
        public override Color CheckSelectedBackground=>theme.Selection;
        public override Color CheckPressedBackground=>theme.Selection;
    }
}
