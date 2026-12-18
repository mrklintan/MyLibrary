using AvalonDock;
using AvalonDock.Layout;
using AvalonDock.Serializer.Xml;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using MyLibrary.Shell.Settings;
using MyLibrary.Shell.Theme;
using SW = System.Windows;

namespace MyLibrary.Shell.Navigation;

internal interface IDockingService
{
    event Action? Changed;
    bool AutoHide { get; }
    bool Floating { get; }
    void ShowFolders();
    void ToggleAutoHide();
    void ToggleFloat();
    void ResetLayout();
}

internal sealed class DockingService(ISettingsService settings,IThemeService theme,ILogger<DockingService> logger) : IDockingService
{
    const string FolderId="folders",WorkspaceId="workspace",PlayerId="player";
    const double DefaultWidth=255,PlayerHeight=96;
    DockingManager? manager;
    bool legacy;
    internal LayoutAnchorable? Folder { get; private set; }
    internal LayoutAnchorable? Player { get; private set; }
    public event Action? Changed;
    public bool AutoHide=>Folder?.IsAutoHidden==true;
    public bool Floating=>Folder?.IsFloating==true;

    internal void Initialize(DockingManager docking,object folders,object workspace,object player)
    {
        manager=docking;
        theme.ApplyDocking(docking);
        docking.Loaded+=(_,_)=>UpdateMenus(docking);
        if(!string.IsNullOrEmpty(settings.Current.DockLayout))
        {
            try { Restore(docking,folders,workspace,player); }
            catch(Exception ex) when(ex is InvalidDataException or InvalidOperationException or System.Xml.XmlException)
            {
                // The damaged or older string stays in settings.json until the next successful save replaces it.
                logger.LogWarning(ex,"Den sparade panellayouten kunde inte läsas; standardlayouten används.");
                Folder=Player=null;
            }
        }
        if(Folder==null || Player==null)
        {
            legacy=true;
            BuildDefault(folders,workspace,player);
        }
        else Attach();
    }

    void BuildDefault(object folders,object workspace,object player)
    {
        var docking=manager!;
        Folder=new LayoutAnchorable {
            ContentId=FolderId,Title=UiText.Current["Library"],Content=folders,CanClose=false,CanHide=true,
            CanAutoHide=true,CanFloat=true,CanDockAsTabbedDocument=false,AutoHideWidth=DefaultWidth
        };
        Player=new LayoutAnchorable {
            ContentId=PlayerId,Title=UiText.Current["Player"],Content=player,CanClose=false,CanHide=false,
            CanAutoHide=true,CanFloat=true,AutoHideHeight=PlayerHeight
        };
        docking.Layout=new LayoutRoot {
            RootPanel=new LayoutPanel {Children={new LayoutAnchorablePane(Folder) {DockWidth=new SW.GridLength(DefaultWidth)},
                new LayoutPanel {Orientation=SW.Controls.Orientation.Vertical,Children={
                    new LayoutDocumentPane(new LayoutDocument {
                        ContentId=WorkspaceId,Title=UiText.Current["MusicLibrary"],Content=workspace,CanClose=false,CanFloat=false
                    }),
                    new LayoutAnchorablePane(Player) {DockHeight=new SW.GridLength(PlayerHeight)}}}}}
        };
        Attach();
    }

    // AvalonDock caches the static headers in the theme. Keep its menu items and commands.
    static readonly System.Resources.ResourceManager DockResources=new("AvalonDock.Properties.Resources",typeof(DockingManager).Assembly);
    static void UpdateMenus(DockingManager docking)
    {
        Update(docking.AnchorableContextMenu,"Anchorable_");
        Update(docking.DocumentContextMenu,"Document_");
        static void Update(SW.Controls.ContextMenu? menu,string prefix)
        {
            if(menu==null)return;
            foreach(var item in menu.Items.OfType<SW.Controls.MenuItem>())
            {
                var command=SW.Data.BindingOperations.GetBinding(item,SW.Controls.MenuItem.CommandProperty)?.Path.Path;
                if(command?.EndsWith("Command",StringComparison.Ordinal)==true &&
                    DockResources.GetString(prefix+command[..^7],UiText.DisplayCulture) is {} header)
                    // Version 5.1 falls back to English for this command in both satellite assemblies.
                    item.Header=command=="DetachToWindowCommand"?UiText.Current["DockWindow"]:header.Trim();
            }
        }
    }

    internal void UpdateTitles()
    {
        if(manager==null)return;
        UpdateMenus(manager);
        foreach(var item in manager.Layout.Descendents().OfType<LayoutContent>())
            item.Title=item.ContentId switch {
                FolderId=>UiText.Current["Library"],
                WorkspaceId=>UiText.Current["MusicLibrary"],
                PlayerId=>UiText.Current["Player"],
                _=>item.Title
            };
    }

    void Attach()
    {
        UpdateTitles();
        var docking=manager!;
        // AvalonDock also gates the tool-panel drop arrows around Musikbibliotek on this flag.
        // Apply it after deserialization too, so older layouts work without a reset.
        Player!.CanDockAsTabbedDocument=true;
        Folder!.PropertyChanged+=(_,_)=>Changed?.Invoke();
        docking.Layout.Updated+=(_,_)=>docking.Dispatcher.BeginInvoke(KeepPanesSeparate);
    }

    // The panels get their default place and size again; the saved layout is replaced at the next close.
    public void ResetLayout()
    {
        if(manager==null || Folder==null || Player==null)return;
        var document=manager.Layout.Descendents().OfType<LayoutDocument>().Single(item=>item.ContentId==WorkspaceId);
        object folders=Folder.Content,player=Player.Content,workspace=document.Content;
        Folder.Content=Player.Content=document.Content=null;
        legacy=false;
        BuildDefault(folders,workspace,player);
        settings.Current.DockLayout="";settings.Current.AutoHideFolders=settings.Current.Floating=false;
        Changed?.Invoke();
    }

    // AvalonDock redocks a panel into a remembered or first anchorable pane, which can tab the folders and the player together.
    void KeepPanesSeparate()
    {
        if(manager?.Layout.RootPanel is not {} root || Folder?.Parent is not LayoutAnchorablePane pane ||
            pane.IsHostedInFloatingWindow || !pane.Children.Contains(Player))return;
        pane.RemoveChild(Folder);
        if(root.Orientation!=SW.Controls.Orientation.Horizontal)
            manager.Layout.RootPanel=root=new LayoutPanel(root);
        root.InsertChildAt(0,new LayoutAnchorablePane(Folder) {DockWidth=new SW.GridLength(Math.Max(200,Folder.AutoHideWidth))});
        Folder.IsSelected=true;
    }

    void Restore(DockingManager docking,object folders,object workspace,object player)
    {
        var serializer=new XmlLayoutSerializer(docking);
        serializer.LayoutSerializationCallback+=(_,e)=>e.Content=e.Model.ContentId switch {
            FolderId=>folders,WorkspaceId=>workspace,PlayerId=>player,
            _=>throw new InvalidDataException(UiText.Current["UnknownPanelInSavedWindowLayout"])
        };
        using var reader=new StringReader(settings.Current.DockLayout);
        serializer.Deserialize(reader);
        var documents=docking.Layout.Descendents().OfType<LayoutDocument>().ToArray();
        if(documents.Length!=1 || documents[0].ContentId!=WorkspaceId || documents[0].Content==null)
            throw new InvalidDataException(UiText.Current["MusicLibraryIsMissingFromTheSavedLayout"]);
        LayoutAnchorable Pane(string id,string name)=>docking.Layout.Descendents().OfType<LayoutAnchorable>()
            .SingleOrDefault(item=>item.ContentId==id && item.Content!=null)
            ??throw new InvalidDataException(UiText.Format("MissingPanel",name));
        Folder=Pane(FolderId,UiText.Current["LibraryPanel"]);
        Player=Pane(PlayerId,UiText.Current["PlayerPanel"]);
    }

    internal void RestoreLegacy(SW.Window window)
    {
        if(manager==null || Folder==null || !legacy)return;
        double dpi=SW.Media.VisualTreeHelper.GetDpi(window).DpiScaleX;
        if(Folder.Parent is LayoutAnchorablePane pane)pane.DockWidth=new SW.GridLength(Math.Max(200,settings.Current.Split/dpi));
        Folder.AutoHideWidth=Math.Max(200,settings.Current.Split/dpi);
        var bounds=settings.Current.FloatBounds;
        Folder.FloatingLeft=bounds.Left/dpi;Folder.FloatingTop=bounds.Top/dpi;
        Folder.FloatingWidth=Math.Max(280,bounds.Width/dpi);Folder.FloatingHeight=Math.Max(300,bounds.Height/dpi);
        if(settings.Current.Floating)Folder.Float();
        else if(settings.Current.AutoHideFolders)Folder.ToggleAutoHide();
    }

    public void ShowFolders()
    {
        if(Folder==null)return;
        if(Folder.IsHidden)Folder.Show();
        Folder.IsSelected=true;
        Folder.IsActive=true;
    }
    public void ToggleAutoHide()
    {
        if(Folder==null)return;
        ShowFolders();
        if(Folder.IsFloating)manager?.DockAllFloatingWindows();
        Folder.ToggleAutoHide();
    }
    public void ToggleFloat()
    {
        if(Folder==null)return;
        ShowFolders();
        if(Folder.IsFloating)manager?.DockAllFloatingWindows();
        else{
            if(Folder.IsAutoHidden)Folder.ToggleAutoHide();
            Folder.Float();
        }
    }
    // DockLayout stores every size in DIP. Split and FloatBounds are read once from older WinForms settings (physical pixels).
    internal void Capture()
    {
        if(manager==null || Folder==null)return;
        using var writer=new StringWriter(System.Globalization.CultureInfo.InvariantCulture);
        new XmlLayoutSerializer(manager).Serialize(writer);
        settings.Current.DockLayout=writer.ToString();
        settings.Current.AutoHideFolders=AutoHide;
        settings.Current.Floating=Floating;
    }
}

internal static class NavigationModule
{
    public static IServiceCollection AddNavigationModule(this IServiceCollection services)
    {
        services.AddSingleton<DockingService>();
        services.AddSingleton<IDockingService>(provider=>provider.GetRequiredService<DockingService>());
        return services;
    }
}
