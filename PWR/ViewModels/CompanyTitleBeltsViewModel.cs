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

namespace PWR.ViewModels;

public sealed class CompanyTitleBeltsViewModel : ViewModelBase
{
    private readonly CompanyRecordsDatabaseService _database;
    private readonly object _companyUid;
    private readonly Action _back;
    private CompanyRecordData _data;
    private IReadOnlyList<CompanyRecordRow> _filteredRows = [];
    private CompanyRecordRow? _selectedRow;
    private IReadOnlyList<CompanyEditableField> _allFields = [];
    private IReadOnlyList<WorkerOption> _matchLimitOptions = CompanyRecordLookups.TitleSinglesMatches;
    private BitmapSource? _beltPicture;
    private bool _available;
    private bool _isEditing;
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

    public string NavigationButtonLabel => "COMPANY SECTIONS";
    public Action<string>? NavigateSection { get; set; }
    public IReadOnlyList<WorkerEditorNavigationItem> Navigation { get; }

    public string SelectionTitle => "TITLE BELTS";
    public bool Available { get => _available; private set => Set(ref _available, value); }
    public bool IsEditing { get => _isEditing; private set => Set(ref _isEditing, value); }
    public string Status { get => _status; private set => Set(ref _status, value); }
    public BitmapSource? BeltPicture { get => _beltPicture; private set => Set(ref _beltPicture, value); }
    public IReadOnlyList<CompanyRecordRow> FilteredRows { get => _filteredRows; private set => Set(ref _filteredRows, value); }
    public IReadOnlyList<WorkerOption> MatchLimitOptions { get => _matchLimitOptions; private set => Set(ref _matchLimitOptions, value); }

    public CompanyRecordRow? SelectedRow
    {
        get => _selectedRow;
        set
        {
            if (Set(ref _selectedRow, value))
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
    public bool HasSelection => SelectedRow is not null;
    public bool CanDelete => _editingKey is not null;
    public bool IsDirty => _allFields.Any(item => item.IsDirty);

    public ICommand AddCommand { get; }
    public ICommand EditSelectedCommand { get; }
    public ICommand DeleteSelectedCommand { get; }
    public ICommand BackToSelectionCommand { get; }
    public ICommand SaveCommand { get; }
    public ICommand DeleteCommand { get; }
    public ICommand BackCommand { get; }
    public ICommand BrowsePictureCommand { get; }

    public CompanyTitleBeltsViewModel(string databasePath, object companyUid, Action back)
    {
        _database = new CompanyRecordsDatabaseService(databasePath);
        _companyUid = companyUid;
        _back = back;

        Navigation = CompanySectionCatalog.Sections
            .Select(s => new WorkerEditorNavigationItem(s.Key, s.Label, new RelayCommand(() => NavigateTo(s.Key))))
            .ToArray();

        AddCommand = new RelayCommand(AddNew);
        EditSelectedCommand = new RelayCommand(EditSelected);
        DeleteSelectedCommand = new RelayCommand(DeleteSelected);
        BackToSelectionCommand = new RelayCommand(ReturnToSelection);
        SaveCommand = new RelayCommand(Save);
        DeleteCommand = new RelayCommand(DeleteCurrent);
        BackCommand = new RelayCommand(GoBack);
        BrowsePictureCommand = new RelayCommand(BrowsePicture);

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
        var list = string.IsNullOrEmpty(query)
            ? _data.Rows
            : _data.Rows.Where(r =>
                r.DisplayName.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                r.Subtitle.Contains(query, StringComparison.OrdinalIgnoreCase)).ToArray();

        FilteredRows = list;

        if (preferredKey is not null)
        {
            var match = list.FirstOrDefault(r => Equals(r.Key, preferredKey));
            if (match is not null) { SelectedRow = match; return; }
        }

        if (SelectedRow is null || !list.Contains(SelectedRow))
            SelectedRow = list.FirstOrDefault();
    }

    private void AddNew()
    {
        if (!Available) return;
        _editingKey = null;
        BuildFields(new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase));
        IsEditing = true;
        Status = $"Adding new Title Belt for {_data.CompanyDisplayName}.";
    }

    private void EditSelected()
    {
        if (SelectedRow is null) return;
        _editingKey = SelectedRow.Key;
        BuildFields(SelectedRow.Values);
        IsEditing = true;
        Status = $"Editing {SelectedRow.DisplayName}.";
    }

    private void DeleteSelected()
    {
        if (SelectedRow?.Key is null) return;
        if (MessageBox.Show($"Delete '{SelectedRow.DisplayName}'?", "Title Belts",
                MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes)
            return;

        try
        {
            _database.Delete("tblTitleBelt", SelectedRow.Key);
            _data = _database.Read("tblTitleBelt", multipleRecords: true, _companyUid);
            ReloadSelection();
            Status = "Deleted title belt.";
        }
        catch (Exception ex)
        {
            Status = "Delete failed: " + ex.Message;
            MessageBox.Show(Status, "Title Belts", MessageBoxButton.OK, MessageBoxImage.Error);
        }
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
        StatusField = Make("Status", "Status", CompanyFieldKind.CodedSelection, CompanyRecordLookups.TitleStatus, 1);
        TitleType = Make("TitleType", "Title Type", CompanyFieldKind.CodedSelection, CompanyRecordLookups.TitleType, 1);
        TitleLevel = Make("TitleLevel", "Title Level", CompanyFieldKind.CodedSelection, CompanyRecordLookups.TitleLevel, 2);
        TitleFunction = Make("TitleFunction", "Title Function", CompanyFieldKind.CodedSelection, CompanyRecordLookups.TitleFunction, 1);
        Brand = Make("Brand", "Brand", CompanyFieldKind.CodedSelection, _data.Brands, 0);
        Prestige = Make("Prestige", "Prestige", CompanyFieldKind.Number, defaultCode: 50);

        // Bottom-Left: Eligibility & Defence Frequency
        var initialMatchOptions = CompanyRecordLookups.GetTitleMatchLimitOptions(TitleType.SelectedCode);
        MatchLimitOptions = initialMatchOptions;
        MatchLimit = Make("MatchLimit", "Match Limit", CompanyFieldKind.CodedSelection, initialMatchOptions, 0);
        GenderLimit = Make("GenderLimit", "Gender Limit", CompanyFieldKind.CodedSelection, CompanyRecordLookups.TitleGenderLimit, 0);
        DivisionLimit = Make("DivisionLimit", "Division Limit", CompanyFieldKind.CodedSelection, CompanyRecordLookups.TitleDivisionLimit, 0);
        MinimumWeight = Make("MinimumWeight", "Minimum Weight (lbs)", CompanyFieldKind.Number, defaultCode: 60);
        MaximumWeight = Make("MaximumWeight", "Maximum Weight (lbs)", CompanyFieldKind.Number, defaultCode: 850);
        FixAreaRegion = Make("FixAreaRegion", "Fix Area / Region", CompanyFieldKind.CodedSelection, CompanyRecordLookups.Regions, 0);
        EventFrequency = Make("EventFrequency", "Event Frequency", CompanyFieldKind.CodedSelection, CompanyRecordLookups.TitleFrequency, 3);
        TourFrequency = Make("TourFrequency", "Tour Frequency", CompanyFieldKind.CodedSelection, CompanyRecordLookups.TitleFrequency, 3);
        TVFrequency = Make("TVFrequency", "TV Frequency", CompanyFieldKind.CodedSelection, CompanyRecordLookups.TitleFrequency, 3);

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
        CompetitionFormat = Make("CompetitionFormat", "Competition Format", CompanyFieldKind.CodedSelection, CompanyRecordLookups.TitleCompetitionFormat, 1);

        // Middle-Bottom: Profile
        Profile = Make("Profile", "Profile", CompanyFieldKind.MultilineText);

        _allFields = fields;

        Picture.PropertyChanged += OnPictureChanged;
        TitleType.PropertyChanged += OnTitleTypeChanged;

        RefreshPicture();
        NotifyAllFieldProperties();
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
        var opts = CompanyRecordLookups.GetTitleMatchLimitOptions(TitleType.SelectedCode);
        MatchLimitOptions = opts;
        if (opts.All(o => o.Code != MatchLimit.SelectedCode))
            MatchLimit.SelectedCode = 0;

        if (TitleType.SelectedCode < 2) Holder2.SelectedCode = 0;
        if (TitleType.SelectedCode < 3) Holder3.SelectedCode = 0;

        OnPropertyChanged(nameof(CanEditHolder2));
        OnPropertyChanged(nameof(CanEditHolder3));
    }

    private void RefreshPicture() =>
        BeltPicture = CompanyEditableField.TryLoadPicture(Picture?.Text, "Belts", "Titles", "Logos");

    private void BrowsePicture()
    {
        var initialDir = Path.Combine(GamePaths.Pictures, "Belts");
        if (!Directory.Exists(initialDir)) initialDir = GamePaths.Pictures;

        var dialog = new OpenFileDialog
        {
            Title = "Select Title Belt Picture",
            Filter = "Image Files (*.png;*.jpg;*.jpeg;*.gif)|*.png;*.jpg;*.jpeg;*.gif|All Files (*.*)|*.*",
            InitialDirectory = Directory.Exists(initialDir) ? initialDir : ""
        };
        if (dialog.ShowDialog() == true)
            Picture.Text = Path.GetFileName(dialog.FileName);
    }

    private void Save()
    {
        if (!Available) return;
        if (string.IsNullOrWhiteSpace(TitleName.Text))
        {
            MessageBox.Show("Enter a Title Name before saving.", "Title Belts", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        try
        {
            var payload = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
            foreach (var item in _allFields)
                payload[item.Column] = item.ToDatabaseValue();

            _editingKey = _database.Save("tblTitleBelt", multipleRecords: true, _companyUid, _editingKey, payload);
            foreach (var item in _allFields)
                item.MarkClean();

            _data = _database.Read("tblTitleBelt", multipleRecords: true, _companyUid);
            ApplyFilter(_editingKey);
            OnPropertyChanged(nameof(CanDelete));
            Status = $"Saved '{TitleName.Text}'.";
        }
        catch (Exception ex)
        {
            Status = "Save failed: " + ex.Message;
            MessageBox.Show(Status, "Title Belts", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void DeleteCurrent()
    {
        if (_editingKey is null) return;
        if (MessageBox.Show($"Delete '{TitleName.Text}'?", "Title Belts",
                MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes)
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
            MessageBox.Show(Status, "Title Belts", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void ReturnToSelection()
    {
        if (!ConfirmDiscard()) return;
        IsEditing = false;
        ReloadSelection(_editingKey);
    }

    private void NavigateTo(string key)
    {
        if (key.Equals("titlebelts", StringComparison.OrdinalIgnoreCase) ||
            key.Equals("titles", StringComparison.OrdinalIgnoreCase) ||
            key.Equals("belts", StringComparison.OrdinalIgnoreCase))
            return;
        if (IsEditing && !ConfirmDiscard()) return;
        NavigateSection?.Invoke(key);
    }

    private void GoBack()
    {
        if (IsEditing && !ConfirmDiscard()) return;
        _back();
    }

    private bool ConfirmDiscard() =>
        !IsDirty || MessageBox.Show("You have unsaved Title Belt changes. Leave without saving?",
            "Title Belts", MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes;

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
            nameof(CanDelete)
        ];
        foreach (var n in names) OnPropertyChanged(n);
    }
}