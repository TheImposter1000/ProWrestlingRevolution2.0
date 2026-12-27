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
/// Solo Database Editor ViewModel for Injuries (tblInjury) on Generic_Screen #4.
/// Covers all 23 columns of tblInjury.
/// </summary>
public sealed class InjuryEditorViewModel : ViewModelBase
{
    public static readonly IReadOnlyList<WorkerOption> DefaultCategoryOptions =
    [
        new(0, "Head / Neck"),
        new(1, "Upper Body / Torso"),
        new(2, "Arm / Shoulder / Hand"),
        new(3, "Leg / Knee / Ankle"),
        new(4, "Back / Spine"),
        new(5, "Internal / Illness"),
        new(6, "General / Full Body")
    ];

    public static readonly IReadOnlyList<WorkerOption> DefaultTypeOptions =
    [
        new(0, "Muscle / Strain"),
        new(1, "Joint / Ligament"),
        new(2, "Bone / Fracture"),
        new(3, "Concussion / Nerve"),
        new(4, "Laceration / Bruise"),
        new(5, "Illness / Condition")
    ];

    public static readonly IReadOnlyList<WorkerOption> DefaultLevelOptions =
    [
        new(0, "Workable (No Time Off)"),
        new(1, "Workable (Reduced)"),
        new(2, "Out of Action"),
        new(3, "Forced Retirement")
    ];

    public static readonly IReadOnlyList<WorkerOption> DefaultCanOccurOptions =
    [
        new(0, "In-Ring & Outside"),
        new(1, "In-Ring Only"),
        new(2, "Outside Ring Only"),
        new(3, "Freak / Non-Wrestling"),
        new(4, "High-Risk / Hardcore")
    ];

    public static readonly IReadOnlyList<WorkerOption> DefaultSeverityOptions =
    [
        new(0, "Minor"),
        new(1, "Medium"),
        new(2, "Major"),
        new(3, "Career Threatening"),
        new(4, "Career Ending")
    ];

    public static readonly IReadOnlyList<WorkerOption> DefaultEffectOnMatchOptions =
    [
        new(0, "None"),
        new(1, "Slight Penalty"),
        new(2, "Moderate Penalty"),
        new(3, "Severe Penalty"),
        new(4, "Immediate Stoppage")
    ];

    public static readonly IReadOnlyList<WorkerOption> DefaultFrequencyOptions =
    [
        new(0, "Very Rare"),
        new(1, "Rare"),
        new(2, "Uncommon"),
        new(3, "Common"),
        new(4, "Very Common")
    ];

    public static readonly IReadOnlyList<WorkerOption> DefaultRecoveryTimeOptions =
    [
        new(0, "Days (1–7d)"),
        new(1, "Weeks (2–6w)"),
        new(2, "Months (2–5m)"),
        new(3, "Long Term (6–12m)"),
        new(4, "Extended (1–2y)"),
        new(5, "Permanent")
    ];

    public static readonly IReadOnlyList<WorkerOption> DefaultSurgeryOptions =
    [
        new(0, "Not Required"),
        new(1, "Optional"),
        new(2, "Recommended"),
        new(3, "Required")
    ];

    public static readonly IReadOnlyList<WorkerOption> DefaultAffectsOptions =
    [
        new(0, "All Workers"),
        new(1, "Male Only"),
        new(2, "Female Only"),
        new(3, "Heavyweights"),
        new(4, "High Flyers")
    ];

    private readonly string _databasePath;
    private readonly Action _back;

    private int? _uid;
    private string _injuryName = "";
    private int _injuryCategory;
    private int _injuryType;
    private int _injuryLevel = 2;
    private int _injuryCanOccur;
    private int _injurySeverity = 1;
    private int _effectOnMatch = 1;
    private int _injuryFrequency = 2;
    private int _recoveryTime = 1;
    private int _surgery;
    private int _affects;
    private bool _singleUse;
    private DateTime? _firstAppears;
    private DateTime? _ceasesAfter;

    private string _tempHeadDamage = "0";
    private string _tempBodyDamage = "0";
    private string _tempArmDamage = "0";
    private string _tempLegDamage = "0";
    private string _permHeadDamage = "0";
    private string _permBodyDamage = "0";
    private string _permArmDamage = "0";
    private string _permLegDamage = "0";

    private bool _isDirty;
    private bool _isLoading;
    private string _status = "";

    public IReadOnlyList<WorkerOption> CategoryOptions => DefaultCategoryOptions;
    public IReadOnlyList<WorkerOption> TypeOptions => DefaultTypeOptions;
    public IReadOnlyList<WorkerOption> LevelOptions => DefaultLevelOptions;
    public IReadOnlyList<WorkerOption> CanOccurOptions => DefaultCanOccurOptions;
    public IReadOnlyList<WorkerOption> SeverityOptions => DefaultSeverityOptions;
    public IReadOnlyList<WorkerOption> EffectOnMatchOptions => DefaultEffectOnMatchOptions;
    public IReadOnlyList<WorkerOption> FrequencyOptions => DefaultFrequencyOptions;
    public IReadOnlyList<WorkerOption> RecoveryTimeOptions => DefaultRecoveryTimeOptions;
    public IReadOnlyList<WorkerOption> SurgeryOptions => DefaultSurgeryOptions;
    public IReadOnlyList<WorkerOption> AffectsOptions => DefaultAffectsOptions;

    public bool IsExistingRecord => _uid.HasValue;
    public string ScreenSubtitle => IsExistingRecord ? $"EDITING INJURY #{_uid}" : "NEW INJURY";
    public string SeverityBadge => (SeverityOptions.FirstOrDefault(x => x.Code == _injurySeverity)?.Label ?? "Medium").ToUpperInvariant();

    public string InjuryName { get => _injuryName; set { if (Set(ref _injuryName, value ?? "")) { OnPropertyChanged(nameof(SummaryText)); MarkDirty(); } } }
    public int InjuryCategory { get => _injuryCategory; set { if (Set(ref _injuryCategory, value)) { OnPropertyChanged(nameof(SummaryText)); MarkDirty(); } } }
    public int InjuryType { get => _injuryType; set { if (Set(ref _injuryType, value)) { OnPropertyChanged(nameof(SummaryText)); MarkDirty(); } } }
    public int InjuryLevel { get => _injuryLevel; set { if (Set(ref _injuryLevel, value)) { OnPropertyChanged(nameof(SummaryText)); MarkDirty(); } } }
    public int InjuryCanOccur { get => _injuryCanOccur; set { if (Set(ref _injuryCanOccur, value)) MarkDirty(); } }
    public int InjurySeverity { get => _injurySeverity; set { if (Set(ref _injurySeverity, value)) { OnPropertyChanged(nameof(SeverityBadge)); OnPropertyChanged(nameof(SummaryText)); MarkDirty(); } } }
    public int EffectOnMatch { get => _effectOnMatch; set { if (Set(ref _effectOnMatch, value)) MarkDirty(); } }
    public int InjuryFrequency { get => _injuryFrequency; set { if (Set(ref _injuryFrequency, value)) MarkDirty(); } }
    public int RecoveryTime { get => _recoveryTime; set { if (Set(ref _recoveryTime, value)) { OnPropertyChanged(nameof(SummaryText)); MarkDirty(); } } }
    public int Surgery { get => _surgery; set { if (Set(ref _surgery, value)) { OnPropertyChanged(nameof(SummaryText)); MarkDirty(); } } }
    public int Affects { get => _affects; set { if (Set(ref _affects, value)) MarkDirty(); } }
    public bool SingleUse { get => _singleUse; set { if (Set(ref _singleUse, value)) MarkDirty(); } }
    public DateTime? FirstAppears { get => _firstAppears; set { if (Set(ref _firstAppears, value)) MarkDirty(); } }
    public DateTime? CeasesAfter { get => _ceasesAfter; set { if (Set(ref _ceasesAfter, value)) MarkDirty(); } }

    public string TempHeadDamage { get => _tempHeadDamage; set { if (Set(ref _tempHeadDamage, value ?? "")) { OnPropertyChanged(nameof(SummaryText)); MarkDirty(); } } }
    public string TempBodyDamage { get => _tempBodyDamage; set { if (Set(ref _tempBodyDamage, value ?? "")) { OnPropertyChanged(nameof(SummaryText)); MarkDirty(); } } }
    public string TempArmDamage { get => _tempArmDamage; set { if (Set(ref _tempArmDamage, value ?? "")) { OnPropertyChanged(nameof(SummaryText)); MarkDirty(); } } }
    public string TempLegDamage { get => _tempLegDamage; set { if (Set(ref _tempLegDamage, value ?? "")) { OnPropertyChanged(nameof(SummaryText)); MarkDirty(); } } }

    public string PermHeadDamage { get => _permHeadDamage; set { if (Set(ref _permHeadDamage, value ?? "")) { OnPropertyChanged(nameof(SummaryText)); MarkDirty(); } } }
    public string PermBodyDamage { get => _permBodyDamage; set { if (Set(ref _permBodyDamage, value ?? "")) { OnPropertyChanged(nameof(SummaryText)); MarkDirty(); } } }
    public string PermArmDamage { get => _permArmDamage; set { if (Set(ref _permArmDamage, value ?? "")) { OnPropertyChanged(nameof(SummaryText)); MarkDirty(); } } }
    public string PermLegDamage { get => _permLegDamage; set { if (Set(ref _permLegDamage, value ?? "")) { OnPropertyChanged(nameof(SummaryText)); MarkDirty(); } } }

    public string SummaryText
    {
        get
        {
            var title = string.IsNullOrWhiteSpace(_injuryName) ? "(Unnamed Injury)" : _injuryName.Trim();
            var cat = CategoryOptions.FirstOrDefault(x => x.Code == _injuryCategory)?.Label ?? "Head / Neck";
            var sev = SeverityOptions.FirstOrDefault(x => x.Code == _injurySeverity)?.Label ?? "Medium";
            var rec = RecoveryTimeOptions.FirstOrDefault(x => x.Code == _recoveryTime)?.Label ?? "Weeks";
            var surg = SurgeryOptions.FirstOrDefault(x => x.Code == _surgery)?.Label ?? "Not Required";
            var tempTotal = ParseByte(_tempHeadDamage) + ParseByte(_tempBodyDamage) + ParseByte(_tempArmDamage) + ParseByte(_tempLegDamage);
            var permTotal = ParseByte(_permHeadDamage) + ParseByte(_permBodyDamage) + ParseByte(_permArmDamage) + ParseByte(_permLegDamage);
            return $"{title}  •  {cat}  •  {sev}\nRecovery: {rec}  •  Surgery: {surg}  •  Temp Dmg: {tempTotal}  •  Perm Dmg: {permTotal}";
        }
    }

    public string Status { get => _status; private set => Set(ref _status, value); }

    public ICommand SaveCommand { get; }
    public ICommand SaveAndContinueCommand { get; }
    public ICommand DeleteCommand { get; }
    public ICommand BackCommand { get; }

    public InjuryEditorViewModel(string databasePath, object? recordKey, Action back)
    {
        _databasePath = AccessDatabaseService.ValidateMdbPath(databasePath);
        _back = back;

        SaveCommand = new RelayCommand(() => SaveRecord(closeAfterSave: true));
        SaveAndContinueCommand = new RelayCommand(() => SaveRecord(closeAfterSave: false));
        DeleteCommand = new RelayCommand(DeleteRecord);
        BackCommand = new RelayCommand(CloseWithPrompt);

        if (recordKey is not null && int.TryParse(Convert.ToString(recordKey, CultureInfo.InvariantCulture), NumberStyles.Integer, CultureInfo.InvariantCulture, out var uid) && uid > 0)
            LoadRecord(uid);
        else
            Status = "Creating a new Injury definition.";
    }

    private void LoadRecord(int uid)
    {
        _isLoading = true;
        try
        {
            using var conn = OpenConnection(readOnly: true);
            using var cmd = conn.CreateCommand();
            cmd.CommandText = """
                SELECT [UID], [InjuryName], [InjuryCategory], [InjuryType], [InjuryLevel],
                       [InjuryCanOccur], [InjurySeverity], [EffectOnMatch], [InjuryFrequency],
                       [RecoveryTime], [Surgery], [Affects], [SingleUse],
                       [FirstAppears], [CeasesAfter],
                       [TempHeadDamage], [TempBodyDamage], [TempArmDamage], [TempLegDamage],
                       [PermHeadDamage], [PermBodyDamage], [PermArmDamage], [PermLegDamage]
                FROM [tblInjury]
                WHERE [UID] = ?
                """;
            cmd.Parameters.Add("@p1", OleDbType.Integer).Value = uid;

            using var r = cmd.ExecuteReader();
            if (!r.Read())
            {
                Status = $"Injury #{uid} was not found.";
                return;
            }

            static int ReadInt(OleDbDataReader rd, int i) => rd.IsDBNull(i) ? 0 : Convert.ToInt32(rd.GetValue(i), CultureInfo.InvariantCulture);
            static bool ReadBool(OleDbDataReader rd, int i) => !rd.IsDBNull(i) && Convert.ToBoolean(rd.GetValue(i), CultureInfo.InvariantCulture);
            static string ReadStr(OleDbDataReader rd, int i) => rd.IsDBNull(i) ? "" : Convert.ToString(rd.GetValue(i), CultureInfo.InvariantCulture) ?? "";
            static DateTime? ReadDate(OleDbDataReader rd, int i) => rd.IsDBNull(i) ? null : Convert.ToDateTime(rd.GetValue(i), CultureInfo.InvariantCulture);

            _uid = uid;
            _injuryName = ReadStr(r, 1);
            _injuryCategory = ReadInt(r, 2);
            _injuryType = ReadInt(r, 3);
            _injuryLevel = ReadInt(r, 4);
            _injuryCanOccur = ReadInt(r, 5);
            _injurySeverity = ReadInt(r, 6);
            _effectOnMatch = ReadInt(r, 7);
            _injuryFrequency = ReadInt(r, 8);
            _recoveryTime = ReadInt(r, 9);
            _surgery = ReadInt(r, 10);
            _affects = ReadInt(r, 11);
            _singleUse = ReadBool(r, 12);
            _firstAppears = ReadDate(r, 13);
            _ceasesAfter = ReadDate(r, 14);
            _tempHeadDamage = ReadInt(r, 15).ToString(CultureInfo.InvariantCulture);
            _tempBodyDamage = ReadInt(r, 16).ToString(CultureInfo.InvariantCulture);
            _tempArmDamage = ReadInt(r, 17).ToString(CultureInfo.InvariantCulture);
            _tempLegDamage = ReadInt(r, 18).ToString(CultureInfo.InvariantCulture);
            _permHeadDamage = ReadInt(r, 19).ToString(CultureInfo.InvariantCulture);
            _permBodyDamage = ReadInt(r, 20).ToString(CultureInfo.InvariantCulture);
            _permArmDamage = ReadInt(r, 21).ToString(CultureInfo.InvariantCulture);
            _permLegDamage = ReadInt(r, 22).ToString(CultureInfo.InvariantCulture);

            _isDirty = false;
            NotifyAll();
            Status = $"Loaded Injury #{uid}.";
        }
        catch (Exception ex)
        {
            Status = "Failed to load Injury: " + ex.Message;
            PwrMessageBox.ShowError("Unable to load Injury.\n\n" + ex.Message, "Injuries");
        }
        finally
        {
            _isLoading = false;
        }
    }

    private void SaveRecord(bool closeAfterSave)
    {
        var name = _injuryName.Trim();
        if (string.IsNullOrWhiteSpace(name))
        {
            PwrMessageBox.ShowWarning("Enter an Injury Name before saving.", "Injuries");
            return;
        }

        if (_firstAppears.HasValue && _ceasesAfter.HasValue && _ceasesAfter.Value.Date < _firstAppears.Value.Date)
        {
            PwrMessageBox.ShowWarning("Ceases After date cannot be earlier than First Appears date.", "Injuries");
            return;
        }

        try
        {
            using var conn = OpenConnection(readOnly: false);
            if (_uid.HasValue)
            {
                using var cmd = conn.CreateCommand();
                cmd.CommandText = """
                    UPDATE [tblInjury] SET
                        [InjuryName] = ?, [InjuryCategory] = ?, [InjuryType] = ?, [InjuryLevel] = ?,
                        [InjuryCanOccur] = ?, [InjurySeverity] = ?, [EffectOnMatch] = ?, [InjuryFrequency] = ?,
                        [RecoveryTime] = ?, [Surgery] = ?, [Affects] = ?, [SingleUse] = ?,
                        [FirstAppears] = ?, [CeasesAfter] = ?,
                        [TempHeadDamage] = ?, [TempBodyDamage] = ?, [TempArmDamage] = ?, [TempLegDamage] = ?,
                        [PermHeadDamage] = ?, [PermBodyDamage] = ?, [PermArmDamage] = ?, [PermLegDamage] = ?
                    WHERE [UID] = ?
                    """;
                AddPayloadParameters(cmd, name);
                cmd.Parameters.Add("@uid", OleDbType.Integer).Value = _uid.Value;
                cmd.ExecuteNonQuery();
            }
            else
            {
                var nextUid = NextTableUid(conn);
                using var cmd = conn.CreateCommand();
                cmd.CommandText = """
                    INSERT INTO [tblInjury] (
                        [UID], [InjuryName], [InjuryCategory], [InjuryType], [InjuryLevel],
                        [InjuryCanOccur], [InjurySeverity], [EffectOnMatch], [InjuryFrequency],
                        [RecoveryTime], [Surgery], [Affects], [SingleUse],
                        [FirstAppears], [CeasesAfter],
                        [TempHeadDamage], [TempBodyDamage], [TempArmDamage], [TempLegDamage],
                        [PermHeadDamage], [PermBodyDamage], [PermArmDamage], [PermLegDamage]
                    ) VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?)
                    """;
                cmd.Parameters.Add("@uid", OleDbType.Integer).Value = nextUid;
                AddPayloadParameters(cmd, name);
                cmd.ExecuteNonQuery();
                _uid = nextUid;
            }

            _isDirty = false;
            if (closeAfterSave)
            {
                _back();
            }
            else
            {
                ResetForNew();
                Status = "Saved. Ready to add another Injury.";
            }
        }
        catch (Exception ex)
        {
            Status = "Save failed: " + ex.Message;
            PwrMessageBox.ShowError("Unable to save Injury.\n\n" + ex.Message, "Injuries");
        }
    }

    private void AddPayloadParameters(OleDbCommand cmd, string name)
    {
        cmd.Parameters.Add("@p1", OleDbType.VarWChar).Value = name;
        cmd.Parameters.Add("@p2", OleDbType.UnsignedTinyInt).Value = (byte)Math.Clamp(_injuryCategory, 0, 255);
        cmd.Parameters.Add("@p3", OleDbType.UnsignedTinyInt).Value = (byte)Math.Clamp(_injuryType, 0, 255);
        cmd.Parameters.Add("@p4", OleDbType.UnsignedTinyInt).Value = (byte)Math.Clamp(_injuryLevel, 0, 255);
        cmd.Parameters.Add("@p5", OleDbType.UnsignedTinyInt).Value = (byte)Math.Clamp(_injuryCanOccur, 0, 255);
        cmd.Parameters.Add("@p6", OleDbType.UnsignedTinyInt).Value = (byte)Math.Clamp(_injurySeverity, 0, 255);
        cmd.Parameters.Add("@p7", OleDbType.UnsignedTinyInt).Value = (byte)Math.Clamp(_effectOnMatch, 0, 255);
        cmd.Parameters.Add("@p8", OleDbType.UnsignedTinyInt).Value = (byte)Math.Clamp(_injuryFrequency, 0, 255);
        cmd.Parameters.Add("@p9", OleDbType.UnsignedTinyInt).Value = (byte)Math.Clamp(_recoveryTime, 0, 255);
        cmd.Parameters.Add("@p10", OleDbType.UnsignedTinyInt).Value = (byte)Math.Clamp(_surgery, 0, 255);
        cmd.Parameters.Add("@p11", OleDbType.UnsignedTinyInt).Value = (byte)Math.Clamp(_affects, 0, 255);
        cmd.Parameters.Add("@p12", OleDbType.Boolean).Value = _singleUse;
        cmd.Parameters.Add("@p13", OleDbType.Date).Value = _firstAppears.HasValue ? _firstAppears.Value.Date : DBNull.Value;
        cmd.Parameters.Add("@p14", OleDbType.Date).Value = _ceasesAfter.HasValue ? _ceasesAfter.Value.Date : DBNull.Value;
        cmd.Parameters.Add("@p15", OleDbType.UnsignedTinyInt).Value = ParseByte(_tempHeadDamage);
        cmd.Parameters.Add("@p16", OleDbType.UnsignedTinyInt).Value = ParseByte(_tempBodyDamage);
        cmd.Parameters.Add("@p17", OleDbType.UnsignedTinyInt).Value = ParseByte(_tempArmDamage);
        cmd.Parameters.Add("@p18", OleDbType.UnsignedTinyInt).Value = ParseByte(_tempLegDamage);
        cmd.Parameters.Add("@p19", OleDbType.UnsignedTinyInt).Value = ParseByte(_permHeadDamage);
        cmd.Parameters.Add("@p20", OleDbType.UnsignedTinyInt).Value = ParseByte(_permBodyDamage);
        cmd.Parameters.Add("@p21", OleDbType.UnsignedTinyInt).Value = ParseByte(_permArmDamage);
        cmd.Parameters.Add("@p22", OleDbType.UnsignedTinyInt).Value = ParseByte(_permLegDamage);
    }

    private void DeleteRecord()
    {
        if (!_uid.HasValue) return;
        if (!PwrMessageBox.Confirm($"Delete Injury '{_injuryName}' permanently?", "Delete Injury"))
            return;

        try
        {
            using var conn = OpenConnection(readOnly: false);
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "DELETE FROM [tblInjury] WHERE [UID] = ?";
            cmd.Parameters.Add("@p1", OleDbType.Integer).Value = _uid.Value;
            cmd.ExecuteNonQuery();
            _isDirty = false;
            _back();
        }
        catch (Exception ex)
        {
            Status = "Delete failed: " + ex.Message;
            PwrMessageBox.ShowError("Unable to delete Injury.\n\n" + ex.Message, "Injuries");
        }
    }

    private void ResetForNew()
    {
        _isLoading = true;
        try
        {
            _uid = null;
            _injuryName = "";
            _injuryCategory = 0;
            _injuryType = 0;
            _injuryLevel = 2;
            _injuryCanOccur = 0;
            _injurySeverity = 1;
            _effectOnMatch = 1;
            _injuryFrequency = 2;
            _recoveryTime = 1;
            _surgery = 0;
            _affects = 0;
            _singleUse = false;
            _firstAppears = null;
            _ceasesAfter = null;
            _tempHeadDamage = "0";
            _tempBodyDamage = "0";
            _tempArmDamage = "0";
            _tempLegDamage = "0";
            _permHeadDamage = "0";
            _permBodyDamage = "0";
            _permArmDamage = "0";
            _permLegDamage = "0";
            _isDirty = false;
            NotifyAll();
        }
        finally
        {
            _isLoading = false;
        }
    }

    private void CloseWithPrompt()
    {
        if (_isDirty && !PwrMessageBox.Confirm("Discard unsaved Injury changes and return to the Database Editor?", "Unsaved Changes"))
            return;
        _back();
    }

    private void MarkDirty() { if (!_isLoading) _isDirty = true; }

    private void NotifyAll()
    {
        OnPropertyChanged(nameof(IsExistingRecord));
        OnPropertyChanged(nameof(ScreenSubtitle));
        OnPropertyChanged(nameof(SeverityBadge));
        OnPropertyChanged(nameof(InjuryName));
        OnPropertyChanged(nameof(InjuryCategory));
        OnPropertyChanged(nameof(InjuryType));
        OnPropertyChanged(nameof(InjuryLevel));
        OnPropertyChanged(nameof(InjuryCanOccur));
        OnPropertyChanged(nameof(InjurySeverity));
        OnPropertyChanged(nameof(EffectOnMatch));
        OnPropertyChanged(nameof(InjuryFrequency));
        OnPropertyChanged(nameof(RecoveryTime));
        OnPropertyChanged(nameof(Surgery));
        OnPropertyChanged(nameof(Affects));
        OnPropertyChanged(nameof(SingleUse));
        OnPropertyChanged(nameof(FirstAppears));
        OnPropertyChanged(nameof(CeasesAfter));
        OnPropertyChanged(nameof(TempHeadDamage));
        OnPropertyChanged(nameof(TempBodyDamage));
        OnPropertyChanged(nameof(TempArmDamage));
        OnPropertyChanged(nameof(TempLegDamage));
        OnPropertyChanged(nameof(PermHeadDamage));
        OnPropertyChanged(nameof(PermBodyDamage));
        OnPropertyChanged(nameof(PermArmDamage));
        OnPropertyChanged(nameof(PermLegDamage));
        OnPropertyChanged(nameof(SummaryText));
    }

    private static byte ParseByte(string? text)
    {
        if (int.TryParse(text?.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var v))
            return (byte)Math.Clamp(v, 0, 100);
        return 0;
    }

    private static int NextTableUid(OleDbConnection conn)
    {
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT MAX([UID]) FROM [tblInjury]";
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