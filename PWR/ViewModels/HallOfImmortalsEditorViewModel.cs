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
/// Solo Database Editor ViewModel for Hall of Immortals (tblHallOfImmortals).
/// Maps all 35 columns of tblHallOfImmortals onto HallOfImmortals_Editor.png.
/// </summary>
public sealed class HallOfImmortalsEditorViewModel : ViewModelBase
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
    private int _inducteeType = 1;
    private int _selectedWorkerUid;
    private int _selectedTagTeamUid;
    private int _inducteeStatus = 1;
    private DateTime? _inductedDate;

    // Column 1: In-Ring & Icon Milestones (10 INT16)
    private string _majorChampion = "0";
    private string _epicChampion = "0";
    private string _headliner = "0";
    private string _showStealer = "0";
    private string _segmentStealer = "0";
    private string _exceptionalPerformer = "0";
    private string _yearOfGlory = "0";
    private string _nationalIcon = "0";
    private string _globalIcon = "0";
    private string _careerLongevity = "0";

    // Column 2: Managers, Broadcast & Officials (10 INT16)
    private string _championshipManager = "0";
    private string _legendaryManager = "0";
    private string _mainEventManager = "0";
    private string _mainEventPersonality = "0";
    private string _legendaryBroadcast = "0";
    private string _voiceOfTheMainEvent = "0";
    private string _legendaryOfficial = "0";
    private string _mainEventOfficial = "0";
    private string _legendaryProducer = "0";
    private string _mainEventProducer = "0";

    // Column 3: Owners, Promoters & Bookers (8 INT16)
    private string _industryLeader = "0";
    private string _nationalExpansion = "0";
    private string _empireBuilder = "0";
    private string _legendaryPromotion = "0";
    private string _legendaryBooker = "0";
    private string _perfectShow = "0";
    private string _matchArchitect = "0";
    private string _creativeDominance = "0";

    private IReadOnlyList<WorkerOption> _inducteeTypes = DefaultInducteeTypes;
    private IReadOnlyList<WorkerOption> _statusOptions = DefaultStatusOptions;
    private bool _isDirty;
    private bool _isLoading;
    private string _status = "";

    public IReadOnlyList<WorkerOption> Workers { get; }
    public IReadOnlyList<WorkerOption> TagTeams { get; }
    public IReadOnlyList<WorkerOption> InducteeTypes { get => _inducteeTypes; private set => Set(ref _inducteeTypes, value); }
    public IReadOnlyList<WorkerOption> StatusOptions { get => _statusOptions; private set => Set(ref _statusOptions, value); }

    public bool IsExistingRecord => _uid.HasValue;
    public string ScreenSubtitle => IsExistingRecord ? $"EDITING HALL OF IMMORTALS #{_uid}" : "NEW HALL OF IMMORTALS INDUCTEE";

    public string RecordName { get => _recordName; set { if (Set(ref _recordName, value ?? "")) MarkDirty(); } }
    public int InducteeType { get => _inducteeType; set { if (Set(ref _inducteeType, value)) MarkDirty(); } }
    public int SelectedWorkerUid { get => _selectedWorkerUid; set { if (Set(ref _selectedWorkerUid, value)) MarkDirty(); } }
    public int SelectedTagTeamUid { get => _selectedTagTeamUid; set { if (Set(ref _selectedTagTeamUid, value)) MarkDirty(); } }
    public int InducteeStatus { get => _inducteeStatus; set { if (Set(ref _inducteeStatus, value)) MarkDirty(); } }
    public DateTime? InductedDate { get => _inductedDate; set { if (Set(ref _inductedDate, value)) MarkDirty(); } }

    // Column 1: In-Ring & Icon Milestones
    public string MajorChampion { get => _majorChampion; set { if (Set(ref _majorChampion, value ?? "")) MarkDirty(); } }
    public string EpicChampion { get => _epicChampion; set { if (Set(ref _epicChampion, value ?? "")) MarkDirty(); } }
    public string Headliner { get => _headliner; set { if (Set(ref _headliner, value ?? "")) MarkDirty(); } }
    public string ShowStealer { get => _showStealer; set { if (Set(ref _showStealer, value ?? "")) MarkDirty(); } }
    public string SegmentStealer { get => _segmentStealer; set { if (Set(ref _segmentStealer, value ?? "")) MarkDirty(); } }
    public string ExceptionalPerformer { get => _exceptionalPerformer; set { if (Set(ref _exceptionalPerformer, value ?? "")) MarkDirty(); } }
    public string YearOfGlory { get => _yearOfGlory; set { if (Set(ref _yearOfGlory, value ?? "")) MarkDirty(); } }
    public string NationalIcon { get => _nationalIcon; set { if (Set(ref _nationalIcon, value ?? "")) MarkDirty(); } }
    public string GlobalIcon { get => _globalIcon; set { if (Set(ref _globalIcon, value ?? "")) MarkDirty(); } }
    public string CareerLongevity { get => _careerLongevity; set { if (Set(ref _careerLongevity, value ?? "")) MarkDirty(); } }

    // Column 2: Managers, Broadcast & Officials
    public string ChampionshipManager { get => _championshipManager; set { if (Set(ref _championshipManager, value ?? "")) MarkDirty(); } }
    public string LegendaryManager { get => _legendaryManager; set { if (Set(ref _legendaryManager, value ?? "")) MarkDirty(); } }
    public string MainEventManager { get => _mainEventManager; set { if (Set(ref _mainEventManager, value ?? "")) MarkDirty(); } }
    public string MainEventPersonality { get => _mainEventPersonality; set { if (Set(ref _mainEventPersonality, value ?? "")) MarkDirty(); } }
    public string LegendaryBroadcast { get => _legendaryBroadcast; set { if (Set(ref _legendaryBroadcast, value ?? "")) MarkDirty(); } }
    public string VoiceOfTheMainEvent { get => _voiceOfTheMainEvent; set { if (Set(ref _voiceOfTheMainEvent, value ?? "")) MarkDirty(); } }
    public string LegendaryOfficial { get => _legendaryOfficial; set { if (Set(ref _legendaryOfficial, value ?? "")) MarkDirty(); } }
    public string MainEventOfficial { get => _mainEventOfficial; set { if (Set(ref _mainEventOfficial, value ?? "")) MarkDirty(); } }
    public string LegendaryProducer { get => _legendaryProducer; set { if (Set(ref _legendaryProducer, value ?? "")) MarkDirty(); } }
    public string MainEventProducer { get => _mainEventProducer; set { if (Set(ref _mainEventProducer, value ?? "")) MarkDirty(); } }

    // Column 3: Owners, Promoters & Bookers
    public string IndustryLeader { get => _industryLeader; set { if (Set(ref _industryLeader, value ?? "")) MarkDirty(); } }
    public string NationalExpansion { get => _nationalExpansion; set { if (Set(ref _nationalExpansion, value ?? "")) MarkDirty(); } }
    public string EmpireBuilder { get => _empireBuilder; set { if (Set(ref _empireBuilder, value ?? "")) MarkDirty(); } }
    public string LegendaryPromotion { get => _legendaryPromotion; set { if (Set(ref _legendaryPromotion, value ?? "")) MarkDirty(); } }
    public string LegendaryBooker { get => _legendaryBooker; set { if (Set(ref _legendaryBooker, value ?? "")) MarkDirty(); } }
    public string PerfectShow { get => _perfectShow; set { if (Set(ref _perfectShow, value ?? "")) MarkDirty(); } }
    public string MatchArchitect { get => _matchArchitect; set { if (Set(ref _matchArchitect, value ?? "")) MarkDirty(); } }
    public string CreativeDominance { get => _creativeDominance; set { if (Set(ref _creativeDominance, value ?? "")) MarkDirty(); } }

    public string Status { get => _status; private set => Set(ref _status, value); }

    public ICommand AutoNameCommand { get; }
    public ICommand SaveCommand { get; }
    public ICommand SaveAndContinueCommand { get; }
    public ICommand DeleteCommand { get; }
    public ICommand BackCommand { get; }

    public HallOfImmortalsEditorViewModel(string databasePath, object? recordKey, Action back)
    {
        _databasePath = AccessDatabaseService.ValidateMdbPath(databasePath);
        _back = back;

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

        return inductee ?? "";
    }

    private void GenerateAutoName()
    {
        var generated = BuildDefaultRecordName();
        if (string.IsNullOrWhiteSpace(generated))
        {
            PwrMessageBox.ShowWarning("Select a Worker or Tag Team first to auto-generate the record name.", "Auto Name");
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
                SELECT [UID], [RecordName], [Type], [Worker], [TagTeam], [Status], [Inducted],
                       [MajorChampion], [EpicChampion], [Headliner], [ShowStealer], [SegmentStealer],
                       [ExceptionalPerformer], [YearOfGlory], [NationalIcon], [GlobalIcon], [CareerLongevity],
                       [ChampionshipManager], [LegendaryManager], [MainEventManager], [MainEventPersonality],
                       [LegendaryBroadcast], [VoiceOfTheMainEvent], [LegendaryOfficial], [MainEventOfficial],
                       [LegendaryProducer], [MainEventProducer],
                       [IndustryLeader], [NationalExpansion], [EmpireBuilder], [LegendaryPromotion],
                       [LegendaryBooker], [PerfectShow], [MatchArchitect], [CreativeDominance]
                FROM [tblHallOfImmortals]
                WHERE [UID] = ?
                """;
            cmd.Parameters.AddWithValue("?", uid);

            using var r = cmd.ExecuteReader();
            if (!r.Read())
            {
                ResetForNewEntry();
                Status = "Selected Hall of Immortals entry was not found. Creating a new record.";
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
            _inducteeStatus = Int(r, 5);
            _inductedDate = Dt(r, 6);

            _majorChampion = Num(r, 7);
            _epicChampion = Num(r, 8);
            _headliner = Num(r, 9);
            _showStealer = Num(r, 10);
            _segmentStealer = Num(r, 11);
            _exceptionalPerformer = Num(r, 12);
            _yearOfGlory = Num(r, 13);
            _nationalIcon = Num(r, 14);
            _globalIcon = Num(r, 15);
            _careerLongevity = Num(r, 16);

            _championshipManager = Num(r, 17);
            _legendaryManager = Num(r, 18);
            _mainEventManager = Num(r, 19);
            _mainEventPersonality = Num(r, 20);
            _legendaryBroadcast = Num(r, 21);
            _voiceOfTheMainEvent = Num(r, 22);
            _legendaryOfficial = Num(r, 23);
            _mainEventOfficial = Num(r, 24);
            _legendaryProducer = Num(r, 25);
            _mainEventProducer = Num(r, 26);

            _industryLeader = Num(r, 27);
            _nationalExpansion = Num(r, 28);
            _empireBuilder = Num(r, 29);
            _legendaryPromotion = Num(r, 30);
            _legendaryBooker = Num(r, 31);
            _perfectShow = Num(r, 32);
            _matchArchitect = Num(r, 33);
            _creativeDominance = Num(r, 34);

            EnsureOptionsExist(_inducteeType, _inducteeStatus);
            _isDirty = false;
            NotifyAll();
            Status = $"Loaded Hall of Immortals entry '{_recordName}'.";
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
            _inducteeType = 1;
            _selectedWorkerUid = 0;
            _selectedTagTeamUid = 0;
            _inducteeStatus = 1;
            _inductedDate = null;

            _majorChampion = "0";
            _epicChampion = "0";
            _headliner = "0";
            _showStealer = "0";
            _segmentStealer = "0";
            _exceptionalPerformer = "0";
            _yearOfGlory = "0";
            _nationalIcon = "0";
            _globalIcon = "0";
            _careerLongevity = "0";

            _championshipManager = "0";
            _legendaryManager = "0";
            _mainEventManager = "0";
            _mainEventPersonality = "0";
            _legendaryBroadcast = "0";
            _voiceOfTheMainEvent = "0";
            _legendaryOfficial = "0";
            _mainEventOfficial = "0";
            _legendaryProducer = "0";
            _mainEventProducer = "0";

            _industryLeader = "0";
            _nationalExpansion = "0";
            _empireBuilder = "0";
            _legendaryPromotion = "0";
            _legendaryBooker = "0";
            _perfectShow = "0";
            _matchArchitect = "0";
            _creativeDominance = "0";

            InducteeTypes = DefaultInducteeTypes;
            StatusOptions = DefaultStatusOptions;
            _isDirty = false;
            NotifyAll();
            Status = "Ready to create a new Hall of Immortals inductee.";
        }
        finally
        {
            _isLoading = false;
        }
    }

    private void NotifyAll()
    {
        OnPropertyChanged(nameof(IsExistingRecord));
        OnPropertyChanged(nameof(ScreenSubtitle));
        OnPropertyChanged(nameof(RecordName));
        OnPropertyChanged(nameof(InducteeType));
        OnPropertyChanged(nameof(SelectedWorkerUid));
        OnPropertyChanged(nameof(SelectedTagTeamUid));
        OnPropertyChanged(nameof(InducteeStatus));
        OnPropertyChanged(nameof(InductedDate));

        OnPropertyChanged(nameof(MajorChampion));
        OnPropertyChanged(nameof(EpicChampion));
        OnPropertyChanged(nameof(Headliner));
        OnPropertyChanged(nameof(ShowStealer));
        OnPropertyChanged(nameof(SegmentStealer));
        OnPropertyChanged(nameof(ExceptionalPerformer));
        OnPropertyChanged(nameof(YearOfGlory));
        OnPropertyChanged(nameof(NationalIcon));
        OnPropertyChanged(nameof(GlobalIcon));
        OnPropertyChanged(nameof(CareerLongevity));

        OnPropertyChanged(nameof(ChampionshipManager));
        OnPropertyChanged(nameof(LegendaryManager));
        OnPropertyChanged(nameof(MainEventManager));
        OnPropertyChanged(nameof(MainEventPersonality));
        OnPropertyChanged(nameof(LegendaryBroadcast));
        OnPropertyChanged(nameof(VoiceOfTheMainEvent));
        OnPropertyChanged(nameof(LegendaryOfficial));
        OnPropertyChanged(nameof(MainEventOfficial));
        OnPropertyChanged(nameof(LegendaryProducer));
        OnPropertyChanged(nameof(MainEventProducer));

        OnPropertyChanged(nameof(IndustryLeader));
        OnPropertyChanged(nameof(NationalExpansion));
        OnPropertyChanged(nameof(EmpireBuilder));
        OnPropertyChanged(nameof(LegendaryPromotion));
        OnPropertyChanged(nameof(LegendaryBooker));
        OnPropertyChanged(nameof(PerfectShow));
        OnPropertyChanged(nameof(MatchArchitect));
        OnPropertyChanged(nameof(CreativeDominance));
    }

    private static short ParseInt16(string text)
    {
        if (!int.TryParse(text?.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed))
            return 0;
        return (short)Math.Clamp(parsed, 0, short.MaxValue);
    }

    private static byte ClampByte(int value) => (byte)Math.Clamp(value, 0, 255);

    private void AddCommonParameters(OleDbCommand cmd, string recordName)
    {
        cmd.Parameters.Add("?", OleDbType.VarWChar, 255).Value = recordName;
        cmd.Parameters.Add("?", OleDbType.UnsignedTinyInt).Value = ClampByte(_inducteeType);
        cmd.Parameters.Add("?", OleDbType.Integer).Value = _selectedWorkerUid;
        cmd.Parameters.Add("?", OleDbType.Integer).Value = _selectedTagTeamUid;
        cmd.Parameters.Add("?", OleDbType.UnsignedTinyInt).Value = ClampByte(_inducteeStatus);
        cmd.Parameters.Add("?", OleDbType.Date).Value = _inductedDate.HasValue ? _inductedDate.Value : DBNull.Value;

        cmd.Parameters.Add("?", OleDbType.SmallInt).Value = ParseInt16(_majorChampion);
        cmd.Parameters.Add("?", OleDbType.SmallInt).Value = ParseInt16(_epicChampion);
        cmd.Parameters.Add("?", OleDbType.SmallInt).Value = ParseInt16(_headliner);
        cmd.Parameters.Add("?", OleDbType.SmallInt).Value = ParseInt16(_showStealer);
        cmd.Parameters.Add("?", OleDbType.SmallInt).Value = ParseInt16(_segmentStealer);
        cmd.Parameters.Add("?", OleDbType.SmallInt).Value = ParseInt16(_exceptionalPerformer);
        cmd.Parameters.Add("?", OleDbType.SmallInt).Value = ParseInt16(_yearOfGlory);
        cmd.Parameters.Add("?", OleDbType.SmallInt).Value = ParseInt16(_nationalIcon);
        cmd.Parameters.Add("?", OleDbType.SmallInt).Value = ParseInt16(_globalIcon);
        cmd.Parameters.Add("?", OleDbType.SmallInt).Value = ParseInt16(_careerLongevity);

        cmd.Parameters.Add("?", OleDbType.SmallInt).Value = ParseInt16(_championshipManager);
        cmd.Parameters.Add("?", OleDbType.SmallInt).Value = ParseInt16(_legendaryManager);
        cmd.Parameters.Add("?", OleDbType.SmallInt).Value = ParseInt16(_mainEventManager);
        cmd.Parameters.Add("?", OleDbType.SmallInt).Value = ParseInt16(_mainEventPersonality);
        cmd.Parameters.Add("?", OleDbType.SmallInt).Value = ParseInt16(_legendaryBroadcast);
        cmd.Parameters.Add("?", OleDbType.SmallInt).Value = ParseInt16(_voiceOfTheMainEvent);
        cmd.Parameters.Add("?", OleDbType.SmallInt).Value = ParseInt16(_legendaryOfficial);
        cmd.Parameters.Add("?", OleDbType.SmallInt).Value = ParseInt16(_mainEventOfficial);
        cmd.Parameters.Add("?", OleDbType.SmallInt).Value = ParseInt16(_legendaryProducer);
        cmd.Parameters.Add("?", OleDbType.SmallInt).Value = ParseInt16(_mainEventProducer);

        cmd.Parameters.Add("?", OleDbType.SmallInt).Value = ParseInt16(_industryLeader);
        cmd.Parameters.Add("?", OleDbType.SmallInt).Value = ParseInt16(_nationalExpansion);
        cmd.Parameters.Add("?", OleDbType.SmallInt).Value = ParseInt16(_empireBuilder);
        cmd.Parameters.Add("?", OleDbType.SmallInt).Value = ParseInt16(_legendaryPromotion);
        cmd.Parameters.Add("?", OleDbType.SmallInt).Value = ParseInt16(_legendaryBooker);
        cmd.Parameters.Add("?", OleDbType.SmallInt).Value = ParseInt16(_perfectShow);
        cmd.Parameters.Add("?", OleDbType.SmallInt).Value = ParseInt16(_matchArchitect);
        cmd.Parameters.Add("?", OleDbType.SmallInt).Value = ParseInt16(_creativeDominance);
    }

    private void SaveRecord(bool closeAfterSave)
    {
        var recordName = (_recordName ?? "").Trim();
        if (string.IsNullOrWhiteSpace(recordName))
        {
            recordName = BuildDefaultRecordName();
            if (string.IsNullOrWhiteSpace(recordName))
            {
                PwrMessageBox.ShowWarning("Enter a Record Name or select a Worker / Tag Team before saving.", "Hall of Immortals");
                return;
            }
            RecordName = recordName;
        }

        if (_selectedWorkerUid <= 0 && _selectedTagTeamUid <= 0)
        {
            PwrMessageBox.ShowWarning("Select either a Worker or a Tag Team for this Hall of Immortals inductee.", "Hall of Immortals");
            return;
        }

        try
        {
            using var connection = OpenConnection(readOnly: false);

            if (_uid.HasValue)
            {
                using var cmd = connection.CreateCommand();
                cmd.CommandText = """
                    UPDATE [tblHallOfImmortals]
                    SET [RecordName] = ?, [Type] = ?, [Worker] = ?, [TagTeam] = ?, [Status] = ?, [Inducted] = ?,
                        [MajorChampion] = ?, [EpicChampion] = ?, [Headliner] = ?, [ShowStealer] = ?, [SegmentStealer] = ?,
                        [ExceptionalPerformer] = ?, [YearOfGlory] = ?, [NationalIcon] = ?, [GlobalIcon] = ?, [CareerLongevity] = ?,
                        [ChampionshipManager] = ?, [LegendaryManager] = ?, [MainEventManager] = ?, [MainEventPersonality] = ?,
                        [LegendaryBroadcast] = ?, [VoiceOfTheMainEvent] = ?, [LegendaryOfficial] = ?, [MainEventOfficial] = ?,
                        [LegendaryProducer] = ?, [MainEventProducer] = ?,
                        [IndustryLeader] = ?, [NationalExpansion] = ?, [EmpireBuilder] = ?, [LegendaryPromotion] = ?,
                        [LegendaryBooker] = ?, [PerfectShow] = ?, [MatchArchitect] = ?, [CreativeDominance] = ?
                    WHERE [UID] = ?
                    """;
                AddCommonParameters(cmd, recordName);
                cmd.Parameters.Add("?", OleDbType.Integer).Value = _uid.Value;
                cmd.ExecuteNonQuery();
            }
            else
            {
                var nextUid = 1;
                using (var maxCmd = connection.CreateCommand())
                {
                    maxCmd.CommandText = "SELECT MAX([UID]) FROM [tblHallOfImmortals]";
                    var scalar = maxCmd.ExecuteScalar();
                    if (scalar is not null && scalar != DBNull.Value)
                        nextUid = Convert.ToInt32(scalar, CultureInfo.InvariantCulture) + 1;
                }

                using var cmd = connection.CreateCommand();
                cmd.CommandText = """
                    INSERT INTO [tblHallOfImmortals]
                    ([UID], [RecordName], [Type], [Worker], [TagTeam], [Status], [Inducted],
                     [MajorChampion], [EpicChampion], [Headliner], [ShowStealer], [SegmentStealer],
                     [ExceptionalPerformer], [YearOfGlory], [NationalIcon], [GlobalIcon], [CareerLongevity],
                     [ChampionshipManager], [LegendaryManager], [MainEventManager], [MainEventPersonality],
                     [LegendaryBroadcast], [VoiceOfTheMainEvent], [LegendaryOfficial], [MainEventOfficial],
                     [LegendaryProducer], [MainEventProducer],
                     [IndustryLeader], [NationalExpansion], [EmpireBuilder], [LegendaryPromotion],
                     [LegendaryBooker], [PerfectShow], [MatchArchitect], [CreativeDominance])
                    VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?)
                    """;
                cmd.Parameters.Add("?", OleDbType.Integer).Value = nextUid;
                AddCommonParameters(cmd, recordName);
                cmd.ExecuteNonQuery();
                _uid = nextUid;
            }

            _isDirty = false;
            OnPropertyChanged(nameof(IsExistingRecord));
            OnPropertyChanged(nameof(ScreenSubtitle));

            if (closeAfterSave)
            {
                _back();
            }
            else
            {
                ResetForNewEntry();
                Status = $"Saved '{recordName}'. Ready for another entry.";
            }
        }
        catch (Exception ex)
        {
            PwrMessageBox.ShowError($"Unable to save Hall of Immortals entry.\n\n{ex.Message}", "Hall of Immortals");
        }
    }

    private void DeleteRecord()
    {
        if (!_uid.HasValue) return;

        if (!PwrMessageBox.Confirm($"Delete Hall of Immortals entry '{_recordName}'?", "Delete Hall of Immortals Entry"))
            return;

        try
        {
            using var connection = OpenConnection(readOnly: false);
            using var cmd = connection.CreateCommand();
            cmd.CommandText = "DELETE FROM [tblHallOfImmortals] WHERE [UID] = ?";
            cmd.Parameters.Add("?", OleDbType.Integer).Value = _uid.Value;
            cmd.ExecuteNonQuery();

            _isDirty = false;
            _back();
        }
        catch (Exception ex)
        {
            PwrMessageBox.ShowError($"Unable to delete Hall of Immortals entry.\n\n{ex.Message}", "Hall of Immortals");
        }
    }

    private void RequestBack()
    {
        if (_isDirty && !PwrMessageBox.Confirm("Discard unsaved changes to this Hall of Immortals entry?", "Unsaved Changes"))
            return;
        _back();
    }
}