using CommunityToolkit.Mvvm.ComponentModel;

namespace MyLibrary.Shell.Workspace;

internal sealed partial class ColumnOption(WorkspaceColumn column,Action<string,bool> changed) : ObservableObject
{
    public string Name { get; }=column.Name;
    public string Label=>UiLabels.Label(Name);
    internal void RefreshLabel()=>OnPropertyChanged(nameof(Label));
    public bool CanToggle { get; }=column.CanToggle;
    [ObservableProperty] bool visible=column.Visible;
    partial void OnVisibleChanged(bool value)=>changed(Name,value);
}
