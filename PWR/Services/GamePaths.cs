using System.IO;

namespace PWR.Services;

/// <summary>Installed game directories, independent of the working directory.</summary>
public static class GamePaths
{
    // Visual Studio launches PWR from PWR/bin/<configuration>/<framework>,
    // but the editable game data lives beside the PWR project directory.
    // A published or installed application instead owns its adjacent data.
    public static string Root { get; } = ResolveRoot(AppContext.BaseDirectory);

    internal static string ResolveRoot(string executableDirectory)
    {
        var output = new DirectoryInfo(Path.TrimEndingDirectorySeparator(Path.GetFullPath(executableDirectory)));
        // A RID-specific build ends in win-x64 (or another Windows RID).
        var framework = output.Name.StartsWith("win-", StringComparison.OrdinalIgnoreCase)
            ? output.Parent : output;
        var configuration = framework?.Parent;
        var bin = configuration?.Parent;
        var project = bin?.Parent;
        var game = project?.Parent;
        if (framework?.Name.StartsWith("net", StringComparison.OrdinalIgnoreCase) == true
            && bin?.Name.Equals("bin", StringComparison.OrdinalIgnoreCase) == true
            && project?.Name.Equals("PWR", StringComparison.OrdinalIgnoreCase) == true
            && game is not null
            && File.Exists(Path.Combine(project.FullName, "PWR.csproj")))
        {
            // Never fall back to a stale output copy merely because the source
            // installation is missing a database or settings file.
            return game.FullName;
        }

        // Published directories (including the default bin/.../publish) and
        // other standalone installations resolve to their own executable folder.
        return output.FullName;
    }

    public static string Database => Path.Combine(Root, "Database");
    public static string Intros => Path.Combine(Database, "Intros");
    public static string SaveGame => Path.Combine(Database, "Save Game");
    public static string Pictures => Path.Combine(Root, "Pictures");
    public static string Skins => Path.Combine(Root, "Skins");
    public static string DefaultSkin => Path.Combine(Skins, "Default");
    public static string System => Path.Combine(Root, "System");
    public static string SettingsDatabase => Path.Combine(System, "PWRSettings.mdb");
    public static string DefaultDatabaseTemplate => Path.Combine(System, "PWRDefault.mdb");
}
