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
/// Solo Database Editor ViewModel for Injury History (tblInjuryHistory).
/// Columns: UID (PK), [Record Name], WorkerUID, InjuryUID, InjuryDate, CausedBy.
/// </summary>
public sealed class InjuryHistoryEditorViewModel : ViewModelBase
{
    private readonly string _databasePath;
    private readonly Action _back;

    private int? _uid;
    private string _recordName = "";
    private int _workerUid;
    private int _injuryUid;
    private DateTime? _injuryDate = DateTime.Today;
    private int _causedByUid;
    private bool _isDirty;
    private bool _isLoading;
    private string _status = "";

    public IReadOnlyList<WorkerOption> Workers { get; }
    public IReadOnlyList<WorkerOption> CausedByWorkers { get; }
    public IReadOnlyList<WorkerOption> Injuries { get; }

    public bool IsExistingRecord => _uid.HasValue;
    public string ScreenSubtitle => IsExistingRecord ? $"EDITING INJURY HISTORY #{_uid}" : "NEW INJURY HISTORY";

    public string RecordName { get => _recordName; set { if (Set(ref _recordName, value ?? "")) MarkDirty(); } }

    public int WorkerUid
    {
        get => _workerUid;
        set { if (Set(ref _workerUid, value)) { OnPropertyChanged(nameof(SummaryText)); MarkDirty(); } }
    }

    public int InjuryUid
    {
        get => _injuryUid;
        set { if (Set(ref _injuryUid, value)) { OnPropertyChanged(nameof(SummaryText)); MarkDirty(); } }
    }

    public DateTime? InjuryDate
    {
        get => _injuryDate;
        set { if (Set(ref _injuryDate, value)) { OnPropertyChanged(nameof(SummaryText)); MarkDirty(); } }
    }

    public int CausedByUid
    {
        get => _causedByUid;
        set { if (Set(ref _causedByUid, value)) { OnPropertyChanged(nameof(SummaryText)); MarkDirty(); } }
    }

    public string SummaryText
    {
        get
        {
            var w = Workers.FirstOrDefault(x => x.Code == _workerUid)?.Label ?? "(Worker)";
            var inj = Injuries.FirstOrDefault(x => x.Code == _injuryUid)?.Label ?? "(Injury)";
            var d = _injuryDate.HasValue ? _injuryDate.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) : "No Date";
            var by = _causedByUid > 0 ? $"  •  Caused by {CausedByWorkers.FirstOrDefault(x => x.Code == _causedByUid)?.Label}" : "";
            return $"{w}  •  {inj} ({d}){by}";
        }
    }

    public string Status { get => _status; private set => Set(ref _status, value); }

    public ICommand AutoNameCommand { get; }
    public ICommand SaveCommand { get; }
    public ICommand SaveAndContinueCommand { get; }
    public ICommand DeleteCommand { get; }
    public ICommand BackCommand { get; }

    public InjuryHistoryEditorViewModel(string databasePath, object? recordKey, Action back)
    {
        _databasePath = AccessDatabaseService.ValidateMdbPath(databasePath);
        _back = back;

        Workers = LoadLookup("SELECT [WorkerUID], [Name] FROM [tblWorker] ORDER BY [Name]", "None", "Worker");
        CausedByWorkers = LoadLookup("SELECT [WorkerUID], [Name] FROM [tblWorker] ORDER BY [Name]", "None / Accidental", "Worker");
        Injuries = LoadLookup("SELECT [UID], [InjuryName] FROM [tblInjury] ORDER BY [InjuryName]", "None", "Injury");

        AutoNameCommand = new RelayCommand(ApplyAutoName);
        SaveCommand = new RelayCommand(() => SaveRecord(closeAfterSave: true));
        SaveAndContinueCommand = new RelayCommand(() => SaveRecord(closeAfterSave: false));
        DeleteCommand = new RelayCommand(DeleteRecord);
        BackCommand = new RelayCommand(CloseWithPrompt);

        if (recordKey is not null && int.TryParse(Convert.ToString(recordKey, CultureInfo.InvariantCulture), NumberStyles.Integer, CultureInfo.InvariantCulture, out var uid) && uid > 0)
            LoadRecord(uid);
        else
            Status = "Creating a new Injury History record.";
    }

    private void ApplyAutoName()
    {
        var w = Workers.FirstOrDefault(x => x.Code == _workerUid && x.Code > 0)?.Label;
        var inj = Injuries.FirstOrDefault(x => x.Code == _injuryUid && x.Code > 0)?.Label;
        if (string.IsNullOrWhiteSpace(w))
        {
            Status = "Select a Worker before auto-naming.";
            return;
        }
        RecordName = string.IsNullOrWhiteSpace(inj) ? w : $"{w} — {inj}";
        Status = "Record name generated.";
    }

    private void LoadRecord(int uid)
    {
        _isLoading = true;
        try
        {
            using var conn = OpenConnection(readOnly: true);
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "SELECT [UID], [Record Name], [WorkerUID], [InjuryUID], [InjuryDate], [CausedBy] FROM [tblInjuryHistory] WHERE [UID] = ?";
            cmd.Parameters.AddWithValue("@p1", uid);
            using var r = cmd.ExecuteReader();
            if (r.Read())
            {
                _uid = uid;
                _recordName = r.IsDBNull(1) ? "" : Convert.ToString(r.GetValue(1), CultureInfo.InvariantCulture) ?? "";
                _workerUid = r.IsDBNull(2) ? 0 : Convert.ToInt32(r.GetValue(2), CultureInfo.InvariantCulture);
                _injuryUid = r.IsDBNull(3) ? 0 : Convert.ToInt32(r.GetValue(3), CultureInfo.InvariantCulture);
                _injuryDate = r.IsDBNull(4) ? null : Convert.ToDateTime(r.GetValue(4), CultureInfo.InvariantCulture);
                _causedByUid = r.IsDBNull(5) ? 0 : Convert.ToInt32(r.GetValue(5), CultureInfo.InvariantCulture);
                NotifyAll();
                _isDirty = false;
                Status = $"Loaded '{_recordName}'.";
            }
            else
            {
                Status = "Record not found — creating a new Injury History entry.";
            }
        }
        catch (Exception ex)
        {
            Status = "Load failed: " + ex.Message;
            PwrMessageBox.ShowError("Could not load Injury History record.\n\n" + ex.Message, "Injury History");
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
            PwrMessageBox.ShowWarning("Select an Injured Worker before saving.", "Injury History");
            return;
        }

        if (_injuryUid <= 0)
        {
            PwrMessageBox.ShowWarning("Select an Injury before saving.", "Injury History");
            return;
        }

        if (string.IsNullOrWhiteSpace(_recordName))
            ApplyAutoName();

        var trimmedName = _recordName.Trim();
        if (string.IsNullOrWhiteSpace(trimmedName))
        {
            PwrMessageBox.ShowWarning("Enter a Record Name before saving.", "Injury History");
            return;
        }

        try
        {
            using var conn = OpenConnection(readOnly: false);

            if (IsExistingRecord)
            {
                using var cmd = conn.CreateCommand();
                cmd.CommandText = @"UPDATE [tblInjuryHistory]
SET [Record Name] = ?, [WorkerUID] = ?, [InjuryUID] = ?, [InjuryDate] = ?, [CausedBy] = ?
WHERE [UID] = ?";
                cmd.Parameters.AddWithValue("@p1", trimmedName);
                cmd.Parameters.AddWithValue("@p2", _workerUid);
                cmd.Parameters.AddWithValue("@p3", _injuryUid);
                cmd.Parameters.Add("@p4", OleDbType.Date).Value = _injuryDate.HasValue ? _injuryDate.Value : DBNull.Value;
                cmd.Parameters.AddWithValue("@p5", _causedByUid);
                cmd.Parameters.AddWithValue("@p6", _uid!.Value);
                cmd.ExecuteNonQuery();
            }
            else
            {
                var nextUid = NextUid(conn);
                using var cmd = conn.CreateCommand();
                cmd.CommandText = @"INSERT INTO [tblInjuryHistory] ([UID], [Record Name], [WorkerUID], [InjuryUID], [InjuryDate], [CausedBy])
VALUES (?, ?, ?, ?, ?, ?)";
                cmd.Parameters.AddWithValue("@p0", nextUid);
                cmd.Parameters.AddWithValue("@p1", trimmedName);
                cmd.Parameters.AddWithValue("@p2", _workerUid);
                cmd.Parameters.AddWithValue("@p3", _injuryUid);
                cmd.Parameters.Add("@p4", OleDbType.Date).Value = _injuryDate.HasValue ? _injuryDate.Value : DBNull.Value;
                cmd.Parameters.AddWithValue("@p5", _causedByUid);
                cmd.ExecuteNonQuery();
                _uid = nextUid;
            }

            _recordName = trimmedName;
            _isDirty = false;

            if (closeAfterSave)
            {
                _back();
            }
            else
            {
                ResetForNew();
                Status = $"Saved '{trimmedName}'. Ready for a new Injury History entry.";
            }
        }
        catch (Exception ex)
        {
            Status = "Save failed: " + ex.Message;
            PwrMessageBox.ShowError("Could not save Injury History record.\n\n" + ex.Message, "Injury History");
        }
    }

    private void DeleteRecord()
    {
        if (!IsExistingRecord) return;
        if (!PwrMessageBox.Confirm($"Delete Injury History '{_recordName}'?", "Delete Injury History"))
            return;

        try
        {
            using var conn = OpenConnection(readOnly: false);
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "DELETE FROM [tblInjuryHistory] WHERE [UID] = ?";
            cmd.Parameters.AddWithValue("@p1", _uid!.Value);
            cmd.ExecuteNonQuery();
            _isDirty = false;
            _back();
        }
        catch (Exception ex)
        {
            Status = "Delete failed: " + ex.Message;
            PwrMessageBox.ShowError("Could not delete Injury History record.\n\n" + ex.Message, "Injury History");
        }
    }

    private void CloseWithPrompt()
    {
        if (_isDirty && !PwrMessageBox.Confirm("Discard unsaved changes to this Injury History record?", "Unsaved Changes"))
            return;
        _back();
    }

    private void ResetForNew()
    {
        _isLoading = true;
        _uid = null;
        _recordName = "";
        _workerUid = 0;
        _injuryUid = 0;
        _injuryDate = DateTime.Today;
        _causedByUid = 0;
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
        OnPropertyChanged(nameof(InjuryUid));
        OnPropertyChanged(nameof(InjuryDate));
        OnPropertyChanged(nameof(CausedByUid));
        OnPropertyChanged(nameof(SummaryText));
    }

    private void MarkDirty() { if (!_isLoading) _isDirty = true; }

    private static int NextUid(OleDbConnection conn)
    {
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT MAX([UID]) FROM [tblInjuryHistory]";
        var val = cmd.ExecuteScalar();
        return val is null || val == DBNull.Value ? 1 : Convert.ToInt32(val, CultureInfo.InvariantCulture) + 1;
    }

    private IReadOnlyList<WorkerOption> LoadLookup(string sql, string zeroLabel, string fallbackPrefix)
    {
        var list = new List<WorkerOption> { new(0, zeroLabel) };
        try
        {
            using var conn = OpenConnection(readOnly: true);
            using var cmd = conn.CreateCommand();
            cmd.CommandText = sql;
            using var r = cmd.ExecuteReader();
            while (r.Read())
            {
                if (r.IsDBNull(0)) continue;
                var uid = Convert.ToInt32(r.GetValue(0), CultureInfo.InvariantCulture);
                var name = r.IsDBNull(1) ? $"{fallbackPrefix} #{uid}" : Convert.ToString(r.GetValue(1), CultureInfo.InvariantCulture) ?? $"{fallbackPrefix} #{uid}";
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