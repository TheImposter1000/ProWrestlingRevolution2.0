using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Input;
using PWR.Database;
using PWR.Services;

namespace PWR.ViewModels;

public sealed record EditorRecord(string Name, object? WorkerUid)
{
    public override string ToString() => Name;
}

public sealed class EditorViewModel : ViewModelBase
{
    private readonly EditorDatabaseService _databases;
    private readonly AccessDatabaseService _access;
    private readonly DiagnosticLog _log;
    private IReadOnlyList<EditorDatabase> _availableDatabases = Array.Empty<EditorDatabase>();
    private IReadOnlyList<string> _tables = Array.Empty<string>();
    private EditorDatabase? _selectedDatabase;
    private string? _selectedTable;
    private string _creationStatus = "";
    private string _inspectionStatus = "Create or select a database to begin.";

    public IReadOnlyList<EditorDatabase> AvailableDatabases { get => _availableDatabases; private set => Set(ref _availableDatabases, value); }
    public IReadOnlyList<string> Tables { get => _tables; private set => Set(ref _tables, value); }
    public EditorDatabase? SelectedDatabase
    {
        get => _selectedDatabase;
        set
        {
            if (Set(ref _selectedDatabase, value)) InspectSelectedDatabase();
        }
    }

    private IReadOnlyList<EditorSection> _sections = Array.Empty<EditorSection>();
    private IReadOnlyList<string> _summary = Array.Empty<string>();
    private IReadOnlyList<EditorRecord> _records = Array.Empty<EditorRecord>();
    private EditorRecord[] _allRecords = Array.Empty<EditorRecord>();
    private bool _isWorkerSection;
    private bool _isCompanySection;
    private bool _isEditableSection;
    private string _search = "";
    private string _recordCount = "";

    public IReadOnlyList<EditorSection> Sections { get => _sections; private set => Set(ref _sections, value); }
    public IReadOnlyList<string> Summary { get => _summary; private set => Set(ref _summary, value); }
    public IReadOnlyList<EditorRecord> Records { get => _records; private set => Set(ref _records, value); }
    public bool IsWorkerSection { get => _isWorkerSection; private set => Set(ref _isWorkerSection, value); }
    public bool IsCompanySection { get => _isCompanySection; private set => Set(ref _isCompanySection, value); }
    public bool IsEditableSection { get => _isEditableSection; private set => Set(ref _isEditableSection, value); }
    public string RecordCount { get => _recordCount; private set => Set(ref _recordCount, value); }
    public string Search { get => _search; set { if (Set(ref _search, value)) Filter(); } }

    public string? SelectedTable
    {
        get => _selectedTable;
        set
        {
            if (Set(ref _selectedTable, value))
            {
                IsWorkerSection = string.Equals(value, "tblWorker", StringComparison.OrdinalIgnoreCase);
                IsCompanySection = string.Equals(value, "tblCompany", StringComparison.OrdinalIgnoreCase);
                IsEditableSection = IsWorkerSection || IsCompanySection;
                LoadRecords();
            }
        }
    }

    private void Filter()
    {
        Records = _allRecords.Where(x => x.Name.Contains(Search, StringComparison.OrdinalIgnoreCase)).ToArray();
        RecordCount = $"Displaying {Records.Count} of {_allRecords.Length} Items";
    }

    private void LoadRecords()
    {
        _allRecords = Array.Empty<EditorRecord>();
        try
        {
            if (SelectedDatabase is not null && SelectedTable is not null)
            {
                if (IsWorkerSection)
                    _allRecords = new WorkerGeneralDatabaseService(SelectedDatabase.DefaultDatabasePath)
                        .List().Select(w => new EditorRecord(w.Name, w.Uid)).ToArray();
                else if (IsCompanySection)
                    _allRecords = new CompanyGeneralDatabaseService(SelectedDatabase.DefaultDatabasePath)
                        .List().Select(c => new EditorRecord(c.Name, c.Uid)).ToArray();
                else
                    _allRecords = _access.ReadEditorSection(SelectedDatabase.DefaultDatabasePath, SelectedTable)
                        .Records.Select(name => new EditorRecord(name, null)).ToArray();
            }
        }
        catch (Exception ex) { InspectionStatus = ex.Message; _log.Write("Unable to read editor records", ex); }
        Filter();
    }

    public void RefreshWorkerRecords()
    {
        if (!IsWorkerSection || SelectedDatabase is null) return;
        LoadRecords();
        Summary = Sections.Select(s => $"{s.Name}: {_access.CountEditorSection(SelectedDatabase.DefaultDatabasePath, s.Table):N0} Items").ToArray();
    }

    public void RefreshCompanyRecords()
    {
        if (!IsCompanySection || SelectedDatabase is null) return;
        LoadRecords();
        Summary = Sections.Select(s => $"{s.Name}: {_access.CountEditorSection(SelectedDatabase.DefaultDatabasePath, s.Table):N0} Items").ToArray();
    }

    public Action<object?>? OpenWorker { get; set; }
    public Action<object?>? OpenCompany { get; set; }
    public void SetWorkerError(string message) => InspectionStatus = message;

    public string CreationStatus { get => _creationStatus; private set => Set(ref _creationStatus, value); }
    public string InspectionStatus { get => _inspectionStatus; private set => Set(ref _inspectionStatus, value); }
    public ICommand CreateDatabaseCommand { get; }
    public ICommand RefreshCommand { get; }
    public ICommand BackCommand { get; }
    public ICommand DiagnosticsCommand { get; }

    public EditorViewModel(Func<EditorDatabase?> createDatabase, ICommand back, ICommand diagnostics,
        EditorDatabaseService databases, AccessDatabaseService access, DiagnosticLog log)
    {
        _databases = databases;
        _access = access;
        _log = log;
        BackCommand = back;
        DiagnosticsCommand = diagnostics;
        RefreshCommand = new RelayCommand(() => RefreshDatabases());
        CreateDatabaseCommand = new RelayCommand(() =>
        {
            var created = createDatabase();
            if (created is null) return;
            CreationStatus = $"Database created: {created.Name}";
            RefreshDatabases(created.FolderPath);
        });
    }

    public void RefreshDatabases(string? preferredPath = null)
    {
        preferredPath ??= SelectedDatabase?.FolderPath;
        try
        {
            AvailableDatabases = _databases.ListDatabases();
            var selected = AvailableDatabases.FirstOrDefault(d =>
                string.Equals(d.FolderPath, preferredPath, StringComparison.OrdinalIgnoreCase))
                ?? AvailableDatabases.FirstOrDefault();
            if (Equals(SelectedDatabase, selected)) InspectSelectedDatabase();
            else SelectedDatabase = selected;
        }
        catch (Exception ex)
        {
            AvailableDatabases = Array.Empty<EditorDatabase>();
            SelectedDatabase = null;
            InspectionStatus = "Could not list installed databases: " + ex.Message;
            _log.Write("Unable to list editor databases", ex);
        }
    }

    private void InspectSelectedDatabase()
    {
        SelectedTable = null;
        Tables = Array.Empty<string>();
        Sections = Array.Empty<EditorSection>();
        Summary = Array.Empty<string>();
        if (SelectedDatabase is not EditorDatabase database)
        {
            InspectionStatus = "Create or select a database to begin.";
            return;
        }

        try
        {
            var inspection = _access.Inspect(database.DefaultDatabasePath);
            Tables = inspection.Tables;
            Sections = EditorSectionCatalog.ForTables(Tables);
            Summary = Sections.Select(s => $"{s.Name}: {_access.CountEditorSection(database.DefaultDatabasePath, s.Table):N0} Items").ToArray();
            InspectionStatus = "Select a section to browse records.";
            SelectedTable = Sections.FirstOrDefault()?.Table;
        }
        catch (Exception ex)
        {
            InspectionStatus = "Unable to inspect database: " + ex.Message;
            _log.Write("Unable to inspect editor database", ex);
        }
    }
}