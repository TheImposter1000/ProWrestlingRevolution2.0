using System.Windows.Input;
using PWR.Database;
using PWR.Services;

namespace PWR.ViewModels;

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
    public string? SelectedTable { get => _selectedTable; set => Set(ref _selectedTable, value); }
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
        if (SelectedDatabase is not EditorDatabase database)
        {
            InspectionStatus = "Create or select a database to begin.";
            return;
        }

        try
        {
            var inspection = _access.Inspect(database.DefaultDatabasePath);
            Tables = inspection.Tables;
            InspectionStatus = $"{Tables.Count} tables available. Database opened read-only.";
        }
        catch (Exception ex)
        {
            InspectionStatus = "Unable to inspect database: " + ex.Message;
            _log.Write("Unable to inspect editor database", ex);
        }
    }
}
