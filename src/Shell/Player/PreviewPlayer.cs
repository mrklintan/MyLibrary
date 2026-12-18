using MyLibrary.Audio;
using SW = System.Windows;
using Controls = System.Windows.Controls;
using Input = System.Windows.Input;
using Media = System.Windows.Media;
using Ui = Wpf.Ui.Controls;

namespace MyLibrary.Shell.Player;

// Shared audition player for the main window and the DJ set: | play/pause | stop | waveform |.
internal sealed class PreviewPlayer : Controls.UserControl, IDisposable
{
    internal static readonly TimeSpan SeekStep=TimeSpan.FromSeconds(15);
    string shortcut="Mellanslag";
    readonly IPreviewAudio audio;
    readonly Ui.Button toggle=RoundButton(UiText.Current["PlaySpace"],Ui.SymbolRegular.Play24);
    readonly Ui.Button stop=RoundButton(UiText.Current["StopAndUnloadTrack"],Ui.SymbolRegular.Stop24);
    readonly Waveform wave=new();
    readonly Controls.TextBlock placeholder=new(){Text=UiText.Current["NoTrackSelected"],HorizontalAlignment=SW.HorizontalAlignment.Center,
        VerticalAlignment=SW.VerticalAlignment.Center,IsHitTestVisible=false};
    readonly SW.Threading.DispatcherTimer clock=new(){Interval=TimeSpan.FromMilliseconds(50)};
    CancellationTokenSource? analysis;
    Action? selectTrack;
    bool playing,disposed;
    public string? Track {get;private set;}
    public TimeSpan Duration {get;private set;}
    public TimeSpan Position=>Track==null?TimeSpan.Zero:audio.Position;
    internal bool IsPlaying=>playing;
    public event Action? Playing,Paused,Ended,PositionChanged;
    public event Action<string>? Failed;
    // Raised when the loaded track or play/pause changes; the lists' player status follows it.
    internal event Action? StateChanged;
    internal Ui.Button ToggleButton=>toggle;
    internal Ui.Button StopButton=>stop;
    internal SW.FrameworkElement WaveformView=>wave;
    internal SW.FrameworkElement Placeholder=>placeholder;
    internal int PeakCount=>wave.Peaks.Length;

    internal PreviewPlayer(IPreviewAudio audio)
    {
        this.audio=audio;
        SW.Automation.AutomationProperties.SetName(this,UiText.Current["Player"]);
        var layout=new Controls.DockPanel{Margin=new SW.Thickness(8,6,8,6)};
        var buttons=new Controls.StackPanel{Orientation=Controls.Orientation.Horizontal};
        stop.Margin=new SW.Thickness(8,0,0,0);
        buttons.Children.Add(toggle);buttons.Children.Add(stop);
        placeholder.SetResourceReference(Controls.TextBlock.ForegroundProperty,"TextFillColorSecondaryBrush");
        var frame=new Controls.Border{BorderThickness=new SW.Thickness(1),CornerRadius=new SW.CornerRadius(4),Child=new Controls.Grid{Children={wave,placeholder}}};
        frame.SetResourceReference(Controls.Border.BorderBrushProperty,"ControlStrokeColorDefaultBrush");
        layout.Children.Add(buttons);layout.Children.Add(frame);
        Content=layout;
        // A docked panel that is taller than wide stacks the buttons above a fixed-height waveform.
        SizeChanged+=(_,_)=>{
            bool tall=ActualHeight>ActualWidth;
            Controls.DockPanel.SetDock(buttons,tall?Controls.Dock.Top:Controls.Dock.Left);
            buttons.Margin=tall?new SW.Thickness(0,0,0,8):new SW.Thickness(0,0,12,0);
            buttons.VerticalAlignment=tall?SW.VerticalAlignment.Top:SW.VerticalAlignment.Center;
            frame.Height=tall?96:double.NaN;
            layout.VerticalAlignment=tall?SW.VerticalAlignment.Center:SW.VerticalAlignment.Stretch;
        };
        toggle.Click+=(_,_)=>Guard(selectTrack??Toggle);
        stop.Click+=(_,_)=>Guard(Stop);
        wave.MouseLeftButtonDown+=(_,e)=>{
            Guard(()=>SeekTo(e.GetPosition(wave).X/Math.Max(1,wave.ActualWidth)));
        };
        wave.ContextMenu=new Controls.ContextMenu();
        wave.ContextMenuOpening+=(_,e)=>{
            var menu=wave.ContextMenu!;menu.Items.Clear();
            try{
                foreach(var device in audio.Devices()){
                    var item=new Controls.MenuItem{Header=device.Id==-1?UiText.Current["WindowsDefaultAudioDevice"]:device.Name,IsCheckable=true,IsChecked=device.Id==audio.Device,IsEnabled=!audio.DeviceInUse};
                    item.Click+=(_,_)=>Guard(()=>audio.SelectDevice(device.Id));
                    menu.Items.Add(item);
                }
            }catch(Exception ex){e.Handled=true;Failed?.Invoke(UiLabels.Diagnostic(ex.Message));}
        };
        clock.Tick+=(_,_)=>{
            UpdatePosition();
            if(audio.IsPlaying)return;
            SetPlaying(false);
            Ended?.Invoke();
        };
        Buttons();
    }

    // Round 40×40 icon buttons; the stroke brightens on hover and the app's double focus ring shows keyboard focus.
    static Ui.Button RoundButton(string tip,Ui.SymbolRegular symbol)
    {
        var button=new Ui.Button{Icon=new Ui.SymbolIcon{Symbol=symbol,FontSize=20},Width=40,Height=40,MinWidth=0,Padding=new SW.Thickness(0),
            CornerRadius=new SW.CornerRadius(20),ToolTip=tip,VerticalAlignment=SW.VerticalAlignment.Center,
            HorizontalContentAlignment=SW.HorizontalAlignment.Center};
        button.SetResourceReference(Ui.Button.MouseOverBorderBrushProperty,"ControlStrongStrokeColorDefaultBrush");
        button.SetResourceReference(FocusVisualStyleProperty,"DefaultControlFocusVisualStyle");
        SW.Automation.AutomationProperties.SetName(button,tip);
        return button;
    }

    void Guard(Action action){try{action();}catch(Exception ex){Failed?.Invoke(UiLabels.Diagnostic(ex.Message));}}
    internal void UseTrackSelection(Action select){selectTrack=select;Buttons();}

    public void LoadTrack(string path)
    {
        Stop();
        Duration=audio.Open(path);
        Track=path;
        Buttons();UpdatePosition();
        analysis=new();
        _=LoadWave(path,analysis.Token);
    }
    async Task LoadWave(string path,CancellationToken token)
    {
        try{
            var peaks=await audio.GetWaveformAsync(path,token);
            if(!token.IsCancellationRequested)wave.Peaks=peaks;
        }
        catch(OperationCanceledException){}
        catch(Exception ex){if(!token.IsCancellationRequested)Failed?.Invoke(UiLabels.Diagnostic(ex.Message));}
    }
    public void StartAt(double fraction){Seek(Duration*fraction);Play();}
    // Seeking stops at the start and just before the end; BASS cannot seek into the last MP3 frame.
    internal void SeekBy(TimeSpan delta){if(Track!=null)Seek(Position+delta);}
    internal void SeekTo(double fraction){if(Track!=null)Seek(Duration*fraction);}
    static readonly TimeSpan EndMargin=TimeSpan.FromMilliseconds(200);
    void Seek(TimeSpan position)
    {
        audio.Seek(TimeSpan.FromTicks(Math.Clamp(position.Ticks,0,Math.Max(0,(Duration-EndMargin).Ticks))));
        UpdatePosition();
    }
    void UpdatePosition()
    {
        wave.Playhead=Track==null||Duration<=TimeSpan.Zero?null:Math.Clamp(Position/Duration,0,1);
        PositionChanged?.Invoke();
    }
    void Play(){audio.Play();SetPlaying(true);Playing?.Invoke();}
    public void Toggle()
    {
        if(Track==null)return;
        if(playing){audio.Pause();SetPlaying(false);Paused?.Invoke();}
        else Play();
    }
    void SetPlaying(bool value)
    {
        playing=value;clock.IsEnabled=value;
        ((Ui.SymbolIcon)toggle.Icon!).Symbol=value?Ui.SymbolRegular.Pause24:Ui.SymbolRegular.Play24;
        SetPlaybackShortcut(shortcut);
        StateChanged?.Invoke();
    }
    internal void RefreshLanguage()
    {
        SetPlaybackShortcut(shortcut);
        placeholder.Text=UiText.Current["NoTrackSelected"];
        stop.ToolTip=UiText.Current["StopAndUnloadTrack"];
        SW.Automation.AutomationProperties.SetName(stop,(string)stop.ToolTip);
        SW.Automation.AutomationProperties.SetName(this,UiText.Current["Player"]);
        SW.Automation.AutomationProperties.SetName(wave,UiText.Current["Waveform"]);
        wave.ToolTip=UiText.Current["ClickToSeekAndSkip15SecondsRightClickFor"];
    }

    internal void SetPlaybackShortcut(string gesture)
    {
        shortcut=gesture;
        toggle.ToolTip=(playing?UiText.Current["Pause"]:UiText.Current["Play"])+(gesture.Length==0?"":$" ({Tracks.ListShortcut.DisplayGesture(gesture)})");
        SW.Automation.AutomationProperties.SetName(toggle,(string)toggle.ToolTip);
    }
    // Stop unloads the track: the waveform empties, the stop button is disabled and the play icon returns.
    public void Stop()
    {
        SetPlaying(false);
        analysis?.Cancel();analysis?.Dispose();analysis=null;
        audio.Close();Track=null;Duration=TimeSpan.Zero;wave.Peaks=[];
        Buttons();UpdatePosition();
    }
    // In the main window the play button can still start the selected track after Stop.
    void Buttons()
    {
        toggle.IsEnabled=Track!=null || selectTrack!=null;stop.IsEnabled=Track!=null;
        placeholder.Visibility=Track==null?SW.Visibility.Visible:SW.Visibility.Collapsed;
        StateChanged?.Invoke();
    }

    // ←/→ seek while a track is loaded, except where the arrows move a caret, a choice, a menu, the ribbon or the folder tree.
    internal void SeekWithArrows(SW.UIElement scope)=>scope.PreviewKeyDown+=(_,e)=>{
        if(Track==null || e.Key is not (Input.Key.Left or Input.Key.Right) || Input.Keyboard.Modifiers!=Input.ModifierKeys.None)return;
        if(ArrowsBelongTo(e.OriginalSource as SW.DependencyObject))return;
        e.Handled=true;
        Guard(()=>SeekBy(e.Key==Input.Key.Left?-SeekStep:SeekStep));
    };
    static bool ArrowsBelongTo(SW.DependencyObject? source)
    {
        for(var node=source;node!=null;node=node is Media.Visual?Media.VisualTreeHelper.GetParent(node):SW.LogicalTreeHelper.GetParent(node))
            if(node is Controls.Primitives.TextBoxBase or Controls.PasswordBox or Controls.ComboBox or Controls.TreeView or Controls.Slider
                or Controls.Primitives.MenuBase or Fluent.Ribbon)return true;
        return false;
    }

    public void Dispose()
    {
        if(disposed)return;
        disposed=true;
        Stop();clock.Stop();audio.Dispose();
    }

    // Peaks are drawn per device pixel column with theme brushes, so the waveform stays sharp at every DPI and theme.
    sealed class Waveform:SW.FrameworkElement
    {
        static readonly SW.DependencyProperty PeakBrushProperty=SW.DependencyProperty.Register("PeakBrush",typeof(Media.Brush),typeof(Waveform),
            new SW.FrameworkPropertyMetadata(null,SW.FrameworkPropertyMetadataOptions.AffectsRender));
        static readonly SW.DependencyProperty HeadBrushProperty=SW.DependencyProperty.Register("HeadBrush",typeof(Media.Brush),typeof(Waveform),
            new SW.FrameworkPropertyMetadata(null,SW.FrameworkPropertyMetadataOptions.AffectsRender));
        float[] peaks=[];
        double? playhead;
        internal float[] Peaks{get=>peaks;set{peaks=value;InvalidateVisual();}}
        internal double? Playhead{get=>playhead;set{if(playhead==value)return;playhead=value;InvalidateVisual();}}
        public Waveform()
        {
            Cursor=Input.Cursors.Hand;MinHeight=40;
            SetResourceReference(PeakBrushProperty,"AccentFillColorDefaultBrush");
            SetResourceReference(HeadBrushProperty,"SystemFillColorCautionBrush");
            SW.Automation.AutomationProperties.SetName(this,UiText.Current["Waveform"]);
            ToolTip=UiText.Current["ClickToSeekAndSkip15SecondsRightClickFor"];
        }
        protected override void OnRender(Media.DrawingContext context)
        {
            context.DrawRectangle(Media.Brushes.Transparent,null,new SW.Rect(RenderSize));
            double width=ActualWidth,mid=ActualHeight/2,scale=Media.VisualTreeHelper.GetDpi(this).DpiScaleX;
            if(peaks.Length>0 && width>0 && GetValue(PeakBrushProperty) is Media.Brush fill){
                int columns=(int)Math.Max(1,width*scale);
                var geometry=new Media.StreamGeometry();
                using(var draw=geometry.Open())
                    for(int x=0;x<columns;x++){
                        double height=Math.Clamp(peaks[(long)x*peaks.Length/columns],0,1)*(mid-2);
                        if(height<=0)continue;
                        double left=x/scale,right=(x+1)/scale;
                        draw.BeginFigure(new SW.Point(left,mid-height),true,true);
                        draw.PolyLineTo([new(right,mid-height),new(right,mid+height),new(left,mid+height)],false,false);
                    }
                geometry.Freeze();
                context.DrawGeometry(fill,null,geometry);
                // A one-pixel centre line keeps a loaded but silent track visible.
                context.DrawRectangle(fill,null,new SW.Rect(0,mid-.5/scale,width,1/scale));
            }
            if(playhead is double head && GetValue(HeadBrushProperty) is Media.Brush brush)
                context.DrawRectangle(brush,null,new SW.Rect(Math.Clamp(head*width-1.5,0,Math.Max(0,width-3)),0,3,ActualHeight));
        }
    }
}
