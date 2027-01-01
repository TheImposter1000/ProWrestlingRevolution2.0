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
                Provider = "Microsoft.ACE.OLEDB.12.0",
                DataSource = databasePath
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

    public static PicturePack ForDatabase(OleDbConnection connection, bool save = false, string? sourceDatabaseName = null)
        => new(ReadConfiguredName(connection, save, sourceDatabaseName));

    // A copied save is under <database>/SaveGames/<save>/PWRsave.mdb. Its source
    // database is never the save's name or whichever database is currently active.
    internal static string? SourceNameFromDatabasePath(string databasePath)
    {
        var directory = new FileInfo(databasePath).Directory;
        if (directory?.Parent?.Name.Equals("SaveGames", StringComparison.OrdinalIgnoreCase) == true)
            return directory.Parent.Parent?.Name;
        return directory?.Name;
    }

    // Respect deliberate assignments. Recover legacy blank selections, and the
    // empty Default selection previously inserted by the save initializer, using
    // only this database's own installed picture pack. Never search other packs
    // for individual missing pictures.
    internal static string SelectConfiguredName(string? configured, string? sourceDatabaseName, string picturesRoot)
    {
        var hasSelection = !string.IsNullOrWhiteSpace(configured);
        var selected = hasSelection ? ValidateName(configured!) : DefaultName;
        if (!selected.Equals(DefaultName, StringComparison.OrdinalIgnoreCase))
            return selected;

        if (string.IsNullOrWhiteSpace(sourceDatabaseName)) return selected;
        string source;
        try { source = ValidateName(sourceDatabaseName); }
        catch (ArgumentException) { return selected; }
        if (source.Equals(DefaultName, StringComparison.OrdinalIgnoreCase)) return selected;
        if (!Directory.Exists(Path.Combine(picturesRoot, source))) return selected;
        if (!hasSelection) return source;

        // Default may be a real, shared picture pack. Only recover from it if it
        // contains no database artwork and the matching source pack does.
        return !HasDatabaseArtwork(new PicturePack(picturesRoot, selected))
            && HasDatabaseArtwork(new PicturePack(picturesRoot, source)) ? source : selected;
    }

    private static bool HasDatabaseArtwork(PicturePack pack)
    {
        // The Defaults category contains placeholders, not database artwork.
        // Include legacy category aliases while keeping all lookups within the pack.
        foreach (var category in AssetFolders.Where(c => !c.Equals("Defaults", StringComparison.OrdinalIgnoreCase)))
        {
            var directory = pack.DirectoryFor(category);
            if (!Directory.Exists(directory)) continue;
            if (Directory.EnumerateFiles(directory).Any(file =>
                Path.GetExtension(file).ToLowerInvariant() is ".png" or ".jpg" or ".jpeg" or ".gif" or ".bmp"))
                return true;
        }
        return false;
    }

    public static string ReadConfiguredName(OleDbConnection connection, bool save = false, string? sourceDatabaseName = null)
    {
        sourceDatabaseName ??= SourceNameFromDatabasePath(connection.DataSource);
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
            if (!string.IsNullOrWhiteSpace(value))
                return SelectConfiguredName(value, sourceDatabaseName, GamePaths.Pictures);
        }
        return SelectConfiguredName(null, sourceDatabaseName, GamePaths.Pictures);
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

    /// <summary>
    /// Extracts company initials/code from either raw initials ("DNA") or a logo/backdrop filename ("DNA_logo.png").
    /// </summary>
    public static string ExtractCompanyCode(string? initialsOrFilename)
    {
        if (string.IsNullOrWhiteSpace(initialsOrFilename)) return "";
        var value = initialsOrFilename.Trim();
        if (value.IndexOfAny(['/', '\\', ':']) >= 0 || value is "." or "..") return "";
        value = Path.GetFileNameWithoutExtension(value);
        if (value.EndsWith("_logo", StringComparison.OrdinalIgnoreCase))
            value = value[..^5];
        else if (value.EndsWith("_backdrop", StringComparison.OrdinalIgnoreCase))
            value = value[..^9];
        return value.Trim();
    }

    /// <summary>
    /// Resolves a company's standalone logo in Logos: tries exact stored filename first,
    /// then &lt;Initials&gt;_logo.png (and other extensions), then &lt;Initials&gt; for legacy packs.
    /// </summary>
    public string ResolveLogo(string? companyInitials, string? storedLogoFileName = null)
    {
        if (!string.IsNullOrWhiteSpace(storedLogoFileName))
        {
            var exact = Resolve(storedLogoFileName, "Logos");
            if (exact.Length > 0) return exact;
        }

        var code = ExtractCompanyCode(companyInitials);
        if (code.Length == 0)
            code = ExtractCompanyCode(storedLogoFileName);

        if (code.Length > 0)
        {
            var namedLogo = Resolve(code + "_logo", "Logos");
            if (namedLogo.Length > 0) return namedLogo;

            var legacy = Resolve(code, "Logos");
            if (legacy.Length > 0) return legacy;
        }

        return "";
    }

    /// <summary>
    /// Loads a company's standalone logo from Logos.
    /// </summary>
    public BitmapSource? LoadLogo(string? companyInitials, string? storedLogoFileName = null) =>
        DecodePath(ResolveLogo(companyInitials, storedLogoFileName));

    /// <summary>
    /// Resolves a company's branded card backdrop in Logo_Backdrops (&lt;Initials&gt;_backdrop.png).
    /// Falls back to Skin/&lt;ActiveSkin&gt;/Graphics/no_backdrop.png when unemployed or missing.
    /// </summary>
    public string ResolveBackdrop(string? companyInitials, string? storedLogoFileName = null)
    {
        var code = ExtractCompanyCode(companyInitials);
        if (code.Length == 0)
            code = ExtractCompanyCode(storedLogoFileName);

        if (code.Length > 0)
        {
            var backdrop = Resolve(code + "_backdrop", "Logo_Backdrops");
            if (backdrop.Length > 0) return backdrop;
        }

        var activeSkinFallback = Path.Combine(SkinAssets.ActiveSkinFolder, "Graphics", "no_backdrop.png");
        if (File.Exists(activeSkinFallback)) return activeSkinFallback;

        var defaultSkinFallback = Path.Combine(GamePaths.DefaultSkin, "Graphics", "no_backdrop.png");
        if (File.Exists(defaultSkinFallback)) return defaultSkinFallback;

        return "";
    }

    /// <summary>
    /// Loads a company's branded card backdrop from Logo_Backdrops,
    /// or SkinAssets.NoBackdrop (Skin/&lt;ActiveSkin&gt;/Graphics/no_backdrop.png) when unemployed or missing.
    /// </summary>
    public BitmapSource? LoadBackdrop(string? companyInitials, string? storedLogoFileName = null)
    {
        var code = ExtractCompanyCode(companyInitials);
        if (code.Length == 0)
            code = ExtractCompanyCode(storedLogoFileName);

        if (code.Length > 0)
        {
            var path = Resolve(code + "_backdrop", "Logo_Backdrops");
            if (path.Length > 0 && DecodePath(path) is { } backdrop)
                return backdrop;
        }

        return SkinAssets.NoBackdrop;
    }

    /// <summary>
    /// Loads the neutral unemployed / free agent fallback backdrop from Skin/&lt;ActiveSkin&gt;/Graphics/no_backdrop.png.
    /// </summary>
    public BitmapSource? LoadNoBackdrop() => SkinAssets.NoBackdrop;

    public BitmapSource? Load(string? filename, params string[] categories) =>
        DecodePath(Resolve(filename, categories));

    private static BitmapSource? DecodePath(string path)
    {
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