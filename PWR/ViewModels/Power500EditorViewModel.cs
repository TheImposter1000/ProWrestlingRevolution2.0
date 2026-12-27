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

public sealed record Power500EntryRow(
    int RankingPosition,
    int WorkerUid,
    string WorkerName)
{
    public string PositionText => $"#{RankingPosition}";
    public string TierLabel => RankingPosition <= 10 ? "Top 10" : RankingPosition <= 50 ? "Top 50" : RankingPosition <= 100 ? "Top 100" : "Ranked";
    public bool IsTopTen => RankingPosition <= 10;
}

/// <summary>
/// Solo Database Editor ViewModel for Power 500 (tblPower500) on Generic_Screen #4.
/// Manages an entire RankingYear's #1-#500 worker rankings in Microsoft Access.
/// </summary>
public sealed class Power500EditorViewModel : ViewModelBase
{
    private readonly string _databasePath;
    private readonly Action _back;
    private readonly List<WorkerOption> _allWorkers = [];
    private readonly List<Power500EntryRow> _allEntries = [];

    private int? _originalYear;
    private string _rankingYear = "2025";
    private string _entryPosition = "1";
    private int _entryWorkerUid;
    private string _workerFilterText = "";
    private string _listFilterText = "";
    private Power500EntryRow? _selectedEntry;

    private bool _isDirty;
    private bool _isLoading;
    private string _status = "";

    public ObservableCollection<WorkerOption> FilteredWorkers { get; } = [];
    public ObservableCollection<Power500EntryRow> FilteredRankings { get; } = [];

    public bool IsExistingYear => _originalYear.HasValue;
    public string ScreenSubtitle => _originalYear.HasValue ? $"EDITING {_originalYear} POWER 500" : "NEW POWER 500 YEAR";

    public string RankingYear
    {
        get => _rankingYear;
        set { if (Set(ref _rankingYear, value ?? "")) { OnPropertyChanged(nameof(SummaryText)); MarkDirty(); } }
    }

    public string EntryPosition
    {
        get => _entryPosition;
        set => Set(ref _entryPosition, value ?? "");
    }

    public int EntryWorkerUid
    {
        get => _entryWorkerUid;
        set => Set(ref _entryWorkerUid, value);
    }

    public string WorkerFilterText
    {
        get => _workerFilterText;
        set
        {
            if (Set(ref _workerFilterText, value ?? ""))
                ApplyWorkerFilter();
        }
    }

    public string ListFilterText
    {
        get => _listFilterText;
        set
        {
            if (Set(ref _listFilterText, value ?? ""))
                RebuildFilteredRankings();
        }
    }

    public Power500EntryRow? SelectedEntry
    {
        get => _selectedEntry;
        set
        {
            if (Set(ref _selectedEntry, value) && value is not null)
            {
                EntryPosition = value.RankingPosition.ToString(CultureInfo.InvariantCulture);
                EnsureWorkerVisibleInFilter(value.WorkerUid);
                EntryWorkerUid = value.WorkerUid;
            }
        }
    }

    public string SummaryText
    {
        get
        {
            var yr = ParseInt(_rankingYear, 2025);
            var topOne = _allEntries.FirstOrDefault(e => e.RankingPosition == 1)?.WorkerName
                ?? _allEntries.FirstOrDefault()?.WorkerName
                ?? "Unassigned";
            return $"Year {yr}  •  {_allEntries.Count} / 500 Ranked  •  #1: {topOne}";
        }
    }

    public string Status { get => _status; private set => Set(ref _status, value); }

    public ICommand LoadYearCommand { get; }
    public ICommand AddOrUpdateRankCommand { get; }
    public ICommand MoveRankUpCommand { get; }
    public ICommand MoveRankDownCommand { get; }
    public ICommand RemoveRankCommand { get; }
    public ICommand ClearYearCommand { get; }
    public ICommand SaveCommand { get; }
    public ICommand DeleteCommand { get; }
    public ICommand BackCommand { get; }

    public Power500EditorViewModel(string databasePath, object? recordKey, Action back)
    {
        _databasePath = AccessDatabaseService.ValidateMdbPath(databasePath);
        _back = back;

        LoadWorkers();
        ApplyWorkerFilter();

        LoadYearCommand = new RelayCommand(LoadEnteredYear);
        AddOrUpdateRankCommand = new RelayCommand(AddOrUpdateRank);
        MoveRankUpCommand = new RelayCommand(() => MoveSelectedRank(-1));
        MoveRankDownCommand = new RelayCommand(() => MoveSelectedRank(1));
        RemoveRankCommand = new RelayCommand(RemoveSelectedRank);
        ClearYearCommand = new RelayCommand(ClearYearEntries);
        SaveCommand = new RelayCommand(SaveYear);
        DeleteCommand = new RelayCommand(DeleteYear);
        BackCommand = new RelayCommand(CloseWithPrompt);

        if (recordKey is not null && int.TryParse(Convert.ToString(recordKey, CultureInfo.InvariantCulture), NumberStyles.Integer, CultureInfo.InvariantCulture, out var yr) && yr >= 1900)
        {
            LoadYear(yr);
        }
        else
        {
            _rankingYear = SuggestNextYear().ToString(CultureInfo.InvariantCulture);
            _entryPosition = "1";
            _entryWorkerUid = _allWorkers.Count > 1 ? (_allWorkers[1].Code ?? 0) : 0;
            OnPropertyChanged(nameof(RankingYear));
            OnPropertyChanged(nameof(EntryPosition));
            OnPropertyChanged(nameof(EntryWorkerUid));
            OnPropertyChanged(nameof(SummaryText));
            Status = $"Ready to build Power 500 rankings for {_rankingYear}.";
        }
    }

    private void LoadWorkers()
    {
        _allWorkers.Clear();
        _allWorkers.Add(new WorkerOption(0, "Select Worker..."));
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
                _allWorkers.Add(new WorkerOption(uid, name));
            }
        }
        catch { }
    }

    private void ApplyWorkerFilter()
    {
        var query = _workerFilterText.Trim();
        var previous = _entryWorkerUid;
        FilteredWorkers.Clear();
        foreach (var w in _allWorkers)
        {
            if (string.IsNullOrEmpty(query) || w.Code == 0 || w.Code == previous
                || w.Label.Contains(query, StringComparison.OrdinalIgnoreCase))
            {
                FilteredWorkers.Add(w);
            }
        }
        if (FilteredWorkers.Any(w => w.Code == previous))
            OnPropertyChanged(nameof(EntryWorkerUid));
    }

    private void EnsureWorkerVisibleInFilter(int workerUid)
    {
        if (workerUid <= 0 || FilteredWorkers.Any(w => w.Code == workerUid)) return;
        var match = _allWorkers.FirstOrDefault(w => w.Code == workerUid);
        if (match is not null)
            FilteredWorkers.Add(match);
    }

    private int SuggestNextYear()
    {
        try
        {
            using var conn = OpenConnection(readOnly: true);
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "SELECT MAX([RankingYear]) FROM [tblPower500]";
            var val = cmd.ExecuteScalar();
            if (val is not null && val != DBNull.Value)
                return Math.Clamp(Convert.ToInt32(val, CultureInfo.InvariantCulture) + 1, 1900, 2150);
        }
        catch { }
        return 2025;
    }

    private void LoadEnteredYear()
    {
        var yr = Math.Clamp(ParseInt(_rankingYear, 2025), 1900, 2150);
        if (_isDirty && !PwrMessageBox.Confirm("Discard unsaved changes and load another year?", "Load Year"))
            return;
        LoadYear(yr);
    }

    private void LoadYear(int year)
    {
        _isLoading = true;
        try
        {
            _allEntries.Clear();
            using var conn = OpenConnection(readOnly: true);
            using var cmd = conn.CreateCommand();
            cmd.CommandText = """
                SELECT [RankingPosition], [WorkerUID]
                FROM [tblPower500]
                WHERE [RankingYear] = ?
                ORDER BY [RankingPosition]
                """;
            cmd.Parameters.Add("@p1", OleDbType.Integer).Value = year;

            var workerMap = _allWorkers.Where(w => (w.Code ?? 0) > 0)
                .ToDictionary(w => w.Code!.Value, w => w.Label);

            using var r = cmd.ExecuteReader();
            while (r.Read())
            {
                var pos = r.IsDBNull(0) ? 1 : Convert.ToInt32(r.GetValue(0), CultureInfo.InvariantCulture);
                var wUid = r.IsDBNull(1) ? 0 : Convert.ToInt32(r.GetValue(1), CultureInfo.InvariantCulture);
                var wName = workerMap.TryGetValue(wUid, out var label) ? label : $"Worker #{wUid}";
                _allEntries.Add(new Power500EntryRow(pos, wUid, wName));
            }

            _originalYear = _allEntries.Count > 0 ? year : null;
            _rankingYear = year.ToString(CultureInfo.InvariantCulture);
            _entryPosition = NextOpenPosition().ToString(CultureInfo.InvariantCulture);
            _entryWorkerUid = _allWorkers.Count > 1 ? (_allWorkers[1].Code ?? 0) : 0;
            _isDirty = false;

            RebuildFilteredRankings();
            SelectedEntry = FilteredRankings.FirstOrDefault();

            OnPropertyChanged(nameof(IsExistingYear));
            OnPropertyChanged(nameof(ScreenSubtitle));
            OnPropertyChanged(nameof(RankingYear));
            OnPropertyChanged(nameof(EntryPosition));
            OnPropertyChanged(nameof(EntryWorkerUid));
            OnPropertyChanged(nameof(SummaryText));
            Status = _allEntries.Count > 0
                ? $"Loaded {_allEntries.Count} Power 500 rankings for {year}."
                : $"No existing entries for {year}. Ready to add rankings.";
        }
        catch (Exception ex)
        {
            Status = "Failed to load Power 500: " + ex.Message;
            PwrMessageBox.ShowError("Unable to load Power 500 rankings.\n\n" + ex.Message, "Power 500");
        }
        finally
        {
            _isLoading = false;
        }
    }

    private void AddOrUpdateRank()
    {
        if (_entryWorkerUid <= 0)
        {
            PwrMessageBox.ShowWarning("Select a worker to assign to this Power 500 position.", "Power 500");
            return;
        }

        var pos = Math.Clamp(ParseInt(_entryPosition, NextOpenPosition()), 1, 500);
        var wName = _allWorkers.FirstOrDefault(w => w.Code == _entryWorkerUid)?.Label ?? $"Worker #{_entryWorkerUid}";

        // Prevent duplicate worker in the same year and replace any existing holder of that rank
        _allEntries.RemoveAll(e => e.WorkerUid == _entryWorkerUid || e.RankingPosition == pos);
        var added = new Power500EntryRow(pos, _entryWorkerUid, wName);
        _allEntries.Add(added);
        _allEntries.Sort((a, b) => a.RankingPosition.CompareTo(b.RankingPosition));

        MarkDirty();
        RebuildFilteredRankings();
        SelectedEntry = added;
        EntryPosition = NextOpenPosition(pos + 1).ToString(CultureInfo.InvariantCulture);
        OnPropertyChanged(nameof(SummaryText));
        Status = $"Assigned #{pos} to {wName}.";
    }

    private void MoveSelectedRank(int delta)
    {
        if (SelectedEntry is null) return;
        var current = SelectedEntry;
        var targetPos = Math.Clamp(current.RankingPosition + delta, 1, 500);
        if (targetPos == current.RankingPosition) return;

        var existingAtTarget = _allEntries.FirstOrDefault(e => e.RankingPosition == targetPos);
        _allEntries.Remove(current);
        var moved = current with { RankingPosition = targetPos };
        _allEntries.Add(moved);

        if (existingAtTarget is not null)
        {
            _allEntries.Remove(existingAtTarget);
            _allEntries.Add(existingAtTarget with { RankingPosition = current.RankingPosition });
        }

        _allEntries.Sort((a, b) => a.RankingPosition.CompareTo(b.RankingPosition));
        MarkDirty();
        RebuildFilteredRankings();
        SelectedEntry = moved;
        OnPropertyChanged(nameof(SummaryText));
        Status = $"Moved {moved.WorkerName} to #{moved.RankingPosition}.";
    }

    private void RemoveSelectedRank()
    {
        if (SelectedEntry is null) return;
        var target = SelectedEntry;
        _allEntries.Remove(target);
        MarkDirty();
        RebuildFilteredRankings();
        SelectedEntry = FilteredRankings.FirstOrDefault();
        OnPropertyChanged(nameof(SummaryText));
        Status = $"Removed #{target.RankingPosition} ({target.WorkerName}).";
    }

    private void ClearYearEntries()
    {
        if (_allEntries.Count == 0) return;
        if (!PwrMessageBox.Confirm($"Clear all {_allEntries.Count} ranked entries for {_rankingYear}?", "Clear Year"))
            return;
        _allEntries.Clear();
        MarkDirty();
        RebuildFilteredRankings();
        SelectedEntry = null;
        EntryPosition = "1";
        OnPropertyChanged(nameof(SummaryText));
        Status = "Cleared all entries for this year (not saved yet).";
    }

    private void SaveYear()
    {
        var yr = Math.Clamp(ParseInt(_rankingYear, 0), 1900, 2150);
        if (yr < 1900)
        {
            PwrMessageBox.ShowWarning("Enter a valid Ranking Year (1900–2150).", "Power 500");
            return;
        }

        try
        {
            using var conn = OpenConnection(readOnly: false);

            if (_originalYear.HasValue && _originalYear.Value != yr)
            {
                using var delOld = conn.CreateCommand();
                delOld.CommandText = "DELETE FROM [tblPower500] WHERE [RankingYear] = ?";
                delOld.Parameters.Add("@p1", OleDbType.Integer).Value = _originalYear.Value;
                delOld.ExecuteNonQuery();
            }

            using (var delCur = conn.CreateCommand())
            {
                delCur.CommandText = "DELETE FROM [tblPower500] WHERE [RankingYear] = ?";
                delCur.Parameters.Add("@p1", OleDbType.Integer).Value = yr;
                delCur.ExecuteNonQuery();
            }

            foreach (var entry in _allEntries.OrderBy(e => e.RankingPosition))
            {
                using var ins = conn.CreateCommand();
                ins.CommandText = "INSERT INTO [tblPower500] ([RankingYear], [RankingPosition], [WorkerUID]) VALUES (?, ?, ?)";
                ins.Parameters.Add("@p1", OleDbType.Integer).Value = yr;
                ins.Parameters.Add("@p2", OleDbType.Integer).Value = entry.RankingPosition;
                ins.Parameters.Add("@p3", OleDbType.Integer).Value = entry.WorkerUid;
                ins.ExecuteNonQuery();
            }

            _originalYear = yr;
            _isDirty = false;
            _back();
        }
        catch (Exception ex)
        {
            Status = "Save failed: " + ex.Message;
            PwrMessageBox.ShowError("Unable to save Power 500 rankings.\n\n" + ex.Message, "Power 500");
        }
    }

    private void DeleteYear()
    {
        if (!_originalYear.HasValue)
        {
            _back();
            return;
        }

        if (!PwrMessageBox.Confirm($"Delete all Power 500 rankings for {_originalYear.Value}?", "Delete Power 500 Year"))
            return;

        try
        {
            using var conn = OpenConnection(readOnly: false);
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "DELETE FROM [tblPower500] WHERE [RankingYear] = ?";
            cmd.Parameters.Add("@p1", OleDbType.Integer).Value = _originalYear.Value;
            cmd.ExecuteNonQuery();
            _isDirty = false;
            _back();
        }
        catch (Exception ex)
        {
            Status = "Delete failed: " + ex.Message;
            PwrMessageBox.ShowError("Unable to delete Power 500 year.\n\n" + ex.Message, "Power 500");
        }
    }

    private void CloseWithPrompt()
    {
        if (_isDirty && !PwrMessageBox.Confirm("You have unsaved Power 500 changes. Leave without saving?", "Unsaved Changes"))
            return;
        _back();
    }

    private void RebuildFilteredRankings()
    {
        var query = _listFilterText.Trim();
        FilteredRankings.Clear();
        foreach (var e in _allEntries.OrderBy(x => x.RankingPosition))
        {
            if (string.IsNullOrEmpty(query)
                || e.WorkerName.Contains(query, StringComparison.OrdinalIgnoreCase)
                || e.PositionText.Contains(query, StringComparison.OrdinalIgnoreCase))
            {
                FilteredRankings.Add(e);
            }
        }
    }

    private int NextOpenPosition(int start = 1)
    {
        var used = _allEntries.Select(e => e.RankingPosition).ToHashSet();
        for (var p = Math.Clamp(start, 1, 500); p <= 500; p++)
            if (!used.Contains(p)) return p;
        for (var p = 1; p <= 500; p++)
            if (!used.Contains(p)) return p;
        return 500;
    }

    private void MarkDirty() { if (!_isLoading) _isDirty = true; }

    private static int ParseInt(string raw, int fallback) =>
        int.TryParse((raw ?? "").Replace(",", "").Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var v) ? v : fallback;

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