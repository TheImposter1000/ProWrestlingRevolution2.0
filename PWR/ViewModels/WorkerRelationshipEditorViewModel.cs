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
/// Solo Database Editor ViewModel for Worker Relationships (tblWorkerRelationship).
/// Columns: [Record Name] (PK), [Worker 1], [Worker 2], FamilyRelationship, PersonalRelationship,
/// ProfessionalRelationship, RomanticRelationship, MentorProtege.
/// </summary>
public sealed class WorkerRelationshipEditorViewModel : ViewModelBase
{
    public static readonly IReadOnlyList<WorkerOption> DefaultFamilyOptions = DatabaseClassificationCatalog.FamilyRelationship;

    public static readonly IReadOnlyList<WorkerOption> DefaultPersonalOptions = DatabaseClassificationCatalog.PersonalRelationship;

    public static readonly IReadOnlyList<WorkerOption> DefaultProfessionalOptions = DatabaseClassificationCatalog.ProfessionalRelationship;

    public static readonly IReadOnlyList<WorkerOption> DefaultRomanticOptions = DatabaseClassificationCatalog.RomanticRelationship;

    private readonly string _databasePath;
    private readonly Action _back;

    private string? _originalRecordName;
    private string _recordName = "";
    private int _worker1Uid;
    private int _worker2Uid;
    private int _familyRelationship;
    private int _personalRelationship;
    private int _professionalRelationship;
    private int _romanticRelationship;
    private bool _mentorProtege;

    private bool _isDirty;
    private bool _isLoading;
    private string _status = "";

    public IReadOnlyList<WorkerOption> Workers { get; }
    public IReadOnlyList<WorkerOption> FamilyOptions => DefaultFamilyOptions;
    public IReadOnlyList<WorkerOption> PersonalOptions => DefaultPersonalOptions;
    public IReadOnlyList<WorkerOption> ProfessionalOptions => DefaultProfessionalOptions;
    public IReadOnlyList<WorkerOption> RomanticOptions => DefaultRomanticOptions;

    public bool IsExistingRecord => !string.IsNullOrWhiteSpace(_originalRecordName);
    public string ScreenSubtitle => IsExistingRecord ? "EDITING WORKER RELATIONSHIP" : "NEW WORKER RELATIONSHIP";

    public string RecordName { get => _recordName; set { if (Set(ref _recordName, value ?? "")) MarkDirty(); } }
    public int Worker1Uid { get => _worker1Uid; set { if (Set(ref _worker1Uid, value)) { OnPropertyChanged(nameof(SummaryText)); MarkDirty(); } } }
    public int Worker2Uid { get => _worker2Uid; set { if (Set(ref _worker2Uid, value)) { OnPropertyChanged(nameof(SummaryText)); MarkDirty(); } } }
    public int FamilyRelationship { get => _familyRelationship; set { if (Set(ref _familyRelationship, value)) { OnPropertyChanged(nameof(SummaryText)); MarkDirty(); } } }
    public int PersonalRelationship { get => _personalRelationship; set { if (Set(ref _personalRelationship, value)) { OnPropertyChanged(nameof(SummaryText)); MarkDirty(); } } }
    public int ProfessionalRelationship { get => _professionalRelationship; set { if (Set(ref _professionalRelationship, value)) { OnPropertyChanged(nameof(SummaryText)); MarkDirty(); } } }
    public int RomanticRelationship { get => _romanticRelationship; set { if (Set(ref _romanticRelationship, value)) { OnPropertyChanged(nameof(SummaryText)); MarkDirty(); } } }
    public bool MentorProtege { get => _mentorProtege; set { if (Set(ref _mentorProtege, value)) { OnPropertyChanged(nameof(SummaryText)); MarkDirty(); } } }

    public string SummaryText
    {
        get
        {
            var w1 = Workers.FirstOrDefault(x => x.Code == _worker1Uid)?.Label ?? "(Worker 1)";
            var w2 = Workers.FirstOrDefault(x => x.Code == _worker2Uid)?.Label ?? "(Worker 2)";
            var tags = new List<string>();
            if (_familyRelationship > 0) tags.Add(FamilyOptions.FirstOrDefault(x => x.Code == _familyRelationship)?.Label ?? "Family");
            if (_personalRelationship > 0) tags.Add(PersonalOptions.FirstOrDefault(x => x.Code == _personalRelationship)?.Label ?? "Personal");
            if (_professionalRelationship > 0) tags.Add(ProfessionalOptions.FirstOrDefault(x => x.Code == _professionalRelationship)?.Label ?? "Pro");
            if (_romanticRelationship > 0) tags.Add(RomanticOptions.FirstOrDefault(x => x.Code == _romanticRelationship)?.Label ?? "Romantic");
            if (_mentorProtege) tags.Add("Mentor / Protégé");
            var detail = tags.Count == 0 ? "No active links set" : string.Join("  •  ", tags);
            return $"{w1} & {w2}  —  {detail}";
        }
    }

    public string Status { get => _status; private set => Set(ref _status, value); }

    public ICommand AutoNameCommand { get; }
    public ICommand SaveCommand { get; }
    public ICommand SaveAndContinueCommand { get; }
    public ICommand DeleteCommand { get; }
    public ICommand BackCommand { get; }

    public WorkerRelationshipEditorViewModel(string databasePath, object? recordKey, Action back)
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
            Status = "Creating a new Worker Relationship.";
    }

    private void ApplyAutoName()
    {
        var w1 = Workers.FirstOrDefault(x => x.Code == _worker1Uid && x.Code > 0)?.Label;
        var w2 = Workers.FirstOrDefault(x => x.Code == _worker2Uid && x.Code > 0)?.Label;
        if (string.IsNullOrWhiteSpace(w1) || string.IsNullOrWhiteSpace(w2))
        {
            Status = "Select both workers before auto-naming.";
            return;
        }
        RecordName = $"{w1} & {w2}";
        Status = "Record name generated.";
    }

    private void LoadRecord(string recordName)
    {
        _isLoading = true;
        try
        {
            using var conn = OpenConnection(readOnly: true);
            using var cmd = conn.CreateCommand();
            cmd.CommandText = @"SELECT [Record Name], [Worker 1], [Worker 2], [FamilyRelationship], [PersonalRelationship],
[ProfessionalRelationship], [RomanticRelationship], [MentorProtege]
FROM [tblWorkerRelationship] WHERE [Record Name] = ?";
            cmd.Parameters.AddWithValue("@p1", recordName);
            using var r = cmd.ExecuteReader();
            if (r.Read())
            {
                _originalRecordName = r.IsDBNull(0) ? recordName : Convert.ToString(r.GetValue(0), CultureInfo.InvariantCulture) ?? recordName;
                _recordName = _originalRecordName;
                _worker1Uid = r.IsDBNull(1) ? 0 : Convert.ToInt32(r.GetValue(1), CultureInfo.InvariantCulture);
                _worker2Uid = r.IsDBNull(2) ? 0 : Convert.ToInt32(r.GetValue(2), CultureInfo.InvariantCulture);
                _familyRelationship = r.IsDBNull(3) ? 0 : Convert.ToInt32(r.GetValue(3), CultureInfo.InvariantCulture);
                _personalRelationship = r.IsDBNull(4) ? 0 : Convert.ToInt32(r.GetValue(4), CultureInfo.InvariantCulture);
                _professionalRelationship = r.IsDBNull(5) ? 0 : Convert.ToInt32(r.GetValue(5), CultureInfo.InvariantCulture);
                _romanticRelationship = r.IsDBNull(6) ? 0 : Convert.ToInt32(r.GetValue(6), CultureInfo.InvariantCulture);
                _mentorProtege = !r.IsDBNull(7) && Convert.ToBoolean(r.GetValue(7), CultureInfo.InvariantCulture);
                NotifyAll();
                _isDirty = false;
                Status = $"Loaded '{_recordName}'.";
            }
            else
            {
                Status = "Record not found — creating a new Worker Relationship.";
            }
        }
        catch (Exception ex)
        {
            Status = "Load failed: " + ex.Message;
            PwrMessageBox.ShowError("Could not load Worker Relationship.\n\n" + ex.Message, "Worker Relationship");
        }
        finally
        {
            _isLoading = false;
        }
    }

    private void SaveRecord(bool closeAfterSave)
    {
        var invalidClassification = DatabaseClassificationCatalog.InvalidSelection(
            ("Family Relationship", DatabaseClassificationCatalog.FamilyRelationship, _familyRelationship),
            ("Personal Relationship", DatabaseClassificationCatalog.PersonalRelationship, _personalRelationship),
            ("Professional Relationship", DatabaseClassificationCatalog.ProfessionalRelationship, _professionalRelationship),
            ("Romantic Relationship", DatabaseClassificationCatalog.RomanticRelationship, _romanticRelationship));
        if (invalidClassification is not null)
        {
            PwrMessageBox.ShowWarning(invalidClassification, "Invalid Classification");
            return;
        }

        if (_worker1Uid <= 0 || _worker2Uid <= 0)
        {
            PwrMessageBox.ShowWarning("Select both Worker 1 and Worker 2 before saving.", "Worker Relationship");
            return;
        }

        if (_worker1Uid == _worker2Uid)
        {
            PwrMessageBox.ShowWarning("Worker 1 and Worker 2 must be different workers.", "Worker Relationship");
            return;
        }

        if (string.IsNullOrWhiteSpace(_recordName))
            ApplyAutoName();

        var trimmedName = _recordName.Trim();
        if (string.IsNullOrWhiteSpace(trimmedName))
        {
            PwrMessageBox.ShowWarning("Enter a Record Name before saving.", "Worker Relationship");
            return;
        }

        try
        {
            using var conn = OpenConnection(readOnly: false);

            var renaming = IsExistingRecord && !string.Equals(_originalRecordName, trimmedName, StringComparison.OrdinalIgnoreCase);
            if (!IsExistingRecord || renaming)
            {
                using var checkCmd = conn.CreateCommand();
                checkCmd.CommandText = "SELECT COUNT(*) FROM [tblWorkerRelationship] WHERE [Record Name] = ?";
                checkCmd.Parameters.AddWithValue("@p1", trimmedName);
                var exists = Convert.ToInt32(checkCmd.ExecuteScalar() ?? 0, CultureInfo.InvariantCulture) > 0;
                if (exists)
                {
                    PwrMessageBox.ShowWarning($"A Worker Relationship named '{trimmedName}' already exists.", "Worker Relationship");
                    return;
                }
            }

            if (IsExistingRecord)
            {
                using var cmd = conn.CreateCommand();
                cmd.CommandText = @"UPDATE [tblWorkerRelationship]
SET [Record Name] = ?, [Worker 1] = ?, [Worker 2] = ?, [FamilyRelationship] = ?, [PersonalRelationship] = ?,
    [ProfessionalRelationship] = ?, [RomanticRelationship] = ?, [MentorProtege] = ?
WHERE [Record Name] = ?";
                AddFields(cmd, trimmedName);
                cmd.Parameters.AddWithValue("@orig", _originalRecordName!);
                cmd.ExecuteNonQuery();
            }
            else
            {
                using var cmd = conn.CreateCommand();
                cmd.CommandText = @"INSERT INTO [tblWorkerRelationship]
([Record Name], [Worker 1], [Worker 2], [FamilyRelationship], [PersonalRelationship], [ProfessionalRelationship], [RomanticRelationship], [MentorProtege])
VALUES (?, ?, ?, ?, ?, ?, ?, ?)";
                AddFields(cmd, trimmedName);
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
                Status = $"Saved '{trimmedName}'. Ready for a new Worker Relationship.";
            }
        }
        catch (Exception ex)
        {
            Status = "Save failed: " + ex.Message;
            PwrMessageBox.ShowError("Could not save Worker Relationship.\n\n" + ex.Message, "Worker Relationship");
        }
    }

    private void AddFields(OleDbCommand cmd, string trimmedName)
    {
        cmd.Parameters.AddWithValue("@p1", trimmedName);
        cmd.Parameters.AddWithValue("@p2", _worker1Uid);
        cmd.Parameters.AddWithValue("@p3", _worker2Uid);
        cmd.Parameters.AddWithValue("@p4", (byte)Math.Clamp(_familyRelationship, 0, 255));
        cmd.Parameters.AddWithValue("@p5", (byte)Math.Clamp(_personalRelationship, 0, 255));
        cmd.Parameters.AddWithValue("@p6", (byte)Math.Clamp(_professionalRelationship, 0, 255));
        cmd.Parameters.AddWithValue("@p7", (byte)Math.Clamp(_romanticRelationship, 0, 255));
        cmd.Parameters.AddWithValue("@p8", _mentorProtege);
    }

    private void DeleteRecord()
    {
        if (!IsExistingRecord) return;
        if (!PwrMessageBox.Confirm($"Delete Worker Relationship '{_originalRecordName}'?", "Delete Relationship"))
            return;

        try
        {
            using var conn = OpenConnection(readOnly: false);
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "DELETE FROM [tblWorkerRelationship] WHERE [Record Name] = ?";
            cmd.Parameters.AddWithValue("@p1", _originalRecordName!);
            cmd.ExecuteNonQuery();
            _isDirty = false;
            _back();
        }
        catch (Exception ex)
        {
            Status = "Delete failed: " + ex.Message;
            PwrMessageBox.ShowError("Could not delete Worker Relationship.\n\n" + ex.Message, "Worker Relationship");
        }
    }

    private void CloseWithPrompt()
    {
        if (_isDirty && !PwrMessageBox.Confirm("Discard unsaved changes to this Worker Relationship?", "Unsaved Changes"))
            return;
        _back();
    }

    private void ResetForNew()
    {
        _isLoading = true;
        _originalRecordName = null;
        _recordName = "";
        _worker1Uid = 0;
        _worker2Uid = 0;
        _familyRelationship = 0;
        _personalRelationship = 0;
        _professionalRelationship = 0;
        _romanticRelationship = 0;
        _mentorProtege = false;
        _isDirty = false;
        NotifyAll();
        _isLoading = false;
    }

    private void NotifyAll()
    {
        OnPropertyChanged(nameof(IsExistingRecord));
        OnPropertyChanged(nameof(ScreenSubtitle));
        OnPropertyChanged(nameof(RecordName));
        OnPropertyChanged(nameof(Worker1Uid));
        OnPropertyChanged(nameof(Worker2Uid));
        OnPropertyChanged(nameof(FamilyRelationship));
        OnPropertyChanged(nameof(PersonalRelationship));
        OnPropertyChanged(nameof(ProfessionalRelationship));
        OnPropertyChanged(nameof(RomanticRelationship));
        OnPropertyChanged(nameof(MentorProtege));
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