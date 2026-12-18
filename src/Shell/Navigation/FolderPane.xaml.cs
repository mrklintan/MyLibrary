using MyLibrary.Shell.Workspace;
using SW = System.Windows;
using Input = System.Windows.Input;
using Controls = System.Windows.Controls;

namespace MyLibrary.Shell.Navigation;

public partial class FolderPane : Controls.UserControl
{
    readonly IWorkspace workspace;
    const string DragFormat=IWorkspace.DragFormat;
    SW.Point? dragStart;
    Controls.TreeViewItem? hover;
    long hoverSince;
    internal FolderPane(ShellViewModel model,IWorkspace workspace)
    {
        InitializeComponent();
        HorizontalWheel.Attach(Folders);
        this.workspace=workspace;
        DataContext=model;
    }

    void OnSelectedItemChanged(object sender,SW.RoutedPropertyChangedEventArgs<object> e)
    {
        if(e.NewValue is FolderNode node && DataContext is ShellViewModel model)model.SelectFolderCommand.Execute(node);
    }
    static Controls.TreeViewItem? Container(SW.DependencyObject? source)
    {
        while(source!=null && source is not Controls.TreeViewItem)
            source=source is SW.Media.Visual or SW.Media.Media3D.Visual3D
                ? SW.Media.VisualTreeHelper.GetParent(source):SW.LogicalTreeHelper.GetParent(source);
        return source as Controls.TreeViewItem;
    }
    void OnKeyDown(object sender,Input.KeyEventArgs e)
    {
        if(e.Key==Input.Key.F5){workspace.RefreshFolder();e.Handled=true;return;}
        if(e.Key!=Input.Key.Apps && !(e.Key==Input.Key.F10 && Input.Keyboard.Modifiers==Input.ModifierKeys.Shift))return;
        if(Folders.SelectedItem is not FolderNode node)return;
        var item=Folders.ItemContainerGenerator.ContainerFromItem(node) as SW.UIElement;
        e.Handled=ShowMenu(node.Key,item??Folders);
    }
    void OnDragStart(object sender,Input.MouseButtonEventArgs e)=>dragStart=e.GetPosition(this);
    void OnDragMove(object sender,Input.MouseEventArgs e)
    {
        if(e.LeftButton!=Input.MouseButtonState.Pressed || dragStart is not SW.Point start)return;
        var current=e.GetPosition(this);
        if(Math.Abs(current.X-start.X)<SW.SystemParameters.MinimumHorizontalDragDistance &&
            Math.Abs(current.Y-start.Y)<SW.SystemParameters.MinimumVerticalDragDistance)return;
        dragStart=null;
        if(Container(e.OriginalSource as SW.DependencyObject)?.DataContext is not FolderNode node ||
            !workspace.BeginFolderDrag(node.Key))return;
        try{SW.DragDrop.DoDragDrop(this,new SW.DataObject(DragFormat,"MyLibrary"),SW.DragDropEffects.Move);}
        finally{workspace.EndDrag();ClearHover();}
    }
    void OnDragOver(object sender,SW.DragEventArgs e)
    {
        var item=Container(e.OriginalSource as SW.DependencyObject);
        if(hover!=item){ClearHover();hover=item;hoverSince=Environment.TickCount64;}
        else if(Environment.TickCount64-hoverSince>600 && item!=null)item.IsExpanded=true;
        bool allowed=e.Data.GetDataPresent(DragFormat) && item?.DataContext is FolderNode node && workspace.CanDrop(node.Key);
        if(item!=null)
        {
            if(allowed)item.SetResourceReference(Controls.Control.BackgroundProperty,"AccentFillColorSecondaryBrush");
            else item.ClearValue(Controls.Control.BackgroundProperty);
        }
        e.Effects=allowed?workspace.DragIsMove?SW.DragDropEffects.Move:SW.DragDropEffects.Link:SW.DragDropEffects.None;
        e.Handled=true;
    }
    void OnDrop(object sender,SW.DragEventArgs e)
    {
        ClearHover();
        if(e.Data.GetDataPresent(DragFormat) &&
            Container(e.OriginalSource as SW.DependencyObject)?.DataContext is FolderNode node)workspace.Drop(node.Key);
        e.Handled=true;
    }
    void OnDragLeave(object sender,SW.DragEventArgs e)
    {
        if(!IsMouseOver)ClearHover();
    }
    void ClearHover(){hover?.ClearValue(Controls.Control.BackgroundProperty);hover=null;}
    void OnContextMenu(object sender,Input.MouseButtonEventArgs e)
    {
        var item=Container(e.OriginalSource as SW.DependencyObject);
        if(item?.DataContext is not FolderNode node)return;
        item.IsSelected=true;
        e.Handled=ShowMenu(node.Key,null);
    }
    internal Controls.ContextMenu? Menu {get;private set;}
    // The workspace decides the commands; the pane only shows them as a themed WPF menu.
    bool ShowMenu(string key,SW.UIElement? target)
    {
        var entries=workspace.FolderMenu(key);
        if(entries.Count==0)return false;
        Menu=new Controls.ContextMenu{PlacementTarget=target??this,
            Placement=target==null?Controls.Primitives.PlacementMode.MousePoint:Controls.Primitives.PlacementMode.Bottom};
        Fill(Menu.Items,entries);
        Menu.IsOpen=true;
        return true;
    }
    internal static void Fill(Controls.ItemCollection items,IEnumerable<MenuEntry> entries)
    {
        foreach(var entry in entries)
        {
            if(entry.Run==null && entry.Children==null){items.Add(new Controls.Separator());continue;}
            var item=new Controls.MenuItem{Header=entry.Title,Icon=new Wpf.Ui.Controls.SymbolIcon{Symbol=entry.Icon},InputGestureText=entry.Shortcut};
            if(entry.Children!=null)Fill(item.Items,entry.Children);
            else item.Command=new CommunityToolkit.Mvvm.Input.RelayCommand(entry.Run!,()=>entry.Enabled);
            items.Add(item);
        }
    }
    void OnExpanded(object sender,SW.RoutedEventArgs e)=>SetExpanded(e,true);
    void OnCollapsed(object sender,SW.RoutedEventArgs e)=>SetExpanded(e,false);
    void SetExpanded(SW.RoutedEventArgs e,bool expanded)
    {
        if(e.OriginalSource is Controls.TreeViewItem {DataContext:FolderNode node})
            workspace.ExpandFolder(node.Key,expanded);
    }
}
