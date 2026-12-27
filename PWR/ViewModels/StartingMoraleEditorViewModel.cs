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
/// Solo Database Editor ViewModel for Starting Morale (tblStartingMorale).
/// Dropdowns map directly to PWR/Gameplay/Morale (WorkerMoraleRules, MoraleSourceRules, MoraleManagementRules):
///   - MoraleType : Morale source category (1..26)
///   - Level 1    : MoraleClass (0 = Furious .. 9 = Ecstatic)
///   - Level 2    : IncidentSignificance (1 = Insignificant .. 7 = Phenomenal)
///   - Level 3    : Specific circumstance within the selected MoraleType (1..N)
///   - Level 4    : MoraleSeriousAction / grievance state (0 = None .. 6 = Sit Out)
/// </summary>
public sealed class StartingMoraleEditorViewModel : ViewModelBase
{
    public sealed record CircumstanceOption(int Code, string Label, int Points, int SuggestedSignificance);

    public static readonly IReadOnlyList<WorkerOption> MoraleTypeOptions = DatabaseClassificationCatalog.StartingMorale.MoraleTypeOptions;

    // Matches PWR.Gameplay.Morale.WorkerMoraleRules.MoraleClass (0..9, midpoint = 5 + 10 * index)
    public static readonly IReadOnlyList<WorkerOption> MoraleClassOptions = DatabaseClassificationCatalog.StartingMorale.MoraleClassOptions;

    // Approved IncidentSignificance identifiers (1..7).
    public static readonly IReadOnlyList<WorkerOption> SignificanceOptions = DatabaseClassificationCatalog.IncidentSignificance;

    // Matches PWR.Gameplay.Morale.MoraleManagementRules.MoraleSeriousAction
    public static readonly IReadOnlyList<WorkerOption> SeriousActionOptions = DatabaseClassificationCatalog.StartingMorale.SeriousActionOptions;

    // Matches PWR.Gameplay.Morale.MoraleSourceRules.MoraleCircumstance & dynamic sources
    private static readonly Dictionary<int, IReadOnlyList<CircumstanceOption>> CircumstancesByType = DatabaseClassificationCatalog.StartingMorale.CircumstancesByType;

    private readonly string _databasePath;
    private readonly Action _back;
    private int? _uid;
    private string _recordName = "";
    private int _selectedWorkerUid;
    private int _selectedCompanyUid;
    private int _moraleType = 1;
    private int _level1 = 5; // Neutral (55)
    private int _level2 = 3; // Moderate (±5 / 30d)
    private int _level3 = 0; // Specific circumstance
    private int _level4 = 0; // None (MoraleSeriousAction)
    private DateTime? _moraleDate;
    private string _showName = "";
    private bool _isDirty;
    private bool _isLoading;
    private string _status = "";
    private IReadOnlyList<WorkerOption> _circumstanceOptions = [];

    public IReadOnlyList<WorkerOption> Workers { get; }
    public IReadOnlyList<WorkerOption> Companies { get; }
    public IReadOnlyList<WorkerOption> MoraleTypes => MoraleTypeOptions;
    public IReadOnlyList<WorkerOption> MoraleClasses => MoraleClassOptions;
    public IReadOnlyList<WorkerOption> Significances => SignificanceOptions;
    public IReadOnlyList<WorkerOption> SeriousActions => SeriousActionOptions;

    public IReadOnlyList<WorkerOption> CircumstanceOptions
    {
        get => _circumstanceOptions;
        private set => Set(ref _circumstanceOptions, value);
    }

    public int? Uid
    {
        get => _uid;
        private set
        {
            if (Set(ref _uid, value))
            {
                OnPropertyChanged(nameof(IsExistingRecord));
                OnPropertyChanged(nameof(ScreenSubtitle));
            }
        }
    }

    public bool IsExistingRecord => _uid.HasValue && _uid.Value > 0;
    public string ScreenSubtitle => IsExistingRecord ? $"EDITING MORALE #{_uid}" : "NEW STARTING MORALE";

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

    public int SelectedCompanyUid
    {
        get => _selectedCompanyUid;
        set { if (Set(ref _selectedCompanyUid, value)) MarkDirty(); }
    }

    public int MoraleType
    {
        get => _moraleType;
        set
        {
            if (!Set(ref _moraleType, value)) return;
            RefreshCircumstances(resetSelection: !_isLoading);
            OnPropertyChanged(nameof(GameplaySummary));
            MarkDirty();
        }
    }

    /// <summary>Stored in [Level 1]: MoraleClass (0 = Furious .. 9 = Ecstatic).</summary>
    public int Level1
    {
        get => _level1;
        set
        {
            var clamped = Math.Clamp(value, 0, 9);
            if (Set(ref _level1, clamped))
            {
                OnPropertyChanged(nameof(GameplaySummary));
                OnPropertyChanged(nameof(ConsequenceSummary));
                MarkDirty();
            }
        }
    }

    /// <summary>Stored in [Level 2]: IncidentSignificance (1 = Insignificant .. 7 = Phenomenal).</summary>
    public int Level2
    {
        get => _level2;
        set
        {
            if (Set(ref _level2, value))
            {
                OnPropertyChanged(nameof(GameplaySummary));
                MarkDirty();
            }
        }
    }

    /// <summary>Stored in [Level 3]: Specific circumstance code within the selected MoraleType.</summary>
    public int Level3
    {
        get => _level3;
        set
        {
            var clamped = Math.Clamp(value, 0, 255);
            if (!Set(ref _level3, clamped)) return;
            if (!_isLoading && CircumstancesByType.TryGetValue(_moraleType, out var list))
            {
                var match = list.FirstOrDefault(c => c.Code == clamped);
                if (match is not null && match.Code > 0)
                {
                    _level2 = match.SuggestedSignificance;
                    OnPropertyChanged(nameof(Level2));
                }
            }
            OnPropertyChanged(nameof(GameplaySummary));
            MarkDirty();
        }
    }

    /// <summary>Stored in [Level 4]: MoraleSeriousAction (0 = None .. 6 = Sit Out).</summary>
    public int Level4
    {
        get => _level4;
        set
        {
            var clamped = Math.Clamp(value, 0, 6);
            if (Set(ref _level4, clamped))
            {
                OnPropertyChanged(nameof(ConsequenceSummary));
                MarkDirty();
            }
        }
    }

    public DateTime? MoraleDate
    {
        get => _moraleDate;
        set { if (Set(ref _moraleDate, value)) MarkDirty(); }
    }

    public string ShowName
    {
        get => _showName;
        set { if (Set(ref _showName, value ?? "")) MarkDirty(); }
    }

    public string GameplaySummary
    {
        get
        {
            var cls = MoraleClassOptions.FirstOrDefault(o => o.Code == _level1)?.Label ?? "Neutral (55)";
            var sig = DatabaseClassificationCatalog.Label(SignificanceOptions, _level2);
            var cat = MoraleTypeOptions.FirstOrDefault(o => o.Code == _moraleType)?.Label ?? "Booking";
            var circ = _circumstanceOptions.FirstOrDefault(o => o.Code == _level3)?.Label ?? "(General)";
            return $"Class: {cls}  •  Significance: {sig}\nSource: {cat} — {circ}";
        }
    }

    public string ConsequenceSummary
    {
        get
        {
            var action = SeriousActionOptions.FirstOrDefault(o => o.Code == _level4)?.Label ?? "None";
            var risk = _level1 switch
            {
                0 => "Furious: 1d threshold, 30% release / 85% intervention, Sit Out eligible",
                1 => "Miserable: 7d threshold, 15% release / 60% intervention, Notice eligible",
                2 => "Very Unhappy: 14d threshold, 5% release / 35% intervention",
                3 => "Unhappy: 14d threshold, 15% intervention (Formal Complaint)",
                4 => "Discontent: 30d threshold, 5% intervention (Informal Complaint)",
                _ => "Neutral or Positive: No negative morale consequences"
            };
            return $"Active Action: {action}\n{risk}";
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

    public StartingMoraleEditorViewModel(string databasePath, object? recordKey, Action back)
    {
        _databasePath = AccessDatabaseService.ValidateMdbPath(databasePath);
        _back = back;

        Workers = LoadWorkers();
        Companies = LoadCompanies();

        SaveCommand = new RelayCommand(() => SaveRecord(closeAfterSave: true));
        SaveAndContinueCommand = new RelayCommand(() => SaveRecord(closeAfterSave: false));
        DeleteCommand = new RelayCommand(DeleteRecord);
        BackCommand = new RelayCommand(RequestBack);

        RefreshCircumstances(resetSelection: false);

        if (recordKey is not null
            && int.TryParse(Convert.ToString(recordKey, CultureInfo.InvariantCulture), NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsedUid)
            && parsedUid > 0)
        {
            LoadRecord(parsedUid);
        }
        else
        {
            ResetForNewEntry();
        }
    }

    private void RefreshCircumstances(bool resetSelection)
    {
        if (!CircumstancesByType.TryGetValue(_moraleType, out var items))
            items = [new CircumstanceOption(0, "(General)", 0, 0)];

        CircumstanceOptions = items.Select(c => new WorkerOption(c.Code, c.Label)).ToArray();

        if (resetSelection || CircumstanceOptions.All(o => o.Code != _level3))
        {
            _level3 = CircumstanceOptions[0].Code ?? 0;
            OnPropertyChanged(nameof(Level3));
        }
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
            var name = reader.IsDBNull(1) ? $"Worker #{uid}" : Convert.ToString(reader.GetValue(1), CultureInfo.InvariantCulture) ?? $"Worker #{uid}";
            list.Add(new WorkerOption(uid, name));
        }
        return list.ToArray();
    }

    private IReadOnlyList<WorkerOption> LoadCompanies()
    {
        var list = new List<WorkerOption> { new(0, "None (General)") };
        using var connection = OpenConnection(readOnly: true);
        using var cmd = connection.CreateCommand();
        cmd.CommandText = "SELECT [FedUID], [Name] FROM [tblCompany] ORDER BY [Name]";
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            if (reader.IsDBNull(0)) continue;
            var uid = Convert.ToInt32(reader.GetValue(0), CultureInfo.InvariantCulture);
            var name = reader.IsDBNull(1) ? $"Company #{uid}" : Convert.ToString(reader.GetValue(1), CultureInfo.InvariantCulture) ?? $"Company #{uid}";
            list.Add(new WorkerOption(uid, name));
        }
        return list.ToArray();
    }

    private void LoadRecord(int uid)
    {
        _isLoading = true;
        try
        {
            using var connection = OpenConnection(readOnly: true);
            using var cmd = connection.CreateCommand();
            cmd.CommandText = """
                SELECT [UID], [Record Name], [WorkerUID], [FedUID], [MoraleType],
                       [Level 1], [Level 2], [Level 3], [Level 4], [MoraleDate], [ShowName]
                FROM [tblStartingMorale]
                WHERE [UID] = ?
                """;
            cmd.Parameters.AddWithValue("?", uid);

            using var reader = cmd.ExecuteReader();
            if (!reader.Read())
            {
                ResetForNewEntry();
                Status = $"Starting Morale #{uid} was not found. Creating a new record.";
                return;
            }

            Uid = uid;
            _recordName = reader.IsDBNull(1) ? "" : Convert.ToString(reader.GetValue(1), CultureInfo.InvariantCulture) ?? "";
            _selectedWorkerUid = reader.IsDBNull(2) ? 0 : Convert.ToInt32(reader.GetValue(2), CultureInfo.InvariantCulture);
            _selectedCompanyUid = reader.IsDBNull(3) ? 0 : Convert.ToInt32(reader.GetValue(3), CultureInfo.InvariantCulture);
            _moraleType = reader.IsDBNull(4) ? 1 : Math.Clamp(Convert.ToInt32(reader.GetValue(4), CultureInfo.InvariantCulture), 1, 26);
            _level1 = reader.IsDBNull(5) ? 5 : Math.Clamp(Convert.ToInt32(reader.GetValue(5), CultureInfo.InvariantCulture), 0, 9);
            _level2 = reader.IsDBNull(6) ? 3 : Convert.ToInt32(reader.GetValue(6), CultureInfo.InvariantCulture);
            _level3 = reader.IsDBNull(7) ? 0 : Math.Clamp(Convert.ToInt32(reader.GetValue(7), CultureInfo.InvariantCulture), 0, 255);
            _level4 = reader.IsDBNull(8) ? 0 : Math.Clamp(Convert.ToInt32(reader.GetValue(8), CultureInfo.InvariantCulture), 0, 6);
            _moraleDate = reader.IsDBNull(9) ? null : Convert.ToDateTime(reader.GetValue(9), CultureInfo.InvariantCulture);
            _showName = reader.IsDBNull(10) ? "" : Convert.ToString(reader.GetValue(10), CultureInfo.InvariantCulture) ?? "";

            RefreshCircumstances(resetSelection: false);
            NotifyAllFields();
            _isDirty = false;
            Status = $"Loaded Starting Morale #{uid}.";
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
            Uid = null;
            _recordName = "";
            _selectedWorkerUid = 0;
            _selectedCompanyUid = 0;
            _moraleType = 1;
            _level1 = 5; // Neutral (55)
            _level2 = 3; // Moderate (±5 / 30d)
            _level3 = 0;
            _level4 = 0; // None
            _moraleDate = DateTime.Today;
            _showName = "";

            RefreshCircumstances(resetSelection: true);
            NotifyAllFields();
            _isDirty = false;
            Status = "Ready to create a new Starting Morale record.";
        }
        finally
        {
            _isLoading = false;
        }
    }

    private void NotifyAllFields()
    {
        OnPropertyChanged(nameof(RecordName));
        OnPropertyChanged(nameof(SelectedWorkerUid));
        OnPropertyChanged(nameof(SelectedCompanyUid));
        OnPropertyChanged(nameof(MoraleType));
        OnPropertyChanged(nameof(Level1));
        OnPropertyChanged(nameof(Level2));
        OnPropertyChanged(nameof(Level3));
        OnPropertyChanged(nameof(Level4));
        OnPropertyChanged(nameof(MoraleDate));
        OnPropertyChanged(nameof(ShowName));
        OnPropertyChanged(nameof(GameplaySummary));
        OnPropertyChanged(nameof(ConsequenceSummary));
    }

    private void SaveRecord(bool closeAfterSave)
    {
        var invalidClassification = DatabaseClassificationCatalog.InvalidSelection(
            ("Incident Significance", SignificanceOptions, _level2));
        if (invalidClassification is not null)
        {
            PwrMessageBox.ShowWarning(invalidClassification, "Invalid Classification");
            return;
        }

        if (_selectedWorkerUid <= 0)
        {
            PwrMessageBox.ShowWarning("Please select a Worker before saving.", "Missing Worker");
            return;
        }

        var workerLabel = Workers.FirstOrDefault(w => w.Code == _selectedWorkerUid)?.Label ?? $"Worker #{_selectedWorkerUid}";
        var moraleLabel = MoraleTypeOptions.FirstOrDefault(m => m.Code == _moraleType)?.Label ?? "Morale";
        var finalRecordName = string.IsNullOrWhiteSpace(_recordName)
            ? $"{workerLabel} - {moraleLabel}"
            : _recordName.Trim();

        try
        {
            using var connection = OpenConnection(readOnly: false);

            if (IsExistingRecord)
            {
                using var cmd = connection.CreateCommand();
                cmd.CommandText = """
                    UPDATE [tblStartingMorale]
                    SET [Record Name] = ?,
                        [WorkerUID] = ?,
                        [FedUID] = ?,
                        [MoraleType] = ?,
                        [Level 1] = ?,
                        [Level 2] = ?,
                        [Level 3] = ?,
                        [Level 4] = ?,
                        [MoraleDate] = ?,
                        [ShowName] = ?
                    WHERE [UID] = ?
                    """;
                AddParameters(cmd, finalRecordName);
                cmd.Parameters.AddWithValue("?", _uid!.Value);
                cmd.ExecuteNonQuery();
            }
            else
            {
                var nextUid = GetNextUid(connection);
                using var cmd = connection.CreateCommand();
                cmd.CommandText = """
                    INSERT INTO [tblStartingMorale]
                        ([UID], [Record Name], [WorkerUID], [FedUID], [MoraleType],
                         [Level 1], [Level 2], [Level 3], [Level 4], [MoraleDate], [ShowName])
                    VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?)
                    """;
                cmd.Parameters.AddWithValue("?", nextUid);
                AddParameters(cmd, finalRecordName);
                cmd.ExecuteNonQuery();
                Uid = nextUid;
            }

            _recordName = finalRecordName;
            OnPropertyChanged(nameof(RecordName));
            _isDirty = false;
            Status = $"Saved Starting Morale '{finalRecordName}'.";

            if (closeAfterSave)
            {
                _back();
            }
            else
            {
                ResetForNewEntry();
                Status = $"Saved '{finalRecordName}'. Ready for next entry.";
            }
        }
        catch (Exception ex)
        {
            PwrMessageBox.ShowError($"Failed to save Starting Morale:\n{ex.Message}", "Save Error");
        }
    }

    private void AddParameters(OleDbCommand cmd, string finalRecordName)
    {
        cmd.Parameters.AddWithValue("?", finalRecordName);
        cmd.Parameters.AddWithValue("?", _selectedWorkerUid);
        cmd.Parameters.AddWithValue("?", _selectedCompanyUid);
        cmd.Parameters.AddWithValue("?", (byte)Math.Clamp(_moraleType, 0, 255));
        cmd.Parameters.AddWithValue("?", (byte)Math.Clamp(_level1, 0, 255));
        cmd.Parameters.AddWithValue("?", (byte)_level2);
        cmd.Parameters.AddWithValue("?", (byte)Math.Clamp(_level3, 0, 255));
        cmd.Parameters.AddWithValue("?", (byte)Math.Clamp(_level4, 0, 255));
        cmd.Parameters.AddWithValue("?", _moraleDate.HasValue ? _moraleDate.Value : DBNull.Value);
        cmd.Parameters.AddWithValue("?", string.IsNullOrWhiteSpace(_showName) ? DBNull.Value : _showName.Trim());
    }

    private static int GetNextUid(OleDbConnection connection)
    {
        using var cmd = connection.CreateCommand();
        cmd.CommandText = "SELECT MAX([UID]) FROM [tblStartingMorale]";
        var result = cmd.ExecuteScalar();
        return result is null || result == DBNull.Value
            ? 1
            : Convert.ToInt32(result, CultureInfo.InvariantCulture) + 1;
    }

    private void DeleteRecord()
    {
        if (!IsExistingRecord) return;
        if (!PwrMessageBox.Confirm($"Delete Starting Morale '{_recordName}'?", "Delete Starting Morale"))
            return;

        try
        {
            using var connection = OpenConnection(readOnly: false);
            using var cmd = connection.CreateCommand();
            cmd.CommandText = "DELETE FROM [tblStartingMorale] WHERE [UID] = ?";
            cmd.Parameters.AddWithValue("?", _uid!.Value);
            cmd.ExecuteNonQuery();

            _isDirty = false;
            _back();
        }
        catch (Exception ex)
        {
            PwrMessageBox.ShowError($"Failed to delete Starting Morale:\n{ex.Message}", "Delete Error");
        }
    }

    private void RequestBack()
    {
        if (_isDirty && !PwrMessageBox.Confirm("Discard unsaved changes to this Starting Morale record?", "Unsaved Changes"))
            return;
        _back();
    }
}