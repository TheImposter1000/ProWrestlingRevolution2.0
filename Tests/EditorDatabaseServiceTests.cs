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
}
