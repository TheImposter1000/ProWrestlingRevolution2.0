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

    [TestMethod]
    public void TitleMenuNavigatesAndReturnsToHome()
    {
        var exitCalls = 0;
        var shell = new MainViewModel(new AccessDatabaseService(),
            new PWR.Services.FileDialogService(), new PWR.Services.DiagnosticLog(),
            () => exitCalls++);
        var home = (HomeViewModel)shell.CurrentPage;
        foreach (var (command, title) in new[]
        {
            (home.NewGameCommand, "New Game"), (home.LoadGameCommand, "Load Game")
        })
        {
            command.Execute(null);
            var page = (MenuPageViewModel)shell.CurrentPage;
            Assert.AreEqual(title, page.Title);
            page.BackCommand.Execute(null);
            Assert.AreSame(home, shell.CurrentPage);
        }
        home.EditorCommand.Execute(null);
        var editor = (EditorViewModel)shell.CurrentPage;
        Assert.IsTrue(shell.IsEditorFrameworkVisible);
        editor.DiagnosticsCommand.Execute(null);
        Assert.IsInstanceOfType<DatabaseViewModel>(shell.CurrentPage);
        Assert.IsFalse(shell.IsEditorFrameworkVisible);
        shell.EditorCommand.Execute(null);
        Assert.AreSame(editor, shell.CurrentPage);
        Assert.IsTrue(shell.IsEditorFrameworkVisible);
        editor.BackCommand.Execute(null);
        Assert.AreSame(home, shell.CurrentPage);
        Assert.IsFalse(shell.IsEditorFrameworkVisible);

        home.OptionsCommand.Execute(null);
        var options = (OptionsViewModel)shell.CurrentPage;
        foreach (var (command, title) in new[]
        {
            (options.DatabaseSelectorCommand, "Database Selector"),
            (options.SkinSelectorCommand, "Skin Selector"),
            (options.AchievementsCommand, "Achievements"),
            (options.CreditsCommand, "Credits")
        })
        {
            command.Execute(null);
            var page = (MenuPageViewModel)shell.CurrentPage;
            Assert.AreEqual(title, page.Title);
            page.BackCommand.Execute(null);
            Assert.AreSame(options, shell.CurrentPage);
        }
        options.BackCommand.Execute(null);
        Assert.AreSame(home, shell.CurrentPage);
        home.ExitCommand.Execute(null);
        Assert.AreEqual(1, exitCalls);
    }
}
