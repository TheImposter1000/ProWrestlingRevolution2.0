using System.IO;
using PWR.Services;

namespace PWR.Database;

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

    // Folder layout and UI naming are owned by the editor creation workflow.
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
