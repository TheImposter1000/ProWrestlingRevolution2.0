using System.IO;

namespace PWR.Services;

/// <summary>Installed game directories, independent of the working directory.</summary>
public static class GamePaths
{
    public static string Root => AppContext.BaseDirectory;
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
