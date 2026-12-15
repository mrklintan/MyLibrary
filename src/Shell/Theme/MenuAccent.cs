using SW = System.Windows;

namespace MyLibrary.Shell.Theme;

/// <summary>
/// The library tree's selection line on a highlighted menu item. WPF-UI's menu templates only change the background, so an
/// adorner draws the tree's 3 px accent pill at the left edge of the item's border without moving the icon or text.
/// </summary>
public static class MenuAccent
{
    public static readonly SW.DependencyProperty ShownProperty=SW.DependencyProperty.RegisterAttached("Shown",typeof(bool),typeof(MenuAccent),
        new SW.PropertyMetadata(false,(target,e)=>{if(target is SW.FrameworkElement item)Show(item,(bool)e.NewValue);}));
    public static bool GetShown(SW.DependencyObject target)=>(bool)target.GetValue(ShownProperty);
    public static void SetShown(SW.DependencyObject target,bool value)=>target.SetValue(ShownProperty,value);

    static void Show(SW.FrameworkElement item,bool shown)
    {
        if(SW.Documents.AdornerLayer.GetAdornerLayer(item) is not {} layer)return;
        foreach(var old in layer.GetAdorners(item)?.OfType<Pill>()??[])layer.Remove(old);
        if(shown)layer.Add(new Pill(item));
    }

    sealed class Pill(SW.FrameworkElement item) : SW.Documents.Adorner(item)
    {
        protected override void OnRender(SW.Media.DrawingContext context)
        {
            // Same brush and size as the tree's ActiveRectangle, so the line follows the accent colour and theme.
            if(item.TryFindResource("TreeViewItemSelectionIndicatorForeground") is not SW.Media.Brush brush)return;
            var border=(item as SW.Controls.Control)?.Template?.FindName("Border",item) as SW.FrameworkElement;
            double left=border?.TranslatePoint(new SW.Point(),item).X??0;
            double middle=border is {} b ? b.TranslatePoint(new SW.Point(0,b.ActualHeight/2),item).Y : item.ActualHeight/2;
            context.DrawRoundedRectangle(brush,null,new SW.Rect(left,middle-8,3,16),2,2);
        }
    }
}
