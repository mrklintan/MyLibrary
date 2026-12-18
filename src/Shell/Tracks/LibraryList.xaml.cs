using System.Data;
using System.Globalization;
using MyLibrary.App;
using SW = System.Windows;
using Controls = System.Windows.Controls;
using WData = System.Windows.Data;
using Media = System.Windows.Media;

namespace MyLibrary.Shell.Tracks;

// The library list view: columns, formatting and badges. LibraryWorkspace owns the rows and the commands.
public partial class LibraryList : Controls.UserControl
{
    bool allowEdit;
    internal Controls.DataGrid List => Grid;
    internal DataTable? Table => (Grid.ItemsSource as DataView)?.Table;
    internal IEnumerable<DataRowView> Rows => Grid.Items.Cast<DataRowView>();
    internal DataRowView[] SelectedRows => Grid.SelectedItems.Cast<DataRowView>().ToArray();
    internal DataRowView? CurrentRow => Grid.CurrentCell.Item as DataRowView;
    internal string? CurrentField => Grid.CurrentCell.Column is {} column ? Name(column) : null;
    internal Controls.TextBox? Editor { get; private set; }
    internal event Action<Controls.TextBox,DataRowView,string>? EditorOpened;

    public LibraryList()
    {
        InitializeComponent();
        HorizontalWheel.Attach(Grid);
        Grid.BeginningEdit+=(_,e)=>e.Cancel=!allowEdit;
        Grid.PreparingCellForEdit+=(_,e)=>{
            if(e.EditingElement is Controls.TextBox box && e.Row.Item is DataRowView row){
                Editor=box;
                EditorOpened?.Invoke(box,row,Name(e.Column));
            }
        };
        Grid.CellEditEnding+=(_,_)=>Editor=null;
        Loaded+=(_,_)=>{MarkMissingLinks();SeparateHeaders();};
    }

    void MarkMissingLinks()
    {
        if(Grid.RowStyle?.Triggers.Count>0)return;
        var style=new SW.Style(typeof(Controls.DataGridRow),Grid.RowStyle);
        var missing=new SW.DataTrigger{Binding=new WData.Binding("[Läsfel]"),Value="Död länk"};
        missing.Setters.Add(new SW.Setter(Controls.Control.ForegroundProperty,new SW.DynamicResourceExtension("SystemFillColorCriticalBrush")));
        missing.Setters.Add(new SW.Setter(SW.FrameworkElement.ToolTipProperty,UiText.Current["BrokenLink"]));
        style.Triggers.Add(missing);
        Grid.RowStyle=style;
    }

    // Square header cells with a faint fill and divider lines show where columns can be resized or moved.
    void SeparateHeaders()
    {
        if(Grid.ColumnHeaderStyle?.Resources.Contains("ControlCornerRadius")==true)return;
        var style=new SW.Style(typeof(Controls.Primitives.DataGridColumnHeader),Grid.ColumnHeaderStyle);
        style.Setters.Add(new SW.Setter(Controls.Control.BackgroundProperty,new SW.DynamicResourceExtension("CardBackgroundFillColorDefaultBrush")));
        style.Setters.Add(new SW.Setter(Controls.Control.BorderBrushProperty,new SW.DynamicResourceExtension("DividerStrokeColorDefaultBrush")));
        style.Setters.Add(new SW.Setter(Controls.Control.BorderThicknessProperty,new SW.Thickness(0,0,1,1)));
        style.Setters.Add(new SW.Setter(SW.FrameworkElement.MarginProperty,new SW.Thickness(0)));
        style.Resources.Add("ControlCornerRadius",new SW.CornerRadius(0));
        // A narrow column ends its header with an ellipsis and shows the full name as a tooltip.
        var header=new SW.FrameworkElementFactory(typeof(Controls.TextBlock));
        header.SetBinding(Controls.TextBlock.TextProperty,new WData.Binding());
        header.SetBinding(SW.FrameworkElement.ToolTipProperty,new WData.Binding());
        header.SetValue(Controls.TextBlock.TextTrimmingProperty,SW.TextTrimming.CharacterEllipsis);
        style.Setters.Add(new SW.Setter(Controls.ContentControl.ContentTemplateProperty,new SW.DataTemplate{VisualTree=header}));
        Grid.ColumnHeaderStyle=style;
    }

    internal void ShowPlayerStatus(Player.PreviewPlayer player)=>Player.PlayingIndicator.Attach(Grid,player,item=>(item as DataRowView)?["Sökväg"] as string);

    internal new static string Name(Controls.DataGridColumn column)=>
        column.SortMemberPath switch{KeyOrder=>"Key","Spårnummer (ordning)"=>"Spårnummer","Disknummer (ordning)"=>"Disknummer",_=>column.SortMemberPath};
    internal void RefreshHeaders()
    {
        foreach(var column in Grid.Columns)column.Header=UiLabels.Label(Name(column));
        // Update realized display cells without resetting the view or touching the editor.
        static void UpdateCells(SW.DependencyObject parent)
        {
            for(int i=0;i<Media.VisualTreeHelper.GetChildrenCount(parent);i++){
                var child=Media.VisualTreeHelper.GetChild(parent,i);
                if(child is Controls.DataGridCell cell){
                    if(cell.Content is Controls.TextBlock text)
                        text.GetBindingExpression(Controls.TextBlock.TextProperty)?.UpdateTarget();
                }else UpdateCells(child);
            }
        }
        UpdateCells(Grid);
    }
    internal Controls.DataGridColumn? Column(string name)=>Grid.Columns.FirstOrDefault(c=>Name(c)==name);
    internal IEnumerable<Controls.DataGridColumn> VisibleColumns=>
        Grid.Columns.Where(c=>c.Visibility==SW.Visibility.Visible).OrderBy(c=>c.DisplayIndex);

    internal void Bind(DataTable table)
    {
        Grid.ItemsSource=null;
        Grid.CurrentCell=default;
        Grid.Columns.Clear();
        AddKeyOrder(table);
        foreach(string field in new[]{"Spårnummer","Disknummer"})
            if(table.Columns.Contains(field) && !table.Columns.Contains(field+" (ordning)"))
                table.Columns.Add(field+" (ordning)",typeof(long),$"Convert(IIF(IsNull([{field}], '')='', NULL, [{field}]), 'System.Int64')");
        foreach(DataColumn column in table.Columns)
            if(column.Expression=="")Grid.Columns.Add(CreateColumn(column.ColumnName,table.Columns.Contains(column.ColumnName+" (ordning)")?column.ColumnName+" (ordning)":column.ColumnName));
        Grid.ItemsSource=table.DefaultView;
    }

    // DataView sorts by column only, so Key sorts through a computed column that pads 1A–9B to 01A–09B: 1A, 1B, 2A … 12B.
    // Stored tag values are unchanged; values outside the Camelot wheel sort after it.
    internal const string KeyOrder="Key (ordning)";
    static void AddKeyOrder(DataTable table)
    {
        if(table.Columns.Contains("Key") && !table.Columns.Contains(KeyOrder))
            table.Columns.Add(KeyOrder,typeof(string),"IIF(LEN(TRIM(Key))=2 AND SUBSTRING(TRIM(Key),1,1)>='1' AND SUBSTRING(TRIM(Key),1,1)<='9','0'+TRIM(Key),TRIM(Key))");
    }

    static Controls.DataGridColumn CreateColumn(string name,string sortPath)
    {
        // Two-way so the DataGrid opens its editor; the converter never writes back, because LibraryWorkspace saves edits through the file.
        var binding=new WData.Binding($"[{name}]"){Mode=WData.BindingMode.TwoWay,Converter=new CellText(name)};
        var column=new Controls.DataGridTextColumn{Header=UiLabels.Label(name),SortMemberPath=sortPath,Binding=binding,Width=DefaultWidth(name)};
        var text=CellStyle();
        text.Setters.Add(new SW.Setter(SW.FrameworkElement.VerticalAlignmentProperty,SW.VerticalAlignment.Center));
        if(name=="#")text.Setters.Add(new SW.Setter(Controls.TextBlock.TextAlignmentProperty,SW.TextAlignment.Right));
        if(name is "Key" or "Mix-stil" or "BPM-skillnad"){
            var badge=new Badge(name);
            text.Setters.Add(new SW.Setter(Controls.TextBlock.BackgroundProperty,new WData.Binding($"[{name}]"){Converter=badge}));
            text.Setters.Add(new SW.Setter(Controls.TextBlock.ForegroundProperty,new WData.Binding($"[{name}]"){Converter=badge,ConverterParameter=true}));
            text.Setters.Add(new SW.Setter(Controls.TextBlock.PaddingProperty,new SW.Thickness(6,2,6,2)));
            text.Setters.Add(new SW.Setter(SW.FrameworkElement.MarginProperty,new SW.Thickness(4,2,4,2)));
            text.Setters.Add(new SW.Setter(SW.FrameworkElement.HorizontalAlignmentProperty,SW.HorizontalAlignment.Left));
        }
        column.ElementStyle=text;
        column.EditingElementStyle=EditorStyle;
        return column;
    }

    internal static SW.Style CellStyle()
    {
        var text=new SW.Style(typeof(Controls.TextBlock));
        text.Setters.Add(new SW.Setter(Controls.TextBlock.TextTrimmingProperty,SW.TextTrimming.CharacterEllipsis));
        text.Setters.Add(new SW.Setter(SW.FrameworkElement.ToolTipProperty,new WData.Binding("Text"){RelativeSource=WData.RelativeSource.Self}));
        text.Setters.Add(new SW.EventSetter(SW.FrameworkElement.ToolTipOpeningEvent,
            new Controls.ToolTipEventHandler((sender,e)=>e.Handled=!IsClipped((Controls.TextBlock)sender))));
        return text;
    }

    // Measure only when the tooltip is requested. Recycled cells and resized columns use their current text and width.
    internal static bool IsClipped(Controls.TextBlock text)
    {
        if(string.IsNullOrEmpty(text.Text))return false;
        var line=new System.Windows.Media.FormattedText(text.Text,UiText.DisplayCulture,text.FlowDirection,
            new System.Windows.Media.Typeface(text.FontFamily,text.FontStyle,text.FontWeight,text.FontStretch),
            text.FontSize,text.Foreground,System.Windows.Media.VisualTreeHelper.GetDpi(text).PixelsPerDip);
        return line.Width+text.Padding.Left+text.Padding.Right>text.ActualWidth;
    }

    // The DataGrid's own editor style uses system colours, so the cell editor takes the WPF-UI text field brushes instead.
    static readonly SW.Style EditorStyle=CreateEditorStyle();
    static SW.Style CreateEditorStyle()
    {
        var style=new SW.Style(typeof(Controls.TextBox),Controls.DataGridTextColumn.DefaultEditingElementStyle);
        style.Setters.Add(new SW.Setter(Controls.Control.BackgroundProperty,new SW.DynamicResourceExtension("TextControlBackgroundFocused")));
        style.Setters.Add(new SW.Setter(Controls.Control.ForegroundProperty,new SW.DynamicResourceExtension("TextControlForeground")));
        style.Setters.Add(new SW.Setter(Controls.Primitives.TextBoxBase.CaretBrushProperty,new SW.DynamicResourceExtension("TextControlForeground")));
        style.Seal();
        return style;
    }

    internal static double DefaultWidth(string name)=>name switch{
        "#"=>56,"Filnamn"=>250,"Titel" or "Album" or "Artist"=>175,"Sökväg"=>390,"Mix-stil"=>155,"BPM-skillnad" or "Energiskillnad"=>125,_=>100};

    internal void ApplyLayout(IReadOnlyList<ColumnState> layout,double scale=1)
    {
        foreach(var state in layout.OrderBy(c=>c.Position))
            if(Column(state.Name) is {} column){
                column.Visibility=state.Hidden?SW.Visibility.Collapsed:SW.Visibility.Visible;
                column.Width=state.Width/scale;
                column.DisplayIndex=Math.Clamp(state.Position,0,Grid.Columns.Count-1);
            }
    }
    internal void ResetLayout()
    {
        for(int index=0;index<Grid.Columns.Count;index++){
            var column=Grid.Columns[index];
            column.Visibility=SW.Visibility.Visible;
            column.Width=DefaultWidth(Name(column));
            column.DisplayIndex=index;
        }
    }
    internal List<ColumnState> CaptureLayout(double scale=1)=>Grid.Columns.Select(c=>new ColumnState(Name(c),
        (int)Math.Round((c.ActualWidth>0?c.ActualWidth:c.Width.DisplayValue)*scale),c.DisplayIndex,c.Visibility!=SW.Visibility.Visible)).ToList();

    internal (string Name,bool Descending)? SortState=>Grid.Columns.FirstOrDefault(c=>c.SortDirection!=null) is {} sorted
        ? (Name(sorted),sorted.SortDirection==System.ComponentModel.ListSortDirection.Descending) : null;
    internal void Sort(string name,bool descending)
    {
        if(Column(name) is not {} column)return;
        var direction=descending?System.ComponentModel.ListSortDirection.Descending:System.ComponentModel.ListSortDirection.Ascending;
        foreach(var other in Grid.Columns)other.SortDirection=null;
        Grid.Items.SortDescriptions.Clear();
        Grid.Items.SortDescriptions.Add(new System.ComponentModel.SortDescription(column.SortMemberPath,direction));
        column.SortDirection=direction;
    }

    internal static (DataRowView Row,Controls.DataGridColumn Column)? CellAt(object? source)
    {
        for(var node=source as SW.DependencyObject;node!=null;node=node is Media.Visual or Media.Media3D.Visual3D
            ? Media.VisualTreeHelper.GetParent(node):SW.LogicalTreeHelper.GetParent(node))
            if(node is Controls.DataGridCell {Column:{} column,DataContext:DataRowView row})return (row,column);
        return null;
    }
    internal static bool InHeader(object? source)
    {
        for(var node=source as SW.DependencyObject;node!=null;node=node is Media.Visual or Media.Media3D.Visual3D
            ? Media.VisualTreeHelper.GetParent(node):SW.LogicalTreeHelper.GetParent(node))
            if(node is Controls.Primitives.DataGridColumnHeader)return true;
        return false;
    }

    internal void SetCurrent(DataRowView row,string field,bool select)
    {
        if(Column(field) is not {} column)column=VisibleColumns.FirstOrDefault()!;
        if(column==null)return;
        if(select){if(Grid.SelectionMode==Controls.DataGridSelectionMode.Extended)Grid.SelectedItems.Clear();Grid.SelectedItem=row;}
        Grid.CurrentCell=new Controls.DataGridCellInfo(row,column);
        Grid.ScrollIntoView(row,column);
    }
    // A newly bound list starts on its first row.
    internal void SelectFirst()
    {
        if(CurrentRow==null && Rows.FirstOrDefault() is {} row && VisibleColumns.FirstOrDefault() is {} column)SetCurrent(row,Name(column),true);
    }
    internal void Select(IReadOnlySet<string> paths)
    {
        Grid.SelectedItems.Clear();
        foreach(var row in Rows)if(paths.Contains((string)row["Sökväg"]))Grid.SelectedItems.Add(row);
        // Keyboard commands follow the current cell, so it moves to the selection when it lies outside it.
        if(Grid.SelectedItems.Count>0 && (CurrentRow==null || !Grid.SelectedItems.Contains(CurrentRow)) && VisibleColumns.FirstOrDefault() is {} column){
            Grid.CurrentCell=new Controls.DataGridCellInfo(Grid.SelectedItems[0],column);
            Grid.ScrollIntoView(Grid.SelectedItems[0]);
        }
    }
    internal bool BeginEdit(DataRowView row,string field)
    {
        if(Column(field) is not {Visibility:SW.Visibility.Visible})return false;
        SetCurrent(row,field,!Grid.SelectedItems.Contains(row));
        Grid.UpdateLayout();
        allowEdit=true;
        try{return Grid.BeginEdit();}
        finally{allowEdit=false;}
    }
    internal void CancelEdit()
    {
        if(Editor==null)return;
        Grid.CancelEdit(Controls.DataGridEditingUnit.Cell);
        Grid.CancelEdit(Controls.DataGridEditingUnit.Row);
        Editor=null;
    }

    sealed class CellText(string column):WData.IValueConverter
    {
        public object Convert(object value,Type targetType,object parameter,CultureInfo culture)=>value switch{
            string style when column=="Mix-stil"=>UiLabels.Label(style),
            string error when column=="Läsfel"=>UiLabels.Label(error),
            long number when column!="#"=>MediaColumns.Format(column,number),
            string key when column=="#"=>key.TrimStart('0'),
            int diff when column=="Energiskillnad"=>diff.ToString(DjBadges.EnergyFormat,UiText.DisplayCulture),
            decimal diff when column=="BPM-skillnad"=>diff.ToString(DjBadges.BpmFormat,UiText.DisplayCulture),
            DBNull when column is "Mix-stil" or "BPM-skillnad" or "Energiskillnad"=>"–",
            _=>value};
        public object ConvertBack(object value,Type targetType,object parameter,CultureInfo culture)=>WData.Binding.DoNothing;
    }
    // Badge colours are data colours (Camelot wheel, mix styles) shared with the DJ set; the text stays dark on the pastel badge.
    sealed class Badge(string column):WData.IValueConverter
    {
        public object Convert(object value,Type targetType,object parameter,CultureInfo culture)
        {
            if(DjBadges.BadgeColor(column,value) is not {} color)return SW.DependencyProperty.UnsetValue;
            return parameter is true ? DjBadges.Text : DjBadges.Frozen(color);
        }
        public object ConvertBack(object value,Type targetType,object parameter,CultureInfo culture)=>WData.Binding.DoNothing;
    }
}
