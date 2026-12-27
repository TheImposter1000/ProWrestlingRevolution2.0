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
/// Solo Database Editor ViewModel for Match Types (tblMatchType).
/// Maps all 68 columns (18 core + 28 equipment/stipulations + 22 victory conditions) onto MatchTypes_Editor.png.
/// </summary>
public sealed class MatchTypeEditorViewModel : ViewModelBase
{
    public static readonly IReadOnlyList<WorkerOption> DefaultMatchFormatOptions =
    [
        new(0, "1 vs 1 Singles"),
        new(1, "2 vs 2 Tag Team"),
        new(2, "3 vs 3 Six-Man Tag"),
        new(3, "4 vs 4 Eight-Man Tag"),
        new(4, "5 vs 5 Ten-Man Tag"),
        new(5, "Triple Threat (1 vs 1 vs 1)"),
        new(6, "Fatal 4-Way"),
        new(7, "5-Way Match"),
        new(8, "6-Way / Scramble"),
        new(9, "3-Way Tag Team"),
        new(10, "4-Way Tag Team"),
        new(11, "Handicap Match"),
        new(12, "Battle Royal"),
        new(13, "Royal Rumble / Timed Entry")
    ];

    public static readonly IReadOnlyList<WorkerOption> DefaultMatchPrestigeOptions =
    [
        new(0, "Standard"),
        new(1, "Notable"),
        new(2, "Featured"),
        new(3, "Special Attraction"),
        new(4, "Main Event / Blowoff"),
        new(5, "Iconic / Legendary")
    ];

    public static readonly IReadOnlyList<WorkerOption> DefaultMatchHeldOptions =
    [
        new(0, "Standard Ring"),
        new(1, "Enclosed Structure"),
        new(2, "Elevated / Scaffold"),
        new(3, "Backstage / Arena Brawl"),
        new(4, "Cinematic / Off-Site"),
        new(5, "Special Ring Setup")
    ];

    public static readonly IReadOnlyList<WorkerOption> DefaultMatchEntrancesOptions =
    [
        new(0, "Standard Entrances"),
        new(1, "Staggered / Timed Entry"),
        new(2, "All Competitors In Ring"),
        new(3, "Gauntlet / Sequential"),
        new(4, "Chamber / Pod Release")
    ];

    public static readonly IReadOnlyList<WorkerOption> DefaultMatchRulesOptions =
    [
        new(0, "Standard Rules"),
        new(1, "No DQ / No Count-Out"),
        new(2, "Elimination Rules"),
        new(3, "Two Out Of Three Falls"),
        new(4, "Iron Man / Most Falls"),
        new(5, "Hardcore / Falls Count Anywhere"),
        new(6, "Pure / Technical Rules"),
        new(7, "Submission / Knockout Only")
    ];

    public static readonly IReadOnlyList<WorkerOption> DefaultRiskOptions =
    [
        new(0, "Very Low"),
        new(1, "Low"),
        new(2, "Medium"),
        new(3, "High"),
        new(4, "Very High"),
        new(5, "Extreme")
    ];

    private readonly string _databasePath;
    private readonly Action _back;

    private int? _uid;
    private string _recordName = "";
    private string _matchName = "";
    private string _description = "";
    private int _matchType;
    private int _matchPrestige;
    private int _minCompanySize;
    private int _matchHeld;
    private int _matchEntrances;
    private int _matchRules;
    private int _injuryRisk = 1;
    private int _contentRisk = 1;
    private bool _hasNameValue;
    private bool _defaultMatch;
    private bool _basicMatch = true;
    private string _nonWrestlingTime = "2";
    private string _minimumTime = "6";
    private string _maximumTime = "30";

    // 28 Equipment / Stipulation flags
    private bool _steelCage;
    private bool _steelCell;
    private bool _steelChamber;
    private bool _tables;
    private bool _ladders;
    private bool _overheadWires;
    private bool _pole;
    private bool _barbedWire;
    private bool _scaffold;
    private bool _fire;
    private bool _trappingItem;
    private bool _lightTubes;
    private bool _bedOfNails;
    private bool _thumbtacks;
    private bool _barbedWireCage;
    private bool _barbedWireBoards;
    private bool _weapons;
    private bool _glass;
    private bool _explosives;
    private bool _strapChain;
    private bool _doubleRing;
    private bool _tripleRing;
    private bool _steelChain;
    private bool _electrifiedCage;
    private bool _noRopes;
    private bool _weaponsCage;
    private bool _sharkCage;
    private bool _lumberjacks;

    // 22 Victory / Finish Condition flags
    private bool _pinfall = true;
    private bool _submission = true;
    private bool _countOut = true;
    private bool _disqualification = true;
    private bool _timeLimit = true;
    private bool _stoppage;
    private bool _tableBreak;
    private bool _itemRetrieval;
    private bool _cageEscape;
    private bool _throwFromRing;
    private bool _firstBlood;
    private bool _trapWithinItem;
    private bool _strip;
    private bool _tenCount;
    private bool _tenCountFollowingPinfall;
    private bool _throwFromScaffold;
    private bool _knockOut;
    private bool _setOnFire;
    private bool _touchEachCorner;
    private bool _surrender;
    private bool _judgesDecision;
    private bool _crossFinishLine;

    private bool _isDirty;
    private bool _isLoading;
    private string _status = "";

    public IReadOnlyList<WorkerOption> MatchFormatOptions => DefaultMatchFormatOptions;
    public IReadOnlyList<WorkerOption> MatchPrestigeOptions => DefaultMatchPrestigeOptions;
    public IReadOnlyList<WorkerOption> MinCompanySizeOptions => BroadcasterEditorViewModel.DefaultCompanySizeOptions;
    public IReadOnlyList<WorkerOption> MatchHeldOptions => DefaultMatchHeldOptions;
    public IReadOnlyList<WorkerOption> MatchEntrancesOptions => DefaultMatchEntrancesOptions;
    public IReadOnlyList<WorkerOption> MatchRulesOptions => DefaultMatchRulesOptions;
    public IReadOnlyList<WorkerOption> RiskOptions => DefaultRiskOptions;

    public bool IsExistingRecord => _uid.HasValue;
    public string ScreenSubtitle => IsExistingRecord ? $"EDITING MATCH TYPE #{_uid}" : "NEW MATCH TYPE";

    public string RecordName { get => _recordName; set { if (Set(ref _recordName, value ?? "")) MarkDirty(); } }
    public string MatchName { get => _matchName; set { if (Set(ref _matchName, value ?? "")) MarkDirty(); } }
    public string Description { get => _description; set { if (Set(ref _description, value ?? "")) MarkDirty(); } }
    public int MatchType { get => _matchType; set { if (Set(ref _matchType, value)) MarkDirty(); } }
    public int MatchPrestige { get => _matchPrestige; set { if (Set(ref _matchPrestige, value)) MarkDirty(); } }
    public int MinCompanySize { get => _minCompanySize; set { if (Set(ref _minCompanySize, value)) MarkDirty(); } }
    public int MatchHeld { get => _matchHeld; set { if (Set(ref _matchHeld, value)) MarkDirty(); } }
    public int MatchEntrances { get => _matchEntrances; set { if (Set(ref _matchEntrances, value)) MarkDirty(); } }
    public int MatchRules { get => _matchRules; set { if (Set(ref _matchRules, value)) MarkDirty(); } }
    public int InjuryRisk { get => _injuryRisk; set { if (Set(ref _injuryRisk, value)) MarkDirty(); } }
    public int ContentRisk { get => _contentRisk; set { if (Set(ref _contentRisk, value)) MarkDirty(); } }
    public bool HasNameValue { get => _hasNameValue; set { if (Set(ref _hasNameValue, value)) MarkDirty(); } }
    public bool DefaultMatch { get => _defaultMatch; set { if (Set(ref _defaultMatch, value)) MarkDirty(); } }
    public bool BasicMatch { get => _basicMatch; set { if (Set(ref _basicMatch, value)) MarkDirty(); } }
    public string NonWrestlingTime { get => _nonWrestlingTime; set { if (Set(ref _nonWrestlingTime, value ?? "")) MarkDirty(); } }
    public string MinimumTime { get => _minimumTime; set { if (Set(ref _minimumTime, value ?? "")) MarkDirty(); } }
    public string MaximumTime { get => _maximumTime; set { if (Set(ref _maximumTime, value ?? "")) MarkDirty(); } }

    // 28 Equipment properties
    public bool SteelCage { get => _steelCage; set { if (Set(ref _steelCage, value)) { OnPropertyChanged(nameof(EquipmentCountText)); MarkDirty(); } } }
    public bool SteelCell { get => _steelCell; set { if (Set(ref _steelCell, value)) { OnPropertyChanged(nameof(EquipmentCountText)); MarkDirty(); } } }
    public bool SteelChamber { get => _steelChamber; set { if (Set(ref _steelChamber, value)) { OnPropertyChanged(nameof(EquipmentCountText)); MarkDirty(); } } }
    public bool Tables { get => _tables; set { if (Set(ref _tables, value)) { OnPropertyChanged(nameof(EquipmentCountText)); MarkDirty(); } } }
    public bool Ladders { get => _ladders; set { if (Set(ref _ladders, value)) { OnPropertyChanged(nameof(EquipmentCountText)); MarkDirty(); } } }
    public bool OverheadWires { get => _overheadWires; set { if (Set(ref _overheadWires, value)) { OnPropertyChanged(nameof(EquipmentCountText)); MarkDirty(); } } }
    public bool Pole { get => _pole; set { if (Set(ref _pole, value)) { OnPropertyChanged(nameof(EquipmentCountText)); MarkDirty(); } } }
    public bool BarbedWire { get => _barbedWire; set { if (Set(ref _barbedWire, value)) { OnPropertyChanged(nameof(EquipmentCountText)); MarkDirty(); } } }
    public bool Scaffold { get => _scaffold; set { if (Set(ref _scaffold, value)) { OnPropertyChanged(nameof(EquipmentCountText)); MarkDirty(); } } }
    public bool Fire { get => _fire; set { if (Set(ref _fire, value)) { OnPropertyChanged(nameof(EquipmentCountText)); MarkDirty(); } } }
    public bool TrappingItem { get => _trappingItem; set { if (Set(ref _trappingItem, value)) { OnPropertyChanged(nameof(EquipmentCountText)); MarkDirty(); } } }
    public bool LightTubes { get => _lightTubes; set { if (Set(ref _lightTubes, value)) { OnPropertyChanged(nameof(EquipmentCountText)); MarkDirty(); } } }
    public bool BedOfNails { get => _bedOfNails; set { if (Set(ref _bedOfNails, value)) { OnPropertyChanged(nameof(EquipmentCountText)); MarkDirty(); } } }
    public bool Thumbtacks { get => _thumbtacks; set { if (Set(ref _thumbtacks, value)) { OnPropertyChanged(nameof(EquipmentCountText)); MarkDirty(); } } }
    public bool BarbedWireCage { get => _barbedWireCage; set { if (Set(ref _barbedWireCage, value)) { OnPropertyChanged(nameof(EquipmentCountText)); MarkDirty(); } } }
    public bool BarbedWireBoards { get => _barbedWireBoards; set { if (Set(ref _barbedWireBoards, value)) { OnPropertyChanged(nameof(EquipmentCountText)); MarkDirty(); } } }
    public bool Weapons { get => _weapons; set { if (Set(ref _weapons, value)) { OnPropertyChanged(nameof(EquipmentCountText)); MarkDirty(); } } }
    public bool Glass { get => _glass; set { if (Set(ref _glass, value)) { OnPropertyChanged(nameof(EquipmentCountText)); MarkDirty(); } } }
    public bool Explosives { get => _explosives; set { if (Set(ref _explosives, value)) { OnPropertyChanged(nameof(EquipmentCountText)); MarkDirty(); } } }
    public bool StrapChain { get => _strapChain; set { if (Set(ref _strapChain, value)) { OnPropertyChanged(nameof(EquipmentCountText)); MarkDirty(); } } }
    public bool DoubleRing { get => _doubleRing; set { if (Set(ref _doubleRing, value)) { OnPropertyChanged(nameof(EquipmentCountText)); MarkDirty(); } } }
    public bool TripleRing { get => _tripleRing; set { if (Set(ref _tripleRing, value)) { OnPropertyChanged(nameof(EquipmentCountText)); MarkDirty(); } } }
    public bool SteelChain { get => _steelChain; set { if (Set(ref _steelChain, value)) { OnPropertyChanged(nameof(EquipmentCountText)); MarkDirty(); } } }
    public bool ElectrifiedCage { get => _electrifiedCage; set { if (Set(ref _electrifiedCage, value)) { OnPropertyChanged(nameof(EquipmentCountText)); MarkDirty(); } } }
    public bool NoRopes { get => _noRopes; set { if (Set(ref _noRopes, value)) { OnPropertyChanged(nameof(EquipmentCountText)); MarkDirty(); } } }
    public bool WeaponsCage { get => _weaponsCage; set { if (Set(ref _weaponsCage, value)) { OnPropertyChanged(nameof(EquipmentCountText)); MarkDirty(); } } }
    public bool SharkCage { get => _sharkCage; set { if (Set(ref _sharkCage, value)) { OnPropertyChanged(nameof(EquipmentCountText)); MarkDirty(); } } }
    public bool Lumberjacks { get => _lumberjacks; set { if (Set(ref _lumberjacks, value)) { OnPropertyChanged(nameof(EquipmentCountText)); MarkDirty(); } } }

    // 22 Victory Condition properties
    public bool Pinfall { get => _pinfall; set { if (Set(ref _pinfall, value)) { OnPropertyChanged(nameof(VictoryCountText)); MarkDirty(); } } }
    public bool Submission { get => _submission; set { if (Set(ref _submission, value)) { OnPropertyChanged(nameof(VictoryCountText)); MarkDirty(); } } }
    public bool CountOut { get => _countOut; set { if (Set(ref _countOut, value)) { OnPropertyChanged(nameof(VictoryCountText)); MarkDirty(); } } }
    public bool Disqualification { get => _disqualification; set { if (Set(ref _disqualification, value)) { OnPropertyChanged(nameof(VictoryCountText)); MarkDirty(); } } }
    public bool TimeLimit { get => _timeLimit; set { if (Set(ref _timeLimit, value)) { OnPropertyChanged(nameof(VictoryCountText)); MarkDirty(); } } }
    public bool Stoppage { get => _stoppage; set { if (Set(ref _stoppage, value)) { OnPropertyChanged(nameof(VictoryCountText)); MarkDirty(); } } }
    public bool TableBreak { get => _tableBreak; set { if (Set(ref _tableBreak, value)) { OnPropertyChanged(nameof(VictoryCountText)); MarkDirty(); } } }
    public bool ItemRetrieval { get => _itemRetrieval; set { if (Set(ref _itemRetrieval, value)) { OnPropertyChanged(nameof(VictoryCountText)); MarkDirty(); } } }
    public bool CageEscape { get => _cageEscape; set { if (Set(ref _cageEscape, value)) { OnPropertyChanged(nameof(VictoryCountText)); MarkDirty(); } } }
    public bool ThrowFromRing { get => _throwFromRing; set { if (Set(ref _throwFromRing, value)) { OnPropertyChanged(nameof(VictoryCountText)); MarkDirty(); } } }
    public bool FirstBlood { get => _firstBlood; set { if (Set(ref _firstBlood, value)) { OnPropertyChanged(nameof(VictoryCountText)); MarkDirty(); } } }
    public bool TrapWithinItem { get => _trapWithinItem; set { if (Set(ref _trapWithinItem, value)) { OnPropertyChanged(nameof(VictoryCountText)); MarkDirty(); } } }
    public bool Strip { get => _strip; set { if (Set(ref _strip, value)) { OnPropertyChanged(nameof(VictoryCountText)); MarkDirty(); } } }
    public bool TenCount { get => _tenCount; set { if (Set(ref _tenCount, value)) { OnPropertyChanged(nameof(VictoryCountText)); MarkDirty(); } } }
    public bool TenCountFollowingPinfall { get => _tenCountFollowingPinfall; set { if (Set(ref _tenCountFollowingPinfall, value)) { OnPropertyChanged(nameof(VictoryCountText)); MarkDirty(); } } }
    public bool ThrowFromScaffold { get => _throwFromScaffold; set { if (Set(ref _throwFromScaffold, value)) { OnPropertyChanged(nameof(VictoryCountText)); MarkDirty(); } } }
    public bool KnockOut { get => _knockOut; set { if (Set(ref _knockOut, value)) { OnPropertyChanged(nameof(VictoryCountText)); MarkDirty(); } } }
    public bool SetOnFire { get => _setOnFire; set { if (Set(ref _setOnFire, value)) { OnPropertyChanged(nameof(VictoryCountText)); MarkDirty(); } } }
    public bool TouchEachCorner { get => _touchEachCorner; set { if (Set(ref _touchEachCorner, value)) { OnPropertyChanged(nameof(VictoryCountText)); MarkDirty(); } } }
    public bool Surrender { get => _surrender; set { if (Set(ref _surrender, value)) { OnPropertyChanged(nameof(VictoryCountText)); MarkDirty(); } } }
    public bool JudgesDecision { get => _judgesDecision; set { if (Set(ref _judgesDecision, value)) { OnPropertyChanged(nameof(VictoryCountText)); MarkDirty(); } } }
    public bool CrossFinishLine { get => _crossFinishLine; set { if (Set(ref _crossFinishLine, value)) { OnPropertyChanged(nameof(VictoryCountText)); MarkDirty(); } } }

    public string EquipmentCountText
    {
        get
        {
            var c = (_steelCage ? 1 : 0) + (_steelCell ? 1 : 0) + (_steelChamber ? 1 : 0) + (_tables ? 1 : 0)
                + (_ladders ? 1 : 0) + (_overheadWires ? 1 : 0) + (_pole ? 1 : 0) + (_barbedWire ? 1 : 0)
                + (_scaffold ? 1 : 0) + (_fire ? 1 : 0) + (_trappingItem ? 1 : 0) + (_lightTubes ? 1 : 0)
                + (_bedOfNails ? 1 : 0) + (_thumbtacks ? 1 : 0) + (_barbedWireCage ? 1 : 0) + (_barbedWireBoards ? 1 : 0)
                + (_weapons ? 1 : 0) + (_glass ? 1 : 0) + (_explosives ? 1 : 0) + (_strapChain ? 1 : 0)
                + (_doubleRing ? 1 : 0) + (_tripleRing ? 1 : 0) + (_steelChain ? 1 : 0) + (_electrifiedCage ? 1 : 0)
                + (_noRopes ? 1 : 0) + (_weaponsCage ? 1 : 0) + (_sharkCage ? 1 : 0) + (_lumberjacks ? 1 : 0);
            return $"{c} of 28 Equipment / Stipulations Enabled";
        }
    }

    public string VictoryCountText
    {
        get
        {
            var c = (_pinfall ? 1 : 0) + (_submission ? 1 : 0) + (_countOut ? 1 : 0) + (_disqualification ? 1 : 0)
                + (_timeLimit ? 1 : 0) + (_stoppage ? 1 : 0) + (_tableBreak ? 1 : 0) + (_itemRetrieval ? 1 : 0)
                + (_cageEscape ? 1 : 0) + (_throwFromRing ? 1 : 0) + (_firstBlood ? 1 : 0) + (_trapWithinItem ? 1 : 0)
                + (_strip ? 1 : 0) + (_tenCount ? 1 : 0) + (_tenCountFollowingPinfall ? 1 : 0) + (_throwFromScaffold ? 1 : 0)
                + (_knockOut ? 1 : 0) + (_setOnFire ? 1 : 0) + (_touchEachCorner ? 1 : 0) + (_surrender ? 1 : 0)
                + (_judgesDecision ? 1 : 0) + (_crossFinishLine ? 1 : 0);
            return $"{c} of 22 Victory Conditions Enabled";
        }
    }

    public string Status { get => _status; private set => Set(ref _status, value); }

    public ICommand AutoNameCommand { get; }
    public ICommand ClearEquipmentCommand { get; }
    public ICommand StandardVictoryCommand { get; }
    public ICommand ClearVictoryCommand { get; }
    public ICommand SaveCommand { get; }
    public ICommand SaveAndContinueCommand { get; }
    public ICommand DeleteCommand { get; }
    public ICommand BackCommand { get; }

    public MatchTypeEditorViewModel(string databasePath, object? recordKey, Action back)
    {
        _databasePath = AccessDatabaseService.ValidateMdbPath(databasePath);
        _back = back;

        AutoNameCommand = new RelayCommand(AutoFillRecordName);
        ClearEquipmentCommand = new RelayCommand(() => { SetAllEquipment(false); MarkDirty(); });
        StandardVictoryCommand = new RelayCommand(ApplyStandardVictory);
        ClearVictoryCommand = new RelayCommand(() => { SetAllVictory(false); MarkDirty(); });
        SaveCommand = new RelayCommand(() => SaveRecord(closeAfterSave: true));
        SaveAndContinueCommand = new RelayCommand(() => SaveRecord(closeAfterSave: false));
        DeleteCommand = new RelayCommand(DeleteRecord);
        BackCommand = new RelayCommand(CloseWithPrompt);

        if (recordKey is not null && int.TryParse(Convert.ToString(recordKey, CultureInfo.InvariantCulture), NumberStyles.Integer, CultureInfo.InvariantCulture, out var uid) && uid > 0)
            LoadRecord(uid);
        else
            Status = "Creating a new Match Type.";
    }

    private void AutoFillRecordName()
    {
        var mn = _matchName.Trim();
        if (string.IsNullOrWhiteSpace(mn))
        {
            Status = "Enter a Match Name first to auto-fill Record Name.";
            return;
        }
        var fmt = MatchFormatOptions.FirstOrDefault(x => x.Code == _matchType)?.Label ?? "";
        RecordName = string.IsNullOrWhiteSpace(fmt) ? mn : $"{fmt}: {mn}";
    }

    private void ApplyStandardVictory()
    {
        SetAllVictory(false);
        _pinfall = true;
        _submission = true;
        _countOut = true;
        _disqualification = true;
        _timeLimit = true;
        NotifyVictory();
        MarkDirty();
    }

    private void SetAllEquipment(bool val)
    {
        _steelCage = val; _steelCell = val; _steelChamber = val; _tables = val;
        _ladders = val; _overheadWires = val; _pole = val; _barbedWire = val;
        _scaffold = val; _fire = val; _trappingItem = val; _lightTubes = val;
        _bedOfNails = val; _thumbtacks = val; _barbedWireCage = val; _barbedWireBoards = val;
        _weapons = val; _glass = val; _explosives = val; _strapChain = val;
        _doubleRing = val; _tripleRing = val; _steelChain = val; _electrifiedCage = val;
        _noRopes = val; _weaponsCage = val; _sharkCage = val; _lumberjacks = val;
        NotifyEquipment();
    }

    private void SetAllVictory(bool val)
    {
        _pinfall = val; _submission = val; _countOut = val; _disqualification = val;
        _timeLimit = val; _stoppage = val; _tableBreak = val; _itemRetrieval = val;
        _cageEscape = val; _throwFromRing = val; _firstBlood = val; _trapWithinItem = val;
        _strip = val; _tenCount = val; _tenCountFollowingPinfall = val; _throwFromScaffold = val;
        _knockOut = val; _setOnFire = val; _touchEachCorner = val; _surrender = val;
        _judgesDecision = val; _crossFinishLine = val;
        NotifyVictory();
    }

    private void LoadRecord(int uid)
    {
        _isLoading = true;
        try
        {
            using var conn = OpenConnection(readOnly: true);
            using var cmd = conn.CreateCommand();
            cmd.CommandText = """
                SELECT [UID], [RecordName], [MatchName], [Description], [MatchType], [MatchPrestige],
                       [MinCompanySize], [MatchHeld], [MatchEntrances], [MatchRules], [InjuryRisk], [ContentRisk],
                       [HasNameValue], [DefaultMatch], [BasicMatch], [NonWrestlingTime], [MinimumTime], [MaximumTime],
                       [SteelCage], [SteelCell], [SteelChamber], [Tables], [Ladders], [OverheadWires], [Pole],
                       [BarbedWire], [Scaffold], [Fire], [TrappingItem], [LightTubes], [BedOfNails], [Thumbtacks],
                       [BarbedWireCage], [BarbedWireBoards], [Weapons], [Glass], [Explosives], [StrapChain],
                       [DoubleRing], [TripleRing], [SteelChain], [ElectrifiedCage], [NoRopes], [WeaponsCage],
                       [SharkCage], [Lumberjacks],
                       [Pinfall], [Submission], [CountOut], [Disqualification], [TimeLimit], [Stoppage], [TableBreak],
                       [ItemRetrieval], [CageEscape], [ThrowFromRing], [FirstBlood], [TrapWithinItem], [Strip],
                       [TenCount], [TenCountFollowingPinfall], [ThrowFromScaffold], [KnockOut], [SetOnFire],
                       [TouchEachCorner], [Surrender], [JudgesDecision], [CrossFinishLine]
                FROM [tblMatchType]
                WHERE [UID] = ?
                """;
            cmd.Parameters.AddWithValue("@p1", uid);

            using var r = cmd.ExecuteReader();
            if (!r.Read())
            {
                Status = $"Match Type #{uid} was not found.";
                return;
            }

            static bool ReadBool(OleDbDataReader rd, int idx) => !rd.IsDBNull(idx) && Convert.ToBoolean(rd.GetValue(idx), CultureInfo.InvariantCulture);
            static int ReadInt(OleDbDataReader rd, int idx) => rd.IsDBNull(idx) ? 0 : Convert.ToInt32(rd.GetValue(idx), CultureInfo.InvariantCulture);

            _uid = uid;
            _recordName = r.IsDBNull(1) ? "" : Convert.ToString(r.GetValue(1), CultureInfo.InvariantCulture) ?? "";
            _matchName = r.IsDBNull(2) ? "" : Convert.ToString(r.GetValue(2), CultureInfo.InvariantCulture) ?? "";
            _description = r.IsDBNull(3) ? "" : Convert.ToString(r.GetValue(3), CultureInfo.InvariantCulture) ?? "";
            _matchType = ReadInt(r, 4);
            _matchPrestige = ReadInt(r, 5);
            _minCompanySize = ReadInt(r, 6);
            _matchHeld = ReadInt(r, 7);
            _matchEntrances = ReadInt(r, 8);
            _matchRules = ReadInt(r, 9);
            _injuryRisk = ReadInt(r, 10);
            _contentRisk = ReadInt(r, 11);
            _hasNameValue = ReadBool(r, 12);
            _defaultMatch = ReadBool(r, 13);
            _basicMatch = ReadBool(r, 14);
            _nonWrestlingTime = ReadInt(r, 15).ToString(CultureInfo.InvariantCulture);
            _minimumTime = ReadInt(r, 16).ToString(CultureInfo.InvariantCulture);
            _maximumTime = ReadInt(r, 17).ToString(CultureInfo.InvariantCulture);

            _steelCage = ReadBool(r, 18);
            _steelCell = ReadBool(r, 19);
            _steelChamber = ReadBool(r, 20);
            _tables = ReadBool(r, 21);
            _ladders = ReadBool(r, 22);
            _overheadWires = ReadBool(r, 23);
            _pole = ReadBool(r, 24);
            _barbedWire = ReadBool(r, 25);
            _scaffold = ReadBool(r, 26);
            _fire = ReadBool(r, 27);
            _trappingItem = ReadBool(r, 28);
            _lightTubes = ReadBool(r, 29);
            _bedOfNails = ReadBool(r, 30);
            _thumbtacks = ReadBool(r, 31);
            _barbedWireCage = ReadBool(r, 32);
            _barbedWireBoards = ReadBool(r, 33);
            _weapons = ReadBool(r, 34);
            _glass = ReadBool(r, 35);
            _explosives = ReadBool(r, 36);
            _strapChain = ReadBool(r, 37);
            _doubleRing = ReadBool(r, 38);
            _tripleRing = ReadBool(r, 39);
            _steelChain = ReadBool(r, 40);
            _electrifiedCage = ReadBool(r, 41);
            _noRopes = ReadBool(r, 42);
            _weaponsCage = ReadBool(r, 43);
            _sharkCage = ReadBool(r, 44);
            _lumberjacks = ReadBool(r, 45);

            _pinfall = ReadBool(r, 46);
            _submission = ReadBool(r, 47);
            _countOut = ReadBool(r, 48);
            _disqualification = ReadBool(r, 49);
            _timeLimit = ReadBool(r, 50);
            _stoppage = ReadBool(r, 51);
            _tableBreak = ReadBool(r, 52);
            _itemRetrieval = ReadBool(r, 53);
            _cageEscape = ReadBool(r, 54);
            _throwFromRing = ReadBool(r, 55);
            _firstBlood = ReadBool(r, 56);
            _trapWithinItem = ReadBool(r, 57);
            _strip = ReadBool(r, 58);
            _tenCount = ReadBool(r, 59);
            _tenCountFollowingPinfall = ReadBool(r, 60);
            _throwFromScaffold = ReadBool(r, 61);
            _knockOut = ReadBool(r, 62);
            _setOnFire = ReadBool(r, 63);
            _touchEachCorner = ReadBool(r, 64);
            _surrender = ReadBool(r, 65);
            _judgesDecision = ReadBool(r, 66);
            _crossFinishLine = ReadBool(r, 67);

            _isDirty = false;
            NotifyAll();
            Status = $"Loaded Match Type #{uid}.";
        }
        catch (Exception ex)
        {
            Status = "Failed to load Match Type: " + ex.Message;
            PwrMessageBox.ShowError("Unable to load Match Type.\n\n" + ex.Message, "Match Types");
        }
        finally
        {
            _isLoading = false;
        }
    }

    private void SaveRecord(bool closeAfterSave)
    {
        var mn = _matchName.Trim();
        var rn = string.IsNullOrWhiteSpace(_recordName) ? mn : _recordName.Trim();
        if (string.IsNullOrWhiteSpace(mn) && string.IsNullOrWhiteSpace(rn))
        {
            PwrMessageBox.ShowWarning("Enter a Record Name or Match Name before saving.", "Match Types");
            return;
        }
        if (string.IsNullOrWhiteSpace(mn)) mn = rn;
        if (string.IsNullOrWhiteSpace(_recordName)) _recordName = rn;
        if (string.IsNullOrWhiteSpace(_matchName)) _matchName = mn;

        var nonW = (byte)Math.Clamp(ParseInt(_nonWrestlingTime, 2), 0, 60);
        var minT = (byte)Math.Clamp(ParseInt(_minimumTime, 6), 1, 180);
        var maxT = (byte)Math.Clamp(ParseInt(_maximumTime, 30), minT, 180);

        try
        {
            using var conn = OpenConnection(readOnly: false);
            if (_uid.HasValue)
            {
                using var cmd = conn.CreateCommand();
                cmd.CommandText = """
                    UPDATE [tblMatchType] SET
                        [RecordName] = ?, [MatchName] = ?, [Description] = ?, [MatchType] = ?, [MatchPrestige] = ?,
                        [MinCompanySize] = ?, [MatchHeld] = ?, [MatchEntrances] = ?, [MatchRules] = ?, [InjuryRisk] = ?, [ContentRisk] = ?,
                        [HasNameValue] = ?, [DefaultMatch] = ?, [BasicMatch] = ?, [NonWrestlingTime] = ?, [MinimumTime] = ?, [MaximumTime] = ?,
                        [SteelCage] = ?, [SteelCell] = ?, [SteelChamber] = ?, [Tables] = ?, [Ladders] = ?, [OverheadWires] = ?, [Pole] = ?,
                        [BarbedWire] = ?, [Scaffold] = ?, [Fire] = ?, [TrappingItem] = ?, [LightTubes] = ?, [BedOfNails] = ?, [Thumbtacks] = ?,
                        [BarbedWireCage] = ?, [BarbedWireBoards] = ?, [Weapons] = ?, [Glass] = ?, [Explosives] = ?, [StrapChain] = ?,
                        [DoubleRing] = ?, [TripleRing] = ?, [SteelChain] = ?, [ElectrifiedCage] = ?, [NoRopes] = ?, [WeaponsCage] = ?,
                        [SharkCage] = ?, [Lumberjacks] = ?,
                        [Pinfall] = ?, [Submission] = ?, [CountOut] = ?, [Disqualification] = ?, [TimeLimit] = ?, [Stoppage] = ?, [TableBreak] = ?,
                        [ItemRetrieval] = ?, [CageEscape] = ?, [ThrowFromRing] = ?, [FirstBlood] = ?, [TrapWithinItem] = ?, [Strip] = ?,
                        [TenCount] = ?, [TenCountFollowingPinfall] = ?, [ThrowFromScaffold] = ?, [KnockOut] = ?, [SetOnFire] = ?,
                        [TouchEachCorner] = ?, [Surrender] = ?, [JudgesDecision] = ?, [CrossFinishLine] = ?
                    WHERE [UID] = ?
                    """;
                AddPayloadParameters(cmd, rn, mn, nonW, minT, maxT);
                cmd.Parameters.AddWithValue("@uid", _uid.Value);
                cmd.ExecuteNonQuery();
            }
            else
            {
                var nextUid = NextUid(conn);
                using var cmd = conn.CreateCommand();
                cmd.CommandText = """
                    INSERT INTO [tblMatchType] (
                        [UID], [RecordName], [MatchName], [Description], [MatchType], [MatchPrestige],
                        [MinCompanySize], [MatchHeld], [MatchEntrances], [MatchRules], [InjuryRisk], [ContentRisk],
                        [HasNameValue], [DefaultMatch], [BasicMatch], [NonWrestlingTime], [MinimumTime], [MaximumTime],
                        [SteelCage], [SteelCell], [SteelChamber], [Tables], [Ladders], [OverheadWires], [Pole],
                        [BarbedWire], [Scaffold], [Fire], [TrappingItem], [LightTubes], [BedOfNails], [Thumbtacks],
                        [BarbedWireCage], [BarbedWireBoards], [Weapons], [Glass], [Explosives], [StrapChain],
                        [DoubleRing], [TripleRing], [SteelChain], [ElectrifiedCage], [NoRopes], [WeaponsCage],
                        [SharkCage], [Lumberjacks],
                        [Pinfall], [Submission], [CountOut], [Disqualification], [TimeLimit], [Stoppage], [TableBreak],
                        [ItemRetrieval], [CageEscape], [ThrowFromRing], [FirstBlood], [TrapWithinItem], [Strip],
                        [TenCount], [TenCountFollowingPinfall], [ThrowFromScaffold], [KnockOut], [SetOnFire],
                        [TouchEachCorner], [Surrender], [JudgesDecision], [CrossFinishLine]
                    ) VALUES (
                        ?, ?, ?, ?, ?, ?,
                        ?, ?, ?, ?, ?, ?,
                        ?, ?, ?, ?, ?, ?,
                        ?, ?, ?, ?, ?, ?, ?,
                        ?, ?, ?, ?, ?, ?, ?,
                        ?, ?, ?, ?, ?, ?,
                        ?, ?, ?, ?, ?, ?,
                        ?, ?,
                        ?, ?, ?, ?, ?, ?, ?,
                        ?, ?, ?, ?, ?, ?,
                        ?, ?, ?, ?, ?,
                        ?, ?, ?, ?
                    )
                    """;
                cmd.Parameters.AddWithValue("@uid", nextUid);
                AddPayloadParameters(cmd, rn, mn, nonW, minT, maxT);
                cmd.ExecuteNonQuery();
                _uid = nextUid;
            }

            _nonWrestlingTime = nonW.ToString(CultureInfo.InvariantCulture);
            _minimumTime = minT.ToString(CultureInfo.InvariantCulture);
            _maximumTime = maxT.ToString(CultureInfo.InvariantCulture);
            _isDirty = false;
            NotifyAll();
            Status = $"Saved Match Type #{_uid}.";

            if (closeAfterSave)
            {
                _back();
            }
            else
            {
                ResetForNew();
                Status = "Saved. Ready to add another Match Type.";
            }
        }
        catch (Exception ex)
        {
            Status = "Save failed: " + ex.Message;
            PwrMessageBox.ShowError("Unable to save Match Type.\n\n" + ex.Message, "Match Types");
        }
    }

    private void AddPayloadParameters(OleDbCommand cmd, string rn, string mn, byte nonW, byte minT, byte maxT)
    {
        var i = 1;
        void AddStr(string s) => cmd.Parameters.AddWithValue($"@p{i++}", s);
        void AddByte(int v) => cmd.Parameters.Add($"@p{i++}", OleDbType.UnsignedTinyInt).Value = (byte)Math.Clamp(v, 0, 255);
        void AddBool(bool b) => cmd.Parameters.Add($"@p{i++}", OleDbType.Boolean).Value = b;

        AddStr(rn);
        AddStr(mn);
        AddStr(_description.Trim());
        AddByte(_matchType);
        AddByte(_matchPrestige);
        AddByte(_minCompanySize);
        AddByte(_matchHeld);
        AddByte(_matchEntrances);
        AddByte(_matchRules);
        AddByte(_injuryRisk);
        AddByte(_contentRisk);
        AddBool(_hasNameValue);
        AddBool(_defaultMatch);
        AddBool(_basicMatch);
        AddByte(nonW);
        AddByte(minT);
        AddByte(maxT);

        AddBool(_steelCage); AddBool(_steelCell); AddBool(_steelChamber); AddBool(_tables); AddBool(_ladders);
        AddBool(_overheadWires); AddBool(_pole); AddBool(_barbedWire); AddBool(_scaffold); AddBool(_fire);
        AddBool(_trappingItem); AddBool(_lightTubes); AddBool(_bedOfNails); AddBool(_thumbtacks);
        AddBool(_barbedWireCage); AddBool(_barbedWireBoards); AddBool(_weapons); AddBool(_glass);
        AddBool(_explosives); AddBool(_strapChain); AddBool(_doubleRing); AddBool(_tripleRing);
        AddBool(_steelChain); AddBool(_electrifiedCage); AddBool(_noRopes); AddBool(_weaponsCage);
        AddBool(_sharkCage); AddBool(_lumberjacks);

        AddBool(_pinfall); AddBool(_submission); AddBool(_countOut); AddBool(_disqualification);
        AddBool(_timeLimit); AddBool(_stoppage); AddBool(_tableBreak); AddBool(_itemRetrieval);
        AddBool(_cageEscape); AddBool(_throwFromRing); AddBool(_firstBlood); AddBool(_trapWithinItem);
        AddBool(_strip); AddBool(_tenCount); AddBool(_tenCountFollowingPinfall); AddBool(_throwFromScaffold);
        AddBool(_knockOut); AddBool(_setOnFire); AddBool(_touchEachCorner); AddBool(_surrender);
        AddBool(_judgesDecision); AddBool(_crossFinishLine);
    }

    private void DeleteRecord()
    {
        if (!_uid.HasValue)
        {
            _back();
            return;
        }

        if (!PwrMessageBox.Confirm($"Delete Match Type '{_matchName}' (#{_uid})?", "Delete Match Type"))
            return;

        try
        {
            using var conn = OpenConnection(readOnly: false);
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "DELETE FROM [tblMatchType] WHERE [UID] = ?";
            cmd.Parameters.AddWithValue("@p1", _uid.Value);
            cmd.ExecuteNonQuery();
            _isDirty = false;
            _back();
        }
        catch (Exception ex)
        {
            Status = "Delete failed: " + ex.Message;
            PwrMessageBox.ShowError("Unable to delete Match Type.\n\n" + ex.Message, "Match Types");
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
        _recordName = "";
        _matchName = "";
        _description = "";
        _matchType = 0;
        _matchPrestige = 0;
        _minCompanySize = 0;
        _matchHeld = 0;
        _matchEntrances = 0;
        _matchRules = 0;
        _injuryRisk = 1;
        _contentRisk = 1;
        _hasNameValue = false;
        _defaultMatch = false;
        _basicMatch = true;
        _nonWrestlingTime = "2";
        _minimumTime = "6";
        _maximumTime = "30";
        SetAllEquipment(false);
        ApplyStandardVictory();
        _isDirty = false;
        NotifyAll();
        _isLoading = false;
    }

    private void NotifyAll()
    {
        OnPropertyChanged(nameof(IsExistingRecord));
        OnPropertyChanged(nameof(ScreenSubtitle));
        OnPropertyChanged(nameof(RecordName));
        OnPropertyChanged(nameof(MatchName));
        OnPropertyChanged(nameof(Description));
        OnPropertyChanged(nameof(MatchType));
        OnPropertyChanged(nameof(MatchPrestige));
        OnPropertyChanged(nameof(MinCompanySize));
        OnPropertyChanged(nameof(MatchHeld));
        OnPropertyChanged(nameof(MatchEntrances));
        OnPropertyChanged(nameof(MatchRules));
        OnPropertyChanged(nameof(InjuryRisk));
        OnPropertyChanged(nameof(ContentRisk));
        OnPropertyChanged(nameof(HasNameValue));
        OnPropertyChanged(nameof(DefaultMatch));
        OnPropertyChanged(nameof(BasicMatch));
        OnPropertyChanged(nameof(NonWrestlingTime));
        OnPropertyChanged(nameof(MinimumTime));
        OnPropertyChanged(nameof(MaximumTime));
        NotifyEquipment();
        NotifyVictory();
    }

    private void NotifyEquipment()
    {
        OnPropertyChanged(nameof(SteelCage)); OnPropertyChanged(nameof(SteelCell)); OnPropertyChanged(nameof(SteelChamber));
        OnPropertyChanged(nameof(Tables)); OnPropertyChanged(nameof(Ladders)); OnPropertyChanged(nameof(OverheadWires));
        OnPropertyChanged(nameof(Pole)); OnPropertyChanged(nameof(BarbedWire)); OnPropertyChanged(nameof(Scaffold));
        OnPropertyChanged(nameof(Fire)); OnPropertyChanged(nameof(TrappingItem)); OnPropertyChanged(nameof(LightTubes));
        OnPropertyChanged(nameof(BedOfNails)); OnPropertyChanged(nameof(Thumbtacks)); OnPropertyChanged(nameof(BarbedWireCage));
        OnPropertyChanged(nameof(BarbedWireBoards)); OnPropertyChanged(nameof(Weapons)); OnPropertyChanged(nameof(Glass));
        OnPropertyChanged(nameof(Explosives)); OnPropertyChanged(nameof(StrapChain)); OnPropertyChanged(nameof(DoubleRing));
        OnPropertyChanged(nameof(TripleRing)); OnPropertyChanged(nameof(SteelChain)); OnPropertyChanged(nameof(ElectrifiedCage));
        OnPropertyChanged(nameof(NoRopes)); OnPropertyChanged(nameof(WeaponsCage)); OnPropertyChanged(nameof(SharkCage));
        OnPropertyChanged(nameof(Lumberjacks)); OnPropertyChanged(nameof(EquipmentCountText));
    }

    private void NotifyVictory()
    {
        OnPropertyChanged(nameof(Pinfall)); OnPropertyChanged(nameof(Submission)); OnPropertyChanged(nameof(CountOut));
        OnPropertyChanged(nameof(Disqualification)); OnPropertyChanged(nameof(TimeLimit)); OnPropertyChanged(nameof(Stoppage));
        OnPropertyChanged(nameof(TableBreak)); OnPropertyChanged(nameof(ItemRetrieval)); OnPropertyChanged(nameof(CageEscape));
        OnPropertyChanged(nameof(ThrowFromRing)); OnPropertyChanged(nameof(FirstBlood)); OnPropertyChanged(nameof(TrapWithinItem));
        OnPropertyChanged(nameof(Strip)); OnPropertyChanged(nameof(TenCount)); OnPropertyChanged(nameof(TenCountFollowingPinfall));
        OnPropertyChanged(nameof(ThrowFromScaffold)); OnPropertyChanged(nameof(KnockOut)); OnPropertyChanged(nameof(SetOnFire));
        OnPropertyChanged(nameof(TouchEachCorner)); OnPropertyChanged(nameof(Surrender)); OnPropertyChanged(nameof(JudgesDecision));
        OnPropertyChanged(nameof(CrossFinishLine)); OnPropertyChanged(nameof(VictoryCountText));
    }

    private void MarkDirty() { if (!_isLoading) _isDirty = true; }

    private static int ParseInt(string raw, int fallback) =>
        int.TryParse((raw ?? "").Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var v) ? v : fallback;

    private static int NextUid(OleDbConnection conn)
    {
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT MAX([UID]) FROM [tblMatchType]";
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