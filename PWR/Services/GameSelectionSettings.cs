using System.Data.OleDb;
using System.Globalization;
using System.IO;
using PWR.Database;

namespace PWR.Services;

/// <summary>The two installation selections live exclusively in System/PWRSettings.mdb.</summary>
public static class GameSelectionSettings
{
    public static string? SelectedDatabase => Read("SelectedDatabase");
    public static string? SelectedSkin => Read("SelectedSkin");

    private static string LegacyDatabaseMarker => Path.Combine(GamePaths.Database, ".active-database.txt");
    private static string LegacySkinMarker => Path.Combine(GamePaths.Skins, ".active-skin.txt");

    public static void SelectDatabase(string name)
    {
        Write("SelectedDatabase", name);
        RemoveLegacyMarker(LegacyDatabaseMarker);
    }

    public static void SelectSkin(string name)
    {
        Write("SelectedSkin", name);
        RemoveLegacyMarker(LegacySkinMarker);
    }

    public static string? ResolveDatabase(Func<string, bool> installed) =>
        ResolveSelection(SelectedDatabase, LegacyDatabaseMarker, installed, SelectDatabase);

    public static string? ResolveSkin(Func<string, bool> installed) =>
        ResolveSelection(SelectedSkin, LegacySkinMarker, installed, SelectSkin);

    internal static string? ResolveSelection(string? current, string marker, Func<string, bool> installed,
        Action<string> persist)
    {
        var name = InstalledName(current);
        if (name is not null && installed(name))
        {
            // The existing settings row is authoritative, even when a legacy marker disagrees.
            RemoveLegacyMarker(marker);
            return name;
        }
        try
        {
            if (!File.Exists(marker)) return null;
            var old = InstalledName(File.ReadAllText(marker));
            if (old is null || !installed(old)) return null;
            // Migrate a usable selection only when the settings value cannot identify an installed pack.
            persist(old);
            RemoveLegacyMarker(marker);
            return old;
        }
        catch (Exception ex)
        {
            new DiagnosticLog().Write("Unable to migrate old selection to PWRSettings.mdb", ex);
            return null;
        }
    }

    private static void RemoveLegacyMarker(string marker)
    {
        try { if (File.Exists(marker)) File.Delete(marker); }
        catch (Exception ex) { new DiagnosticLog().Write("Unable to remove obsolete selection marker", ex); }
    }

    private static OleDbConnection Open(bool readOnly)
    {
        if (!File.Exists(GamePaths.SettingsDatabase))
            throw new FileNotFoundException("System/PWRSettings.mdb is missing.", GamePaths.SettingsDatabase);
        var builder = new OleDbConnectionStringBuilder
        {
            Provider = "Microsoft.ACE.OLEDB.12.0", DataSource = GamePaths.SettingsDatabase
        };
        if (readOnly) builder["Mode"] = "Read";
        var connection = new OleDbConnection(builder.ConnectionString);
        try { connection.Open(); return connection; }
        catch { connection.Dispose(); throw; }
    }

    private static string? Read(string column)
    {
        try
        {
            using var connection = Open(true);
            using var command = new OleDbCommand($"SELECT [{column}] FROM [tblSettings]", connection);
            using var reader = command.ExecuteReader();
            if (!reader.Read()) return null;
            var value = Convert.ToString(reader.GetValue(0), CultureInfo.InvariantCulture)?.Trim();
            if (reader.Read()) throw new InvalidDataException("Expected one row in tblSettings.");
            return string.IsNullOrWhiteSpace(value) ? null : value;
        }
        catch (Exception ex)
        {
            new DiagnosticLog().Write("Unable to read " + column + " from PWRSettings.mdb", ex);
            return null;
        }
    }

    private static void Write(string column, string name)
    {
        // Only these private, fixed column names reach this method.
        if (name.Length != 0) name = EditorDatabaseService.ValidateDatabaseName(name);
        using var connection = Open(false);
        using var tx = connection.BeginTransaction();
        using var count = new OleDbCommand("SELECT COUNT(*) FROM [tblSettings]", connection, tx);
        var rows = Convert.ToInt32(count.ExecuteScalar(), CultureInfo.InvariantCulture);
        if (rows != 1) throw new InvalidDataException("PWRSettings.mdb must contain exactly one tblSettings row.");
        using var command = new OleDbCommand($"UPDATE [tblSettings] SET [{column}] = ?", connection, tx);
        command.Parameters.Add("?", OleDbType.VarWChar, 255).Value = name;
        if (command.ExecuteNonQuery() != 1) throw new InvalidDataException("The selection was not saved.");
        tx.Commit();
    }

    // Handle a previously stored full path as a name, without ever opening that path.
    public static string? InstalledName(string? stored)
    {
        if (string.IsNullOrWhiteSpace(stored)) return null;
        var name = stored.Trim().TrimEnd('/', '\\').Replace('\\', '/').Split('/').Last();
        try { return EditorDatabaseService.ValidateDatabaseName(name); }
        catch (ArgumentException) { return null; }
    }
}
