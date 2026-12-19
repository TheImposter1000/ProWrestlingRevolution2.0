using System.Windows.Input;
using PWR.Database;
using PWR.Services;

namespace PWR.ViewModels;

public sealed record EditorSection(string Table, string Name) { public override string ToString() => Name; }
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
    private IReadOnlyList<string> _records = Array.Empty<string>();
    private string[] _allRecords = Array.Empty<string>();
    private string _search = "";
    private string _recordCount = "";
    public IReadOnlyList<EditorSection> Sections { get => _sections; private set => Set(ref _sections, value); }
    public IReadOnlyList<string> Summary { get => _summary; private set => Set(ref _summary, value); }
    public IReadOnlyList<string> Records { get => _records; private set => Set(ref _records, value); }
    public string RecordCount { get => _recordCount; private set => Set(ref _recordCount, value); }
    public string Search { get => _search; set { if (Set(ref _search, value)) Filter(); } }
    public string? SelectedTable { get => _selectedTable; set { if (Set(ref _selectedTable, value)) LoadRecords(); } }
    private void Filter()
    {
        Records = _allRecords.Where(x => x.Contains(Search, StringComparison.OrdinalIgnoreCase)).ToArray();
        RecordCount = $"Displaying {Records.Count} of {_allRecords.Length} items";
    }
    private void LoadRecords()
    {
        _allRecords = Array.Empty<string>();
        try
        {
            if (SelectedDatabase is not null && SelectedTable is not null)
                _allRecords = _access.ReadEditorSection(SelectedDatabase.DefaultDatabasePath, SelectedTable).Records;
        }
        catch (Exception ex) { InspectionStatus = ex.Message; _log.Write("Unable to read editor records", ex); }
        Filter();
    }
    private static readonly Dictionary<string,string> SectionNames = new(StringComparer.OrdinalIgnoreCase)
    {
        ["tblAlliance"]="Alliances", ["tblAlternative"]="Alter Egos", ["tblAngleHistory"]="Angle History",
        ["tblBroadcaster"]="Broadcasters", ["tblBroadcastingAgreement"]="Broadcasting Agreements",
        ["tblCompany"]="Companies", ["tblWorker"]="Workers", ["tblContract"]="Contracts",
        ["tblEvent"]="Events", ["tblTitle"]="Championships", ["tblChampionship"]="Championships",
        ["tblChemistry"]="Chemistry", ["tblCommentaryExperience"]="Commentary Experience",
        ["tblCommercialBrand"]="Commercial Brands", ["tblCompanyRelationship"]="Company Relationships",
        ["tblTagTeam"]="Tag Teams", ["tblStable"]="Stables", ["tblVenue"]="Venues",
        ["tblTVShow"]="TV Shows", ["tblPower500"]="Power 500", ["tblScandal"]="Scandals",
        ["tblStartingAbsence"]="Starting Absences", ["tblStartingStoryline"]="Starting Storylines",
        ["tblInjury"]="Injuries", ["tblMatchType"]="Match Types", ["tblMove"]="Moves",
        ["tblMoveSet"]="Move Sets", ["tblNarrative"]="Narratives", ["tblEra"]="Eras",
        ["tblTrainingFacility"]="Training Facilities", ["tblMediaGroup"]="Media Groups"
    };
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
            Sections = Tables.Where(SectionNames.ContainsKey).Select(t => new EditorSection(t, SectionNames[t])).OrderBy(s => s.Name).ToArray();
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
