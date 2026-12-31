using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media.Imaging;
using Microsoft.Win32;
using PWR.Database;
using PWR.Editor;
using PWR.Services;
using PWR.Views;

namespace PWR.ViewModels;

public sealed record CompanyTVShowListItem(
    CompanyRecordRow Record,
    string Name,
    string ShowType,
    string HeldOn,
    string ShownOn,
    string Length);

/// <summary>
/// Dedicated ViewModel for Company TV Shows (tblTVShow) — Selection screen + Editor screen.
/// Supports both Company Editor mode and Solo Database Editor mode.
/// </summary>
public sealed class CompanyTVShowsViewModel : ViewModelBase
{
    private readonly string _databasePath;
    private readonly CompanyRecordsDatabaseService _database;
    private object _companyUid;
    private readonly Action _back;
    private CompanyRecordData _data;
    private IReadOnlyList<CompanyTVShowListItem> _allItems = [];
    private IReadOnlyList<CompanyTVShowListItem> _filteredItems = [];
    private CompanyTVShowListItem? _selectedItem;
    private string _searchText = "";
    private bool _editorOpen;
    private bool _soloMode;
    private int _selectedCompanyUid;
    private bool _companyChanged;
    private bool _available;
    private string _status = "";
    private IReadOnlyList<CompanyEditableField> _allFields = [];
    private IReadOnlyList<CompanyRecordPanel> _panels = [];
    private CompanyEditableField? _logoField;
    private BitmapSource? _logoImage;

    public string CompanyDisplayName => _data.CompanyDisplayName;
    public string NavigationButtonLabel => "COMPANY SECTIONS";
    public Action<string>? NavigateSection { get; set; }
    public IReadOnlyList<WorkerEditorNavigationItem> Navigation { get; }

    public bool EditorOpen { get => _editorOpen; private set => Set(ref _editorOpen, value); }
    public bool IsSoloMode => _soloMode;
    public IReadOnlyList<WorkerOption> CompanyOptions =>
        (_data.Companies ?? []).Where(c => c.Code > 0).ToArray();

    public int SelectedCompanyUid
    {
        get => _selectedCompanyUid;
        set
        {
            if (!Set(ref _selectedCompanyUid, value) || value <= 0) return;
            if (!_soloMode) return;
            _companyUid = value;
            _companyChanged = true;
            RefreshCompanyScopedLookups();
        }
    }

    public bool Available { get => _available; private set => Set(ref _available, value); }
    public string Status { get => _status; private set => Set(ref _status, value); }
    public IReadOnlyList<CompanyTVShowListItem> FilteredItems { get => _filteredItems; private set => Set(ref _filteredItems, value); }
    public IReadOnlyList<CompanyRecordPanel> Panels { get => _panels; private set => Set(ref _panels, value); }
    public BitmapSource? LogoImage { get => _logoImage; private set => Set(ref _logoImage, value); }
    public bool HasSelection => _selectedItem is not null;
    public bool IsDirty => _companyChanged || _allFields.Any(item => item.IsDirty);

    public string SearchText
    {
        get => _searchText;
        set { if (Set(ref _searchText, value ?? "")) ApplyFilter(); }
    }

    public CompanyTVShowListItem? SelectedItem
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
    public ICommand BrowseLogoCommand { get; }
    public ICommand SuggestNameCommand { get; }

    private readonly PicturePack _pictures;

    public CompanyTVShowsViewModel(string databasePath, object companyUid, Action back)
    {
        _pictures = PicturePack.ForDatabase(databasePath);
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
        BrowseLogoCommand = new RelayCommand(BrowseLogo);
        SuggestNameCommand = new RelayCommand(SuggestName);

        _data = _database.Read("tblTVShow", multipleRecords: true, _companyUid);
        Reload(null);
    }

    private void Reload(object? selectKey)
    {
        _data = _database.Read("tblTVShow", multipleRecords: true, _companyUid);
        Available = _data.Available;
        Status = _data.Error ?? "";
        OnPropertyChanged(nameof(CompanyDisplayName));
        OnPropertyChanged(nameof(CompanyOptions));

        _allItems = _data.Rows.Select(row =>
        {
            var v = row.Values;
            v.TryGetValue("ShowType", out var st);
            v.TryGetValue("HeldOn", out var ho);
            v.TryGetValue("ShownOn", out var so);
            v.TryGetValue("Length", out var len);
            return new CompanyTVShowListItem(
                row,
                row.DisplayName,
                DatabaseClassificationCatalog.CompanyRecords.LabelFor(DatabaseClassificationCatalog.CompanyRecords.TVShowType, CompanyEditableField.ParseInt(st, 1)),
                DatabaseClassificationCatalog.CompanyRecords.LabelFor(DatabaseClassificationCatalog.CompanyRecords.DayOfWeekOptions, CompanyEditableField.ParseInt(ho, 1)),
                DatabaseClassificationCatalog.CompanyRecords.LabelFor(DatabaseClassificationCatalog.CompanyRecords.DayOfWeekOptions, CompanyEditableField.ParseInt(so, 1)),
                DatabaseClassificationCatalog.CompanyRecords.LabelFor(DatabaseClassificationCatalog.CompanyRecords.TVLength, CompanyEditableField.ParseInt(len, 120)));
        }).ToArray();

        ApplyFilter();
        if (selectKey is not null)
            SelectedItem = _filteredItems.FirstOrDefault(i => Equals(i.Record.Key, selectKey))
                ?? _allItems.FirstOrDefault(i => Equals(i.Record.Key, selectKey));
        else if (SelectedItem is null && _filteredItems.Count > 0)
            SelectedItem = _filteredItems[0];
    }

    private void RefreshCompanyScopedLookups()
    {
        if (!_editorOpen || _allFields.Count == 0) return;

        var snapshot = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
        foreach (var item in _allFields)
            snapshot[item.Column] = item.ToDatabaseValue();

        _data = _database.Read("tblTVShow", multipleRecords: true, _companyUid);
        OnPropertyChanged(nameof(CompanyDisplayName));
        OnPropertyChanged(nameof(CompanyOptions));

        var syntheticRow = new CompanyRecordRow(SelectedItem?.Record.Key, snapshot, "", "");
        LoadEditor(syntheticRow);
        Status = $"Assigned to {CompanyDisplayName}. Click Save TV Show to commit.";
    }

    private void ApplyFilter()
    {
        if (string.IsNullOrWhiteSpace(_searchText)) { FilteredItems = _allItems; return; }
        var term = _searchText.Trim();
        FilteredItems = _allItems.Where(i =>
            i.Name.Contains(term, StringComparison.OrdinalIgnoreCase)
            || i.ShowType.Contains(term, StringComparison.OrdinalIgnoreCase)
            || i.HeldOn.Contains(term, StringComparison.OrdinalIgnoreCase)).ToArray();
    }

    private void StartNew()
    {
        if (!Available) return;
        SelectedItem = null;
        _companyChanged = false;
        LoadEditor(null);
        EditorOpen = true;
        Status = $"Creating new TV Show for {CompanyDisplayName}.";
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

        _logoField = Make("Logo", "Logo", CompanyFieldKind.Text);

        var banner = new CompanyRecordPanel("TV SHOW OVERVIEW",
        [
            Make("Name", "Show Name", CompanyFieldKind.Text),
            Make("Brand", "Brand", CompanyFieldKind.CodedSelection, _data.Brands, 0),
            Make("ShowType", "Show Type", CompanyFieldKind.CodedSelection, DatabaseClassificationCatalog.CompanyRecords.TVShowType, 1),
            Make("Prestige", "Prestige (0–100)", CompanyFieldKind.Number),
            Make("Dormant", "Dormant", CompanyFieldKind.Boolean)
        ]);

        var left = new CompanyRecordPanel("BROADCAST & EPISODE SCHEDULE",
        [
            Make("Length", "Show Length", CompanyFieldKind.CodedSelection, DatabaseClassificationCatalog.CompanyRecords.TVLength, 120),
            Make("HeldOn", "Held On", CompanyFieldKind.CodedSelection, DatabaseClassificationCatalog.CompanyRecords.DayOfWeekOptions, 1),
            Make("ShownOn", "Shown On", CompanyFieldKind.CodedSelection, DatabaseClassificationCatalog.CompanyRecords.DayOfWeekOptions, 1),
            Make("TapeSchedule", "Tape Schedule", CompanyFieldKind.CodedSelection, DatabaseClassificationCatalog.CompanyRecords.TapeSchedule, 1),
            Make("Numbering", "Numbering", CompanyFieldKind.CodedSelection, DatabaseClassificationCatalog.CompanyRecords.TVNumbering, 0),
            Make("NextSeasonNumber", "Next Season #", CompanyFieldKind.Number, defaultCode: 1),
            Make("NextEpisodeNumber", "Next Episode #", CompanyFieldKind.Number, defaultCode: 1)
        ]);

        var rightTop = new CompanyRecordPanel("LOCATION & HOLIDAYS",
        [
            Make("FixVenue", "Fixed Venue", CompanyFieldKind.CodedSelection, _data.Venues, 0),
            Make("FixAreaRegion", "Fixed Area / Region", CompanyFieldKind.CodedSelection, DatabaseClassificationCatalog.CompanyRecords.Regions, 0),
            Make("AvoidHolidays", "Avoid Holidays", CompanyFieldKind.CodedSelection, DatabaseClassificationCatalog.CompanyRecords.AvoidHolidays, 0)
        ]);

        var rightBottom = new CompanyRecordPanel("COMMENTARY TEAM",
        [
            Make("CommentaryTeam1", "Announcer 1", CompanyFieldKind.CodedSelection, _data.Workers, 0),
            Make("CommentaryTeam2", "Announcer 2", CompanyFieldKind.CodedSelection, _data.Workers, 0),
            Make("CommentaryTeam3", "Announcer 3", CompanyFieldKind.CodedSelection, _data.Workers, 0)
        ]);

        _allFields = fields;
        Panels = [banner, left, rightTop, rightBottom];
        LogoImage = CompanyEditableField.TryLoadPicture(_pictures, _logoField.Text, "TV", "Events", "Logos");
    }

    private void SuggestName()
    {
        if (!Available || _allFields.Count == 0) return;
        try
        {
            var nameField = _allFields.FirstOrDefault(f => f.Column.Equals("Name", StringComparison.OrdinalIgnoreCase));
            if (nameField is null) return;

            var suggested = NameSuggestionService.SuggestShowName(
                _databasePath,
                forEvent: false,
                forTV: true,
                currentName: nameField.Text);

            if (string.IsNullOrWhiteSpace(suggested))
            {
                PwrMessageBox.ShowMessage("No matching TV show names were found in tblGenerateShow.", "Suggest Name");
                return;
            }

            nameField.Text = suggested;
            Status = $"Suggested TV show name: {suggested}";
        }
        catch (Exception ex)
        {
            Status = "Suggest failed: " + ex.Message;
            PwrMessageBox.ShowError(Status, "Suggest Name");
        }
    }

    private void BrowseLogo()
    {
        if (_logoField is null) return;
        var folder = _pictures.BrowseDirectory("TV");
        var dialog = new OpenFileDialog
        {
            Title = "Select TV Show Logo",
            Filter = "Pictures (*.png;*.jpg;*.jpeg;*.gif)|*.png;*.jpg;*.jpeg;*.gif",
            InitialDirectory = Directory.Exists(folder) ? folder : Environment.GetFolderPath(Environment.SpecialFolder.MyPictures),
            CheckFileExists = true
        };
        if (dialog.ShowDialog() != true) return;
        if (!_pictures.TryImport(dialog.FileName, "TV", out var name)) return;
        _logoField.Text = name;
        LogoImage = CompanyEditableField.TryLoadPicture(_pictures, _logoField.Text, "TV", "Events", "Logos");
        Status = "Logo selected. Click Save to store it.";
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

            var key = _database.Save("tblTVShow", multipleRecords: true, _companyUid, SelectedItem?.Record.Key, payload);
            foreach (var item in _allFields) item.MarkClean();
            _companyChanged = false;
            Reload(key);
            Status = $"Saved TV Show for {CompanyDisplayName}.";
        }
        catch (Exception ex)
        {
            Status = "Save failed: " + ex.Message;
            PwrMessageBox.ShowError(Status, "TV Shows");
        }
    }

    private void DeleteSelected()
    {
        if (!Available || SelectedItem?.Record.Key is null) return;
        if (!PwrMessageBox.Confirm($"Delete TV show '{SelectedItem.Name}'?", "TV Shows")) return;
        try
        {
            _database.Delete("tblTVShow", SelectedItem.Record.Key);
            SelectedItem = null;
            Reload(null);
            Status = "TV Show deleted.";
        }
        catch (Exception ex)
        {
            Status = "Delete failed: " + ex.Message;
            PwrMessageBox.ShowError(Status, "TV Shows");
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
        if (key.Equals("tvshows", StringComparison.OrdinalIgnoreCase)) return;
        if (EditorOpen && !ConfirmDiscard()) return;
        NavigateSection?.Invoke(key);
    }

    private void GoBack()
    {
        if (EditorOpen) { ReturnToSelection(); return; }
        _back();
    }

    private bool ConfirmDiscard() =>
        !IsDirty || PwrMessageBox.Confirm("You have unsaved TV Show changes. Leave without saving?", "TV Shows");
}