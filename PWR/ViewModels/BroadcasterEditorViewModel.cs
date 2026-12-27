using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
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

public sealed record CoverageRegionDef(string AreaName, string ColumnName, string DisplayName);

/// <summary>
/// Solo Database Editor ViewModel for Broadcasters (tblBroadcaster).
/// Maps all 96 columns (24 core fields + 72 regional coverage bytes) onto Broadcaster_Editor.png
/// and opens RegionalCoverageEditorViewModel for the 72-region coverage editor.
/// </summary>
public sealed class BroadcasterEditorViewModel : ViewModelBase
{
    public static readonly IReadOnlyList<WorkerOption> DefaultCoverageSizeOptions =
    [
        new(0, "None"),
        new(1, "Tiny"),
        new(2, "Very Small"),
        new(3, "Small"),
        new(4, "Medium"),
        new(5, "Big"),
        new(6, "Very Big"),
        new(7, "Huge"),
        new(8, "Enormous")
    ];

    public static readonly IReadOnlyList<WorkerOption> DefaultBroadcasterSizeOptions = DatabaseClassificationCatalog.BroadcasterSize;

    public static readonly IReadOnlyList<WorkerOption> DefaultBroadcasterTypeOptions = DatabaseClassificationCatalog.BroadcasterType;

    public static readonly IReadOnlyList<WorkerOption> DefaultBroadcastStyleOptions = DatabaseClassificationCatalog.BroadcastStyle;

    public static readonly IReadOnlyList<WorkerOption> DefaultWrestlingStanceOptions = DatabaseClassificationCatalog.WrestlingStance;

    public static readonly IReadOnlyList<WorkerOption> DefaultRiskLevelOptions = DatabaseClassificationCatalog.BroadcastRisk;

    public static readonly IReadOnlyList<WorkerOption> DefaultClosureTypeOptions = DatabaseClassificationCatalog.ClosureType;

    public static readonly IReadOnlyList<WorkerOption> DefaultCompanySizeOptions = DatabaseClassificationCatalog.CompanySize;

    public static readonly IReadOnlyList<WorkerOption> DefaultGameAreaOptions =
    [
        new(0, "Any / Worldwide"),
        new(1, "United States"),
        new(2, "Canada"),
        new(3, "Mexico"),
        new(4, "British Isles"),
        new(5, "Europe"),
        new(6, "Japan"),
        new(7, "India"),
        new(8, "Oceania"),
        new(9, "South America"),
        new(10, "Africa"),
        new(11, "Continental Asia")
    ];

    public static readonly IReadOnlyList<WorkerOption> DefaultProductionTierOptions = DatabaseClassificationCatalog.ProductionValues;

    public static readonly IReadOnlyList<WorkerOption> DefaultMusicTierOptions = DatabaseClassificationCatalog.Music;

    public static readonly IReadOnlyList<CoverageRegionDef> AllCoverageRegions =
    [
        // United States (11)
        new("United States", "CoverageGreatLakes", "Great Lakes"),
        new("United States", "CoverageMidAtlantic", "Mid Atlantic"),
        new("United States", "CoverageMidSouth", "Mid South"),
        new("United States", "CoverageMidWest", "Mid West"),
        new("United States", "CoverageNewEngland", "New England"),
        new("United States", "CoverageNorthWest", "North West"),
        new("United States", "CoverageSouthEast", "South East"),
        new("United States", "CoverageSouthWest", "South West"),
        new("United States", "CoverageTriState", "Tri State"),
        new("United States", "CoveragePuertoRico", "Puerto Rico"),
        new("United States", "CoverageHawaii", "Hawaii"),

        // Canada (7)
        new("Canada", "CoverageAlberta", "Alberta"),
        new("Canada", "CoverageBritishColumbia", "British Columbia"),
        new("Canada", "CoverageManitoba", "Manitoba"),
        new("Canada", "CoverageOntario", "Ontario"),
        new("Canada", "CoverageQuebec", "Quebec"),
        new("Canada", "CoverageSaskatchewan", "Saskatchewan"),
        new("Canada", "CoverageTheMaritimes", "The Maritimes"),

        // Mexico (6)
        new("Mexico", "CoverageCentro", "Centro"),
        new("Mexico", "CoverageNoreste", "Noreste"),
        new("Mexico", "CoverageNoroccidente", "Noroccidente"),
        new("Mexico", "CoverageOccidente", "Occidente"),
        new("Mexico", "CoverageSur", "Sur"),
        new("Mexico", "CoverageSureste", "Sureste"),

        // British Isles (6)
        new("British Isles", "CoverageMidlands", "Midlands"),
        new("British Isles", "CoverageNorthernEngland", "Northern England"),
        new("British Isles", "CoverageSouthernEngland", "Southern England"),
        new("British Isles", "CoverageScotland", "Scotland"),
        new("British Isles", "CoverageIreland", "Ireland"),
        new("British Isles", "CoverageWales", "Wales"),

        // Europe (8)
        new("Europe", "CoverageCentralEurope", "Central Europe"),
        new("Europe", "CoverageEasternEurope", "Eastern Europe"),
        new("Europe", "CoverageEasternCentralEurope", "Eastern Central Europe"),
        new("Europe", "CoverageIberia", "Iberia"),
        new("Europe", "CoverageNorthernEurope", "Northern Europe"),
        new("Europe", "CoverageSouthernEurope", "Southern Europe"),
        new("Europe", "CoverageSouthernMediterranean", "Southern Mediterranean"),
        new("Europe", "CoverageWesternEurope", "Western Europe"),

        // Japan (8)
        new("Japan", "CoverageChubu", "Chubu"),
        new("Japan", "CoverageChugoku", "Chugoku"),
        new("Japan", "CoverageHokkaido", "Hokkaido"),
        new("Japan", "CoverageKansai", "Kansai"),
        new("Japan", "CoverageKanto", "Kanto"),
        new("Japan", "CoverageKyushu", "Kyushu"),
        new("Japan", "CoverageShikoku", "Shikoku"),
        new("Japan", "CoverageTohoku", "Tohoku"),

        // India (4)
        new("India", "CoverageNorthernIndia", "Northern India"),
        new("India", "CoverageEasternIndia", "Eastern India"),
        new("India", "CoverageSouthernIndia", "Southern India"),
        new("India", "CoverageWesternIndia", "Western India"),

        // Oceania (7)
        new("Oceania", "CoverageNewSouthWales", "New South Wales"),
        new("Oceania", "CoverageQueensland", "Queensland"),
        new("Oceania", "CoverageSouthAustralia", "South Australia"),
        new("Oceania", "CoverageVictoria", "Victoria"),
        new("Oceania", "CoverageWesternAustralia", "Western Australia"),
        new("Oceania", "CoverageTasmania", "Tasmania"),
        new("Oceania", "CoverageNewZealand", "New Zealand"),

        // South America (5)
        new("South America", "CoverageNorthernSouthAmerica", "Northern South America"),
        new("South America", "CoverageAndeanRegion", "Andean Region"),
        new("South America", "CoverageBrazil", "Brazil"),
        new("South America", "CoverageSouthernCone", "Southern Cone"),
        new("South America", "CoverageOtherSouthAmerica", "Other South America"),

        // Africa (5)
        new("Africa", "CoverageNorthAfrica", "North Africa"),
        new("Africa", "CoverageWestAfrica", "West Africa"),
        new("Africa", "CoverageCentralAfrica", "Central Africa"),
        new("Africa", "CoverageEastAfrica", "East Africa"),
        new("Africa", "CoverageSouthernAfrica", "Southern Africa"),

        // Continental Asia (5)
        new("Continental Asia", "CoverageChina", "China"),
        new("Continental Asia", "CoverageKorea", "Korea"),
        new("Continental Asia", "CoverageSoutheastAsia", "Southeast Asia"),
        new("Continental Asia", "CoverageCentralAsia", "Central Asia"),
        new("Continental Asia", "CoverageWesternAsia", "Western Asia")
    ];

    private readonly string _databasePath;
    private readonly Action _back;
    private readonly Dictionary<string, int> _coverage = new(StringComparer.OrdinalIgnoreCase);

    private int? _uid;
    private string _name = "";
    private string _logo = "";
    private BitmapSource? _logoPreview;
    private string _profile = "";
    private int _mediaGroup;
    private int _ownerCompanyUid;

    private int _size = 4;
    private int _broadcasterType = 1;
    private int _broadcastStyle = 1;
    private int _wrestlingStance = 3;
    private int _riskLevels = 3;
    private DateTime? _setToOpen;
    private DateTime? _setToClose;
    private int _closureType = 1;

    private int _minCompanySize = 1;
    private int _companyBase;
    private string _minPopularity = "0";
    private string _minRegions = "1";
    private int _onlyWithin;
    private int _minProductionValues = 1;
    private int _minBroadcastQuality = 1;
    private int _minMusic = 1;
    private string _maxCompanies = "3";
    private string _maxBroadcastSlots = "5";

    private bool _isDirty;
    private bool _isLoading;
    private string _status = "";

    public Action<BroadcasterEditorViewModel>? OpenRegionalCoverage { get; set; }

    public IReadOnlyList<WorkerOption> MediaGroups { get; }
    public IReadOnlyList<WorkerOption> Companies { get; }
    public IReadOnlyList<WorkerOption> SizeOptions => DefaultBroadcasterSizeOptions;
    public IReadOnlyList<WorkerOption> BroadcasterTypeOptions => DefaultBroadcasterTypeOptions;
    public IReadOnlyList<WorkerOption> BroadcastStyleOptions => DefaultBroadcastStyleOptions;
    public IReadOnlyList<WorkerOption> WrestlingStanceOptions => DefaultWrestlingStanceOptions;
    public IReadOnlyList<WorkerOption> RiskLevelOptions => DefaultRiskLevelOptions;
    public IReadOnlyList<WorkerOption> ClosureTypeOptions => DefaultClosureTypeOptions;
    public IReadOnlyList<WorkerOption> MinCompanySizeOptions => DefaultCompanySizeOptions;
    public IReadOnlyList<WorkerOption> GameAreaOptions => DefaultGameAreaOptions;
    public IReadOnlyList<WorkerOption> ProductionTierOptions => DefaultProductionTierOptions;
    public IReadOnlyList<WorkerOption> BroadcastQualityTierOptions => DatabaseClassificationCatalog.BroadcastQuality;
    public IReadOnlyList<WorkerOption> MusicTierOptions => DefaultMusicTierOptions;

    public bool IsExistingRecord => _uid.HasValue;
    public string ScreenSubtitle => IsExistingRecord ? $"EDITING BROADCASTER #{_uid}" : "NEW BROADCASTER";

    public string Name { get => _name; set { if (Set(ref _name, value ?? "")) MarkDirty(); } }
    public string Logo { get => _logo; set { if (Set(ref _logo, value ?? "")) { LoadLogoPreview(); MarkDirty(); } } }
    public BitmapSource? LogoPreview { get => _logoPreview; private set => Set(ref _logoPreview, value); }
    public string Profile { get => _profile; set { if (Set(ref _profile, value ?? "")) MarkDirty(); } }
    public int MediaGroup { get => _mediaGroup; set { if (Set(ref _mediaGroup, value)) MarkDirty(); } }
    public int OwnerCompanyUid { get => _ownerCompanyUid; set { if (Set(ref _ownerCompanyUid, value)) MarkDirty(); } }

    public int Size { get => _size; set { if (Set(ref _size, value)) MarkDirty(); } }
    public int BroadcasterType { get => _broadcasterType; set { if (Set(ref _broadcasterType, value)) MarkDirty(); } }
    public int BroadcastStyle { get => _broadcastStyle; set { if (Set(ref _broadcastStyle, value)) MarkDirty(); } }
    public int WrestlingStance { get => _wrestlingStance; set { if (Set(ref _wrestlingStance, value)) MarkDirty(); } }
    public int RiskLevels { get => _riskLevels; set { if (Set(ref _riskLevels, value)) MarkDirty(); } }
    public DateTime? SetToOpen { get => _setToOpen; set { if (Set(ref _setToOpen, value)) MarkDirty(); } }
    public DateTime? SetToClose { get => _setToClose; set { if (Set(ref _setToClose, value)) MarkDirty(); } }
    public int ClosureType { get => _closureType; set { if (Set(ref _closureType, value)) MarkDirty(); } }

    public int MinCompanySize { get => _minCompanySize; set { if (Set(ref _minCompanySize, value)) MarkDirty(); } }
    public int CompanyBase { get => _companyBase; set { if (Set(ref _companyBase, value)) MarkDirty(); } }
    public string MinPopularity { get => _minPopularity; set { if (Set(ref _minPopularity, value ?? "")) MarkDirty(); } }
    public string MinRegions { get => _minRegions; set { if (Set(ref _minRegions, value ?? "")) MarkDirty(); } }
    public int OnlyWithin { get => _onlyWithin; set { if (Set(ref _onlyWithin, value)) MarkDirty(); } }
    public int MinProductionValues { get => _minProductionValues; set { if (Set(ref _minProductionValues, value)) MarkDirty(); } }
    public int MinBroadcastQuality { get => _minBroadcastQuality; set { if (Set(ref _minBroadcastQuality, value)) MarkDirty(); } }
    public int MinMusic { get => _minMusic; set { if (Set(ref _minMusic, value)) MarkDirty(); } }
    public string MaxCompanies { get => _maxCompanies; set { if (Set(ref _maxCompanies, value ?? "")) MarkDirty(); } }
    public string MaxBroadcastSlots { get => _maxBroadcastSlots; set { if (Set(ref _maxBroadcastSlots, value ?? "")) MarkDirty(); } }

    public int ActiveRegionCount => _coverage.Values.Count(v => v > 0);
    public string ActiveRegionsSummary => $"Active in {ActiveRegionCount} of {AllCoverageRegions.Count} regions";
    public string Status { get => _status; private set => Set(ref _status, value); }

    public ICommand PickLogoCommand { get; }
    public ICommand EditRegionalCoverageCommand { get; }
    public ICommand SaveCommand { get; }
    public ICommand SaveAndContinueCommand { get; }
    public ICommand DeleteCommand { get; }
    public ICommand BackCommand { get; }

    public BroadcasterEditorViewModel(string databasePath, object? recordKey, Action back)
    {
        _databasePath = AccessDatabaseService.ValidateMdbPath(databasePath);
        _back = back;

        foreach (var def in AllCoverageRegions)
            _coverage[def.ColumnName] = 0;

        MediaGroups = LoadLookup("SELECT [UID], [Name] FROM [tblMediaGroup] ORDER BY [Name]", "None (Independent)", "Media Group");
        Companies = LoadLookup("SELECT [FedUID], [Name] FROM [tblCompany] ORDER BY [Name]", "None (Independent)", "Company");

        PickLogoCommand = new RelayCommand(PickLogo);
        EditRegionalCoverageCommand = new RelayCommand(() => OpenRegionalCoverage?.Invoke(this));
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

    public IReadOnlyDictionary<string, int> GetCoverageSnapshot() => new Dictionary<string, int>(_coverage, StringComparer.OrdinalIgnoreCase);

    public void ApplyCoverageSnapshot(IReadOnlyDictionary<string, int> updated)
    {
        foreach (var def in AllCoverageRegions)
        {
            _coverage[def.ColumnName] = updated.TryGetValue(def.ColumnName, out var val) ? Math.Clamp(val, 0, 8) : 0;
        }
        MarkDirty();
        OnPropertyChanged(nameof(ActiveRegionCount));
        OnPropertyChanged(nameof(ActiveRegionsSummary));
        Status = $"Updated regional coverage ({ActiveRegionCount} of {AllCoverageRegions.Count} regions active).";
    }

    private void MarkDirty()
    {
        if (!_isLoading) _isDirty = true;
    }

    private void PickLogo()
    {
        var dialog = new OpenFileDialog
        {
            Title = "Select Broadcaster Logo",
            Filter = "Image Files (*.png;*.jpg;*.jpeg;*.webp)|*.png;*.jpg;*.jpeg;*.webp|All Files (*.*)|*.*"
        };
        if (dialog.ShowDialog() == true)
        {
            Logo = Path.GetFileName(dialog.FileName);
            LoadLogoFromPath(dialog.FileName);
        }
    }

    private void LoadLogoPreview()
    {
        if (string.IsNullOrWhiteSpace(_logo))
        {
            LogoPreview = null;
            return;
        }

        if (File.Exists(_logo))
        {
            LoadLogoFromPath(_logo);
            return;
        }

        var dbDir = Path.GetDirectoryName(_databasePath) ?? "";
        var candidates = new[]
        {
            Path.Combine(dbDir, "Logos", _logo),
            Path.Combine(dbDir, "Broadcasters", _logo),
            Path.Combine(dbDir, "Pictures", "Logos", _logo),
            Path.Combine(dbDir, _logo)
        };
        var hit = candidates.FirstOrDefault(File.Exists);
        if (hit is not null) LoadLogoFromPath(hit);
        else LogoPreview = null;
    }

    private void LoadLogoFromPath(string path)
    {
        try
        {
            var bmp = new BitmapImage();
            bmp.BeginInit();
            bmp.CacheOption = BitmapCacheOption.OnLoad;
            bmp.UriSource = new Uri(path, UriKind.Absolute);
            bmp.EndInit();
            bmp.Freeze();
            LogoPreview = bmp;
        }
        catch
        {
            LogoPreview = null;
        }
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
        try
        {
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
        }
        catch
        {
            // Keep default None option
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
            var coverageCols = string.Join(", ", AllCoverageRegions.Select(c => $"[{c.ColumnName}]"));
            cmd.CommandText = $"""
                SELECT [UID], [Name], [Logo], [Profile], [MediaGroup], [FedUID],
                       [Size], [BroadcasterType], [BroadcastStyle], [WrestlingStance], [RiskLevels],
                       [SetToOpen], [SetToClose], [ClosureType],
                       [MinCompanySize], [CompanyBase], [MinPopularity], [MinRegions], [OnlyWithin],
                       [MinProductionValues], [MinBroadcastQuality], [MinMusic], [MaxCompanies], [MaxBroadcastSlots],
                       {coverageCols}
                FROM [tblBroadcaster]
                WHERE [UID] = ?
                """;
            cmd.Parameters.Add("?", OleDbType.Integer).Value = uid;

            using var r = cmd.ExecuteReader();
            if (!r.Read())
            {
                ResetForNewEntry();
                Status = "Selected broadcaster was not found. Creating a new record.";
                return;
            }

            static string Str(OleDbDataReader rd, int idx) => rd.IsDBNull(idx) ? "" : Convert.ToString(rd.GetValue(idx), CultureInfo.InvariantCulture) ?? "";
            static int Int(OleDbDataReader rd, int idx) => rd.IsDBNull(idx) ? 0 : Convert.ToInt32(rd.GetValue(idx), CultureInfo.InvariantCulture);
            static string Num(OleDbDataReader rd, int idx) => (rd.IsDBNull(idx) ? 0 : Convert.ToInt32(rd.GetValue(idx), CultureInfo.InvariantCulture)).ToString(CultureInfo.InvariantCulture);
            static DateTime? Dt(OleDbDataReader rd, int idx) => rd.IsDBNull(idx) ? null : Convert.ToDateTime(rd.GetValue(idx), CultureInfo.InvariantCulture);

            _uid = uid;
            _name = Str(r, 1);
            _logo = Str(r, 2);
            _profile = Str(r, 3);
            _mediaGroup = Int(r, 4);
            _ownerCompanyUid = Int(r, 5);

            _size = Int(r, 6);
            _broadcasterType = Int(r, 7);
            _broadcastStyle = Int(r, 8);
            _wrestlingStance = Int(r, 9);
            _riskLevels = Int(r, 10);
            _setToOpen = Dt(r, 11);
            _setToClose = Dt(r, 12);
            _closureType = Int(r, 13);

            _minCompanySize = Int(r, 14);
            _companyBase = Int(r, 15);
            _minPopularity = Num(r, 16);
            _minRegions = Num(r, 17);
            _onlyWithin = Int(r, 18);
            _minProductionValues = Int(r, 19);
            _minBroadcastQuality = Int(r, 20);
            _minMusic = Int(r, 21);
            _maxCompanies = Num(r, 22);
            _maxBroadcastSlots = Num(r, 23);

            for (var i = 0; i < AllCoverageRegions.Count; i++)
            {
                _coverage[AllCoverageRegions[i].ColumnName] = Int(r, 24 + i);
            }

            LoadLogoPreview();
            _isDirty = false;
            NotifyAll();
            Status = $"Loaded broadcaster '{_name}'.";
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
            _name = "";
            _logo = "";
            _logoPreview = null;
            _profile = "";
            _mediaGroup = 0;
            _ownerCompanyUid = 0;

            _size = 4;
            _broadcasterType = 1;
            _broadcastStyle = 1;
            _wrestlingStance = 3;
            _riskLevels = 3;
            _setToOpen = null;
            _setToClose = null;
            _closureType = 1;

            _minCompanySize = 1;
            _companyBase = 0;
            _minPopularity = "0";
            _minRegions = "1";
            _onlyWithin = 0;
            _minProductionValues = 1;
            _minBroadcastQuality = 1;
            _minMusic = 1;
            _maxCompanies = "3";
            _maxBroadcastSlots = "5";

            foreach (var def in AllCoverageRegions)
                _coverage[def.ColumnName] = 0;

            _isDirty = false;
            NotifyAll();
            Status = "Ready to create a new Broadcaster.";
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
        OnPropertyChanged(nameof(Name));
        OnPropertyChanged(nameof(Logo));
        OnPropertyChanged(nameof(LogoPreview));
        OnPropertyChanged(nameof(Profile));
        OnPropertyChanged(nameof(MediaGroup));
        OnPropertyChanged(nameof(OwnerCompanyUid));

        OnPropertyChanged(nameof(Size));
        OnPropertyChanged(nameof(BroadcasterType));
        OnPropertyChanged(nameof(BroadcastStyle));
        OnPropertyChanged(nameof(WrestlingStance));
        OnPropertyChanged(nameof(RiskLevels));
        OnPropertyChanged(nameof(SetToOpen));
        OnPropertyChanged(nameof(SetToClose));
        OnPropertyChanged(nameof(ClosureType));

        OnPropertyChanged(nameof(MinCompanySize));
        OnPropertyChanged(nameof(CompanyBase));
        OnPropertyChanged(nameof(MinPopularity));
        OnPropertyChanged(nameof(MinRegions));
        OnPropertyChanged(nameof(OnlyWithin));
        OnPropertyChanged(nameof(MinProductionValues));
        OnPropertyChanged(nameof(MinBroadcastQuality));
        OnPropertyChanged(nameof(MinMusic));
        OnPropertyChanged(nameof(MaxCompanies));
        OnPropertyChanged(nameof(MaxBroadcastSlots));

        OnPropertyChanged(nameof(ActiveRegionCount));
        OnPropertyChanged(nameof(ActiveRegionsSummary));
    }

    private static byte ParseByte(string text)
    {
        if (!int.TryParse(text?.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed))
            return 0;
        return (byte)Math.Clamp(parsed, 0, 255);
    }

    private static byte ClampByte(int value) => (byte)Math.Clamp(value, 0, 255);

    private void AddCommonParameters(OleDbCommand cmd, string name)
    {
        cmd.Parameters.Add("?", OleDbType.VarWChar, 255).Value = name;
        cmd.Parameters.Add("?", OleDbType.VarWChar, 255).Value = (_logo ?? "").Trim();
        cmd.Parameters.Add("?", OleDbType.LongVarWChar).Value = _profile ?? "";
        cmd.Parameters.Add("?", OleDbType.Integer).Value = _mediaGroup;
        cmd.Parameters.Add("?", OleDbType.Integer).Value = _ownerCompanyUid;

        cmd.Parameters.Add("?", OleDbType.UnsignedTinyInt).Value = ClampByte(_size);
        cmd.Parameters.Add("?", OleDbType.UnsignedTinyInt).Value = ClampByte(_broadcasterType);
        cmd.Parameters.Add("?", OleDbType.UnsignedTinyInt).Value = ClampByte(_broadcastStyle);
        cmd.Parameters.Add("?", OleDbType.UnsignedTinyInt).Value = ClampByte(_wrestlingStance);
        cmd.Parameters.Add("?", OleDbType.UnsignedTinyInt).Value = ClampByte(_riskLevels);
        cmd.Parameters.Add("?", OleDbType.Date).Value = _setToOpen.HasValue ? _setToOpen.Value : DBNull.Value;
        cmd.Parameters.Add("?", OleDbType.Date).Value = _setToClose.HasValue ? _setToClose.Value : DBNull.Value;
        cmd.Parameters.Add("?", OleDbType.UnsignedTinyInt).Value = ClampByte(_closureType);

        cmd.Parameters.Add("?", OleDbType.UnsignedTinyInt).Value = ClampByte(_minCompanySize);
        cmd.Parameters.Add("?", OleDbType.Integer).Value = _companyBase;
        cmd.Parameters.Add("?", OleDbType.UnsignedTinyInt).Value = ParseByte(_minPopularity);
        cmd.Parameters.Add("?", OleDbType.UnsignedTinyInt).Value = ParseByte(_minRegions);
        cmd.Parameters.Add("?", OleDbType.Integer).Value = _onlyWithin;
        cmd.Parameters.Add("?", OleDbType.UnsignedTinyInt).Value = ClampByte(_minProductionValues);
        cmd.Parameters.Add("?", OleDbType.UnsignedTinyInt).Value = ClampByte(_minBroadcastQuality);
        cmd.Parameters.Add("?", OleDbType.UnsignedTinyInt).Value = ClampByte(_minMusic);
        cmd.Parameters.Add("?", OleDbType.UnsignedTinyInt).Value = ParseByte(_maxCompanies);
        cmd.Parameters.Add("?", OleDbType.UnsignedTinyInt).Value = ParseByte(_maxBroadcastSlots);

        foreach (var def in AllCoverageRegions)
        {
            cmd.Parameters.Add("?", OleDbType.UnsignedTinyInt).Value = ClampByte(_coverage.TryGetValue(def.ColumnName, out var v) ? v : 0);
        }
    }

    private void SaveRecord(bool closeAfterSave)
    {
        var invalidClassification = DatabaseClassificationCatalog.InvalidSelection(
            ("Size", DatabaseClassificationCatalog.BroadcasterSize, _size),
            ("Type", DatabaseClassificationCatalog.BroadcasterType, _broadcasterType),
            ("Broadcast Style", DatabaseClassificationCatalog.BroadcastStyle, _broadcastStyle),
            ("Wrestling Stance", DatabaseClassificationCatalog.WrestlingStance, _wrestlingStance),
            ("Risk", DatabaseClassificationCatalog.BroadcastRisk, _riskLevels),
            ("Closure", DatabaseClassificationCatalog.ClosureType, _closureType),
            ("Minimum Company Size", DatabaseClassificationCatalog.CompanySize, _minCompanySize),
            ("Minimum Production Values", DatabaseClassificationCatalog.ProductionValues, _minProductionValues),
            ("Minimum Broadcast Quality", DatabaseClassificationCatalog.BroadcastQuality, _minBroadcastQuality),
            ("Minimum Music", DatabaseClassificationCatalog.Music, _minMusic));
        if (invalidClassification is not null)
        {
            PwrMessageBox.ShowWarning(invalidClassification, "Invalid Classification");
            return;
        }

        var trimmedName = (_name ?? "").Trim();
        if (string.IsNullOrWhiteSpace(trimmedName))
        {
            PwrMessageBox.ShowWarning("Enter a Broadcaster Name before saving.", "Broadcaster");
            return;
        }

        try
        {
            using var connection = OpenConnection(readOnly: false);

            if (_uid.HasValue)
            {
                var setCoverage = string.Join(", ", AllCoverageRegions.Select(c => $"[{c.ColumnName}] = ?"));
                using var cmd = connection.CreateCommand();
                cmd.CommandText = $"""
                    UPDATE [tblBroadcaster]
                    SET [Name] = ?, [Logo] = ?, [Profile] = ?, [MediaGroup] = ?, [FedUID] = ?,
                        [Size] = ?, [BroadcasterType] = ?, [BroadcastStyle] = ?, [WrestlingStance] = ?, [RiskLevels] = ?,
                        [SetToOpen] = ?, [SetToClose] = ?, [ClosureType] = ?,
                        [MinCompanySize] = ?, [CompanyBase] = ?, [MinPopularity] = ?, [MinRegions] = ?, [OnlyWithin] = ?,
                        [MinProductionValues] = ?, [MinBroadcastQuality] = ?, [MinMusic] = ?, [MaxCompanies] = ?, [MaxBroadcastSlots] = ?,
                        {setCoverage}
                    WHERE [UID] = ?
                    """;
                AddCommonParameters(cmd, trimmedName);
                cmd.Parameters.Add("?", OleDbType.Integer).Value = _uid.Value;
                cmd.ExecuteNonQuery();
            }
            else
            {
                var nextUid = 1;
                using (var maxCmd = connection.CreateCommand())
                {
                    maxCmd.CommandText = "SELECT MAX([UID]) FROM [tblBroadcaster]";
                    var scalar = maxCmd.ExecuteScalar();
                    if (scalar is not null && scalar != DBNull.Value)
                        nextUid = Convert.ToInt32(scalar, CultureInfo.InvariantCulture) + 1;
                }

                var covCols = string.Join(", ", AllCoverageRegions.Select(c => $"[{c.ColumnName}]"));
                var covParams = string.Join(", ", Enumerable.Repeat("?", AllCoverageRegions.Count));
                using var cmd = connection.CreateCommand();
                cmd.CommandText = $"""
                    INSERT INTO [tblBroadcaster]
                    ([UID], [Name], [Logo], [Profile], [MediaGroup], [FedUID],
                     [Size], [BroadcasterType], [BroadcastStyle], [WrestlingStance], [RiskLevels],
                     [SetToOpen], [SetToClose], [ClosureType],
                     [MinCompanySize], [CompanyBase], [MinPopularity], [MinRegions], [OnlyWithin],
                     [MinProductionValues], [MinBroadcastQuality], [MinMusic], [MaxCompanies], [MaxBroadcastSlots],
                     {covCols})
                    VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, {covParams})
                    """;
                cmd.Parameters.Add("?", OleDbType.Integer).Value = nextUid;
                AddCommonParameters(cmd, trimmedName);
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
                Status = $"Saved broadcaster '{trimmedName}'. Ready for another entry.";
            }
        }
        catch (Exception ex)
        {
            PwrMessageBox.ShowError($"Unable to save Broadcaster.\n\n{ex.Message}", "Broadcaster");
        }
    }

    private void DeleteRecord()
    {
        if (!_uid.HasValue) return;

        if (!PwrMessageBox.Confirm($"Delete broadcaster '{_name}'?", "Delete Broadcaster"))
            return;

        try
        {
            using var connection = OpenConnection(readOnly: false);
            using var cmd = connection.CreateCommand();
            cmd.CommandText = "DELETE FROM [tblBroadcaster] WHERE [UID] = ?";
            cmd.Parameters.Add("?", OleDbType.Integer).Value = _uid.Value;
            cmd.ExecuteNonQuery();

            _isDirty = false;
            _back();
        }
        catch (Exception ex)
        {
            PwrMessageBox.ShowError($"Unable to delete Broadcaster.\n\n{ex.Message}", "Broadcaster");
        }
    }

    private void RequestBack()
    {
        if (_isDirty && !PwrMessageBox.Confirm("Discard unsaved changes to this Broadcaster?", "Unsaved Changes"))
            return;
        _back();
    }
}