using PWR.Database;
using System;
using System.Collections.Generic;
using System.Data.OleDb;
using System.Globalization;
using System.IO;
using System.Linq;

namespace PWR.Services;

public sealed record NewGameDatabaseInfo(
    string DatabaseFolder,
    string DatabasePath,
    string DatabaseTitle,
    string Version,
    HashSet<int> DefaultActiveAreaIds)
{
    public string DisplayHeader =>
        string.IsNullOrWhiteSpace(Version)
            ? DatabaseTitle
            : $"{DatabaseTitle} (v{Version})";
}

public sealed record NewGameSetupResult(
    string SaveName,
    IReadOnlyList<int> ActiveAreaIds);

public sealed record NewGameSession(
    string SaveName,
    string SaveFolderPath,
    string SaveDatabasePath,
    string SourceDatabaseFolder,
    string DatabaseTitle,
    IReadOnlyList<int> ActiveAreaIds,
    int PlayerCount);

public static class NewGameService
{
    public static readonly (int AreaId, string Name)[] GameAreas =
    {
        (1, "USA"),
        (2, "Canada"),
        (3, "Mexico"),
        (4, "British Isles"),
        (5, "Europe"),
        (6, "Japan"),
        (7, "India"),
        (8, "Oceania"),
        (9, "South America"),
        (10, "Africa"),
        (11, "Continental Asia")
    };

    public static NewGameDatabaseInfo? ResolveActiveDatabase(string? savedActivePath, string? fallbackMdbPath)
    {
        // An expressly selected database may never fall back to a different MDB.
        var selected = !string.IsNullOrWhiteSpace(savedActivePath) ? savedActivePath : fallbackMdbPath;
        if (string.IsNullOrWhiteSpace(selected)) return null;
        var mdbPath = Directory.Exists(selected)
            ? Path.Combine(selected, "PWRDefault.mdb")
            : selected;
        mdbPath = Path.GetFullPath(mdbPath);
        if (!File.Exists(mdbPath) ||
            !Path.GetFileName(mdbPath).Equals("PWRDefault.mdb", StringComparison.OrdinalIgnoreCase) ||
            SaveDatabase.SamePath(mdbPath, GamePaths.DefaultDatabaseTemplate))
            return null;
        var dbFolder = Path.GetDirectoryName(mdbPath)!;

        var title = Path.GetFileName(dbFolder);
        var version = "";
        var activeAreas = new HashSet<int>();

        try
        {
            var builder = new OleDbConnectionStringBuilder
            {
                Provider = "Microsoft.ACE.OLEDB.12.0",
                DataSource = AccessDatabaseService.ValidateMdbPath(mdbPath)
            };
            builder["Mode"] = "Read";

            using var conn = new OleDbConnection(builder.ConnectionString);
            conn.Open();

            foreach (var table in new[] { "tblDatabaseInfo", "tblInfo", "tblDatabaseDetails" })
            {
                if (!TableExists(conn, table)) continue;
                using var cmd = conn.CreateCommand();
                cmd.CommandText = $"SELECT TOP 1 * FROM [{table}]";
                using var r = cmd.ExecuteReader();
                if (r.Read())
                {
                    var cols = Enumerable.Range(0, r.FieldCount)
                        .ToDictionary(i => r.GetName(i), i => i, StringComparer.OrdinalIgnoreCase);

                    if (cols.TryGetValue("DatabaseTitle", out var ti) && !r.IsDBNull(ti))
                    {
                        var val = Convert.ToString(r.GetValue(ti), CultureInfo.InvariantCulture)?.Trim();
                        if (!string.IsNullOrWhiteSpace(val)) title = val;
                    }

                    foreach (var vCol in new[] { "Version", "DatabaseVersion", "DBVersion" })
                    {
                        if (cols.TryGetValue(vCol, out var vi) && !r.IsDBNull(vi))
                        {
                            var val = Convert.ToString(r.GetValue(vi), CultureInfo.InvariantCulture)?.Trim();
                            if (!string.IsNullOrWhiteSpace(val)) { version = val; break; }
                        }
                    }
                }
                break;
            }

            if (TableExists(conn, "tblGameAreaStatus"))
            {
                using var cmd = conn.CreateCommand();
                cmd.CommandText = "SELECT * FROM [tblGameAreaStatus]";
                using var r = cmd.ExecuteReader();
                var cols = Enumerable.Range(0, r.FieldCount)
                    .ToDictionary(i => r.GetName(i), i => i, StringComparer.OrdinalIgnoreCase);

                if (cols.TryGetValue("AreaUID", out var uidCol) && cols.TryGetValue("ActiveArea", out var actCol))
                {
                    while (r.Read())
                    {
                        if (r.IsDBNull(uidCol) || r.IsDBNull(actCol)) continue;
                        var uid = Convert.ToInt32(r.GetValue(uidCol), CultureInfo.InvariantCulture);
                        var raw = r.GetValue(actCol);
                        var isActive = raw is bool b ? b : Convert.ToInt32(raw, CultureInfo.InvariantCulture) != 0;
                        if (isActive && uid is >= 1 and <= 11)
                            activeAreas.Add(uid);
                    }
                }
            }
        }
        catch (Exception ex)
        {
            new DiagnosticLog().Write("Unable to read the selected new-game database: " + mdbPath, ex);
            return null;
        }

        if (activeAreas.Count == 0)
        {
            for (var i = 1; i <= 11; i++)
                activeAreas.Add(i);
        }

        return new NewGameDatabaseInfo(dbFolder, mdbPath, title, version, activeAreas);
    }

    public static string? ValidateSaveName(string databaseFolder, string? rawName)
    {
        var name = (rawName ?? "").Trim();
        if (string.IsNullOrWhiteSpace(name))
            return "Enter a save game name.";
        if (name.Length > 12)
            return "Save game name must be 12 characters or fewer.";
        try { EditorDatabaseService.ValidateDatabaseName(name); }
        catch (ArgumentException) { return "Save game name contains invalid folder characters."; }

        var saveFolder = GetSaveFolderPath(databaseFolder, name);
        if (Directory.Exists(saveFolder))
            return $"A save named \"{name}\" already exists in this database.";

        return null;
    }

    public static string GetSaveFolderPath(string databaseFolder, string saveName) =>
        Path.GetFullPath(Path.Combine(databaseFolder, SaveDatabase.FolderName,
            EditorDatabaseService.ValidateDatabaseName(saveName)));

    public static string CreateSaveCopy(string sourceDatabasePath, string databaseFolder, string saveName,
        Action<string>? initialize = null)
    {
        var source = AccessDatabaseService.ValidateMdbPath(sourceDatabasePath);
        var expected = Path.Combine(Path.GetFullPath(databaseFolder), "PWRDefault.mdb");
        if (!SaveDatabase.SamePath(source, expected) ||
            SaveDatabase.SamePath(source, GamePaths.DefaultDatabaseTemplate))
            throw new InvalidOperationException("The source MDB does not belong to the selected database folder.");
        var validation = ValidateSaveName(databaseFolder, saveName);
        if (validation is not null) throw new IOException(validation);
        var saveFolder = GetSaveFolderPath(databaseFolder, saveName);
        var parent = Path.GetDirectoryName(saveFolder)!;
        Directory.CreateDirectory(parent);
        var staged = Path.Combine(parent, $".pwr-save-{Guid.NewGuid():N}");
        Directory.CreateDirectory(staged);
        try
        {
            var stagedPath = SaveDatabase.PathForFolder(staged);
            // Copy from the exact selected editor database; never overwrite an existing save.
            using (var input = new FileStream(source, FileMode.Open, FileAccess.Read, FileShare.Read))
            using (var output = new FileStream(stagedPath, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                input.CopyTo(output);
                output.Flush(true);
            }
            // Runtime callers initialize the staged copy before making it discoverable.
            // If that fails, there is no partially initialized published save.
            initialize?.Invoke(stagedPath);
            Directory.Move(staged, saveFolder);
            return SaveDatabase.PathForFolder(saveFolder);
        }
        finally
        {
            if (Directory.Exists(staged)) Directory.Delete(staged, true);
        }
    }

    // Initialize only the copied save, never the editable source database.
    public static void InitializeSave(string savePath, IReadOnlyList<int> activeAreaIds)
    {
        var selected = activeAreaIds.ToHashSet();
        if (selected.Count == 0 || selected.Any(id => id < 1 || id > 11))
            throw new ArgumentException("Select valid active game areas.", nameof(activeAreaIds));

        using var conn = SaveDatabase.Open(savePath);
        var details = DatabaseDetailsStorage.Read(conn);
        int month = Convert.ToInt32(details.Values["GameStartMonth"], CultureInfo.InvariantCulture);
        int year = Convert.ToInt32(details.Values["GameStartYear"], CultureInfo.InvariantCulture);
        var date = new DateTime(year, month, 1);
        var hasContracts = TableExists(conn,"tblContract");
        // The default metadata already stores GameStartMonth and GameStartYear.
        // A runtime date is initialized on the independent staged copy, never on the editor database.
        var dateColumns = new List<string>();
        var hasPictureFolder = false;
        using (var inspect = new OleDbCommand("SELECT * FROM [tblInfo] WHERE 1=0", conn))
        using (var reader = inspect.ExecuteReader())
        {
            for (int i = 0; i < reader.FieldCount; i++)
            {
                if (reader.GetName(i).Equals("GameStartDate", StringComparison.OrdinalIgnoreCase) ||
                    reader.GetName(i).Equals("CurrentGameDate", StringComparison.OrdinalIgnoreCase))
                    dateColumns.Add(reader.GetName(i));
                if (reader.GetName(i).Equals("PictureFolder", StringComparison.OrdinalIgnoreCase))
                    hasPictureFolder = true;
            }
        }
        // The verified editor MDB stores only its start month/year. The independent
        // game save owns its current clock. Do the schema change before starting the DML
        // transaction; a failed staged copy will be discarded by CreateSaveCopy.
        if (!dateColumns.Contains("CurrentGameDate",StringComparer.OrdinalIgnoreCase))
        {
            using var addDate = new OleDbCommand("ALTER TABLE [tblInfo] ADD COLUMN [CurrentGameDate] DATETIME",conn);
            addDate.ExecuteNonQuery();
            dateColumns.Add("CurrentGameDate");
        }
        if (hasContracts) ContractSaveService.EnsureStartingSchema(conn);
        using var tx = conn.BeginTransaction();
        try
        {
            if (dateColumns.Count > 0)
            {
                using var cmd = new OleDbCommand("UPDATE [tblInfo] SET " +
                    string.Join(", ", dateColumns.Select(column => "[" + column + "] = ?")), conn, tx);
                foreach (var column in dateColumns)
                    cmd.Parameters.Add("?", OleDbType.Date).Value = date;
                if (cmd.ExecuteNonQuery() != 1)
                    throw new InvalidOperationException("Expected one metadata row in tblInfo.");
            }

            if (hasPictureFolder)
            {
                var pack = details.Values.TryGetValue("PictureFolder", out var rawPack)
                    ? Convert.ToString(rawPack, CultureInfo.InvariantCulture) : null;
                var name = PicturePack.SelectConfiguredName(pack, PicturePack.SourceNameFromDatabasePath(savePath), GamePaths.Pictures);
                using var cmd = new OleDbCommand("UPDATE [tblInfo] SET [PictureFolder] = ?", conn, tx);
                cmd.Parameters.Add("?", OleDbType.VarWChar, 255).Value = name;
                if (cmd.ExecuteNonQuery() != 1)
                    throw new InvalidOperationException("Expected one metadata row in tblInfo.");
            }

            Type flagType;
            using (var cmd = new OleDbCommand("SELECT [ActiveArea] FROM [tblGameAreaStatus] WHERE 1=0", conn, tx))
            using (var reader = cmd.ExecuteReader())
                flagType = reader.GetFieldType(0);

            foreach (var (id, name) in GameAreas)
            {
                using var cmd = new OleDbCommand("UPDATE [tblGameAreaStatus] SET [ActiveArea] = ? WHERE [AreaUID] = ?", conn, tx);
                if (flagType == typeof(bool))
                    cmd.Parameters.Add("?", OleDbType.Boolean).Value = selected.Contains(id);
                else
                    cmd.Parameters.Add("?", OleDbType.Integer).Value = selected.Contains(id) ? 1 : 0;
                cmd.Parameters.Add("?", OleDbType.Integer).Value = id;
                if (cmd.ExecuteNonQuery() != 1)
                    throw new InvalidOperationException($"Expected one game area row for {name} (UID {id}).");
            }
            if (hasContracts)
                ContractSaveService.InitializeStartingContracts(conn,tx,DateOnly.FromDateTime(date));

            tx.Commit();
        }
        catch
        {
            tx.Rollback();
            throw;
        }
    }

    private static bool TableExists(OleDbConnection conn, string tableName)
    {
        using var schema = conn.GetSchema("Tables", new[] { null, null, tableName, "TABLE" });
        return schema.Rows.Count > 0;
    }
}