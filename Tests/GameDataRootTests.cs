using System;
using System.IO;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using PWR.Database;
using PWR.Services;

namespace PWR.Tests;

[TestClass]
public sealed class GameDataRootTests
{
    [TestMethod]
    public void VisualStudioUsesTheGameFolderInsteadOfStaleOutputDatabasesAndSaves()
    {
        WithGame((game, output) =>
        {
            var database = Path.Combine(game, "Database");
            var sourceFolder = Directory.CreateDirectory(Path.Combine(database, "PWRUniverse")).FullName;
            var outputFolder = Directory.CreateDirectory(Path.Combine(output, "Database", "PWRUniverse")).FullName;
            File.WriteAllText(Path.Combine(sourceFolder, "PWRDefault.mdb"), "Official 2010 universe");
            File.WriteAllText(Path.Combine(outputFolder, "PWRDefault.mdb"), "Old 2027 test universe");
            var staleSave = Directory.CreateDirectory(Path.Combine(outputFolder, "SaveGames", "Tester")).FullName;
            File.WriteAllText(Path.Combine(staleSave, "PWRsave.mdb"), "Old test save");
            PlaceSettings(game, "Official settings");
            PlaceSettings(output, "Stale settings");

            var root = GamePaths.ResolveRoot(output);
            Assert.AreEqual(game, root);
            Assert.AreEqual(game, GamePaths.ResolveRoot(output + Path.DirectorySeparatorChar));
            Assert.AreEqual("Official settings", File.ReadAllText(Path.Combine(root, "System", "PWRSettings.mdb")));
            var selected = new EditorDatabaseService().ListDatabases(Path.Combine(root, "Database")).Single();
            Assert.AreEqual(sourceFolder, selected.FolderPath);
            var save = NewGameService.CreateSaveCopy(selected.DefaultDatabasePath, selected.FolderPath, "Career");
            Assert.AreEqual("Official 2010 universe", File.ReadAllText(save));
            var discovered = LoadGameService.DiscoverSaveFolders(
                Path.Combine(root, "Database"), Path.Combine(root, "Databases"));
            Assert.AreEqual("Career", discovered.Single().SaveName);
            Assert.AreEqual("Old test save", File.ReadAllText(Path.Combine(staleSave, "PWRsave.mdb")));
        });
    }

    [TestMethod]
    public void MissingSourceDataNeverRedirectsDevelopmentToAStaleBinCopy()
    {
        WithGame((game, output) =>
        {
            var stale = Directory.CreateDirectory(Path.Combine(output, "Database", "Old")).FullName;
            File.WriteAllText(Path.Combine(stale, "PWRDefault.mdb"), "Old");
            PlaceSettings(output, "Old settings");
            var root = GamePaths.ResolveRoot(output);
            Assert.AreEqual(game, root);
            Assert.AreEqual(0, new EditorDatabaseService().ListDatabases(Path.Combine(root, "Database")).Count);
            Assert.IsFalse(File.Exists(Path.Combine(root, "System", "PWRSettings.mdb")));
        });
    }

    [TestMethod]
    public void PublishedAndStandaloneInstallsUseTheirOwnDataRatherThanTheSourceTree()
    {
        WithGame((game, output) =>
        {
            var ridOutput = Directory.CreateDirectory(Path.Combine(output, "win-x64")).FullName;
            Assert.AreEqual(game, GamePaths.ResolveRoot(ridOutput));
            var publish = Directory.CreateDirectory(Path.Combine(ridOutput, "publish")).FullName;
            Assert.AreEqual(publish, GamePaths.ResolveRoot(publish));
            var normalPublish = Directory.CreateDirectory(Path.Combine(output, "publish")).FullName;
            Assert.AreEqual(normalPublish, GamePaths.ResolveRoot(normalPublish));
            var standalone = Directory.CreateDirectory(Path.Combine(game, "Installed")).FullName;
            Assert.AreEqual(standalone, GamePaths.ResolveRoot(standalone));
        });
    }

    private static void WithGame(Action<string, string> action)
    {
        var game = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "pwr-root-" + Guid.NewGuid().ToString("N"))).FullName;
        try
        {
            var project = Directory.CreateDirectory(Path.Combine(game, "PWR")).FullName;
            File.WriteAllText(Path.Combine(project, "PWR.csproj"), "<Project />");
            var output = Directory.CreateDirectory(Path.Combine(project, "bin", "Debug", "net10.0-windows")).FullName;
            action(game, output);
        }
        finally { Directory.Delete(game, recursive: true); }
    }

    private static void PlaceSettings(string root, string contents)
    {
        var folder = Directory.CreateDirectory(Path.Combine(root, "System")).FullName;
        File.WriteAllText(Path.Combine(folder, "PWRSettings.mdb"), contents);
    }
}
