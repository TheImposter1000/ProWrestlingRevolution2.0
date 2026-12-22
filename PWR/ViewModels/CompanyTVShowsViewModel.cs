using System;
using System.Collections.Generic;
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

public sealed record CompanyTVShowListItem(
    CompanyRecordRow Record,
    string Name,
    string ShowType,
    string HeldOn,
    string ShownOn,
    string Length);

/// <summary>
/// Dedicated ViewModel for Company TV Shows (tblTVShow) — Selection screen + Editor screen.
/// </summary>
public sealed class CompanyTVShowsViewModel : ViewModelBase
{
    private readonly CompanyRecordsDatabaseService _database;
    private readonly object _companyUid;
    private readonly Action _back;
    private CompanyRecordData _data;
    private IReadOnlyList<CompanyTVShowListItem> _allItems = [];
    private IReadOnlyList<CompanyTVShowListItem> _filteredItems = [];
    private CompanyTVShowListItem? _selectedItem;
    private string _searchText = "";
    private bool _editorOpen;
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
    public bool Available { get => _available; private set => Set(ref _available, value); }
    public string Status { get => _status; private set => Set(ref _status, value); }
    public IReadOnlyList<CompanyTVShowListItem> FilteredItems { get => _filteredItems; private set => Set(ref _filteredItems, value); }
    public IReadOnlyList<CompanyRecordPanel> Panels { get => _panels; private set => Set(ref _panels, value); }
    public BitmapSource? LogoImage { get => _logoImage; private set => Set(ref _logoImage, value); }
    public bool HasSelection => _selectedItem is not null;
    public bool IsDirty => _allFields.Any(item => item.IsDirty);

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

    public CompanyTVShowsViewModel(string databasePath, object companyUid, Action back)
    {
        _database = new CompanyRecordsDatabaseService(databasePath);
        _companyUid = companyUid;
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

        _data = _database.Read("tblTVShow", multipleRecords: true, _companyUid);
        Reload(null);
    }

    private void Reload(object? selectKey)
    {
        _data = _database.Read("tblTVShow", multipleRecords: true, _companyUid);
        Available = _data.Available;
        Status = _data.Error ?? "";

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
                CompanyRecordLookups.LabelFor(CompanyRecordLookups.TVShowType, CompanyEditableField.ParseInt(st, 1)),
                CompanyRecordLookups.LabelFor(CompanyRecordLookups.DayOfWeekOptions, CompanyEditableField.ParseInt(ho, 1)),
                CompanyRecordLookups.LabelFor(CompanyRecordLookups.DayOfWeekOptions, CompanyEditableField.ParseInt(so, 1)),
                CompanyRecordLookups.LabelFor(CompanyRecordLookups.TVLength, CompanyEditableField.ParseInt(len, 120)));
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
            || i.ShowType.Contains(term, StringComparison.OrdinalIgnoreCase)
            || i.HeldOn.Contains(term, StringComparison.OrdinalIgnoreCase)).ToArray();
    }

    private void StartNew()
    {
        if (!Available) return;
        SelectedItem = null;
        LoadEditor(null);
        EditorOpen = true;
        Status = $"Creating new TV Show for {CompanyDisplayName}.";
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
            Make("ShowType", "Show Type", CompanyFieldKind.CodedSelection, CompanyRecordLookups.TVShowType, 1),
            Make("Prestige", "Prestige (0–100)", CompanyFieldKind.Number),
            Make("Dormant", "Dormant", CompanyFieldKind.Boolean)
        ]);

        var left = new CompanyRecordPanel("BROADCAST & EPISODE SCHEDULE",
        [
            Make("Length", "Show Length", CompanyFieldKind.CodedSelection, CompanyRecordLookups.TVLength, 120),
            Make("HeldOn", "Held On", CompanyFieldKind.CodedSelection, CompanyRecordLookups.DayOfWeekOptions, 1),
            Make("ShownOn", "Shown On", CompanyFieldKind.CodedSelection, CompanyRecordLookups.DayOfWeekOptions, 1),
            Make("TapeSchedule", "Tape Schedule", CompanyFieldKind.CodedSelection, CompanyRecordLookups.TapeSchedule, 1),
            Make("Numbering", "Numbering", CompanyFieldKind.CodedSelection, CompanyRecordLookups.TVNumbering, 0),
            Make("NextSeasonNumber", "Next Season #", CompanyFieldKind.Number, defaultCode: 1),
            Make("NextEpisodeNumber", "Next Episode #", CompanyFieldKind.Number, defaultCode: 1)
        ]);

        var rightTop = new CompanyRecordPanel("LOCATION & HOLIDAYS",
        [
            Make("FixVenue", "Fixed Venue", CompanyFieldKind.CodedSelection, _data.Venues, 0),
            Make("FixAreaRegion", "Fixed Area / Region", CompanyFieldKind.CodedSelection, CompanyRecordLookups.Regions, 0),
            Make("AvoidHolidays", "Avoid Holidays", CompanyFieldKind.CodedSelection, CompanyRecordLookups.AvoidHolidays, 0)
        ]);

        var rightBottom = new CompanyRecordPanel("COMMENTARY TEAM",
        [
            Make("CommentaryTeam1", "Announcer 1", CompanyFieldKind.CodedSelection, _data.Workers, 0),
            Make("CommentaryTeam2", "Announcer 2", CompanyFieldKind.CodedSelection, _data.Workers, 0),
            Make("CommentaryTeam3", "Announcer 3", CompanyFieldKind.CodedSelection, _data.Workers, 0)
        ]);

        _allFields = fields;
        Panels = [banner, left, rightTop, rightBottom];
        LogoImage = CompanyEditableField.TryLoadPicture(_logoField.Text, "TV", "Events", "Logos");
    }

    private void BrowseLogo()
    {
        if (_logoField is null) return;
        var folder = Path.Combine(GamePaths.Pictures, "TV");
        if (!Directory.Exists(folder)) folder = GamePaths.Pictures;
        var dialog = new OpenFileDialog
        {
            Title = "Select TV Show Logo",
            Filter = "Pictures (*.png;*.jpg;*.jpeg;*.gif)|*.png;*.jpg;*.jpeg;*.gif",
            InitialDirectory = Directory.Exists(folder) ? folder : Environment.GetFolderPath(Environment.SpecialFolder.MyPictures),
            CheckFileExists = true
        };
        if (dialog.ShowDialog() != true) return;
        _logoField.Text = Path.GetFileName(dialog.FileName);
        LogoImage = CompanyEditableField.TryLoadPicture(_logoField.Text, "TV", "Events", "Logos");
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

            var key = _database.Save("tblTVShow", multipleRecords: true, _companyUid, SelectedItem?.Record.Key, payload);
            foreach (var item in _allFields) item.MarkClean();
            Reload(key);
            Status = $"Saved TV Show for {CompanyDisplayName}.";
        }
        catch (Exception ex)
        {
            Status = "Save failed: " + ex.Message;
            MessageBox.Show(Status, "Company Editor", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void DeleteSelected()
    {
        if (!Available || SelectedItem?.Record.Key is null) return;
        if (MessageBox.Show($"Delete TV show '{SelectedItem.Name}'?", "Company Editor",
            MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) return;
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
            MessageBox.Show(Status, "Company Editor", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void ReturnToSelection()
    {
        if (!ConfirmDiscard()) return;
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
        !IsDirty || MessageBox.Show("You have unsaved TV Show changes. Leave without saving?",
            "Company Editor", MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes;
}