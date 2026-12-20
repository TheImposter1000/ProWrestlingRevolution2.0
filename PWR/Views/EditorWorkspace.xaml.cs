using System.Windows;
using System.Windows.Controls;
using PWR.ViewModels;
namespace PWR.Views;
public partial class EditorWorkspace : UserControl
{
    public EditorWorkspace()=>InitializeComponent();
    private void Search_Click(object sender, RoutedEventArgs e) => RecordSearch.Focus();

    private void AddNewItem_Click(object sender, RoutedEventArgs e) => OpenWorker(null);

    private void RecordList_MouseDoubleClick(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if (DataContext is EditorViewModel model && model.IsWorkerSection &&
            RecordList.SelectedItem is EditorRecord record && record.WorkerUid is not null)
            OpenWorker(record.WorkerUid);
    }

    private void OpenWorker(object? uid)
    {
        if (DataContext is not EditorViewModel model || !model.IsWorkerSection ||
            model.SelectedDatabase is null) return;
        try
        {
            var dialog = new WorkerGeneralWindow(model.SelectedDatabase.DefaultDatabasePath, uid)
            {
                Owner = Window.GetWindow(this)
            };
            if (dialog.ShowDialog() == true) model.RefreshWorkerRecords();
        }
        catch (Exception ex)
        {
            MessageBox.Show(Window.GetWindow(this), ex.Message, "Worker Editor",
                MessageBoxButton.OK, MessageBoxImage.Error);
        }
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
