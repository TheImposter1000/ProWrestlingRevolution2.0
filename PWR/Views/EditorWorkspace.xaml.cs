using System.Windows;
using System.Windows.Controls;
namespace PWR.Views;
public partial class EditorWorkspace : UserControl
{
    public EditorWorkspace()=>InitializeComponent();
    private void Search_Click(object sender, RoutedEventArgs e) => RecordSearch.Focus();
    private void SelectAll_Click(object sender, RoutedEventArgs e) => RecordList.SelectAll();
    private void Clear_Click(object sender, RoutedEventArgs e) => RecordList.UnselectAll();
    private void Invert_Click(object sender, RoutedEventArgs e)
    {
        var selected = RecordList.SelectedItems.Cast<object>().ToHashSet();
        RecordList.UnselectAll();
        foreach (var item in RecordList.Items)
            if (!selected.Contains(item)) RecordList.SelectedItems.Add(item);
    }
    private void RecordList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (HighlightedCount is not null && RecordList is not null)
            HighlightedCount.Text = $", {RecordList.SelectedItems.Count} Items Highlighted";
    }
    private void ToggleList_Click(object sender, RoutedEventArgs e)
    {
        RecordList.FontSize = RecordList.FontSize == 15 ? 12 : 15;
    }
}
