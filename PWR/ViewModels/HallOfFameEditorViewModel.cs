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
/// Solo Database Editor ViewModel for Hall of Fame (tblHallOfFame).
/// Maps all 23 columns of tblHallOfFame onto HallOfFame_Editor.png.
/// </summary>
public sealed class HallOfFameEditorViewModel : ViewModelBase
{
    public static readonly IReadOnlyList<WorkerOption> DefaultInducteeTypes =
    [
        new(1, "Singles Worker"),
        new(2, "Tag Team")
    ];

    public static readonly IReadOnlyList<WorkerOption> DefaultStatusOptions =
    [
        new(0, "Eligible / Candidate"),
        new(1, "Inducted"),
        new(2, "Nominee"),
        new(3, "Posthumous Inductee")
    ];

    private readonly string _databasePath;
    private readonly Action _back;

    private int? _uid;
    private string _recordName = "";
    private int _selectedCompanyUid;
    private int _inducteeType = 1;
    private int _selectedWorkerUid;
    private int _selectedTagTeamUid;
    private int _inducteeStatus = 1;
    private DateTime? _inductedDate;

    // In-Ring & Showcase Milestones (INT16)
    private string _majorChampion = "0";
    private string _minorChampion = "0";
    private string _epicChampion = "0";
    private string _headliner = "0";
    private string _showStealer = "0";
    private string _segmentStealer = "0";
    private string _figurehead = "0";
    private string _yearOfGlory = "0";

    // Staff, Leadership & Legacy Milestones (INT16)
    private string _companyLongevity = "0";
    private string _keyManager = "0";
    private string _keyBroadcaster = "0";
    private string _keyReferee = "0";
    private string _keyProducer = "0";
    private string _keyOwner = "0";
    private string _keyBooker = "0";

    private IReadOnlyList<WorkerOption> _inducteeTypes = DefaultInducteeTypes;
    private IReadOnlyList<WorkerOption> _statusOptions = DefaultStatusOptions;
    private bool _isDirty;
    private bool _isLoading;
    private string _status = "";

    public IReadOnlyList<WorkerOption> Companies { get; }
    public IReadOnlyList<WorkerOption> Workers { get; }
    public IReadOnlyList<WorkerOption> TagTeams { get; }
    public IReadOnlyList<WorkerOption> InducteeTypes { get => _inducteeTypes; private set => Set(ref _inducteeTypes, value); }
    public IReadOnlyList<WorkerOption> StatusOptions { get => _statusOptions; private set => Set(ref _statusOptions, value); }

    public bool IsExistingRecord => _uid.HasValue;
    public string ScreenSubtitle => IsExistingRecord ? $"EDITING HALL OF FAME #{_uid}" : "NEW HALL OF FAME INDUCTEE";

    public string RecordName { get => _recordName; set { if (Set(ref _recordName, value ?? "")) MarkDirty(); } }
    public int SelectedCompanyUid { get => _selectedCompanyUid; set { if (Set(ref _selectedCompanyUid, value)) MarkDirty(); } }
    public int InducteeType { get => _inducteeType; set { if (Set(ref _inducteeType, value)) MarkDirty(); } }
    public int SelectedWorkerUid { get => _selectedWorkerUid; set { if (Set(ref _selectedWorkerUid, value)) MarkDirty(); } }
    public int SelectedTagTeamUid { get => _selectedTagTeamUid; set { if (Set(ref _selectedTagTeamUid, value)) MarkDirty(); } }
    public int InducteeStatus { get => _inducteeStatus; set { if (Set(ref _inducteeStatus, value)) MarkDirty(); } }
    public DateTime? InductedDate { get => _inductedDate; set { if (Set(ref _inductedDate, value)) MarkDirty(); } }

    // Milestones
    public string MajorChampion { get => _majorChampion; set { if (Set(ref _majorChampion, value ?? "")) MarkDirty(); } }
    public string MinorChampion { get => _minorChampion; set { if (Set(ref _minorChampion, value ?? "")) MarkDirty(); } }
    public string EpicChampion { get => _epicChampion; set { if (Set(ref _epicChampion, value ?? "")) MarkDirty(); } }
    public string Headliner { get => _headliner; set { if (Set(ref _headliner, value ?? "")) MarkDirty(); } }
    public string ShowStealer { get => _showStealer; set { if (Set(ref _showStealer, value ?? "")) MarkDirty(); } }
    public string SegmentStealer { get => _segmentStealer; set { if (Set(ref _segmentStealer, value ?? "")) MarkDirty(); } }
    public string Figurehead { get => _figurehead; set { if (Set(ref _figurehead, value ?? "")) MarkDirty(); } }
    public string YearOfGlory { get => _yearOfGlory; set { if (Set(ref _yearOfGlory, value ?? "")) MarkDirty(); } }

    public string CompanyLongevity { get => _companyLongevity; set { if (Set(ref _companyLongevity, value ?? "")) MarkDirty(); } }
    public string KeyManager { get => _keyManager; set { if (Set(ref _keyManager, value ?? "")) MarkDirty(); } }
    public string KeyBroadcaster { get => _keyBroadcaster; set { if (Set(ref _keyBroadcaster, value ?? "")) MarkDirty(); } }
    public string KeyReferee { get => _keyReferee; set { if (Set(ref _keyReferee, value ?? "")) MarkDirty(); } }
    public string KeyProducer { get => _keyProducer; set { if (Set(ref _keyProducer, value ?? "")) MarkDirty(); } }
    public string KeyOwner { get => _keyOwner; set { if (Set(ref _keyOwner, value ?? "")) MarkDirty(); } }
    public string KeyBooker { get => _keyBooker; set { if (Set(ref _keyBooker, value ?? "")) MarkDirty(); } }

    public string Status { get => _status; private set => Set(ref _status, value); }

    public ICommand AutoNameCommand { get; }
    public ICommand SaveCommand { get; }
    public ICommand SaveAndContinueCommand { get; }
    public ICommand DeleteCommand { get; }
    public ICommand BackCommand { get; }

    public HallOfFameEditorViewModel(string databasePath, object? recordKey, Action back)
    {
        _databasePath = AccessDatabaseService.ValidateMdbPath(databasePath);
        _back = back;

        Companies = LoadLookup("SELECT [FedUID], [Name] FROM [tblCompany] ORDER BY [Name]", "(Select Company)", "Company");
        Workers = LoadLookup("SELECT [WorkerUID], [Name] FROM [tblWorker] ORDER BY [Name]", "None", "Worker");
        TagTeams = LoadLookup("SELECT [UID], [Name] FROM [tblTagTeam] ORDER BY [Name]", "None", "Tag Team");

        AutoNameCommand = new RelayCommand(GenerateAutoName);
        SaveCommand = new RelayCommand(() => SaveRecord(closeAfterSave: true));
        SaveAndContinueCommand = new RelayCommand(() => SaveRecord(closeAfterSave: false));
        DeleteCommand = new RelayCommand(DeleteRecord);
        BackCommand = new RelayCommand(RequestBack);

        if (recordKey is not null && int.TryParse(Convert.ToString(recordKey, CultureInfo.InvariantCulture), out var uid) && uid > 0)
        {
            LoadRecord(uid);
        }
        else
        {
            ResetForNewEntry();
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

    private IReadOnlyList<WorkerOption> LoadLookup(string sql, string noneLabel, string fallbackPrefix)
    {
        var list = new List<WorkerOption> { new(0, noneLabel) };
        using var connection = OpenConnection(readOnly: true);
        using var cmd = connection.CreateCommand();
        cmd.CommandText = sql;
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            if (reader.IsDBNull(0)) continue;
            var id = Convert.ToInt32(reader.GetValue(0), CultureInfo.InvariantCulture);
            var label = reader.IsDBNull(1)
                ? $"{fallbackPrefix} #{id}"
                : Convert.ToString(reader.GetValue(1), CultureInfo.InvariantCulture) ?? $"{fallbackPrefix} #{id}";
            list.Add(new WorkerOption(id, label));
        }
        return list.ToArray();
    }

    private void EnsureOptionsExist(int typeCode, int statusCode)
    {
        var types = DefaultInducteeTypes.ToList();
        if (types.All(o => o.Code != typeCode)) types.Add(new WorkerOption(typeCode, $"Type ({typeCode})"));
        InducteeTypes = types.ToArray();

        var statuses = DefaultStatusOptions.ToList();
        if (statuses.All(o => o.Code != statusCode)) statuses.Add(new WorkerOption(statusCode, $"Status ({statusCode})"));
        StatusOptions = statuses.ToArray();
    }

    private string BuildDefaultRecordName()
    {
        var company = _selectedCompanyUid > 0
            ? Companies.FirstOrDefault(c => c.Code == _selectedCompanyUid)?.Label
            : null;
        var inductee = _inducteeType == 2
            ? (_selectedTagTeamUid > 0 ? TagTeams.FirstOrDefault(t => t.Code == _selectedTagTeamUid)?.Label : null)
            : (_selectedWorkerUid > 0 ? Workers.FirstOrDefault(w => w.Code == _selectedWorkerUid)?.Label : null);

        if (string.IsNullOrWhiteSpace(inductee))
        {
            inductee = _selectedWorkerUid > 0
                ? Workers.FirstOrDefault(w => w.Code == _selectedWorkerUid)?.Label
                : _selectedTagTeamUid > 0
                    ? TagTeams.FirstOrDefault(t => t.Code == _selectedTagTeamUid)?.Label
                    : null;
        }

        if (!string.IsNullOrWhiteSpace(company) && !string.IsNullOrWhiteSpace(inductee))
            return $"{company} Hall of Fame - {inductee}";
        if (!string.IsNullOrWhiteSpace(inductee))
            return inductee;
        return company ?? "";
    }

    private void GenerateAutoName()
    {
        var generated = BuildDefaultRecordName();
        if (string.IsNullOrWhiteSpace(generated))
        {
            PwrMessageBox.ShowWarning("Select a Company and Worker or Tag Team first to auto-generate the record name.", "Auto Name");
            return;
        }
        RecordName = generated;
        Status = $"Record name set to '{generated}'.";
    }

    private void LoadRecord(int uid)
    {
        _isLoading = true;
        try
        {
            using var connection = OpenConnection(readOnly: true);
            using var cmd = connection.CreateCommand();
            cmd.CommandText = """
                SELECT [UID], [RecordName], [Type], [Worker], [TagTeam], [FedUID], [Status], [Inducted],
                       [MajorChampion], [MinorChampion], [EpicChampion], [Headliner], [ShowStealer],
                       [SegmentStealer], [Figurehead], [KeyManager], [KeyBroadcaster], [KeyReferee],
                       [KeyProducer], [KeyOwner], [KeyBooker], [YearOfGlory], [CompanyLongevity]
                FROM [tblHallOfFame]
                WHERE [UID] = ?
                """;
            cmd.Parameters.AddWithValue("?", uid);

            using var r = cmd.ExecuteReader();
            if (!r.Read())
            {
                ResetForNewEntry();
                Status = "Selected Hall of Fame entry was not found. Creating a new record.";
                return;
            }

            static string Str(OleDbDataReader rd, int idx) => rd.IsDBNull(idx) ? "" : Convert.ToString(rd.GetValue(idx), CultureInfo.InvariantCulture) ?? "";
            static int Int(OleDbDataReader rd, int idx) => rd.IsDBNull(idx) ? 0 : Convert.ToInt32(rd.GetValue(idx), CultureInfo.InvariantCulture);
            static string Num(OleDbDataReader rd, int idx) => (rd.IsDBNull(idx) ? 0 : Convert.ToInt32(rd.GetValue(idx), CultureInfo.InvariantCulture)).ToString(CultureInfo.InvariantCulture);
            static DateTime? Dt(OleDbDataReader rd, int idx) => rd.IsDBNull(idx) ? null : Convert.ToDateTime(rd.GetValue(idx), CultureInfo.InvariantCulture);

            _uid = uid;
            _recordName = Str(r, 1);
            _inducteeType = Int(r, 2);
            _selectedWorkerUid = Int(r, 3);
            _selectedTagTeamUid = Int(r, 4);
            _selectedCompanyUid = Int(r, 5);
            _inducteeStatus = Int(r, 6);
            _inductedDate = Dt(r, 7);
            EnsureOptionsExist(_inducteeType, _inducteeStatus);

            _majorChampion = Num(r, 8);
            _minorChampion = Num(r, 9);
            _epicChampion = Num(r, 10);
            _headliner = Num(r, 11);
            _showStealer = Num(r, 12);
            _segmentStealer = Num(r, 13);
            _figurehead = Num(r, 14);
            _keyManager = Num(r, 15);
            _keyBroadcaster = Num(r, 16);
            _keyReferee = Num(r, 17);
            _keyProducer = Num(r, 18);
            _keyOwner = Num(r, 19);
            _keyBooker = Num(r, 20);
            _yearOfGlory = Num(r, 21);
            _companyLongevity = Num(r, 22);

            NotifyAllFields();
            _isDirty = false;
            Status = $"Loaded Hall of Fame record '{_recordName}'.";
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
            _uid = null;
            _recordName = "";
            _selectedCompanyUid = 0;
            _inducteeType = 1;
            _selectedWorkerUid = 0;
            _selectedTagTeamUid = 0;
            _inducteeStatus = 1;
            _inductedDate = null;
            InducteeTypes = DefaultInducteeTypes;
            StatusOptions = DefaultStatusOptions;

            _majorChampion = "0";
            _minorChampion = "0";
            _epicChampion = "0";
            _headliner = "0";
            _showStealer = "0";
            _segmentStealer = "0";
            _figurehead = "0";
            _yearOfGlory = "0";
            _companyLongevity = "0";
            _keyManager = "0";
            _keyBroadcaster = "0";
            _keyReferee = "0";
            _keyProducer = "0";
            _keyOwner = "0";
            _keyBooker = "0";

            NotifyAllFields();
            _isDirty = false;
            Status = "Configure the inductee and milestone counts, then click Save.";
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
        OnPropertyChanged(nameof(RecordName));
        OnPropertyChanged(nameof(SelectedCompanyUid));
        OnPropertyChanged(nameof(InducteeType));
        OnPropertyChanged(nameof(SelectedWorkerUid));
        OnPropertyChanged(nameof(SelectedTagTeamUid));
        OnPropertyChanged(nameof(InducteeStatus));
        OnPropertyChanged(nameof(InductedDate));
        OnPropertyChanged(nameof(MajorChampion));
        OnPropertyChanged(nameof(MinorChampion));
        OnPropertyChanged(nameof(EpicChampion));
        OnPropertyChanged(nameof(Headliner));
        OnPropertyChanged(nameof(ShowStealer));
        OnPropertyChanged(nameof(SegmentStealer));
        OnPropertyChanged(nameof(Figurehead));
        OnPropertyChanged(nameof(YearOfGlory));
        OnPropertyChanged(nameof(CompanyLongevity));
        OnPropertyChanged(nameof(KeyManager));
        OnPropertyChanged(nameof(KeyBroadcaster));
        OnPropertyChanged(nameof(KeyReferee));
        OnPropertyChanged(nameof(KeyProducer));
        OnPropertyChanged(nameof(KeyOwner));
        OnPropertyChanged(nameof(KeyBooker));
    }

    private static short ParseShort(string? text)
    {
        if (int.TryParse((text ?? "").Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var val))
            return (short)Math.Clamp(val, 0, short.MaxValue);
        return 0;
    }

    private void SaveRecord(bool closeAfterSave)
    {
        if (_selectedCompanyUid <= 0)
        {
            PwrMessageBox.ShowWarning("Please select a Company before saving.", "Missing Company");
            return;
        }

        if (_selectedWorkerUid <= 0 && _selectedTagTeamUid <= 0)
        {
            PwrMessageBox.ShowWarning("Please select a Worker or Tag Team before saving.", "Missing Inductee");
            return;
        }

        var finalName = string.IsNullOrWhiteSpace(_recordName)
            ? BuildDefaultRecordName()
            : _recordName.Trim();

        try
        {
            using var connection = OpenConnection(readOnly: false);

            if (IsExistingRecord)
            {
                using var cmd = connection.CreateCommand();
                cmd.CommandText = """
                    UPDATE [tblHallOfFame]
                    SET [RecordName] = ?, [Type] = ?, [Worker] = ?, [TagTeam] = ?, [FedUID] = ?, [Status] = ?, [Inducted] = ?,
                        [MajorChampion] = ?, [MinorChampion] = ?, [EpicChampion] = ?, [Headliner] = ?, [ShowStealer] = ?,
                        [SegmentStealer] = ?, [Figurehead] = ?, [KeyManager] = ?, [KeyBroadcaster] = ?, [KeyReferee] = ?,
                        [KeyProducer] = ?, [KeyOwner] = ?, [KeyBooker] = ?, [YearOfGlory] = ?, [CompanyLongevity] = ?
                    WHERE [UID] = ?
                    """;
                AddParameters(cmd, finalName);
                cmd.Parameters.AddWithValue("?", _uid!.Value);
                cmd.ExecuteNonQuery();
            }
            else
            {
                var nextUid = GetNextUid(connection);
                using var cmd = connection.CreateCommand();
                cmd.CommandText = """
                    INSERT INTO [tblHallOfFame]
                        ([UID], [RecordName], [Type], [Worker], [TagTeam], [FedUID], [Status], [Inducted],
                         [MajorChampion], [MinorChampion], [EpicChampion], [Headliner], [ShowStealer],
                         [SegmentStealer], [Figurehead], [KeyManager], [KeyBroadcaster], [KeyReferee],
                         [KeyProducer], [KeyOwner], [KeyBooker], [YearOfGlory], [CompanyLongevity])
                    VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?)
                    """;
                cmd.Parameters.AddWithValue("?", nextUid);
                AddParameters(cmd, finalName);
                cmd.ExecuteNonQuery();
                _uid = nextUid;
            }

            _recordName = finalName;
            OnPropertyChanged(nameof(RecordName));
            OnPropertyChanged(nameof(IsExistingRecord));
            OnPropertyChanged(nameof(ScreenSubtitle));
            _isDirty = false;
            Status = $"Saved Hall of Fame record '{finalName}'.";

            if (closeAfterSave)
            {
                _back();
            }
            else
            {
                ResetForNewEntry();
                Status = $"Saved '{finalName}'. Ready for next entry.";
            }
        }
        catch (Exception ex)
        {
            PwrMessageBox.ShowError($"Failed to save Hall of Fame record:\n{ex.Message}", "Save Error");
        }
    }

    private void AddParameters(OleDbCommand cmd, string finalName)
    {
        cmd.Parameters.AddWithValue("?", finalName);
        cmd.Parameters.AddWithValue("?", (byte)Math.Clamp(_inducteeType, 0, 255));
        cmd.Parameters.AddWithValue("?", _selectedWorkerUid);
        cmd.Parameters.AddWithValue("?", _selectedTagTeamUid);
        cmd.Parameters.AddWithValue("?", _selectedCompanyUid);
        cmd.Parameters.AddWithValue("?", (byte)Math.Clamp(_inducteeStatus, 0, 255));
        cmd.Parameters.AddWithValue("?", _inductedDate.HasValue ? _inductedDate.Value : DBNull.Value);

        cmd.Parameters.AddWithValue("?", ParseShort(_majorChampion));
        cmd.Parameters.AddWithValue("?", ParseShort(_minorChampion));
        cmd.Parameters.AddWithValue("?", ParseShort(_epicChampion));
        cmd.Parameters.AddWithValue("?", ParseShort(_headliner));
        cmd.Parameters.AddWithValue("?", ParseShort(_showStealer));
        cmd.Parameters.AddWithValue("?", ParseShort(_segmentStealer));
        cmd.Parameters.AddWithValue("?", ParseShort(_figurehead));
        cmd.Parameters.AddWithValue("?", ParseShort(_keyManager));
        cmd.Parameters.AddWithValue("?", ParseShort(_keyBroadcaster));
        cmd.Parameters.AddWithValue("?", ParseShort(_keyReferee));
        cmd.Parameters.AddWithValue("?", ParseShort(_keyProducer));
        cmd.Parameters.AddWithValue("?", ParseShort(_keyOwner));
        cmd.Parameters.AddWithValue("?", ParseShort(_keyBooker));
        cmd.Parameters.AddWithValue("?", ParseShort(_yearOfGlory));
        cmd.Parameters.AddWithValue("?", ParseShort(_companyLongevity));
    }

    private static int GetNextUid(OleDbConnection connection)
    {
        using var cmd = connection.CreateCommand();
        cmd.CommandText = "SELECT MAX([UID]) FROM [tblHallOfFame]";
        var result = cmd.ExecuteScalar();
        return result is null || result == DBNull.Value
            ? 1
            : Convert.ToInt32(result, CultureInfo.InvariantCulture) + 1;
    }

    private void DeleteRecord()
    {
        if (!IsExistingRecord) return;
        if (!PwrMessageBox.Confirm($"Delete Hall of Fame record '{_recordName}'?", "Delete Hall of Fame"))
            return;

        try
        {
            using var connection = OpenConnection(readOnly: false);
            using var cmd = connection.CreateCommand();
            cmd.CommandText = "DELETE FROM [tblHallOfFame] WHERE [UID] = ?";
            cmd.Parameters.AddWithValue("?", _uid!.Value);
            cmd.ExecuteNonQuery();

            _isDirty = false;
            _back();
        }
        catch (Exception ex)
        {
            PwrMessageBox.ShowError($"Failed to delete Hall of Fame record:\n{ex.Message}", "Delete Error");
        }
    }

    private void RequestBack()
    {
        if (_isDirty && !PwrMessageBox.Confirm("Discard unsaved changes to this Hall of Fame record?", "Unsaved Changes"))
            return;
        _back();
    }
}