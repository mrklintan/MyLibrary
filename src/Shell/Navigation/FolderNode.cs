using CommunityToolkit.Mvvm.ComponentModel;
using MyLibrary.Shell.Workspace;

namespace MyLibrary.Shell.Navigation;

internal sealed partial class FolderNode(FolderEntry entry,string selected) : ObservableObject
{
    public string Key { get; }=entry.Key;
    public string Name { get; }=entry.Name;
    public string Icon { get; }=entry.Icon;
    public string Hint { get; }=entry.Hint;
    public IReadOnlyList<FolderNode> Children { get; }=entry.Children.Select(child=>new FolderNode(child,selected)).ToArray();
    [ObservableProperty] bool isExpanded=entry.Expanded;
    [ObservableProperty] bool isSelected=entry.Key==selected;
}
