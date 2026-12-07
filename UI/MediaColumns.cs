using System.Collections;
using System.Data;
using System.Runtime.InteropServices;

namespace MyLibrary.UI;

internal static class MediaColumns
{
    internal static string Format(string column,long value)=>column switch{
        "Storlek" when value>=1024*1024=>$"{value/(1024m*1024):N1} MB",
        "Storlek" when value>=1024=>$"{value/1024m:N1} kB",
        "Storlek"=>$"{value:N0} B",
        "Längd" when value<0=>"",
        "Längd" when value>=3600=>$"{value/3600}:{value/60%60:00}:{value%60:00}",
        "Längd" when value>=60=>$"{value/60}:{value%60:00}",
        "Längd"=>$"{value:00}",
        "Ändrad"=>new DateTime(value,DateTimeKind.Utc).ToLocalTime().ToString("g"),
        _=>value.ToString()
    };
}

// A Details list owns a separate native header window which receives the mouse messages.
internal sealed class DuplicateHeader(Action<Point> open):NativeWindow,IDisposable
{
    [DllImport("user32.dll")]
    static extern nint SendMessage(nint hwnd,int message,nint wParam,nint lParam);
    [DllImport("user32.dll")]
    static extern bool ClientToScreen(nint hwnd,ref Point point);
    public void Attach(ListView list)=>AssignHandle(SendMessage(list.Handle,0x101F,0,0)); // LVM_GETHEADER
    protected override void WndProc(ref Message m)
    {
        if(m.Msg==0x0205){ // WM_RBUTTONUP in header coordinates
            int coordinates=(int)m.LParam;
            var point=new Point((short)coordinates,(short)(coordinates>>16));
            ClientToScreen(Handle,ref point);
            open(point);return;
        }
        base.WndProc(ref m);
    }
    public void Dispose(){if(Handle!=0)ReleaseHandle();}
}

internal sealed class DuplicateColumnComparer(string column,bool descending):IComparer
{
    public int Compare(object? x,object? y)
    {
        var left=(ListViewItem)x!;var right=(ListViewItem)y!;
        var a=(DataRow)left.Tag!;var b=(DataRow)right.Tag!;
        int order=column=="Markering"?string.Compare(left.Text,right.Text,StringComparison.CurrentCultureIgnoreCase):
            Comparer.Default.Compare(a[column] is DBNull?null:a[column],b[column] is DBNull?null:b[column]);
        return descending?-Math.Sign(order):order;
    }
}
