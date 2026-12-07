using System.IO;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using PWR.Database;
using PWR.ViewModels;

namespace PWR.Tests;
[TestClass]
public sealed class FoundationTests
{
    [TestMethod]
    public void RejectsNonMdbExtension()
    {
        Assert.ThrowsExactly<ArgumentException>(() =>
            AccessDatabaseService.ValidateMdbPath("test.accdb"));
    }

    [TestMethod]
    public void RejectsMissingMdbBeforeOpeningProvider()
    {
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".mdb");
        Assert.ThrowsExactly<FileNotFoundException>(() =>
            AccessDatabaseService.ValidateMdbPath(path));
    }

    [TestMethod]
    public void ValidatesExistingMdbPathWithoutChangingFile()
    {
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".mdb");
        try
        {
            File.WriteAllText(path, "test marker");
            Assert.AreEqual(Path.GetFullPath(path), AccessDatabaseService.ValidateMdbPath(path));
            Assert.AreEqual("test marker", File.ReadAllText(path));
        }
        finally { File.Delete(path); }
    }

    [TestMethod]
    public void NavigationCommandInvokesAction()
    {
        var calls = 0;
        var command = new RelayCommand(() => calls++);
        Assert.IsTrue(command.CanExecute(null));
        command.Execute(null);
        Assert.AreEqual(1, calls);
    }
}
