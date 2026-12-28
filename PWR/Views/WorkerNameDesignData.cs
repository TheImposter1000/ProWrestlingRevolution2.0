using System.Collections.Generic;
using System.Linq;
using System.Windows.Input;
using PWR.Editor;
using PWR.ViewModels;

namespace PWR.Views;

/// <summary>Full worker name editor preview without opening the names table.</summary>
public sealed class WorkerNameDesignData : ViewModelBase
{
    public string ScreenSubtitle => "EDITING WORKER NAME #1";
    public bool IsExistingRecord => true;
    public IReadOnlyList<WorkerNameTypeOption> NameTypeOptions { get; } = DatabaseClassificationCatalog.WorkerName.NameTypeOptions;
    public byte NameType { get; set; } = 1;
    public string RecordName { get; set; } = "Vale";
    public string Name { get; set; } = "Vale";
    public bool MaleFirstName { get; set; }
    public bool MaleSurname { get; set; } = true;
    public bool FemaleFirstName { get; set; }
    public bool FemaleSurname { get; set; } = true;
    public bool SuitableForCelebrities { get; set; } = true;
    public IReadOnlyList<WorkerNameGroupItem> Groups { get; }
    public string SelectedGroupTitle { get; private set; } = "AMERICAN & CANADIAN";
    public string SelectedGroupDescription { get; private set; } = "American, Canadian";
    public string SelectedGroupSummary => $"{Groups.Count(group => group.IsChecked)} / {Groups.Count} SELECTED";
    public string Status => "Designer preview.";
    public ICommand SelectAllGroupsCommand { get; }
    public ICommand ClearAllGroupsCommand { get; }
    public ICommand BackCommand { get; } = new RelayCommand(() => { });
    public ICommand DeleteCommand { get; } = new RelayCommand(() => { });
    public ICommand SaveAndContinueCommand { get; } = new RelayCommand(() => { });
    public ICommand SaveCommand { get; } = new RelayCommand(() => { });

    public WorkerNameDesignData()
    {
        Groups = WorkerNameEditorViewModel.GroupDefinitions.Select(definition =>
        {
            var group = new WorkerNameGroupItem(definition.Column, definition.Label, definition.Nationalities,
                () => OnPropertyChanged(nameof(SelectedGroupSummary)), Inspect);
            group.SetCheckedSilently(definition.Column is "AmericanCanadian" or "English" or "Irish");
            return group;
        }).ToArray();
        SelectAllGroupsCommand = new RelayCommand(() => SetGroups(true));
        ClearAllGroupsCommand = new RelayCommand(() => SetGroups(false));
    }

    private void Inspect(WorkerNameGroupItem item)
    {
        SelectedGroupTitle = item.Label.ToUpperInvariant();
        SelectedGroupDescription = item.NationalitiesInfo;
        OnPropertyChanged(nameof(SelectedGroupTitle));
        OnPropertyChanged(nameof(SelectedGroupDescription));
    }

    private void SetGroups(bool selected)
    {
        foreach (var group in Groups) group.SetCheckedSilently(selected);
        OnPropertyChanged(nameof(SelectedGroupSummary));
    }
}
