using System.IO;
using PWR.Services;

namespace PWR.Database;

public sealed record EditorDatabase(string Name,string FolderPath)
{
    public string DefaultDatabasePath => Path.Combine(FolderPath,"PWRDefault.mdb");
    public string IntrosPath => Path.Combine(FolderPath,"Intros");
    public string SaveGamesPath => Path.Combine(FolderPath,"SaveGames");
}

/// <summary>Creates an independent editor database from the immutable installed template.</summary>
public sealed class EditorDatabaseService
{
    private readonly string _templatePath;

    public EditorDatabaseService() : this(GamePaths.DefaultDatabaseTemplate) { }

    public EditorDatabaseService(string templatePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(templatePath);
        _templatePath = Path.GetFullPath(templatePath);
    }

    // Only published database folders appear in the editor. The System template,
    // staging folders, legacy shared folders and unrelated directories are excluded.
    public IReadOnlyList<EditorDatabase> ListDatabases() => ListDatabases(GamePaths.Database);

    public IReadOnlyList<EditorDatabase> ListDatabases(string databaseRoot)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(databaseRoot);
        var root = Path.GetFullPath(databaseRoot);
        if (!Directory.Exists(root)) return Array.Empty<EditorDatabase>();
        return Directory.EnumerateDirectories(root)
            .Where(path => !Path.GetFileName(path).StartsWith(".pwr-create-", StringComparison.OrdinalIgnoreCase))
            .Select(path => new EditorDatabase(Path.GetFileName(path), path))
            .Where(database => File.Exists(database.DefaultDatabasePath))
            .OrderBy(database => database.Name, StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    // Validate one Windows directory name, never a path or a device name.
    public static string ValidateDatabaseName(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        var normalized=name.Trim();
        if(normalized is "." or ".."||normalized.EndsWith('.')||
            normalized.IndexOfAny(Path.GetInvalidFileNameChars())>=0||
            normalized.Any(c=>c<32||"<>:\"/\\|?*".Contains(c)))
            throw new ArgumentException("Enter a valid database name, not a file path.");
        var stem=normalized.Split('.')[0].TrimEnd().ToUpperInvariant();
        if(stem is "CON" or "PRN" or "AUX" or "NUL" or "CONIN$" or "CONOUT$"||
            (stem.StartsWith("COM",StringComparison.Ordinal)||stem.StartsWith("LPT",StringComparison.Ordinal))&&
            stem.Length==4&&"123456789¹²³".Contains(stem[3]))
            throw new ArgumentException("That name is reserved by Windows.");
        return normalized;
    }

    public EditorDatabase CreateNamedDatabase(string name)=>CreateNamedDatabase(name,GamePaths.Database);

    // Publish the complete new folder at once. Existing databases are never merged or replaced.
    // The optional root is for explicit installations/tests, not player-supplied path traversal.
    public EditorDatabase CreateNamedDatabase(string name,string databaseRoot)
    {
        var validName=ValidateDatabaseName(name);
        ArgumentException.ThrowIfNullOrWhiteSpace(databaseRoot);
        var root=Path.GetFullPath(databaseRoot);
        var destination=Path.Combine(root,validName);
        if(!File.Exists(_templatePath))
            throw new FileNotFoundException("The master PWRDefault.mdb template is missing.",_templatePath);
        Directory.CreateDirectory(root);
        if(Directory.EnumerateFileSystemEntries(root).Any(p=>
            string.Equals(Path.GetFileName(p),validName,StringComparison.OrdinalIgnoreCase)))
            throw new IOException("A database or folder with that name already exists.");

        var staged=Path.Combine(root,$".pwr-create-{Guid.NewGuid():N}");
        Directory.CreateDirectory(staged);
        try
        {
            var draft=new EditorDatabase(validName,staged);
            Directory.CreateDirectory(draft.IntrosPath);
            Directory.CreateDirectory(draft.SaveGamesPath);
            CreateDatabase(draft.DefaultDatabasePath);
            Directory.Move(staged,destination);
            return new EditorDatabase(validName,destination);
        }
        finally
        {
            if(Directory.Exists(staged))
                Directory.Delete(staged,true);
        }
    }

    // Low-level template copy used by the named creation workflow.
    // Do not overwrite any existing database, modify the template, or create a gameplay save.
    public string CreateDatabase(string destinationPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(destinationPath);
        var destination = Path.GetFullPath(destinationPath);
        if (!string.Equals(Path.GetExtension(destination), ".mdb", StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("The new database must have an .mdb extension.", nameof(destinationPath));
        if (string.Equals(destination, _templatePath, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("The master database template cannot be replaced.");
        if (!File.Exists(_templatePath))
            throw new FileNotFoundException("The master PWRDefault.mdb template is missing.", _templatePath);
        if (File.Exists(destination) || Directory.Exists(destination))
            throw new IOException("A database or directory already exists at the selected destination.");
        var directory = Path.GetDirectoryName(destination)!;
        if (!Directory.Exists(directory))
            throw new DirectoryNotFoundException("The selected database directory does not exist.");

        // Stage the copy beside the destination so failed copying cannot expose a partial database.
        var staged = Path.Combine(directory, $".pwr-create-{Guid.NewGuid():N}.tmp");
        try
        {
            using (var input = new FileStream(_templatePath, FileMode.Open, FileAccess.Read, FileShare.Read))
            using (var output = new FileStream(staged, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                input.CopyTo(output);
                output.Flush(true);
            }
            File.Move(staged, destination, overwrite: false);
            return destination;
        }
        finally
        {
            if (File.Exists(staged))
                File.Delete(staged);
        }
    }
}
