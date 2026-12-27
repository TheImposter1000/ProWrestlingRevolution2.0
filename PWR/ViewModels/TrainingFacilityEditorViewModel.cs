using System;
using System.Collections.Generic;
using System.Data.OleDb;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows.Input;
using System.Windows.Media.Imaging;
using Microsoft.Win32;
using PWR.Database;
using PWR.Editor;
using PWR.Services;
using PWR.Views;

namespace PWR.ViewModels;

/// <summary>
/// Solo Database Editor ViewModel for Training Facilities (tblTrainingFacility).
/// Maps all 36 columns onto TrainingFacility_Editor.png.
/// </summary>
public sealed class TrainingFacilityEditorViewModel : ViewModelBase
{
    public static readonly IReadOnlyList<WorkerOption> DefaultFacilityTypeOptions = DatabaseClassificationCatalog.FacilityType;

    public static readonly IReadOnlyList<WorkerOption> DefaultRatingTierOptions = DatabaseClassificationCatalog.Rating;

    public static readonly IReadOnlyList<WorkerOption> DefaultGraduatesRateOptions = DatabaseClassificationCatalog.GraduateGender;

    public static readonly IReadOnlyList<WorkerOption> DefaultAiHiringOptions = DatabaseClassificationCatalog.AiGraduateHiring;

    public static readonly IReadOnlyList<WorkerOption> DefaultGraduationTypeOptions = DatabaseClassificationCatalog.GraduationMonth;

    public static readonly IReadOnlyList<WorkerOption> DefaultTryoutDurationOptions = DatabaseClassificationCatalog.TryoutDuration;

    public static readonly IReadOnlyList<WorkerOption> DefaultClosureTypeOptions = DatabaseClassificationCatalog.ClosureType;

    private readonly string _databasePath;
    private readonly Action _back;

    private int? _uid;
    private string _name = "";
    private string _logo = "";
    private BitmapSource? _logoPreview;
    private string _profile = "";
    private int _facilityType = 1;
    private int _ownerCompanyUid;
    private int _managingCompanyUid;
    private int _location = 1;
    private int _training = 20;
    private int _facilities = 20;
    private int _graduates = 3;
    private int _aiGraduateHiring = 1;
    private int _graduation = 0;
    private int _tryoutDuration = 2;
    private bool _allowGraduations = true;
    private DateTime? _setToOpen = new DateTime(2000, 1, 1);
    private DateTime? _setToClose;
    private int _closureType = 1;
    private string _minGraduateWeight = "155";
    private string _maxGraduateWeight = "285";

    private bool _styleRegular = true;
    private bool _styleEntertainer = true;
    private bool _styleComedy;
    private bool _stylePowerhouse;
    private bool _styleImpactful;
    private bool _styleStriker;
    private bool _styleBrawler;
    private bool _styleHardcore;
    private bool _stylePsychopath;
    private bool _styleLuchador;
    private bool _styleHighFlyer;
    private bool _styleTechnician = true;
    private bool _styleTechnicianFlyer;
    private bool _styleTechnicianStriker;
    private bool _styleDaredevil;
    private bool _styleMmaCrossover;

    private bool _isDirty;
    private bool _isLoading;
    private string _status = "";

    public IReadOnlyList<WorkerOption> Companies { get; }
    public IReadOnlyList<WorkerOption> GameAreas => BroadcasterEditorViewModel.DefaultGameAreaOptions;
    public IReadOnlyList<WorkerOption> FacilityTypeOptions => DefaultFacilityTypeOptions;
    public IReadOnlyList<WorkerOption> RatingTierOptions => DefaultRatingTierOptions;
    public IReadOnlyList<WorkerOption> GraduatesRateOptions => DefaultGraduatesRateOptions;
    public IReadOnlyList<WorkerOption> AiHiringOptions => DefaultAiHiringOptions;
    public IReadOnlyList<WorkerOption> GraduationTypeOptions => DefaultGraduationTypeOptions;
    public IReadOnlyList<WorkerOption> TryoutDurationOptions => DefaultTryoutDurationOptions;
    public IReadOnlyList<WorkerOption> ClosureTypeOptions => DefaultClosureTypeOptions;

    public bool IsExistingRecord => _uid.HasValue;
    public string ScreenSubtitle => IsExistingRecord ? $"EDITING FACILITY #{_uid}" : "NEW TRAINING FACILITY";

    public string Name { get => _name; set { if (Set(ref _name, value ?? "")) { OnPropertyChanged(nameof(FacilitySummary)); MarkDirty(); } } }
    public string Logo { get => _logo; set { if (Set(ref _logo, value ?? "")) { LoadLogoPreview(); MarkDirty(); } } }
    public BitmapSource? LogoPreview { get => _logoPreview; private set => Set(ref _logoPreview, value); }
    public string Profile { get => _profile; set { if (Set(ref _profile, value ?? "")) MarkDirty(); } }
    public int FacilityType { get => _facilityType; set { if (Set(ref _facilityType, value)) { OnPropertyChanged(nameof(FacilitySummary)); MarkDirty(); } } }
    public int OwnerCompanyUid { get => _ownerCompanyUid; set { if (Set(ref _ownerCompanyUid, value)) { OnPropertyChanged(nameof(FacilitySummary)); MarkDirty(); } } }
    public int ManagingCompanyUid { get => _managingCompanyUid; set { if (Set(ref _managingCompanyUid, value)) MarkDirty(); } }
    public int Location { get => _location; set { if (Set(ref _location, value)) { OnPropertyChanged(nameof(FacilitySummary)); MarkDirty(); } } }
    public int Training { get => _training; set { if (Set(ref _training, value)) MarkDirty(); } }
    public int Facilities { get => _facilities; set { if (Set(ref _facilities, value)) MarkDirty(); } }
    public int Graduates { get => _graduates; set { if (Set(ref _graduates, value)) MarkDirty(); } }
    public int AiGraduateHiring { get => _aiGraduateHiring; set { if (Set(ref _aiGraduateHiring, value)) MarkDirty(); } }
    public int Graduation { get => _graduation; set { if (Set(ref _graduation, value)) MarkDirty(); } }
    public int TryoutDuration { get => _tryoutDuration; set { if (Set(ref _tryoutDuration, value)) MarkDirty(); } }
    public bool AllowGraduations { get => _allowGraduations; set { if (Set(ref _allowGraduations, value)) MarkDirty(); } }
    public DateTime? SetToOpen { get => _setToOpen; set { if (Set(ref _setToOpen, value)) MarkDirty(); } }
    public DateTime? SetToClose { get => _setToClose; set { if (Set(ref _setToClose, value)) MarkDirty(); } }
    public int ClosureType { get => _closureType; set { if (Set(ref _closureType, value)) MarkDirty(); } }
    public string MinGraduateWeight { get => _minGraduateWeight; set { if (Set(ref _minGraduateWeight, value ?? "")) MarkDirty(); } }
    public string MaxGraduateWeight { get => _maxGraduateWeight; set { if (Set(ref _maxGraduateWeight, value ?? "")) MarkDirty(); } }

    public bool StyleRegular { get => _styleRegular; set { if (Set(ref _styleRegular, value)) { OnPropertyChanged(nameof(ActiveStylesCountText)); MarkDirty(); } } }
    public bool StyleEntertainer { get => _styleEntertainer; set { if (Set(ref _styleEntertainer, value)) { OnPropertyChanged(nameof(ActiveStylesCountText)); MarkDirty(); } } }
    public bool StyleComedy { get => _styleComedy; set { if (Set(ref _styleComedy, value)) { OnPropertyChanged(nameof(ActiveStylesCountText)); MarkDirty(); } } }
    public bool StylePowerhouse { get => _stylePowerhouse; set { if (Set(ref _stylePowerhouse, value)) { OnPropertyChanged(nameof(ActiveStylesCountText)); MarkDirty(); } } }
    public bool StyleImpactful { get => _styleImpactful; set { if (Set(ref _styleImpactful, value)) { OnPropertyChanged(nameof(ActiveStylesCountText)); MarkDirty(); } } }
    public bool StyleStriker { get => _styleStriker; set { if (Set(ref _styleStriker, value)) { OnPropertyChanged(nameof(ActiveStylesCountText)); MarkDirty(); } } }
    public bool StyleBrawler { get => _styleBrawler; set { if (Set(ref _styleBrawler, value)) { OnPropertyChanged(nameof(ActiveStylesCountText)); MarkDirty(); } } }
    public bool StyleHardcore { get => _styleHardcore; set { if (Set(ref _styleHardcore, value)) { OnPropertyChanged(nameof(ActiveStylesCountText)); MarkDirty(); } } }
    public bool StylePsychopath { get => _stylePsychopath; set { if (Set(ref _stylePsychopath, value)) { OnPropertyChanged(nameof(ActiveStylesCountText)); MarkDirty(); } } }
    public bool StyleLuchador { get => _styleLuchador; set { if (Set(ref _styleLuchador, value)) { OnPropertyChanged(nameof(ActiveStylesCountText)); MarkDirty(); } } }
    public bool StyleHighFlyer { get => _styleHighFlyer; set { if (Set(ref _styleHighFlyer, value)) { OnPropertyChanged(nameof(ActiveStylesCountText)); MarkDirty(); } } }
    public bool StyleTechnician { get => _styleTechnician; set { if (Set(ref _styleTechnician, value)) { OnPropertyChanged(nameof(ActiveStylesCountText)); MarkDirty(); } } }
    public bool StyleTechnicianFlyer { get => _styleTechnicianFlyer; set { if (Set(ref _styleTechnicianFlyer, value)) { OnPropertyChanged(nameof(ActiveStylesCountText)); MarkDirty(); } } }
    public bool StyleTechnicianStriker { get => _styleTechnicianStriker; set { if (Set(ref _styleTechnicianStriker, value)) { OnPropertyChanged(nameof(ActiveStylesCountText)); MarkDirty(); } } }
    public bool StyleDaredevil { get => _styleDaredevil; set { if (Set(ref _styleDaredevil, value)) { OnPropertyChanged(nameof(ActiveStylesCountText)); MarkDirty(); } } }
    public bool StyleMmaCrossover { get => _styleMmaCrossover; set { if (Set(ref _styleMmaCrossover, value)) { OnPropertyChanged(nameof(ActiveStylesCountText)); MarkDirty(); } } }

    public string ActiveStylesCountText
    {
        get
        {
            var count = (_styleRegular ? 1 : 0) + (_styleEntertainer ? 1 : 0) + (_styleComedy ? 1 : 0) + (_stylePowerhouse ? 1 : 0)
                + (_styleImpactful ? 1 : 0) + (_styleStriker ? 1 : 0) + (_styleBrawler ? 1 : 0) + (_styleHardcore ? 1 : 0)
                + (_stylePsychopath ? 1 : 0) + (_styleLuchador ? 1 : 0) + (_styleHighFlyer ? 1 : 0) + (_styleTechnician ? 1 : 0)
                + (_styleTechnicianFlyer ? 1 : 0) + (_styleTechnicianStriker ? 1 : 0) + (_styleDaredevil ? 1 : 0) + (_styleMmaCrossover ? 1 : 0);
            return $"{count} of 16 Styles Enabled";
        }
    }

    public string FacilitySummary
    {
        get
        {
            var title = string.IsNullOrWhiteSpace(_name) ? "(Unnamed Facility)" : _name.Trim();
            var owner = Companies.FirstOrDefault(x => x.Code == _ownerCompanyUid)?.Label ?? "Independent";
            var area = GameAreas.FirstOrDefault(x => x.Code == _location)?.Label ?? "Global";
            return $"{title}\nOwner: {owner}  •  Region: {area}";
        }
    }

    public string Status { get => _status; private set => Set(ref _status, value); }

    public ICommand PickLogoCommand { get; }
    public ICommand SelectAllStylesCommand { get; }
    public ICommand ClearAllStylesCommand { get; }
    public ICommand SaveCommand { get; }
    public ICommand SaveAndContinueCommand { get; }
    public ICommand DeleteCommand { get; }
    public ICommand BackCommand { get; }

    public TrainingFacilityEditorViewModel(string databasePath, object? recordKey, Action back)
    {
        _databasePath = AccessDatabaseService.ValidateMdbPath(databasePath);
        _back = back;

        Companies = LoadCompanies();

        PickLogoCommand = new RelayCommand(PickLogo);
        SelectAllStylesCommand = new RelayCommand(() => SetAllStyles(true));
        ClearAllStylesCommand = new RelayCommand(() => SetAllStyles(false));
        SaveCommand = new RelayCommand(() => SaveRecord(closeAfterSave: true));
        SaveAndContinueCommand = new RelayCommand(() => SaveRecord(closeAfterSave: false));
        DeleteCommand = new RelayCommand(DeleteRecord);
        BackCommand = new RelayCommand(CloseWithPrompt);

        if (recordKey is not null && int.TryParse(Convert.ToString(recordKey, CultureInfo.InvariantCulture), NumberStyles.Integer, CultureInfo.InvariantCulture, out var uid) && uid > 0)
            LoadRecord(uid);
        else
            Status = "Creating a new Training Facility.";
    }

    private void PickLogo()
    {
        var dlg = new OpenFileDialog
        {
            Title = "Select Training Facility Logo",
            Filter = "Image Files (*.png;*.jpg;*.jpeg;*.bmp)|*.png;*.jpg;*.jpeg;*.bmp|All Files (*.*)|*.*"
        };
        if (dlg.ShowDialog() == true)
        {
            Logo = Path.GetFileName(dlg.FileName);
            LoadLogoPreview(dlg.FileName);
        }
    }

    private void LoadLogoPreview(string? explicitPath = null)
    {
        try
        {
            var path = explicitPath;
            if (string.IsNullOrWhiteSpace(path) && !string.IsNullOrWhiteSpace(_logo))
            {
                var dbDir = Path.GetDirectoryName(_databasePath) ?? "";
                var candidates = new[]
                {
                    _logo,
                    Path.Combine(dbDir, "Logos", _logo),
                    Path.Combine(dbDir, "Graphics", _logo),
                    Path.Combine(GamePaths.Skins, "Graphics", _logo)
                };
                path = candidates.FirstOrDefault(File.Exists);
            }

            if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
            {
                LogoPreview = null;
                return;
            }

            using var fs = File.OpenRead(path);
            var bmp = BitmapFrame.Create(fs, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
            bmp.Freeze();
            LogoPreview = bmp;
        }
        catch
        {
            LogoPreview = null;
        }
    }

    private void SetAllStyles(bool state)
    {
        _styleRegular = state;
        _styleEntertainer = state;
        _styleComedy = state;
        _stylePowerhouse = state;
        _styleImpactful = state;
        _styleStriker = state;
        _styleBrawler = state;
        _styleHardcore = state;
        _stylePsychopath = state;
        _styleLuchador = state;
        _styleHighFlyer = state;
        _styleTechnician = state;
        _styleTechnicianFlyer = state;
        _styleTechnicianStriker = state;
        _styleDaredevil = state;
        _styleMmaCrossover = state;
        NotifyStyles();
        MarkDirty();
    }

    private void LoadRecord(int uid)
    {
        _isLoading = true;
        try
        {
            using var conn = OpenConnection(readOnly: true);
            using var cmd = conn.CreateCommand();
            cmd.CommandText = @"SELECT [UID], [Name], [Logo], [Profile], [FacilityType], [FedUID], [ManagingFedUID],
[Location], [Training], [Facilities], [Graduates], [AIGraduateHiring], [Graduation], [TryoutDuration], [AllowGraduations],
[SetToOpen], [SetToClose], [ClosureType], [MinGraduateWeight], [MaxGraduateWeight],
[Regular], [Entertainer], [Comedy], [Powerhouse], [Impactful], [Striker], [Brawler], [Hardcore],
[Psychopath], [Luchador], [HighFlyer], [Technician], [TechnicianFlyer], [TechnicianStriker], [Daredevil], [MMACrossover]
FROM [tblTrainingFacility] WHERE [UID] = ?";
            cmd.Parameters.AddWithValue("@p1", uid);
            using var r = cmd.ExecuteReader();
            if (r.Read())
            {
                _uid = uid;
                _name = r.IsDBNull(1) ? "" : Convert.ToString(r.GetValue(1), CultureInfo.InvariantCulture) ?? "";
                _logo = r.IsDBNull(2) ? "" : Convert.ToString(r.GetValue(2), CultureInfo.InvariantCulture) ?? "";
                _profile = r.IsDBNull(3) ? "" : Convert.ToString(r.GetValue(3), CultureInfo.InvariantCulture) ?? "";
                _facilityType = r.IsDBNull(4) ? 0 : Convert.ToInt32(r.GetValue(4), CultureInfo.InvariantCulture);
                _ownerCompanyUid = r.IsDBNull(5) ? 0 : Convert.ToInt32(r.GetValue(5), CultureInfo.InvariantCulture);
                _managingCompanyUid = r.IsDBNull(6) ? 0 : Convert.ToInt32(r.GetValue(6), CultureInfo.InvariantCulture);
                _location = r.IsDBNull(7) ? 0 : Convert.ToInt32(r.GetValue(7), CultureInfo.InvariantCulture);
                _training = r.IsDBNull(8) ? 0 : Convert.ToInt32(r.GetValue(8), CultureInfo.InvariantCulture);
                _facilities = r.IsDBNull(9) ? 0 : Convert.ToInt32(r.GetValue(9), CultureInfo.InvariantCulture);
                _graduates = r.IsDBNull(10) ? 0 : Convert.ToInt32(r.GetValue(10), CultureInfo.InvariantCulture);
                _aiGraduateHiring = r.IsDBNull(11) ? 0 : Convert.ToInt32(r.GetValue(11), CultureInfo.InvariantCulture);
                _graduation = r.IsDBNull(12) ? 0 : Convert.ToInt32(r.GetValue(12), CultureInfo.InvariantCulture);
                _tryoutDuration = r.IsDBNull(13) ? 0 : Convert.ToInt32(r.GetValue(13), CultureInfo.InvariantCulture);
                _allowGraduations = !r.IsDBNull(14) && Convert.ToBoolean(r.GetValue(14), CultureInfo.InvariantCulture);
                _setToOpen = r.IsDBNull(15) ? null : Convert.ToDateTime(r.GetValue(15), CultureInfo.InvariantCulture);
                _setToClose = r.IsDBNull(16) ? null : Convert.ToDateTime(r.GetValue(16), CultureInfo.InvariantCulture);
                _closureType = r.IsDBNull(17) ? 0 : Convert.ToInt32(r.GetValue(17), CultureInfo.InvariantCulture);
                _minGraduateWeight = (r.IsDBNull(18) ? 155 : Convert.ToInt32(r.GetValue(18), CultureInfo.InvariantCulture)).ToString(CultureInfo.InvariantCulture);
                _maxGraduateWeight = (r.IsDBNull(19) ? 285 : Convert.ToInt32(r.GetValue(19), CultureInfo.InvariantCulture)).ToString(CultureInfo.InvariantCulture);

                _styleRegular = !r.IsDBNull(20) && Convert.ToBoolean(r.GetValue(20), CultureInfo.InvariantCulture);
                _styleEntertainer = !r.IsDBNull(21) && Convert.ToBoolean(r.GetValue(21), CultureInfo.InvariantCulture);
                _styleComedy = !r.IsDBNull(22) && Convert.ToBoolean(r.GetValue(22), CultureInfo.InvariantCulture);
                _stylePowerhouse = !r.IsDBNull(23) && Convert.ToBoolean(r.GetValue(23), CultureInfo.InvariantCulture);
                _styleImpactful = !r.IsDBNull(24) && Convert.ToBoolean(r.GetValue(24), CultureInfo.InvariantCulture);
                _styleStriker = !r.IsDBNull(25) && Convert.ToBoolean(r.GetValue(25), CultureInfo.InvariantCulture);
                _styleBrawler = !r.IsDBNull(26) && Convert.ToBoolean(r.GetValue(26), CultureInfo.InvariantCulture);
                _styleHardcore = !r.IsDBNull(27) && Convert.ToBoolean(r.GetValue(27), CultureInfo.InvariantCulture);
                _stylePsychopath = !r.IsDBNull(28) && Convert.ToBoolean(r.GetValue(28), CultureInfo.InvariantCulture);
                _styleLuchador = !r.IsDBNull(29) && Convert.ToBoolean(r.GetValue(29), CultureInfo.InvariantCulture);
                _styleHighFlyer = !r.IsDBNull(30) && Convert.ToBoolean(r.GetValue(30), CultureInfo.InvariantCulture);
                _styleTechnician = !r.IsDBNull(31) && Convert.ToBoolean(r.GetValue(31), CultureInfo.InvariantCulture);
                _styleTechnicianFlyer = !r.IsDBNull(32) && Convert.ToBoolean(r.GetValue(32), CultureInfo.InvariantCulture);
                _styleTechnicianStriker = !r.IsDBNull(33) && Convert.ToBoolean(r.GetValue(33), CultureInfo.InvariantCulture);
                _styleDaredevil = !r.IsDBNull(34) && Convert.ToBoolean(r.GetValue(34), CultureInfo.InvariantCulture);
                _styleMmaCrossover = !r.IsDBNull(35) && Convert.ToBoolean(r.GetValue(35), CultureInfo.InvariantCulture);

                LoadLogoPreview();
                NotifyAll();
                _isDirty = false;
                Status = $"Loaded '{_name}'.";
            }
            else
            {
                Status = "Record not found — creating a new Training Facility.";
            }
        }
        catch (Exception ex)
        {
            Status = "Load failed: " + ex.Message;
            PwrMessageBox.ShowError("Could not load Training Facility.\n\n" + ex.Message, "Training Facility Editor");
        }
        finally
        {
            _isLoading = false;
        }
    }

    private void SaveRecord(bool closeAfterSave)
    {
        var invalidClassification = DatabaseClassificationCatalog.InvalidSelection(
            ("Facility Type", DatabaseClassificationCatalog.FacilityType, _facilityType),
            ("Training Rating", DatabaseClassificationCatalog.Rating, _training),
            ("Facilities Rating", DatabaseClassificationCatalog.Rating, _facilities),
            ("Graduate Gender", DatabaseClassificationCatalog.GraduateGender, _graduates),
            ("AI Graduate Hiring", DatabaseClassificationCatalog.AiGraduateHiring, _aiGraduateHiring),
            ("Graduation Month", DatabaseClassificationCatalog.GraduationMonth, _graduation),
            ("Tryout Duration", DatabaseClassificationCatalog.TryoutDuration, _tryoutDuration),
            ("Closure Type", DatabaseClassificationCatalog.ClosureType, _closureType));
        if (invalidClassification is not null)
        {
            PwrMessageBox.ShowWarning(invalidClassification, "Invalid Classification");
            return;
        }

        var trimmed = _name.Trim();
        if (string.IsNullOrWhiteSpace(trimmed))
        {
            PwrMessageBox.ShowWarning("Enter a Facility Name before saving.", "Training Facility Editor");
            return;
        }

        var minW = (short)Math.Clamp(ParseInt(_minGraduateWeight, 155), 80, 600);
        var maxW = (short)Math.Clamp(ParseInt(_maxGraduateWeight, 285), minW, 600);

        try
        {
            using var conn = OpenConnection(readOnly: false);

            if (IsExistingRecord)
            {
                using var cmd = conn.CreateCommand();
                cmd.CommandText = @"UPDATE [tblTrainingFacility]
SET [Name] = ?, [Logo] = ?, [Profile] = ?, [FacilityType] = ?, [FedUID] = ?, [ManagingFedUID] = ?,
    [Location] = ?, [Training] = ?, [Facilities] = ?, [Graduates] = ?, [AIGraduateHiring] = ?, [Graduation] = ?, [TryoutDuration] = ?, [AllowGraduations] = ?,
    [SetToOpen] = ?, [SetToClose] = ?, [ClosureType] = ?, [MinGraduateWeight] = ?, [MaxGraduateWeight] = ?,
    [Regular] = ?, [Entertainer] = ?, [Comedy] = ?, [Powerhouse] = ?, [Impactful] = ?, [Striker] = ?, [Brawler] = ?, [Hardcore] = ?,
    [Psychopath] = ?, [Luchador] = ?, [HighFlyer] = ?, [Technician] = ?, [TechnicianFlyer] = ?, [TechnicianStriker] = ?, [Daredevil] = ?, [MMACrossover] = ?
WHERE [UID] = ?";
                AddFields(cmd, trimmed, minW, maxW);
                cmd.Parameters.AddWithValue("@uid", _uid!.Value);
                cmd.ExecuteNonQuery();
            }
            else
            {
                var nextUid = NextUid(conn);
                using var cmd = conn.CreateCommand();
                cmd.CommandText = @"INSERT INTO [tblTrainingFacility]
([UID], [Name], [Logo], [Profile], [FacilityType], [FedUID], [ManagingFedUID],
 [Location], [Training], [Facilities], [Graduates], [AIGraduateHiring], [Graduation], [TryoutDuration], [AllowGraduations],
 [SetToOpen], [SetToClose], [ClosureType], [MinGraduateWeight], [MaxGraduateWeight],
 [Regular], [Entertainer], [Comedy], [Powerhouse], [Impactful], [Striker], [Brawler], [Hardcore],
 [Psychopath], [Luchador], [HighFlyer], [Technician], [TechnicianFlyer], [TechnicianStriker], [Daredevil], [MMACrossover])
VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?)";
                cmd.Parameters.AddWithValue("@uid", nextUid);
                AddFields(cmd, trimmed, minW, maxW);
                cmd.ExecuteNonQuery();
                _uid = nextUid;
            }

            _name = trimmed;
            _isDirty = false;

            if (closeAfterSave)
            {
                _back();
            }
            else
            {
                ResetForNew();
                Status = $"Saved '{trimmed}'. Ready for a new Training Facility.";
            }
        }
        catch (Exception ex)
        {
            Status = "Save failed: " + ex.Message;
            PwrMessageBox.ShowError("Could not save Training Facility.\n\n" + ex.Message, "Training Facility Editor");
        }
    }

    private void AddFields(OleDbCommand cmd, string trimmedName, short minW, short maxW)
    {
        cmd.Parameters.AddWithValue("@p1", trimmedName);
        cmd.Parameters.AddWithValue("@p2", _logo.Trim());
        cmd.Parameters.AddWithValue("@p3", _profile);
        cmd.Parameters.AddWithValue("@p4", (byte)Math.Clamp(_facilityType, 0, 255));
        cmd.Parameters.AddWithValue("@p5", _ownerCompanyUid);
        cmd.Parameters.AddWithValue("@p6", _managingCompanyUid);
        cmd.Parameters.AddWithValue("@p7", (byte)Math.Clamp(_location, 0, 255));
        cmd.Parameters.AddWithValue("@p8", (byte)Math.Clamp(_training, 0, 255));
        cmd.Parameters.AddWithValue("@p9", (byte)Math.Clamp(_facilities, 0, 255));
        cmd.Parameters.AddWithValue("@p10", (byte)Math.Clamp(_graduates, 0, 255));
        cmd.Parameters.AddWithValue("@p11", (byte)Math.Clamp(_aiGraduateHiring, 0, 255));
        cmd.Parameters.AddWithValue("@p12", (byte)Math.Clamp(_graduation, 0, 255));
        cmd.Parameters.AddWithValue("@p13", (byte)Math.Clamp(_tryoutDuration, 0, 255));
        cmd.Parameters.AddWithValue("@p14", _allowGraduations);
        cmd.Parameters.Add("@p15", OleDbType.Date).Value = _setToOpen.HasValue ? _setToOpen.Value : DBNull.Value;
        cmd.Parameters.Add("@p16", OleDbType.Date).Value = _setToClose.HasValue ? _setToClose.Value : DBNull.Value;
        cmd.Parameters.AddWithValue("@p17", (byte)Math.Clamp(_closureType, 0, 255));
        cmd.Parameters.AddWithValue("@p18", minW);
        cmd.Parameters.AddWithValue("@p19", maxW);
        cmd.Parameters.AddWithValue("@p20", _styleRegular);
        cmd.Parameters.AddWithValue("@p21", _styleEntertainer);
        cmd.Parameters.AddWithValue("@p22", _styleComedy);
        cmd.Parameters.AddWithValue("@p23", _stylePowerhouse);
        cmd.Parameters.AddWithValue("@p24", _styleImpactful);
        cmd.Parameters.AddWithValue("@p25", _styleStriker);
        cmd.Parameters.AddWithValue("@p26", _styleBrawler);
        cmd.Parameters.AddWithValue("@p27", _styleHardcore);
        cmd.Parameters.AddWithValue("@p28", _stylePsychopath);
        cmd.Parameters.AddWithValue("@p29", _styleLuchador);
        cmd.Parameters.AddWithValue("@p30", _styleHighFlyer);
        cmd.Parameters.AddWithValue("@p31", _styleTechnician);
        cmd.Parameters.AddWithValue("@p32", _styleTechnicianFlyer);
        cmd.Parameters.AddWithValue("@p33", _styleTechnicianStriker);
        cmd.Parameters.AddWithValue("@p34", _styleDaredevil);
        cmd.Parameters.AddWithValue("@p35", _styleMmaCrossover);
    }

    private void DeleteRecord()
    {
        if (!IsExistingRecord) return;
        if (!PwrMessageBox.Confirm($"Delete Training Facility '{_name}'?", "Delete Training Facility"))
            return;

        try
        {
            using var conn = OpenConnection(readOnly: false);
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "DELETE FROM [tblTrainingFacility] WHERE [UID] = ?";
            cmd.Parameters.AddWithValue("@p1", _uid!.Value);
            cmd.ExecuteNonQuery();
            _isDirty = false;
            _back();
        }
        catch (Exception ex)
        {
            Status = "Delete failed: " + ex.Message;
            PwrMessageBox.ShowError("Could not delete Training Facility.\n\n" + ex.Message, "Training Facility Editor");
        }
    }

    private void CloseWithPrompt()
    {
        if (_isDirty && !PwrMessageBox.Confirm("Discard unsaved changes to this Training Facility?", "Unsaved Changes"))
            return;
        _back();
    }

    private void ResetForNew()
    {
        _isLoading = true;
        _uid = null;
        _name = "";
        _logo = "";
        LogoPreview = null;
        _profile = "";
        _facilityType = 1;
        _ownerCompanyUid = 0;
        _managingCompanyUid = 0;
        _location = 1;
        _training = 20;
        _facilities = 20;
        _graduates = 3;
        _aiGraduateHiring = 1;
        _graduation = 0;
        _tryoutDuration = 2;
        _allowGraduations = true;
        _setToOpen = new DateTime(2000, 1, 1);
        _setToClose = null;
        _closureType = 1;
        _minGraduateWeight = "155";
        _maxGraduateWeight = "285";
        SetAllStyles(false);
        _styleRegular = true;
        _styleEntertainer = true;
        _styleTechnician = true;
        _isDirty = false;
        NotifyAll();
        _isLoading = false;
    }

    private void NotifyAll()
    {
        OnPropertyChanged(nameof(IsExistingRecord));
        OnPropertyChanged(nameof(ScreenSubtitle));
        OnPropertyChanged(nameof(Name));
        OnPropertyChanged(nameof(Logo));
        OnPropertyChanged(nameof(Profile));
        OnPropertyChanged(nameof(FacilityType));
        OnPropertyChanged(nameof(OwnerCompanyUid));
        OnPropertyChanged(nameof(ManagingCompanyUid));
        OnPropertyChanged(nameof(Location));
        OnPropertyChanged(nameof(Training));
        OnPropertyChanged(nameof(Facilities));
        OnPropertyChanged(nameof(Graduates));
        OnPropertyChanged(nameof(AiGraduateHiring));
        OnPropertyChanged(nameof(Graduation));
        OnPropertyChanged(nameof(TryoutDuration));
        OnPropertyChanged(nameof(AllowGraduations));
        OnPropertyChanged(nameof(SetToOpen));
        OnPropertyChanged(nameof(SetToClose));
        OnPropertyChanged(nameof(ClosureType));
        OnPropertyChanged(nameof(MinGraduateWeight));
        OnPropertyChanged(nameof(MaxGraduateWeight));
        OnPropertyChanged(nameof(FacilitySummary));
        NotifyStyles();
    }

    private void NotifyStyles()
    {
        OnPropertyChanged(nameof(StyleRegular));
        OnPropertyChanged(nameof(StyleEntertainer));
        OnPropertyChanged(nameof(StyleComedy));
        OnPropertyChanged(nameof(StylePowerhouse));
        OnPropertyChanged(nameof(StyleImpactful));
        OnPropertyChanged(nameof(StyleStriker));
        OnPropertyChanged(nameof(StyleBrawler));
        OnPropertyChanged(nameof(StyleHardcore));
        OnPropertyChanged(nameof(StylePsychopath));
        OnPropertyChanged(nameof(StyleLuchador));
        OnPropertyChanged(nameof(StyleHighFlyer));
        OnPropertyChanged(nameof(StyleTechnician));
        OnPropertyChanged(nameof(StyleTechnicianFlyer));
        OnPropertyChanged(nameof(StyleTechnicianStriker));
        OnPropertyChanged(nameof(StyleDaredevil));
        OnPropertyChanged(nameof(StyleMmaCrossover));
        OnPropertyChanged(nameof(ActiveStylesCountText));
    }

    private void MarkDirty() { if (!_isLoading) _isDirty = true; }

    private static int ParseInt(string raw, int fallback) =>
        int.TryParse((raw ?? "").Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var v) ? v : fallback;

    private static int NextUid(OleDbConnection conn)
    {
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT MAX([UID]) FROM [tblTrainingFacility]";
        var val = cmd.ExecuteScalar();
        return val is null || val == DBNull.Value ? 1 : Convert.ToInt32(val, CultureInfo.InvariantCulture) + 1;
    }

    private IReadOnlyList<WorkerOption> LoadCompanies()
    {
        var list = new List<WorkerOption> { new(0, "None (Independent)") };
        try
        {
            using var conn = OpenConnection(readOnly: true);
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "SELECT [FedUID], [Name] FROM [tblCompany] ORDER BY [Name]";
            using var r = cmd.ExecuteReader();
            while (r.Read())
            {
                if (r.IsDBNull(0)) continue;
                var uid = Convert.ToInt32(r.GetValue(0), CultureInfo.InvariantCulture);
                var name = r.IsDBNull(1) ? $"Company #{uid}" : Convert.ToString(r.GetValue(1), CultureInfo.InvariantCulture) ?? $"Company #{uid}";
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