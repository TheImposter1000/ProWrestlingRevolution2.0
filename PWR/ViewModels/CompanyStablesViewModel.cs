using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows.Input;
using System.Windows.Media.Imaging;
using Microsoft.Win32;
using PWR.Database;
using PWR.Editor;
using PWR.Services;
using PWR.Views;

namespace PWR.ViewModels;

public sealed record CompanyStableListItem(
    CompanyRecordRow Record,
    string Name,
    string StableType,
    string Disposition,
    string Status,
    string MemberCount);

public sealed record CompanyStableMemberSlot(
    int SlotNumber,
    CompanyEditableField Member,
    CompanyEditableField Role);

/// <summary>
/// Dedicated ViewModel for Company Stables (tblStable) — Selection screen + Editor screen.
/// Supports both Company Editor mode and Solo Database Editor mode, plus Suggest Name.
/// </summary>
public sealed class CompanyStablesViewModel : ViewModelBase
{
    private readonly string _databasePath;
    private readonly CompanyRecordsDatabaseService _database;
    private object _companyUid;
    private readonly Action _back;
    private CompanyRecordData _data;
    private IReadOnlyList<CompanyStableListItem> _allItems = [];
    private IReadOnlyList<CompanyStableListItem> _filteredItems = [];
    private CompanyStableListItem? _selectedItem;
    private string _searchText = "";
    private bool _editorOpen;
    private bool _soloMode;
    private int _selectedCompanyUid;
    private bool _companyChanged;
    private bool _available;
    private string _status = "";
    private IReadOnlyList<CompanyEditableField> _allFields = [];
    private IReadOnlyList<CompanyRecordPanel> _panels = [];
    private IReadOnlyList<CompanyStableMemberSlot> _stableMembers = [];
    private CompanyEditableField? _logoField;
    private CompanyEditableField? _backdropField;
    private BitmapSource? _logoImage;
    private BitmapSource? _backdropImage;

    public string CompanyDisplayName => _selectedCompanyUid == 0 ? "Independent" : _data.CompanyDisplayName;
    public string NavigationButtonLabel => "COMPANY SECTIONS";
    public Action<string>? NavigateSection { get; set; }
    public IReadOnlyList<WorkerEditorNavigationItem> Navigation { get; }

    public bool EditorOpen { get => _editorOpen; private set => Set(ref _editorOpen, value); }
    public bool IsSoloMode => _soloMode;
    public IReadOnlyList<WorkerOption> CompanyOptions =>
        [new WorkerOption(0, "None (Independent)"), .. (_data.Companies ?? []).Where(c => c.Code > 0)];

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
        }
    }

    public bool Available { get => _available; private set => Set(ref _available, value); }
    public string Status { get => _status; private set => Set(ref _status, value); }
    public IReadOnlyList<CompanyStableListItem> FilteredItems { get => _filteredItems; private set => Set(ref _filteredItems, value); }
    public IReadOnlyList<CompanyRecordPanel> Panels { get => _panels; private set => Set(ref _panels, value); }
    public IReadOnlyList<CompanyStableMemberSlot> StableMembers { get => _stableMembers; private set => Set(ref _stableMembers, value); }
    public BitmapSource? LogoImage { get => _logoImage; private set => Set(ref _logoImage, value); }
    public BitmapSource? BackdropImage { get => _backdropImage; private set => Set(ref _backdropImage, value); }
    public bool HasSelection => _selectedItem is not null;
    public bool IsDirty => _companyChanged || _allFields.Any(item => item.IsDirty);

    public string SearchText
    {
        get => _searchText;
        set { if (Set(ref _searchText, value ?? "")) ApplyFilter(); }
    }

    public CompanyStableListItem? SelectedItem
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
    public ICommand BrowseBackdropCommand { get; }
    public ICommand SuggestNameCommand { get; }

    private readonly PicturePack _pictures;

    public CompanyStablesViewModel(string databasePath, object companyUid, Action back)
    {
        _pictures = PicturePack.ForDatabase(databasePath);
        _databasePath = databasePath;
        _database = new CompanyRecordsDatabaseService(databasePath);
        _companyUid = companyUid;
        _selectedCompanyUid = CompanyEditableField.ParseInt(companyUid, 0);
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
        BrowseLogoCommand = new RelayCommand(() => BrowseImage(isBackdrop: false));
        BrowseBackdropCommand = new RelayCommand(() => BrowseImage(isBackdrop: true));
        SuggestNameCommand = new RelayCommand(SuggestName);

        _data = _database.Read("tblStable", multipleRecords: true, _companyUid);
        Reload(null);
    }

    /// <summary>
    /// Opens directly in the Stable Editor from the main Database Editor (skipping the selection screen).
    /// Pass null to add a new Stable, or a Stable UID to edit an existing one.
    /// </summary>
    public void OpenSolo(object? recordKey)
    {
        _soloMode = true;
        _companyChanged = false;
        OnPropertyChanged(nameof(IsSoloMode));
        OnPropertyChanged(nameof(CompanyOptions));

        if (recordKey is null)
        {
            StartNew();
            return;
        }

        var match = _allItems.FirstOrDefault(i =>
            Equals(i.Record.Key, recordKey)
            || string.Equals(Convert.ToString(i.Record.Key, CultureInfo.InvariantCulture),
                             Convert.ToString(recordKey, CultureInfo.InvariantCulture),
                             StringComparison.OrdinalIgnoreCase));
        if (match is not null)
        {
            SelectedItem = match;
            LoadEditor(match.Record);
            EditorOpen = true;
            Status = "";
        }
        else
        {
            StartNew();
        }
    }

    private void SuggestName()
    {
        try
        {
            var nameField = _allFields.FirstOrDefault(f => f.Column.Equals("Name", StringComparison.OrdinalIgnoreCase));
            var dispField = _allFields.FirstOrDefault(f => f.Column.Equals("Disposition", StringComparison.OrdinalIgnoreCase));
            var genderField = _allFields.FirstOrDefault(f => f.Column.Equals("GenderLimit", StringComparison.OrdinalIgnoreCase));

            var suggested = NameSuggestionService.SuggestStableName(
                _databasePath,
                dispField?.SelectedCode,
                genderField?.SelectedCode,
                nameField?.Text);

            if (string.IsNullOrWhiteSpace(suggested))
            {
                PwrMessageBox.ShowMessage("No Stable Names are stored in this database yet. Add entries in the Stable Names section first.", "Suggest Name");
                return;
            }

            if (nameField is not null) nameField.Text = suggested;
        }
        catch (Exception ex)
        {
            PwrMessageBox.ShowError("Unable to suggest a stable name.\n\n" + ex.Message, "Suggest Name");
        }
    }

    private void Reload(object? selectKey)
    {
        _data = _database.Read("tblStable", multipleRecords: true, _companyUid);
        Available = _data.Available;
        Status = _data.Error ?? "";
        OnPropertyChanged(nameof(CompanyOptions));
        OnPropertyChanged(nameof(CompanyDisplayName));

        _allItems = _data.Rows.Select(row =>
        {
            var v = row.Values;
            v.TryGetValue("StableType", out var st);
            v.TryGetValue("Disposition", out var dp);
            v.TryGetValue("Status", out var status);
            var count = Enumerable.Range(1, 18).Count(i =>
                v.TryGetValue($"Member{i}", out var m) && CompanyEditableField.ParseInt(m, 0) > 0);
            return new CompanyStableListItem(
                row,
                row.DisplayName,
                DatabaseClassificationCatalog.CompanyRecords.LabelFor(DatabaseClassificationCatalog.CompanyRecords.StableType, CompanyEditableField.ParseInt(st, 1)),
                DatabaseClassificationCatalog.CompanyRecords.LabelFor(DatabaseClassificationCatalog.CompanyRecords.StableDisposition, CompanyEditableField.ParseInt(dp, 0)),
                DatabaseClassificationCatalog.CompanyRecords.LabelFor(DatabaseClassificationCatalog.CompanyRecords.StableStatus, CompanyEditableField.ParseInt(status, 1)),
                $"{count} Members");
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
            i.Name.Contains(term, StringComparison.OrdinalIgnoreCase)
            || i.StableType.Contains(term, StringComparison.OrdinalIgnoreCase)
            || i.Disposition.Contains(term, StringComparison.OrdinalIgnoreCase)).ToArray();
    }

    private void StartNew()
    {
        if (!Available) return;
        SelectedItem = null;
        LoadEditor(null);
        EditorOpen = true;
        Status = $"Creating new Stable for {CompanyDisplayName}.";
    }

    private void OpenSelected()
    {
        if (!Available || SelectedItem is null) return;
        LoadEditor(SelectedItem.Record);
        EditorOpen = true;
        Status = "";
    }

    private void LoadEditor(CompanyRecordRow? row)
    {
        var values = row?.Values ?? new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
        var fields = new List<CompanyEditableField>();

        if (_soloMode && values.TryGetValue("FedUID", out var fedVal))
        {
            _selectedCompanyUid = CompanyEditableField.ParseInt(fedVal, _selectedCompanyUid);
            _companyUid = _selectedCompanyUid;
            OnPropertyChanged(nameof(SelectedCompanyUid));
            OnPropertyChanged(nameof(CompanyDisplayName));
        }
        _companyChanged = false;

        CompanyEditableField Make(string col, string label, CompanyFieldKind kind,
            IReadOnlyList<WorkerOption>? opts = null, int defaultCode = 0)
        {
            values.TryGetValue(col, out var raw);
            var item = new CompanyEditableField(col, label, kind, raw, opts, defaultCode);
            fields.Add(item);
            return item;
        }

        _logoField = Make("Logo", "Logo", CompanyFieldKind.Text);
        _backdropField = Make("Backdrop", "Backdrop", CompanyFieldKind.Text);

        var banner = new CompanyRecordPanel("STABLE OVERVIEW",
        [
            Make("Name", "Stable Name", CompanyFieldKind.Text),
            Make("Status", "Status", CompanyFieldKind.CodedSelection, DatabaseClassificationCatalog.CompanyRecords.StableStatus, 1),
            Make("StableType", "Stable Type", CompanyFieldKind.CodedSelection, DatabaseClassificationCatalog.CompanyRecords.StableType, 1),
            Make("Disposition", "Disposition", CompanyFieldKind.CodedSelection, DatabaseClassificationCatalog.CompanyRecords.StableDisposition, 0),
            Make("GenderLimit", "Gender Limit", CompanyFieldKind.CodedSelection, DatabaseClassificationCatalog.CompanyRecords.GenderLimit, 0),
            Make("Description", "Description", CompanyFieldKind.MultilineText)
        ]);

        var left = new CompanyRecordPanel("TIMELINE & RULES",
        [
            Make("Formed", "Formed", CompanyFieldKind.Date),
            Make("Disbanded", "Disbanded", CompanyFieldKind.Date),
            Make("Reformed", "Reformed", CompanyFieldKind.Date),
            Make("MinMembers", "Min Members", CompanyFieldKind.Number, defaultCode: 3),
            Make("MaxMembers", "Max Members", CompanyFieldKind.Number, defaultCode: 10),
            Make("MustInvolve", "Must Involve", CompanyFieldKind.CodedSelection, _data.Workers, 0),
            Make("Important", "Important Stable", CompanyFieldKind.Boolean),
            Make("NoNewMembers", "No New Members", CompanyFieldKind.Boolean)
        ]);

        StableMembers = Enumerable.Range(1, 18).Select(i => new CompanyStableMemberSlot(
            i,
            Make($"Member{i}", $"Member {i}", CompanyFieldKind.CodedSelection, _data.Workers, 0),
            Make($"MemberRole{i}", $"Role {i}", CompanyFieldKind.CodedSelection, DatabaseClassificationCatalog.CompanyRecords.StableMemberRole, 0)
        )).ToArray();

        _allFields = fields;
        Panels = [banner, left];
        LogoImage = CompanyEditableField.TryLoadPicture(_pictures, _logoField.Text, "Stables", "Logos", "Banners");
        BackdropImage = CompanyEditableField.TryLoadPicture(_pictures, _backdropField.Text, "Stable_Backdrops", "Banners", "Stables", "Logos");
    }

    private void BrowseImage(bool isBackdrop)
    {
        var target = isBackdrop ? _backdropField : _logoField;
        if (target is null) return;
        var folder = _pictures.BrowseDirectory(isBackdrop ? "Stable_Backdrops" : "Stables");
        var dialog = new OpenFileDialog
        {
            Title = isBackdrop ? "Select Stable Backdrop" : "Select Stable Logo",
            Filter = "Pictures (*.png;*.jpg;*.jpeg;*.gif)|*.png;*.jpg;*.jpeg;*.gif",
            InitialDirectory = Directory.Exists(folder) ? folder : Environment.GetFolderPath(Environment.SpecialFolder.MyPictures),
            CheckFileExists = true
        };
        if (dialog.ShowDialog() != true) return;
        if (!_pictures.TryImport(dialog.FileName, isBackdrop ? "Stable_Backdrops" : "Stables", out var name)) return;
        target.Text = name;
        LogoImage = CompanyEditableField.TryLoadPicture(_pictures, _logoField?.Text, "Stables", "Logos", "Banners");
        BackdropImage = CompanyEditableField.TryLoadPicture(_pictures, _backdropField?.Text, "Stable_Backdrops", "Banners", "Stables", "Logos");
        Status = "Image selected. Click Save to store it.";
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
                payload["FedUID"] = _selectedCompanyUid;

            var key = _database.Save("tblStable", multipleRecords: true, _companyUid, SelectedItem?.Record.Key, payload);
            foreach (var item in _allFields) item.MarkClean();
            _companyChanged = false;
            Reload(key);
            Status = $"Saved Stable for {CompanyDisplayName}.";

            if (_soloMode)
                _back();
        }
        catch (Exception ex)
        {
            Status = "Save failed: " + ex.Message;
            PwrMessageBox.ShowError(Status, "Company Editor");
        }
    }

    private void DeleteSelected()
    {
        if (!Available || SelectedItem?.Record.Key is null) return;
        if (!PwrMessageBox.Confirm($"Delete stable '{SelectedItem.Name}'?", "Company Editor")) return;
        try
        {
            _database.Delete("tblStable", SelectedItem.Record.Key);
            SelectedItem = null;
            Reload(null);
            Status = "Stable deleted.";
        }
        catch (Exception ex)
        {
            Status = "Delete failed: " + ex.Message;
            PwrMessageBox.ShowError(Status, "Company Editor");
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
        if (key.Equals("stables", StringComparison.OrdinalIgnoreCase)) return;
        if (EditorOpen && !ConfirmDiscard()) return;
        NavigateSection?.Invoke(key);
    }

    private void GoBack()
    {
        if (_soloMode)
        {
            if (!ConfirmDiscard()) return;
            _back();
            return;
        }
        if (EditorOpen) { ReturnToSelection(); return; }
        _back();
    }

    private bool ConfirmDiscard() =>
        !IsDirty || PwrMessageBox.Confirm("You have unsaved Stable changes. Leave without saving?", "Company Editor");
}