using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using PWR.Services;
using PWR.ViewModels;

namespace PWR.Tests;

[TestClass]
public sealed class SaveDatabaseIsolationTests
{
    [TestMethod]
    public void SaveCopyUsesOnlyTheSelectedDatabaseAndNeverOverwritesEitherSource()
    {
        WithRoot(root =>
        {
            var a = Directory.CreateDirectory(Path.Combine(root, "UniverseA")).FullName;
            var b = Directory.CreateDirectory(Path.Combine(root, "UniverseB")).FullName;
            var aSource = Path.Combine(a, "PWRDefault.mdb");
            var bSource = Path.Combine(b, "PWRDefault.mdb");
            File.WriteAllText(aSource, "World A");
            File.WriteAllText(bSource, "World B");
            var aSave = NewGameService.CreateSaveCopy(aSource, a, "Career");
            var bSave = NewGameService.CreateSaveCopy(bSource, b, "Career");
            Assert.AreEqual(Path.Combine(a, "SaveGames", "Career", "PWRsave.mdb"), aSave);
            Assert.AreEqual("World A", File.ReadAllText(aSave));
            Assert.AreEqual("World B", File.ReadAllText(bSave));
            File.WriteAllText(aSave, "Progress in A");
            Assert.AreEqual("World A", File.ReadAllText(aSource));
            Assert.AreEqual("World B", File.ReadAllText(bSave));
            Assert.ThrowsExactly<InvalidOperationException>(() => NewGameService.CreateSaveCopy(bSource, a, "WrongWorld"));
            Assert.ThrowsExactly<IOException>(() => NewGameService.CreateSaveCopy(aSource, a, "Career"));
            Assert.AreEqual("Progress in A", File.ReadAllText(aSave));
            Assert.ThrowsExactly<InvalidOperationException>(() => SaveDatabase.ValidatePath(aSource));
            var session = new NewGameSession("Career", Path.GetDirectoryName(aSave)!, aSave, a, "A", [], 1);
            Assert.AreEqual(aSave, SaveDatabase.ValidateSession(session));
            Assert.ThrowsExactly<InvalidOperationException>(() => SaveDatabase.ValidateSession(
                session with { SaveDatabasePath = bSave }));
            Assert.IsNull(NewGameService.ResolveActiveDatabase(Path.Combine(root, "missing"), aSource));
        });
    }

    [TestMethod]
    public void FailedInitializationDoesNotPublishAPartialSaveOrModifyTheSource()
    {
        WithRoot(root =>
        {
            var source = Path.Combine(root, "PWRDefault.mdb");
            File.WriteAllText(source, "Editor");
            Assert.ThrowsExactly<InvalidOperationException>(() => NewGameService.CreateSaveCopy(
                source, root, "Career", staged =>
                {
                    Assert.AreEqual("Editor", File.ReadAllText(staged));
                    File.WriteAllText(staged, "Partial save");
                    throw new InvalidOperationException("Initialization failed.");
                }));
            Assert.AreEqual("Editor", File.ReadAllText(source));
            Assert.IsFalse(Directory.Exists(NewGameService.GetSaveFolderPath(root, "Career")));
            Assert.AreEqual(0, Directory.GetDirectories(Path.Combine(root, "SaveGames")).Length);
            var ready = NewGameService.CreateSaveCopy(source, root, "Career",
                staged => File.WriteAllText(staged, "Initialized"));
            Assert.AreEqual("Initialized", File.ReadAllText(ready));
            Assert.AreEqual("Editor", File.ReadAllText(source));
        });
    }

    [TestMethod]
    public void DiscoveryFindsCurrentAndLegacySavesRegardlessOfActiveEditorAndKeepsDuplicateNamesDistinct()
    {
        WithRoot(root =>
        {
            var database = Path.Combine(root, "Database");
            var legacy = Path.Combine(root, "Databases");
            var a = Path.Combine(database, "UniverseA");
            var b = Path.Combine(database, "UniverseB");
            foreach (var parent in new[] { a, b, Path.Combine(database, "Intros", "Older"), Path.Combine(legacy, "Legacy") })
                Directory.CreateDirectory(Path.Combine(parent, "SaveGames", "Career"));
            Directory.CreateDirectory(Path.Combine(a, "SaveGames", ".pwr-save-incomplete"));

            var folders = LoadGameService.DiscoverSaveFolders(database, legacy, b);
            Assert.AreEqual(4, folders.Count);
            CollectionAssert.AreEquivalent(new[] { "UniverseA", "UniverseB", "Older", "Legacy" },
                folders.Select(f => f.DatabaseName).ToArray());
            Assert.AreEqual(4, LoadGameService.DiscoverSaveFolders(database, legacy).Count);

            // Inspect folders without MDB files to avoid requiring ACE for this path test.
            var saves = folders.Select(f => LoadGameService.InspectSaveFolder(f.DatabaseName, f.SaveName, f.FolderPath)).ToArray();
            var wanted = SaveDatabase.PathForFolder(Path.Combine(b, "SaveGames", "Career"));
            var selected = LoadGameViewModel.FindSaveByPath(saves, wanted);
            Assert.AreEqual("UniverseB", selected?.DatabaseFolderName);
            Assert.AreEqual(wanted, selected?.SaveDatabasePath);
            File.WriteAllText(wanted, "B save");
            Assert.AreEqual(wanted, SaveDatabase.ValidateSelection(selected!));
            Assert.ThrowsExactly<InvalidOperationException>(() => SaveDatabase.ValidateSelection(
                selected! with { SaveDatabasePath = saves.First(s => s.DatabaseFolderName == "UniverseA").SaveDatabasePath }));

            // Copy/rename return the full new path, not an ambiguous save name.
            var copied = LoadGameService.CopySave(selected!, "Copy");
            Assert.AreEqual(SaveDatabase.PathForFolder(Path.Combine(b, "SaveGames", "Copy")), copied);
            Assert.AreEqual("B save", File.ReadAllText(copied));
            var renamed = LoadGameService.RenameSave(selected!, "Renamed");
            Assert.AreEqual(SaveDatabase.PathForFolder(Path.Combine(b, "SaveGames", "Renamed")), renamed);
            Assert.AreEqual("B save", File.ReadAllText(renamed));
        });
    }

    [TestMethod]
    public void GameplayClockUsesRuntimeDateAndMetadataFromThatSaveWithoutInventing2026()
    {
        var metadata = new Dictionary<string, IReadOnlyDictionary<string, object?>>
        {
            ["tblInfo"] = new Dictionary<string, object?> { ["CurrentGameDate"] = new DateTime(2011, 6, 18) },
            ["tblDatabaseInfo"] = new Dictionary<string, object?> { ["GameStartMonth"] = 1, ["GameStartYear"] = 2010 }
        };
        var clock = SaveDatabase.ResolveClock(metadata);
        Assert.AreEqual(new DateTime(2010, 1, 1), clock.StartDate);
        Assert.AreEqual(new DateTime(2011, 6, 18), clock.CurrentDate);
        metadata.Remove("tblInfo");
        clock = SaveDatabase.ResolveClock(metadata);
        Assert.AreEqual(new DateTime(2010, 1, 1), clock.CurrentDate);
        Assert.IsNull(clock.RecordedCurrentDate);
        metadata.Clear();
        Assert.IsNull(SaveDatabase.ResolveClock(metadata).CurrentDate);
    }

    [TestMethod]
    public void ShellRejectsSnapshotsFromOtherSavesBeforeOpeningGameplay()
    {
        WithRoot(root =>
        {
            var a = Directory.CreateDirectory(Path.Combine(root, "A", "SaveGames", "Career")).FullName;
            var b = Directory.CreateDirectory(Path.Combine(root, "B", "SaveGames", "Career")).FullName;
            var pathA = SaveDatabase.PathForFolder(a);
            var pathB = SaveDatabase.PathForFolder(b);
            File.WriteAllText(pathA, "A");
            File.WriteAllText(pathB, "B");
            var session = new NewGameSession("Career", a, pathA, Path.Combine(root, "A"), "A", [], 1);
            var otherSnapshot = new InsiderSnapshot("01 January 2010", [], []) { SourceSavePath = pathB };
            Assert.ThrowsExactly<InvalidOperationException>(() =>
                new GameShellViewModel("Career", otherSnapshot, () => { }, () => { }, session: session));
        });
    }

    private static void WithRoot(Action<string> test)
    {
        var root = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "pwr-save-test-" + Guid.NewGuid().ToString("N"))).FullName;
        try { test(root); }
        finally { Directory.Delete(root, recursive: true); }
    }
}
