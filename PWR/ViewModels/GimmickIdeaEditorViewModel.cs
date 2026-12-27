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

public sealed class GimmickSkillRangeRow : ViewModelBase
{
    private readonly Action _onChanged;
    private string _minValue;
    private string _maxValue;

    public string SkillLabel { get; }
    public string Category { get; }
    public string MinColumn { get; }
    public string MaxColumn { get; }

    public string MinValue
    {
        get => _minValue;
        set
        {
            if (Set(ref _minValue, value ?? "0"))
            {
                OnPropertyChanged(nameof(IsRestricted));
                _onChanged();
            }
        }
    }

    public string MaxValue
    {
        get => _maxValue;
        set
        {
            if (Set(ref _maxValue, value ?? "100"))
            {
                OnPropertyChanged(nameof(IsRestricted));
                _onChanged();
            }
        }
    }

    public bool IsRestricted => ParseByte(_minValue, 0) > 0 || ParseByte(_maxValue, 100) < 100;

    public GimmickSkillRangeRow(string skillLabel, string category, string minColumn, string maxColumn, Action onChanged, byte min = 0, byte max = 100)
    {
        SkillLabel = skillLabel;
        Category = category;
        MinColumn = minColumn;
        MaxColumn = maxColumn;
        _onChanged = onChanged;
        _minValue = min.ToString(CultureInfo.InvariantCulture);
        _maxValue = max.ToString(CultureInfo.InvariantCulture);
    }

    public byte GetMinByte() => ParseByte(_minValue, 0);
    public byte GetMaxByte() => ParseByte(_maxValue, 100);

    public void SetRaw(byte min, byte max)
    {
        _minValue = Math.Clamp((int)min, 0, 100).ToString(CultureInfo.InvariantCulture);
        _maxValue = Math.Clamp((int)max, 0, 100).ToString(CultureInfo.InvariantCulture);
        OnPropertyChanged(nameof(MinValue));
        OnPropertyChanged(nameof(MaxValue));
        OnPropertyChanged(nameof(IsRestricted));
    }

    private static byte ParseByte(string? text, byte fallback)
    {
        if (int.TryParse(text?.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var v))
            return (byte)Math.Clamp(v, 0, 100);
        return fallback;
    }
}

/// <summary>
/// Solo Database Editor ViewModel for Gimmick Ideas (tblGimmick) on Generic_Screen #4.
/// Covers all 67 columns of tblGimmick (identity, alignment, eligibility, and 28 Min/Max skill ranges).
/// </summary>
public sealed class GimmickIdeaEditorViewModel : ViewModelBase
{
    public static readonly IReadOnlyList<WorkerOption> DefaultGenderOptions =
    [
        new(0, "Any Gender"),
        new(1, "Male Only"),
        new(2, "Female Only")
    ];

    public static readonly IReadOnlyList<string> SkillCategories =
    [
        "All",
        "In-Ring",
        "Physical",
        "Entertainment",
        "Broadcast",
        "Experience"
    ];

    private static readonly (string Label, string Category, string MinCol, string MaxCol)[] SkillDefs =
    [
        ("Brawling", "In-Ring", "MinBrawling", "MaxBrawling"),
        ("Puroresu", "In-Ring", "MinPuroresu", "MaxPuroresu"),
        ("Hardcore", "In-Ring", "MinHardcore", "MaxHardcore"),
        ("Technical", "In-Ring", "MinTechnical", "MaxTechnical"),
        ("Aerial", "In-Ring", "MinAerial", "MaxAerial"),
        ("Flashiness", "In-Ring", "MinFlashiness", "MaxFlashiness"),
        ("Basics", "In-Ring", "MinBasics", "MaxBasics"),
        ("Psychology", "In-Ring", "MinPsychology", "MaxPsychology"),
        ("Safety", "In-Ring", "MinSafety", "MaxSafety"),
        ("Consistency", "In-Ring", "MinConsistency", "MaxConsistency"),
        ("Selling", "In-Ring", "MinSelling", "MaxSelling"),
        ("Stamina", "Physical", "MinStamina", "MaxStamina"),
        ("Athleticism", "Physical", "MinAthleticism", "MaxAthleticism"),
        ("Power", "Physical", "MinPower", "MaxPower"),
        ("Toughness", "Physical", "MinToughness", "MaxToughness"),
        ("Resilience", "Physical", "MinResilience", "MaxResilience"),
        ("Charisma", "Entertainment", "MinCharisma", "MaxCharisma"),
        ("Microphone", "Entertainment", "MinMicrophone", "MaxMicrophone"),
        ("Acting", "Entertainment", "MinActing", "MaxActing"),
        ("Star Quality", "Entertainment", "MinStarQuality", "MaxStarQuality"),
        ("Sex Appeal", "Entertainment", "MinSexAppeal", "MaxSexAppeal"),
        ("Menace", "Entertainment", "MinMenace", "MaxMenace"),
        ("Announcing", "Broadcast", "MinAnnouncing", "MaxAnnouncing"),
        ("Color Commentary", "Broadcast", "MinColorCommentary", "MaxColorCommentary"),
        ("Refereeing", "Broadcast", "MinRefereeing", "MaxRefereeing"),
        ("Experience", "Experience", "MinExperience", "MaxExperience"),
        ("Reputation", "Experience", "MinReputation", "MaxReputation"),
        ("Respect", "Experience", "MinRespect", "MaxRespect")
    ];

    private readonly string _databasePath;
    private readonly Action _back;
    private readonly List<GimmickSkillRangeRow> _allSkillRanges = [];

    private int? _uid;
    private string _name = "";
    private string _profile = "";
    private bool _faceGimmick = true;
    private bool _heelGimmick = true;
    private int _gimmickBasis;
    private string _minimumAge = "0";
    private string _maximumAge = "99";
    private string _minimumWeight = "0";
    private string _maximumWeight = "600";
    private int _gender;
    private string _selectedCategory = "All";

    private bool _isDirty;
    private bool _isLoading;
    private string _status = "";

    public IReadOnlyList<WorkerOption> GimmickBasisOptions => WorkerContractPresentation.GimmickBasisOptions;
    public IReadOnlyList<WorkerOption> GenderOptions => DefaultGenderOptions;
    public IReadOnlyList<string> CategoryFilters => SkillCategories;
    public ObservableCollection<GimmickSkillRangeRow> FilteredSkillRanges { get; } = [];

    public bool IsExistingRecord => _uid.HasValue;
    public string ScreenSubtitle => IsExistingRecord ? $"EDITING GIMMICK #{_uid}" : "NEW GIMMICK IDEA";

    public string Name { get => _name; set { if (Set(ref _name, value ?? "")) MarkDirty(); } }
    public string Profile { get => _profile; set { if (Set(ref _profile, value ?? "")) MarkDirty(); } }
    public bool FaceGimmick { get => _faceGimmick; set { if (Set(ref _faceGimmick, value)) MarkDirty(); } }
    public bool HeelGimmick { get => _heelGimmick; set { if (Set(ref _heelGimmick, value)) MarkDirty(); } }
    public int GimmickBasis { get => _gimmickBasis; set { if (Set(ref _gimmickBasis, value)) MarkDirty(); } }
    public string MinimumAge { get => _minimumAge; set { if (Set(ref _minimumAge, value ?? "0")) MarkDirty(); } }
    public string MaximumAge { get => _maximumAge; set { if (Set(ref _maximumAge, value ?? "99")) MarkDirty(); } }
    public string MinimumWeight { get => _minimumWeight; set { if (Set(ref _minimumWeight, value ?? "0")) MarkDirty(); } }
    public string MaximumWeight { get => _maximumWeight; set { if (Set(ref _maximumWeight, value ?? "600")) MarkDirty(); } }
    public int Gender { get => _gender; set { if (Set(ref _gender, value)) MarkDirty(); } }

    public string SelectedCategory
    {
        get => _selectedCategory;
        set
        {
            if (Set(ref _selectedCategory, value ?? "All"))
                RebuildFilteredSkillRanges();
        }
    }

    public string ActiveRequirementsText
    {
        get
        {
            var count = _allSkillRanges.Count(r => r.IsRestricted);
            return count == 0 ? "No Skill Restrictions" : $"{count} Active Rule{(count == 1 ? "" : "s")}";
        }
    }

    public string Status { get => _status; private set => Set(ref _status, value); }

    public ICommand ResetSkillRangesCommand { get; }
    public ICommand SaveCommand { get; }
    public ICommand SaveAndContinueCommand { get; }
    public ICommand DeleteCommand { get; }
    public ICommand BackCommand { get; }

    public GimmickIdeaEditorViewModel(string databasePath, object? recordKey, Action back)
    {
        _databasePath = AccessDatabaseService.ValidateMdbPath(databasePath);
        _back = back;

        foreach (var def in SkillDefs)
            _allSkillRanges.Add(new GimmickSkillRangeRow(def.Label, def.Category, def.MinCol, def.MaxCol, OnSkillRangeChanged));

        RebuildFilteredSkillRanges();

        ResetSkillRangesCommand = new RelayCommand(ResetSkillRanges);
        SaveCommand = new RelayCommand(() => SaveRecord(closeAfterSave: true));
        SaveAndContinueCommand = new RelayCommand(() => SaveRecord(closeAfterSave: false));
        DeleteCommand = new RelayCommand(DeleteRecord);
        BackCommand = new RelayCommand(CloseWithPrompt);

        if (recordKey is not null && int.TryParse(Convert.ToString(recordKey, CultureInfo.InvariantCulture), NumberStyles.Integer, CultureInfo.InvariantCulture, out var uid) && uid > 0)
            LoadRecord(uid);
        else
            Status = "Creating a new Gimmick Idea.";
    }

    private void OnSkillRangeChanged()
    {
        OnPropertyChanged(nameof(ActiveRequirementsText));
        MarkDirty();
    }

    private void RebuildFilteredSkillRanges()
    {
        FilteredSkillRanges.Clear();
        foreach (var row in _allSkillRanges)
        {
            if (_selectedCategory == "All" || row.Category.Equals(_selectedCategory, StringComparison.OrdinalIgnoreCase))
                FilteredSkillRanges.Add(row);
        }
    }

    private void ResetSkillRanges()
    {
        foreach (var row in _allSkillRanges)
            row.SetRaw(0, 100);
        OnPropertyChanged(nameof(ActiveRequirementsText));
        MarkDirty();
        Status = "Reset all 28 skill ranges to 0–100.";
    }

    private void LoadRecord(int uid)
    {
        _isLoading = true;
        try
        {
            using var conn = OpenConnection(readOnly: true);
            using var cmd = conn.CreateCommand();
            var skillCols = string.Join(", ", _allSkillRanges.SelectMany(r => new[] { $"[{r.MinColumn}]", $"[{r.MaxColumn}]" }));
            cmd.CommandText = $"""
                SELECT [UID], [Name], [Profile], [FaceGimmick], [HeelGimmick], [GimmickBasis],
                       [MinimumAge], [MaximumAge], [MinimumWeight], [MaximumWeight], [Gender],
                       {skillCols}
                FROM [tblGimmick]
                WHERE [UID] = ?
                """;
            cmd.Parameters.Add("@p1", OleDbType.Integer).Value = uid;

            using var r = cmd.ExecuteReader();
            if (!r.Read())
            {
                Status = $"Gimmick Idea #{uid} was not found.";
                return;
            }

            static int ReadInt(OleDbDataReader rd, int i, int def = 0) => rd.IsDBNull(i) ? def : Convert.ToInt32(rd.GetValue(i), CultureInfo.InvariantCulture);
            static bool ReadBool(OleDbDataReader rd, int i) => !rd.IsDBNull(i) && Convert.ToBoolean(rd.GetValue(i), CultureInfo.InvariantCulture);
            static string ReadStr(OleDbDataReader rd, int i) => rd.IsDBNull(i) ? "" : Convert.ToString(rd.GetValue(i), CultureInfo.InvariantCulture) ?? "";

            _uid = uid;
            _name = ReadStr(r, 1);
            _profile = ReadStr(r, 2);
            _faceGimmick = ReadBool(r, 3);
            _heelGimmick = ReadBool(r, 4);
            _gimmickBasis = ReadInt(r, 5);
            _minimumAge = ReadInt(r, 6).ToString(CultureInfo.InvariantCulture);
            _maximumAge = ReadInt(r, 7, 99).ToString(CultureInfo.InvariantCulture);
            _minimumWeight = ReadInt(r, 8).ToString(CultureInfo.InvariantCulture);
            _maximumWeight = ReadInt(r, 9, 600).ToString(CultureInfo.InvariantCulture);
            _gender = ReadInt(r, 10);

            var colIdx = 11;
            foreach (var row in _allSkillRanges)
            {
                var minVal = (byte)Math.Clamp(ReadInt(r, colIdx++, 0), 0, 100);
                var maxVal = (byte)Math.Clamp(ReadInt(r, colIdx++, 100), 0, 100);
                row.SetRaw(minVal, maxVal);
            }

            _isDirty = false;
            NotifyAll();
            Status = $"Loaded Gimmick Idea #{uid}.";
        }
        catch (Exception ex)
        {
            Status = "Failed to load Gimmick Idea: " + ex.Message;
            PwrMessageBox.ShowError("Unable to load Gimmick Idea.\n\n" + ex.Message, "Gimmick Ideas");
        }
        finally
        {
            _isLoading = false;
        }
    }

    private void SaveRecord(bool closeAfterSave)
    {
        var name = _name.Trim();
        if (string.IsNullOrWhiteSpace(name))
        {
            PwrMessageBox.ShowWarning("Enter a Gimmick Name before saving.", "Gimmick Ideas");
            return;
        }

        if (!_faceGimmick && !_heelGimmick)
        {
            PwrMessageBox.ShowWarning("Select at least one alignment (Face or Heel) before saving.", "Gimmick Ideas");
            return;
        }

        var minAge = (byte)Math.Clamp(ParseInt(_minimumAge, 0), 0, 99);
        var maxAge = (byte)Math.Clamp(ParseInt(_maximumAge, 99), 0, 99);
        if (maxAge > 0 && maxAge < minAge)
        {
            PwrMessageBox.ShowWarning("Maximum Age cannot be less than Minimum Age.", "Gimmick Ideas");
            return;
        }

        var minWt = (short)Math.Clamp(ParseInt(_minimumWeight, 0), 0, 1000);
        var maxWt = (short)Math.Clamp(ParseInt(_maximumWeight, 600), 0, 1000);
        if (maxWt > 0 && maxWt < minWt)
        {
            PwrMessageBox.ShowWarning("Maximum Weight cannot be less than Minimum Weight.", "Gimmick Ideas");
            return;
        }

        try
        {
            using var conn = OpenConnection(readOnly: false);
            if (_uid.HasValue)
            {
                using var cmd = conn.CreateCommand();
                var skillSets = string.Join(", ", _allSkillRanges.SelectMany(r => new[] { $"[{r.MinColumn}] = ?", $"[{r.MaxColumn}] = ?" }));
                cmd.CommandText = $"""
                    UPDATE [tblGimmick] SET
                        [Name] = ?, [Profile] = ?, [FaceGimmick] = ?, [HeelGimmick] = ?, [GimmickBasis] = ?,
                        [MinimumAge] = ?, [MaximumAge] = ?, [MinimumWeight] = ?, [MaximumWeight] = ?, [Gender] = ?,
                        {skillSets}
                    WHERE [UID] = ?
                    """;
                AddPayloadParameters(cmd, name, minAge, maxAge, minWt, maxWt);
                cmd.Parameters.Add("@uid", OleDbType.Integer).Value = _uid.Value;
                cmd.ExecuteNonQuery();
            }
            else
            {
                var nextUid = NextTableUid(conn);
                using var cmd = conn.CreateCommand();
                var skillCols = string.Join(", ", _allSkillRanges.SelectMany(r => new[] { $"[{r.MinColumn}]", $"[{r.MaxColumn}]" }));
                var placeholders = string.Join(", ", Enumerable.Repeat("?", 11 + _allSkillRanges.Count * 2));
                cmd.CommandText = $"""
                    INSERT INTO [tblGimmick] (
                        [UID], [Name], [Profile], [FaceGimmick], [HeelGimmick], [GimmickBasis],
                        [MinimumAge], [MaximumAge], [MinimumWeight], [MaximumWeight], [Gender],
                        {skillCols}
                    ) VALUES ({placeholders})
                    """;
                cmd.Parameters.Add("@uid", OleDbType.Integer).Value = nextUid;
                AddPayloadParameters(cmd, name, minAge, maxAge, minWt, maxWt);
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
                Status = "Saved. Ready to add another Gimmick Idea.";
            }
        }
        catch (Exception ex)
        {
            Status = "Save failed: " + ex.Message;
            PwrMessageBox.ShowError("Unable to save Gimmick Idea.\n\n" + ex.Message, "Gimmick Ideas");
        }
    }

    private void AddPayloadParameters(OleDbCommand cmd, string name, byte minAge, byte maxAge, short minWt, short maxWt)
    {
        cmd.Parameters.Add("@p1", OleDbType.VarWChar).Value = name;
        cmd.Parameters.Add("@p2", OleDbType.LongVarWChar).Value = _profile.Trim();
        cmd.Parameters.Add("@p3", OleDbType.Boolean).Value = _faceGimmick;
        cmd.Parameters.Add("@p4", OleDbType.Boolean).Value = _heelGimmick;
        cmd.Parameters.Add("@p5", OleDbType.UnsignedTinyInt).Value = (byte)Math.Clamp(_gimmickBasis, 0, 255);
        cmd.Parameters.Add("@p6", OleDbType.UnsignedTinyInt).Value = minAge;
        cmd.Parameters.Add("@p7", OleDbType.UnsignedTinyInt).Value = maxAge;
        cmd.Parameters.Add("@p8", OleDbType.SmallInt).Value = minWt;
        cmd.Parameters.Add("@p9", OleDbType.SmallInt).Value = maxWt;
        cmd.Parameters.Add("@p10", OleDbType.UnsignedTinyInt).Value = (byte)Math.Clamp(_gender, 0, 255);

        var idx = 11;
        foreach (var row in _allSkillRanges)
        {
            var minVal = row.GetMinByte();
            var maxVal = row.GetMaxByte();
            if (maxVal < minVal) maxVal = minVal;
            cmd.Parameters.Add($"@p{idx++}", OleDbType.UnsignedTinyInt).Value = minVal;
            cmd.Parameters.Add($"@p{idx++}", OleDbType.UnsignedTinyInt).Value = maxVal;
        }
    }

    private void DeleteRecord()
    {
        if (!_uid.HasValue) return;
        if (!PwrMessageBox.Confirm($"Delete Gimmick Idea '{_name}' permanently?", "Delete Gimmick Idea"))
            return;

        try
        {
            using var conn = OpenConnection(readOnly: false);
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "DELETE FROM [tblGimmick] WHERE [UID] = ?";
            cmd.Parameters.Add("@p1", OleDbType.Integer).Value = _uid.Value;
            cmd.ExecuteNonQuery();
            _isDirty = false;
            _back();
        }
        catch (Exception ex)
        {
            Status = "Delete failed: " + ex.Message;
            PwrMessageBox.ShowError("Unable to delete Gimmick Idea.\n\n" + ex.Message, "Gimmick Ideas");
        }
    }

    private void ResetForNew()
    {
        _isLoading = true;
        try
        {
            _uid = null;
            _name = "";
            _profile = "";
            _faceGimmick = true;
            _heelGimmick = true;
            _gimmickBasis = 0;
            _minimumAge = "0";
            _maximumAge = "99";
            _minimumWeight = "0";
            _maximumWeight = "600";
            _gender = 0;
            foreach (var row in _allSkillRanges)
                row.SetRaw(0, 100);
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
        if (_isDirty && !PwrMessageBox.Confirm("Discard unsaved Gimmick Idea changes and return to the Database Editor?", "Unsaved Changes"))
            return;
        _back();
    }

    private void MarkDirty() { if (!_isLoading) _isDirty = true; }

    private void NotifyAll()
    {
        OnPropertyChanged(nameof(IsExistingRecord));
        OnPropertyChanged(nameof(ScreenSubtitle));
        OnPropertyChanged(nameof(Name));
        OnPropertyChanged(nameof(Profile));
        OnPropertyChanged(nameof(FaceGimmick));
        OnPropertyChanged(nameof(HeelGimmick));
        OnPropertyChanged(nameof(GimmickBasis));
        OnPropertyChanged(nameof(MinimumAge));
        OnPropertyChanged(nameof(MaximumAge));
        OnPropertyChanged(nameof(MinimumWeight));
        OnPropertyChanged(nameof(MaximumWeight));
        OnPropertyChanged(nameof(Gender));
        OnPropertyChanged(nameof(ActiveRequirementsText));
    }

    private static int ParseInt(string? text, int fallback) =>
        int.TryParse(text?.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var v) ? v : fallback;

    private static int NextTableUid(OleDbConnection conn)
    {
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT MAX([UID]) FROM [tblGimmick]";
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