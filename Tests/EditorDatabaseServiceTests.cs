using System.IO;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using PWR.Database;
using PWR.Services;

namespace PWR.Tests;

[TestClass]
public sealed class EditorDatabaseServiceTests
{
    [TestMethod]
    public void InstalledTemplateUsesSystemDirectory()
    {
        Assert.AreEqual(Path.Combine(GamePaths.System, "PWRDefault.mdb"), GamePaths.DefaultDatabaseTemplate);
    }

    [TestMethod]
    public void CreationCopiesBytesAndDoesNotAlterTemplate()
    {
        var directory = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            // Synthetic bytes exercise file-copy semantics only, not the Access provider.
            var template = Path.Combine(directory, "PWRDefault.mdb");
            var destination = Path.Combine(directory, "TestDatabase.mdb");
            var original = new byte[] {1, 2, 3, 4};
            File.WriteAllBytes(template, original);
            var service = new EditorDatabaseService(template);
            Assert.AreEqual(destination, service.CreateDatabase(destination));
            CollectionAssert.AreEqual(original, File.ReadAllBytes(destination));
            File.WriteAllBytes(destination, new byte[] {9});
            CollectionAssert.AreEqual(original, File.ReadAllBytes(template));
            Assert.ThrowsExactly<IOException>(() => service.CreateDatabase(destination));
            CollectionAssert.AreEqual(new byte[] {9}, File.ReadAllBytes(destination));
            Assert.ThrowsExactly<InvalidOperationException>(() => service.CreateDatabase(template));
            CollectionAssert.AreEqual(original, File.ReadAllBytes(template));
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }

    [TestMethod]
    public void MissingTemplateOrInvalidDestinationFailsWithoutCreatingDatabase()
    {
        var directory = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            var template = Path.Combine(directory, "PWRDefault.mdb");
            var destination = Path.Combine(directory, "NewDatabase.mdb");
            var service = new EditorDatabaseService(template);
            Assert.ThrowsExactly<FileNotFoundException>(() => service.CreateDatabase(destination));
            Assert.IsFalse(File.Exists(destination));
            File.WriteAllBytes(template, new byte[] {1});
            Assert.ThrowsExactly<ArgumentException>(() => service.CreateDatabase(Path.Combine(directory, "NewDatabase.txt")));
            Assert.ThrowsExactly<DirectoryNotFoundException>(() => service.CreateDatabase(Path.Combine(directory, "Missing", "NewDatabase.mdb")));
            Assert.AreEqual(1, Directory.GetFiles(directory).Length);
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }
    [TestMethod]
    public void NamedCreationBuildsIndependentDatabaseFolder()
    {
        var directory=Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            var template=Path.Combine(directory,"PWRDefault.mdb");
            var original=new byte[]{4,3,2,1};
            File.WriteAllBytes(template,original);
            var root=Path.Combine(directory,"Database");
            var service=new EditorDatabaseService(template);
            var result=service.CreateNamedDatabase("DNA 2010",root);
            Assert.AreEqual(Path.Combine(root,"DNA 2010"),result.FolderPath);
            Assert.IsTrue(Directory.Exists(result.IntrosPath));
            Assert.IsTrue(Directory.Exists(result.SaveGamesPath));
            Assert.AreEqual(0,Directory.GetFileSystemEntries(result.IntrosPath).Length);
            Assert.AreEqual(0,Directory.GetFileSystemEntries(result.SaveGamesPath).Length);
            Assert.AreEqual(3,Directory.GetFileSystemEntries(result.FolderPath).Length);
            CollectionAssert.AreEqual(original,File.ReadAllBytes(result.DefaultDatabasePath));
            File.WriteAllBytes(result.DefaultDatabasePath,new byte[]{9});
            CollectionAssert.AreEqual(original,File.ReadAllBytes(template));
            Assert.ThrowsExactly<IOException>(()=>service.CreateNamedDatabase("dna 2010",root));
            CollectionAssert.AreEqual(new byte[]{9},File.ReadAllBytes(result.DefaultDatabasePath));
            var other=service.CreateNamedDatabase("Other",root);
            CollectionAssert.AreEqual(original,File.ReadAllBytes(other.DefaultDatabasePath));
            Assert.AreEqual(2,Directory.GetDirectories(root).Length);
        }
        finally {Directory.Delete(directory,true);}
    }
    [TestMethod]
    public void InvalidNamesAndMissingTemplateDoNotCreateFolders()
    {
        var directory=Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            var root=Path.Combine(directory,"Database");
            var template=Path.Combine(directory,"PWRDefault.mdb");
            var service=new EditorDatabaseService(template);
            Assert.ThrowsExactly<FileNotFoundException>(()=>service.CreateNamedDatabase("Valid",root));
            Assert.IsFalse(Directory.Exists(root));
            File.WriteAllBytes(template,new byte[]{1});
            foreach(var invalid in new[]{" ","..","../outside","A\\B","C:Name","CON","COM1.txt","Name.","A?B"})
                Assert.ThrowsExactly<ArgumentException>(()=>service.CreateNamedDatabase(invalid,root));
            Assert.IsFalse(Directory.Exists(root));
        }
        finally {Directory.Delete(directory,true);}
    }
    [TestMethod]
    public void ListDatabasesShowsPublishedFoldersOnly()
    {
        var directory = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            var master = Path.Combine(directory, "PWRDefault.mdb");
            File.WriteAllBytes(master, new byte[] { 1 });
            var root = Path.Combine(directory, "Database");
            var service = new EditorDatabaseService(master);
            Assert.AreEqual(0, service.ListDatabases(root).Count);
            service.CreateNamedDatabase("Zulu", root);
            service.CreateNamedDatabase("Alpha", root);
            Directory.CreateDirectory(Path.Combine(root, "Intros"));
            Directory.CreateDirectory(Path.Combine(root, "Unrelated"));
            var staged = Path.Combine(root, ".pwr-create-test");
            Directory.CreateDirectory(staged);
            File.Copy(master, Path.Combine(staged, "PWRDefault.mdb"));
            var found = service.ListDatabases(root);
            CollectionAssert.AreEqual(new[] { "Alpha", "Zulu" }, found.Select(d => d.Name).ToArray());
            Assert.AreEqual(Path.Combine(root, "Alpha", "PWRDefault.mdb"), found[0].DefaultDatabasePath);
        }
        finally { Directory.Delete(directory, true); }
    }
}
