using System;
using System.Collections.Generic;
using System.Data.OleDb;
using System.Globalization;
using System.Linq;
using System.Windows.Input;
using PWR.Database;
using PWR.Editor;
using PWR.Services;
using PWR.Views;

namespace PWR.ViewModels;

/// <summary>
/// Solo Database Editor ViewModel for Worker Chemistry (tblChemistry).
/// Columns: [Record Name] (PK), [Worker 1], [Worker 2], [Chemistry Type], [Chemistry].
/// </summary>
public sealed class ChemistryEditorViewModel : ViewModelBase
{
    public static readonly IReadOnlyList<WorkerOption> DefaultChemistryTypeOptions = DatabaseClassificationCatalog.ChemistryType;

    public static readonly IReadOnlyList<WorkerOption> DefaultChemistryLevelOptions = DatabaseClassificationCatalog.ChemistryLevel;

    private readonly string _databasePath;
    private readonly Action _back;

    private string? _originalRecordName;
    private string _recordName = "";
    private int _worker1Uid;
    private int _worker2Uid;
    private int _chemistryType = 1;
    private int _chemistryLevel = 2;
    private bool _isDirty;
    private bool _isLoading;
    private string _status = "";

    public IReadOnlyList<WorkerOption> Workers { get; }
    public IReadOnlyList<WorkerOption> ChemistryTypeOptions => DefaultChemistryTypeOptions;
    public IReadOnlyList<WorkerOption> ChemistryLevelOptions => DefaultChemistryLevelOptions;

    public bool IsExistingRecord => !string.IsNullOrWhiteSpace(_originalRecordName);
    public string ScreenSubtitle => IsExistingRecord ? "EDITING CHEMISTRY" : "NEW CHEMISTRY";

    public string RecordName
    {
        get => _recordName;
        set { if (Set(ref _recordName, value ?? "")) MarkDirty(); }
    }

    public int Worker1Uid
    {
        get => _worker1Uid;
        set
        {
            if (Set(ref _worker1Uid, value))
            {
                OnPropertyChanged(nameof(PairSummary));
                MarkDirty();
            }
        }
    }

    public int Worker2Uid
    {
        get => _worker2Uid;
        set
        {
            if (Set(ref _worker2Uid, value))
            {
                OnPropertyChanged(nameof(PairSummary));
                MarkDirty();
            }
        }
    }

    public int ChemistryType
    {
        get => _chemistryType;
        set
        {
            if (Set(ref _chemistryType, value))
            {
                OnPropertyChanged(nameof(PairSummary));
                MarkDirty();
            }
        }
    }

    public int ChemistryLevel
    {
        get => _chemistryLevel;
        set
        {
            if (Set(ref _chemistryLevel, value))
            {
                OnPropertyChanged(nameof(PairSummary));
                MarkDirty();
            }
        }
    }

    public string PairSummary
    {
        get
        {
            var w1 = Workers.FirstOrDefault(w => w.Code == _worker1Uid)?.Label ?? "(Worker 1)";
            var w2 = Workers.FirstOrDefault(w => w.Code == _worker2Uid)?.Label ?? "(Worker 2)";
            var type = ChemistryTypeOptions.FirstOrDefault(t => t.Code == _chemistryType)?.Label ?? "Chemistry";
            var lvl = ChemistryLevelOptions.FirstOrDefault(l => l.Code == _chemistryLevel)?.Label ?? $"Unknown ({_chemistryLevel})";
            return $"{w1} & {w2}  •  {type}: {lvl}";
        }
    }

    public string Status
    {
        get => _status;
        private set => Set(ref _status, value);
    }

    public ICommand AutoNameCommand { get; }
    public ICommand SaveCommand { get; }
    public ICommand SaveAndContinueCommand { get; }
    public ICommand DeleteCommand { get; }
    public ICommand BackCommand { get; }

    public ChemistryEditorViewModel(string databasePath, object? recordKey, Action back)
    {
        _databasePath = AccessDatabaseService.ValidateMdbPath(databasePath);
        _back = back;

        Workers = LoadWorkers();

        AutoNameCommand = new RelayCommand(ApplyAutoName);
        SaveCommand = new RelayCommand(() => SaveRecord(closeAfterSave: true));
        SaveAndContinueCommand = new RelayCommand(() => SaveRecord(closeAfterSave: false));
        DeleteCommand = new RelayCommand(DeleteRecord);
        BackCommand = new RelayCommand(CloseWithPrompt);

        if (recordKey is string keyName && !string.IsNullOrWhiteSpace(keyName))
            LoadRecord(keyName);
        else
            Status = "Creating a new Chemistry record.";
    }

    private void ApplyAutoName()
    {
        var w1 = Workers.FirstOrDefault(w => w.Code == _worker1Uid && w.Code > 0)?.Label;
        var w2 = Workers.FirstOrDefault(w => w.Code == _worker2Uid && w.Code > 0)?.Label;
        var type = ChemistryTypeOptions.FirstOrDefault(t => t.Code == _chemistryType)?.Label ?? "Chemistry";
        if (string.IsNullOrWhiteSpace(w1) || string.IsNullOrWhiteSpace(w2))
        {
            Status = "Select both workers before auto-naming.";
            return;
        }
        RecordName = $"{w1} & {w2} ({type})";
        Status = "Record name generated.";
    }

    private void LoadRecord(string recordName)
    {
        _isLoading = true;
        try
        {
            using var conn = OpenConnection(readOnly: true);
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "SELECT [Record Name], [Worker 1], [Worker 2], [Chemistry Type], [Chemistry] FROM [tblChemistry] WHERE [Record Name] = ?";
            cmd.Parameters.AddWithValue("@p1", recordName);
            using var r = cmd.ExecuteReader();
            if (r.Read())
            {
                _originalRecordName = r.IsDBNull(0) ? recordName : Convert.ToString(r.GetValue(0), CultureInfo.InvariantCulture) ?? recordName;
                _recordName = _originalRecordName;
                _worker1Uid = r.IsDBNull(1) ? 0 : Convert.ToInt32(r.GetValue(1), CultureInfo.InvariantCulture);
                _worker2Uid = r.IsDBNull(2) ? 0 : Convert.ToInt32(r.GetValue(2), CultureInfo.InvariantCulture);
                _chemistryType = r.IsDBNull(3) ? 0 : Convert.ToInt32(r.GetValue(3), CultureInfo.InvariantCulture);
                _chemistryLevel = r.IsDBNull(4) ? 2 : Convert.ToInt32(r.GetValue(4), CultureInfo.InvariantCulture);
                NotifyAll();
                _isDirty = false;
                Status = $"Loaded '{_recordName}'.";
            }
            else
            {
                Status = "Record not found — creating a new Chemistry entry.";
            }
        }
        catch (Exception ex)
        {
            Status = "Failed to load Chemistry: " + ex.Message;
            PwrMessageBox.ShowError("Could not load Chemistry record.\n\n" + ex.Message, "Chemistry Editor");
        }
        finally
        {
            _isLoading = false;
        }
    }

    private void SaveRecord(bool closeAfterSave)
    {
        var invalidClassification = DatabaseClassificationCatalog.InvalidSelection(
            ("Chemistry Type", DatabaseClassificationCatalog.ChemistryType, _chemistryType),
            ("Chemistry Level", DatabaseClassificationCatalog.ChemistryLevel, _chemistryLevel));
        if (invalidClassification is not null)
        {
            PwrMessageBox.ShowWarning(invalidClassification, "Invalid Classification");
            return;
        }

        if (_worker1Uid <= 0 || _worker2Uid <= 0)
        {
            PwrMessageBox.ShowWarning("Select both Worker 1 and Worker 2 before saving.", "Chemistry Editor");
            return;
        }

        if (_worker1Uid == _worker2Uid)
        {
            PwrMessageBox.ShowWarning("Worker 1 and Worker 2 must be different workers.", "Chemistry Editor");
            return;
        }

        if (string.IsNullOrWhiteSpace(_recordName))
            ApplyAutoName();

        var trimmedName = _recordName.Trim();
        if (string.IsNullOrWhiteSpace(trimmedName))
        {
            PwrMessageBox.ShowWarning("Enter a Record Name before saving.", "Chemistry Editor");
            return;
        }

        try
        {
            using var conn = OpenConnection(readOnly: false);

            var renaming = IsExistingRecord && !string.Equals(_originalRecordName, trimmedName, StringComparison.OrdinalIgnoreCase);
            if (!IsExistingRecord || renaming)
            {
                using var checkCmd = conn.CreateCommand();
                checkCmd.CommandText = "SELECT COUNT(*) FROM [tblChemistry] WHERE [Record Name] = ?";
                checkCmd.Parameters.AddWithValue("@p1", trimmedName);
                var exists = Convert.ToInt32(checkCmd.ExecuteScalar() ?? 0, CultureInfo.InvariantCulture) > 0;
                if (exists)
                {
                    PwrMessageBox.ShowWarning($"A Chemistry record named '{trimmedName}' already exists.", "Chemistry Editor");
                    return;
                }
            }

            if (IsExistingRecord)
            {
                using var cmd = conn.CreateCommand();
                cmd.CommandText = @"UPDATE [tblChemistry]
SET [Record Name] = ?, [Worker 1] = ?, [Worker 2] = ?, [Chemistry Type] = ?, [Chemistry] = ?
WHERE [Record Name] = ?";
                cmd.Parameters.AddWithValue("@p1", trimmedName);
                cmd.Parameters.AddWithValue("@p2", _worker1Uid);
                cmd.Parameters.AddWithValue("@p3", _worker2Uid);
                cmd.Parameters.AddWithValue("@p4", (byte)Math.Clamp(_chemistryType, 0, 255));
                cmd.Parameters.AddWithValue("@p5", (byte)Math.Clamp(_chemistryLevel, 0, 255));
                cmd.Parameters.AddWithValue("@p6", _originalRecordName!);
                cmd.ExecuteNonQuery();
            }
            else
            {
                using var cmd = conn.CreateCommand();
                cmd.CommandText = @"INSERT INTO [tblChemistry] ([Record Name], [Worker 1], [Worker 2], [Chemistry Type], [Chemistry])
VALUES (?, ?, ?, ?, ?)";
                cmd.Parameters.AddWithValue("@p1", trimmedName);
                cmd.Parameters.AddWithValue("@p2", _worker1Uid);
                cmd.Parameters.AddWithValue("@p3", _worker2Uid);
                cmd.Parameters.AddWithValue("@p4", (byte)Math.Clamp(_chemistryType, 0, 255));
                cmd.Parameters.AddWithValue("@p5", (byte)Math.Clamp(_chemistryLevel, 0, 255));
                cmd.ExecuteNonQuery();
            }

            _originalRecordName = trimmedName;
            _recordName = trimmedName;
            _isDirty = false;

            if (closeAfterSave)
            {
                _back();
            }
            else
            {
                ResetForNew();
                Status = $"Saved '{trimmedName}'. Ready for a new Chemistry entry.";
            }
        }
        catch (Exception ex)
        {
            Status = "Save failed: " + ex.Message;
            PwrMessageBox.ShowError("Could not save Chemistry record.\n\n" + ex.Message, "Chemistry Editor");
        }
    }

    private void DeleteRecord()
    {
        if (!IsExistingRecord) return;
        if (!PwrMessageBox.Confirm($"Delete Chemistry record '{_originalRecordName}'?", "Delete Chemistry"))
            return;

        try
        {
            using var conn = OpenConnection(readOnly: false);
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "DELETE FROM [tblChemistry] WHERE [Record Name] = ?";
            cmd.Parameters.AddWithValue("@p1", _originalRecordName!);
            cmd.ExecuteNonQuery();
            _isDirty = false;
            _back();
        }
        catch (Exception ex)
        {
            Status = "Delete failed: " + ex.Message;
            PwrMessageBox.ShowError("Could not delete Chemistry record.\n\n" + ex.Message, "Chemistry Editor");
        }
    }

    private void CloseWithPrompt()
    {
        if (_isDirty && !PwrMessageBox.Confirm("Discard unsaved changes to this Chemistry record?", "Unsaved Changes"))
            return;
        _back();
    }

    private void ResetForNew()
    {
        _isLoading = true;
        _originalRecordName = null;
        _recordName = "";
        _worker1Uid = 0;
        _worker2Uid = 0;
        _chemistryType = 1;
        _chemistryLevel = 2;
        _isDirty = false;
        NotifyAll();
        _isLoading = false;
    }

    private void NotifyAll()
    {
        OnPropertyChanged(nameof(IsExistingRecord));
        OnPropertyChanged(nameof(ScreenSubtitle));
        OnPropertyChanged(nameof(RecordName));
        OnPropertyChanged(nameof(Worker1Uid));
        OnPropertyChanged(nameof(Worker2Uid));
        OnPropertyChanged(nameof(ChemistryType));
        OnPropertyChanged(nameof(ChemistryLevel));
        OnPropertyChanged(nameof(PairSummary));
    }

    private void MarkDirty()
    {
        if (!_isLoading) _isDirty = true;
    }

    private IReadOnlyList<WorkerOption> LoadWorkers()
    {
        var list = new List<WorkerOption> { new(0, "None") };
        try
        {
            using var conn = OpenConnection(readOnly: true);
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "SELECT [WorkerUID], [Name] FROM [tblWorker] ORDER BY [Name]";
            using var r = cmd.ExecuteReader();
            while (r.Read())
            {
                if (r.IsDBNull(0)) continue;
                var uid = Convert.ToInt32(r.GetValue(0), CultureInfo.InvariantCulture);
                var name = r.IsDBNull(1) ? $"Worker #{uid}" : Convert.ToString(r.GetValue(1), CultureInfo.InvariantCulture) ?? $"Worker #{uid}";
                list.Add(new WorkerOption(uid, name));
            }
        }
        catch { }
        return list;
    }

    private OleDbConnection OpenConnection(bool readOnly)
    {
        var builder = new OleDbConnectionStringBuilder
        {
            Provider = "Microsoft.ACE.OLEDB.12.0",
            DataSource = _databasePath
        };
        if (readOnly) builder["Mode"] = "Read";
        var conn = new OleDbConnection(builder.ConnectionString);
        conn.Open();
        return conn;
    }
}