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
/// Solo Database Editor ViewModel for Starting Absences (tblStartAway).
/// </summary>
public sealed class StartAwayEditorViewModel : ViewModelBase
{
    public static readonly IReadOnlyList<WorkerOption> AbsenceReasonOptions =
    [
        new(1, "On Hiatus"),
        new(2, "Filming Movie"),
        new(3, "Filming TV Show"),
        new(4, "On Tour (Music)"),
        new(5, "MMA Fight Camp / Bout"),
        new(6, "Boxing Fight Camp / Bout"),
        new(7, "Political Campaign"),
        new(8, "Military Service"),
        new(9, "Personal Reasons"),
        new(10, "Rehab"),
        new(11, "In Prison"),
        new(12, "Maternity / Paternity Leave"),
        new(13, "Suspended"),
        new(14, "Other (Custom)")
    ];

    public static readonly IReadOnlyList<WorkerOption> AbsenceExpiresOptions =
    [
        new(0, "Never (Indefinite)"),
        new(1, "On Expiry Date"),
        new(2, "Randomly After Expiry Date")
    ];

    private readonly string _databasePath;
    private readonly Action _back;
    private string? _originalRecordName;
    private string _recordName = "";
    private int _selectedWorkerUid;
    private int _reason = 1;
    private string _reasonName = "";
    private int _expires = 1;
    private DateTime? _expiryDate;
    private bool _isDirty;
    private string _status = "";

    public IReadOnlyList<WorkerOption> Workers { get; }
    public IReadOnlyList<WorkerOption> ReasonOptions => AbsenceReasonOptions;
    public IReadOnlyList<WorkerOption> ExpiresOptions => AbsenceExpiresOptions;

    public bool IsExistingRecord => !string.IsNullOrWhiteSpace(_originalRecordName);
    public string ScreenSubtitle => IsExistingRecord ? $"EDITING: {_originalRecordName}" : "NEW STARTING ABSENCE";
    public bool IsExpiryDateEnabled => _expires > 0;

    public string RecordName
    {
        get => _recordName;
        set { if (Set(ref _recordName, value ?? "")) MarkDirty(); }
    }

    public int SelectedWorkerUid
    {
        get => _selectedWorkerUid;
        set { if (Set(ref _selectedWorkerUid, value)) MarkDirty(); }
    }

    public int Reason
    {
        get => _reason;
        set { if (Set(ref _reason, value)) MarkDirty(); }
    }

    public string ReasonName
    {
        get => _reasonName;
        set { if (Set(ref _reasonName, value ?? "")) MarkDirty(); }
    }

    public int Expires
    {
        get => _expires;
        set
        {
            if (!Set(ref _expires, value)) return;
            if (_expires == 0 && _expiryDate is not null)
            {
                _expiryDate = null;
                OnPropertyChanged(nameof(ExpiryDate));
            }
            OnPropertyChanged(nameof(IsExpiryDateEnabled));
            MarkDirty();
        }
    }

    public DateTime? ExpiryDate
    {
        get => _expiryDate;
        set { if (Set(ref _expiryDate, value)) MarkDirty(); }
    }

    public string Status
    {
        get => _status;
        private set => Set(ref _status, value);
    }

    public ICommand SaveCommand { get; }
    public ICommand SaveAndContinueCommand { get; }
    public ICommand DeleteCommand { get; }
    public ICommand BackCommand { get; }

    public StartAwayEditorViewModel(string databasePath, object? recordKey, Action back)
    {
        _databasePath = AccessDatabaseService.ValidateMdbPath(databasePath);
        _back = back;

        Workers = LoadWorkers();

        SaveCommand = new RelayCommand(() => SaveRecord(closeAfterSave: true));
        SaveAndContinueCommand = new RelayCommand(() => SaveRecord(closeAfterSave: false));
        DeleteCommand = new RelayCommand(DeleteRecord);
        BackCommand = new RelayCommand(RequestBack);

        var keyText = recordKey is null ? null : Convert.ToString(recordKey, CultureInfo.InvariantCulture);
        if (!string.IsNullOrWhiteSpace(keyText))
            LoadRecord(keyText);
        else
            ResetForNewEntry();
    }

    private void MarkDirty() => _isDirty = true;

    private OleDbConnection OpenConnection(bool readOnly)
    {
        var builder = new OleDbConnectionStringBuilder
        {
            Provider = "Microsoft.ACE.OLEDB.12.0",
            DataSource = _databasePath
        };
        if (readOnly) builder["Mode"] = "Read";
        var connection = new OleDbConnection(builder.ConnectionString);
        connection.Open();
        return connection;
    }

    private IReadOnlyList<WorkerOption> LoadWorkers()
    {
        var list = new List<WorkerOption> { new(0, "(Select Worker)") };
        using var connection = OpenConnection(readOnly: true);
        using var cmd = connection.CreateCommand();
        cmd.CommandText = "SELECT [WorkerUID], [Name] FROM [tblWorker] ORDER BY [Name]";
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            if (reader.IsDBNull(0)) continue;
            var uid = Convert.ToInt32(reader.GetValue(0), CultureInfo.InvariantCulture);
            var name = reader.IsDBNull(1) ? $"Worker #{uid}" : Convert.ToString(reader.GetValue(1), CultureInfo.InvariantCulture) ?? $"Worker #{uid}";
            list.Add(new WorkerOption(uid, name));
        }
        return list.ToArray();
    }

    private void LoadRecord(string recordNameKey)
    {
        using var connection = OpenConnection(readOnly: true);
        using var cmd = connection.CreateCommand();
        cmd.CommandText = "SELECT [Record Name], [WorkerUID], [Reason], [Reason Name], [Expires], [ExpiryDate] FROM [tblStartAway] WHERE [Record Name] = ?";
        cmd.Parameters.Add(new OleDbParameter("@pName", OleDbType.VarWChar) { Value = recordNameKey });

        using var reader = cmd.ExecuteReader();
        if (!reader.Read())
        {
            ResetForNewEntry();
            Status = $"Starting Absence '{recordNameKey}' was not found. Ready to create a new entry.";
            return;
        }

        _originalRecordName = reader.IsDBNull(0) ? recordNameKey : Convert.ToString(reader.GetValue(0), CultureInfo.InvariantCulture) ?? recordNameKey;
        _recordName = _originalRecordName;
        _selectedWorkerUid = reader.IsDBNull(1) ? 0 : Convert.ToInt32(reader.GetValue(1), CultureInfo.InvariantCulture);
        _reason = reader.IsDBNull(2) ? 1 : Convert.ToInt32(reader.GetValue(2), CultureInfo.InvariantCulture);
        _reasonName = reader.IsDBNull(3) ? "" : Convert.ToString(reader.GetValue(3), CultureInfo.InvariantCulture) ?? "";
        _expires = reader.IsDBNull(4) ? 0 : Convert.ToInt32(reader.GetValue(4), CultureInfo.InvariantCulture);
        _expiryDate = reader.IsDBNull(5) ? null : Convert.ToDateTime(reader.GetValue(5), CultureInfo.InvariantCulture);

        _isDirty = false;
        NotifyAllFieldProperties();
        Status = $"Loaded '{_recordName}'.";
    }

    private void ResetForNewEntry()
    {
        _originalRecordName = null;
        _recordName = "";
        _selectedWorkerUid = 0;
        _reason = 1;
        _reasonName = "";
        _expires = 1;
        _expiryDate = null;

        _isDirty = false;
        NotifyAllFieldProperties();
    }

    private void NotifyAllFieldProperties()
    {
        OnPropertyChanged(nameof(IsExistingRecord));
        OnPropertyChanged(nameof(ScreenSubtitle));
        OnPropertyChanged(nameof(RecordName));
        OnPropertyChanged(nameof(SelectedWorkerUid));
        OnPropertyChanged(nameof(Reason));
        OnPropertyChanged(nameof(ReasonName));
        OnPropertyChanged(nameof(Expires));
        OnPropertyChanged(nameof(ExpiryDate));
        OnPropertyChanged(nameof(IsExpiryDateEnabled));
    }

    private void SaveRecord(bool closeAfterSave)
    {
        if (_selectedWorkerUid <= 0)
        {
            PwrMessageBox.ShowWarning("Please select a Worker before saving.", "Starting Absences");
            return;
        }

        var trimmedName = _recordName.Trim();
        if (string.IsNullOrWhiteSpace(trimmedName))
        {
            var workerLabel = Workers.FirstOrDefault(w => w.Code == _selectedWorkerUid)?.Label ?? "Worker";
            var reasonLabel = !string.IsNullOrWhiteSpace(_reasonName)
                ? _reasonName.Trim()
                : ReasonOptions.FirstOrDefault(r => r.Code == _reason)?.Label ?? "Away";
            trimmedName = $"{workerLabel} - {reasonLabel}";
        }

        if (_expires > 0 && !_expiryDate.HasValue)
        {
            PwrMessageBox.ShowWarning("Please select an Expiry Date, or set Expires to Never (Indefinite).", "Starting Absences");
            return;
        }

        _recordName = trimmedName;
        OnPropertyChanged(nameof(RecordName));

        try
        {
            using var connection = OpenConnection(readOnly: false);

            var isRename = IsExistingRecord && !string.Equals(_originalRecordName, trimmedName, StringComparison.OrdinalIgnoreCase);
            if (!IsExistingRecord || isRename)
            {
                using var dupCmd = connection.CreateCommand();
                dupCmd.CommandText = "SELECT COUNT(*) FROM [tblStartAway] WHERE [Record Name] = ?";
                dupCmd.Parameters.Add(new OleDbParameter("@pCheck", OleDbType.VarWChar) { Value = trimmedName });
                var count = Convert.ToInt32(dupCmd.ExecuteScalar(), CultureInfo.InvariantCulture);
                if (count > 0)
                {
                    PwrMessageBox.ShowMessage($"A Starting Absence named '{trimmedName}' already exists.", "Starting Absences");
                    return;
                }
            }

            if (IsExistingRecord)
            {
                using var cmd = connection.CreateCommand();
                cmd.CommandText = """
                    UPDATE [tblStartAway]
                    SET [Record Name] = ?, [WorkerUID] = ?, [Reason] = ?, [Reason Name] = ?, [Expires] = ?, [ExpiryDate] = ?
                    WHERE [Record Name] = ?
                    """;
                AddValueParameters(cmd, trimmedName);
                cmd.Parameters.Add(new OleDbParameter("@pOrigName", OleDbType.VarWChar) { Value = _originalRecordName! });
                cmd.ExecuteNonQuery();

                _originalRecordName = trimmedName;
            }
            else
            {
                using var cmd = connection.CreateCommand();
                cmd.CommandText = """
                    INSERT INTO [tblStartAway] ([Record Name], [WorkerUID], [Reason], [Reason Name], [Expires], [ExpiryDate])
                    VALUES (?, ?, ?, ?, ?, ?)
                    """;
                AddValueParameters(cmd, trimmedName);
                cmd.ExecuteNonQuery();

                _originalRecordName = trimmedName;
            }

            _isDirty = false;

            if (closeAfterSave)
            {
                _back();
            }
            else
            {
                var savedLabel = trimmedName;
                ResetForNewEntry();
                Status = $"Saved '{savedLabel}'. Ready for next Starting Absence.";
            }
        }
        catch (Exception ex)
        {
            Status = "Save failed: " + ex.Message;
            PwrMessageBox.ShowError("Unable to save Starting Absence.\n\n" + ex.Message, "Starting Absences");
        }
    }

    private void AddValueParameters(OleDbCommand cmd, string recordName)
    {
        cmd.Parameters.Add(new OleDbParameter("@pRecordName", OleDbType.VarWChar) { Value = recordName });
        cmd.Parameters.Add(new OleDbParameter("@pWorkerUid", OleDbType.Integer) { Value = _selectedWorkerUid });
        cmd.Parameters.Add(new OleDbParameter("@pReason", OleDbType.UnsignedTinyInt) { Value = (byte)Math.Clamp(_reason, 0, 255) });
        cmd.Parameters.Add(new OleDbParameter("@pReasonName", OleDbType.VarWChar)
        {
            Value = string.IsNullOrWhiteSpace(_reasonName) ? DBNull.Value : _reasonName.Trim()
        });
        cmd.Parameters.Add(new OleDbParameter("@pExpires", OleDbType.UnsignedTinyInt) { Value = (byte)Math.Clamp(_expires, 0, 255) });
        cmd.Parameters.Add(new OleDbParameter("@pExpiryDate", OleDbType.Date)
        {
            Value = _expires > 0 && _expiryDate.HasValue ? _expiryDate.Value.Date : DBNull.Value
        });
    }

    private void DeleteRecord()
    {
        if (!IsExistingRecord) return;

        var confirmed = PwrMessageBox.Confirm(
            $"Delete Starting Absence '{_originalRecordName}' from the database?",
            "Delete Starting Absence");
        if (!confirmed) return;

        try
        {
            using var connection = OpenConnection(readOnly: false);
            using var cmd = connection.CreateCommand();
            cmd.CommandText = "DELETE FROM [tblStartAway] WHERE [Record Name] = ?";
            cmd.Parameters.Add(new OleDbParameter("@pOrigName", OleDbType.VarWChar) { Value = _originalRecordName! });
            cmd.ExecuteNonQuery();

            _isDirty = false;
            _back();
        }
        catch (Exception ex)
        {
            Status = "Delete failed: " + ex.Message;
            PwrMessageBox.ShowError("Unable to delete Starting Absence.\n\n" + ex.Message, "Starting Absences");
        }
    }

    private void RequestBack()
    {
        if (_isDirty)
        {
            var discard = PwrMessageBox.Confirm(
                "You have unsaved changes. Discard them and return to the Database Editor?",
                "Unsaved Changes");
            if (!discard) return;
        }

        _back();
    }
}