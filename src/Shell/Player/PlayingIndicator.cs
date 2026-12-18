using SW = System.Windows;
using Controls = System.Windows.Controls;
using Shapes = System.Windows.Shapes;
using Media = System.Windows.Media;
using Animation = System.Windows.Media.Animation;
using WData = System.Windows.Data;

namespace MyLibrary.Shell.Player;

// Player status in a list's row header: four accent bars that move while the row's track plays, stand still when it is
// paused and are hidden on rows whose track is not loaded. The row header is fixed, so the indicator never takes part in
// column layout, sorting or cell navigation.
internal sealed class PlayingIndicator : Controls.StackPanel
{
    sealed record Rows(PreviewPlayer Player,Func<object?,string?> Path);

    internal static void Attach(Controls.DataGrid grid,PreviewPlayer player,Func<object?,string?> path)
    {
        var indicator=new SW.FrameworkElementFactory(typeof(PlayingIndicator));
        indicator.SetValue(SourceProperty,new Rows(player,path));
        indicator.SetBinding(ItemProperty,new WData.Binding(nameof(Controls.DataGridRow.Item)){
            RelativeSource=new WData.RelativeSource(WData.RelativeSourceMode.FindAncestor,typeof(Controls.DataGridRow),1)});
        var header=new SW.Style(typeof(Controls.Primitives.DataGridRowHeader));
        header.Setters.Add(new SW.Setter(Controls.Control.BackgroundProperty,Media.Brushes.Transparent));
        header.Setters.Add(new SW.Setter(Controls.Control.TemplateProperty,new Controls.ControlTemplate(typeof(Controls.Primitives.DataGridRowHeader)){VisualTree=indicator}));
        grid.RowHeaderStyle=header;
        grid.RowHeaderWidth=22;
    }

    static readonly SW.DependencyProperty SourceProperty=SW.DependencyProperty.Register("Source",typeof(Rows),typeof(PlayingIndicator));
    static readonly SW.DependencyProperty ItemProperty=SW.DependencyProperty.Register("Item",typeof(object),typeof(PlayingIndicator),
        new SW.PropertyMetadata(null,(d,_)=>((PlayingIndicator)d).Update()));

    static readonly double[] Rest=[.45,.9,.6,.75];
    static readonly int[] Periods=[420,310,520,370];
    readonly Media.ScaleTransform[] bars;
    internal bool Animating {get;private set;}

    public PlayingIndicator()
    {
        Orientation=Controls.Orientation.Horizontal;
        Height=12;
        Margin=new SW.Thickness(7,0,0,0);
        VerticalAlignment=SW.VerticalAlignment.Center;
        HorizontalAlignment=SW.HorizontalAlignment.Left;
        IsHitTestVisible=false;
        Visibility=SW.Visibility.Hidden;
        bars=Rest.Select(rest=>new Media.ScaleTransform(1,rest)).ToArray();
        foreach(var scale in bars){
            var bar=new Shapes.Rectangle{Width=2,Margin=new SW.Thickness(0,0,1,0),RadiusX=1,RadiusY=1,
                RenderTransform=scale,RenderTransformOrigin=new SW.Point(.5,1)};
            // Same accent brush as the tree's selection line and the menus' accent line.
            bar.SetResourceReference(Shapes.Shape.FillProperty,"TreeViewItemSelectionIndicatorForeground");
            Children.Add(bar);
        }
        Loaded+=(_,_)=>{if(GetValue(SourceProperty) is Rows rows){rows.Player.StateChanged-=Update;rows.Player.StateChanged+=Update;}Update();};
        Unloaded+=(_,_)=>{if(GetValue(SourceProperty) is Rows rows)rows.Player.StateChanged-=Update;};
    }

    void Update()
    {
        if(GetValue(SourceProperty) is not Rows rows)return;
        bool loaded=rows.Player.Track is {} track && string.Equals(rows.Path(GetValue(ItemProperty)),track,StringComparison.OrdinalIgnoreCase);
        Visibility=loaded?SW.Visibility.Visible:SW.Visibility.Hidden;
        SW.Automation.AutomationProperties.SetName(this,!loaded?"":rows.Player.IsPlaying?UiText.Current["Playing"]:UiText.Current["Paused"]);
        bool play=loaded && rows.Player.IsPlaying;
        if(play==Animating)return;
        Animating=play;
        for(int i=0;i<bars.Length;i++){
            if(play){
                bars[i].BeginAnimation(Media.ScaleTransform.ScaleYProperty,new Animation.DoubleAnimation(.2,1,TimeSpan.FromMilliseconds(Periods[i])){
                    AutoReverse=true,RepeatBehavior=Animation.RepeatBehavior.Forever});
                continue;
            }
            // Pausing keeps the bars where they are.
            double height=bars[i].ScaleY;
            bars[i].BeginAnimation(Media.ScaleTransform.ScaleYProperty,null);
            bars[i].ScaleY=height;
        }
    }
}
