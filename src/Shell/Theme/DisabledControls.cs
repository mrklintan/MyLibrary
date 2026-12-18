using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace MyLibrary.Shell.Theme;

// Implicit WPF styles only match the exact target type. Use Control metadata so
// Fluent, WPF-UI and controls with their own styles follow the same rule.
internal static class DisabledControls
{
    static DisabledControls()
    {
        UIElement.OpacityProperty.OverrideMetadata(typeof(Control),
            new UIPropertyMetadata(1d,null,Dim));
        UIElement.IsEnabledProperty.OverrideMetadata(typeof(Control),
            new UIPropertyMetadata(EnabledChanged));
        EventManager.RegisterClassHandler(typeof(Control),FrameworkElement.LoadedEvent,
            new RoutedEventHandler(OnLoaded));
    }

    internal static void Register() { }

    static void OnLoaded(object sender,RoutedEventArgs args)
    {
        // A control may already be disabled before it joins the visual tree.
        if(sender is Control { IsEnabled:false } control)control.CoerceValue(UIElement.OpacityProperty);
    }

    static object Dim(DependencyObject target,object value)
    {
        if(target is Window || ((Control)target).IsEnabled)return value;
        // A disabled container dims its entire subtree, including template parts.
        for(var parent=VisualTreeHelper.GetParent(target);parent!=null;parent=VisualTreeHelper.GetParent(parent))
            if(parent is Control { IsEnabled:false } and not Window)return value;
        return Math.Min((double)value,0.55);
    }

    static void EnabledChanged(DependencyObject target,DependencyPropertyChangedEventArgs args)
    {
        if(target is Window)return;
        target.CoerceValue(UIElement.OpacityProperty);
        // Independently disabled children don't receive an IsEnabled change
        // when their parent is toggled. Re-evaluate the nearest controls only.
        RefreshChildren(target);
    }

    static void RefreshChildren(DependencyObject parent)
    {
        for(int i=0;i<VisualTreeHelper.GetChildrenCount(parent);i++){
            var child=VisualTreeHelper.GetChild(parent,i);
            if(child is Control control){
                if(!control.IsEnabled)control.CoerceValue(UIElement.OpacityProperty);
            }
            else RefreshChildren(child);
        }
    }
}
