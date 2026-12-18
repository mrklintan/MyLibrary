using MyLibrary.Shell;
using MyLibrary.Shell.Settings;
using SW = System.Windows;

internal partial class Checks
{
    static void CheckDpiContext(nint handle,string name)
        =>Check(AreDpiAwarenessContextsEqual(GetWindowDpiAwarenessContext(handle),-4),
            $"{name} använder PerMonitorV2");

    static void CheckRibbonText(Fluent.Ribbon ribbon)
    {
        bool Visible(SW.DependencyObject element)
        {
            for(var current=element;current!=null;current=SW.Media.VisualTreeHelper.GetParent(current))
                if(current is SW.UIElement {Visibility:not SW.Visibility.Visible})return false;
            return true;
        }
        int labels=0;
        foreach(var button in WpfVisuals<Fluent.Button>(ribbon).Where(Visible))
        foreach(var text in WpfVisuals<SW.Controls.AccessText>(button).Where(item=>Visible(item) && !string.IsNullOrEmpty(item.Text)))
        {
            labels++;
            var origin=text.TranslatePoint(new SW.Point(),button);
            Check(origin.Y>=-1 && origin.Y+text.ActualHeight<=button.ActualHeight+1 &&
                origin.X>=-1 && origin.X+text.ActualWidth<=button.ActualWidth+1,
                $"Ribbonens hela knapptext ryms: {button.Header}");
        }
        Check(labels>0,"DPI-kontrollen granskar verkligt utlagda Ribbon-texter");
    }

    static void CheckRibbonDpi(ShellWindow window,Fluent.Ribbon ribbon,ShellViewModel model)
    {
        int tab=model.Tab;
        double originalWidth=window.Width;
        var original=SW.Media.VisualTreeHelper.GetDpi(window);
        var docking=(SW.FrameworkElement)window.FindName("Docking");
        var visibility=docking.Visibility;
        docking.Visibility=SW.Visibility.Collapsed;
        try
        {
            foreach(var language in UiText.Languages)
            {
                UiText.Current.Apply(language.Code);
                foreach(double scale in new[]{1,1.25,1.5,2})
                {
                    var dpi=new SW.DpiScale(scale,scale);
                    foreach(double width in new[]{820,1100})
                    foreach(int selected in new[]{0,1,2})
                    {
                        window.Width=width;
                        model.Tab=selected;
                        PumpShell(()=>ribbon.SelectedTabIndex==selected &&
                            WpfVisuals<Fluent.Button>(ribbon).Any(item=>item.IsVisible));
                        SettleWpfRender();
                        SW.Media.VisualTreeHelper.SetRootDpi(window,dpi);
                        ribbon.Measure(new SW.Size(width,double.PositiveInfinity));
                        ribbon.Arrange(new SW.Rect(0,0,width,ribbon.DesiredSize.Height));
                        ribbon.UpdateLayout();
                        CheckRibbonText(ribbon);
                        Check(SW.Media.VisualTreeHelper.GetDpi(ribbon).DpiScaleX==scale,
                            $"Ribbon-layout vid {scale*100}% och {width} DIP");
                        var directory=Environment.GetEnvironmentVariable("MYLIBRARY_CAPTURE_DIRECTORY");
                        if(width==1100 && selected==2 && !string.IsNullOrEmpty(directory))
                        {
                            SavePng(RenderWpf(ribbon,ribbon.ActualWidth,ribbon.ActualHeight,dpi),Path.Combine(directory,$"ribbon{LanguageSuffix}-dpi-{scale*100:0}.png"));
                        }
                    }
                    CheckSearchBars(window,model,dpi,scale);
                    var area=new SW.Size(1920/scale,1040/scale);
                    var fitted=WindowLayout.Fit(new SW.Rect(-500,900,1120,720),new SW.Size(820,520),area);
                    Check(fitted.Left>=0 && fitted.Top>=0 && fitted.Right<=area.Width && fitted.Bottom<=area.Height &&
                        fitted.Width==Math.Min(1120,area.Width) && fitted.Height==Math.Min(720,area.Height),
                        $"DIP-placering ryms i arbetsytan vid {scale*100}%");
                }
            }
        }
        finally
        {
            UiText.Current.Apply("sv");
            SW.Media.VisualTreeHelper.SetRootDpi(window,original);
            window.Width=originalWidth;
            docking.Visibility=visibility;
            model.Tab=tab;
            window.UpdateLayout();
        }
    }

    static string LanguageSuffix=>UiText.Current.CultureName=="sv-SE"?"":"-"+UiText.Current.CultureName;

    static void CheckSearchBars(SW.Window window,ShellViewModel model,SW.DpiScale dpi,double scale)
    {
        var searchRow=(SW.FrameworkElement)SW.Media.VisualTreeHelper.GetParent((SW.DependencyObject)window.FindName("SearchBox"));
        var statusBar=(SW.FrameworkElement)window.FindName("StatusBar");
        window.Width=820;
        WithBusyStatus(model,()=>
        {
            SettleWpfRender();
            SW.Media.VisualTreeHelper.SetRootDpi(window,dpi);
            window.UpdateLayout();
            foreach(var bar in new[]{searchRow,statusBar})
            foreach(var element in WpfVisuals<SW.FrameworkElement>(bar).Where(item=>item is SW.Controls.CheckBox ||
                item is SW.Controls.TextBlock {TextTrimming:SW.TextTrimming.None,IsVisible:true,Parent:SW.Controls.Grid}))
            {
                element.Measure(new SW.Size(double.PositiveInfinity,double.PositiveInfinity));
                Check(element.DesiredSize.Width-element.Margin.Left-element.Margin.Right<=element.ActualWidth+1 &&
                    element.DesiredSize.Height-element.Margin.Top-element.Margin.Bottom<=element.ActualHeight+1,
                    $"Sökraden och statusraden ryms vid {scale*100}%: {element} ({element.DesiredSize}/{element.ActualWidth}x{element.ActualHeight})");
            }
            Check(statusBar.ActualHeight>0 && searchRow.ActualHeight>0 &&
                WpfVisuals<SW.Controls.ProgressBar>(statusBar).Any(item=>item.IsVisible),$"Sökrad och statusrad med förlopp visas vid {scale*100}%");
            SaveCapture(searchRow,$"search{LanguageSuffix}-dpi-{scale*100:0}",dpi);
            ShowProgressIndicator(statusBar,dpi,()=>SaveCapture(statusBar,$"status{LanguageSuffix}-dpi-{scale*100:0}",dpi));
        });
    }
    // The library list is laid out at each DPI; header and cell text must fit their height and the capture shows the result.
    static void CheckListDpi(SW.Window window,MyLibrary.Shell.Tracks.LibraryList list)
    {
        var original=SW.Media.VisualTreeHelper.GetDpi(window);
        try
        {
            foreach(var language in UiText.Languages)
            foreach(double scale in new[]{1,1.25,1.5,2})
            {
                UiText.Current.Apply(language.Code);
                var dpi=new SW.DpiScale(scale,scale);
                SettleWpfRender();
                SW.Media.VisualTreeHelper.SetRootDpi(window,dpi);
                window.UpdateLayout();
                var texts=WpfVisuals<SW.Controls.TextBlock>(list.List).Where(item=>item.IsVisible && !string.IsNullOrWhiteSpace(item.Text)).ToArray();
                foreach(var text in texts)
                {
                    text.Measure(new SW.Size(double.PositiveInfinity,double.PositiveInfinity));
                    Check(text.DesiredSize.Height-text.Margin.Top-text.Margin.Bottom<=text.ActualHeight+1,
                        $"Bibliotekslistans text ryms i höjd vid {scale*100}%: {text.Text}");
                }
                Check(texts.Length>0 && list.List.Items.Count>0,$"Bibliotekslistan visar rubriker och rader vid {scale*100}%");
                SaveCapture(list,$"list{LanguageSuffix}-dpi-{scale*100:0}",dpi);
            }
        }
        finally
        {
            UiText.Current.Apply("sv");
            SW.Media.VisualTreeHelper.SetRootDpi(window,original);
            window.UpdateLayout();
        }
    }    // A long status with saving and scanning shows every part of the status bar at once.
    static void WithBusyStatus(ShellViewModel model,Action action)
    {
        var (status,saving,scanning)=(model.Status,model.Saving,model.Scanning);
        model.Status=UiText.Format("ScanProgress",@"C:\Musik\En mycket lång mappsökväg\Med många nivåer\Och ännu fler undermappar\Album (Deluxe Edition) … 1 234 / 5 678");
        model.Saving=model.Scanning=true;
        try { action(); }
        finally { (model.Status,model.Saving,model.Scanning)=(status,saving,scanning); }
    }
    static void CaptureStatusBar(SW.Window window,ShellViewModel model,string name)=>WithBusyStatus(model,()=>
    {
        SettleWpfRender();
        var statusBar=(SW.FrameworkElement)window.FindName("StatusBar");
        var dpi=SW.Media.VisualTreeHelper.GetDpi(window);
        ShowProgressIndicator(statusBar,dpi,()=>SaveCapture(statusBar,name,dpi));
    });
    // The indeterminate animation is not caught by an off-screen render, so captures show the bar with a fixed value.
    static void ShowProgressIndicator(SW.FrameworkElement statusBar,SW.DpiScale dpi,Action capture)
    {
        var bar=WpfVisuals<SW.Controls.ProgressBar>(statusBar).Single(item=>item.IsVisible);
        Check(bar.ActualWidth>=120,"Förloppsindikatorn har full bredd i statusraden");
        bar.IsIndeterminate=false;bar.Value=bar.Maximum*0.6;
        try { SettleWpfRender();capture(); }
        finally { bar.IsIndeterminate=true; }
    }    static void SaveCapture(SW.FrameworkElement element,string name,SW.DpiScale dpi)
    {
        var directory=Environment.GetEnvironmentVariable("MYLIBRARY_CAPTURE_DIRECTORY");
        if(string.IsNullOrEmpty(directory))return;
        // Rendering a child keeps its offset in the window, so the window is rendered and cropped to the element.
        var window=SW.Window.GetWindow(element);
        var bounds=element.TransformToAncestor(window).TransformBounds(new SW.Rect(element.RenderSize));
        var full=RenderWpf(window,window.ActualWidth,window.ActualHeight,dpi);
        int left=Math.Max(0,(int)(bounds.X*dpi.DpiScaleX)),top=Math.Max(0,(int)(bounds.Y*dpi.DpiScaleY));
        var area=new SW.Int32Rect(left,top,Math.Min(full.PixelWidth-left,(int)Math.Ceiling(bounds.Width*dpi.DpiScaleX)),
            Math.Min(full.PixelHeight-top,(int)Math.Ceiling(bounds.Height*dpi.DpiScaleY)));
        SavePng(new SW.Media.Imaging.CroppedBitmap(full,area),Path.Combine(directory,name+".png"));
    }

    static void CheckMonitorDpi(SW.Window window,SW.Window floating,SW.Window dj)
    {
        var handles=new[]{new SW.Interop.WindowInteropHelper(window).Handle,
            new SW.Interop.WindowInteropHelper(floating).Handle,new SW.Interop.WindowInteropHelper(dj).Handle};
        var original=handles.Select(handle=>{
            Check(GetWindowRect(handle,out var bounds),"Läser fixturfönstrets läge");
            return (Handle:handle,Bounds:bounds);
        }).ToArray();
        var observed=new HashSet<uint>();
        try
        {
            var screens=Monitors.All();
            foreach(var screen in screens)
            {
                foreach(var handle in handles)
                    Check(SetWindowPos(handle,0,screen.WorkingArea.Left,screen.WorkingArea.Top,0,0,0x15),
                        "Flyttar enbart fixturfönstret till nästa skärm");
                PumpShell(()=>Math.Abs(SW.Media.VisualTreeHelper.GetDpi(window).PixelsPerInchX-GetDpiForWindow(handles[0]))<1 &&
                    Math.Abs(SW.Media.VisualTreeHelper.GetDpi(floating).PixelsPerInchX-GetDpiForWindow(handles[1]))<1 &&
                    Math.Abs(SW.Media.VisualTreeHelper.GetDpi(dj).PixelsPerInchX-GetDpiForWindow(handles[2]))<1);
                Check(Math.Abs(SW.Media.VisualTreeHelper.GetDpi(window).PixelsPerInchX-GetDpiForWindow(handles[0]))<1 &&
                    Math.Abs(SW.Media.VisualTreeHelper.GetDpi(dj).PixelsPerInchX-GetDpiForWindow(handles[2]))<1,"WPF-skalet, flytande panel och DJ-fönster följer skärmens DPI");
                observed.Add(GetDpiForWindow(handles[0]));
            }
            Console.WriteLine($"Verkliga skärmar: {screens.Count}; observerade DPI: {string.Join(", ",observed.Order())}.");
            if(observed.Count<2)Console.WriteLine("Blandad fysisk skärm-DPI saknas; 100/125/150/200% kontrolleras separat som WPF-layout/rendering.");
        }
        finally
        {
            foreach(var item in original)
                Check(SetWindowPos(item.Handle,0,item.Bounds.Left,item.Bounds.Top,
                    item.Bounds.Right-item.Bounds.Left,item.Bounds.Bottom-item.Bounds.Top,0x14),"Återställer fixturfönstrets läge");
        }
    }

    [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
    struct DpiWindowRect {public int Left,Top,Right,Bottom;}
    [System.Runtime.InteropServices.DllImport("user32.dll")]
    static extern bool GetWindowRect(nint window,out DpiWindowRect bounds);
    [System.Runtime.InteropServices.DllImport("user32.dll")]
    static extern bool SetWindowPos(nint window,nint after,int x,int y,int width,int height,uint flags);
    [System.Runtime.InteropServices.DllImport("user32.dll")]
    static extern nint GetWindowDpiAwarenessContext(nint window);
    [System.Runtime.InteropServices.DllImport("user32.dll")]
    static extern bool AreDpiAwarenessContextsEqual(nint first,nint second);
    [System.Runtime.InteropServices.DllImport("user32.dll")]
    static extern uint GetDpiForWindow(nint window);
}
