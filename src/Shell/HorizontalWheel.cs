using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;

namespace MyLibrary.Shell;

internal static class HorizontalWheel
{
    const int MouseWheel=0x020A,MouseHWheel=0x020E,Shift=0x0004,Control=0x0008;

    internal static void Attach(ItemsControl control)
    {
        // AvalonDock can move the same control to another HWND when it floats.
        HwndSourceHook hook=OnMessage;
        PresentationSource.AddSourceChangedHandler(control,(_,e)=>{
            if(e.OldSource is HwndSource {IsDisposed:false} old)old.RemoveHook(hook);
            if(e.NewSource is HwndSource source)source.AddHook(hook);
        });

        nint OnMessage(nint hwnd,int message,nint wParam,nint lParam,ref bool handled)
        {
            if(message!=MouseHWheel && !(message==MouseWheel && (wParam & (Shift|Control))==Shift))return 0;
            if(!control.IsVisible || !control.IsEnabled)return 0;
            // Wheel coordinates are signed screen pixels, including on monitors left of the primary.
            var screen=new Point(unchecked((short)lParam),unchecked((short)(lParam>>16)));
            if(control.InputHitTest(control.PointFromScreen(screen))==null)return 0;
            if(FindViewer(control) is not {ScrollableWidth:>0} viewer)return 0;

            // Right tilt is positive. Shift + wheel down also moves right.
            int delta=unchecked((short)(wParam>>16));
            double distance=delta*(message==MouseHWheel?1:-1)*48.0/120;
            viewer.ScrollToHorizontalOffset(viewer.HorizontalOffset+distance);
            handled=true;
            return 0;
        }
    }

    static ScrollViewer? FindViewer(DependencyObject parent)
    {
        for(int i=0;i<VisualTreeHelper.GetChildrenCount(parent);i++){
            var child=VisualTreeHelper.GetChild(parent,i);
            if(child is ScrollViewer viewer)return viewer;
            if(FindViewer(child) is {} nested)return nested;
        }
        return null;
    }
}
