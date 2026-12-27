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
/// Solo Database Editor ViewModel for Wrestling Moves (tblWrestlingMove) on Generic_Screen #2.
/// Covers all 13 columns of tblWrestlingMove.
/// </summary>
public sealed class WrestlingMoveEditorViewModel : ViewModelBase
{
    public static readonly IReadOnlyList<WorkerOption> DefaultMoveTypeOptions =
    [
        new(0, "Impact"),
        new(1, "Submission"),
        new(2, "Pinfall / Roll-Up"),
        new(3, "Top Rope / Aerial"),
        new(4, "Corner / Running"),
        new(5, "Strike / Kick"),
        new(6, "Power / Slam"),
        new(7, "Suplex / Throw"),
        new(8, "Tag Team / Double Team")
    ];

    public static readonly IReadOnlyList<WorkerOption> DefaultCanBeDoneOnOptions =
    [
        new(0, "Any Opponent"),
        new(1, "Standing Opponent"),
        new(2, "Grounded Opponent"),
        new(3, "Cornered Opponent"),
        new(4, "Rope / Apron Opponent"),
        new(5, "Mid-Air / Diving Opponent")
    ];

    private readonly string _databasePath;
    private readonly Action _back;

    private int? _uid;
    private string _moveName = "";
    private string _shortDescription = "";
    private int _moveType;
    private bool _canCauseBlood;
    private bool _canBeDoneOntoChair;
    private bool _canBeDoneThroughTable;
    private bool _canBeDoneOffLadders;
    private bool _canBeDoneInRing = true;
    private bool _canBeDoneOutsideRing = true;
    private int _canBeDoneOn;
    private string _maximumWeightDifference = "0";
    private string _maximumVictimWeight = "0";

    private bool _isDirty;
    private bool _isLoading;
    private string _status = "";

    public IReadOnlyList<WorkerOption> MoveTypeOptions => DefaultMoveTypeOptions;
    public IReadOnlyList<WorkerOption> CanBeDoneOnOptions => DefaultCanBeDoneOnOptions;

    public bool IsExistingRecord => _uid.HasValue;
    public string ScreenSubtitle => IsExistingRecord ? $"EDITING MOVE #{_uid}" : "NEW WRESTLING MOVE";

    public string MoveName { get => _moveName; set { if (Set(ref _moveName, value ?? "")) { OnPropertyChanged(nameof(MoveSummary)); MarkDirty(); } } }
    public string ShortDescription { get => _shortDescription; set { if (Set(ref _shortDescription, value ?? "")) MarkDirty(); } }
    public int MoveType { get => _moveType; set { if (Set(ref _moveType, value)) { OnPropertyChanged(nameof(MoveSummary)); MarkDirty(); } } }
    public bool CanCauseBlood { get => _canCauseBlood; set { if (Set(ref _canCauseBlood, value)) { OnPropertyChanged(nameof(MoveSummary)); MarkDirty(); } } }
    public bool CanBeDoneOntoChair { get => _canBeDoneOntoChair; set { if (Set(ref _canBeDoneOntoChair, value)) { OnPropertyChanged(nameof(MoveSummary)); MarkDirty(); } } }
    public bool CanBeDoneThroughTable { get => _canBeDoneThroughTable; set { if (Set(ref _canBeDoneThroughTable, value)) { OnPropertyChanged(nameof(MoveSummary)); MarkDirty(); } } }
    public bool CanBeDoneOffLadders { get => _canBeDoneOffLadders; set { if (Set(ref _canBeDoneOffLadders, value)) { OnPropertyChanged(nameof(MoveSummary)); MarkDirty(); } } }
    public bool CanBeDoneInRing { get => _canBeDoneInRing; set { if (Set(ref _canBeDoneInRing, value)) { OnPropertyChanged(nameof(MoveSummary)); MarkDirty(); } } }
    public bool CanBeDoneOutsideRing { get => _canBeDoneOutsideRing; set { if (Set(ref _canBeDoneOutsideRing, value)) { OnPropertyChanged(nameof(MoveSummary)); MarkDirty(); } } }
    public int CanBeDoneOn { get => _canBeDoneOn; set { if (Set(ref _canBeDoneOn, value)) { OnPropertyChanged(nameof(MoveSummary)); MarkDirty(); } } }
    public string MaximumWeightDifference { get => _maximumWeightDifference; set { if (Set(ref _maximumWeightDifference, value ?? "")) { OnPropertyChanged(nameof(MoveSummary)); MarkDirty(); } } }
    public string MaximumVictimWeight { get => _maximumVictimWeight; set { if (Set(ref _maximumVictimWeight, value ?? "")) { OnPropertyChanged(nameof(MoveSummary)); MarkDirty(); } } }

    public string MoveSummary
    {
        get
        {
            var title = string.IsNullOrWhiteSpace(_moveName) ? "(Unnamed Move)" : _moveName.Trim();
            var mType = MoveTypeOptions.FirstOrDefault(x => x.Code == _moveType)?.Label ?? "Impact";
            var flags = new List<string>();
            if (_canBeDoneInRing) flags.Add("In-Ring");
            if (_canBeDoneOutsideRing) flags.Add("Outside");
            if (_canBeDoneOntoChair) flags.Add("Chair");
            if (_canBeDoneThroughTable) flags.Add("Table");
            if (_canBeDoneOffLadders) flags.Add("Ladder");
            if (_canCauseBlood) flags.Add("Blood");
            var flagStr = flags.Count > 0 ? string.Join(", ", flags) : "No Environment Flags";
            var diff = ParseInt(_maximumWeightDifference, 0);
            var maxWt = ParseInt(_maximumVictimWeight, 0);
            var wtStr = (diff > 0 || maxWt > 0)
                ? $"Max Diff: {(diff > 0 ? $"{diff} lbs" : "None")}  •  Max Victim: {(maxWt > 0 ? $"{maxWt} lbs" : "None")}"
                : "No Weight Restrictions";
            return $"{title}  •  {mType}  •  {flagStr}\n{wtStr}";
        }
    }

    public string Status { get => _status; private set => Set(ref _status, value); }

    public ICommand SaveCommand { get; }
    public ICommand SaveAndContinueCommand { get; }
    public ICommand DeleteCommand { get; }
    public ICommand BackCommand { get; }

    public WrestlingMoveEditorViewModel(string databasePath, object? recordKey, Action back)
    {
        _databasePath = AccessDatabaseService.ValidateMdbPath(databasePath);
        _back = back;

        SaveCommand = new RelayCommand(() => SaveRecord(closeAfterSave: true));
        SaveAndContinueCommand = new RelayCommand(() => SaveRecord(closeAfterSave: false));
        DeleteCommand = new RelayCommand(DeleteRecord);
        BackCommand = new RelayCommand(CloseWithPrompt);

        if (recordKey is not null && int.TryParse(Convert.ToString(recordKey, CultureInfo.InvariantCulture), NumberStyles.Integer, CultureInfo.InvariantCulture, out var uid) && uid > 0)
            LoadRecord(uid);
        else
            Status = "Creating a new Wrestling Move.";
    }

    private void LoadRecord(int uid)
    {
        _isLoading = true;
        try
        {
            using var conn = OpenConnection(readOnly: true);
            using var cmd = conn.CreateCommand();
            cmd.CommandText = """
                SELECT [UID], [MoveName], [ShortDescription], [MoveType], [CanCauseBlood],
                       [CanBeDoneOntoChair], [CanBeDoneThroughTable], [CanBeDoneOffLadders],
                       [CanBeDoneInRing], [CanBeDoneOutsideRing], [CanBeDoneOn],
                       [MaximumWeightDifference], [MaximumVictimWeight]
                FROM [tblWrestlingMove]
                WHERE [UID] = ?
                """;
            cmd.Parameters.Add("@p1", OleDbType.Integer).Value = uid;

            using var r = cmd.ExecuteReader();
            if (!r.Read())
            {
                Status = $"Wrestling Move #{uid} was not found.";
                return;
            }

            static int ReadInt(OleDbDataReader rd, int i) => rd.IsDBNull(i) ? 0 : Convert.ToInt32(rd.GetValue(i), CultureInfo.InvariantCulture);
            static bool ReadBool(OleDbDataReader rd, int i) => !rd.IsDBNull(i) && Convert.ToBoolean(rd.GetValue(i), CultureInfo.InvariantCulture);
            static string ReadStr(OleDbDataReader rd, int i) => rd.IsDBNull(i) ? "" : Convert.ToString(rd.GetValue(i), CultureInfo.InvariantCulture) ?? "";

            _uid = uid;
            _moveName = ReadStr(r, 1);
            _shortDescription = ReadStr(r, 2);
            _moveType = ReadInt(r, 3);
            _canCauseBlood = ReadBool(r, 4);
            _canBeDoneOntoChair = ReadBool(r, 5);
            _canBeDoneThroughTable = ReadBool(r, 6);
            _canBeDoneOffLadders = ReadBool(r, 7);
            _canBeDoneInRing = ReadBool(r, 8);
            _canBeDoneOutsideRing = ReadBool(r, 9);
            _canBeDoneOn = ReadInt(r, 10);
            _maximumWeightDifference = ReadInt(r, 11).ToString(CultureInfo.InvariantCulture);
            _maximumVictimWeight = ReadInt(r, 12).ToString(CultureInfo.InvariantCulture);

            _isDirty = false;
            NotifyAll();
            Status = $"Loaded Wrestling Move #{uid}.";
        }
        catch (Exception ex)
        {
            Status = "Failed to load Wrestling Move: " + ex.Message;
            PwrMessageBox.ShowError("Unable to load Wrestling Move.\n\n" + ex.Message, "Wrestling Moves");
        }
        finally
        {
            _isLoading = false;
        }
    }

    private void SaveRecord(bool closeAfterSave)
    {
        var name = _moveName.Trim();
        if (string.IsNullOrWhiteSpace(name))
        {
            PwrMessageBox.ShowWarning("Enter a Move Name before saving.", "Wrestling Moves");
            return;
        }

        var maxDiff = (short)Math.Clamp(ParseInt(_maximumWeightDifference, 0), 0, 1000);
        var maxVictim = (short)Math.Clamp(ParseInt(_maximumVictimWeight, 0), 0, 1000);

        try
        {
            using var conn = OpenConnection(readOnly: false);
            if (_uid.HasValue)
            {
                using var cmd = conn.CreateCommand();
                cmd.CommandText = """
                    UPDATE [tblWrestlingMove] SET
                        [MoveName] = ?, [ShortDescription] = ?, [MoveType] = ?, [CanCauseBlood] = ?,
                        [CanBeDoneOntoChair] = ?, [CanBeDoneThroughTable] = ?, [CanBeDoneOffLadders] = ?,
                        [CanBeDoneInRing] = ?, [CanBeDoneOutsideRing] = ?, [CanBeDoneOn] = ?,
                        [MaximumWeightDifference] = ?, [MaximumVictimWeight] = ?
                    WHERE [UID] = ?
                    """;
                AddPayloadParameters(cmd, name, maxDiff, maxVictim);
                cmd.Parameters.Add("@uid", OleDbType.Integer).Value = _uid.Value;
                cmd.ExecuteNonQuery();
            }
            else
            {
                var nextUid = NextTableUid(conn);
                using var cmd = conn.CreateCommand();
                cmd.CommandText = """
                    INSERT INTO [tblWrestlingMove] (
                        [UID], [MoveName], [ShortDescription], [MoveType], [CanCauseBlood],
                        [CanBeDoneOntoChair], [CanBeDoneThroughTable], [CanBeDoneOffLadders],
                        [CanBeDoneInRing], [CanBeDoneOutsideRing], [CanBeDoneOn],
                        [MaximumWeightDifference], [MaximumVictimWeight]
                    ) VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?)
                    """;
                cmd.Parameters.Add("@uid", OleDbType.Integer).Value = nextUid;
                AddPayloadParameters(cmd, name, maxDiff, maxVictim);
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
                Status = "Saved. Ready to add another Wrestling Move.";
            }
        }
        catch (Exception ex)
        {
            Status = "Save failed: " + ex.Message;
            PwrMessageBox.ShowError("Unable to save Wrestling Move.\n\n" + ex.Message, "Wrestling Moves");
        }
    }

    private void AddPayloadParameters(OleDbCommand cmd, string name, short maxDiff, short maxVictim)
    {
        cmd.Parameters.AddWithValue("@p1", name);
        cmd.Parameters.AddWithValue("@p2", _shortDescription.Trim());
        cmd.Parameters.Add("@p3", OleDbType.UnsignedTinyInt).Value = (byte)Math.Clamp(_moveType, 0, 255);
        cmd.Parameters.Add("@p4", OleDbType.Boolean).Value = _canCauseBlood;
        cmd.Parameters.Add("@p5", OleDbType.Boolean).Value = _canBeDoneOntoChair;
        cmd.Parameters.Add("@p6", OleDbType.Boolean).Value = _canBeDoneThroughTable;
        cmd.Parameters.Add("@p7", OleDbType.Boolean).Value = _canBeDoneOffLadders;
        cmd.Parameters.Add("@p8", OleDbType.Boolean).Value = _canBeDoneInRing;
        cmd.Parameters.Add("@p9", OleDbType.Boolean).Value = _canBeDoneOutsideRing;
        cmd.Parameters.Add("@p10", OleDbType.UnsignedTinyInt).Value = (byte)Math.Clamp(_canBeDoneOn, 0, 255);
        cmd.Parameters.Add("@p11", OleDbType.SmallInt).Value = maxDiff;
        cmd.Parameters.Add("@p12", OleDbType.SmallInt).Value = maxVictim;
    }

    private void DeleteRecord()
    {
        if (!_uid.HasValue)
        {
            _back();
            return;
        }
        if (!PwrMessageBox.Confirm($"Delete Wrestling Move '{_moveName}' (#{_uid})?", "Delete Move"))
            return;
        try
        {
            using var conn = OpenConnection(readOnly: false);
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "DELETE FROM [tblWrestlingMove] WHERE [UID] = ?";
            cmd.Parameters.Add("@p1", OleDbType.Integer).Value = _uid.Value;
            cmd.ExecuteNonQuery();
            _isDirty = false;
            _back();
        }
        catch (Exception ex)
        {
            PwrMessageBox.ShowError("Unable to delete Wrestling Move.\n\n" + ex.Message, "Wrestling Moves");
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
        _moveName = "";
        _shortDescription = "";
        _moveType = 0;
        _canCauseBlood = false;
        _canBeDoneOntoChair = false;
        _canBeDoneThroughTable = false;
        _canBeDoneOffLadders = false;
        _canBeDoneInRing = true;
        _canBeDoneOutsideRing = true;
        _canBeDoneOn = 0;
        _maximumWeightDifference = "0";
        _maximumVictimWeight = "0";
        _isDirty = false;
        NotifyAll();
        _isLoading = false;
    }

    private void NotifyAll()
    {
        OnPropertyChanged(nameof(IsExistingRecord));
        OnPropertyChanged(nameof(ScreenSubtitle));
        OnPropertyChanged(nameof(MoveName));
        OnPropertyChanged(nameof(ShortDescription));
        OnPropertyChanged(nameof(MoveType));
        OnPropertyChanged(nameof(CanCauseBlood));
        OnPropertyChanged(nameof(CanBeDoneOntoChair));
        OnPropertyChanged(nameof(CanBeDoneThroughTable));
        OnPropertyChanged(nameof(CanBeDoneOffLadders));
        OnPropertyChanged(nameof(CanBeDoneInRing));
        OnPropertyChanged(nameof(CanBeDoneOutsideRing));
        OnPropertyChanged(nameof(CanBeDoneOn));
        OnPropertyChanged(nameof(MaximumWeightDifference));
        OnPropertyChanged(nameof(MaximumVictimWeight));
        OnPropertyChanged(nameof(MoveSummary));
    }

    private void MarkDirty() { if (!_isLoading) _isDirty = true; }

    private static int ParseInt(string raw, int fallback) =>
        int.TryParse((raw ?? "").Replace(",", "").Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var v) ? v : fallback;

    private static int NextTableUid(OleDbConnection conn)
    {
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT MAX([UID]) FROM [tblWrestlingMove]";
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