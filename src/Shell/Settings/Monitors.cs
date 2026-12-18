using System.Drawing;
using System.Runtime.InteropServices;

namespace MyLibrary.Shell.Settings;

// WPF has no monitor API; device names match the screen names saved in settings.json.
internal readonly record struct MonitorArea(string DeviceName,Rectangle WorkingArea);

internal static class Monitors
{
    internal static IReadOnlyList<MonitorArea> All()
    {
        List<MonitorArea> monitors=[];
        EnumDisplayMonitors(0,0,(monitor,_,_,_)=>{monitors.Add(Read(monitor));return true;},0);
        return monitors;
    }

    internal static MonitorArea FromRectangle(Rectangle bounds)
    {
        var rect=new Rect{Left=bounds.Left,Top=bounds.Top,Right=bounds.Right,Bottom=bounds.Bottom};
        return Read(MonitorFromRect(ref rect,DefaultToNearest));
    }

    internal static MonitorArea FromHandle(nint window)=>Read(MonitorFromWindow(window,DefaultToNearest));

    static MonitorArea Read(nint monitor)
    {
        var info=new MonitorInfoEx{Size=Marshal.SizeOf<MonitorInfoEx>()};
        if(!GetMonitorInfo(monitor,ref info))throw new InvalidOperationException(UiText.Current["CouldNotReadTheScreenWorkArea"]);
        var work=info.Work;
        return new(info.Device,Rectangle.FromLTRB(work.Left,work.Top,work.Right,work.Bottom));
    }

    const uint DefaultToNearest=2;
    [StructLayout(LayoutKind.Sequential)] struct Rect { public int Left,Top,Right,Bottom; }
    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
    struct MonitorInfoEx
    {
        public int Size; public Rect Monitor; public Rect Work; public uint Flags;
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=32)] public string Device;
    }
    delegate bool MonitorEnum(nint monitor,nint dc,nint rect,nint data);
    [DllImport("user32.dll")] static extern bool EnumDisplayMonitors(nint dc,nint clip,MonitorEnum callback,nint data);
    [DllImport("user32.dll")] static extern nint MonitorFromRect(ref Rect rect,uint flags);
    [DllImport("user32.dll")] static extern nint MonitorFromWindow(nint window,uint flags);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern bool GetMonitorInfo(nint monitor,ref MonitorInfoEx info);
}
