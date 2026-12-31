using PWR.Database;
using System;
using System.Collections.Generic;
using System.Data;
using System.Data.OleDb;
using System.Globalization;
using System.IO;
using System.Linq;

namespace PWR.Services;

public sealed record SavedGameInfo(
    string SaveName,
    string DatabaseFolderName,
    string SaveFolderPath,
    string SaveDatabasePath,
    string RelativePathDisplay,
    bool IsValid,
    string ValidityHeadline,
    bool HasRecoveryFile,
    string RecoveryStatusText,
    string DatabaseTitle,
    string DatabaseLineText,
    string GameDateLineText,
    string CardSubtitle,
    string LastAccessedText,
    string PlayerSummaryText,
    string WorkersSummaryText,
    string CompaniesSummaryText,
    string ActiveAreasSummaryText,
    DateTime LastAccessedUtc);

public static class LoadGameService
{
    private static readonly Dictionary<int, string> AreaNamesById = new()
    {
        [1] = "USA",
        [2] = "Canada",
        [3] = "Mexico",
        [4] = "British Isles",
        [5] = "Europe",
        [6] = "Japan",
        [7] = "India",
        [8] = "Oceania",
        [9] = "South America",
        [10] = "Africa",
        [11] = "Continental Asia"
    };

    internal sealed record SaveFolder(string DatabaseName, string SaveName, string FolderPath);

    public static IReadOnlyList<SavedGameInfo> DiscoverSaves(string? activeDatabasePath) =>
        DiscoverSaveFolders(GamePaths.Database, activeDatabasePath)
            .Select(folder => InspectSaveFolder(folder.DatabaseName, folder.SaveName, folder.FolderPath))
            .OrderByDescending(s => s.LastAccessedUtc)
            .ThenBy(s => s.SaveName, StringComparer.OrdinalIgnoreCase)
            .ThenBy(s => s.SaveDatabasePath, StringComparer.OrdinalIgnoreCase)
            .ToList();

    internal static IReadOnlyList<SaveFolder> DiscoverSaveFolders(
        string databaseRoot, string? activeDatabasePath)
    {
        // A selected database owns its own SaveGames directory. Never enumerate
        // sibling database folders, old shared save locations or build output.
        var databaseFolder = ResolveSelectedDatabaseFolder(databaseRoot, activeDatabasePath);
        if (databaseFolder is null) return Array.Empty<SaveFolder>();

        var saveGames = Path.Combine(databaseFolder, SaveDatabase.FolderName);
        if (!Directory.Exists(saveGames)) return Array.Empty<SaveFolder>();

        var databaseName = Path.GetFileName(databaseFolder);
        return Directory.EnumerateDirectories(saveGames)
            .Where(path => !Path.GetFileName(path).StartsWith(".pwr-save-", StringComparison.OrdinalIgnoreCase))
            .Select(path => new SaveFolder(databaseName, Path.GetFileName(path), Path.GetFullPath(path)))
            .ToList();
    }

    private static string? ResolveSelectedDatabaseFolder(string databaseRoot, string? activeDatabasePath)
    {
        if (string.IsNullOrWhiteSpace(activeDatabasePath)) return null;
        var selected = Path.TrimEndingDirectorySeparator(Path.GetFullPath(activeDatabasePath));
        if (File.Exists(selected))
        {
            if (!Path.GetFileName(selected).Equals("PWRDefault.mdb", StringComparison.OrdinalIgnoreCase))
                return null;
            selected = Path.GetDirectoryName(selected)!;
        }

        var folder = new DirectoryInfo(selected);
        if (!SaveDatabase.SamePath(folder.Parent?.FullName, databaseRoot)
            || folder.Name.StartsWith(".pwr-", StringComparison.OrdinalIgnoreCase)
            || !File.Exists(Path.Combine(selected, "PWRDefault.mdb")))
            return null;
        return selected;
    }

    internal static bool BelongsToSelectedDatabase(
        string databaseRoot, string? activeDatabasePath, SavedGameInfo save)
    {
        var databaseFolder = ResolveSelectedDatabaseFolder(databaseRoot, activeDatabasePath);
        if (databaseFolder is null) return false;
        var expectedSaveFolder = Path.Combine(databaseFolder, SaveDatabase.FolderName,
            EditorDatabaseService.ValidateDatabaseName(save.SaveName));
        return SaveDatabase.SamePath(expectedSaveFolder, save.SaveFolderPath)
            && SaveDatabase.SamePath(SaveDatabase.PathForFolder(expectedSaveFolder), save.SaveDatabasePath);
    }

    public static SavedGameInfo InspectSaveFolder(string dbFolderName, string saveName, string saveFolderPath)
    {
        saveFolderPath = Path.GetFullPath(saveFolderPath);
        var mdbPath = SaveDatabase.PathForFolder(saveFolderPath);
        var relPath = saveFolderPath;

        var recoveryPath = GetRecoveryFilePath(saveFolderPath);
        var hasRecovery = recoveryPath is not null;
        var recoveryText = hasRecovery
            ? "A recovery file is available for this save game."
            : "There is not currently a recovery file available for this save game.";

        if (!File.Exists(mdbPath))
        {
            var dirTime = Directory.GetLastWriteTime(saveFolderPath);
            return new SavedGameInfo(
                saveName,
                dbFolderName,
                saveFolderPath,
                mdbPath,
                $"The files for this game are found in {relPath}.",
                false,
                $"'{saveName}' is missing PWRsave.mdb and cannot be loaded.",
                hasRecovery,
                recoveryText,
                dbFolderName,
                $"Database folder: {dbFolderName}",
                "No valid save database was found in this folder.",
                $"{dbFolderName} • Missing PWRsave.mdb",
                $"The folder was last modified at {dirTime:HH:mm, dddd dd MMMM yyyy}.",
                "Player data unavailable.",
                "Worker data unavailable.",
                "Company data unavailable.",
                "Active game world data unavailable.",
                dirTime.ToUniversalTime());
        }

        var lastWrite = File.GetLastWriteTime(mdbPath);
        var dbTitle = dbFolderName;
        var version = "1.00";
        var author = "PWR Dev Team";
        var startMonth = 1;
        var startYear = 0;
        DateTime? currentGameDate = null;
        var playerSummary = "No player assignment has been recorded in this save.";
        var activeWorkers = 0;
        var totalWorkers = 0;
        var activeCompanies = 0;
        var totalCompanies = 0;
        var activeAreas = new List<string>();
        var valid = true;
        string? readError = null;

        try
        {
            using var conn = SaveDatabase.Open(mdbPath, readOnly: true);
            var schema = InspectTables(conn);
            foreach (var required in new[] { "tblWorker", "tblCompany", "tblGameAreaStatus" })
                if (!schema.ContainsKey(required))
                    throw new InvalidDataException($"The save database is missing {required}.");

            foreach (var infoTable in new[] { "tblDatabaseInfo", "tblInfo", "tblDatabaseDetails" })
            {
                if (!schema.ContainsKey(infoTable)) continue;
                using var cmd = conn.CreateCommand();
                cmd.CommandText = $"SELECT TOP 1 * FROM [{infoTable}]";
                using var r = cmd.ExecuteReader();
                if (r.Read())
                {
                    var cols = Enumerable.Range(0, r.FieldCount)
                        .ToDictionary(i => r.GetName(i), i => i, StringComparer.OrdinalIgnoreCase);

                    if (cols.TryGetValue("DatabaseTitle", out var ti) && !r.IsDBNull(ti))
                    {
                        var val = AsString(r.GetValue(ti)).Trim();
                        if (!string.IsNullOrWhiteSpace(val)) dbTitle = val;
                    }
                    foreach (var vCol in new[] { "Version", "DatabaseVersion", "DBVersion" })
                    {
                        if (cols.TryGetValue(vCol, out var vi) && !r.IsDBNull(vi))
                        {
                            var val = AsString(r.GetValue(vi)).Trim();
                            if (!string.IsNullOrWhiteSpace(val)) { version = val; break; }
                        }
                    }
                    foreach (var aCol in new[] { "Author", "DatabaseAuthor", "Creator" })
                    {
                        if (cols.TryGetValue(aCol, out var ai) && !r.IsDBNull(ai))
                        {
                            var val = AsString(r.GetValue(ai)).Trim();
                            if (!string.IsNullOrWhiteSpace(val)) { author = val; break; }
                        }
                    }
                    if (cols.TryGetValue("GameStartMonth", out var mi) && !r.IsDBNull(mi))
                    {
                        var m = AsInt(r.GetValue(mi));
                        if (m is >= 1 and <= 12) startMonth = m;
                    }
                    if (cols.TryGetValue("GameStartYear", out var yi) && !r.IsDBNull(yi))
                    {
                        var y = AsInt(r.GetValue(yi));
                        if (y is >= 1900 and <= 2100) startYear = y;
                    }
                }
                break;
            }

            // Use the selected save's clock, not the active editor's start date.
            var clock = SaveDatabase.ReadClock(conn);
            if (clock.StartDate is DateTime start)
            {
                startMonth = start.Month;
                startYear = start.Year;
            }
            currentGameDate = clock.RecordedCurrentDate;
            if (clock.CurrentDate is null)
                throw new InvalidDataException("The save does not contain a valid game date.");

            if (schema.ContainsKey("tblPlayerInfo"))
            {
                var savedPlayers = new List<(int WorkerUid, int CompanyUid, int RoleCode, string PlayerName)>();
                using (var cmd = conn.CreateCommand())
                {
                    cmd.CommandText = "SELECT * FROM [tblPlayerInfo]";
                    using var r = cmd.ExecuteReader();
                    while (r.Read())
                    {
                        var name = AsString(ReadColumn(r, "PlayerName")).Trim();
                        if (name.Length == 0) name = AsString(ReadColumn(r, "Name")).Trim();
                        savedPlayers.Add((AsInt(ReadColumn(r, "WorkerUID")),
                            AsInt(ReadColumn(r, "CompanyUID")), AsInt(ReadColumn(r, "Role")), name));
                    }
                }
                // Resolve worker and company names after closing the player reader.
                // ACE/OleDb cannot reliably execute nested commands on an active reader.
                var descriptions = new List<string>();
                foreach (var saved in savedPlayers)
                {
                    var playerName = saved.PlayerName;
                    if (playerName.Length == 0 && saved.WorkerUid > 0 && schema.ContainsKey("tblWorker"))
                        playerName = FindName(conn, "tblWorker", "WorkerUID", saved.WorkerUid);
                    if (playerName.Length == 0)
                        playerName = saved.WorkerUid > 0 ? $"Worker #{saved.WorkerUid}" : "Unknown player";
                    var roleText = saved.RoleCode switch
                    {
                        0 => "Unemployed",
                        1 => "Owner",
                        2 => "Head Booker",
                        _ => "Unknown role"
                    };
                    var companyName = saved.CompanyUid > 0 && schema.ContainsKey("tblCompany")
                        ? FindName(conn, "tblCompany", "FedUID", saved.CompanyUid) : "";
                    descriptions.Add(saved.RoleCode == 0 ? $"{playerName}: Unemployed"
                        : companyName.Length > 0 ? $"{playerName}: {roleText} of {companyName}"
                        : $"{playerName}: {roleText} (company reference {saved.CompanyUid})");
                }
                if (descriptions.Count > 0)
                    playerSummary = string.Join("; ", descriptions);
            }

            if (schema.TryGetValue("tblWorker", out var wCols))
            {
                totalWorkers = CountRows(conn, "SELECT COUNT(*) FROM [tblWorker]");
                if (wCols.Contains("Active") && wCols.Contains("Deceased"))
                    activeWorkers = CountRows(conn, "SELECT COUNT(*) FROM [tblWorker] WHERE [Active] <> 0 AND ([Deceased] = 0 OR [Deceased] IS NULL)");
                else if (wCols.Contains("Active"))
                    activeWorkers = CountRows(conn, "SELECT COUNT(*) FROM [tblWorker] WHERE [Active] <> 0");
                else
                    activeWorkers = totalWorkers;
            }

            if (schema.TryGetValue("tblCompany", out var cCols))
            {
                totalCompanies = CountRows(conn, "SELECT COUNT(*) FROM [tblCompany]");
                activeCompanies = cCols.Contains("CompanyClosed")
                    ? CountRows(conn, "SELECT COUNT(*) FROM [tblCompany] WHERE [CompanyClosed] IS NULL")
                    : totalCompanies;
            }

            if (schema.TryGetValue("tblGameAreaStatus", out var aCols) && aCols.Contains("AreaUID") && aCols.Contains("ActiveArea"))
            {
                using var cmd = conn.CreateCommand();
                cmd.CommandText = "SELECT [AreaUID], [ActiveArea] FROM [tblGameAreaStatus] ORDER BY [AreaUID]";
                using var r = cmd.ExecuteReader();
                while (r.Read())
                {
                    if (r.IsDBNull(0) || r.IsDBNull(1)) continue;
                    var uid = AsInt(r.GetValue(0));
                    if (AsBool(r.GetValue(1)) && AreaNamesById.TryGetValue(uid, out var areaName))
                        activeAreas.Add(areaName);
                }
            }
        }
        catch (Exception ex)
        {
            valid = false;
            readError = ex.Message;
        }

        DateTime? startDate = startYear >= 1900 ? new DateTime(startYear, startMonth, 1) : null;
        var displayDate = currentGameDate ?? startDate;
        var shortDate = displayDate?.ToString("ddd dd MMM yyyy", CultureInfo.InvariantCulture) ?? "Date unavailable";
        var fullDate = displayDate?.ToString("dddd dd MMMM yyyy", CultureInfo.InvariantCulture) ?? "unavailable";
        var startMonthYear = startDate?.ToString("MMMM yyyy", CultureInfo.InvariantCulture) ?? "unavailable";
        var gameDateDescription = currentGameDate is DateTime
            ? $"The current game date is {fullDate}. It started in {startMonthYear}."
            : $"No current game date is recorded. The database starts in {startMonthYear}.";

        var areasDisplay = activeAreas.Count > 0
            ? string.Join(", ", activeAreas)
            : "All configured game areas";

        return new SavedGameInfo(
            saveName,
            dbFolderName,
            saveFolderPath,
            mdbPath,
            $"The files for this game are found in {relPath}.",
            valid,
            valid
                ? $"'{saveName}' is a valid save game and can be continued."
                : $"'{saveName}' could not be read: {readError}",
            hasRecovery,
            recoveryText,
            dbTitle,
            $"It is based on the {dbTitle} database, version {version}, by {author}.",
            gameDateDescription,
            $"{dbTitle} • {shortDate}",
            $"The game was last accessed at {lastWrite:HH:mm, dddd dd MMMM yyyy}.",
            playerSummary,
            $"There are {activeWorkers:N0} workers active and {totalWorkers:N0} in total.",
            $"There are {activeCompanies:N0} companies active and {totalCompanies:N0} in total.",
            $"The active game world is made up of {areasDisplay}.",
            lastWrite.ToUniversalTime());
    }

    public static string? GetRecoveryFilePath(string saveFolderPath)
    {
        var candidates = new[]
        {
            Path.Combine(saveFolderPath, "Backup", "PWRsave.mdb"),
            Path.Combine(saveFolderPath, "Recovery", "PWRsave.mdb"),
            Path.Combine(saveFolderPath, "PWRsave.bak")
        };
        return candidates.FirstOrDefault(File.Exists);
    }

    public static string RenameSave(SavedGameInfo save, string newName)
    {
        var trimmed = EditorDatabaseService.ValidateDatabaseName(newName);
        var parent = Path.GetDirectoryName(save.SaveFolderPath)!;
        var target = Path.Combine(parent, trimmed);
        if (Directory.Exists(target))
            throw new IOException($"A save named \"{trimmed}\" already exists.");
        Directory.Move(save.SaveFolderPath, target);
        return SaveDatabase.PathForFolder(target);
    }

    public static string CopySave(SavedGameInfo save, string newName)
    {
        var trimmed = EditorDatabaseService.ValidateDatabaseName(newName);
        var parent = Path.GetDirectoryName(save.SaveFolderPath)!;
        var target = Path.Combine(parent, trimmed);
        if (Directory.Exists(target))
            throw new IOException($"A save named \"{trimmed}\" already exists.");
        CopyDirectory(save.SaveFolderPath, target);
        return SaveDatabase.PathForFolder(target);
    }

    public static void RestoreRecovery(SavedGameInfo save)
    {
        var recovery = GetRecoveryFilePath(save.SaveFolderPath)
            ?? throw new FileNotFoundException("No recovery file exists for this save.");
        var target = SaveDatabase.PathForFolder(save.SaveFolderPath);
        if (!SaveDatabase.SamePath(target, save.SaveDatabasePath))
            throw new InvalidOperationException("Recovery does not match the selected save folder.");
        File.Copy(recovery, target, overwrite: true);
    }

    public static void DeleteSave(SavedGameInfo save)
    {
        if (Directory.Exists(save.SaveFolderPath))
            Directory.Delete(save.SaveFolderPath, recursive: true);
    }

    private static void CopyDirectory(string sourceDir, string destDir)
    {
        Directory.CreateDirectory(destDir);
        foreach (var file in Directory.GetFiles(sourceDir))
            File.Copy(file, Path.Combine(destDir, Path.GetFileName(file)), overwrite: true);
        foreach (var subDir in Directory.GetDirectories(sourceDir))
            CopyDirectory(subDir, Path.Combine(destDir, Path.GetFileName(subDir)));
    }

    private static object? ReadColumn(OleDbDataReader reader, string name)
    {
        for (var i = 0; i < reader.FieldCount; i++)
            if (reader.GetName(i).Equals(name, StringComparison.OrdinalIgnoreCase))
                return reader.IsDBNull(i) ? null : reader.GetValue(i);
        return null;
    }

    private static string FindName(OleDbConnection conn, string table, string idColumn, int uid)
    {
        using var cmd = conn.CreateCommand();
        cmd.CommandText = $"SELECT TOP 1 [Name] FROM [{table}] WHERE [{idColumn}] = ?";
        cmd.Parameters.Add("?", OleDbType.Integer).Value = uid;
        return AsString(cmd.ExecuteScalar()).Trim();
    }

    private static int CountRows(OleDbConnection conn, string sql)
    {
        using var cmd = conn.CreateCommand();
        cmd.CommandText = sql;
        var val = cmd.ExecuteScalar();
        return val is null || val == DBNull.Value ? 0 : Convert.ToInt32(val, CultureInfo.InvariantCulture);
    }

    private static Dictionary<string, HashSet<string>> InspectTables(OleDbConnection conn)
    {
        var result = new Dictionary<string, HashSet<string>>(StringComparer.OrdinalIgnoreCase);
        using var schema = conn.GetSchema("Tables");
        foreach (DataRow row in schema.Rows)
        {
            if (!string.Equals(Convert.ToString(row["TABLE_TYPE"]), "TABLE", StringComparison.OrdinalIgnoreCase)) continue;
            var name = Convert.ToString(row["TABLE_NAME"]) ?? "";
            if (string.IsNullOrWhiteSpace(name)) continue;

            using var cmd = conn.CreateCommand();
            cmd.CommandText = $"SELECT * FROM [{name.Replace("]", "]]")}] WHERE 1=0";
            using var reader = cmd.ExecuteReader(CommandBehavior.SchemaOnly);
            var cols = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (var i = 0; i < reader.FieldCount; i++)
                cols.Add(reader.GetName(i));
            result[name] = cols;
        }
        return result;
    }

    private static string AsString(object? v) => v is null ? "" : Convert.ToString(v, CultureInfo.InvariantCulture) ?? "";
    private static int AsInt(object? v) =>
        v is not null && int.TryParse(Convert.ToString(v, CultureInfo.InvariantCulture), NumberStyles.Any, CultureInfo.InvariantCulture, out var n) ? n : 0;
    private static bool AsBool(object? v) => v is bool b ? b : AsInt(v) != 0;
}