using System.Windows.Input;
using PWR.Database;
using PWR.Services;
namespace PWR.ViewModels;

public sealed class DatabaseViewModel : ViewModelBase
{
    private readonly AccessDatabaseService _database;
    private readonly FileDialogService _dialogs;
    private readonly DiagnosticLog _log;
    private string _defaultPath = "", _savePath = "";
    private string _defaultStatus = "No file selected.", _saveStatus = "No file selected.";
    private IReadOnlyList<string> _defaultTables = Array.Empty<string>(), _saveTables = Array.Empty<string>();

    public string DefaultPath { get => _defaultPath; private set => Set(ref _defaultPath, value); }
    public string SavePath { get => _savePath; private set => Set(ref _savePath, value); }
    public string DefaultStatus { get => _defaultStatus; private set => Set(ref _defaultStatus, value); }
    public string SaveStatus { get => _saveStatus; private set => Set(ref _saveStatus, value); }
    public IReadOnlyList<string> DefaultTables { get => _defaultTables; private set => Set(ref _defaultTables, value); }
    public IReadOnlyList<string> SaveTables { get => _saveTables; private set => Set(ref _saveTables, value); }
    public string LogDirectory => _log.DirectoryPath;
    public ICommand InspectDefaultCommand { get; }
    public ICommand InspectSaveCommand { get; }

    public DatabaseViewModel(AccessDatabaseService database, FileDialogService dialogs, DiagnosticLog log)
    {
        _database = database;
        _dialogs = dialogs;
        _log = log;
        InspectDefaultCommand = new RelayCommand(() => Inspect(true));
        InspectSaveCommand = new RelayCommand(() => Inspect(false));
    }

    private void Inspect(bool isDefault)
    {
        try
        {
            var path = _dialogs.SelectMdb();
            if (path is null) return;
            if (isDefault) { DefaultPath = path; DefaultTables = Array.Empty<string>(); }
            else { SavePath = path; SaveTables = Array.Empty<string>(); }
            var result = _database.Inspect(path);
            var status = $"Read-only connection succeeded. {result.Tables.Count} user table(s).";
            if (isDefault) { DefaultStatus = status; DefaultTables = result.Tables; }
            else { SaveStatus = status; SaveTables = result.Tables; }
            _log.Write(isDefault ? "Default database inspected" : "Save database inspected");
        }
        catch (Exception ex)
        {
            var message = "Inspection failed: " + ex.Message + " Check the MDB and matching Access Runtime.";
            if (isDefault) { DefaultStatus = message; DefaultTables = Array.Empty<string>(); }
            else { SaveStatus = message; SaveTables = Array.Empty<string>(); }
            _log.Write("Database inspection failed", ex);
        }
    }
}
