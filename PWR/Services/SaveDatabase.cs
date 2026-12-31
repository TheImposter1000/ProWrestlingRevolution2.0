using System.Data;
using System.Data.OleDb;
using System.Globalization;
using System.IO;
using PWR.Database;

namespace PWR.Services;

/// <summary>A gameplay connection always belongs to one independent saved game.</summary>
public static class SaveDatabase
{
    public const string FileName = "PWRsave.mdb";
    public const string FolderName = "SaveGames";

    public static string PathForFolder(string saveFolder) =>
        Path.GetFullPath(Path.Combine(saveFolder, FileName));

    public static string ValidatePath(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        var fullPath = Path.GetFullPath(path);
        var folder = new FileInfo(fullPath).Directory;
        if (!Path.GetFileName(fullPath).Equals(FileName, StringComparison.OrdinalIgnoreCase)
            || folder?.Parent?.Name.Equals(FolderName, StringComparison.OrdinalIgnoreCase) != true)
            throw new InvalidOperationException("Gameplay requires the selected SaveGames/<save>/PWRsave.mdb, not an editor database or recovery file.");
        return AccessDatabaseService.ValidateMdbPath(fullPath);
    }

    public static bool SamePath(string? first, string? second) =>
        !string.IsNullOrWhiteSpace(first) && !string.IsNullOrWhiteSpace(second)
        && string.Equals(Path.TrimEndingDirectorySeparator(Path.GetFullPath(first)), Path.TrimEndingDirectorySeparator(Path.GetFullPath(second)), StringComparison.OrdinalIgnoreCase);

    public static string ValidateSession(NewGameSession session)
    {
        var name = EditorDatabaseService.ValidateDatabaseName(session.SaveName);
        var expected = PathForFolder(Path.Combine(session.SourceDatabaseFolder, FolderName, name));
        if (!SamePath(expected, session.SaveDatabasePath)
            || !SamePath(Path.GetDirectoryName(expected), session.SaveFolderPath))
            throw new InvalidOperationException("The new game's database does not match its selected source and save folder.");
        return ValidatePath(expected);
    }

    public static string ValidateSelection(SavedGameInfo save)
    {
        var expected = PathForFolder(save.SaveFolderPath);
        var folder = new DirectoryInfo(save.SaveFolderPath);
        if (!SamePath(expected, save.SaveDatabasePath)
            || !folder.Name.Equals(save.SaveName, StringComparison.OrdinalIgnoreCase)
            || !string.Equals(folder.Parent?.Parent?.Name, save.DatabaseFolderName, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("The selected save does not match its database folder.");
        return ValidatePath(expected);
    }

    public static OleDbConnection Open(string path, bool readOnly = false)
    {
        var builder = new OleDbConnectionStringBuilder
        {
            Provider = "Microsoft.ACE.OLEDB.12.0",
            DataSource = ValidatePath(path)
        };
        builder["Persist Security Info"] = false;
        // Release the actual MDB handle on disposal, including before a staged save is published.
        builder["OLE DB Services"] = -2;
        if (readOnly) builder["Mode"] = "Read";
        var connection = new OleDbConnection(builder.ConnectionString);
        try
        {
            connection.Open();
            // An MDB copy containing linked tables could still read/write the original
            // editor database. Require the save to own its data, not external links.
            using var tables = connection.GetSchema("Tables");
            foreach (DataRow row in tables.Rows)
            {
                var type = Convert.ToString(row["TABLE_TYPE"], CultureInfo.InvariantCulture);
                if (type?.Contains("LINK", StringComparison.OrdinalIgnoreCase) == true)
                    throw new InvalidDataException("The save contains linked tables and is not an independent gameplay database.");
            }
            return connection;
        }
        catch
        {
            connection.Dispose();
            throw;
        }
    }

    internal sealed record Clock(DateTime? StartDate, DateTime? RecordedCurrentDate)
    {
        public DateTime? CurrentDate => RecordedCurrentDate ?? StartDate;
    }

    // Read the runtime clock and source metadata from this connection only.
    internal static Clock ReadClock(OleDbConnection connection)
    {
        using var schema = connection.GetSchema("Tables");
        var names = schema.Rows.Cast<DataRow>()
            .Select(row => Convert.ToString(row["TABLE_NAME"]) ?? "")
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var metadata = new Dictionary<string, IReadOnlyDictionary<string, object?>>(StringComparer.OrdinalIgnoreCase);
        foreach (var table in new[] { "tblInfo", "tblDatabaseInfo", "tblDatabaseDetails", "tblSaveInfo", "tblWorld" })
        {
            if (!names.Contains(table)) continue;
            using var command = new OleDbCommand($"SELECT TOP 1 * FROM [{table}]", connection);
            using var reader = command.ExecuteReader();
            if (!reader.Read()) continue;
            var values = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < reader.FieldCount; i++)
                values[reader.GetName(i)] = reader.IsDBNull(i) ? null : reader.GetValue(i);
            metadata[table] = values;
        }
        return ResolveClock(metadata);
    }

    internal static Clock ResolveClock(IReadOnlyDictionary<string, IReadOnlyDictionary<string, object?>> metadata)
    {
        object? Value(string table, string column) =>
            metadata.TryGetValue(table, out var row) && row.TryGetValue(column, out var value) ? value : null;
        DateTime? Date(string table, string column) =>
            Value(table, column) is DateTime date && date.Year >= 1900 ? date.Date : null;
        int Number(string table, string column) =>
            int.TryParse(Convert.ToString(Value(table, column), CultureInfo.InvariantCulture),
                NumberStyles.Integer, CultureInfo.InvariantCulture, out var n) ? n : 0;
        var tables = new[] { "tblInfo", "tblDatabaseInfo", "tblDatabaseDetails", "tblSaveInfo", "tblWorld" };
        DateTime? start = null;
        DateTime? current = null;
        foreach (var table in tables)
        {
            current ??= Date(table, "CurrentGameDate") ?? Date(table, "CurrentDate") ?? Date(table, "GameDate");
            start ??= Date(table, "GameStartDate") ?? Date(table, "StartDate");
            if (start is null)
            {
                int month = Number(table, "GameStartMonth"), year = Number(table, "GameStartYear");
                if (month is >= 1 and <= 12 && year is >= 1900 and <= 9999)
                    start = new DateTime(year, month, 1);
            }
        }
        return new Clock(start, current);
    }

    internal static DateTime RequireGameDate(OleDbConnection connection) =>
        ReadClock(connection).CurrentDate
        ?? throw new InvalidDataException("The selected save does not contain a valid game date.");
}
