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
/// Solo Database Editor ViewModel for Mask & Hair History (tblMaskHairHistory) on Generic_Screen #2.
/// Covers all 11 columns: UID, [Record Name], Worker, WorkerAKA, Victor, VictorAKA, Event, LossDate, Type, MaskOwner, MaskPrestige.
/// </summary>
public sealed class MaskHairHistoryEditorViewModel : ViewModelBase
{
    public static readonly IReadOnlyList<WorkerOption> DefaultLossTypeOptions = DatabaseClassificationCatalog.MaskHairHistory.DefaultLossTypeOptions;

    private readonly string _databasePath;
    private readonly Action _back;

    private int? _uid;
    private string _recordName = "";
    private int _workerUid;
    private string _workerAka = "";
    private int _victorUid;
    private string _victorAka = "";
    private int _eventUid;
    private DateTime? _lossDate = DateTime.Today;
    private int _lossType;
    private int _maskOwnerUid;
    private string _maskPrestige = "50";

    private bool _isDirty;
    private bool _isLoading;
    private string _status = "";

    public IReadOnlyList<WorkerOption> LossTypeOptions => DefaultLossTypeOptions;
    public IReadOnlyList<WorkerOption> Workers { get; }
    public IReadOnlyList<WorkerOption> Events { get; }

    public bool IsExistingRecord => _uid.HasValue;
    public string ScreenSubtitle => IsExistingRecord ? $"EDITING HISTORY #{_uid}" : "NEW MASK & HAIR HISTORY";
    public bool IsMaskLoss => _lossType == 0;

    public string RecordName { get => _recordName; set { if (Set(ref _recordName, value ?? "")) MarkDirty(); } }

    public int WorkerUid
    {
        get => _workerUid;
        set { if (Set(ref _workerUid, value)) { OnPropertyChanged(nameof(SummaryText)); MarkDirty(); } }
    }

    public string WorkerAka
    {
        get => _workerAka;
        set { if (Set(ref _workerAka, value ?? "")) { OnPropertyChanged(nameof(SummaryText)); MarkDirty(); } }
    }

    public int VictorUid
    {
        get => _victorUid;
        set { if (Set(ref _victorUid, value)) { OnPropertyChanged(nameof(SummaryText)); MarkDirty(); } }
    }

    public string VictorAka
    {
        get => _victorAka;
        set { if (Set(ref _victorAka, value ?? "")) { OnPropertyChanged(nameof(SummaryText)); MarkDirty(); } }
    }

    public int EventUid
    {
        get => _eventUid;
        set { if (Set(ref _eventUid, value)) { OnPropertyChanged(nameof(SummaryText)); MarkDirty(); } }
    }

    public DateTime? LossDate
    {
        get => _lossDate;
        set { if (Set(ref _lossDate, value)) { OnPropertyChanged(nameof(SummaryText)); MarkDirty(); } }
    }

    public int LossType
    {
        get => _lossType;
        set
        {
            if (Set(ref _lossType, value))
            {
                OnPropertyChanged(nameof(IsMaskLoss));
                OnPropertyChanged(nameof(SummaryText));
                MarkDirty();
            }
        }
    }

    public int MaskOwnerUid
    {
        get => _maskOwnerUid;
        set { if (Set(ref _maskOwnerUid, value)) { OnPropertyChanged(nameof(SummaryText)); MarkDirty(); } }
    }

    public string MaskPrestige
    {
        get => _maskPrestige;
        set { if (Set(ref _maskPrestige, value ?? "")) { OnPropertyChanged(nameof(SummaryText)); MarkDirty(); } }
    }

    public string SummaryText
    {
        get
        {
            var loser = !string.IsNullOrWhiteSpace(_workerAka)
                ? _workerAka.Trim()
                : (Workers.FirstOrDefault(x => x.Code == _workerUid && (x.Code ?? 0) > 0)?.Label ?? "(Worker)");
            var victor = !string.IsNullOrWhiteSpace(_victorAka)
                ? _victorAka.Trim()
                : (Workers.FirstOrDefault(x => x.Code == _victorUid && (x.Code ?? 0) > 0)?.Label ?? "(Victor)");
            var kind = LossTypeOptions.FirstOrDefault(x => x.Code == _lossType)?.Label ?? "Mask";
            var dateStr = _lossDate.HasValue ? _lossDate.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) : "No Date";
            var evt = Events.FirstOrDefault(x => x.Code == _eventUid && (x.Code ?? 0) > 0)?.Label;
            var evtPart = string.IsNullOrWhiteSpace(evt) ? "" : $" at {evt}";
            var prestigePart = _lossType == 0 ? $"  •  Mask Prestige: {ParseByte(_maskPrestige)}" : "";
            return $"{loser} lost {kind} to {victor}{evtPart} ({dateStr}){prestigePart}";
        }
    }

    public string Status { get => _status; private set => Set(ref _status, value); }

    public ICommand AutoNameCommand { get; }
    public ICommand SaveCommand { get; }
    public ICommand SaveAndContinueCommand { get; }
    public ICommand DeleteCommand { get; }
    public ICommand BackCommand { get; }

    public MaskHairHistoryEditorViewModel(string databasePath, object? recordKey, Action back)
    {
        _databasePath = AccessDatabaseService.ValidateMdbPath(databasePath);
        _back = back;

        Workers = LoadWorkers();
        Events = LoadEvents();

        AutoNameCommand = new RelayCommand(GenerateRecordName);
        SaveCommand = new RelayCommand(() => SaveRecord(closeAfterSave: true));
        SaveAndContinueCommand = new RelayCommand(() => SaveRecord(closeAfterSave: false));
        DeleteCommand = new RelayCommand(DeleteRecord);
        BackCommand = new RelayCommand(CloseWithPrompt);

        if (recordKey is not null && int.TryParse(Convert.ToString(recordKey, CultureInfo.InvariantCulture), NumberStyles.Integer, CultureInfo.InvariantCulture, out var uid) && uid > 0)
            LoadRecord(uid);
        else
            Status = "Creating a new Mask & Hair History record.";
    }

    private IReadOnlyList<WorkerOption> LoadWorkers()
    {
        var list = new List<WorkerOption> { new(0, "None / Unspecified") };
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

    private IReadOnlyList<WorkerOption> LoadEvents()
    {
        var list = new List<WorkerOption> { new(0, "None / Independent Show") };
        try
        {
            using var conn = OpenConnection(readOnly: true);
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "SELECT [UID], [Name] FROM [tblEvent] ORDER BY [Name]";
            using var r = cmd.ExecuteReader();
            while (r.Read())
            {
                if (r.IsDBNull(0)) continue;
                var uid = Convert.ToInt32(r.GetValue(0), CultureInfo.InvariantCulture);
                var name = r.IsDBNull(1) ? $"Event #{uid}" : Convert.ToString(r.GetValue(1), CultureInfo.InvariantCulture) ?? $"Event #{uid}";
                list.Add(new WorkerOption(uid, name));
            }
        }
        catch { }
        return list;
    }

    private void GenerateRecordName()
    {
        var loser = !string.IsNullOrWhiteSpace(_workerAka)
            ? _workerAka.Trim()
            : (Workers.FirstOrDefault(x => x.Code == _workerUid && (x.Code ?? 0) > 0)?.Label ?? "Worker");
        var victor = !string.IsNullOrWhiteSpace(_victorAka)
            ? _victorAka.Trim()
            : (Workers.FirstOrDefault(x => x.Code == _victorUid && (x.Code ?? 0) > 0)?.Label ?? "Victor");
        var kind = LossTypeOptions.FirstOrDefault(x => x.Code == _lossType)?.Label ?? "Mask";
        var year = _lossDate.HasValue ? $" ({_lossDate.Value.Year})" : "";
        RecordName = $"{loser} lost {kind} to {victor}{year}";
    }

    private void LoadRecord(int uid)
    {
        _isLoading = true;
        try
        {
            using var conn = OpenConnection(readOnly: true);
            using var cmd = conn.CreateCommand();
            cmd.CommandText = """
                SELECT [UID], [Record Name], [Worker], [WorkerAKA], [Victor], [VictorAKA],
                       [Event], [LossDate], [Type], [MaskOwner], [MaskPrestige]
                FROM [tblMaskHairHistory]
                WHERE [UID] = ?
                """;
            cmd.Parameters.Add("@p1", OleDbType.Integer).Value = uid;

            using var r = cmd.ExecuteReader();
            if (!r.Read())
            {
                Status = $"Mask & Hair History #{uid} was not found.";
                return;
            }

            static int ReadInt(OleDbDataReader rd, int i) => rd.IsDBNull(i) ? 0 : Convert.ToInt32(rd.GetValue(i), CultureInfo.InvariantCulture);
            static string ReadStr(OleDbDataReader rd, int i) => rd.IsDBNull(i) ? "" : Convert.ToString(rd.GetValue(i), CultureInfo.InvariantCulture) ?? "";
            static DateTime? ReadDate(OleDbDataReader rd, int i) => rd.IsDBNull(i) ? null : Convert.ToDateTime(rd.GetValue(i), CultureInfo.InvariantCulture);

            _uid = uid;
            _recordName = ReadStr(r, 1);
            _workerUid = ReadInt(r, 2);
            _workerAka = ReadStr(r, 3);
            _victorUid = ReadInt(r, 4);
            _victorAka = ReadStr(r, 5);
            _eventUid = ReadInt(r, 6);
            _lossDate = ReadDate(r, 7);
            _lossType = ReadInt(r, 8);
            _maskOwnerUid = ReadInt(r, 9);
            _maskPrestige = ReadInt(r, 10).ToString(CultureInfo.InvariantCulture);

            _isDirty = false;
            NotifyAll();
            Status = $"Loaded Mask & Hair History #{uid}.";
        }
        catch (Exception ex)
        {
            Status = "Failed to load Mask & Hair History: " + ex.Message;
            PwrMessageBox.ShowError("Unable to load Mask & Hair History.\n\n" + ex.Message, "Mask & Hair History");
        }
        finally
        {
            _isLoading = false;
        }
    }

    private void SaveRecord(bool closeAfterSave)
    {
        if (string.IsNullOrWhiteSpace(_recordName))
            GenerateRecordName();

        var name = _recordName.Trim();
        if (string.IsNullOrWhiteSpace(name))
        {
            PwrMessageBox.ShowWarning("Enter a Record Name before saving.", "Mask & Hair History");
            return;
        }

        if (_workerUid <= 0)
        {
            PwrMessageBox.ShowWarning("Select the Worker who lost their mask or hair before saving.", "Mask & Hair History");
            return;
        }

        try
        {
            using var conn = OpenConnection(readOnly: false);
            if (_uid.HasValue)
            {
                using var cmd = conn.CreateCommand();
                cmd.CommandText = """
                    UPDATE [tblMaskHairHistory] SET
                        [Record Name] = ?, [Worker] = ?, [WorkerAKA] = ?, [Victor] = ?, [VictorAKA] = ?,
                        [Event] = ?, [LossDate] = ?, [Type] = ?, [MaskOwner] = ?, [MaskPrestige] = ?
                    WHERE [UID] = ?
                    """;
                AddPayloadParameters(cmd, name);
                cmd.Parameters.Add("@uid", OleDbType.Integer).Value = _uid.Value;
                cmd.ExecuteNonQuery();
            }
            else
            {
                var nextUid = NextTableUid(conn);
                using var cmd = conn.CreateCommand();
                cmd.CommandText = """
                    INSERT INTO [tblMaskHairHistory] (
                        [UID], [Record Name], [Worker], [WorkerAKA], [Victor], [VictorAKA],
                        [Event], [LossDate], [Type], [MaskOwner], [MaskPrestige]
                    ) VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?)
                    """;
                cmd.Parameters.Add("@uid", OleDbType.Integer).Value = nextUid;
                AddPayloadParameters(cmd, name);
                cmd.ExecuteNonQuery();
                _uid = nextUid;
            }

            _isDirty = false;
            if (closeAfterSave)
            {
                _back();
            }
            else
            {
                ResetForNew();
                Status = "Saved. Ready to add another Mask & Hair History record.";
            }
        }
        catch (Exception ex)
        {
            Status = "Save failed: " + ex.Message;
            PwrMessageBox.ShowError("Unable to save Mask & Hair History.\n\n" + ex.Message, "Mask & Hair History");
        }
    }

    private void AddPayloadParameters(OleDbCommand cmd, string name)
    {
        cmd.Parameters.Add("@p1", OleDbType.VarWChar).Value = name;
        cmd.Parameters.Add("@p2", OleDbType.Integer).Value = _workerUid;
        cmd.Parameters.Add("@p3", OleDbType.VarWChar).Value = _workerAka.Trim();
        cmd.Parameters.Add("@p4", OleDbType.Integer).Value = _victorUid;
        cmd.Parameters.Add("@p5", OleDbType.VarWChar).Value = _victorAka.Trim();
        cmd.Parameters.Add("@p6", OleDbType.Integer).Value = _eventUid;
        cmd.Parameters.Add("@p7", OleDbType.Date).Value = _lossDate.HasValue ? _lossDate.Value.Date : DBNull.Value;
        cmd.Parameters.Add("@p8", OleDbType.UnsignedTinyInt).Value = (byte)Math.Clamp(_lossType, 0, 255);
        cmd.Parameters.Add("@p9", OleDbType.Integer).Value = _maskOwnerUid;
        cmd.Parameters.Add("@p10", OleDbType.UnsignedTinyInt).Value = ParseByte(_maskPrestige);
    }

    private void DeleteRecord()
    {
        if (!_uid.HasValue) return;
        if (!PwrMessageBox.Confirm($"Delete Mask & Hair History '{_recordName}' permanently?", "Delete Record"))
            return;

        try
        {
            using var conn = OpenConnection(readOnly: false);
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "DELETE FROM [tblMaskHairHistory] WHERE [UID] = ?";
            cmd.Parameters.Add("@p1", OleDbType.Integer).Value = _uid.Value;
            cmd.ExecuteNonQuery();
            _isDirty = false;
            _back();
        }
        catch (Exception ex)
        {
            Status = "Delete failed: " + ex.Message;
            PwrMessageBox.ShowError("Unable to delete Mask & Hair History.\n\n" + ex.Message, "Mask & Hair History");
        }
    }

    private void ResetForNew()
    {
        _isLoading = true;
        try
        {
            _uid = null;
            _recordName = "";
            _workerUid = 0;
            _workerAka = "";
            _victorUid = 0;
            _victorAka = "";
            _eventUid = 0;
            _lossDate = DateTime.Today;
            _lossType = 0;
            _maskOwnerUid = 0;
            _maskPrestige = "50";
            _isDirty = false;
            NotifyAll();
        }
        finally
        {
            _isLoading = false;
        }
    }

    private void CloseWithPrompt()
    {
        if (_isDirty && !PwrMessageBox.Confirm("Discard unsaved Mask & Hair History changes and return to the Database Editor?", "Unsaved Changes"))
            return;
        _back();
    }

    private void MarkDirty() { if (!_isLoading) _isDirty = true; }

    private void NotifyAll()
    {
        OnPropertyChanged(nameof(IsExistingRecord));
        OnPropertyChanged(nameof(ScreenSubtitle));
        OnPropertyChanged(nameof(IsMaskLoss));
        OnPropertyChanged(nameof(RecordName));
        OnPropertyChanged(nameof(WorkerUid));
        OnPropertyChanged(nameof(WorkerAka));
        OnPropertyChanged(nameof(VictorUid));
        OnPropertyChanged(nameof(VictorAka));
        OnPropertyChanged(nameof(EventUid));
        OnPropertyChanged(nameof(LossDate));
        OnPropertyChanged(nameof(LossType));
        OnPropertyChanged(nameof(MaskOwnerUid));
        OnPropertyChanged(nameof(MaskPrestige));
        OnPropertyChanged(nameof(SummaryText));
    }

    private static byte ParseByte(string? text)
    {
        if (int.TryParse(text?.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var v))
            return (byte)Math.Clamp(v, 0, 100);
        return 0;
    }

    private static int NextTableUid(OleDbConnection conn)
    {
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT MAX([UID]) FROM [tblMaskHairHistory]";
        var v = cmd.ExecuteScalar();
        return v is null || v == DBNull.Value ? 1 : Convert.ToInt32(v, CultureInfo.InvariantCulture) + 1;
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