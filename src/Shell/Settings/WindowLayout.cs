using System.Drawing;
using SW = System.Windows;

namespace MyLibrary.Shell.Settings;

internal static class WindowLayout
{
    internal static void Restore(SW.Window window,MyLibrary.App.Settings settings)=>
        Restore(window,settings.Bounds,settings.ShellPlacement,settings.Maximized);

    // Bounds are physical pixels from older versions or other windows; a placement is monitor-relative DIPs.
    internal static void Restore(SW.Window window,Rectangle bounds,MyLibrary.App.WindowPlacement? placement,bool maximized)
    {
        if(placement!=null && (!double.IsFinite(placement.Left) || !double.IsFinite(placement.Top) ||
            !double.IsFinite(placement.Width) || !double.IsFinite(placement.Height) || placement.Width<=0 || placement.Height<=0))
            throw new InvalidDataException(UiText.Current["InvalidSavedWindowPosition"]);
        var screen=Monitors.All().FirstOrDefault(item=>item.DeviceName==placement?.Screen) is {DeviceName:not null} saved ? saved : Monitors.FromRectangle(bounds);
        var minimum=new SW.Size(window.MinWidth,window.MinHeight);
        window.WindowStartupLocation=SW.WindowStartupLocation.Manual;
        window.Left=screen.WorkingArea.Left;window.Top=screen.WorkingArea.Top;
        window.SourceInitialized+=(_,_)=>
        {
            var dpi=SW.Media.VisualTreeHelper.GetDpi(window);
            var area=screen.WorkingArea;
            var available=new SW.Size(area.Width/dpi.DpiScaleX,area.Height/dpi.DpiScaleY);
            // Older versions stored physical screen pixels; new placements are monitor-relative DIPs.
            var desired=placement==null
                ?new SW.Rect((bounds.X-area.X)/dpi.DpiScaleX,(bounds.Y-area.Y)/dpi.DpiScaleY,
                    Math.Max(1,bounds.Width/dpi.DpiScaleX),Math.Max(1,bounds.Height/dpi.DpiScaleY))
                :new SW.Rect(placement.Left,placement.Top,placement.Width,placement.Height);
            var fitted=Fit(desired,minimum,available);
            window.MinWidth=Math.Min(minimum.Width,available.Width);
            window.MinHeight=Math.Min(minimum.Height,available.Height);
            window.Left=area.X/dpi.DpiScaleX+fitted.X;
            window.Top=area.Y/dpi.DpiScaleY+fitted.Y;
            window.Width=fitted.Width;window.Height=fitted.Height;
            if(maximized)window.WindowState=SW.WindowState.Maximized;
        };
        window.DpiChanged+=(_,e)=>
        {
            var area=Monitors.FromHandle(new SW.Interop.WindowInteropHelper(window).Handle).WorkingArea;
            window.MinWidth=Math.Min(minimum.Width,area.Width/e.NewDpi.DpiScaleX);
            window.MinHeight=Math.Min(minimum.Height,area.Height/e.NewDpi.DpiScaleY);
        };
    }

    internal static SW.Rect Fit(SW.Rect desired,SW.Size minimum,SW.Size available)
    {
        double width=Math.Clamp(desired.Width,Math.Min(minimum.Width,available.Width),available.Width);
        double height=Math.Clamp(desired.Height,Math.Min(minimum.Height,available.Height),available.Height);
        return new(Math.Clamp(desired.X,0,available.Width-width),Math.Clamp(desired.Y,0,available.Height-height),width,height);
    }

    internal static MyLibrary.App.WindowPlacement CapturePlacement(SW.Window window)
    {
        var bounds=Capture(window);
        var screen=Monitors.FromRectangle(bounds);
        var dpi=SW.Media.VisualTreeHelper.GetDpi(window);
        return new(screen.DeviceName,(bounds.X-screen.WorkingArea.X)/dpi.DpiScaleX,
            (bounds.Y-screen.WorkingArea.Y)/dpi.DpiScaleY,bounds.Width/dpi.DpiScaleX,bounds.Height/dpi.DpiScaleY);
    }

    internal static Rectangle Capture(SW.Window window)
    {
        var bounds=window.WindowState==SW.WindowState.Normal
            ?new SW.Rect(window.Left,window.Top,window.ActualWidth,window.ActualHeight):window.RestoreBounds;
        var dpi=SW.Media.VisualTreeHelper.GetDpi(window);
        return new((int)Math.Round(bounds.X*dpi.DpiScaleX),(int)Math.Round(bounds.Y*dpi.DpiScaleY),
            (int)Math.Round(bounds.Width*dpi.DpiScaleX),(int)Math.Round(bounds.Height*dpi.DpiScaleY));
    }
}
