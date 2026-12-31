using System;
using System.Collections.Generic;
using System.ComponentModel;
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

public sealed record TitleBeltSelectionItem(
    CompanyRecordRow Row,
    string TitleName,
    string TypeLabel,
    string LevelLabel,
    string PrestigeLabel,
    string StatusLabel);

public sealed class CompanyTitleBeltsViewModel : ViewModelBase
{
    private readonly string _databasePath;
    private readonly CompanyRecordsDatabaseService _database;
    private object _companyUid;
    private int _selectedCompanyUid;
    private bool _companyChanged;
    private readonly Action _back;
    private CompanyRecordData _data;
    private IReadOnlyList<TitleBeltSelectionItem> _filteredItems = [];
    private TitleBeltSelectionItem? _selectedItem;
    private IReadOnlyList<CompanyEditableField> _allFields = [];
    private IReadOnlyList<WorkerOption> _matchLimitOptions = DatabaseClassificationCatalog.CompanyRecords.TitleSinglesMatches;
    private BitmapSource? _beltPicture;
    private bool _available;
    private bool _isEditing;
    private bool _soloMode;
    private object? _editingKey;
    private string _searchText = "";
    private string _status = "";

    // Top Panel: Title Identity
    public CompanyEditableField TitleName { get; private set; } = null!;
    public CompanyEditableField OriginalOwner { get; private set; } = null!;
    public CompanyEditableField Picture { get; private set; } = null!;
    public CompanyEditableField StatusField { get; private set; } = null!;
    public CompanyEditableField TitleType { get; private set; } = null!;
    public CompanyEditableField TitleLevel { get; private set; } = null!;
    public CompanyEditableField TitleFunction { get; private set; } = null!;
    public CompanyEditableField Brand { get; private set; } = null!;
    public CompanyEditableField Prestige { get; private set; } = null!;

    // Bottom-Left: Eligibility & Defence Frequency
    public CompanyEditableField MatchLimit { get; private set; } = null!;
    public CompanyEditableField GenderLimit { get; private set; } = null!;
    public CompanyEditableField DivisionLimit { get; private set; } = null!;
    public CompanyEditableField MinimumWeight { get; private set; } = null!;
    public CompanyEditableField MaximumWeight { get; private set; } = null!;
    public CompanyEditableField FixAreaRegion { get; private set; } = null!;
    public CompanyEditableField EventFrequency { get; private set; } = null!;
    public CompanyEditableField TourFrequency { get; private set; } = null!;
    public CompanyEditableField TVFrequency { get; private set; } = null!;

    // Middle-Top: Current Champions
    public CompanyEditableField Holder1 { get; private set; } = null!;
    public CompanyEditableField Holder2 { get; private set; } = null!;
    public CompanyEditableField Holder3 { get; private set; } = null!;
    public CompanyEditableField ReignBegan { get; private set; } = null!;
    public CompanyEditableField Defences { get; private set; } = null!;

    // Right-Top: Achievement & Competition
    public CompanyEditableField IsAchievement { get; private set; } = null!;
    public CompanyEditableField AnnualCompetition { get; private set; } = null!;
    public CompanyEditableField RetainedAfterVictory { get; private set; } = null!;
    public CompanyEditableField HeldAt { get; private set; } = null!;
    public CompanyEditableField CompetitionFormat { get; private set; } = null!;

    // Middle-Bottom: Profile
    public CompanyEditableField Profile { get; private set; } = null!;

    public Action<string>? NavigateSection { get; set; }
    public Action<int>? OpenLineage { get; set; }

    public string SelectionTitle => "TITLE BELTS";
    public bool Available { get => _available; private set => Set(ref _available, value); }
    public bool IsEditing { get => _isEditing; private set => Set(ref _isEditing, value); }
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
    public string Status { get => _status; private set => Set(ref _status, value); }
    public BitmapSource? BeltPicture { get => _beltPicture; private set => Set(ref _beltPicture, value); }
    public IReadOnlyList<TitleBeltSelectionItem> FilteredItems { get => _filteredItems; private set => Set(ref _filteredItems, value); }
    public IReadOnlyList<WorkerOption> MatchLimitOptions { get => _matchLimitOptions; private set => Set(ref _matchLimitOptions, value); }

    public TitleBeltSelectionItem? SelectedItem
    {
        get => _selectedItem;
        set
        {
            if (Set(ref _selectedItem, value))
                OnPropertyChanged(nameof(HasSelection));
        }
    }

    public string SearchText
    {
        get => _searchText;
        set
        {
            if (Set(ref _searchText, value ?? ""))
                ApplyFilter();
        }
    }

    public int PrestigeValue
    {
        get => Math.Clamp(CompanyEditableField.ParseInt(Prestige?.Text, 50), 0, 100);
        set
        {
            if (Prestige is null) return;
            var clamped = Math.Clamp(value, 0, 100);
            var text = clamped.ToString(CultureInfo.InvariantCulture);
            if (Prestige.Text == text) return;
            Prestige.Text = text;
            OnPropertyChanged(nameof(PrestigeValue));
            OnPropertyChanged(nameof(PrestigeText));
        }
    }

    public string PrestigeText => $"{PrestigeValue}%";

    public bool CanEditHolder2 => TitleType is not null && TitleType.SelectedCode >= 2;
    public bool CanEditHolder3 => TitleType is not null && TitleType.SelectedCode == 3;
    public bool HasSelection => SelectedItem is not null;
    public bool CanDelete => _editingKey is not null;
    public bool CanOpenLineage => _editingKey is not null;
    public bool IsDirty => _companyChanged || _allFields.Any(item => item.IsDirty);

    public ICommand NewCommand { get; }
    public ICommand EditCommand { get; }
    public ICommand DeleteSelectedCommand { get; }
    public ICommand BackToSelectionCommand { get; }
    public ICommand SaveCommand { get; }
    public ICommand DeleteCommand { get; }
    public ICommand BackCommand { get; }
    public ICommand BrowsePictureCommand { get; }
    public ICommand OpenLineageCommand { get; }
    public ICommand SuggestNameCommand { get; }

    private readonly PicturePack _pictures;

    public CompanyTitleBeltsViewModel(string databasePath, object companyUid, Action back)
    {
        _pictures = PicturePack.ForDatabase(databasePath);
        _databasePath = databasePath;
        _database = new CompanyRecordsDatabaseService(databasePath);
        _companyUid = companyUid;
        _selectedCompanyUid = Convert.ToInt32(companyUid, CultureInfo.InvariantCulture);
        _back = back;

        NewCommand = new RelayCommand(AddNew);
        EditCommand = new RelayCommand(EditSelected);
        DeleteSelectedCommand = new RelayCommand(DeleteSelected);
        BackToSelectionCommand = new RelayCommand(ReturnToSelection);
        SaveCommand = new RelayCommand(Save);
        DeleteCommand = new RelayCommand(DeleteCurrent);
        BackCommand = new RelayCommand(GoBack);
        BrowsePictureCommand = new RelayCommand(BrowsePicture);
        OpenLineageCommand = new RelayCommand(LaunchLineage);
        SuggestNameCommand = new RelayCommand(SuggestName);

        _data = _database.Read("tblTitleBelt", multipleRecords: true, _companyUid);
        ReloadSelection();
    }

    private void ReloadSelection(object? selectKey = null)
    {
        Available = _data.Available;
        Status = _data.Error ?? $"{_data.Rows.Count} title belt(s) for {_data.CompanyDisplayName}.";
        ApplyFilter(selectKey);
    }

    private void ApplyFilter(object? preferredKey = null)
    {
        var query = SearchText.Trim();
        var items = _data.Rows
            .Select(BuildSelectionItem)
            .Where(item => string.IsNullOrEmpty(query) ||
                item.TitleName.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                item.TypeLabel.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                item.LevelLabel.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                item.StatusLabel.Contains(query, StringComparison.OrdinalIgnoreCase))
            .ToArray();

        FilteredItems = items;

        if (preferredKey is not null)
        {
            var match = items.FirstOrDefault(i => Equals(i.Row.Key, preferredKey));
            if (match is not null) { SelectedItem = match; return; }
        }

        if (SelectedItem is null || !items.Contains(SelectedItem))
            SelectedItem = items.FirstOrDefault();
    }

    private static TitleBeltSelectionItem BuildSelectionItem(CompanyRecordRow row)
    {
        var typeCode = CompanyEditableField.ParseInt(GetValue(row, "TitleType"), 1);
        var levelCode = CompanyEditableField.ParseInt(GetValue(row, "TitleLevel"), 2);
        var prestige = Math.Clamp(CompanyEditableField.ParseInt(GetValue(row, "Prestige"), 50), 0, 100);
        var statusCode = CompanyEditableField.ParseInt(GetValue(row, "Status"), 1);

        var typeLabel = LookupLabel(DatabaseClassificationCatalog.CompanyRecords.TitleType, typeCode, "Singles");
        var levelLabel = LookupLabel(DatabaseClassificationCatalog.CompanyRecords.TitleLevel, levelCode, "Secondary");
        var statusLabel = LookupLabel(DatabaseClassificationCatalog.CompanyRecords.TitleStatus, statusCode, "Active");

        return new TitleBeltSelectionItem(
            Row: row,
            TitleName: row.DisplayName,
            TypeLabel: typeLabel,
            LevelLabel: levelLabel,
            PrestigeLabel: $"{prestige}%",
            StatusLabel: statusLabel);
    }

    private static object? GetValue(CompanyRecordRow row, string column) =>
        row.Values.TryGetValue(column, out var val) ? val : null;

    private static string LookupLabel(IReadOnlyList<WorkerOption> options, int code, string fallback) =>
        options.FirstOrDefault(o => o.Code == code)?.Label ?? fallback;

    private void AddNew()
    {
        if (!Available) return;
        _editingKey = null;
        _companyChanged = false;
        BuildFields(new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase));
        IsEditing = true;
        Status = $"Adding new Title Belt for {_data.CompanyDisplayName}.";
    }

    private void EditSelected()
    {
        if (SelectedItem is null) return;
        _editingKey = SelectedItem.Row.Key;
        _companyChanged = false;
        BuildFields(SelectedItem.Row.Values);
        IsEditing = true;
        Status = $"Editing {SelectedItem.TitleName}.";
    }

    private void DeleteSelected()
    {
        if (SelectedItem?.Row.Key is null) return;
        if (!PwrMessageBox.Confirm($"Delete '{SelectedItem.TitleName}'?", "Title Belts"))
            return;

        try
        {
            _database.Delete("tblTitleBelt", SelectedItem.Row.Key);
            _data = _database.Read("tblTitleBelt", multipleRecords: true, _companyUid);
            ReloadSelection();
            Status = "Deleted title belt.";
        }
        catch (Exception ex)
        {
            Status = "Delete failed: " + ex.Message;
            PwrMessageBox.ShowError(Status, "Title Belts");
        }
    }

    private void RefreshCompanyScopedLookups()
    {
        if (!_isEditing || _allFields.Count == 0) return;
        var snapshot = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
        foreach (var item in _allFields)
            snapshot[item.Column] = item.ToDatabaseValue();

        _data = _database.Read("tblTitleBelt", multipleRecords: true, _companyUid);
        OnPropertyChanged(nameof(CompanyOptions));
        BuildFields(snapshot);
        Status = $"Assigned to {_data.CompanyDisplayName}. Click Save to commit.";
    }

    private void BuildFields(IReadOnlyDictionary<string, object?> values)
    {
        var fields = new List<CompanyEditableField>();
        CompanyEditableField Make(string col, string label, CompanyFieldKind kind,
            IReadOnlyList<WorkerOption>? opts = null, int defaultCode = 0)
        {
            values.TryGetValue(col, out var raw);
            var item = new CompanyEditableField(col, label, kind, raw, opts, defaultCode);
            fields.Add(item);
            return item;
        }

        var companies = _data.Companies ?? [new WorkerOption(0, "None")];
        var events = _data.Events ?? [new WorkerOption(0, "None")];
        var holders = BuildHolderOptions(_data.Workers);

        // Top Panel
        TitleName = Make("TitleName", "Title Name", CompanyFieldKind.Text);
        OriginalOwner = Make("OriginalOwner", "Original Owner", CompanyFieldKind.CodedSelection, companies, 0);
        Picture = Make("Picture", "Picture", CompanyFieldKind.Text);
        StatusField = Make("Status", "Status", CompanyFieldKind.CodedSelection, DatabaseClassificationCatalog.CompanyRecords.TitleStatus, 1);
        TitleType = Make("TitleType", "Title Type", CompanyFieldKind.CodedSelection, DatabaseClassificationCatalog.CompanyRecords.TitleType, 1);
        TitleLevel = Make("TitleLevel", "Title Level", CompanyFieldKind.CodedSelection, DatabaseClassificationCatalog.CompanyRecords.TitleLevel, 2);
        TitleFunction = Make("TitleFunction", "Title Function", CompanyFieldKind.CodedSelection, DatabaseClassificationCatalog.CompanyRecords.TitleFunction, 1);
        Brand = Make("Brand", "Brand", CompanyFieldKind.CodedSelection, _data.Brands, 0);
        Prestige = Make("Prestige", "Prestige", CompanyFieldKind.Number, defaultCode: 50);

        // Bottom-Left: Eligibility & Defence Frequency
        var initialMatchOptions = DatabaseClassificationCatalog.CompanyRecords.GetTitleMatchLimitOptions(TitleType.SelectedCode);
        MatchLimitOptions = initialMatchOptions;
        MatchLimit = Make("MatchLimit", "Match Limit", CompanyFieldKind.CodedSelection, initialMatchOptions, 0);
        GenderLimit = Make("GenderLimit", "Gender Limit", CompanyFieldKind.CodedSelection, DatabaseClassificationCatalog.CompanyRecords.TitleGenderLimit, 0);
        DivisionLimit = Make("DivisionLimit", "Division Limit", CompanyFieldKind.CodedSelection, DatabaseClassificationCatalog.CompanyRecords.TitleDivisionLimit, 0);
        MinimumWeight = Make("MinimumWeight", "Minimum Weight (lbs)", CompanyFieldKind.Number, defaultCode: 60);
        MaximumWeight = Make("MaximumWeight", "Maximum Weight (lbs)", CompanyFieldKind.Number, defaultCode: 850);
        FixAreaRegion = Make("FixAreaRegion", "Fix Area / Region", CompanyFieldKind.CodedSelection, DatabaseClassificationCatalog.CompanyRecords.Regions, 0);
        EventFrequency = Make("EventFrequency", "Event Frequency", CompanyFieldKind.CodedSelection, DatabaseClassificationCatalog.CompanyRecords.TitleFrequency, 3);
        TourFrequency = Make("TourFrequency", "Tour Frequency", CompanyFieldKind.CodedSelection, DatabaseClassificationCatalog.CompanyRecords.TitleFrequency, 3);
        TVFrequency = Make("TVFrequency", "TV Frequency", CompanyFieldKind.CodedSelection, DatabaseClassificationCatalog.CompanyRecords.TitleFrequency, 3);

        // Middle-Top: Current Champions
        Holder1 = Make("Holder1", "Holder 1", CompanyFieldKind.CodedSelection, holders, 0);
        Holder2 = Make("Holder2", "Holder 2", CompanyFieldKind.CodedSelection, holders, 0);
        Holder3 = Make("Holder3", "Holder 3", CompanyFieldKind.CodedSelection, holders, 0);
        ReignBegan = Make("ReignBegan", "Reign Began", CompanyFieldKind.Date);
        Defences = Make("Defences", "Defences", CompanyFieldKind.Number, defaultCode: 0);

        // Right-Top: Achievement & Competition
        IsAchievement = Make("IsAchievement", "Is Achievement", CompanyFieldKind.Boolean);
        AnnualCompetition = Make("AnnualCompetition", "Annual Competition", CompanyFieldKind.Boolean);
        RetainedAfterVictory = Make("RetainedAfterVictory", "Retained After Victory", CompanyFieldKind.Boolean);
        HeldAt = Make("HeldAt", "Held At", CompanyFieldKind.CodedSelection, events, 0);
        CompetitionFormat = Make("CompetitionFormat", "Competition Format", CompanyFieldKind.CodedSelection, DatabaseClassificationCatalog.CompanyRecords.TitleCompetitionFormat, 1);

        // Middle-Bottom: Profile
        Profile = Make("Profile", "Profile", CompanyFieldKind.MultilineText);

        _allFields = fields;

        Picture.PropertyChanged += OnPictureChanged;
        TitleType.PropertyChanged += OnTitleTypeChanged;

        RefreshPicture();
        NotifyAllFieldProperties();
    }

    private void SuggestName()
    {
        if (!Available || TitleName is null) return;
        try
        {
            var suggested = NameSuggestionService.SuggestTitleName(
                _databasePath,
                titleTypeCode: TitleType?.SelectedCode,
                titleLevelCode: TitleLevel?.SelectedCode,
                companyInitials: null,
                currentName: TitleName.Text);

            if (string.IsNullOrWhiteSpace(suggested))
            {
                PwrMessageBox.ShowMessage("No matching title names were found in tblGenerateTitle.", "Suggest Name");
                return;
            }

            TitleName.Text = suggested;
            Status = $"Suggested title name: {suggested}";
        }
        catch (Exception ex)
        {
            Status = "Suggest failed: " + ex.Message;
            PwrMessageBox.ShowError(Status, "Suggest Name");
        }
    }

    private static IReadOnlyList<WorkerOption> BuildHolderOptions(IReadOnlyList<WorkerOption> workers)
    {
        var list = new List<WorkerOption>(workers.Count + 1) { new(0, "Vacant") };
        foreach (var w in workers)
            if (w.Code != 0) list.Add(w);
        return list;
    }

    private void OnPictureChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(CompanyEditableField.Text))
            RefreshPicture();
    }

    private void OnTitleTypeChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(CompanyEditableField.SelectedCode)) return;
        var opts = DatabaseClassificationCatalog.CompanyRecords.GetTitleMatchLimitOptions(TitleType.SelectedCode);
        MatchLimitOptions = opts;
        if (opts.All(o => o.Code != MatchLimit.SelectedCode))
            MatchLimit.SelectedCode = 0;

        if (TitleType.SelectedCode < 2) Holder2.SelectedCode = 0;
        if (TitleType.SelectedCode < 3) Holder3.SelectedCode = 0;

        OnPropertyChanged(nameof(CanEditHolder2));
        OnPropertyChanged(nameof(CanEditHolder3));
    }

    private void RefreshPicture() =>
        BeltPicture = CompanyEditableField.TryLoadPicture(_pictures, Picture?.Text, "Belts", "Titles", "Logos");

    private void BrowsePicture()
    {
        var initialDir = _pictures.BrowseDirectory("Belts");

        var dialog = new OpenFileDialog
        {
            Title = "Select Title Belt Picture",
            Filter = "Image Files (*.png;*.jpg;*.jpeg;*.gif)|*.png;*.jpg;*.jpeg;*.gif|All Files (*.*)|*.*",
            InitialDirectory = Directory.Exists(initialDir) ? initialDir : ""
        };
        if (dialog.ShowDialog() == true && _pictures.TryImport(dialog.FileName, "Belts", out var name))
            Picture.Text = name;
    }

    private void Save()
    {
        if (!Available) return;
        if (string.IsNullOrWhiteSpace(TitleName.Text))
        {
            PwrMessageBox.ShowWarning("Enter a Title Name before saving.", "Title Belts");
            return;
        }

        try
        {
            var payload = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
            foreach (var item in _allFields)
                payload[item.Column] = item.ToDatabaseValue();

            if (_soloMode) payload["FedUID"] = _companyUid;
            _editingKey = _database.Save("tblTitleBelt", multipleRecords: true, _companyUid, _editingKey, payload);
            _companyChanged = false;
            foreach (var item in _allFields)
                item.MarkClean();

            _data = _database.Read("tblTitleBelt", multipleRecords: true, _companyUid);
            ApplyFilter(_editingKey);
            OnPropertyChanged(nameof(CanDelete));
            OnPropertyChanged(nameof(CanOpenLineage));
            Status = $"Saved '{TitleName.Text}'.";
        }
        catch (Exception ex)
        {
            Status = "Save failed: " + ex.Message;
            PwrMessageBox.ShowError(Status, "Title Belts");
        }
    }

    private void DeleteCurrent()
    {
        if (_editingKey is null) return;
        if (!PwrMessageBox.Confirm($"Delete '{TitleName.Text}'?", "Title Belts"))
            return;

        try
        {
            _database.Delete("tblTitleBelt", _editingKey);
            _editingKey = null;
            _data = _database.Read("tblTitleBelt", multipleRecords: true, _companyUid);
            IsEditing = false;
            ReloadSelection();
            Status = "Deleted title belt.";
        }
        catch (Exception ex)
        {
            Status = "Delete failed: " + ex.Message;
            PwrMessageBox.ShowError(Status, "Title Belts");
        }
    }

    private void LaunchLineage()
    {
        if (_editingKey is null)
        {
            PwrMessageBox.ShowMessage("Save this Title Belt first before editing its Lineage.", "Title Belts");
            return;
        }
        if (!ConfirmDiscard()) return;
        var beltUid = Convert.ToInt32(_editingKey, CultureInfo.InvariantCulture);
        OpenLineage?.Invoke(beltUid);
    }

    public void OpenSolo(object? recordKey)
    {
        _soloMode = true;
        OnPropertyChanged(nameof(IsSoloMode));
        OnPropertyChanged(nameof(CompanyOptions));
        OnPropertyChanged(nameof(SelectedCompanyUid));
        if (recordKey is null)
        {
            AddNew();
            return;
        }
        var target = Convert.ToString(recordKey, CultureInfo.InvariantCulture);
        var match = FilteredItems.FirstOrDefault(i =>
            Equals(i.Row.Key, recordKey) ||
            string.Equals(Convert.ToString(i.Row.Key, CultureInfo.InvariantCulture), target, StringComparison.OrdinalIgnoreCase));
        if (match is not null)
        {
            SelectedItem = match;
            EditSelected();
        }
        else
        {
            AddNew();
        }
    }

    private void ReturnToSelection()
    {
        if (!ConfirmDiscard()) return;
        if (_soloMode) { _back(); return; }
        IsEditing = false;
        ReloadSelection(_editingKey);
    }

    private void GoBack()
    {
        if (IsEditing && !ConfirmDiscard()) return;
        _back();
    }

    private bool ConfirmDiscard() =>
        !IsDirty || PwrMessageBox.Confirm("You have unsaved Title Belt changes. Leave without saving?", "Title Belts");

    private void NotifyAllFieldProperties()
    {
        string[] names =
        [
            nameof(TitleName), nameof(OriginalOwner), nameof(Picture), nameof(StatusField),
            nameof(TitleType), nameof(TitleLevel), nameof(TitleFunction), nameof(Brand), nameof(Prestige),
            nameof(MatchLimit), nameof(GenderLimit), nameof(DivisionLimit), nameof(MinimumWeight),
            nameof(MaximumWeight), nameof(FixAreaRegion), nameof(EventFrequency), nameof(TourFrequency),
            nameof(TVFrequency), nameof(Holder1), nameof(Holder2), nameof(Holder3), nameof(ReignBegan),
            nameof(Defences), nameof(IsAchievement), nameof(AnnualCompetition), nameof(RetainedAfterVictory),
            nameof(HeldAt), nameof(CompetitionFormat), nameof(Profile),
            nameof(PrestigeValue), nameof(PrestigeText), nameof(CanEditHolder2), nameof(CanEditHolder3),
            nameof(CanDelete), nameof(CanOpenLineage)
        ];
        foreach (var n in names) OnPropertyChanged(n);
    }
}