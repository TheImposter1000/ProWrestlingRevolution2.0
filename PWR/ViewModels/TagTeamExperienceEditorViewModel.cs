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
/// Solo Database Editor ViewModel for Tag Team Experience (tblTagTeamExperience).
/// Composite key: (Worker1, Worker2). Experience is stored as NUMERIC (0..100).
/// </summary>
public sealed class TagTeamExperienceEditorViewModel : ViewModelBase
{
    private readonly string _databasePath;
    private readonly Action _back;

    private int? _originalWorker1;
    private int? _originalWorker2;
    private int _worker1Uid;
    private int _worker2Uid;
    private int _experience = 25;
    private bool _isDirty;
    private bool _isLoading;
    private string _status = "";

    public IReadOnlyList<WorkerOption> Workers { get; }

    public bool IsExistingRecord => _originalWorker1.HasValue && _originalWorker2.HasValue;
    public string ScreenSubtitle => IsExistingRecord ? "EDITING TAG TEAM EXPERIENCE" : "NEW TAG TEAM EXPERIENCE";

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

    public int Experience
    {
        get => _experience;
        set
        {
            var clamped = Math.Clamp(value, 0, 100);
            if (Set(ref _experience, clamped))
            {
                OnPropertyChanged(nameof(ExperienceText));
                OnPropertyChanged(nameof(ExperienceTier));
                OnPropertyChanged(nameof(PairSummary));
                MarkDirty();
            }
        }
    }

    public string ExperienceText => $"{_experience}%";

    public string ExperienceTier => _experience switch
    {
        <= 0 => "None (Unfamiliar)",
        < 25 => "Novice",
        < 50 => "Developing",
        < 75 => "Experienced",
        < 90 => "Veteran",
        _ => "Legendary Chemistry"
    };

    public string PairSummary
    {
        get
        {
            var w1 = Workers.FirstOrDefault(w => w.Code == _worker1Uid)?.Label ?? "(Partner 1)";
            var w2 = Workers.FirstOrDefault(w => w.Code == _worker2Uid)?.Label ?? "(Partner 2)";
            return $"{w1} & {w2}  •  {_experience}% ({ExperienceTier})";
        }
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

    public TagTeamExperienceEditorViewModel(string databasePath, object? recordKey, Action back)
    {
        _databasePath = AccessDatabaseService.ValidateMdbPath(databasePath);
        _back = back;

        Workers = LoadWorkers();

        SaveCommand = new RelayCommand(() => SaveRecord(closeAfterSave: true));
        SaveAndContinueCommand = new RelayCommand(() => SaveRecord(closeAfterSave: false));
        DeleteCommand = new RelayCommand(DeleteRecord);
        BackCommand = new RelayCommand(RequestBack);

        if (TryParseCompositeKey(recordKey, out var w1, out var w2))
        {
            LoadRecord(w1, w2);
        }
        else
        {
            ResetForNewEntry();
        }
    }

    private static bool TryParseCompositeKey(object? recordKey, out int worker1, out int worker2)
    {
        worker1 = 0;
        worker2 = 0;
        if (recordKey is not string s || string.IsNullOrWhiteSpace(s)) return false;
        var parts = s.Split('|');
        return parts.Length == 2
            && int.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out worker1)
            && int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out worker2)
            && worker1 > 0 && worker2 > 0;
    }

    private void MarkDirty()
    {
        if (!_isLoading) _isDirty = true;
    }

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
            var name = reader.IsDBNull(1)
                ? $"Worker #{uid}"
                : Convert.ToString(reader.GetValue(1), CultureInfo.InvariantCulture) ?? $"Worker #{uid}";
            list.Add(new WorkerOption(uid, name));
        }
        return list.ToArray();
    }

    private void LoadRecord(int worker1, int worker2)
    {
        _isLoading = true;
        try
        {
            using var connection = OpenConnection(readOnly: true);
            using var cmd = connection.CreateCommand();
            cmd.CommandText = """
                SELECT [Worker1], [Worker2], [Experience]
                FROM [tblTagTeamExperience]
                WHERE [Worker1] = ? AND [Worker2] = ?
                """;
            cmd.Parameters.AddWithValue("?", worker1);
            cmd.Parameters.AddWithValue("?", worker2);

            using var reader = cmd.ExecuteReader();
            if (!reader.Read())
            {
                ResetForNewEntry();
                Status = "Selected Tag Team Experience entry was not found. Creating a new record.";
                return;
            }

            _originalWorker1 = worker1;
            _originalWorker2 = worker2;
            _worker1Uid = reader.IsDBNull(0) ? worker1 : Convert.ToInt32(reader.GetValue(0), CultureInfo.InvariantCulture);
            _worker2Uid = reader.IsDBNull(1) ? worker2 : Convert.ToInt32(reader.GetValue(1), CultureInfo.InvariantCulture);
            _experience = reader.IsDBNull(2)
                ? 0
                : Math.Clamp((int)Math.Round(Convert.ToDecimal(reader.GetValue(2), CultureInfo.InvariantCulture)), 0, 100);

            NotifyAllFields();
            _isDirty = false;
            Status = "Loaded Tag Team Experience record.";
        }
        finally
        {
            _isLoading = false;
        }
    }

    private void ResetForNewEntry()
    {
        _isLoading = true;
        try
        {
            _originalWorker1 = null;
            _originalWorker2 = null;
            _worker1Uid = 0;
            _worker2Uid = 0;
            _experience = 25;

            NotifyAllFields();
            _isDirty = false;
            Status = "Select two workers and set their shared Tag Team Experience (0–100).";
        }
        finally
        {
            _isLoading = false;
        }
    }

    private void NotifyAllFields()
    {
        OnPropertyChanged(nameof(IsExistingRecord));
        OnPropertyChanged(nameof(ScreenSubtitle));
        OnPropertyChanged(nameof(Worker1Uid));
        OnPropertyChanged(nameof(Worker2Uid));
        OnPropertyChanged(nameof(Experience));
        OnPropertyChanged(nameof(ExperienceText));
        OnPropertyChanged(nameof(ExperienceTier));
        OnPropertyChanged(nameof(PairSummary));
    }

    private bool PairExists(OleDbConnection connection, int w1, int w2)
    {
        using var cmd = connection.CreateCommand();
        cmd.CommandText = """
            SELECT COUNT(*)
            FROM [tblTagTeamExperience]
            WHERE ([Worker1] = ? AND [Worker2] = ?)
               OR ([Worker1] = ? AND [Worker2] = ?)
            """;
        cmd.Parameters.AddWithValue("?", w1);
        cmd.Parameters.AddWithValue("?", w2);
        cmd.Parameters.AddWithValue("?", w2);
        cmd.Parameters.AddWithValue("?", w1);
        var count = Convert.ToInt32(cmd.ExecuteScalar(), CultureInfo.InvariantCulture);
        return count > 0;
    }

    private void SaveRecord(bool closeAfterSave)
    {
        if (_worker1Uid <= 0 || _worker2Uid <= 0)
        {
            PwrMessageBox.ShowWarning("Please select both Worker 1 and Worker 2 before saving.", "Missing Partner");
            return;
        }

        if (_worker1Uid == _worker2Uid)
        {
            PwrMessageBox.ShowWarning("Worker 1 and Worker 2 cannot be the same worker.", "Invalid Pair");
            return;
        }

        try
        {
            using var connection = OpenConnection(readOnly: false);

            var pairChanged = !IsExistingRecord
                || !((_originalWorker1 == _worker1Uid && _originalWorker2 == _worker2Uid)
                  || (_originalWorker1 == _worker2Uid && _originalWorker2 == _worker1Uid));

            if (pairChanged && PairExists(connection, _worker1Uid, _worker2Uid))
            {
                PwrMessageBox.ShowWarning(
                    "A Tag Team Experience record already exists for these two workers.",
                    "Duplicate Pair");
                return;
            }

            if (IsExistingRecord)
            {
                using var cmd = connection.CreateCommand();
                cmd.CommandText = """
                    UPDATE [tblTagTeamExperience]
                    SET [Worker1] = ?,
                        [Worker2] = ?,
                        [Experience] = ?
                    WHERE [Worker1] = ? AND [Worker2] = ?
                    """;
                cmd.Parameters.AddWithValue("?", _worker1Uid);
                cmd.Parameters.AddWithValue("?", _worker2Uid);
                cmd.Parameters.AddWithValue("?", (decimal)_experience);
                cmd.Parameters.AddWithValue("?", _originalWorker1!.Value);
                cmd.Parameters.AddWithValue("?", _originalWorker2!.Value);
                cmd.ExecuteNonQuery();
            }
            else
            {
                using var cmd = connection.CreateCommand();
                cmd.CommandText = """
                    INSERT INTO [tblTagTeamExperience] ([Worker1], [Worker2], [Experience])
                    VALUES (?, ?, ?)
                    """;
                cmd.Parameters.AddWithValue("?", _worker1Uid);
                cmd.Parameters.AddWithValue("?", _worker2Uid);
                cmd.Parameters.AddWithValue("?", (decimal)_experience);
                cmd.ExecuteNonQuery();
            }

            _originalWorker1 = _worker1Uid;
            _originalWorker2 = _worker2Uid;
            OnPropertyChanged(nameof(IsExistingRecord));
            OnPropertyChanged(nameof(ScreenSubtitle));
            _isDirty = false;

            var summary = PairSummary;
            Status = $"Saved {summary}.";

            if (closeAfterSave)
            {
                _back();
            }
            else
            {
                ResetForNewEntry();
                Status = $"Saved {summary}. Ready for next entry.";
            }
        }
        catch (Exception ex)
        {
            PwrMessageBox.ShowError($"Failed to save Tag Team Experience:\n{ex.Message}", "Save Error");
        }
    }

    private void DeleteRecord()
    {
        if (!IsExistingRecord) return;
        if (!PwrMessageBox.Confirm($"Delete Tag Team Experience for {PairSummary}?", "Delete Tag Team Experience"))
            return;

        try
        {
            using var connection = OpenConnection(readOnly: false);
            using var cmd = connection.CreateCommand();
            cmd.CommandText = "DELETE FROM [tblTagTeamExperience] WHERE [Worker1] = ? AND [Worker2] = ?";
            cmd.Parameters.AddWithValue("?", _originalWorker1!.Value);
            cmd.Parameters.AddWithValue("?", _originalWorker2!.Value);
            cmd.ExecuteNonQuery();

            _isDirty = false;
            _back();
        }
        catch (Exception ex)
        {
            PwrMessageBox.ShowError($"Failed to delete Tag Team Experience:\n{ex.Message}", "Delete Error");
        }
    }

    private void RequestBack()
    {
        if (_isDirty && !PwrMessageBox.Confirm("Discard unsaved changes to Tag Team Experience?", "Unsaved Changes"))
            return;
        _back();
    }
}