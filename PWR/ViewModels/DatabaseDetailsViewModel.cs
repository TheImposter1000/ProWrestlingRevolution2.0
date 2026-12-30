using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Data.OleDb;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows.Input;
using PWR.Database;
using PWR.Editor;
using PWR.Services;
using PWR.Views;

namespace PWR.ViewModels;

/// <summary>
/// Per-game-area starting conditions row inside Database Details.
/// Wrestling Industry and Economy are stored and configured independently using
/// DatabaseClassificationCatalog.DatabaseDetails.MarketCondition (0–6).
/// </summary>
public sealed class DatabaseAreaConditionViewModel : ViewModelBase
{
    private readonly Action _onChanged;

    private bool _isActive;
    private int _industryLevel;
    private int _economyLevel;
    private int _mensIndyShows;
    private int _womensIndyShows;
    private IReadOnlyList<WorkerOption> _industryOptions = DatabaseClassificationCatalog.DatabaseDetails.MarketCondition;
    private IReadOnlyList<WorkerOption> _economyOptions = DatabaseClassificationCatalog.DatabaseDetails.MarketCondition;
    private IReadOnlyList<WorkerOption> _mensIndyOptions = DatabaseClassificationCatalog.DatabaseDetails.IndependentShowFrequency;
    private IReadOnlyList<WorkerOption> _womensIndyOptions = DatabaseClassificationCatalog.DatabaseDetails.IndependentShowFrequency;

    public string ColumnPrefix { get; }
    public string DisplayName { get; }

    public int? LoadedIndustryLevel { get; private set; }
    public int? LoadedEconomyLevel { get; private set; }
    public int? LoadedMensIndyShows { get; private set; }
    public int? LoadedWomensIndyShows { get; private set; }

    public bool IsActive
    {
        get => _isActive;
        set { if (Set(ref _isActive, value)) _onChanged(); }
    }

    public int IndustryLevel
    {
        get => _industryLevel;
        set { if (Set(ref _industryLevel, value)) _onChanged(); }
    }

    public int EconomyLevel
    {
        get => _economyLevel;
        set { if (Set(ref _economyLevel, value)) _onChanged(); }
    }

    public int MensIndyShows
    {
        get => _mensIndyShows;
        set { if (Set(ref _mensIndyShows, value)) _onChanged(); }
    }

    public int WomensIndyShows
    {
        get => _womensIndyShows;
        set { if (Set(ref _womensIndyShows, value)) _onChanged(); }
    }

    public IReadOnlyList<WorkerOption> IndustryOptions
    {
        get => _industryOptions;
        private set => Set(ref _industryOptions, value);
    }

    public IReadOnlyList<WorkerOption> EconomyOptions
    {
        get => _economyOptions;
        private set => Set(ref _economyOptions, value);
    }

    public IReadOnlyList<WorkerOption> MensIndyOptions
    {
        get => _mensIndyOptions;
        private set => Set(ref _mensIndyOptions, value);
    }

    public IReadOnlyList<WorkerOption> WomensIndyOptions
    {
        get => _womensIndyOptions;
        private set => Set(ref _womensIndyOptions, value);
    }

    public DatabaseAreaConditionViewModel(
        string columnPrefix,
        string displayName,
        bool defaultActive,
        Action onChanged)
    {
        ColumnPrefix = columnPrefix;
        DisplayName = displayName;
        _onChanged = onChanged;
        _isActive = defaultActive;
        _industryLevel = DatabaseClassificationCatalog.DatabaseDetails.DefaultMarketCondition;
        _economyLevel = DatabaseClassificationCatalog.DatabaseDetails.DefaultMarketCondition;
        _mensIndyShows = DatabaseClassificationCatalog.DatabaseDetails.DefaultIndependentShowFrequency;
        _womensIndyShows = DatabaseClassificationCatalog.DatabaseDetails.DefaultIndependentShowFrequency;
    }

    public void LoadValues(bool isActive, int industryLevel, int economyLevel, int mensIndyShows, int womensIndyShows)
    {
        _isActive = isActive;
        _industryLevel = industryLevel;
        _economyLevel = economyLevel;
        _mensIndyShows = mensIndyShows;
        _womensIndyShows = womensIndyShows;

        LoadedIndustryLevel = industryLevel;
        LoadedEconomyLevel = economyLevel;
        LoadedMensIndyShows = mensIndyShows;
        LoadedWomensIndyShows = womensIndyShows;

        IndustryOptions = DatabaseClassificationCatalog.WithPreservedCode(
            DatabaseClassificationCatalog.DatabaseDetails.MarketCondition, industryLevel);
        EconomyOptions = DatabaseClassificationCatalog.WithPreservedCode(
            DatabaseClassificationCatalog.DatabaseDetails.MarketCondition, economyLevel);
        MensIndyOptions = DatabaseClassificationCatalog.WithPreservedCode(
            DatabaseClassificationCatalog.DatabaseDetails.IndependentShowFrequency, mensIndyShows);
        WomensIndyOptions = DatabaseClassificationCatalog.WithPreservedCode(
            DatabaseClassificationCatalog.DatabaseDetails.IndependentShowFrequency, womensIndyShows);

        OnPropertyChanged(nameof(IsActive));
        OnPropertyChanged(nameof(IndustryLevel));
        OnPropertyChanged(nameof(EconomyLevel));
        OnPropertyChanged(nameof(MensIndyShows));
        OnPropertyChanged(nameof(WomensIndyShows));
    }

    public void MarkSaved()
    {
        LoadedIndustryLevel = _industryLevel;
        LoadedEconomyLevel = _economyLevel;
        LoadedMensIndyShows = _mensIndyShows;
        LoadedWomensIndyShows = _womensIndyShows;
    }
}

/// <summary>
/// Database Details Editor ViewModel (69 named fields across supported MDB layouts).
/// Edits Database Identity, World & Simulation Settings, and independent
/// Game Area Starting Conditions across all 11 game areas.
/// Reads available picture folders from GamePaths.Pictures into a dropdown
/// and keeps PWRSettings.mdb (tblUserPreferences.PictureFolder) in sync.
/// </summary>
public sealed class DatabaseDetailsViewModel : ViewModelBase
{
    internal static IReadOnlyList<(string Prefix, string DisplayName, bool DefaultActive)> AreaDefinitions =>
        DatabaseDetailsStorage.AreaDefinitions;

    private readonly string _databasePath;
    private readonly Action _back;
    private readonly Action? _onSaved;

    private bool _hasExistingRow;
    private DatabaseDetailsStorage.Snapshot? _loadedSnapshot;
    private IReadOnlyDictionary<string, object?>? _loadedDisplay;
    public bool CanSave => _loadedSnapshot is not null;
    private bool _isLoading;
    private bool _isDirty;

    private string _databaseTitle = "";
    private string _version = "1.0";
    private string _author = "";
    private string _pictureFolder = "Default";
    private string _description = "";

    private int _gameStartMonth = DatabaseClassificationCatalog.DatabaseDetails.DefaultStartMonth;
    private string _gameStartYearText = "2026";
    private int _restrictedAreas = DatabaseClassificationCatalog.DatabaseDetails.DefaultRestrictedAreas;
    private int _startDataVariance = DatabaseClassificationCatalog.DatabaseDetails.DefaultStartingDataVariance;
    private string _ppvRatingUnitText = "50000";
    private string _tvRatingUnitText = "75000";

    private bool _backgroundLogos = true;
    private bool _defaultBackdrop = true;
    private bool _celebrityGeneration = true;

    private int? _loadedGameStartMonth;
    private int? _loadedRestrictedAreas;
    private int? _loadedStartDataVariance;

    private IReadOnlyList<string> _pictureFolderOptions = [];
    private IReadOnlyList<WorkerOption> _gameStartMonthOptions = DatabaseClassificationCatalog.DatabaseDetails.StartMonth;
    private IReadOnlyList<WorkerOption> _restrictedAreaOptions = DatabaseClassificationCatalog.DatabaseDetails.RestrictedAreas;
    private IReadOnlyList<WorkerOption> _startDataVarianceOptions = DatabaseClassificationCatalog.DatabaseDetails.StartingDataVariance;

    private string _status = "";

    public ObservableCollection<DatabaseAreaConditionViewModel> Areas { get; } = [];

    public IReadOnlyList<string> PictureFolderOptions
    {
        get => _pictureFolderOptions;
        private set => Set(ref _pictureFolderOptions, value);
    }

    public IReadOnlyList<WorkerOption> GameStartMonthOptions
    {
        get => _gameStartMonthOptions;
        private set => Set(ref _gameStartMonthOptions, value);
    }

    public IReadOnlyList<WorkerOption> RestrictedAreaOptions
    {
        get => _restrictedAreaOptions;
        private set => Set(ref _restrictedAreaOptions, value);
    }

    public IReadOnlyList<WorkerOption> StartDataVarianceOptions
    {
        get => _startDataVarianceOptions;
        private set => Set(ref _startDataVarianceOptions, value);
    }

    public string DatabaseTitle
    {
        get => _databaseTitle;
        set { if (Set(ref _databaseTitle, value ?? "")) MarkDirty(); }
    }

    public string Version
    {
        get => _version;
        set { if (Set(ref _version, value ?? "")) MarkDirty(); }
    }

    public string Author
    {
        get => _author;
        set { if (Set(ref _author, value ?? "")) MarkDirty(); }
    }

    public string PictureFolder
    {
        get => _pictureFolder;
        set
        {
            var normalized = string.IsNullOrWhiteSpace(value) ? "Default" : value.Trim();
            if (Set(ref _pictureFolder, normalized))
            {
                EnsurePictureFolderOption(normalized);
                MarkDirty();
            }
        }
    }

    public string Description
    {
        get => _description;
        set { if (Set(ref _description, value ?? "")) MarkDirty(); }
    }

    public int GameStartMonth
    {
        get => _gameStartMonth;
        set { if (Set(ref _gameStartMonth, value)) MarkDirty(); }
    }

    public string GameStartYearText
    {
        get => _gameStartYearText;
        set { if (Set(ref _gameStartYearText, value ?? "")) MarkDirty(); }
    }

    public int RestrictedAreas
    {
        get => _restrictedAreas;
        set { if (Set(ref _restrictedAreas, value)) MarkDirty(); }
    }

    public int StartDataVariance
    {
        get => _startDataVariance;
        set { if (Set(ref _startDataVariance, value)) MarkDirty(); }
    }

    public string PpvRatingUnitText
    {
        get => _ppvRatingUnitText;
        set { if (Set(ref _ppvRatingUnitText, value ?? "")) MarkDirty(); }
    }

    public string TvRatingUnitText
    {
        get => _tvRatingUnitText;
        set { if (Set(ref _tvRatingUnitText, value ?? "")) MarkDirty(); }
    }

    public bool BackgroundLogos
    {
        get => _backgroundLogos;
        set { if (Set(ref _backgroundLogos, value)) MarkDirty(); }
    }

    public bool DefaultBackdrop
    {
        get => _defaultBackdrop;
        set { if (Set(ref _defaultBackdrop, value)) MarkDirty(); }
    }

    public bool CelebrityGeneration
    {
        get => _celebrityGeneration;
        set { if (Set(ref _celebrityGeneration, value)) MarkDirty(); }
    }

    public string Status
    {
        get => _status;
        private set => Set(ref _status, value);
    }

    public ICommand BrowsePictureFolderCommand { get; }
    public ICommand RefreshPictureFoldersCommand { get; }
    public ICommand SaveCommand { get; }
    public ICommand CancelCommand { get; }

    public DatabaseDetailsViewModel(string databasePath, Action back, Action? onSaved = null)
    {
        _databasePath = AccessDatabaseService.ValidateMdbPath(databasePath);
        _back = back;
        _onSaved = onSaved;

        foreach (var (prefix, displayName, defaultActive) in AreaDefinitions)
            Areas.Add(new DatabaseAreaConditionViewModel(prefix, displayName, defaultActive, MarkDirty));

        RefreshPictureFoldersCommand = new RelayCommand(RefreshPictureFolders);
        // Kept for backwards compatibility if any XAML still binds BrowsePictureFolderCommand.
        BrowsePictureFolderCommand = RefreshPictureFoldersCommand;
        SaveCommand = new RelayCommand(SaveDetails);
        CancelCommand = new RelayCommand(CancelWithPrompt);

        RefreshPictureFolderOptions(_pictureFolder);
        LoadDetails();
    }

    private void RefreshPictureFolders()
    {
        RefreshPictureFolderOptions(_pictureFolder);
        Status = PictureFolderOptions.Count > 0
            ? $"Found {PictureFolderOptions.Count} picture folder(s) in Pictures."
            : "No picture folders found in Pictures.";
    }

    private static readonly HashSet<string> PictureAssetSubfolders = new(StringComparer.OrdinalIgnoreCase)
    {
        "Awards", "Backdrops", "Banners", "Belts", "Broadcasters", "Companies",
        "Events", "LoadingScreens", "Locations", "Logos", "Logo_Backdrops",
        "Misc", "Network", "Networks", "People", "Promotions", "Random",
        "Rings", "Screens", "Shows", "Stables", "Stable_Backdrops", "Titles",
        "TV", "Workers"
    };

    private static bool IsPicturePackFolder(string directoryPath, string folderName)
    {
        if (PictureAssetSubfolders.Contains(folderName))
            return false;

        try
        {
            // A real database picture pack contains asset subfolders (People, Logos, Stables, TV, etc.).
            return Directory.GetDirectories(directoryPath)
                .Select(sub => Path.GetFileName(sub.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)))
                .Any(subName => !string.IsNullOrWhiteSpace(subName) && PictureAssetSubfolders.Contains(subName));
        }
        catch
        {
            return false;
        }
    }

    private void RefreshPictureFolderOptions(string? preserveValue)
    {
        var folders = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        if (Directory.Exists(GamePaths.Pictures))
        {
            foreach (var dir in Directory.GetDirectories(GamePaths.Pictures))
            {
                var name = Path.GetFileName(dir.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
                if (!string.IsNullOrWhiteSpace(name) && IsPicturePackFolder(dir, name) && seen.Add(name))
                    folders.Add(name);
            }
        }

        folders.Sort(StringComparer.OrdinalIgnoreCase);

        if (!string.IsNullOrWhiteSpace(preserveValue) && seen.Add(preserveValue.Trim()))
            folders.Insert(0, preserveValue.Trim());

        if (folders.Count == 0)
            folders.Add("Default");

        PictureFolderOptions = folders;
    }

    private void EnsurePictureFolderOption(string folderName)
    {
        if (string.IsNullOrWhiteSpace(folderName))
            return;
        if (_pictureFolderOptions.Any(f => string.Equals(f, folderName, StringComparison.OrdinalIgnoreCase)))
            return;

        var updated = _pictureFolderOptions.ToList();
        updated.Add(folderName);
        updated.Sort(StringComparer.OrdinalIgnoreCase);
        PictureFolderOptions = updated;
    }

    private static string? ResolveSettingsMdbPath()
    {
        var candidates = new List<string>();

        if (!string.IsNullOrWhiteSpace(GamePaths.Pictures))
        {
            var picturesRoot = GamePaths.Pictures.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            var gameRoot = Path.GetDirectoryName(picturesRoot);
            if (!string.IsNullOrWhiteSpace(gameRoot))
            {
                candidates.Add(Path.Combine(gameRoot, "System", "PWRSettings.mdb"));
                candidates.Add(Path.Combine(gameRoot, "PWRSettings.mdb"));
            }
        }

        var baseDir = AppContext.BaseDirectory;
        if (!string.IsNullOrWhiteSpace(baseDir))
        {
            candidates.Add(Path.Combine(baseDir, "System", "PWRSettings.mdb"));
            candidates.Add(Path.Combine(baseDir, "PWRSettings.mdb"));
        }

        foreach (var path in candidates)
        {
            if (File.Exists(path))
                return path;
        }

        return null;
    }

    private static List<string> FindPictureFolderTables(OleDbConnection conn)
    {
        var matches = new List<string>();
        var tables = conn.GetOleDbSchemaTable(OleDbSchemaGuid.Tables, [null, null, null, "TABLE"]);
        if (tables is null)
            return matches;

        foreach (System.Data.DataRow tableRow in tables.Rows)
        {
            var tableName = Convert.ToString(tableRow["TABLE_NAME"], CultureInfo.InvariantCulture);
            if (string.IsNullOrWhiteSpace(tableName) || tableName.StartsWith("MSys", StringComparison.OrdinalIgnoreCase))
                continue;

            var columns = conn.GetOleDbSchemaTable(OleDbSchemaGuid.Columns, [null, null, tableName, null]);
            if (columns is null)
                continue;

            foreach (System.Data.DataRow colRow in columns.Rows)
            {
                if (string.Equals(Convert.ToString(colRow["COLUMN_NAME"], CultureInfo.InvariantCulture), "PictureFolder", StringComparison.OrdinalIgnoreCase))
                {
                    matches.Add(tableName);
                    break;
                }
            }
        }

        // Prefer tblUserPreferences first, then tblDefault, then tblSettings, then any other table.
        return matches
            .OrderBy(name => name.Equals("tblUserPreferences", StringComparison.OrdinalIgnoreCase) ? 0
                           : name.Equals("tblDefault", StringComparison.OrdinalIgnoreCase) ? 1
                           : name.Equals("tblSettings", StringComparison.OrdinalIgnoreCase) ? 2
                           : 3)
            .ToList();
    }

    private static string? ReadPictureFolderFromTable(OleDbConnection conn, string tableName)
    {
        using var cmd = new OleDbCommand($"SELECT TOP 1 [PictureFolder] FROM [{tableName}]", conn);
        var result = cmd.ExecuteScalar();
        var value = result is null || result == DBNull.Value
            ? null
            : Convert.ToString(result, CultureInfo.InvariantCulture)?.Trim();
        return string.IsNullOrWhiteSpace(value) ? null : value;
    }

    private static void WritePictureFolderToTable(OleDbConnection conn, string tableName, string pictureFolder)
    {
        using (var updateCmd = new OleDbCommand($"UPDATE [{tableName}] SET [PictureFolder] = ?", conn))
        {
            updateCmd.Parameters.Add(new OleDbParameter("?", OleDbType.VarWChar, 255) { Value = pictureFolder });
            if (updateCmd.ExecuteNonQuery() > 0)
                return;
        }

        using (var insertCmd = new OleDbCommand($"INSERT INTO [{tableName}] ([PictureFolder]) VALUES (?)", conn))
        {
            insertCmd.Parameters.Add(new OleDbParameter("?", OleDbType.VarWChar, 255) { Value = pictureFolder });
            insertCmd.ExecuteNonQuery();
        }
    }

    private static string? ReadPictureFolderFromSettings()
    {
        try
        {
            var settingsPath = ResolveSettingsMdbPath();
            if (settingsPath is null)
                return null;

            var builder = new OleDbConnectionStringBuilder
            {
                Provider = "Microsoft.ACE.OLEDB.12.0",
                DataSource = settingsPath
            };
            builder["Mode"] = "Read";

            using var conn = new OleDbConnection(builder.ConnectionString);
            conn.Open();

            foreach (var tableName in FindPictureFolderTables(conn))
            {
                var value = ReadPictureFolderFromTable(conn, tableName);
                if (!string.IsNullOrWhiteSpace(value))
                    return value;
            }
            return null;
        }
        catch
        {
            return null;
        }
    }

    private static bool TryWritePictureFolderToSettings(string pictureFolder, out string? error)
    {
        error = null;
        try
        {
            var settingsPath = ResolveSettingsMdbPath();
            if (settingsPath is null)
            {
                error = "PWRSettings.mdb was not found.";
                return false;
            }

            var builder = new OleDbConnectionStringBuilder
            {
                Provider = "Microsoft.ACE.OLEDB.12.0",
                DataSource = settingsPath
            };

            using var conn = new OleDbConnection(builder.ConnectionString);
            conn.Open();

            var tables = FindPictureFolderTables(conn);
            if (tables.Count == 0)
            {
                error = "No table in PWRSettings.mdb has a PictureFolder column.";
                return false;
            }

            foreach (var tableName in tables)
                WritePictureFolderToTable(conn, tableName, pictureFolder);

            return true;
        }
        catch (Exception ex)
        {
            error = ex.Message;
            return false;
        }
    }

    private void LoadDetails()
    {
        _isLoading = true;
        try
        {
            var settingsFolder = ReadPictureFolderFromSettings();
            var defaultFolder = !string.IsNullOrWhiteSpace(settingsFolder) ? settingsFolder : "Default";

            using var conn = OpenConnection(readOnly: true);
            var snapshot = DatabaseDetailsStorage.Read(conn);
            _hasExistingRow = snapshot.Exists.Values.Any(value => value);
            var r = DatabaseDetailsStorage.Columns.Select(column =>
                snapshot.Values.TryGetValue(column, out var value) ? value : null).ToArray();
            if (_hasExistingRow)
            {
                var idx = 0;

                _databaseTitle = ReadString(r, idx++, Path.GetFileName(Path.GetDirectoryName(_databasePath) ?? "") ?? "");
                _description = ReadString(r, idx++);
                _version = ReadString(r, idx++, _version);
                _author = ReadString(r, idx++);
                _pictureFolder = ReadNonEmptyString(r, idx++, defaultFolder);

                _gameStartMonth = ReadInt(r, idx++, DatabaseClassificationCatalog.DatabaseDetails.DefaultStartMonth);
                _gameStartYearText = ReadInt(r, idx++, 2026).ToString(CultureInfo.InvariantCulture);
                _restrictedAreas = ReadInt(r, idx++, DatabaseClassificationCatalog.DatabaseDetails.DefaultRestrictedAreas);
                _startDataVariance = ReadInt(r, idx++, DatabaseClassificationCatalog.DatabaseDetails.DefaultStartingDataVariance);
                _ppvRatingUnitText = ReadInt(r, idx++, 50000).ToString(CultureInfo.InvariantCulture);
                _tvRatingUnitText = ReadInt(r, idx++, 75000).ToString(CultureInfo.InvariantCulture);

                _backgroundLogos = ReadBool(r, idx++, true);
                _defaultBackdrop = ReadBool(r, idx++, true);
                _celebrityGeneration = ReadBool(r, idx++, true);

                var areaStatuses = new bool[Areas.Count];
                for (var i = 0; i < Areas.Count; i++)
                    areaStatuses[i] = ReadBool(r, idx++, AreaDefinitions[i].DefaultActive);

                for (var i = 0; i < Areas.Count; i++)
                {
                    var industry = ReadInt(r, idx++, DatabaseClassificationCatalog.DatabaseDetails.DefaultMarketCondition);
                    var economy = ReadInt(r, idx++, DatabaseClassificationCatalog.DatabaseDetails.DefaultMarketCondition);
                    var mens = ReadInt(r, idx++, DatabaseClassificationCatalog.DatabaseDetails.DefaultIndependentShowFrequency);
                    var womens = ReadInt(r, idx++, DatabaseClassificationCatalog.DatabaseDetails.DefaultIndependentShowFrequency);
                    Areas[i].LoadValues(areaStatuses[i], industry, economy, mens, womens);
                }

                _loadedGameStartMonth = _gameStartMonth;
                _loadedRestrictedAreas = _restrictedAreas;
                _loadedStartDataVariance = _startDataVariance;

                GameStartMonthOptions = DatabaseClassificationCatalog.WithPreservedCode(
                    DatabaseClassificationCatalog.DatabaseDetails.StartMonth, _gameStartMonth);
                RestrictedAreaOptions = DatabaseClassificationCatalog.WithPreservedCode(
                    DatabaseClassificationCatalog.DatabaseDetails.RestrictedAreas, _restrictedAreas);
                StartDataVarianceOptions = DatabaseClassificationCatalog.WithPreservedCode(
                    DatabaseClassificationCatalog.DatabaseDetails.StartingDataVariance, _startDataVariance);

                RefreshPictureFolderOptions(_pictureFolder);
                NotifyAll();
                _isDirty = false;
                Status = "Loaded database details.";
            }
            else
            {
                _hasExistingRow = false;
                _databaseTitle = Path.GetFileName(Path.GetDirectoryName(_databasePath) ?? "") ?? "";
                _pictureFolder = defaultFolder;
                RefreshPictureFolderOptions(_pictureFolder);
                NotifyAll();
                _isDirty = false;
                Status = "No existing Database Details row — defaults ready to save.";
            }

            // Snapshot the displayed values for changed-field saves, including empty split tables.
            _loadedDisplay = BuildValues(_databaseTitle.Trim(),
                short.Parse(_gameStartYearText, CultureInfo.InvariantCulture),
                int.Parse(_ppvRatingUnitText, CultureInfo.InvariantCulture),
                int.Parse(_tvRatingUnitText, CultureInfo.InvariantCulture));
            _loadedSnapshot = snapshot;
        }
        catch (Exception ex)
        {
            _loadedSnapshot = null;
            _loadedDisplay = null;
            Status = "Failed to load Database Details: " + ex.Message;
            PwrMessageBox.ShowError("Could not load Database Details.\n\n" + ex.Message, "Database Details");
        }
        finally
        {
            _isLoading = false;
            OnPropertyChanged(nameof(CanSave));
        }
    }

    private void SaveDetails()
    {
        if (_loadedSnapshot is not { } snapshot || _loadedDisplay is not { } loaded)
        {
            PwrMessageBox.ShowWarning("Database Details could not be loaded. Reopen it before saving.", "Database Details");
            return;
        }
        if (_description.Length > 5000)
        {
            PwrMessageBox.ShowWarning("The description cannot exceed 5,000 characters.", "Database Details");
            return;
        }
        var title = _databaseTitle.Trim();
        if (string.IsNullOrWhiteSpace(title))
        {
            PwrMessageBox.ShowWarning("Enter a Database Title before saving.", "Database Details");
            return;
        }

        if (!int.TryParse(_gameStartYearText.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var startYear) ||
            startYear < 1900 || startYear > 2100)
        {
            PwrMessageBox.ShowWarning("Enter a valid Game Start Year between 1900 and 2100.", "Database Details");
            return;
        }

        if (!int.TryParse(_ppvRatingUnitText.Trim().Replace(",", ""), NumberStyles.Integer, CultureInfo.InvariantCulture, out var ppvUnit) ||
            ppvUnit < 1)
        {
            PwrMessageBox.ShowWarning("Enter a valid PPV Rating Unit (positive whole number).", "Database Details");
            return;
        }

        if (!int.TryParse(_tvRatingUnitText.Trim().Replace(",", ""), NumberStyles.Integer, CultureInfo.InvariantCulture, out var tvUnit) ||
            tvUnit < 1)
        {
            PwrMessageBox.ShowWarning("Enter a valid TV Rating Unit (positive whole number).", "Database Details");
            return;
        }

        if (!IsValidOrPreserved(DatabaseClassificationCatalog.DatabaseDetails.StartMonth, _gameStartMonth, _loadedGameStartMonth))
        {
            PwrMessageBox.ShowWarning("Select an approved Game Start Month (January–December).", "Database Details");
            return;
        }

        if (!IsValidOrPreserved(DatabaseClassificationCatalog.DatabaseDetails.RestrictedAreas, _restrictedAreas, _loadedRestrictedAreas))
        {
            PwrMessageBox.ShowWarning("Select an approved Restricted Areas mode.", "Database Details");
            return;
        }

        if (!IsValidOrPreserved(DatabaseClassificationCatalog.DatabaseDetails.StartingDataVariance, _startDataVariance, _loadedStartDataVariance))
        {
            PwrMessageBox.ShowWarning("Select an approved Start Data Variance level.", "Database Details");
            return;
        }

        foreach (var area in Areas)
        {
            if (!IsValidOrPreserved(DatabaseClassificationCatalog.DatabaseDetails.MarketCondition, area.IndustryLevel, area.LoadedIndustryLevel))
            {
                PwrMessageBox.ShowWarning($"Select an approved Wrestling Industry level for {area.DisplayName}.", "Database Details");
                return;
            }
            if (!IsValidOrPreserved(DatabaseClassificationCatalog.DatabaseDetails.MarketCondition, area.EconomyLevel, area.LoadedEconomyLevel))
            {
                PwrMessageBox.ShowWarning($"Select an approved Economy level for {area.DisplayName}.", "Database Details");
                return;
            }
            if (!IsValidOrPreserved(DatabaseClassificationCatalog.DatabaseDetails.IndependentShowFrequency, area.MensIndyShows, area.LoadedMensIndyShows))
            {
                PwrMessageBox.ShowWarning($"Select an approved Men's Indy Shows frequency for {area.DisplayName}.", "Database Details");
                return;
            }
            if (!IsValidOrPreserved(DatabaseClassificationCatalog.DatabaseDetails.IndependentShowFrequency, area.WomensIndyShows, area.LoadedWomensIndyShows))
            {
                PwrMessageBox.ShowWarning($"Select an approved Women's Indy Shows frequency for {area.DisplayName}.", "Database Details");
                return;
            }
        }

        try
        {
            using var conn = OpenConnection(readOnly: false);
            var current = BuildValues(title, (short)startYear, ppvUnit, tvUnit);
            var changed = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
            foreach (var part in snapshot.Layout)
                foreach (var column in part.Columns)
                    if (!snapshot.Exists[part.Table] || !Equals(current[column], loaded[column]))
                        changed[column] = current[column];

            DatabaseDetailsStorage.Save(conn, snapshot, changed);
            _loadedDisplay = current;

            var selectedFolder = string.IsNullOrWhiteSpace(_pictureFolder) ? "Default" : _pictureFolder.Trim();
            if (!TryWritePictureFolderToSettings(selectedFolder, out var settingsError) && settingsError is not null)
                PwrMessageBox.ShowWarning($"Database Details was saved, but PWRSettings.mdb could not be updated.\n\n{settingsError}", "Database Details");

            // The screen closes after successful save; there is no second read that could misreport a committed save.
            _hasExistingRow = true;
            _databaseTitle = title;
            _pictureFolder = selectedFolder;
            _gameStartYearText = startYear.ToString(CultureInfo.InvariantCulture);
            _ppvRatingUnitText = ppvUnit.ToString(CultureInfo.InvariantCulture);
            _tvRatingUnitText = tvUnit.ToString(CultureInfo.InvariantCulture);
            _loadedGameStartMonth = _gameStartMonth;
            _loadedRestrictedAreas = _restrictedAreas;
            _loadedStartDataVariance = _startDataVariance;
            foreach (var area in Areas)
                area.MarkSaved();

            _isDirty = false;
            Status = "Database Details saved.";
        }
        catch (Exception ex)
        {
            Status = "Save failed: " + ex.Message;
            PwrMessageBox.ShowError("Could not save Database Details.\n\n" + ex.Message, "Database Details");
            return;
        }

        try { _onSaved?.Invoke(); }
        catch (Exception ex)
        {
            PwrMessageBox.ShowWarning("Database Details was saved, but the editor could not refresh.\n\n" + ex.Message, "Database Details");
        }
        _back();
    }

    private void CancelWithPrompt()
    {
        if (_isDirty && !PwrMessageBox.Confirm("Discard unsaved changes to Database Details?", "Unsaved Changes"))
            return;
        _back();
    }

    private bool IsValidOrPreserved(IReadOnlyList<WorkerOption> approved, int current, int? loaded)
        => current is >= 0 and <= 255 &&
            (DatabaseClassificationCatalog.Contains(approved, current) || (_hasExistingRow && loaded == current));

    private IReadOnlyDictionary<string, object?> BuildValues(string title, short startYear, int ppvUnit, int tvUnit)
    {
        var values = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase)
        {
            ["DatabaseTitle"] = title,
            ["Description"] = _description ?? "",
            ["Version"] = _version.Trim(),
            ["Author"] = _author.Trim(),
            ["PictureFolder"] = string.IsNullOrWhiteSpace(_pictureFolder) ? "Default" : _pictureFolder.Trim(),
            ["GameStartMonth"] = (byte)_gameStartMonth,
            ["GameStartYear"] = startYear,
            ["RestrictedAreas"] = (byte)_restrictedAreas,
            ["StartDataVariance"] = (byte)_startDataVariance,
            ["PPVRatingUnit"] = ppvUnit,
            ["TVRatingUnit"] = tvUnit,
            ["BackgroundLogos"] = _backgroundLogos,
            ["DefaultBackdrop"] = _defaultBackdrop,
            ["CelebrityGeneration"] = _celebrityGeneration
        };
        foreach (var area in Areas)
        {
            values[area.ColumnPrefix + "AreaStatus"] = area.IsActive;
            values[area.ColumnPrefix + "IndustryLevel"] = (byte)area.IndustryLevel;
            values[area.ColumnPrefix + "EconomyLevel"] = (byte)area.EconomyLevel;
            values[area.ColumnPrefix + "MensIndyShows"] = (byte)area.MensIndyShows;
            values[area.ColumnPrefix + "WomensIndyShows"] = (byte)area.WomensIndyShows;
        }
        return values;
    }

    private void NotifyAll()
    {
        OnPropertyChanged(nameof(DatabaseTitle));
        OnPropertyChanged(nameof(Version));
        OnPropertyChanged(nameof(Author));
        OnPropertyChanged(nameof(PictureFolder));
        OnPropertyChanged(nameof(Description));
        OnPropertyChanged(nameof(GameStartMonth));
        OnPropertyChanged(nameof(GameStartYearText));
        OnPropertyChanged(nameof(RestrictedAreas));
        OnPropertyChanged(nameof(StartDataVariance));
        OnPropertyChanged(nameof(PpvRatingUnitText));
        OnPropertyChanged(nameof(TvRatingUnitText));
        OnPropertyChanged(nameof(BackgroundLogos));
        OnPropertyChanged(nameof(DefaultBackdrop));
        OnPropertyChanged(nameof(CelebrityGeneration));
    }

    private void MarkDirty()
    {
        if (!_isLoading) _isDirty = true;
    }

    private static string ReadString(object?[] r, int idx, string fallback = "")
        => r[idx] is null ? fallback : Convert.ToString(r[idx], CultureInfo.InvariantCulture) ?? fallback;

    private static string ReadNonEmptyString(object?[] r, int idx, string fallback)
    {
        if (r[idx] is null) return fallback;
        var text = Convert.ToString(r[idx], CultureInfo.InvariantCulture)?.Trim();
        return string.IsNullOrWhiteSpace(text) ? fallback : text;
    }

    private static int ReadInt(object?[] r, int idx, int fallback)
        => r[idx] is null ? fallback : Convert.ToInt32(r[idx], CultureInfo.InvariantCulture);

    private static bool ReadBool(object?[] r, int idx, bool fallback)
        => r[idx] is null ? fallback : Convert.ToBoolean(r[idx], CultureInfo.InvariantCulture);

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