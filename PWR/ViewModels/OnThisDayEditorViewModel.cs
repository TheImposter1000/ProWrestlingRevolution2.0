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
/// Solo Database Editor ViewModel for On This Day (tblOnThisDay) on Generic_Screen #2.
/// Columns: UID, RecordName, Category, HistoricalDate, HistoricalText.
/// </summary>
public sealed class OnThisDayEditorViewModel : ViewModelBase
{
    public static readonly IReadOnlyList<WorkerOption> DefaultCategoryOptions =
    [
        new(0, "General / Industry History"),
        new(1, "Company Milestone"),
        new(2, "Championship History"),
        new(3, "Classic Match / Event"),
        new(4, "Worker Milestone"),
        new(5, "Debut / Retirement"),
        new(6, "Passing / Memorial"),
        new(7, "Media / Broadcast"),
        new(8, "Scandal / Controversy")
    ];

    private readonly string _databasePath;
    private readonly Action _back;

    private int? _uid;
    private string _recordName = "";
    private int _category;
    private DateTime? _historicalDate = new DateTime(2000, 1, 1);
    private string _historicalText = "";

    private bool _isDirty;
    private bool _isLoading;
    private string _status = "";

    public IReadOnlyList<WorkerOption> CategoryOptions => DefaultCategoryOptions;

    public bool IsExistingRecord => _uid.HasValue;
    public string ScreenSubtitle => IsExistingRecord ? $"EDITING ON THIS DAY #{_uid}" : "NEW ON THIS DAY ENTRY";

    public string RecordName
    {
        get => _recordName;
        set { if (Set(ref _recordName, value ?? "")) MarkDirty(); }
    }

    public int Category
    {
        get => _category;
        set { if (Set(ref _category, value)) { OnPropertyChanged(nameof(AnniversarySummary)); MarkDirty(); } }
    }

    public DateTime? HistoricalDate
    {
        get => _historicalDate;
        set { if (Set(ref _historicalDate, value)) { OnPropertyChanged(nameof(AnniversarySummary)); MarkDirty(); } }
    }

    public string HistoricalText
    {
        get => _historicalText;
        set { if (Set(ref _historicalText, value ?? "")) { OnPropertyChanged(nameof(AnniversarySummary)); MarkDirty(); } }
    }

    public string AnniversarySummary
    {
        get
        {
            var cat = CategoryOptions.FirstOrDefault(x => x.Code == _category)?.Label ?? "General";
            var dateInfo = _historicalDate.HasValue
                ? $"Triggers every {_historicalDate.Value.ToString("MMMM d", CultureInfo.InvariantCulture)} (Original: {_historicalDate.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)})"
                : "No historical date set";
            return $"{cat}  •  {dateInfo}  •  {_historicalText.Trim().Length} chars";
        }
    }

    public string Status { get => _status; private set => Set(ref _status, value); }

    public ICommand AutoNameCommand { get; }
    public ICommand SaveCommand { get; }
    public ICommand SaveAndContinueCommand { get; }
    public ICommand DeleteCommand { get; }
    public ICommand BackCommand { get; }

    public OnThisDayEditorViewModel(string databasePath, object? recordKey, Action back)
    {
        _databasePath = AccessDatabaseService.ValidateMdbPath(databasePath);
        _back = back;

        AutoNameCommand = new RelayCommand(AutoFillRecordName);
        SaveCommand = new RelayCommand(() => SaveRecord(closeAfterSave: true));
        SaveAndContinueCommand = new RelayCommand(() => SaveRecord(closeAfterSave: false));
        DeleteCommand = new RelayCommand(DeleteRecord);
        BackCommand = new RelayCommand(CloseWithPrompt);

        if (recordKey is not null && int.TryParse(Convert.ToString(recordKey, CultureInfo.InvariantCulture), NumberStyles.Integer, CultureInfo.InvariantCulture, out var uid) && uid > 0)
            LoadRecord(uid);
        else
            Status = "Creating a new On This Day historical entry.";
    }

    private void AutoFillRecordName()
    {
        var datePart = _historicalDate.HasValue
            ? _historicalDate.Value.ToString("MMM dd, yyyy", CultureInfo.InvariantCulture)
            : "Undated";
        var catPart = CategoryOptions.FirstOrDefault(x => x.Code == _category)?.Label ?? "History";
        var snippet = _historicalText.Trim().Replace("\r", " ").Replace("\n", " ");
        if (snippet.Length > 42) snippet = snippet[..42].TrimEnd() + "...";
        RecordName = string.IsNullOrWhiteSpace(snippet) ? $"{datePart} — {catPart}" : $"{datePart} — {snippet}";
    }

    private void LoadRecord(int uid)
    {
        _isLoading = true;
        try
        {
            using var conn = OpenConnection(readOnly: true);
            using var cmd = conn.CreateCommand();
            cmd.CommandText = """
                SELECT [UID], [RecordName], [Category], [HistoricalDate], [HistoricalText]
                FROM [tblOnThisDay]
                WHERE [UID] = ?
                """;
            cmd.Parameters.Add("@p1", OleDbType.Integer).Value = uid;

            using var r = cmd.ExecuteReader();
            if (!r.Read())
            {
                Status = $"On This Day entry #{uid} was not found.";
                return;
            }

            _uid = uid;
            _recordName = r.IsDBNull(1) ? "" : Convert.ToString(r.GetValue(1), CultureInfo.InvariantCulture) ?? "";
            _category = r.IsDBNull(2) ? 0 : Convert.ToInt32(r.GetValue(2), CultureInfo.InvariantCulture);
            _historicalDate = r.IsDBNull(3) ? null : Convert.ToDateTime(r.GetValue(3), CultureInfo.InvariantCulture);
            _historicalText = r.IsDBNull(4) ? "" : Convert.ToString(r.GetValue(4), CultureInfo.InvariantCulture) ?? "";

            _isDirty = false;
            NotifyAll();
            Status = $"Loaded On This Day entry #{uid}.";
        }
        catch (Exception ex)
        {
            Status = "Failed to load On This Day entry: " + ex.Message;
            PwrMessageBox.ShowError("Unable to load On This Day entry.\n\n" + ex.Message, "On This Day");
        }
        finally
        {
            _isLoading = false;
        }
    }

    private void SaveRecord(bool closeAfterSave)
    {
        var text = _historicalText.Trim();
        var rec = _recordName.Trim();
        if (string.IsNullOrWhiteSpace(rec) && string.IsNullOrWhiteSpace(text))
        {
            PwrMessageBox.ShowWarning("Enter a Record Name or Historical Text before saving.", "On This Day");
            return;
        }
        if (string.IsNullOrWhiteSpace(rec))
        {
            AutoFillRecordName();
            rec = _recordName.Trim();
        }

        try
        {
            using var conn = OpenConnection(readOnly: false);
            if (_uid.HasValue)
            {
                using var cmd = conn.CreateCommand();
                cmd.CommandText = """
                    UPDATE [tblOnThisDay] SET
                        [RecordName] = ?, [Category] = ?, [HistoricalDate] = ?, [HistoricalText] = ?
                    WHERE [UID] = ?
                    """;
                cmd.Parameters.AddWithValue("@p1", rec);
                cmd.Parameters.Add("@p2", OleDbType.UnsignedTinyInt).Value = (byte)Math.Clamp(_category, 0, 255);
                cmd.Parameters.Add("@p3", OleDbType.Date).Value = _historicalDate.HasValue ? _historicalDate.Value : DBNull.Value;
                cmd.Parameters.AddWithValue("@p4", text);
                cmd.Parameters.Add("@uid", OleDbType.Integer).Value = _uid.Value;
                cmd.ExecuteNonQuery();
            }
            else
            {
                var nextUid = NextTableUid(conn);
                using var cmd = conn.CreateCommand();
                cmd.CommandText = """
                    INSERT INTO [tblOnThisDay] ([UID], [RecordName], [Category], [HistoricalDate], [HistoricalText])
                    VALUES (?, ?, ?, ?, ?)
                    """;
                cmd.Parameters.Add("@uid", OleDbType.Integer).Value = nextUid;
                cmd.Parameters.AddWithValue("@p1", rec);
                cmd.Parameters.Add("@p2", OleDbType.UnsignedTinyInt).Value = (byte)Math.Clamp(_category, 0, 255);
                cmd.Parameters.Add("@p3", OleDbType.Date).Value = _historicalDate.HasValue ? _historicalDate.Value : DBNull.Value;
                cmd.Parameters.AddWithValue("@p4", text);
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
                Status = "Saved. Ready to add another On This Day entry.";
            }
        }
        catch (Exception ex)
        {
            Status = "Save failed: " + ex.Message;
            PwrMessageBox.ShowError("Unable to save On This Day entry.\n\n" + ex.Message, "On This Day");
        }
    }

    private void DeleteRecord()
    {
        if (!_uid.HasValue)
        {
            _back();
            return;
        }

        if (!PwrMessageBox.Confirm($"Delete On This Day entry '{_recordName}' (#{_uid})?", "Delete On This Day"))
            return;

        try
        {
            using var conn = OpenConnection(readOnly: false);
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "DELETE FROM [tblOnThisDay] WHERE [UID] = ?";
            cmd.Parameters.Add("@p1", OleDbType.Integer).Value = _uid.Value;
            cmd.ExecuteNonQuery();
            _isDirty = false;
            _back();
        }
        catch (Exception ex)
        {
            Status = "Delete failed: " + ex.Message;
            PwrMessageBox.ShowError("Unable to delete On This Day entry.\n\n" + ex.Message, "On This Day");
        }
    }

    private void CloseWithPrompt()
    {
        if (_isDirty && !PwrMessageBox.Confirm("You have unsaved changes. Leave without saving?", "Unsaved Changes"))
            return;
        _back();
    }

    private void ResetForNew()
    {
        _isLoading = true;
        _uid = null;
        _recordName = "";
        _category = 0;
        _historicalDate = new DateTime(2000, 1, 1);
        _historicalText = "";
        _isDirty = false;
        NotifyAll();
        _isLoading = false;
    }

    private void NotifyAll()
    {
        OnPropertyChanged(nameof(IsExistingRecord));
        OnPropertyChanged(nameof(ScreenSubtitle));
        OnPropertyChanged(nameof(RecordName));
        OnPropertyChanged(nameof(Category));
        OnPropertyChanged(nameof(HistoricalDate));
        OnPropertyChanged(nameof(HistoricalText));
        OnPropertyChanged(nameof(AnniversarySummary));
    }

    private void MarkDirty() { if (!_isLoading) _isDirty = true; }

    private static int NextTableUid(OleDbConnection conn)
    {
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT MAX([UID]) FROM [tblOnThisDay]";
        var val = cmd.ExecuteScalar();
        return val is null || val == DBNull.Value ? 1 : Convert.ToInt32(val, CultureInfo.InvariantCulture) + 1;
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