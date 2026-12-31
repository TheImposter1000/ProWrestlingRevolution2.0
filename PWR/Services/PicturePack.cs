using System.Data;
using System.Data.OleDb;
using System.Globalization;
using System.IO;
using System.Windows.Media.Imaging;
using PWR.Database;
using PWR.Views;

namespace PWR.Services;

/// <summary>One database's picture collection. Never searches loose root assets or another pack.</summary>
public sealed class PicturePack
{
    public const string DefaultName = "Default";
    public static readonly IReadOnlyList<string> Categories = Array.AsReadOnly(new[]
    {
        "Banners", "Belts", "Brand_Backdrops", "Broadcasters", "Defaults", "Events",
        "Logo_Backdrops", "Logos", "People", "Random", "Stable_Backdrops", "Stables", "TV"
    });
    private static readonly HashSet<string> AssetFolders = new(Categories.Concat(new[]
    {
        "Awards", "Backdrops", "Brands", "Companies", "FreePics", "LoadingScreens", "Locations",
        "Misc", "Network", "Networks", "Promotions", "Rings", "Screens", "Shows", "Titles", "Workers", "Alliances"
    }), StringComparer.OrdinalIgnoreCase);

    public string Name { get; }
    public string Root { get; }

    public PicturePack(string? name) : this(GamePaths.Pictures, name) { }
    public PicturePack(string picturesRoot, string? name)
    {
        Name = ValidateName(string.IsNullOrWhiteSpace(name) ? DefaultName : name);
        Root = Path.Combine(Path.GetFullPath(picturesRoot), Name);
    }

    public static string ValidateName(string name)
    {
        var result = EditorDatabaseService.ValidateDatabaseName(name);
        if (AssetFolders.Contains(result) || result.StartsWith('.'))
            throw new ArgumentException("Select a picture pack, not an asset category.");
        return result;
    }

    public static IReadOnlyList<string> InstalledNames(string picturesRoot)
    {
        if (!Directory.Exists(picturesRoot)) return [];
        return Directory.EnumerateDirectories(picturesRoot)
            .Select(path => Path.GetFileName(path))
            .Where(name => !AssetFolders.Contains(name) && !name.StartsWith('.'))
            .OrderBy(name => name, StringComparer.OrdinalIgnoreCase).ToArray();
    }

    public static PicturePack ForDatabase(string databasePath)
    {
        try
        {
            var builder = new OleDbConnectionStringBuilder
            {
                Provider = "Microsoft.ACE.OLEDB.12.0", DataSource = databasePath
            };
            builder["Mode"] = "Read";
            using var connection = new OleDbConnection(builder.ConnectionString);
            connection.Open();
            return ForDatabase(connection);
        }
        catch (Exception ex)
        {
            new DiagnosticLog().Write("Unable to resolve the database picture pack", ex);
            // Do not silently read or import pictures in an unrelated pack on a database read failure.
            throw new InvalidOperationException("Unable to read this database's PictureFolder.", ex);
        }
    }

    public static PicturePack ForDatabase(OleDbConnection connection, bool save = false)
        => new(ReadConfiguredName(connection, save));

    public static string ReadConfiguredName(OleDbConnection connection, bool save = false)
    {
        // Save metadata can override original database details; an editor uses the details table first.
        string[] tables = save
            ? ["tblInfo", "tblDatabaseInfo", "tblDatabaseDetails", "tblGameAreaStatus"]
            : ["tblDatabaseInfo", "tblDatabaseDetails", "tblInfo", "tblGameAreaStatus"];
        foreach (var table in tables)
        {
            using var columns = connection.GetOleDbSchemaTable(OleDbSchemaGuid.Columns, [null, null, table, "PictureFolder"]);
            if (columns is null || columns.Rows.Count == 0) continue;
            using var cmd = new OleDbCommand($"SELECT TOP 1 [PictureFolder] FROM [{table}]", connection);
            var value = Convert.ToString(cmd.ExecuteScalar(), CultureInfo.InvariantCulture)?.Trim();
            if (!string.IsNullOrWhiteSpace(value)) return ValidateName(value);
        }
        return DefaultName;
    }

    public string DirectoryFor(string category)
    {
        if (!AssetFolders.Contains(category)) throw new ArgumentException("Unknown picture category.", nameof(category));
        return Path.Combine(Root, category);
    }

    public string BrowseDirectory(string category)
    {
        var folder = DirectoryFor(category);
        return Directory.Exists(folder) ? folder : Directory.Exists(Root) ? Root : "";
    }

    public string Import(string source, string category) =>
        WorkerPortraitFiles.Import(source, DirectoryFor(category));

    public bool TryImport(string source, string category, out string filename)
    {
        try { filename = Import(source, category); return true; }
        catch (Exception ex)
        {
            new DiagnosticLog().Write("Unable to import picture into selected pack", ex);
            PwrMessageBox.ShowError("Unable to import picture.\n\n" + ex.Message, "Select Picture");
            filename = "";
            return false;
        }
    }

    public string Resolve(string? filename, params string[] categories)
    {
        if (string.IsNullOrWhiteSpace(filename)) return "";
        // Record values are filenames, not executable-relative or absolute paths.
        var name = filename.Trim();
        if (name.IndexOfAny(['/', '\\', ':']) >= 0 || name is "." or "..") return "";
        string[] extensions = Path.HasExtension(name) ? [""] : ["", ".png", ".jpg", ".jpeg", ".gif", ".bmp"];
        foreach (var category in categories)
        foreach (var extension in extensions)
        {
            var path = Path.Combine(DirectoryFor(category), name + extension);
            if (File.Exists(path)) return path;
        }
        return "";
    }

    public BitmapSource? Load(string? filename, params string[] categories)
    {
        var path = Resolve(filename, categories);
        if (path.Length == 0) return null;
        try
        {
            using var stream = File.OpenRead(path);
            var bitmap = BitmapFrame.Create(stream, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
            bitmap.Freeze();
            return bitmap;
        }
        catch (Exception ex)
        {
            new DiagnosticLog().Write("Unable to decode picture from selected pack", ex);
            return null;
        }
    }
}
