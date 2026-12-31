using PWR.Database;
using PWR.Services;
using PWR.Views;
using System;
using System.Collections.Generic;
using System.Data.OleDb;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows.Input;

namespace PWR.ViewModels;

public sealed record GameAreaBadgeItem(string Name, bool IsActive);

public sealed class DatabaseCardItem : ViewModelBase
{
    private bool _isActive;

    public EditorDatabase Database { get; }
    public string DisplayTitle { get; }
    public string Author { get; }
    public string Version { get; }
    public string StartDateFull { get; }
    public string StartDateShort { get; }
    public string PictureFolder { get; }
    public string Description { get; }
    public string DatabaseFileName { get; }
    public string RestrictedAreasText { get; }
    public string StartVarianceText { get; }
    public string CelebrityGenText { get; }
    public IReadOnlyList<GameAreaBadgeItem> GameAreas { get; }
    public int ActiveAreaCount { get; }
    public string ActiveAreasHeader => $"Active Game Areas ({ActiveAreaCount} of {GameAreas.Count} Enabled)";
    public string ActiveAreasPopupHeader => $"Active Areas ({ActiveAreaCount} of {GameAreas.Count})";
    public string ActiveAreasCsv { get; }

    public int CompaniesCount { get; }
    public int WorkersCount { get; }
    public int TitleBeltsCount { get; }
    public int EventsAndTvCount { get; }
    public int BroadcastersCount { get; }
    public int TagTeamsCount { get; }
    public int StablesCount { get; }
    public int VenuesCount { get; }

    public string CardSubtitleFull => $"v{Version}  •  {StartDateShort}  •  Author: {Author}";
    public string CardSubtitleCompact => $"v{Version}  •  {StartDateShort}";
    public string MetadataStrip =>
        $"Database File: {DatabaseFileName}   •   Restricted Areas: {RestrictedAreasText}   •   Start Variance: {StartVarianceText}   •   Celebrity Gen: {CelebrityGenText}";
    public string PopupCountsStrip =>
        $"{CompaniesCount:N0} Companies  •  {WorkersCount:N0} Workers  •  {TitleBeltsCount:N0} Titles  •  {BroadcastersCount:N0} Broadcasters";

    public bool IsActive
    {
        get => _isActive;
        set => Set(ref _isActive, value);
    }

    public DatabaseCardItem(
        EditorDatabase database,
        string displayTitle,
        string author,
        string version,
        string startDateFull,
        string startDateShort,
        string pictureFolder,
        string description,
        string restrictedAreasText,
        string startVarianceText,
        string celebrityGenText,
        IReadOnlyList<GameAreaBadgeItem> gameAreas,
        int companiesCount,
        int workersCount,
        int titleBeltsCount,
        int eventsAndTvCount,
        int broadcastersCount,
        int tagTeamsCount,
        int stablesCount,
        int venuesCount,
        bool isActive)
    {
        Database = database;
        DisplayTitle = displayTitle;
        Author = author;
        Version = version;
        StartDateFull = startDateFull;
        StartDateShort = startDateShort;
        PictureFolder = pictureFolder;
        Description = description;
        DatabaseFileName = Path.GetFileName(database.DefaultDatabasePath);
        RestrictedAreasText = restrictedAreasText;
        StartVarianceText = startVarianceText;
        CelebrityGenText = celebrityGenText;
        GameAreas = gameAreas;
        ActiveAreaCount = gameAreas.Count(a => a.IsActive);
        ActiveAreasCsv = ActiveAreaCount == 0
            ? "None enabled"
            : string.Join(", ", gameAreas.Where(a => a.IsActive).Select(a => a.Name));
        CompaniesCount = companiesCount;
        WorkersCount = workersCount;
        TitleBeltsCount = titleBeltsCount;
        EventsAndTvCount = eventsAndTvCount;
        BroadcastersCount = broadcastersCount;
        TagTeamsCount = tagTeamsCount;
        StablesCount = stablesCount;
        VenuesCount = venuesCount;
        _isActive = isActive;
    }
}

public sealed class DatabaseSelectorViewModel : ViewModelBase
{
    private static readonly (string Label, string Column)[] AreaColumns =
    {
        ("USA", "USAAreaStatus"),
        ("Canada", "CanadaAreaStatus"),
        ("Mexico", "MexicoAreaStatus"),
        ("British Isles", "BritishIslesAreaStatus"),
        ("Europe", "EuropeAreaStatus"),
        ("Japan", "JapanAreaStatus"),
        ("India", "IndiaAreaStatus"),
        ("Oceania", "OceaniaAreaStatus"),
        ("South America", "SouthAmericaAreaStatus"),
        ("Africa", "AfricaAreaStatus"),
        ("Continental Asia", "ContinentalAsiaAreaStatus")
    };

    private static readonly string[] FullMonths =
    {
        "January", "February", "March", "April", "May", "June",
        "July", "August", "September", "October", "November", "December"
    };

    private static readonly string[] ShortMonths =
    {
        "Jan", "Feb", "Mar", "Apr", "May", "Jun",
        "Jul", "Aug", "Sep", "Oct", "Nov", "Dec"
    };


    private readonly EditorDatabaseService _databaseService;
    private readonly Func<EditorDatabase?> _createDatabase;
    private readonly Action<EditorDatabase>? _onDatabaseSelected;
    private readonly DiagnosticLog _log;

    private List<DatabaseCardItem> _allDatabases = new();
    private IReadOnlyList<DatabaseCardItem> _filteredDatabases = Array.Empty<DatabaseCardItem>();
    private DatabaseCardItem? _selectedDatabase;
    private string _searchText = "";
    private string _activeFolderPath = "";

    public IReadOnlyList<DatabaseCardItem> FilteredDatabases
    {
        get => _filteredDatabases;
        private set => Set(ref _filteredDatabases, value);
    }

    public DatabaseCardItem? SelectedDatabase
    {
        get => _selectedDatabase;
        set
        {
            if (Set(ref _selectedDatabase, value))
                OnPropertyChanged(nameof(HasSelection));
        }
    }

    public string SearchText
    {
        get => _searchText;
        set
        {
            if (Set(ref _searchText, value ?? ""))
                ApplyFilter();
        }
    }

    public bool HasSelection => _selectedDatabase is not null;

    public string DatabaseCountText =>
        $"Showing {_filteredDatabases.Count} installed database{(_filteredDatabases.Count == 1 ? "" : "s")}";

    public ICommand BackCommand { get; }
    public ICommand NewDatabaseCommand { get; }
    public ICommand DuplicateDatabaseCommand { get; }
    public ICommand DeleteDatabaseCommand { get; }
    public ICommand SelectDatabaseCommand { get; }

    public Action<bool>? RequestClosePopup { get; set; }

    public DatabaseSelectorViewModel(
        EditorDatabaseService databaseService,
        Func<EditorDatabase?> createDatabase,
        ICommand backCommand,
        DiagnosticLog log,
        Action<EditorDatabase>? onDatabaseSelected = null)
    {
        _databaseService = databaseService;
        _createDatabase = createDatabase;
        _log = log;
        _onDatabaseSelected = onDatabaseSelected;

        BackCommand = backCommand;
        NewDatabaseCommand = new RelayCommand(CreateNewDatabase);
        DuplicateDatabaseCommand = new RelayCommand(DuplicateSelectedDatabase);
        DeleteDatabaseCommand = new RelayCommand(DeleteSelectedDatabase);
        SelectDatabaseCommand = new RelayCommand(CommitSelectedDatabase);

        _activeFolderPath = LoadSavedActiveDatabasePath();
    }

    public static string LoadSavedActiveDatabasePath()
    {
        var installed = new EditorDatabaseService().ListDatabases();
        var name = GameSelectionSettings.ResolveDatabase(candidate => installed.Any(db =>
            string.Equals(db.Name, candidate, StringComparison.OrdinalIgnoreCase)));
        return installed.FirstOrDefault(db => string.Equals(db.Name, name, StringComparison.OrdinalIgnoreCase))?.FolderPath ?? "";
    }

    public static void SaveActiveDatabasePath(string folderPath)
    {
        var name = string.IsNullOrWhiteSpace(folderPath) ? "" : Path.GetFileName(Path.TrimEndingDirectorySeparator(folderPath));
        GameSelectionSettings.SelectDatabase(name);
    }

    public void Refresh(string? preferredFolderPath = null)
    {
        preferredFolderPath ??= _selectedDatabase?.Database.FolderPath;
        _activeFolderPath = LoadSavedActiveDatabasePath();
        var installed = _databaseService.ListDatabases();

        var list = new List<DatabaseCardItem>(installed.Count);
        foreach (var db in installed)
        {
            var isActive = string.Equals(db.FolderPath, _activeFolderPath, StringComparison.OrdinalIgnoreCase);
            list.Add(BuildCard(db, isActive));
        }

        _allDatabases = list;
        ApplyFilter(preferredFolderPath);
    }

    private void ApplyFilter(string? preferredFolderPath = null)
    {
        var q = _searchText.Trim();
        var filtered = string.IsNullOrEmpty(q)
            ? _allDatabases.ToArray()
            : _allDatabases.Where(d =>
                d.DisplayTitle.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                d.Database.Name.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                d.Author.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                d.Version.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                d.StartDateFull.Contains(q, StringComparison.OrdinalIgnoreCase)).ToArray();

        FilteredDatabases = filtered;
        OnPropertyChanged(nameof(DatabaseCountText));

        var targetPath = preferredFolderPath ?? _selectedDatabase?.Database.FolderPath ?? _activeFolderPath;
        SelectedDatabase = filtered.FirstOrDefault(d =>
            string.Equals(d.Database.FolderPath, targetPath, StringComparison.OrdinalIgnoreCase))
            ?? filtered.FirstOrDefault();
    }

    private void CreateNewDatabase()
    {
        var created = _createDatabase();
        if (created is null) return;
        Refresh(created.FolderPath);
    }

    private void DuplicateSelectedDatabase()
    {
        if (_selectedDatabase is null) return;
        var source = _selectedDatabase.Database;

        try
        {
            var parent = Path.GetDirectoryName(source.FolderPath) ?? GamePaths.Database;
            var baseName = source.Name + " (Copy)";
            var candidateName = baseName;
            var suffix = 2;
            while (Directory.Exists(Path.Combine(parent, candidateName)))
                candidateName = $"{source.Name} (Copy {suffix++})";

            var destFolder = Path.Combine(parent, candidateName);
            CopyDirectoryRecursive(source.FolderPath, destFolder);
            Refresh(destFolder);
            PwrMessageBox.ShowMessage($"Duplicated '{source.Name}' to '{candidateName}'.", "Duplicate Database");
        }
        catch (Exception ex)
        {
            _log.Write("Unable to duplicate database", ex);
            PwrMessageBox.ShowError("Unable to duplicate database.\n\n" + ex.Message, "Duplicate Database");
        }
    }

    private void DeleteSelectedDatabase()
    {
        if (_selectedDatabase is null) return;
        var target = _selectedDatabase.Database;

        if (!PwrMessageBox.Confirm(
            $"Permanently delete the database '{target.Name}' and all files inside its folder?\n\nThis cannot be undone.",
            "Delete Database"))
            return;

        try
        {
            if (string.Equals(_activeFolderPath, target.FolderPath, StringComparison.OrdinalIgnoreCase))
            {
                SaveActiveDatabasePath("");
                _activeFolderPath = "";
            }

            OleDbConnection.ReleaseObjectPool();
            if (Directory.Exists(target.FolderPath))
                Directory.Delete(target.FolderPath, recursive: true);

            Refresh();
        }
        catch (Exception ex)
        {
            _log.Write("Unable to delete database", ex);
            PwrMessageBox.ShowError("Unable to delete database.\n\n" + ex.Message, "Delete Database");
        }
    }

    private void CommitSelectedDatabase()
    {
        if (_selectedDatabase is null) return;

        try { SaveActiveDatabasePath(_selectedDatabase.Database.FolderPath); }
        catch (Exception ex)
        {
            _log.Write("Unable to save active database", ex);
            PwrMessageBox.ShowError("Unable to save active database in PWRSettings.mdb.\n\n" + ex.Message, "Database Selector");
            return;
        }
        _activeFolderPath = _selectedDatabase.Database.FolderPath;

        foreach (var item in _allDatabases)
            item.IsActive = string.Equals(item.Database.FolderPath, _activeFolderPath, StringComparison.OrdinalIgnoreCase);

        _onDatabaseSelected?.Invoke(_selectedDatabase.Database);

        if (RequestClosePopup is not null)
            RequestClosePopup(true);
        else
            PwrMessageBox.ShowMessage($"Active database set to '{_selectedDatabase.DisplayTitle}'.", "Database Selector");
    }

    private DatabaseCardItem BuildCard(EditorDatabase db, bool isActive)
    {
        var title = db.Name;
        var author = "Unknown";
        var version = "1.0.0";
        var startMonth = 1;
        var startYear = 2026;
        var pictureFolder = "Default";
        var description = "No description provided for this database.";
        var restrictedAreas = "Standard";
        var startVariance = "None";
        var celebrityGen = "Disabled";
        var areaBadges = AreaColumns.Select(a => new GameAreaBadgeItem(a.Label, false)).ToList();

        int companies = 0, workers = 0, titles = 0, eventsTv = 0, broadcasters = 0, tagTeams = 0, stables = 0, venues = 0;

        try
        {
            var builder = new OleDbConnectionStringBuilder
            {
                Provider = "Microsoft.ACE.OLEDB.12.0",
                DataSource = db.DefaultDatabasePath
            };
            builder["Mode"] = "Read";

            using var conn = new OleDbConnection(builder.ConnectionString);
            conn.Open();

            pictureFolder = PicturePack.ReadConfiguredName(conn);

            // Read tblInfo metadata
            try
            {
                using var cmd = conn.CreateCommand();
                cmd.CommandText = "SELECT TOP 1 * FROM [tblInfo]";
                using var r = cmd.ExecuteReader();
                if (r.Read())
                {
                    var cols = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
                    for (var i = 0; i < r.FieldCount; i++)
                        cols[r.GetName(i)] = i;

                    string ReadStr(string col, string fallback)
                    {
                        if (!cols.TryGetValue(col, out var idx) || r.IsDBNull(idx)) return fallback;
                        var val = Convert.ToString(r.GetValue(idx), CultureInfo.InvariantCulture)?.Trim();
                        return string.IsNullOrWhiteSpace(val) ? fallback : val;
                    }

                    int ReadInt(string col, int fallback)
                    {
                        if (!cols.TryGetValue(col, out var idx) || r.IsDBNull(idx)) return fallback;
                        try { return Convert.ToInt32(r.GetValue(idx), CultureInfo.InvariantCulture); }
                        catch { return fallback; }
                    }

                    bool ReadBool(string col, bool fallback)
                    {
                        if (!cols.TryGetValue(col, out var idx) || r.IsDBNull(idx)) return fallback;
                        try { return Convert.ToBoolean(r.GetValue(idx), CultureInfo.InvariantCulture); }
                        catch
                        {
                            return ReadInt(col, fallback ? 1 : 0) != 0;
                        }
                    }

                    title = ReadStr("DatabaseTitle", db.Name);
                    author = ReadStr("Author", "Unknown");
                    version = ReadStr("Version", "1.0.0");
                    description = ReadStr("Description", "No description provided for this database.");
                    startMonth = Math.Clamp(ReadInt("GameStartMonth", 1), 1, 12);
                    startYear = ReadInt("GameStartYear", 2026);
                    if (startYear < 1900 || startYear > 2200) startYear = 2026;

                    restrictedAreas = ReadInt("RestrictedAreas", 0) switch
                    {
                        0 => "Standard",
                        1 => "Relaxed",
                        2 => "Strict",
                        _ => "Standard"
                    };

                    startVariance = ReadInt("StartDataVariance", 0) switch
                    {
                        0 => "None",
                        1 => "Small (±5%)",
                        2 => "Medium (±10%)",
                        3 => "Large (±15%)",
                        _ => "Standard"
                    };

                    celebrityGen = ReadBool("CelebrityGeneration", false) ? "Enabled" : "Disabled";

                    areaBadges = AreaColumns
                        .Select(a => new GameAreaBadgeItem(a.Label, ReadInt(a.Column, 0) > 0))
                        .ToList();
                }
            }
            catch { }

            companies = SafeCount(conn, "tblCompany");
            workers = SafeCount(conn, "tblWorker");
            titles = SafeCount(conn, "tblTitleBelt");
            eventsTv = SafeCount(conn, "tblEvent") + SafeCount(conn, "tblTVShow");
            broadcasters = SafeCount(conn, "tblBroadcaster");
            tagTeams = SafeCount(conn, "tblTagTeam");
            stables = SafeCount(conn, "tblStable");
            venues = SafeCount(conn, "tblVenuesAndLocations");
        }
        catch (Exception ex)
        {
            _log.Write($"Unable to read metadata for database '{db.Name}'", ex);
        }

        var fullStart = $"{FullMonths[startMonth - 1]} {startYear}";
        var shortStart = $"{ShortMonths[startMonth - 1]} {startYear}";

        return new DatabaseCardItem(
            db, title, author, version, fullStart, shortStart, pictureFolder, description,
            restrictedAreas, startVariance, celebrityGen, areaBadges,
            companies, workers, titles, eventsTv, broadcasters, tagTeams, stables, venues, isActive);
    }

    private static int SafeCount(OleDbConnection conn, string tableName)
    {
        try
        {
            using var cmd = conn.CreateCommand();
            cmd.CommandText = $"SELECT COUNT(*) FROM [{tableName}]";
            var val = cmd.ExecuteScalar();
            return val is null || val == DBNull.Value ? 0 : Convert.ToInt32(val, CultureInfo.InvariantCulture);
        }
        catch
        {
            return 0;
        }
    }

    private static void CopyDirectoryRecursive(string sourceDir, string destDir)
    {
        Directory.CreateDirectory(destDir);
        foreach (var file in Directory.GetFiles(sourceDir))
        {
            var destFile = Path.Combine(destDir, Path.GetFileName(file));
            File.Copy(file, destFile, overwrite: true);
        }
        foreach (var dir in Directory.GetDirectories(sourceDir))
        {
            var destSub = Path.Combine(destDir, Path.GetFileName(dir));
            CopyDirectoryRecursive(dir, destSub);
        }
    }
}