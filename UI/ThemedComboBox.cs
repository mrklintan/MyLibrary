namespace MyLibrary.UI;

sealed class ThemedComboBox : ComboBox
{
    protected override void WndProc(ref Message m)
    {
        base.WndProc(ref m);
        const int Paint=0x000F, Print=0x0317, PrintClient=0x0318;
        if(m.Msg is not (Paint or Print or PrintClient) || BackColor.GetBrightness()>0.5f)return;
        using var g=m.Msg==Paint || m.WParam==IntPtr.Zero ? CreateGraphics() : Graphics.FromHdc(m.WParam);
        int width=SystemInformation.VerticalScrollBarWidth+3;
        var area=new Rectangle(Width-width-1,1,width,Height-2);
        using var fill=new SolidBrush(BackColor);
        g.FillRectangle(fill,area);
        int x=area.Left+area.Width/2,y=Height/2;
        using var pen=new Pen(ForeColor,1.5f);
        g.DrawLines(pen,new Point[]{new(x-4,y-2),new(x,y+2),new(x+4,y-2)});
    }
}
