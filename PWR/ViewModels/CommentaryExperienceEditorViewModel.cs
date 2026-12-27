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
/// Solo Database Editor ViewModel for Commentary Experience (tblCommentaryExperience).
/// Columns: [Record Name] (PK), [Commentator 1], [Commentator 2], [Experience] (BYTE 0..100).
/// </summary>
public sealed class CommentaryExperienceEditorViewModel : ViewModelBase
{
    private readonly string _databasePath;
    private readonly Action _back;

    private string? _originalRecordName;
    private string _recordName = "";
    private int _commentator1Uid;
    private int _commentator2Uid;
    private int _experience = 25;
    private bool _isDirty;
    private bool _isLoading;
    private string _status = "";

    public IReadOnlyList<WorkerOption> Workers { get; }

    public bool IsExistingRecord => !string.IsNullOrWhiteSpace(_originalRecordName);
    public string ScreenSubtitle => IsExistingRecord ? "EDITING COMMENTARY EXPERIENCE" : "NEW COMMENTARY EXPERIENCE";

    public string RecordName
    {
        get => _recordName;
        set { if (Set(ref _recordName, value ?? "")) MarkDirty(); }
    }

    public int Commentator1Uid
    {
        get => _commentator1Uid;
        set
        {
            if (Set(ref _commentator1Uid, value))
            {
                OnPropertyChanged(nameof(PairSummary));
                MarkDirty();
            }
        }
    }

    public int Commentator2Uid
    {
        get => _commentator2Uid;
        set
        {
            if (Set(ref _commentator2Uid, value))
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
                OnPropertyChanged(nameof(ExperienceInput));
                OnPropertyChanged(nameof(ExperienceText));
                OnPropertyChanged(nameof(ExperienceTier));
                OnPropertyChanged(nameof(PairSummary));
                MarkDirty();
            }
        }
    }

    public string ExperienceInput
    {
        get => _experience.ToString(CultureInfo.InvariantCulture);
        set
        {
            if (int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed))
                Experience = parsed;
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
        _ => "Legendary Booth"
    };

    public string PairSummary
    {
        get
        {
            var c1 = Workers.FirstOrDefault(w => w.Code == _commentator1Uid)?.Label ?? "(Commentator 1)";
            var c2 = Workers.FirstOrDefault(w => w.Code == _commentator2Uid)?.Label ?? "(Commentator 2)";
            return $"{c1} & {c2}  •  {_experience}% ({ExperienceTier})";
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

    public CommentaryExperienceEditorViewModel(string databasePath, object? recordKey, Action back)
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
            Status = "Creating a new Commentary Experience record.";
    }

    private void ApplyAutoName()
    {
        var c1 = Workers.FirstOrDefault(w => w.Code == _commentator1Uid && w.Code > 0)?.Label;
        var c2 = Workers.FirstOrDefault(w => w.Code == _commentator2Uid && w.Code > 0)?.Label;
        if (string.IsNullOrWhiteSpace(c1) || string.IsNullOrWhiteSpace(c2))
        {
            Status = "Select both commentators before auto-naming.";
            return;
        }
        RecordName = $"{c1} & {c2}";
        Status = "Record name generated.";
    }

    private void LoadRecord(string recordName)
    {
        _isLoading = true;
        try
        {
            using var conn = OpenConnection(readOnly: true);
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "SELECT [Record Name], [Commentator 1], [Commentator 2], [Experience] FROM [tblCommentaryExperience] WHERE [Record Name] = ?";
            cmd.Parameters.AddWithValue("@p1", recordName);
            using var r = cmd.ExecuteReader();
            if (r.Read())
            {
                _originalRecordName = r.IsDBNull(0) ? recordName : Convert.ToString(r.GetValue(0), CultureInfo.InvariantCulture) ?? recordName;
                _recordName = _originalRecordName;
                _commentator1Uid = r.IsDBNull(1) ? 0 : Convert.ToInt32(r.GetValue(1), CultureInfo.InvariantCulture);
                _commentator2Uid = r.IsDBNull(2) ? 0 : Convert.ToInt32(r.GetValue(2), CultureInfo.InvariantCulture);
                _experience = r.IsDBNull(3) ? 0 : Math.Clamp(Convert.ToInt32(r.GetValue(3), CultureInfo.InvariantCulture), 0, 100);
                NotifyAll();
                _isDirty = false;
                Status = $"Loaded '{_recordName}'.";
            }
            else
            {
                Status = "Record not found — creating a new Commentary Experience entry.";
            }
        }
        catch (Exception ex)
        {
            Status = "Failed to load Commentary Experience: " + ex.Message;
            PwrMessageBox.ShowError("Could not load Commentary Experience record.\n\n" + ex.Message, "Commentary Experience");
        }
        finally
        {
            _isLoading = false;
        }
    }

    private void SaveRecord(bool closeAfterSave)
    {
        if (_commentator1Uid <= 0 || _commentator2Uid <= 0)
        {
            PwrMessageBox.ShowWarning("Select both Commentator 1 and Commentator 2 before saving.", "Commentary Experience");
            return;
        }

        if (_commentator1Uid == _commentator2Uid)
        {
            PwrMessageBox.ShowWarning("Commentator 1 and Commentator 2 must be different workers.", "Commentary Experience");
            return;
        }

        if (string.IsNullOrWhiteSpace(_recordName))
            ApplyAutoName();

        var trimmedName = _recordName.Trim();
        if (string.IsNullOrWhiteSpace(trimmedName))
        {
            PwrMessageBox.ShowWarning("Enter a Record Name before saving.", "Commentary Experience");
            return;
        }

        try
        {
            using var conn = OpenConnection(readOnly: false);

            var renaming = IsExistingRecord && !string.Equals(_originalRecordName, trimmedName, StringComparison.OrdinalIgnoreCase);
            if (!IsExistingRecord || renaming)
            {
                using var checkCmd = conn.CreateCommand();
                checkCmd.CommandText = "SELECT COUNT(*) FROM [tblCommentaryExperience] WHERE [Record Name] = ?";
                checkCmd.Parameters.AddWithValue("@p1", trimmedName);
                var exists = Convert.ToInt32(checkCmd.ExecuteScalar() ?? 0, CultureInfo.InvariantCulture) > 0;
                if (exists)
                {
                    PwrMessageBox.ShowWarning($"A Commentary Experience record named '{trimmedName}' already exists.", "Commentary Experience");
                    return;
                }
            }

            if (IsExistingRecord)
            {
                using var cmd = conn.CreateCommand();
                cmd.CommandText = @"UPDATE [tblCommentaryExperience]
SET [Record Name] = ?, [Commentator 1] = ?, [Commentator 2] = ?, [Experience] = ?
WHERE [Record Name] = ?";
                cmd.Parameters.AddWithValue("@p1", trimmedName);
                cmd.Parameters.AddWithValue("@p2", _commentator1Uid);
                cmd.Parameters.AddWithValue("@p3", _commentator2Uid);
                cmd.Parameters.AddWithValue("@p4", (byte)Math.Clamp(_experience, 0, 100));
                cmd.Parameters.AddWithValue("@p5", _originalRecordName!);
                cmd.ExecuteNonQuery();
            }
            else
            {
                using var cmd = conn.CreateCommand();
                cmd.CommandText = @"INSERT INTO [tblCommentaryExperience] ([Record Name], [Commentator 1], [Commentator 2], [Experience])
VALUES (?, ?, ?, ?)";
                cmd.Parameters.AddWithValue("@p1", trimmedName);
                cmd.Parameters.AddWithValue("@p2", _commentator1Uid);
                cmd.Parameters.AddWithValue("@p3", _commentator2Uid);
                cmd.Parameters.AddWithValue("@p4", (byte)Math.Clamp(_experience, 0, 100));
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
                Status = $"Saved '{trimmedName}'. Ready for a new Commentary Experience entry.";
            }
        }
        catch (Exception ex)
        {
            Status = "Save failed: " + ex.Message;
            PwrMessageBox.ShowError("Could not save Commentary Experience record.\n\n" + ex.Message, "Commentary Experience");
        }
    }

    private void DeleteRecord()
    {
        if (!IsExistingRecord) return;
        if (!PwrMessageBox.Confirm($"Delete Commentary Experience record '{_originalRecordName}'?", "Delete Commentary Experience"))
            return;

        try
        {
            using var conn = OpenConnection(readOnly: false);
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "DELETE FROM [tblCommentaryExperience] WHERE [Record Name] = ?";
            cmd.Parameters.AddWithValue("@p1", _originalRecordName!);
            cmd.ExecuteNonQuery();
            _isDirty = false;
            _back();
        }
        catch (Exception ex)
        {
            Status = "Delete failed: " + ex.Message;
            PwrMessageBox.ShowError("Could not delete Commentary Experience record.\n\n" + ex.Message, "Commentary Experience");
        }
    }

    private void CloseWithPrompt()
    {
        if (_isDirty && !PwrMessageBox.Confirm("Discard unsaved changes to this Commentary Experience record?", "Unsaved Changes"))
            return;
        _back();
    }

    private void ResetForNew()
    {
        _isLoading = true;
        _originalRecordName = null;
        _recordName = "";
        _commentator1Uid = 0;
        _commentator2Uid = 0;
        _experience = 25;
        _isDirty = false;
        NotifyAll();
        _isLoading = false;
    }

    private void NotifyAll()
    {
        OnPropertyChanged(nameof(IsExistingRecord));
        OnPropertyChanged(nameof(ScreenSubtitle));
        OnPropertyChanged(nameof(RecordName));
        OnPropertyChanged(nameof(Commentator1Uid));
        OnPropertyChanged(nameof(Commentator2Uid));
        OnPropertyChanged(nameof(Experience));
        OnPropertyChanged(nameof(ExperienceInput));
        OnPropertyChanged(nameof(ExperienceText));
        OnPropertyChanged(nameof(ExperienceTier));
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