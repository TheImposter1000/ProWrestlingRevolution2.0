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
/// Solo Database Editor ViewModel for Worker Scandals (tblScandal).
/// Columns: [Record Name] (PK), WorkerUID, ScandalType, Severity, ScandalDate, ExpiryDate, Description.
/// </summary>
public sealed class ScandalEditorViewModel : ViewModelBase
{
    public static readonly IReadOnlyList<WorkerOption> DefaultScandalTypeOptions =
    [
        new(0, "Substance / Drug Incident"),
        new(1, "Backstage Fight / Altercation"),
        new(2, "Public Controversy / Social Media"),
        new(3, "Legal Trouble / Arrest"),
        new(4, "Relationship / Personal Scandal"),
        new(5, "Financial / Contract Dispute"),
        new(6, "Other Scandal")
    ];

    public static readonly IReadOnlyList<WorkerOption> DefaultSeverityOptions =
    [
        new(0, "Minor"),
        new(1, "Moderate"),
        new(2, "Serious"),
        new(3, "Major"),
        new(4, "Career-Threatening")
    ];

    private readonly string _databasePath;
    private readonly Action _back;

    private string? _originalRecordName;
    private string _recordName = "";
    private int _workerUid;
    private int _scandalType;
    private int _severity = 2;
    private DateTime? _scandalDate = DateTime.Today;
    private DateTime? _expiryDate = DateTime.Today.AddYears(1);
    private string _description = "";
    private bool _isDirty;
    private bool _isLoading;
    private string _status = "";

    public IReadOnlyList<WorkerOption> Workers { get; }
    public IReadOnlyList<WorkerOption> ScandalTypeOptions => DefaultScandalTypeOptions;
    public IReadOnlyList<WorkerOption> SeverityOptions => DefaultSeverityOptions;

    public bool IsExistingRecord => !string.IsNullOrWhiteSpace(_originalRecordName);
    public string ScreenSubtitle => IsExistingRecord ? "EDITING SCANDAL" : "NEW SCANDAL";

    public string RecordName { get => _recordName; set { if (Set(ref _recordName, value ?? "")) MarkDirty(); } }
    public int WorkerUid { get => _workerUid; set { if (Set(ref _workerUid, value)) { OnPropertyChanged(nameof(SummaryText)); MarkDirty(); } } }
    public int ScandalType { get => _scandalType; set { if (Set(ref _scandalType, value)) { OnPropertyChanged(nameof(SummaryText)); MarkDirty(); } } }
    public int Severity { get => _severity; set { if (Set(ref _severity, value)) { OnPropertyChanged(nameof(SummaryText)); MarkDirty(); } } }
    public DateTime? ScandalDate { get => _scandalDate; set { if (Set(ref _scandalDate, value)) MarkDirty(); } }
    public DateTime? ExpiryDate { get => _expiryDate; set { if (Set(ref _expiryDate, value)) MarkDirty(); } }
    public string Description { get => _description; set { if (Set(ref _description, value ?? "")) MarkDirty(); } }

    public string SummaryText
    {
        get
        {
            var w = Workers.FirstOrDefault(x => x.Code == _workerUid)?.Label ?? "(Worker)";
            var type = ScandalTypeOptions.FirstOrDefault(x => x.Code == _scandalType)?.Label ?? "Scandal";
            var sev = SeverityOptions.FirstOrDefault(x => x.Code == _severity)?.Label ?? "Moderate";
            return $"{w}  •  {type} ({sev})";
        }
    }

    public string Status { get => _status; private set => Set(ref _status, value); }

    public ICommand AutoNameCommand { get; }
    public ICommand SaveCommand { get; }
    public ICommand SaveAndContinueCommand { get; }
    public ICommand DeleteCommand { get; }
    public ICommand BackCommand { get; }

    public ScandalEditorViewModel(string databasePath, object? recordKey, Action back)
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
            Status = "Creating a new Scandal record.";
    }

    private void ApplyAutoName()
    {
        var w = Workers.FirstOrDefault(x => x.Code == _workerUid && x.Code > 0)?.Label;
        if (string.IsNullOrWhiteSpace(w))
        {
            Status = "Select a Worker before auto-naming.";
            return;
        }
        var type = ScandalTypeOptions.FirstOrDefault(x => x.Code == _scandalType)?.Label ?? "Scandal";
        RecordName = $"{w} — {type}";
        Status = "Record name generated.";
    }

    private void LoadRecord(string recordName)
    {
        _isLoading = true;
        try
        {
            using var conn = OpenConnection(readOnly: true);
            using var cmd = conn.CreateCommand();
            cmd.CommandText = @"SELECT [Record Name], [WorkerUID], [ScandalType], [Severity], [ScandalDate], [ExpiryDate], [Description]
FROM [tblScandal] WHERE [Record Name] = ?";
            cmd.Parameters.AddWithValue("@p1", recordName);
            using var r = cmd.ExecuteReader();
            if (r.Read())
            {
                _originalRecordName = r.IsDBNull(0) ? recordName : Convert.ToString(r.GetValue(0), CultureInfo.InvariantCulture) ?? recordName;
                _recordName = _originalRecordName;
                _workerUid = r.IsDBNull(1) ? 0 : Convert.ToInt32(r.GetValue(1), CultureInfo.InvariantCulture);
                _scandalType = r.IsDBNull(2) ? 0 : Convert.ToInt32(r.GetValue(2), CultureInfo.InvariantCulture);
                _severity = r.IsDBNull(3) ? 0 : Convert.ToInt32(r.GetValue(3), CultureInfo.InvariantCulture);
                _scandalDate = r.IsDBNull(4) ? null : Convert.ToDateTime(r.GetValue(4), CultureInfo.InvariantCulture);
                _expiryDate = r.IsDBNull(5) ? null : Convert.ToDateTime(r.GetValue(5), CultureInfo.InvariantCulture);
                _description = r.IsDBNull(6) ? "" : Convert.ToString(r.GetValue(6), CultureInfo.InvariantCulture) ?? "";
                NotifyAll();
                _isDirty = false;
                Status = $"Loaded '{_recordName}'.";
            }
            else
            {
                Status = "Record not found — creating a new Scandal.";
            }
        }
        catch (Exception ex)
        {
            Status = "Load failed: " + ex.Message;
            PwrMessageBox.ShowError("Could not load Scandal record.\n\n" + ex.Message, "Scandal Editor");
        }
        finally
        {
            _isLoading = false;
        }
    }

    private void SaveRecord(bool closeAfterSave)
    {
        if (_workerUid <= 0)
        {
            PwrMessageBox.ShowWarning("Select a Worker before saving.", "Scandal Editor");
            return;
        }

        if (string.IsNullOrWhiteSpace(_recordName))
            ApplyAutoName();

        var trimmedName = _recordName.Trim();
        if (string.IsNullOrWhiteSpace(trimmedName))
        {
            PwrMessageBox.ShowWarning("Enter a Record Name before saving.", "Scandal Editor");
            return;
        }

        try
        {
            using var conn = OpenConnection(readOnly: false);

            var renaming = IsExistingRecord && !string.Equals(_originalRecordName, trimmedName, StringComparison.OrdinalIgnoreCase);
            if (!IsExistingRecord || renaming)
            {
                using var checkCmd = conn.CreateCommand();
                checkCmd.CommandText = "SELECT COUNT(*) FROM [tblScandal] WHERE [Record Name] = ?";
                checkCmd.Parameters.AddWithValue("@p1", trimmedName);
                var exists = Convert.ToInt32(checkCmd.ExecuteScalar() ?? 0, CultureInfo.InvariantCulture) > 0;
                if (exists)
                {
                    PwrMessageBox.ShowWarning($"A Scandal named '{trimmedName}' already exists.", "Scandal Editor");
                    return;
                }
            }

            if (IsExistingRecord)
            {
                using var cmd = conn.CreateCommand();
                cmd.CommandText = @"UPDATE [tblScandal]
SET [Record Name] = ?, [WorkerUID] = ?, [ScandalType] = ?, [Severity] = ?, [ScandalDate] = ?, [ExpiryDate] = ?, [Description] = ?
WHERE [Record Name] = ?";
                cmd.Parameters.AddWithValue("@p1", trimmedName);
                cmd.Parameters.AddWithValue("@p2", _workerUid);
                cmd.Parameters.AddWithValue("@p3", (byte)Math.Clamp(_scandalType, 0, 255));
                cmd.Parameters.AddWithValue("@p4", (byte)Math.Clamp(_severity, 0, 255));
                cmd.Parameters.Add("@p5", OleDbType.Date).Value = _scandalDate.HasValue ? _scandalDate.Value : DBNull.Value;
                cmd.Parameters.Add("@p6", OleDbType.Date).Value = _expiryDate.HasValue ? _expiryDate.Value : DBNull.Value;
                cmd.Parameters.AddWithValue("@p7", _description);
                cmd.Parameters.AddWithValue("@p8", _originalRecordName!);
                cmd.ExecuteNonQuery();
            }
            else
            {
                using var cmd = conn.CreateCommand();
                cmd.CommandText = @"INSERT INTO [tblScandal] ([Record Name], [WorkerUID], [ScandalType], [Severity], [ScandalDate], [ExpiryDate], [Description])
VALUES (?, ?, ?, ?, ?, ?, ?)";
                cmd.Parameters.AddWithValue("@p1", trimmedName);
                cmd.Parameters.AddWithValue("@p2", _workerUid);
                cmd.Parameters.AddWithValue("@p3", (byte)Math.Clamp(_scandalType, 0, 255));
                cmd.Parameters.AddWithValue("@p4", (byte)Math.Clamp(_severity, 0, 255));
                cmd.Parameters.Add("@p5", OleDbType.Date).Value = _scandalDate.HasValue ? _scandalDate.Value : DBNull.Value;
                cmd.Parameters.Add("@p6", OleDbType.Date).Value = _expiryDate.HasValue ? _expiryDate.Value : DBNull.Value;
                cmd.Parameters.AddWithValue("@p7", _description);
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
                Status = $"Saved '{trimmedName}'. Ready for a new Scandal.";
            }
        }
        catch (Exception ex)
        {
            Status = "Save failed: " + ex.Message;
            PwrMessageBox.ShowError("Could not save Scandal record.\n\n" + ex.Message, "Scandal Editor");
        }
    }

    private void DeleteRecord()
    {
        if (!IsExistingRecord) return;
        if (!PwrMessageBox.Confirm($"Delete Scandal '{_originalRecordName}'?", "Delete Scandal"))
            return;

        try
        {
            using var conn = OpenConnection(readOnly: false);
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "DELETE FROM [tblScandal] WHERE [Record Name] = ?";
            cmd.Parameters.AddWithValue("@p1", _originalRecordName!);
            cmd.ExecuteNonQuery();
            _isDirty = false;
            _back();
        }
        catch (Exception ex)
        {
            Status = "Delete failed: " + ex.Message;
            PwrMessageBox.ShowError("Could not delete Scandal record.\n\n" + ex.Message, "Scandal Editor");
        }
    }

    private void CloseWithPrompt()
    {
        if (_isDirty && !PwrMessageBox.Confirm("Discard unsaved changes to this Scandal?", "Unsaved Changes"))
            return;
        _back();
    }

    private void ResetForNew()
    {
        _isLoading = true;
        _originalRecordName = null;
        _recordName = "";
        _workerUid = 0;
        _scandalType = 0;
        _severity = 2;
        _scandalDate = DateTime.Today;
        _expiryDate = DateTime.Today.AddYears(1);
        _description = "";
        _isDirty = false;
        NotifyAll();
        _isLoading = false;
    }

    private void NotifyAll()
    {
        OnPropertyChanged(nameof(IsExistingRecord));
        OnPropertyChanged(nameof(ScreenSubtitle));
        OnPropertyChanged(nameof(RecordName));
        OnPropertyChanged(nameof(WorkerUid));
        OnPropertyChanged(nameof(ScandalType));
        OnPropertyChanged(nameof(Severity));
        OnPropertyChanged(nameof(ScandalDate));
        OnPropertyChanged(nameof(ExpiryDate));
        OnPropertyChanged(nameof(Description));
        OnPropertyChanged(nameof(SummaryText));
    }

    private void MarkDirty() { if (!_isLoading) _isDirty = true; }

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