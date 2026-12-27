using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Data.OleDb;
using System.Globalization;
using System.Linq;
using System.Windows.Input;
using PWR.Database;
using PWR.Editor;
using PWR.Services;
using PWR.Views;

namespace PWR.ViewModels;

public sealed record MoveSetArsenalRow(
    int MoveUid,
    string MoveName,
    string MoveTypeLabel,
    int FinisherType,
    string FinisherTypeLabel)
{
    public bool IsFinisher => FinisherType >= 2;
    public bool IsSignature => FinisherType == 1;
}

/// <summary>
/// Solo Database Editor ViewModel for Movesets (tblMoveSet + tblMoveSetArsenal) on Generic_Screen #4.
/// Manages the moveset record name and its linked arsenal of wrestling moves with finisher roles.
/// </summary>
public sealed class MoveSetEditorViewModel : ViewModelBase
{
    public static readonly IReadOnlyList<WorkerOption> DefaultFinisherTypeOptions =
    [
        new(0, "Regular / Arsenal Move"),
        new(1, "Signature Move"),
        new(2, "Secondary Finisher"),
        new(3, "Primary Finisher")
    ];

    private sealed record MoveCatalogEntry(int Uid, string Name, int MoveType, string MoveTypeLabel);

    private readonly string _databasePath;
    private readonly Action _back;
    private readonly List<MoveCatalogEntry> _allMoves = [];
    private readonly List<MoveSetArsenalRow> _allArsenal = [];

    private int? _uid;
    private string _recordName = "";
    private string _moveFilterText = "";
    private string _arsenalFilterText = "";
    private int _selectedMoveUid;
    private int _selectedFinisherType = 3;
    private MoveSetArsenalRow? _selectedArsenalRow;

    private bool _isDirty;
    private bool _isLoading;
    private string _status = "";

    public IReadOnlyList<WorkerOption> FinisherTypeOptions => DefaultFinisherTypeOptions;
    public ObservableCollection<WorkerOption> FilteredMoves { get; } = [];
    public ObservableCollection<MoveSetArsenalRow> FilteredArsenal { get; } = [];

    public bool IsExistingRecord => _uid.HasValue;
    public string ScreenSubtitle => IsExistingRecord ? $"EDITING MOVESET #{_uid}" : "NEW MOVESET";

    public string RecordName
    {
        get => _recordName;
        set
        {
            if (Set(ref _recordName, value ?? ""))
            {
                OnPropertyChanged(nameof(SummaryText));
                MarkDirty();
            }
        }
    }

    public string MoveFilterText
    {
        get => _moveFilterText;
        set
        {
            if (Set(ref _moveFilterText, value ?? ""))
                ApplyMoveFilter();
        }
    }

    public string ArsenalFilterText
    {
        get => _arsenalFilterText;
        set
        {
            if (Set(ref _arsenalFilterText, value ?? ""))
                RebuildFilteredArsenal();
        }
    }

    public int SelectedMoveUid
    {
        get => _selectedMoveUid;
        set => Set(ref _selectedMoveUid, value);
    }

    public int SelectedFinisherType
    {
        get => _selectedFinisherType;
        set => Set(ref _selectedFinisherType, value);
    }

    public MoveSetArsenalRow? SelectedArsenalRow
    {
        get => _selectedArsenalRow;
        set
        {
            if (Set(ref _selectedArsenalRow, value) && value is not null)
            {
                EnsureMoveVisibleInFilter(value.MoveUid);
                SelectedMoveUid = value.MoveUid;
                SelectedFinisherType = value.FinisherType;
            }
        }
    }

    public string ArsenalCountText => $"{_allArsenal.Count} Move{(_allArsenal.Count == 1 ? "" : "s")}";

    public string SummaryText
    {
        get
        {
            var title = string.IsNullOrWhiteSpace(_recordName) ? "(Unnamed Moveset)" : _recordName.Trim();
            var primary = _allArsenal.Count(x => x.FinisherType == 3);
            var secondary = _allArsenal.Count(x => x.FinisherType == 2);
            var sig = _allArsenal.Count(x => x.FinisherType == 1);
            var reg = _allArsenal.Count(x => x.FinisherType == 0);
            return $"{title}  •  {_allArsenal.Count} Total Moves\nPrimary: {primary}  •  Secondary: {secondary}  •  Signature: {sig}  •  Regular: {reg}";
        }
    }

    public string Status { get => _status; private set => Set(ref _status, value); }

    public ICommand AddOrUpdateMoveCommand { get; }
    public ICommand RemoveMoveCommand { get; }
    public ICommand ClearArsenalCommand { get; }
    public ICommand SaveCommand { get; }
    public ICommand SaveAndContinueCommand { get; }
    public ICommand DeleteCommand { get; }
    public ICommand BackCommand { get; }

    public MoveSetEditorViewModel(string databasePath, object? recordKey, Action back)
    {
        _databasePath = AccessDatabaseService.ValidateMdbPath(databasePath);
        _back = back;

        LoadMoveCatalog();
        ApplyMoveFilter();

        AddOrUpdateMoveCommand = new RelayCommand(AddOrUpdateMove);
        RemoveMoveCommand = new RelayCommand(RemoveSelectedMove);
        ClearArsenalCommand = new RelayCommand(ClearArsenal);
        SaveCommand = new RelayCommand(() => SaveRecord(closeAfterSave: true));
        SaveAndContinueCommand = new RelayCommand(() => SaveRecord(closeAfterSave: false));
        DeleteCommand = new RelayCommand(DeleteRecord);
        BackCommand = new RelayCommand(CloseWithPrompt);

        if (recordKey is not null && int.TryParse(Convert.ToString(recordKey, CultureInfo.InvariantCulture), NumberStyles.Integer, CultureInfo.InvariantCulture, out var uid) && uid > 0)
        {
            LoadRecord(uid);
        }
        else
        {
            _selectedMoveUid = _allMoves.Count > 0 ? _allMoves[0].Uid : 0;
            OnPropertyChanged(nameof(SelectedMoveUid));
            OnPropertyChanged(nameof(SummaryText));
            OnPropertyChanged(nameof(ArsenalCountText));
            Status = _allMoves.Count > 0
                ? "Creating a new Moveset. Add moves from the catalog on the left."
                : "Creating a new Moveset. No Wrestling Moves found in tblWrestlingMove yet.";
        }
    }

    private void LoadMoveCatalog()
    {
        _allMoves.Clear();
        try
        {
            using var conn = OpenConnection(readOnly: true);
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "SELECT [UID], [MoveName], [MoveType] FROM [tblWrestlingMove] ORDER BY [MoveName]";
            using var r = cmd.ExecuteReader();
            while (r.Read())
            {
                if (r.IsDBNull(0)) continue;
                var uid = Convert.ToInt32(r.GetValue(0), CultureInfo.InvariantCulture);
                var name = r.IsDBNull(1) ? $"Move #{uid}" : Convert.ToString(r.GetValue(1), CultureInfo.InvariantCulture) ?? $"Move #{uid}";
                var moveType = r.IsDBNull(2) ? 0 : Convert.ToInt32(r.GetValue(2), CultureInfo.InvariantCulture);
                var typeLabel = WrestlingMoveEditorViewModel.DefaultMoveTypeOptions
                    .FirstOrDefault(x => x.Code == moveType)?.Label ?? "Impact";
                _allMoves.Add(new MoveCatalogEntry(uid, name, moveType, typeLabel));
            }
        }
        catch { }
    }

    private void ApplyMoveFilter()
    {
        var query = _moveFilterText.Trim();
        var previous = _selectedMoveUid;
        FilteredMoves.Clear();
        FilteredMoves.Add(new WorkerOption(0, "Select Wrestling Move..."));
        foreach (var m in _allMoves)
        {
            if (string.IsNullOrEmpty(query) || m.Uid == previous
                || m.Name.Contains(query, StringComparison.OrdinalIgnoreCase)
                || m.MoveTypeLabel.Contains(query, StringComparison.OrdinalIgnoreCase))
            {
                FilteredMoves.Add(new WorkerOption(m.Uid, $"{m.Name} ({m.MoveTypeLabel})"));
            }
        }
        if (FilteredMoves.Any(x => x.Code == previous))
            OnPropertyChanged(nameof(SelectedMoveUid));
    }

    private void EnsureMoveVisibleInFilter(int moveUid)
    {
        if (moveUid <= 0 || FilteredMoves.Any(x => x.Code == moveUid)) return;
        var match = _allMoves.FirstOrDefault(x => x.Uid == moveUid);
        if (match is not null)
            FilteredMoves.Add(new WorkerOption(match.Uid, $"{match.Name} ({match.MoveTypeLabel})"));
    }

    private void LoadRecord(int uid)
    {
        _isLoading = true;
        try
        {
            using var conn = OpenConnection(readOnly: true);
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = "SELECT [UID], [Record Name] FROM [tblMoveSet] WHERE [UID] = ?";
                cmd.Parameters.Add("@p1", OleDbType.Integer).Value = uid;
                using var r = cmd.ExecuteReader();
                if (!r.Read())
                {
                    Status = $"Moveset #{uid} was not found.";
                    return;
                }
                _uid = uid;
                _recordName = r.IsDBNull(1) ? "" : Convert.ToString(r.GetValue(1), CultureInfo.InvariantCulture) ?? "";
            }

            _allArsenal.Clear();
            var catalogMap = _allMoves.ToDictionary(m => m.Uid);
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = """
                    SELECT [WrestlingMoveID], [FinisherType]
                    FROM [tblMoveSetArsenal]
                    WHERE [MoveSetID] = ?
                    ORDER BY [FinisherType] DESC, [UID]
                    """;
                cmd.Parameters.Add("@p1", OleDbType.Integer).Value = uid;
                using var r = cmd.ExecuteReader();
                while (r.Read())
                {
                    if (r.IsDBNull(0)) continue;
                    var moveUid = Convert.ToInt32(r.GetValue(0), CultureInfo.InvariantCulture);
                    var finType = r.IsDBNull(1) ? 0 : Convert.ToInt32(r.GetValue(1), CultureInfo.InvariantCulture);
                    catalogMap.TryGetValue(moveUid, out var info);
                    var moveName = info?.Name ?? $"Move #{moveUid}";
                    var typeLabel = info?.MoveTypeLabel ?? "Impact";
                    _allArsenal.Add(new MoveSetArsenalRow(moveUid, moveName, typeLabel, finType, FinisherLabel(finType)));
                }
            }

            _isDirty = false;
            RebuildFilteredArsenal();
            NotifyAll();
            Status = $"Loaded Moveset #{uid} ({_allArsenal.Count} move{(_allArsenal.Count == 1 ? "" : "s")}).";
        }
        catch (Exception ex)
        {
            Status = "Failed to load Moveset: " + ex.Message;
            PwrMessageBox.ShowError("Unable to load Moveset.\n\n" + ex.Message, "Movesets");
        }
        finally
        {
            _isLoading = false;
        }
    }

    private void AddOrUpdateMove()
    {
        if (_selectedMoveUid <= 0)
        {
            PwrMessageBox.ShowWarning("Select a Wrestling Move before adding to the arsenal.", "Movesets");
            return;
        }

        var entry = _allMoves.FirstOrDefault(m => m.Uid == _selectedMoveUid);
        var moveName = entry?.Name ?? $"Move #{_selectedMoveUid}";
        var typeLabel = entry?.MoveTypeLabel ?? "Impact";
        var finType = Math.Clamp(_selectedFinisherType, 0, 3);
        var row = new MoveSetArsenalRow(_selectedMoveUid, moveName, typeLabel, finType, FinisherLabel(finType));

        var existingIdx = _allArsenal.FindIndex(x => x.MoveUid == _selectedMoveUid);
        if (existingIdx >= 0)
        {
            _allArsenal[existingIdx] = row;
            Status = $"Updated '{moveName}' as {row.FinisherTypeLabel}.";
        }
        else
        {
            _allArsenal.Add(row);
            Status = $"Added '{moveName}' as {row.FinisherTypeLabel}.";
        }

        SortArsenal();
        RebuildFilteredArsenal();
        SelectedArsenalRow = row;
        OnPropertyChanged(nameof(SummaryText));
        OnPropertyChanged(nameof(ArsenalCountText));
        MarkDirty();
    }

    private void RemoveSelectedMove()
    {
        if (_selectedArsenalRow is null)
        {
            PwrMessageBox.ShowWarning("Select a move from the arsenal list to remove.", "Movesets");
            return;
        }

        var removedName = _selectedArsenalRow.MoveName;
        _allArsenal.RemoveAll(x => x.MoveUid == _selectedArsenalRow.MoveUid);
        SelectedArsenalRow = null;
        RebuildFilteredArsenal();
        OnPropertyChanged(nameof(SummaryText));
        OnPropertyChanged(nameof(ArsenalCountText));
        MarkDirty();
        Status = $"Removed '{removedName}' from arsenal.";
    }

    private void ClearArsenal()
    {
        if (_allArsenal.Count == 0) return;
        if (!PwrMessageBox.Confirm("Remove all moves from this moveset's arsenal?", "Clear Arsenal"))
            return;

        _allArsenal.Clear();
        SelectedArsenalRow = null;
        RebuildFilteredArsenal();
        OnPropertyChanged(nameof(SummaryText));
        OnPropertyChanged(nameof(ArsenalCountText));
        MarkDirty();
        Status = "Cleared moveset arsenal.";
    }

    private void SortArsenal()
    {
        _allArsenal.Sort((a, b) =>
        {
            var cmp = b.FinisherType.CompareTo(a.FinisherType);
            return cmp != 0 ? cmp : string.Compare(a.MoveName, b.MoveName, StringComparison.OrdinalIgnoreCase);
        });
    }

    private void RebuildFilteredArsenal()
    {
        var query = _arsenalFilterText.Trim();
        var prevUid = _selectedArsenalRow?.MoveUid;
        FilteredArsenal.Clear();
        foreach (var row in _allArsenal)
        {
            if (string.IsNullOrEmpty(query)
                || row.MoveName.Contains(query, StringComparison.OrdinalIgnoreCase)
                || row.MoveTypeLabel.Contains(query, StringComparison.OrdinalIgnoreCase)
                || row.FinisherTypeLabel.Contains(query, StringComparison.OrdinalIgnoreCase))
            {
                FilteredArsenal.Add(row);
            }
        }
        if (prevUid.HasValue)
            _selectedArsenalRow = FilteredArsenal.FirstOrDefault(x => x.MoveUid == prevUid.Value);
        OnPropertyChanged(nameof(SelectedArsenalRow));
    }

    private void SaveRecord(bool closeAfterSave)
    {
        var name = _recordName.Trim();
        if (string.IsNullOrWhiteSpace(name))
        {
            PwrMessageBox.ShowWarning("Enter a Moveset Name before saving.", "Movesets");
            return;
        }

        try
        {
            using var conn = OpenConnection(readOnly: false);
            using var tx = conn.BeginTransaction();
            try
            {
                int moveSetUid;
                if (_uid.HasValue)
                {
                    moveSetUid = _uid.Value;
                    using var cmd = conn.CreateCommand();
                    cmd.Transaction = tx;
                    cmd.CommandText = "UPDATE [tblMoveSet] SET [Record Name] = ? WHERE [UID] = ?";
                    cmd.Parameters.Add("@p1", OleDbType.VarWChar).Value = name;
                    cmd.Parameters.Add("@p2", OleDbType.Integer).Value = moveSetUid;
                    cmd.ExecuteNonQuery();
                }
                else
                {
                    moveSetUid = NextTableUid(conn, tx, "tblMoveSet");
                    using var cmd = conn.CreateCommand();
                    cmd.Transaction = tx;
                    cmd.CommandText = "INSERT INTO [tblMoveSet] ([UID], [Record Name]) VALUES (?, ?)";
                    cmd.Parameters.Add("@p1", OleDbType.Integer).Value = moveSetUid;
                    cmd.Parameters.Add("@p2", OleDbType.VarWChar).Value = name;
                    cmd.ExecuteNonQuery();
                }

                using (var del = conn.CreateCommand())
                {
                    del.Transaction = tx;
                    del.CommandText = "DELETE FROM [tblMoveSetArsenal] WHERE [MoveSetID] = ?";
                    del.Parameters.Add("@p1", OleDbType.Integer).Value = moveSetUid;
                    del.ExecuteNonQuery();
                }

                var nextArsenalUid = NextTableUid(conn, tx, "tblMoveSetArsenal");
                foreach (var row in _allArsenal)
                {
                    using var ins = conn.CreateCommand();
                    ins.Transaction = tx;
                    ins.CommandText = """
                        INSERT INTO [tblMoveSetArsenal] ([UID], [MoveSetID], [WrestlingMoveID], [FinisherType])
                        VALUES (?, ?, ?, ?)
                        """;
                    ins.Parameters.Add("@p1", OleDbType.Integer).Value = nextArsenalUid++;
                    ins.Parameters.Add("@p2", OleDbType.Integer).Value = moveSetUid;
                    ins.Parameters.Add("@p3", OleDbType.Integer).Value = row.MoveUid;
                    ins.Parameters.Add("@p4", OleDbType.UnsignedTinyInt).Value = (byte)Math.Clamp(row.FinisherType, 0, 255);
                    ins.ExecuteNonQuery();
                }

                tx.Commit();
                _uid = moveSetUid;
            }
            catch
            {
                try { tx.Rollback(); } catch { }
                throw;
            }

            _isDirty = false;
            if (closeAfterSave)
            {
                _back();
            }
            else
            {
                ResetForNew();
                Status = "Saved. Ready to add another Moveset.";
            }
        }
        catch (Exception ex)
        {
            Status = "Save failed: " + ex.Message;
            PwrMessageBox.ShowError("Unable to save Moveset.\n\n" + ex.Message, "Movesets");
        }
    }

    private void DeleteRecord()
    {
        if (!_uid.HasValue) return;
        if (!PwrMessageBox.Confirm($"Delete Moveset '{_recordName}' and its {_allArsenal.Count} arsenal entries permanently?", "Delete Moveset"))
            return;

        try
        {
            using var conn = OpenConnection(readOnly: false);
            using var tx = conn.BeginTransaction();
            try
            {
                using (var delA = conn.CreateCommand())
                {
                    delA.Transaction = tx;
                    delA.CommandText = "DELETE FROM [tblMoveSetArsenal] WHERE [MoveSetID] = ?";
                    delA.Parameters.Add("@p1", OleDbType.Integer).Value = _uid.Value;
                    delA.ExecuteNonQuery();
                }
                using (var delM = conn.CreateCommand())
                {
                    delM.Transaction = tx;
                    delM.CommandText = "DELETE FROM [tblMoveSet] WHERE [UID] = ?";
                    delM.Parameters.Add("@p1", OleDbType.Integer).Value = _uid.Value;
                    delM.ExecuteNonQuery();
                }
                tx.Commit();
            }
            catch
            {
                try { tx.Rollback(); } catch { }
                throw;
            }

            _isDirty = false;
            _back();
        }
        catch (Exception ex)
        {
            Status = "Delete failed: " + ex.Message;
            PwrMessageBox.ShowError("Unable to delete Moveset.\n\n" + ex.Message, "Movesets");
        }
    }

    private void ResetForNew()
    {
        _isLoading = true;
        try
        {
            _uid = null;
            _recordName = "";
            _allArsenal.Clear();
            _selectedArsenalRow = null;
            _arsenalFilterText = "";
            _isDirty = false;
            RebuildFilteredArsenal();
            NotifyAll();
        }
        finally
        {
            _isLoading = false;
        }
    }

    private void CloseWithPrompt()
    {
        if (_isDirty && !PwrMessageBox.Confirm("Discard unsaved Moveset changes and return to the Database Editor?", "Unsaved Changes"))
            return;
        _back();
    }

    private void MarkDirty() { if (!_isLoading) _isDirty = true; }

    private void NotifyAll()
    {
        OnPropertyChanged(nameof(IsExistingRecord));
        OnPropertyChanged(nameof(ScreenSubtitle));
        OnPropertyChanged(nameof(RecordName));
        OnPropertyChanged(nameof(ArsenalFilterText));
        OnPropertyChanged(nameof(SummaryText));
        OnPropertyChanged(nameof(ArsenalCountText));
    }

    private static string FinisherLabel(int code) =>
        DefaultFinisherTypeOptions.FirstOrDefault(x => x.Code == code)?.Label ?? "Regular / Arsenal Move";

    private static int NextTableUid(OleDbConnection conn, OleDbTransaction tx, string tableName)
    {
        using var cmd = conn.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = $"SELECT MAX([UID]) FROM [{tableName}]";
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