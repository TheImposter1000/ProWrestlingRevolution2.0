using System.Linq;
using System.Windows;
using System.Windows.Controls;
using PWR.ViewModels;

namespace PWR.Views;

public partial class EditorWorkspace : UserControl
{
    public EditorWorkspace() => InitializeComponent();

    private void Search_Click(object sender, RoutedEventArgs e) => RecordSearch.Focus();

    private void AddNewItem_Click(object sender, RoutedEventArgs e) => OpenRecord(null);

    // Left-click opens the selected record directly in its editor. Right-click toggles highlighting for later bulk actions.
    private void RecordList_LeftClick(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if (DataContext is not EditorViewModel model || !model.IsEditableSection) return;
        var item = ItemsControl.ContainerFromElement(RecordList, e.OriginalSource as DependencyObject) as ListBoxItem;
        if (item?.DataContext is not EditorRecord record || record.WorkerUid is null) return;
        e.Handled = true;
        RecordList.UnselectAll();
        OpenRecord(record.WorkerUid);
    }

    private void RecordList_RightClick(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if (DataContext is not EditorViewModel model || !model.IsEditableSection) return;
        var item = ItemsControl.ContainerFromElement(RecordList, e.OriginalSource as DependencyObject) as ListBoxItem;
        if (item is null) return;
        e.Handled = true;
        item.IsSelected = !item.IsSelected;
    }

    private void OpenRecord(object? uid)
    {
        if (DataContext is not EditorViewModel model) return;
        if (model.IsWorkerSection)
            model.OpenWorker?.Invoke(uid);
        else if (model.IsCompanySection)
            model.OpenCompany?.Invoke(uid);
        else if (model.IsEditableSection && model.SelectedTable is not null)
            model.OpenSectionRecord?.Invoke(model.SelectedTable, uid);
    }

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