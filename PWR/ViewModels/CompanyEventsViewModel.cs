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

public sealed record CompanyEventListItem(
    CompanyRecordRow Record,
    string Name,
    string EventType,
    string Schedule,
    string BaseMonth,
    string Status);

/// <summary>
/// Dedicated ViewModel for Company Events (tblEvent) — Selection screen + Editor screen.
/// </summary>
public sealed class CompanyEventsViewModel : ViewModelBase
{
    private readonly CompanyRecordsDatabaseService _database;
    private readonly object _companyUid;
    private readonly Action _back;
    private CompanyRecordData _data;
    private IReadOnlyList<CompanyEventListItem> _allItems = [];
    private IReadOnlyList<CompanyEventListItem> _filteredItems = [];
    private CompanyEventListItem? _selectedItem;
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
    public IReadOnlyList<CompanyEventListItem> FilteredItems { get => _filteredItems; private set => Set(ref _filteredItems, value); }
    public IReadOnlyList<CompanyRecordPanel> Panels { get => _panels; private set => Set(ref _panels, value); }
    public BitmapSource? LogoImage { get => _logoImage; private set => Set(ref _logoImage, value); }
    public bool HasSelection => _selectedItem is not null;
    public bool IsDirty => _allFields.Any(item => item.IsDirty);

    public string SearchText
    {
        get => _searchText;
        set { if (Set(ref _searchText, value ?? "")) ApplyFilter(); }
    }

    public CompanyEventListItem? SelectedItem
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

    public CompanyEventsViewModel(string databasePath, object companyUid, Action back)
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

        _data = _database.Read("tblEvent", multipleRecords: true, _companyUid);
        Reload(null);
    }

    private void Reload(object? selectKey)
    {
        _data = _database.Read("tblEvent", multipleRecords: true, _companyUid);
        Available = _data.Available;
        Status = _data.Error ?? "";

        _allItems = _data.Rows.Select(row =>
        {
            var v = row.Values;
            v.TryGetValue("EventType", out var et);
            v.TryGetValue("Schedule", out var sc);
            v.TryGetValue("BaseMonth", out var bm);
            v.TryGetValue("Status", out var st);
            return new CompanyEventListItem(
                row,
                row.DisplayName,
                CompanyRecordLookups.LabelFor(CompanyRecordLookups.EventType, CompanyEditableField.ParseInt(et, 1)),
                CompanyRecordLookups.LabelFor(CompanyRecordLookups.EventSchedule, CompanyEditableField.ParseInt(sc, 1)),
                CompanyRecordLookups.LabelFor(CompanyRecordLookups.BaseMonth, CompanyEditableField.ParseInt(bm, 1)),
                CompanyRecordLookups.LabelFor(CompanyRecordLookups.EventStatus, CompanyEditableField.ParseInt(st, 1)));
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
            || i.EventType.Contains(term, StringComparison.OrdinalIgnoreCase)
            || i.BaseMonth.Contains(term, StringComparison.OrdinalIgnoreCase)).ToArray();
    }

    private void StartNew()
    {
        if (!Available) return;
        SelectedItem = null;
        LoadEditor(null);
        EditorOpen = true;
        Status = $"Creating new Event for {CompanyDisplayName}.";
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

        var banner = new CompanyRecordPanel("EVENT OVERVIEW",
        [
            Make("Name", "Event Name", CompanyFieldKind.Text),
            Make("Brand", "Brand", CompanyFieldKind.CodedSelection, _data.Brands, 0),
            Make("EventType", "Event Type", CompanyFieldKind.CodedSelection, CompanyRecordLookups.EventType, 1),
            Make("Status", "Status", CompanyFieldKind.CodedSelection, CompanyRecordLookups.EventStatus, 1),
            Make("AssociatedTVShow", "Associated TV Show", CompanyFieldKind.CodedSelection, _data.TVShows, 0),
            Make("Importance", "Importance", CompanyFieldKind.Decimal)
        ]);

        var left = new CompanyRecordPanel("SCHEDULE & DATES",
        [
            Make("Schedule", "Schedule", CompanyFieldKind.CodedSelection, CompanyRecordLookups.EventSchedule, 1),
            Make("BaseMonth", "Base Month", CompanyFieldKind.CodedSelection, CompanyRecordLookups.BaseMonth, 1),
           Make("PositioningShift", "Positioning Shift", CompanyFieldKind.CodedSelection, CompanyRecordLookups.PositioningShift, 0),
            Make("Length", "Show Length", CompanyFieldKind.CodedSelection, CompanyRecordLookups.EventLength, 180),
            Make("NextScheduled", "Next Scheduled", CompanyFieldKind.Date),
            Make("MultiDayEvent", "Multi-Day Event", CompanyFieldKind.Date),
            Make("Revives", "Revives", CompanyFieldKind.Date),
            Make("GoesDormant", "Goes Dormant", CompanyFieldKind.Date)
        ]);

        var center = new CompanyRecordPanel("VENUE & PRESENTATION",
        [
            Make("FixVenue", "Fixed Venue", CompanyFieldKind.CodedSelection, _data.Venues, 0),
            Make("FixAreaRegion", "Fixed Area / Region", CompanyFieldKind.CodedSelection, CompanyRecordLookups.Regions, 0),
            Make("AvoidHolidays", "Avoid Holidays", CompanyFieldKind.CodedSelection, CompanyRecordLookups.AvoidHolidays, 0),
            Make("Intent", "Intent", CompanyFieldKind.CodedSelection, CompanyRecordLookups.EventIntent, 1),
            Make("NamePostfix", "Name Postfix", CompanyFieldKind.CodedSelection, CompanyRecordLookups.NamePostfix, 0),
            Make("NextPostfixNumber", "Next Postfix Number", CompanyFieldKind.Number),
            Make("AIInstructions", "AI Instructions", CompanyFieldKind.CodedSelection, CompanyRecordLookups.AIInstructions, 0)
        ]);

        var right = new CompanyRecordPanel("TOUR & BROADCAST OPTIONS",
        [
            Make("SeasonFinale", "Season Finale", CompanyFieldKind.Boolean),
            Make("StartOfTour", "Start of Tour", CompanyFieldKind.Boolean),
            Make("EndOfTour", "End of Tour", CompanyFieldKind.Boolean),
            Make("HasCountdownShow", "Has Countdown Show", CompanyFieldKind.Boolean),
            Make("HasPostShow", "Has Post-Show", CompanyFieldKind.Boolean)
        ]);

        _allFields = fields;
        Panels = [banner, left, center, right];
        LogoImage = CompanyEditableField.TryLoadPicture(_logoField.Text, "Events", "Logos", "TV");
    }

    private void BrowseLogo()
    {
        if (_logoField is null) return;
        var folder = Path.Combine(GamePaths.Pictures, "Events");
        if (!Directory.Exists(folder)) folder = GamePaths.Pictures;
        var dialog = new OpenFileDialog
        {
            Title = "Select Event Logo",
            Filter = "Pictures (*.png;*.jpg;*.jpeg;*.gif)|*.png;*.jpg;*.jpeg;*.gif",
            InitialDirectory = Directory.Exists(folder) ? folder : Environment.GetFolderPath(Environment.SpecialFolder.MyPictures),
            CheckFileExists = true
        };
        if (dialog.ShowDialog() != true) return;
        _logoField.Text = Path.GetFileName(dialog.FileName);
        LogoImage = CompanyEditableField.TryLoadPicture(_logoField.Text, "Events", "Logos", "TV");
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

            var key = _database.Save("tblEvent", multipleRecords: true, _companyUid, SelectedItem?.Record.Key, payload);
            foreach (var item in _allFields) item.MarkClean();
            Reload(key);
            Status = $"Saved Event for {CompanyDisplayName}.";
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
        if (MessageBox.Show($"Delete event '{SelectedItem.Name}'?", "Company Editor",
            MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) return;
        try
        {
            _database.Delete("tblEvent", SelectedItem.Record.Key);
            SelectedItem = null;
            Reload(null);
            Status = "Event deleted.";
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
        if (key.Equals("events", StringComparison.OrdinalIgnoreCase)) return;
        if (EditorOpen && !ConfirmDiscard()) return;
        NavigateSection?.Invoke(key);
    }

    private void GoBack()
    {
        if (EditorOpen) { ReturnToSelection(); return; }
        _back();
    }

    private bool ConfirmDiscard() =>
        !IsDirty || MessageBox.Show("You have unsaved Event changes. Leave without saving?",
            "Company Editor", MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes;
}