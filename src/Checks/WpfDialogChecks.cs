using MyLibrary.Shell.Workspace;
using SW = System.Windows;

internal partial class Checks
{
    // Checks loads no WPF-UI resources outside the shell process, so dialogs have no template; content is read from the logical tree.
    static IEnumerable<object> Logical(object node)=>node is SW.DependencyObject d?SW.LogicalTreeHelper.GetChildren(d).Cast<object>().SelectMany(Logical).Prepend(node):[node];

    static SW.Window? WpfDialog(string title)=>SW.PresentationSource.CurrentSources.OfType<SW.Interop.HwndSource>()
        .Select(source=>source.RootVisual).OfType<SW.Window>().FirstOrDefault(window=>window.Title==title && window.IsLoaded);

    // Open popups (menus, tooltips, flyouts) are their own top-level windows; the element they show has the Popup as logical parent.
    static SW.Controls.Primitives.Popup[] OpenPopups()=>SW.PresentationSource.CurrentSources.OfType<SW.Interop.HwndSource>()
        .Where(source=>source.RootVisual?.GetType().Name=="PopupRoot")
        .Select(source=>WpfVisuals<SW.FrameworkElement>((SW.DependencyObject)source.RootVisual).Select(element=>element.Parent).OfType<SW.Controls.Primitives.Popup>().FirstOrDefault())
        .OfType<SW.Controls.Primitives.Popup>().Distinct().ToArray();

    static void ClosePopups(){if(SW.Threading.Dispatcher.CurrentDispatcher.HasShutdownStarted)return;foreach(var popup in OpenPopups())popup.IsOpen=false;PumpDispatcher();}

    // A popup reopened during its close animation can leave the old window behind, so a check waits until the menu's window is gone.
    static void CloseMenu(SW.Controls.ContextMenu menu){menu.IsOpen=false;PumpShell(()=>SW.PresentationSource.FromVisual(menu)==null);}

    // After a run every window is closed, so any visible top-level window left in the process is a stray popup or dialog.
    static void CheckNoPopups(string when)
    {
        ClosePopups();
        var left=new List<string>();
        EnumWindows((window,_)=>{
            GetWindowThreadProcessId(window,out uint process);
            if(process==Environment.ProcessId && IsWindowVisible(window)){var name=new System.Text.StringBuilder(256);GetClassName(window,name,256);left.Add(name.ToString());}
            return true;
        },0);
        Check(left.Count==0,$"Inga popup-fönster eller andra fönster ligger kvar {when} ({string.Join(", ",left)})");
    }
    delegate bool EnumWindowsProc(nint window,nint data);
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool EnumWindows(EnumWindowsProc callback,nint data);
    [System.Runtime.InteropServices.DllImport("user32.dll",CharSet=System.Runtime.InteropServices.CharSet.Unicode)] static extern int GetClassName(nint window,System.Text.StringBuilder name,int size);

    // Runs the step once the modal dialog is loaded. A failure closes the dialog and is rethrown by the returned callback.
    static Action OnWpfDialog(string title,Action<SW.Window> step)
    {
        Exception? failure=null;
        var timer=new SW.Threading.DispatcherTimer{Interval=TimeSpan.FromMilliseconds(40)};
        timer.Tick+=(_,_)=>{
            if(WpfDialog(title) is not {} dialog)return;
            timer.Stop();
            try{step(dialog);}catch(Exception ex){failure=ex;ClosePopups();dialog.Close();}
        };
        timer.Start();
        return ()=>{timer.Stop();if(failure!=null)System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(failure).Throw();};
    }

    static T WpfControl<T>(SW.Window dialog,string? name=null) where T:SW.FrameworkElement=>Logical(dialog).OfType<T>().First(control=>name==null ||
        SW.Automation.AutomationProperties.GetName(control)==name || control is SW.Controls.ContentControl {Content:var content} &&
        (content as string??(content as SW.Controls.TextBlock)?.Text)==name);

    // Tool windows with lists need layout and containers, so these checks give the dialog the app's WPF-UI resources and window template.
    static void Templated(SW.Window dialog,bool dark=true)
    {
        var merged=dialog.Resources.MergedDictionaries;
        foreach(var old in merged.OfType<Wpf.Ui.Markup.ThemesDictionary>().ToList())merged.Remove(old);
        merged.Insert(0,new Wpf.Ui.Markup.ThemesDictionary{Theme=dark?Wpf.Ui.Appearance.ApplicationTheme.Dark:Wpf.Ui.Appearance.ApplicationTheme.Light});
        if(!merged.OfType<Wpf.Ui.Markup.ControlsDictionary>().Any())merged.Add(new Wpf.Ui.Markup.ControlsDictionary());
        dialog.Style??=(SW.Style)dialog.FindResource(dialog.GetType().BaseType!);
        dialog.ApplyTemplate();dialog.UpdateLayout();
        PumpDispatcher();
    }

    static void WpfClick(SW.Window dialog,string name)
    {
        var button=WpfControl<SW.Controls.Primitives.ButtonBase>(dialog,name);
        Check(button.IsEnabled,name+" är aktiv");
        button.RaiseEvent(new SW.RoutedEventArgs(SW.Controls.Primitives.ButtonBase.ClickEvent));
        if(button.Command is {} command && command.CanExecute(button.CommandParameter))command.Execute(button.CommandParameter);
    }

    static void WpfCheck(SW.Window dialog,string name,bool value)=>WpfControl<SW.Controls.CheckBox>(dialog,name).IsChecked=value;

    static MenuEntry MenuItem(IEnumerable<MenuEntry> entries,string title)=>entries.Single(entry=>entry.Title==title);

    // Area 5 dialogs in the themed shell process: dark title bar and captures at 100/150/200 % for review.
    static void CheckAreaDialogs(SW.Window window,LibraryWorkspace workspace,long collection,bool dark)
    {
        string theme=dark?"dark":"light";
        var owner=new SW.Interop.WindowInteropHelper(window).Handle;
        Action Surface(string title,string name,Action<SW.Window>? step=null,Action? finish=null)=>OnWpfDialog(title,dialog=>{
            CheckDarkTitle(dialog,dark,title);
            var bar=WpfControl<Wpf.Ui.Controls.TitleBar>(dialog);
            Check(dialog.ResizeMode is SW.ResizeMode.CanResize or SW.ResizeMode.CanResizeWithGrip &&
                bar.ShowMaximize && WpfVisuals<SW.Controls.Primitives.ButtonBase>(bar)
                    .Any(b=>b.Name=="PART_MaximizeButton" && b.IsVisible && b.IsEnabled),
                $"{title} har en synlig och aktiverad maximeringsknapp");
            step?.Invoke(dialog);
            if(finish==null)CheckButtonLabels(dialog,title);
            CaptureDialog(dialog,$"{name}-{theme}");
            if(finish==null)CheckButtonFocus(dialog,title,$"{name}-{theme}");
            if(finish!=null)finish();else dialog.Close();
        });

        var wizard=Surface("Sök dubletter","wizard",dialog=>{
            var back=WpfControl<Wpf.Ui.Controls.Button>(dialog,"Tillbaka");
            var next=WpfControl<Wpf.Ui.Controls.Button>(dialog,"Nästa");
            Check(!back.IsEnabled && !next.IsEnabled,"Guidens vanliga Tillbaka- och primära Nästa-knappar är inaktiva i första steget");
            CheckButtonLabels(dialog,"Inaktiva knappar");
            CaptureDialog(dialog,$"buttons-disabled-{theme}");
            WpfCheck(dialog,"Artist",true);WpfCheck(dialog,"Titel",true);
            Check(back.IsEnabled==false && next.IsEnabled,"Guidens primära Nästa-knapp aktiveras när fält väljs");
        });
        MyLibrary.Shell.Dialogs.DuplicateWizard.Ask(owner,dark,["Min musik"],"Min musik",["Artist","Titel","Album","Filnamn"],fields=>fields.Count>=2);
        wizard();

        var mark=Surface("Sök och markera dubletter","marksearch");
        MyLibrary.Shell.Dialogs.MarkSearchDialog.Run(owner,dark,new System.Data.DataTable(),new MyLibrary.Shell.Dialogs.DuplicateMarks([]),true,"Filnamn",false);
        mark();

        var repair=Surface("Reparera döda länkar","repair");
        MyLibrary.Shell.Dialogs.LinkRepairDialog.Run(owner,dark,Field<MyLibrary.Data.ILibrary>(workspace,"db"),collection,null,Field<MyLibrary.App.Settings>(workspace,"state"));
        repair();

        var copyRows=new System.Data.DataTable();
        foreach(var column in new[]{"Sökväg","Läsfel","Artist","Titel","Album"})copyRows.Columns.Add(column);
        copyRows.Rows.Add(@"C:\Musik\Intro.mp3","","","Intro","Slut");
        copyRows.Rows.Add(@"C:\Musik\Kväll.mp3","","Artist","Kväll","Slut");
        copyRows.Rows.Add(@"C:\Musik\Borta.mp3","Död länk","Artist","Borta","Slut");
        var copy=Surface("Kopiera till mapp","copytofolder",dialog=>{
            WpfControl<SW.Controls.TextBox>(dialog,"Målmapp").Text=Path.GetTempPath();
            WpfCheck(dialog,"Döp om filer",true);
        });
        MyLibrary.Shell.Dialogs.CopyToFolderWindow.Run(owner,dark,copyRows,"Slut","%spellista%\\%nr% - %artist% - %titel%");
        copy();
        SW.Window? fieldsDialog=null;
        var fields=Surface("Kopiera till mapp","copytofolder-fields",dialog=>{
            fieldsDialog=dialog;
            WpfCheck(dialog,"Döp om filer",true);
            var add=WpfControl<SW.Controls.Primitives.ButtonBase>(dialog,"Lägg till fält");
            var menu=add.ContextMenu;menu.PlacementTarget=add;
            menu.IsOpen=true;PumpShell(()=>SW.PresentationSource.FromVisual(menu)!=null);
            CapturePopup(menu,$"copytofolder-menu-{theme}");
            CloseMenu(menu);
            // A chip moved with Ctrl+Right keeps keyboard focus and its focus ring.
            var editor=(MyLibrary.Shell.Dialogs.TemplateEditor)WpfControl<SW.FrameworkElement>(dialog,"Filnamn och undermappar");
            var artist=WpfControl<Wpf.Ui.Controls.Button>(dialog,"Fält Artist");
            PressKeys(dialog,()=>{var text=WpfControl<SW.Controls.TextBox>(dialog,"Text efter Nr");text.Focus();text.CaretIndex=0;},0x27,0x27,0x27,0x27);
            Check(artist.IsKeyboardFocused,"Höger från texten före ett fält flyttar fokus till fältet");
            CaptureDialog(dialog,$"chips-before-{theme}");
            PressHeld(dialog,0x11,0x27);
            Check(editor.Template.Format()=="%spellista%\\%nr% - %titel% - %artist%" && artist.IsKeyboardFocused,"Ctrl+Höger flyttar fältet och behåller fokus på det");
            CheckFocusRing(dialog,artist,"Flyttat fält");
            CaptureDialog(dialog,$"chips-after-{theme}");
        },()=>fieldsDialog!.Close());
        MyLibrary.Shell.Dialogs.CopyToFolderWindow.Run(owner,dark,copyRows,"Slut","%spellista%\\%nr% - %artist% - %titel%");
        fields();

        var tagRows=new System.Data.DataTable();
        foreach(var column in new[]{"Sökväg","Läsfel"}.Concat(MyLibrary.TagFileNames.TagFields.All.Select(field=>field.Name)).Distinct())tagRows.Columns.Add(column);
        var tagFolder=Directory.CreateTempSubdirectory("MyLibrary-tagfile-").FullName;
        foreach(var (name,artist,title) in new[]{("Artist - Kväll.mp3","Artist","Kväll"),("Intro.mp3","","Intro"),("Någon - Natt (Extended Mix).mp3","Annan","Natt i staden (Remastered Deluxe Edition)")})
        {
            var path=Path.Combine(tagFolder,name);File.WriteAllBytes(path,[]);
            var row=tagRows.Rows.Add(path,"");row["Artist"]=artist;row["Titel"]=title;
        }
        var rows=tagRows.Rows.Cast<System.Data.DataRow>().ToList();
        Action<SW.Window> previewed=dialog=>{
            PumpShell(()=>Logical(dialog).OfType<SW.Controls.DataGrid>().Any(grid=>grid.Items.Count==3));
            var grid=Logical(dialog).OfType<SW.Controls.DataGrid>().Single();
            Check(grid.RowStyle?.BasedOn!=null,$"{dialog.Title}: nedtonade rader bygger på tabellens temade radstil");
            Check(grid.Columns.OfType<SW.Controls.DataGridTextColumn>().All(column=>column.ElementStyle?.Setters.OfType<SW.Setter>().Any(setter=>setter.Property==SW.FrameworkElement.ToolTipProperty)==true),
                $"{dialog.Title}: långa värden får ellips och verktygstips");
            if(grid.Columns.OfType<SW.Controls.DataGridTemplateColumn>().Any())
            {
                dialog.UpdateLayout();
                double Full(SW.Controls.TextBlock text){var copy=new SW.Controls.TextBlock{Text=text.Text,FontFamily=text.FontFamily,FontSize=text.FontSize,FontWeight=text.FontWeight};copy.Measure(new SW.Size(double.PositiveInfinity,double.PositiveInfinity));return copy.DesiredSize.Width;}
                var texts=WpfVisuals<SW.Controls.TextBlock>(grid).ToList();
                var now=texts.Single(text=>text.Text==" → Natt (Extended Mix)");
                var old=texts.Single(text=>text.Text=="Natt i staden (Remastered Deluxe Edition)");
                Check(now.ActualWidth>=Full(now)-0.5 && old.ActualWidth<Full(old)-0.5 && (string)((SW.FrameworkElement)SW.Media.VisualTreeHelper.GetParent(now)).ToolTip=="Natt i staden (Remastered Deluxe Edition) → Natt (Extended Mix)",
                    $"{dialog.Title}: det gamla värdet kortas först så att → nytt syns helt, och verktygstipset visar hela ändringen");
            }
        };
        var rename=Surface("Döp om filer från taggar","tagtofile",previewed);
        MyLibrary.Shell.Dialogs.TagFileNameWindow.Run(owner,dark,rows,null,MyLibrary.TagFileNames.FileNameTemplate.Default,false);
        rename();
        var import=Surface("Läs taggar från filnamn","filetotag",previewed);
        MyLibrary.Shell.Dialogs.TagFileNameWindow.Run(owner,dark,rows,null,MyLibrary.TagFileNames.FileNameTemplate.ReadDefault,true);
        import();
        Directory.Delete(tagFolder,true);

        var prompt=Surface("Byt namn","prompt");
        MyLibrary.Shell.Dialogs.TextPrompt.Ask(owner,dark,"Byt namn","Låt.mp3","Döp om",3);
        prompt();

        var release=new TaskCompletionSource();
        var busy=Surface("Söker dubletter…","busy",finish:()=>release.TrySetResult());
        MyLibrary.Shell.Dialogs.BusyDialog.Run(owner,dark,"Söker dubletter…",()=>release.Task);
        busy();
        Check(release.Task.IsCompleted,$"Förloppsdialogen för långa jobb stängs när jobbet är klart i {(dark?"mörkt":"ljust")} tema");

        const string failureMessage="Förväntat testfel";
        try
        {
            MyLibrary.Shell.Dialogs.BusyDialog.Run(owner,dark,"Testar exportfel",()=>Task.FromException(new InvalidOperationException(failureMessage)));
            throw new Exception("BusyDialog svalde jobbfelet");
        }
        catch(InvalidOperationException ex) when(ex.Message==failureMessage)
        {
            Check(true,$"Förloppsdialogen stängs och skickar vidare jobbfelet i {(dark?"mörkt":"ljust")} tema");
        }
    }
    // Dialog button labels follow the button's own foreground, so accent, normal and disabled states get the theme's text colours.
    static void CheckButtonLabels(SW.Window dialog,string title)
    {
        var buttons=Logical(dialog).OfType<Wpf.Ui.Controls.Button>().Where(button=>button.Content is SW.Controls.TextBlock).ToList();
        Check(buttons.Count>0 && buttons.All(button=>Equals(((SW.Controls.TextBlock)button.Content).Foreground,button.Foreground)),
            $"{title}: knapptexterna ärver knappmallens förgrund i aktivt, inaktivt och primärt läge");
    }

    // Tab and Shift+Tab are posted to the dialog's own window and move focus like real input. Every focused button shows the
    // app's focus ring with at least 3:1 contrast to the dialog background (WCAG 1.4.11). Hover is a mouse move posted to the dialog.
    static void CheckButtonFocus(SW.Window dialog,string title,string name)
    {
        var buttons=Logical(dialog).OfType<Wpf.Ui.Controls.Button>().Where(button=>button.IsEnabled).ToList();
        var seen=new HashSet<Wpf.Ui.Controls.ControlAppearance>();
        for(int i=0;i<16 && seen.Count<buttons.Select(b=>b.Appearance).Distinct().Count();i++)
        {
            PressKeys(dialog,()=>{},0x09);
            if(SW.Input.Keyboard.FocusedElement is not Wpf.Ui.Controls.Button button || !seen.Add(button.Appearance))continue;
            CheckFocusRing(dialog,button,title);
            CaptureDialog(dialog,$"{name}-focus-{(button.Appearance==Wpf.Ui.Controls.ControlAppearance.Primary?"primary":"button")}");
        }
        Check(seen.Count>0,$"{title}: Tab når dialogknapparna");
        var previous=SW.Input.Keyboard.FocusedElement;
        PressKeys(dialog,()=>{},0x09);
        var focused=SW.Input.Keyboard.FocusedElement;
        PressHeld(dialog,0x10,0x09);
        Check(SW.Input.Keyboard.FocusedElement!=focused && ReferenceEquals(SW.Input.Keyboard.FocusedElement,previous),
            $"{title}: Skift+Tab flyttar fokus bakåt");
        if(SW.Input.Keyboard.FocusedElement is Wpf.Ui.Controls.Button back)CheckFocusRing(dialog,back,title);

        var hover=buttons.FirstOrDefault(button=>!button.IsKeyboardFocused);
        if(hover==null)return;
        var point=hover.TransformToAncestor(dialog).Transform(new SW.Point(hover.ActualWidth/2,hover.ActualHeight/2));
        var client=SW.PresentationSource.FromVisual(dialog)!.CompositionTarget!.TransformToDevice.Transform(point);
        PostMessage(new SW.Interop.WindowInteropHelper(dialog).Handle,0x0200,0,((int)client.Y<<16)|((int)client.X&0xFFFF));
        PumpDispatcher();
        if(hover.IsMouseOver)CaptureDialog(dialog,$"{name}-hover");
    }

    // Posted keys carry no modifier, so the thread's key state holds Shift (0x10) or Ctrl (0x11) while the key is pressed.
    static void PressHeld(SW.Window dialog,byte modifier,byte key)
    {
        byte[] oldKeys=new byte[256];
        GetKeyboardState(oldKeys);
        var keys=(byte[])oldKeys.Clone();keys[modifier]=keys[modifier==0x10?0xA0:0xA2]=0x80;
        SetKeyboardState(keys);
        try{PressKeys(dialog,()=>{},key);}finally{SetKeyboardState(oldKeys);}
    }

    static void CheckFocusRing(SW.Window dialog,SW.FrameworkElement button,string title)
    {
        SettleWpfRender();
        var adorners=SW.Documents.AdornerLayer.GetAdornerLayer(button)?.GetAdorners(button)??[];
        var outer=(SW.Media.SolidColorBrush)dialog.FindResource("FocusStrokeColorOuterBrush");
        bool ring=adorners.Any(adorner=>WpfVisuals<SW.Shapes.Rectangle>(adorner).Any(r=>ReferenceEquals(r.Stroke,outer) && r.StrokeThickness>=2));
        var inner=(SW.Media.SolidColorBrush)dialog.FindResource("FocusStrokeColorInnerBrush");
        var background=((SW.Media.SolidColorBrush)dialog.FindResource("SolidBackgroundFillColorBaseBrush")).Color;
        var fill=Blend(((SW.Media.SolidColorBrush)((SW.Controls.Control)button).Background).Color,background);
        double toBackground=Contrast(Blend(outer.Color,background),background);
        // The inner stroke lies against the button edge, the outer one against the dialog.
        double toFill=Math.Max(Contrast(Blend(inner.Color,background),fill),Contrast(Blend(outer.Color,background),fill));
        Check(ring && toBackground>=3 && toFill>=3,$"{title}: fokusramen syns på {SW.Automation.AutomationProperties.GetName(button)} "+
            $"med kontrast {toBackground:0.0}:1 mot bakgrunden och {toFill:0.0}:1 mot knappens fyllning");
    }

    static SW.Media.Color Blend(SW.Media.Color top,SW.Media.Color under)
    {
        byte Mix(byte a,byte b)=>(byte)Math.Round((a*top.A+b*(255-top.A))/255.0);
        return SW.Media.Color.FromRgb(Mix(top.R,under.R),Mix(top.G,under.G),Mix(top.B,under.B));
    }

    static double Contrast(SW.Media.Color a,SW.Media.Color b)
    {
        static double Channel(byte value){double c=value/255.0;return c<=0.03928?c/12.92:Math.Pow((c+0.055)/1.055,2.4);}
        static double Luminance(SW.Media.Color c)=>0.2126*Channel(c.R)+0.7152*Channel(c.G)+0.0722*Channel(c.B);
        double x=Luminance(a),y=Luminance(b);
        return (Math.Max(x,y)+0.05)/(Math.Min(x,y)+0.05);
    }
}
