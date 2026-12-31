using Microsoft.VisualStudio.TestTools.UnitTesting;
using PWR.Services;
using System.IO;

namespace PWR.Tests;

[TestClass]
public sealed class ModularPathTests
{
    [TestMethod]
    public void PicturePacksDoNotSearchOtherPacksOrLooseFolders()
    {
        var root = Path.Combine(Path.GetTempPath(), "pwr-paths-" + Guid.NewGuid().ToString("N"));
        try
        {
            var universe = new PicturePack(root, "PWRUniverse");
            var custom = new PicturePack(root, "Custom Universe");
            var defaults = new PicturePack(root, "Default");
            string Place(string directory, string name)
            {
                Directory.CreateDirectory(directory);
                var file = Path.Combine(directory, name);
                File.WriteAllText(file, directory);
                return file;
            }

            var expected = Place(universe.DirectoryFor("People"), "same.png");
            Place(custom.DirectoryFor("People"), "same.png");
            Place(defaults.DirectoryFor("People"), "only-default.png");
            Place(Path.Combine(root, "People"), "loose.png");
            Place(Path.Combine(root, "Defaults"), "loose.png");
            Place(universe.DirectoryFor("Logos"), "same.png");

            Assert.AreEqual(expected, universe.Resolve("same.png", "People"));
            Assert.AreEqual(expected, universe.Resolve("same", "People"));
            Assert.AreNotEqual(expected, custom.Resolve("same.png", "People"));
            Assert.AreEqual("", universe.Resolve("only-default.png", "People"));
            Assert.AreEqual("", universe.Resolve("loose.png", "People"));
            Assert.AreEqual("", universe.Resolve("../same.png", "People"));
            Assert.AreEqual("", universe.Resolve(expected, "People"));
            CollectionAssert.AreEqual(new[] { "Custom Universe", "Default", "PWRUniverse" },
                PicturePack.InstalledNames(root).ToArray());
            Assert.AreEqual(Path.Combine(root, "PWRUniverse", "Brand_Backdrops"), universe.DirectoryFor("Brand_Backdrops"));
        }
        finally { if (Directory.Exists(root)) Directory.Delete(root, true); }
    }

    [TestMethod]
    public void LegacyPictureSelectionRecoversOnlyTheOriginatingDatabasePack()
    {
        var root = Path.Combine(Path.GetTempPath(), "pwr-recover-" + Guid.NewGuid().ToString("N"));
        try
        {
            var universe = new PicturePack(root, "PWRUniverse");
            var defaults = new PicturePack(root, "Default");
            var custom = new PicturePack(root, "Custom");
            Directory.CreateDirectory(universe.DirectoryFor("Logos"));
            Directory.CreateDirectory(defaults.DirectoryFor("Defaults"));
            Directory.CreateDirectory(custom.DirectoryFor("Logos"));
            File.WriteAllText(Path.Combine(universe.DirectoryFor("Logos"), "CPW.png"), "universe");
            File.WriteAllText(Path.Combine(defaults.DirectoryFor("Defaults"), "Placeholder.png"), "placeholder");
            File.WriteAllText(Path.Combine(custom.DirectoryFor("Logos"), "CPW.png"), "custom");

            Assert.AreEqual("PWRUniverse", PicturePack.SelectConfiguredName(null, "PWRUniverse", root));
            Assert.AreEqual("PWRUniverse", PicturePack.SelectConfiguredName("Default", "PWRUniverse", root));
            Assert.AreEqual("Custom", PicturePack.SelectConfiguredName("Custom", "PWRUniverse", root));
            Assert.AreEqual("NotInstalled", PicturePack.SelectConfiguredName("NotInstalled", "PWRUniverse", root));
            Assert.AreEqual("Default", PicturePack.SelectConfiguredName(null, "Unknown", root));
            Assert.AreEqual("Default", PicturePack.SelectConfiguredName(null, "../Custom", root));
            Directory.CreateDirectory(defaults.DirectoryFor("Logos"));
            File.WriteAllText(Path.Combine(defaults.DirectoryFor("Logos"), "CPW.png"), "shared default");
            Assert.AreEqual("Default", PicturePack.SelectConfiguredName("Default", "PWRUniverse", root));
            Assert.AreEqual("PWRUniverse", PicturePack.SelectConfiguredName(" ", "PWRUniverse", root));
            Assert.AreEqual("PWRUniverse", PicturePack.SourceNameFromDatabasePath(
                Path.Combine(root, "Database", "Intros", "PWRUniverse", "SaveGames", "Career", "PWRsave.mdb")));
            Assert.AreEqual("PWRUniverse", PicturePack.SourceNameFromDatabasePath(
                Path.Combine(root, "Database", "Intros", "PWRUniverse", "PWRDefault.mdb")));
        }
        finally { if (Directory.Exists(root)) Directory.Delete(root, true); }
    }

    [TestMethod]
    public void ImportGoesIntoSelectedPackAndDoesNotOverwrite()
    {
        const string png = "iVBORw0KGgoAAAANSUhEUgAAAAIAAAACCAIAAAD91JpzAAAAFklEQVR4nGP8z8DAwMDAxMDAwMDAAAANHQEDasKb6QAAAABJRU5ErkJggg==";
        var root = Path.Combine(Path.GetTempPath(), "pwr-import-" + Guid.NewGuid().ToString("N"));
        try
        {
            Directory.CreateDirectory(root);
            var source = Path.Combine(root, "worker.png");
            File.WriteAllBytes(source, Convert.FromBase64String(png));
            var pictureRoot = Path.Combine(root, "Pictures");
            var pack = new PicturePack(pictureRoot, "PWRUniverse");
            Assert.AreEqual("worker.png", pack.Import(source, "People"));
            Assert.AreEqual("worker_1.png", pack.Import(source, "People"));
            Assert.IsTrue(File.Exists(Path.Combine(pictureRoot, "PWRUniverse", "People", "worker.png")));
            Assert.IsFalse(Directory.Exists(Path.Combine(pictureRoot, "People")));
            Assert.IsFalse(Directory.Exists(Path.Combine(pictureRoot, "Default")));
        }
        finally { if (Directory.Exists(root)) Directory.Delete(root, true); }
    }

    [TestMethod]
    public void PicturePackNamesAreNotPathsOrAssetCategories()
    {
        Assert.ThrowsExactly<ArgumentException>(() => new PicturePack("../Other"));
        Assert.ThrowsExactly<ArgumentException>(() => new PicturePack("People"));
        Assert.ThrowsExactly<ArgumentException>(() => new PicturePack("Defaults"));
        Assert.ThrowsExactly<ArgumentException>(() => new PicturePack("PWRUniverse").DirectoryFor("../Other"));
        Assert.AreEqual("Default", new PicturePack(null).Name);
    }

    [TestMethod]
    public void ValidMdbSelectionWinsAndLegacyMarkerIsMigratedOnlyWhenNeeded()
    {
        var root = Path.Combine(Path.GetTempPath(), "pwr-settings-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            var marker = Path.Combine(root, ".active-database.txt");
            File.WriteAllText(marker, @"F:\Old Install\Database\PWRUniverse");
            string? stored = null;
            bool Installed(string candidate) => candidate is "Other" or "PWRUniverse";
            Assert.AreEqual("Other", GameSelectionSettings.ResolveSelection("Other", marker, Installed, value => stored = value));
            Assert.IsNull(stored);
            Assert.IsFalse(File.Exists(marker));

            File.WriteAllText(marker, @"F:\Old Install\Database\PWRUniverse");
            Assert.AreEqual("PWRUniverse", GameSelectionSettings.ResolveSelection("Default", marker, Installed, value => stored = value));
            Assert.AreEqual("PWRUniverse", stored);
            Assert.IsFalse(File.Exists(marker));

            File.WriteAllText(marker, @"F:\Old Install\Database\PWRUniverse");
            Assert.IsNull(GameSelectionSettings.ResolveSelection(null, marker, Installed, _ => throw new IOException("MDB locked")));
            Assert.IsTrue(File.Exists(marker));
        }
        finally { Directory.Delete(root, true); }
    }

    [TestMethod]
    public void SettingsNamesResolveRelativeToInstallationNotStoredDrive()
    {
        Assert.AreEqual("PWRUniverse", GameSelectionSettings.InstalledName(@"F:\Games\PWR\Database\PWRUniverse"));
        Assert.AreEqual("Default", GameSelectionSettings.InstalledName("Default"));
        Assert.AreEqual("My Skin", GameSelectionSettings.InstalledName(@"F:\Old\Skins\My Skin\"));
        Assert.IsNull(GameSelectionSettings.InstalledName(".."));
        Assert.AreEqual(Path.Combine(GamePaths.Root, "System", "PWRSettings.mdb"), GamePaths.SettingsDatabase);
        Assert.AreEqual(Path.Combine(GamePaths.Root, "Skins", "Default"), GamePaths.DefaultSkin);
    }
}
