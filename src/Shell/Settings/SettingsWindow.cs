using Microsoft.Extensions.DependencyInjection;
using MyLibrary.Shell.Dialogs;
using MyLibrary.Shell.Theme;
using SW = System.Windows;
using Controls = System.Windows.Controls;
using Ui = Wpf.Ui.Controls;

namespace MyLibrary.Shell.Settings;

internal interface ISettingsDialog
{
    void Show();
}

// Each open gets fresh categories, so the window always shows the current values.
internal sealed class SettingsDialog(IServiceProvider services,IThemeService theme) : ISettingsDialog
{
    public void Show()
    {
        var owner=SW.Application.Current.MainWindow is {} main ? new SW.Interop.WindowInteropHelper(main).Handle : 0;
        WindowTheme.ShowDialog(new SettingsWindow(services.GetServices<SettingsCategory>().ToArray()),owner,theme.IsDark);
    }
}

// Inställningar: categories on the left, the chosen category's settings on the right. Changes apply and save at once.
internal sealed class SettingsWindow : Ui.FluentWindow
{
    internal Ui.ListView Categories { get; }

    internal SettingsWindow(IReadOnlyList<SettingsCategory> categories)
    {
        SetBinding(TitleProperty,UiText.Bind("Settings"));
        Width=760;Height=560;MinWidth=560;MinHeight=420;
        Categories=DialogFrame.List();
        Categories.ItemContainerStyle.Setters.Add(new SW.Setter(SW.Automation.AutomationProperties.NameProperty,new SW.Data.Binding(nameof(SettingsCategory.Name))));
        Categories.SetBinding(SW.Automation.AutomationProperties.NameProperty,UiText.Bind("Categories"));
        Categories.Width=200;Categories.Margin=new SW.Thickness(0,0,16,0);
        Categories.ItemTemplate=CategoryTemplate();
        Categories.ItemsSource=categories;
        var page=new Controls.ContentControl{Focusable=false};
        var views=new Dictionary<SettingsCategory,SW.FrameworkElement>();
        Categories.SelectionChanged+=(_,_)=>{
            if(Categories.SelectedItem is not SettingsCategory category)return;
            if(!views.TryGetValue(category,out var view))views[category]=view=Page(category);
            page.Content=view;
        };
        void RefreshLanguage(object? sender,System.ComponentModel.PropertyChangedEventArgs e)
        {
            if(e.PropertyName!=nameof(UiText.CultureName))return;
            foreach(var item in categories)item.RefreshName();
            views.Clear();
            if(Categories.SelectedItem is SettingsCategory selected)
                page.Content=views[selected]=Page(selected);
        }
        UiText.Current.PropertyChanged+=RefreshLanguage;
        Closed+=(_,_)=>UiText.Current.PropertyChanged-=RefreshLanguage;
        Categories.SelectedIndex=0;
        var body=new Controls.DockPanel();
        Controls.DockPanel.SetDock(Categories,Controls.Dock.Left);
        body.Children.Add(Categories);
        body.Children.Add(page);
        var close=DialogFrame.CloseButton(this);
        ((Controls.TextBlock)close.Content).SetBinding(Controls.TextBlock.TextProperty,UiText.Bind("Close"));
        close.SetBinding(SW.Automation.AutomationProperties.NameProperty,UiText.Bind("Close"));
        var title=DialogFrame.Compose(this,body,true,close);
        title.SetBinding(Ui.TitleBar.TitleProperty,UiText.Bind("Settings"));
        Loaded+=(_,_)=>(Categories.ItemContainerGenerator.ContainerFromIndex(0) as SW.UIElement)?.Focus();
    }

    static SW.DataTemplate CategoryTemplate()
    {
        var row=new SW.FrameworkElementFactory(typeof(Controls.StackPanel));
        row.SetValue(Controls.StackPanel.OrientationProperty,Controls.Orientation.Horizontal);
        var icon=new SW.FrameworkElementFactory(typeof(Ui.SymbolIcon));
        icon.SetBinding(Ui.SymbolIcon.SymbolProperty,new SW.Data.Binding(nameof(SettingsCategory.Icon)));
        icon.SetValue(SW.FrameworkElement.MarginProperty,new SW.Thickness(0,0,12,0));
        var text=new SW.FrameworkElementFactory(typeof(Controls.TextBlock));
        text.SetBinding(Controls.TextBlock.TextProperty,new SW.Data.Binding(nameof(SettingsCategory.Name)));
        row.AppendChild(icon);row.AppendChild(text);
        return new SW.DataTemplate{VisualTree=row};
    }

    // The category's heading, its view and a line for a setting that could not be saved.
    static SW.FrameworkElement Page(SettingsCategory category)
    {
        var heading=new Controls.TextBlock{FontSize=20,FontWeight=SW.FontWeights.SemiBold,Margin=new SW.Thickness(0,0,0,8)};
        heading.SetBinding(Controls.TextBlock.TextProperty,nameof(SettingsCategory.Name));
        SW.Automation.AutomationProperties.SetHeadingLevel(heading,SW.Automation.AutomationHeadingLevel.Level1);
        var error=DialogFrame.ErrorLine(nameof(SettingsCategory.Error));
        error.Margin=new SW.Thickness(0,12,0,0);
        // The right margin keeps buttons at the end of a row clear of the scroll bar.
        var content=new Controls.StackPanel{DataContext=category,Margin=new SW.Thickness(0,0,16,0),Children={heading,category.CreateView(),error}};
        return new Controls.ScrollViewer{Content=content,VerticalScrollBarVisibility=Controls.ScrollBarVisibility.Auto,Focusable=false};
    }
}
