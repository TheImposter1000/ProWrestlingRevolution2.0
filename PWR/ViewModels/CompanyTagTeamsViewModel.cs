using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using PWR.Database;
using PWR.Editor;
using PWR.Services;
using PWR.Views;

namespace PWR.ViewModels;

public sealed record CompanyTagTeamListItem(
    CompanyRecordRow Record,
    string TeamName,
    string Partner1,
    string Partner2,
    string TeamType);

/// <summary>
/// Dedicated ViewModel for Company Tag Teams (tblTagTeam) — Selection screen + Editor screen.
/// Supports both Company Editor mode and Solo Database Editor mode (including Independent teams).
/// </summary>
public sealed class CompanyTagTeamsViewModel : ViewModelBase
{
    private readonly string _databasePath;
    private readonly CompanyRecordsDatabaseService _database;
    private object _companyUid;
    private readonly Action _back;
    private CompanyRecordData _data;
    private IReadOnlyList<CompanyTagTeamListItem> _allItems = [];
    private IReadOnlyList<CompanyTagTeamListItem> _filteredItems = [];
    private CompanyTagTeamListItem? _selectedItem;
    private string _searchText = "";
    private bool _editorOpen;
    private bool _soloMode;
    private int _selectedCompanyUid;
    private bool _companyChanged;
    private bool _available;
    private string _status = "";
    private IReadOnlyList<CompanyEditableField> _allFields = [];
    private IReadOnlyList<CompanyRecordPanel> _panels = [];

    public string CompanyDisplayName => _selectedCompanyUid <= 0 ? "Independent" : _data.CompanyDisplayName;
    public string NavigationButtonLabel => "COMPANY SECTIONS";
    public Action<string>? NavigateSection { get; set; }
    public IReadOnlyList<WorkerEditorNavigationItem> Navigation { get; }

    public bool EditorOpen { get => _editorOpen; private set => Set(ref _editorOpen, value); }
    public bool IsSoloMode => _soloMode;

    public IReadOnlyList<WorkerOption> CompanyOptions =>
        new[] { new WorkerOption(0, "None (Independent)") }
            .Concat((_data.Companies ?? []).Where(c => c.Code > 0))
            .ToArray();

    public int SelectedCompanyUid
    {
        get => _selectedCompanyUid;
        set
        {
            if (!Set(ref _selectedCompanyUid, value) || value < 0) return;
            if (!_soloMode) return;
            _companyUid = value;
            _companyChanged = true;
            OnPropertyChanged(nameof(CompanyDisplayName));
            var label = CompanyOptions.FirstOrDefault(c => c.Code == value)?.Label ?? "Independent";
            Status = $"Assigned to {label}. Click Save Tag Team to commit.";
        }
    }

    public bool Available { get => _available; private set => Set(ref _available, value); }
    public string Status { get => _status; private set => Set(ref _status, value); }
    public IReadOnlyList<CompanyTagTeamListItem> FilteredItems { get => _filteredItems; private set => Set(ref _filteredItems, value); }
    public IReadOnlyList<CompanyRecordPanel> Panels { get => _panels; private set => Set(ref _panels, value); }
    public bool HasSelection => _selectedItem is not null;
    public bool IsDirty => _companyChanged || _allFields.Any(item => item.IsDirty);

    public string SearchText
    {
        get => _searchText;
        set { if (Set(ref _searchText, value ?? "")) ApplyFilter(); }
    }

    public CompanyTagTeamListItem? SelectedItem
    {
        get => _selectedItem;
        set { if (Set(ref _selectedItem, value)) OnPropertyChanged(nameof(HasSelection)); }
    }

    public ICommand NewCommand { get; }
    public ICommand EditCommand { get; }
    public ICommand DeleteCommand { get; }
    public ICommand SelectionCommand { get; }
    public ICommand SaveCommand { get; }
    public ICommand BackCommand { get; }
    public ICommand SuggestNameCommand { get; }

    public CompanyTagTeamsViewModel(string databasePath, object companyUid, Action back)
    {
        _databasePath = databasePath;
        _database = new CompanyRecordsDatabaseService(databasePath);
        _companyUid = companyUid;
        _selectedCompanyUid = Convert.ToInt32(companyUid, CultureInfo.InvariantCulture);
        _back = back;

        Navigation = CompanySectionCatalog.Sections
            .Select(s => new WorkerEditorNavigationItem(s.Key, s.Label, new RelayCommand(() => NavigateTo(s.Key))))
            .ToArray();

        NewCommand = new RelayCommand(StartNew);
        EditCommand = new RelayCommand(OpenSelected);
        DeleteCommand = new RelayCommand(DeleteSelected);
        SelectionCommand = new RelayCommand(ReturnToSelection);
        SaveCommand = new RelayCommand(Save);
        BackCommand = new RelayCommand(GoBack);
        SuggestNameCommand = new RelayCommand(SuggestName);

        _data = _database.Read("tblTagTeam", multipleRecords: true, _companyUid);
        Reload(null);
    }

    private void Reload(object? selectKey)
    {
        _data = _database.Read("tblTagTeam", multipleRecords: true, _companyUid);
        Available = _data.Available;
        Status = _data.Error ?? "";
        OnPropertyChanged(nameof(CompanyDisplayName));
        OnPropertyChanged(nameof(CompanyOptions));

        _allItems = _data.Rows.Select(row =>
        {
            var v = row.Values;
            v.TryGetValue("Partner1", out var p1);
            v.TryGetValue("Partner2", out var p2);
            v.TryGetValue("TeamType", out var tt);
            return new CompanyTagTeamListItem(
                row,
                row.DisplayName,
                DatabaseClassificationCatalog.CompanyRecords.LabelFor(_data.Workers, CompanyEditableField.ParseInt(p1, 0)),
                DatabaseClassificationCatalog.CompanyRecords.LabelFor(_data.Workers, CompanyEditableField.ParseInt(p2, 0)),
                DatabaseClassificationCatalog.CompanyRecords.LabelFor(DatabaseClassificationCatalog.CompanyRecords.TeamType, CompanyEditableField.ParseInt(tt, 2)));
        }).ToArray();

        ApplyFilter();
        if (selectKey is not null)
            SelectedItem = _filteredItems.FirstOrDefault(i => Equals(i.Record.Key, selectKey))
                ?? _allItems.FirstOrDefault(i => Equals(i.Record.Key, selectKey));
        else if (SelectedItem is null && _filteredItems.Count > 0)
            SelectedItem = _filteredItems[0];
    }

    private void ApplyFilter()
    {
        if (string.IsNullOrWhiteSpace(_searchText)) { FilteredItems = _allItems; return; }
        var term = _searchText.Trim();
        FilteredItems = _allItems.Where(i =>
            i.TeamName.Contains(term, StringComparison.OrdinalIgnoreCase)
            || i.Partner1.Contains(term, StringComparison.OrdinalIgnoreCase)
            || i.Partner2.Contains(term, StringComparison.OrdinalIgnoreCase)).ToArray();
    }

    private void StartNew()
    {
        if (!Available) return;
        SelectedItem = null;
        _companyChanged = false;
        LoadEditor(null);
        EditorOpen = true;
        Status = $"Creating new Tag Team ({CompanyDisplayName}).";
    }

    private void OpenSelected()
    {
        if (!Available || SelectedItem is null) return;
        _companyChanged = false;
        LoadEditor(SelectedItem.Record);
        EditorOpen = true;
        Status = "";
    }

    private void LoadEditor(CompanyRecordRow? row)
    {
        var values = row?.Values ?? new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
        var fields = new List<CompanyEditableField>();

        CompanyEditableField Make(string col, string label, CompanyFieldKind kind,
            IReadOnlyList<WorkerOption>? opts = null, int defaultCode = 0)
        {
            values.TryGetValue(col, out var raw);
            var item = new CompanyEditableField(col, label, kind, raw, opts, defaultCode);
            fields.Add(item);
            return item;
        }

        var topLeft = new CompanyRecordPanel("TAG TEAM IDENTITY & PARTNERS",
        [
            Make("RecordName", "Record Name", CompanyFieldKind.Text),
            Make("TeamName", "Team Name", CompanyFieldKind.Text),
            Make("Partner1", "Partner 1", CompanyFieldKind.CodedSelection, _data.Workers, 0),
            Make("Partner2", "Partner 2", CompanyFieldKind.CodedSelection, _data.Workers, 0),
            Make("Manager", "Manager", CompanyFieldKind.CodedSelection, _data.Workers, 0),
            Make("TeamType", "Team Type", CompanyFieldKind.CodedSelection, DatabaseClassificationCatalog.CompanyRecords.TeamType, 2)
        ]);

        var topRight = new CompanyRecordPanel("TIMELINE",
        [
            Make("Formed", "Formed", CompanyFieldKind.Date),
            Make("Disbanded", "Disbanded", CompanyFieldKind.Date),
            Make("Reformed", "Reformed", CompanyFieldKind.Date)
        ]);

        var bottomLeft = new CompanyRecordPanel("TAG TEAM FINISHER",
        [
            Make("Finisher", "Finisher Name", CompanyFieldKind.Text),
            Make("FinisherDescription", "Finisher Description", CompanyFieldKind.MultilineText)
        ]);

        var bottomRight = new CompanyRecordPanel("BIOGRAPHY",
        [
            Make("Biography", "Biography", CompanyFieldKind.MultilineText)
        ]);

        _allFields = fields;
        Panels = [topLeft, topRight, bottomLeft, bottomRight];
    }

    private void SuggestName()
    {
        if (!Available || _allFields.Count == 0) return;
        try
        {
            var teamNameField = _allFields.FirstOrDefault(f => f.Column.Equals("TeamName", StringComparison.OrdinalIgnoreCase));
            var recordNameField = _allFields.FirstOrDefault(f => f.Column.Equals("RecordName", StringComparison.OrdinalIgnoreCase));
            if (teamNameField is null) return;

            var suggested = NameSuggestionService.SuggestTagTeamName(
                _databasePath,
                genderLimitCode: null,
                currentName: teamNameField.Text);

            if (string.IsNullOrWhiteSpace(suggested))
            {
                PwrMessageBox.ShowMessage("No matching tag team names were found in tblGenerateTeam.", "Suggest Name");
                return;
            }

            teamNameField.Text = suggested;
            if (recordNameField is not null && string.IsNullOrWhiteSpace(recordNameField.Text))
                recordNameField.Text = suggested;

            Status = $"Suggested tag team name: {suggested}";
        }
        catch (Exception ex)
        {
            Status = "Suggest failed: " + ex.Message;
            PwrMessageBox.ShowError(Status, "Suggest Name");
        }
    }

    private void Save()
    {
        if (!Available) return;
        try
        {
            var payload = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
            foreach (var item in _allFields)
                payload[item.Column] = item.ToDatabaseValue();

            if (_soloMode)
                payload["FedUID"] = _companyUid;

            var key = _database.Save("tblTagTeam", multipleRecords: true, _companyUid, SelectedItem?.Record.Key, payload);
            foreach (var item in _allFields) item.MarkClean();
            _companyChanged = false;
            Reload(key);
            Status = $"Saved Tag Team ({CompanyDisplayName}).";
        }
        catch (Exception ex)
        {
            Status = "Save failed: " + ex.Message;
            PwrMessageBox.ShowError(Status, "Tag Teams");
        }
    }

    private void DeleteSelected()
    {
        if (!Available || SelectedItem?.Record.Key is null) return;
        if (!PwrMessageBox.Confirm($"Delete tag team '{SelectedItem.TeamName}'?", "Tag Teams")) return;
        try
        {
            _database.Delete("tblTagTeam", SelectedItem.Record.Key);
            SelectedItem = null;
            Reload(null);
            Status = "Tag Team deleted.";
        }
        catch (Exception ex)
        {
            Status = "Delete failed: " + ex.Message;
            PwrMessageBox.ShowError(Status, "Tag Teams");
        }
    }

    public void OpenSolo(object? recordKey)
    {
        _soloMode = true;
        OnPropertyChanged(nameof(IsSoloMode));
        OnPropertyChanged(nameof(CompanyOptions));
        OnPropertyChanged(nameof(SelectedCompanyUid));

        if (recordKey is null)
        {
            StartNew();
            return;
        }
        var target = Convert.ToString(recordKey, CultureInfo.InvariantCulture);
        var match = _allItems.FirstOrDefault(i =>
            Equals(i.Record.Key, recordKey) ||
            string.Equals(Convert.ToString(i.Record.Key, CultureInfo.InvariantCulture), target, StringComparison.OrdinalIgnoreCase));
        if (match is not null)
        {
            SelectedItem = match;
            OpenSelected();
        }
        else
        {
            StartNew();
        }
    }

    private void ReturnToSelection()
    {
        if (!ConfirmDiscard()) return;
        if (_soloMode) { _back(); return; }
        EditorOpen = false;
        Reload(SelectedItem?.Record.Key);
    }

    private void NavigateTo(string key)
    {
        if (key.Equals("tagteams", StringComparison.OrdinalIgnoreCase)) return;
        if (EditorOpen && !ConfirmDiscard()) return;
        NavigateSection?.Invoke(key);
    }

    private void GoBack()
    {
        if (EditorOpen) { ReturnToSelection(); return; }
        _back();
    }

    private bool ConfirmDiscard() =>
        !IsDirty || PwrMessageBox.Confirm("You have unsaved Tag Team changes. Leave without saving?", "Tag Teams");
}