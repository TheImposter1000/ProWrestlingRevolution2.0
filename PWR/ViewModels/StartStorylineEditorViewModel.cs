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

public sealed record StartStorylineParticipantItem(
    int WorkerUid,
    string WorkerName,
    int RoleCode,
    string RoleLabel,
    DateTime? JoinDate,
    int FanSuccessByte,
    string SuccessLabel)
{
    public string DisplayText => $"{WorkerName} ({RoleLabel} Role, {SuccessLabel})";
}

/// <summary>
/// Solo Database Editor ViewModel for Starting Storylines
/// (tblStartStoryline + tblStartStorylineParticipants).
/// </summary>
public sealed class StartStorylineEditorViewModel : ViewModelBase
{
    public static readonly IReadOnlyList<WorkerOption> StorylineTypeOptions = DatabaseClassificationCatalog.StorylineType;

    public static readonly IReadOnlyList<WorkerOption> ProgressionStageOptions = DatabaseClassificationCatalog.StorylineStage;

    public static readonly IReadOnlyList<WorkerOption> StorylineStatusOptions = DatabaseClassificationCatalog.StorylineStatus;

    public static readonly IReadOnlyList<WorkerOption> ImportanceOptions = DatabaseClassificationCatalog.StorylineImportance;

    public static readonly IReadOnlyList<WorkerOption> ParticipantRoleOptions = DatabaseClassificationCatalog.StorylineRole;

    // Stored in tblStartStorylineParticipants.FanSuccess as an actual 0..100 score.
    public static readonly IReadOnlyList<WorkerOption> FanSuccessOptions = DatabaseClassificationCatalog.FanSuccess;

    private readonly string _databasePath;
    private readonly Action _back;

    // Storyline header fields (tblStartStoryline)
    private int? _uid;
    private int _selectedCompanyUid;
    private string _storylineName = "";
    private string _description = "";
    private int _storylineType = 1;
    private DateTime? _startDate = DateTime.Today;
    private int _heat = 50;
    private int _progressionStage = 2;
    private int _storylineStatus = 1;
    private int _importance = 2;
    private bool _isDirty;
    private string _status = "";

    // Participants (tblStartStorylineParticipants)
    private IReadOnlyList<StartStorylineParticipantItem> _participants = [];
    private StartStorylineParticipantItem? _selectedParticipant;
    private int _participantWorkerUid;
    private int _participantRole = 1;
    private DateTime? _participantJoinDate = DateTime.Today;
    private int _participantFanSuccess = 50;

    public IReadOnlyList<WorkerOption> Companies { get; }
    public IReadOnlyList<WorkerOption> Workers { get; }
    public IReadOnlyList<WorkerOption> StorylineTypes => StorylineTypeOptions;
    public IReadOnlyList<WorkerOption> ProgressionStages => ProgressionStageOptions;
    public IReadOnlyList<WorkerOption> Statuses => StorylineStatusOptions;
    public IReadOnlyList<WorkerOption> Importances => ImportanceOptions;
    public IReadOnlyList<WorkerOption> Roles => ParticipantRoleOptions;
    public IReadOnlyList<WorkerOption> SuccessLevels => FanSuccessOptions;

    public int? Uid
    {
        get => _uid;
        private set
        {
            if (Set(ref _uid, value))
            {
                OnPropertyChanged(nameof(IsExistingRecord));
                OnPropertyChanged(nameof(IsNewRecord));
                OnPropertyChanged(nameof(ScreenSubtitle));
            }
        }
    }

    public bool IsExistingRecord => _uid.HasValue && _uid.Value > 0;
    public bool IsNewRecord => !IsExistingRecord;
    public string ScreenSubtitle => IsExistingRecord ? $"EDITING STORYLINE #{_uid}" : "NEW STARTING STORYLINE";

    public int SelectedCompanyUid
    {
        get => _selectedCompanyUid;
        set { if (Set(ref _selectedCompanyUid, value)) MarkDirty(); }
    }

    public string StorylineName
    {
        get => _storylineName;
        set { if (Set(ref _storylineName, value ?? "")) MarkDirty(); }
    }

    public string Description
    {
        get => _description;
        set { if (Set(ref _description, value ?? "")) MarkDirty(); }
    }

    public int StorylineType
    {
        get => _storylineType;
        set { if (Set(ref _storylineType, value)) MarkDirty(); }
    }

    public DateTime? StartDate
    {
        get => _startDate;
        set { if (Set(ref _startDate, value)) MarkDirty(); }
    }

    public int Heat
    {
        get => _heat;
        set
        {
            var clamped = Math.Clamp(value, 0, 100);
            if (Set(ref _heat, clamped))
            {
                OnPropertyChanged(nameof(HeatText));
                MarkDirty();
            }
        }
    }

    public string HeatText => $"{_heat}%";

    public int ProgressionStage
    {
        get => _progressionStage;
        set { if (Set(ref _progressionStage, value)) MarkDirty(); }
    }

    public int StorylineStatus
    {
        get => _storylineStatus;
        set { if (Set(ref _storylineStatus, value)) MarkDirty(); }
    }

    public int Importance
    {
        get => _importance;
        set { if (Set(ref _importance, value)) MarkDirty(); }
    }

    public IReadOnlyList<StartStorylineParticipantItem> Participants
    {
        get => _participants;
        private set => Set(ref _participants, value);
    }

    public StartStorylineParticipantItem? SelectedParticipant
    {
        get => _selectedParticipant;
        set
        {
            if (!Set(ref _selectedParticipant, value)) return;
            OnPropertyChanged(nameof(HasSelectedParticipant));
            if (value is not null)
            {
                ParticipantWorkerUid = value.WorkerUid;
                ParticipantRole = value.RoleCode;
                ParticipantJoinDate = value.JoinDate ?? _startDate;
                ParticipantFanSuccess = value.FanSuccessByte;
            }
        }
    }

    public bool HasSelectedParticipant => _selectedParticipant is not null;

    public int ParticipantWorkerUid
    {
        get => _participantWorkerUid;
        set => Set(ref _participantWorkerUid, value);
    }

    public int ParticipantRole
    {
        get => _participantRole;
        set => Set(ref _participantRole, value);
    }

    public DateTime? ParticipantJoinDate
    {
        get => _participantJoinDate;
        set => Set(ref _participantJoinDate, value);
    }

    public int ParticipantFanSuccess
    {
        get => _participantFanSuccess;
        set => Set(ref _participantFanSuccess, value);
    }

    public string Status
    {
        get => _status;
        private set => Set(ref _status, value);
    }

    public ICommand SaveCommand { get; }
    public ICommand SaveAndCloseCommand { get; }
    public ICommand DeleteCommand { get; }
    public ICommand BackCommand { get; }
    public ICommand AddOrUpdateParticipantCommand { get; }
    public ICommand RemoveParticipantCommand { get; }

    public StartStorylineEditorViewModel(string databasePath, object? recordKey, Action back)
    {
        _databasePath = AccessDatabaseService.ValidateMdbPath(databasePath);
        _back = back;

        Companies = LoadCompanies();
        Workers = LoadWorkers();

        SaveCommand = new RelayCommand(() => SaveStoryline(closeAfterSave: false));
        SaveAndCloseCommand = new RelayCommand(() => SaveStoryline(closeAfterSave: true));
        DeleteCommand = new RelayCommand(DeleteStoryline);
        BackCommand = new RelayCommand(RequestBack);
        AddOrUpdateParticipantCommand = new RelayCommand(AddOrUpdateParticipant);
        RemoveParticipantCommand = new RelayCommand(RemoveSelectedParticipant);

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

    private void MarkDirty() => _isDirty = true;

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

    private IReadOnlyList<WorkerOption> LoadCompanies()
    {
        var list = new List<WorkerOption> { new(0, "(Select Company)") };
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

    private void LoadRecord(int uid)
    {
        using var connection = OpenConnection(readOnly: true);
        using var cmd = connection.CreateCommand();
        cmd.CommandText = """
            SELECT [UID], [FedUID], [StorylineName], [Description], [StorylineType],
                   [StartDate], [Heat], [ProgressionStage], [StorylineStatus], [Importance]
            FROM [tblStartStoryline]
            WHERE [UID] = ?
            """;
        cmd.Parameters.Add(new OleDbParameter("@pUid", OleDbType.Integer) { Value = uid });

        using var reader = cmd.ExecuteReader();
        if (!reader.Read())
        {
            ResetForNewEntry();
            Status = $"Starting Storyline #{uid} was not found. Ready to create a new entry.";
            return;
        }

        _uid = uid;
        _selectedCompanyUid = reader.IsDBNull(1) ? 0 : Convert.ToInt32(reader.GetValue(1), CultureInfo.InvariantCulture);
        _storylineName = reader.IsDBNull(2) ? "" : Convert.ToString(reader.GetValue(2), CultureInfo.InvariantCulture) ?? "";
        _description = reader.IsDBNull(3) ? "" : Convert.ToString(reader.GetValue(3), CultureInfo.InvariantCulture) ?? "";
        _storylineType = reader.IsDBNull(4) ? 1 : Convert.ToInt32(reader.GetValue(4), CultureInfo.InvariantCulture);
        _startDate = reader.IsDBNull(5) ? null : Convert.ToDateTime(reader.GetValue(5), CultureInfo.InvariantCulture);
        _heat = reader.IsDBNull(6) ? 50 : Math.Clamp(Convert.ToInt32(reader.GetValue(6), CultureInfo.InvariantCulture), 0, 100);
        _progressionStage = reader.IsDBNull(7) ? 2 : Convert.ToInt32(reader.GetValue(7), CultureInfo.InvariantCulture);
        _storylineStatus = reader.IsDBNull(8) ? 1 : Convert.ToInt32(reader.GetValue(8), CultureInfo.InvariantCulture);
        _importance = reader.IsDBNull(9) ? 2 : Convert.ToInt32(reader.GetValue(9), CultureInfo.InvariantCulture);

        _participantJoinDate = _startDate ?? DateTime.Today;
        _isDirty = false;
        NotifyAllFieldProperties();
        LoadParticipants(uid);
        Status = $"Loaded '{_storylineName}'.";
    }

    private void LoadParticipants(int storylineUid)
    {
        var workerLookup = Workers.ToDictionary(w => w.Code, w => w.Label);
        var items = new List<StartStorylineParticipantItem>();

        using var connection = OpenConnection(readOnly: true);
        using var cmd = connection.CreateCommand();
        cmd.CommandText = """
            SELECT [WorkerUID], [ParticipantRole], [JoinDate], [FanSuccess]
            FROM [tblStartStorylineParticipants]
            WHERE [StorylineUID] = ?
            """;
        cmd.Parameters.Add(new OleDbParameter("@pUid", OleDbType.Integer) { Value = storylineUid });

        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            if (reader.IsDBNull(0)) continue;
            var workerUid = Convert.ToInt32(reader.GetValue(0), CultureInfo.InvariantCulture);
            var roleCode = reader.IsDBNull(1) ? 1 : Convert.ToInt32(reader.GetValue(1), CultureInfo.InvariantCulture);
            var joinDate = reader.IsDBNull(2) ? (DateTime?)null : Convert.ToDateTime(reader.GetValue(2), CultureInfo.InvariantCulture);
            var fanSuccess = reader.IsDBNull(3) ? 50 : Convert.ToInt32(reader.GetValue(3), CultureInfo.InvariantCulture);

            var workerName = workerLookup.TryGetValue(workerUid, out var label) ? label : $"Worker #{workerUid}";
            var roleLabel = DatabaseClassificationCatalog.Label(Roles, roleCode);
            var successLabel = $"{fanSuccess} ({DatabaseClassificationCatalog.FanSuccessLabel(fanSuccess)})";

            items.Add(new StartStorylineParticipantItem(
                workerUid, workerName, roleCode, roleLabel, joinDate, fanSuccess, successLabel));
        }

        Participants = items.OrderBy(i => i.RoleCode).ThenBy(i => i.WorkerName, StringComparer.OrdinalIgnoreCase).ToArray();
        SelectedParticipant = Participants.FirstOrDefault();
    }

    private void ResetForNewEntry()
    {
        _uid = null;
        _selectedCompanyUid = Companies.FirstOrDefault(c => c.Code > 0)?.Code ?? 0;
        _storylineName = "";
        _description = "";
        _storylineType = 1;
        _startDate = DateTime.Today;
        _heat = 50;
        _progressionStage = 2;
        _storylineStatus = 1;
        _importance = 2;
        _participants = [];
        _selectedParticipant = null;
        _participantWorkerUid = 0;
        _participantRole = 1;
        _participantJoinDate = _startDate;
        _participantFanSuccess = 50;

        _isDirty = false;
        NotifyAllFieldProperties();
        OnPropertyChanged(nameof(Participants));
        OnPropertyChanged(nameof(SelectedParticipant));
        OnPropertyChanged(nameof(HasSelectedParticipant));
    }

    private void NotifyAllFieldProperties()
    {
        OnPropertyChanged(nameof(Uid));
        OnPropertyChanged(nameof(IsExistingRecord));
        OnPropertyChanged(nameof(IsNewRecord));
        OnPropertyChanged(nameof(ScreenSubtitle));
        OnPropertyChanged(nameof(SelectedCompanyUid));
        OnPropertyChanged(nameof(StorylineName));
        OnPropertyChanged(nameof(Description));
        OnPropertyChanged(nameof(StorylineType));
        OnPropertyChanged(nameof(StartDate));
        OnPropertyChanged(nameof(Heat));
        OnPropertyChanged(nameof(HeatText));
        OnPropertyChanged(nameof(ProgressionStage));
        OnPropertyChanged(nameof(StorylineStatus));
        OnPropertyChanged(nameof(Importance));
        OnPropertyChanged(nameof(ParticipantWorkerUid));
        OnPropertyChanged(nameof(ParticipantRole));
        OnPropertyChanged(nameof(ParticipantJoinDate));
        OnPropertyChanged(nameof(ParticipantFanSuccess));
    }

    private void SaveStoryline(bool closeAfterSave)
    {
        var invalidClassification = DatabaseClassificationCatalog.InvalidSelection(
            ("Storyline Type", DatabaseClassificationCatalog.StorylineType, _storylineType),
            ("Stage", DatabaseClassificationCatalog.StorylineStage, _progressionStage),
            ("Status", StorylineStatusOptions, _storylineStatus),
            ("Importance", ImportanceOptions, _importance));
        if (invalidClassification is not null)
        {
            PwrMessageBox.ShowWarning(invalidClassification, "Invalid Classification");
            return;
        }

        var trimmedName = _storylineName.Trim();
        if (string.IsNullOrWhiteSpace(trimmedName))
        {
            PwrMessageBox.ShowWarning("Please enter a Storyline Name before saving.", "Starting Storylines");
            return;
        }

        if (_selectedCompanyUid <= 0)
        {
            PwrMessageBox.ShowWarning("Please select a Company before saving.", "Starting Storylines");
            return;
        }

        _storylineName = trimmedName;
        OnPropertyChanged(nameof(StorylineName));

        try
        {
            using var connection = OpenConnection(readOnly: false);

            if (IsExistingRecord)
            {
                using var cmd = connection.CreateCommand();
                cmd.CommandText = """
                    UPDATE [tblStartStoryline]
                    SET [FedUID] = ?, [StorylineName] = ?, [Description] = ?, [StorylineType] = ?,
                        [StartDate] = ?, [Heat] = ?, [ProgressionStage] = ?, [StorylineStatus] = ?, [Importance] = ?
                    WHERE [UID] = ?
                    """;
                AddStorylineParameters(cmd, trimmedName);
                cmd.Parameters.Add(new OleDbParameter("@pUid", OleDbType.Integer) { Value = _uid!.Value });
                cmd.ExecuteNonQuery();
            }
            else
            {
                int nextUid;
                using (var maxCmd = connection.CreateCommand())
                {
                    maxCmd.CommandText = "SELECT MAX([UID]) FROM [tblStartStoryline]";
                    var scalar = maxCmd.ExecuteScalar();
                    nextUid = scalar is null || scalar == DBNull.Value
                        ? 1
                        : Convert.ToInt32(scalar, CultureInfo.InvariantCulture) + 1;
                }

                using var cmd = connection.CreateCommand();
                cmd.CommandText = """
                    INSERT INTO [tblStartStoryline]
                        ([UID], [FedUID], [StorylineName], [Description], [StorylineType],
                         [StartDate], [Heat], [ProgressionStage], [StorylineStatus], [Importance])
                    VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?, ?)
                    """;
                cmd.Parameters.Add(new OleDbParameter("@pUid", OleDbType.Integer) { Value = nextUid });
                AddStorylineParameters(cmd, trimmedName);
                cmd.ExecuteNonQuery();

                Uid = nextUid;
                ParticipantJoinDate = _startDate ?? DateTime.Today;
            }

            _isDirty = false;
            Status = $"Saved '{trimmedName}'. You can now add or edit participants.";

            if (closeAfterSave)
                _back();
        }
        catch (Exception ex)
        {
            Status = "Save failed: " + ex.Message;
            PwrMessageBox.ShowError("Unable to save Starting Storyline.\n\n" + ex.Message, "Starting Storylines");
        }
    }

    private void AddStorylineParameters(OleDbCommand cmd, string storylineName)
    {
        cmd.Parameters.Add(new OleDbParameter("@pFedUid", OleDbType.Integer) { Value = _selectedCompanyUid });
        cmd.Parameters.Add(new OleDbParameter("@pName", OleDbType.VarWChar) { Value = storylineName });
        cmd.Parameters.Add(new OleDbParameter("@pDesc", OleDbType.LongVarWChar)
        {
            Value = string.IsNullOrWhiteSpace(_description) ? DBNull.Value : _description.Trim()
        });
        cmd.Parameters.Add(new OleDbParameter("@pType", OleDbType.UnsignedTinyInt) { Value = (byte)Math.Clamp(_storylineType, 0, 255) });
        cmd.Parameters.Add(new OleDbParameter("@pStartDate", OleDbType.Date)
        {
            Value = _startDate.HasValue ? _startDate.Value.Date : DBNull.Value
        });
        cmd.Parameters.Add(new OleDbParameter("@pHeat", OleDbType.UnsignedTinyInt) { Value = (byte)Math.Clamp(_heat, 0, 100) });
        cmd.Parameters.Add(new OleDbParameter("@pStage", OleDbType.UnsignedTinyInt) { Value = (byte)Math.Clamp(_progressionStage, 0, 255) });
        cmd.Parameters.Add(new OleDbParameter("@pStatus", OleDbType.UnsignedTinyInt) { Value = (byte)Math.Clamp(_storylineStatus, 0, 255) });
        cmd.Parameters.Add(new OleDbParameter("@pImp", OleDbType.UnsignedTinyInt) { Value = (byte)Math.Clamp(_importance, 0, 255) });
    }

    private void AddOrUpdateParticipant()
    {
        var invalidClassification = DatabaseClassificationCatalog.InvalidSelection(
            ("Participant Role", DatabaseClassificationCatalog.StorylineRole, _participantRole),
            ("Fan Success", DatabaseClassificationCatalog.FanSuccess, _participantFanSuccess));
        if (invalidClassification is not null)
        {
            PwrMessageBox.ShowWarning(invalidClassification, "Invalid Classification");
            return;
        }

        if (!IsExistingRecord)
        {
            PwrMessageBox.ShowMessage("Save this storyline first before adding workers.", "Starting Storylines");
            return;
        }

        if (_participantWorkerUid <= 0)
        {
            PwrMessageBox.ShowWarning("Select a Worker to add to this storyline.", "Starting Storylines");
            return;
        }

        try
        {
            using var connection = OpenConnection(readOnly: false);

            var exists = false;
            using (var checkCmd = connection.CreateCommand())
            {
                checkCmd.CommandText = "SELECT COUNT(*) FROM [tblStartStorylineParticipants] WHERE [StorylineUID] = ? AND [WorkerUID] = ?";
                checkCmd.Parameters.Add(new OleDbParameter("@pSid", OleDbType.Integer) { Value = _uid!.Value });
                checkCmd.Parameters.Add(new OleDbParameter("@pWid", OleDbType.Integer) { Value = _participantWorkerUid });
                exists = Convert.ToInt32(checkCmd.ExecuteScalar(), CultureInfo.InvariantCulture) > 0;
            }

            if (exists)
            {
                using var cmd = connection.CreateCommand();
                cmd.CommandText = """
                    UPDATE [tblStartStorylineParticipants]
                    SET [ParticipantRole] = ?, [JoinDate] = ?, [FanSuccess] = ?
                    WHERE [StorylineUID] = ? AND [WorkerUID] = ?
                    """;
                cmd.Parameters.Add(new OleDbParameter("@pRole", OleDbType.UnsignedTinyInt) { Value = (byte)Math.Clamp(_participantRole, 0, 255) });
                cmd.Parameters.Add(new OleDbParameter("@pJoin", OleDbType.Date) { Value = _participantJoinDate.HasValue ? _participantJoinDate.Value.Date : DBNull.Value });
                cmd.Parameters.Add(new OleDbParameter("@pSuccess", OleDbType.UnsignedTinyInt) { Value = (byte)_participantFanSuccess });
                cmd.Parameters.Add(new OleDbParameter("@pSid", OleDbType.Integer) { Value = _uid!.Value });
                cmd.Parameters.Add(new OleDbParameter("@pWid", OleDbType.Integer) { Value = _participantWorkerUid });
                cmd.ExecuteNonQuery();
            }
            else
            {
                using var cmd = connection.CreateCommand();
                cmd.CommandText = """
                    INSERT INTO [tblStartStorylineParticipants]
                        ([StorylineUID], [WorkerUID], [ParticipantRole], [JoinDate], [FanSuccess])
                    VALUES (?, ?, ?, ?, ?)
                    """;
                cmd.Parameters.Add(new OleDbParameter("@pSid", OleDbType.Integer) { Value = _uid!.Value });
                cmd.Parameters.Add(new OleDbParameter("@pWid", OleDbType.Integer) { Value = _participantWorkerUid });
                cmd.Parameters.Add(new OleDbParameter("@pRole", OleDbType.UnsignedTinyInt) { Value = (byte)Math.Clamp(_participantRole, 0, 255) });
                cmd.Parameters.Add(new OleDbParameter("@pJoin", OleDbType.Date) { Value = _participantJoinDate.HasValue ? _participantJoinDate.Value.Date : DBNull.Value });
                cmd.Parameters.Add(new OleDbParameter("@pSuccess", OleDbType.UnsignedTinyInt) { Value = (byte)_participantFanSuccess });
                cmd.ExecuteNonQuery();
            }

            var workerName = Workers.FirstOrDefault(w => w.Code == _participantWorkerUid)?.Label ?? "Worker";
            LoadParticipants(_uid!.Value);
            SelectedParticipant = Participants.FirstOrDefault(p => p.WorkerUid == _participantWorkerUid);
            Status = exists ? $"Updated {workerName} in storyline." : $"Added {workerName} to storyline.";
        }
        catch (Exception ex)
        {
            Status = "Participant save failed: " + ex.Message;
            PwrMessageBox.ShowError("Unable to save participant.\n\n" + ex.Message, "Starting Storylines");
        }
    }

    private void RemoveSelectedParticipant()
    {
        if (!IsExistingRecord || SelectedParticipant is null) return;

        var target = SelectedParticipant;
        try
        {
            using var connection = OpenConnection(readOnly: false);
            using var cmd = connection.CreateCommand();
            cmd.CommandText = "DELETE FROM [tblStartStorylineParticipants] WHERE [StorylineUID] = ? AND [WorkerUID] = ?";
            cmd.Parameters.Add(new OleDbParameter("@pSid", OleDbType.Integer) { Value = _uid!.Value });
            cmd.Parameters.Add(new OleDbParameter("@pWid", OleDbType.Integer) { Value = target.WorkerUid });
            cmd.ExecuteNonQuery();

            LoadParticipants(_uid!.Value);
            Status = $"Removed {target.WorkerName} from storyline.";
        }
        catch (Exception ex)
        {
            Status = "Remove failed: " + ex.Message;
            PwrMessageBox.ShowError("Unable to remove participant.\n\n" + ex.Message, "Starting Storylines");
        }
    }

    private void DeleteStoryline()
    {
        if (!IsExistingRecord) return;

        var confirmed = PwrMessageBox.Confirm(
            $"Delete Starting Storyline '{_storylineName}' and all its participants?",
            "Delete Starting Storyline");
        if (!confirmed) return;

        try
        {
            using var connection = OpenConnection(readOnly: false);

            using (var delParts = connection.CreateCommand())
            {
                delParts.CommandText = "DELETE FROM [tblStartStorylineParticipants] WHERE [StorylineUID] = ?";
                delParts.Parameters.Add(new OleDbParameter("@pSid", OleDbType.Integer) { Value = _uid!.Value });
                delParts.ExecuteNonQuery();
            }

            using (var delMain = connection.CreateCommand())
            {
                delMain.CommandText = "DELETE FROM [tblStartStoryline] WHERE [UID] = ?";
                delMain.Parameters.Add(new OleDbParameter("@pUid", OleDbType.Integer) { Value = _uid!.Value });
                delMain.ExecuteNonQuery();
            }

            _isDirty = false;
            _back();
        }
        catch (Exception ex)
        {
            Status = "Delete failed: " + ex.Message;
            PwrMessageBox.ShowError("Unable to delete Starting Storyline.\n\n" + ex.Message, "Starting Storylines");
        }
    }

    private void RequestBack()
    {
        if (_isDirty)
        {
            var discard = PwrMessageBox.Confirm(
                "You have unsaved storyline changes. Discard them and return to the Database Editor?",
                "Unsaved Changes");
            if (!discard) return;
        }

        _back();
    }
}