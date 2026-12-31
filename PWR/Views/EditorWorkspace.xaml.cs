using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using PWR.ViewModels;

namespace PWR.Views;

public partial class EditorWorkspace : UserControl
{
    public EditorWorkspace() => InitializeComponent();

    private void Search_Click(object sender, RoutedEventArgs e)
    {
        if (DataContext is EditorViewModel model)
        {
            model.Search = RecordSearch.Text;
            model.RunRecordSearch();
        }
        RecordSearch.Focus();
        RecordSearch.SelectAll();
    }

    private void AddNewItem_Click(object sender, RoutedEventArgs e) => OpenRecord(null);

    private void DeleteItems_Click(object sender, RoutedEventArgs e)
    {
        if (DataContext is not EditorViewModel model || !model.IsEditableSection) return;
        var selected = RecordList.SelectedItems.OfType<EditorRecord>().ToArray();
        if (selected.Length == 0) return;

        if (model.DeleteSelectedRecords(selected))
        {
            RecordList.UnselectAll();
            UpdateSelectionButtons();
        }
    }

    private void CopyItems_Click(object sender, RoutedEventArgs e)
    {
        if (DataContext is not EditorViewModel model || !model.CanCopyInSection) return;
        var selected = RecordList.SelectedItems.OfType<EditorRecord>().ToArray();
        if (selected.Length == 0) return;

        if (model.CopySelectedRecords(selected))
        {
            RecordList.UnselectAll();
            UpdateSelectionButtons();
        }
    }

    private void MassEdit_Click(object sender, RoutedEventArgs e)
    {
        if (DataContext is not EditorViewModel model || !model.CanMassEditInSection) return;
        var selected = RecordList.SelectedItems.OfType<EditorRecord>().ToArray();

        if (model.ApplyMassEdit(selected))
        {
            RecordList.UnselectAll();
            UpdateSelectionButtons();
        }
    }

    // ==================== IMPORT ITEMS OVERLAY ====================
    private void ImportItems_Click(object sender, RoutedEventArgs e)
    {
        if (DataContext is EditorViewModel model)
            model.OpenImportItems();
    }

    private void ImportSelectAll_Click(object sender, RoutedEventArgs e) => ImportRecordsList.SelectAll();

    private void ImportClearSelection_Click(object sender, RoutedEventArgs e) => ImportRecordsList.UnselectAll();

    private void ConfirmImportItems_Click(object sender, RoutedEventArgs e)
    {
        if (DataContext is not EditorViewModel model) return;
        var selected = ImportRecordsList.SelectedItems.OfType<EditorRecord>().ToArray();
        if (model.ImportSelectedItems(selected))
            ImportRecordsList.UnselectAll();
    }

    private void CloseImportItems_Click(object sender, RoutedEventArgs e)
    {
        if (DataContext is EditorViewModel model)
            model.CloseImportItems();
    }

    // ==================== EXTERNAL EDITING OVERLAY ====================
    private void ExternalEditing_Click(object sender, RoutedEventArgs e)
    {
        if (DataContext is EditorViewModel model)
            model.OpenExternalEditing();
    }

    private void CreateExternalDataSet_Click(object sender, RoutedEventArgs e)
    {
        if (DataContext is EditorViewModel model)
            model.CreateExternalDataSet();
    }

    private void OpenExternalFolder_Click(object sender, RoutedEventArgs e)
    {
        if (DataContext is EditorViewModel model)
            model.OpenExternalEditingFolder();
    }

    private void RefreshExternalDataSets_Click(object sender, RoutedEventArgs e)
    {
        if (DataContext is EditorViewModel model)
            model.RefreshExternalDataSets();
    }

    private void ImportWorkersDataSet_Click(object sender, RoutedEventArgs e)
    {
        if (DataContext is EditorViewModel model)
            model.ImportWorkersFromDataSet();
    }

    private void ImportEverythingDataSet_Click(object sender, RoutedEventArgs e)
    {
        if (DataContext is EditorViewModel model)
            model.ImportEverythingFromDataSet();
    }

    private void CloseExternalEditing_Click(object sender, RoutedEventArgs e)
    {
        if (DataContext is EditorViewModel model)
            model.CloseExternalEditing();
    }

    private void AdvancedSearch_Click(object sender, RoutedEventArgs e) => Search_Click(sender, e);

    // ==================== WORKER NAME SEARCH OVERLAY ====================
    private void WorkerNameSearch_Click(object sender, RoutedEventArgs e)
    {
        if (DataContext is not EditorViewModel model) return;
        model.OpenWorkerNameSearch();
        WorkerNameSearchBox.Focus();
        WorkerNameSearchBox.SelectAll();
    }

    private void RunWorkerNameSearch_Click(object sender, RoutedEventArgs e)
    {
        if (DataContext is EditorViewModel model)
            model.RunWorkerNameSearch();
    }

    private void WorkerNameSearchBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter && DataContext is EditorViewModel model)
        {
            e.Handled = true;
            model.RunWorkerNameSearch();
        }
        else if (e.Key == Key.Escape && DataContext is EditorViewModel m)
        {
            e.Handled = true;
            m.CloseWorkerNameSearch();
        }
    }

    private void OpenFoundWorker_Click(object sender, RoutedEventArgs e) => OpenSelectedFoundWorker();

    private void WorkerNameResultsList_DoubleClick(object sender, MouseButtonEventArgs e) => OpenSelectedFoundWorker();

    private void OpenSelectedFoundWorker()
    {
        if (DataContext is not EditorViewModel model) return;
        var match = model.SelectedWorkerNameSearchResult;
        if (match is null) return;
        model.CloseWorkerNameSearch();
        model.OpenWorker?.Invoke(match.WorkerUid);
    }

    private void CloseWorkerNameSearch_Click(object sender, RoutedEventArgs e)
    {
        if (DataContext is EditorViewModel model)
            model.CloseWorkerNameSearch();
    }

    // Left-click opens the selected record directly in its editor. Right-click toggles highlighting for bulk actions.
    private void RecordList_LeftClick(object sender, MouseButtonEventArgs e)
    {
        if (DataContext is not EditorViewModel model || !model.IsEditableSection) return;
        var item = ItemsControl.ContainerFromElement(RecordList, e.OriginalSource as DependencyObject) as ListBoxItem;
        if (item?.DataContext is not EditorRecord record || record.WorkerUid is null) return;
        e.Handled = true;
        RecordList.UnselectAll();
        OpenRecord(record.WorkerUid);
    }

    private void RecordList_RightClick(object sender, MouseButtonEventArgs e)
    {
        if (DataContext is not EditorViewModel model || !model.IsEditableSection) return;
        var item = ItemsControl.ContainerFromElement(RecordList, e.OriginalSource as DependencyObject) as ListBoxItem;
        if (item is null) return;
        e.Handled = true;
        item.IsSelected = !item.IsSelected;
    }

    private void SummaryList_LeftClick(object sender, MouseButtonEventArgs e)
    {
        if (DataContext is not EditorViewModel model) return;
        var item = ItemsControl.ContainerFromElement(SummaryList, e.OriginalSource as DependencyObject) as ListBoxItem;
        if (item is null) return;
        var index = SummaryList.ItemContainerGenerator.IndexFromContainer(item);
        if (index >= 0)
            model.SelectSectionBySummaryIndex(index);
    }

    private void Whiteboard_LostFocus(object sender, RoutedEventArgs e)
    {
        if (DataContext is EditorViewModel model)
            model.SaveWhiteboardNotes();
    }

    private void SaveWhiteboard_Click(object sender, RoutedEventArgs e)
    {
        if (DataContext is EditorViewModel model)
            model.SaveWhiteboardNotes();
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
        UpdateSelectionButtons();
    }

    private void UpdateSelectionButtons()
    {
        var hasSelection = DataContext is EditorViewModel model
            && model.IsEditableSection
            && RecordList is not null
            && RecordList.SelectedItems.Count > 0;

        if (DeleteItemsButton is not null)
            DeleteItemsButton.IsEnabled = hasSelection;
        if (CopyItemsButton is not null)
            CopyItemsButton.IsEnabled = hasSelection && (DataContext is EditorViewModel m && m.CanCopyInSection);
    }

    private void ToggleList_Click(object sender, RoutedEventArgs e)
    {
        RecordList.FontSize = RecordList.FontSize == 15 ? 12 : 15;
    }
}