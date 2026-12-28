using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using PWR.Services;
using PWR.Views;
using PWR.ViewModels;

namespace PWR.Tests;

[TestClass]
public sealed class InsiderNewsTests
{
    [STATestMethod]
    public void DesignerPopulatesAllThreePanelsAndHeadlineSelection()
    {
        var news = new NewsDesignData();
        Assert.AreEqual(6, news.Headlines.Count);
        Assert.AreEqual(3, news.Results.Count);
        Assert.AreEqual("1. Your #1 Wrestling Resource", news.Headlines[0].HeadlineText);
        Assert.AreEqual("AJ CASSIDY", news.SelectedStory?.PortraitName);
        news.SelectedStory = news.Headlines[2];
        Assert.AreEqual("AJ Cassidy Signs Multi-Year Extension", news.SelectedStory.Title);
        news.SelectNewsCommand.Execute(null);
        Assert.AreEqual(news.Headlines[0], news.SelectedStory);
    }

    [STATestMethod]
    public void RuntimeDoesNotFillMissingNewsOrResultsWithMockupRecords()
    {
        var data = new InsiderSnapshot("01 January 2010", [new("Welcome", "Real snapshot")], []);
        var vm = new NewsViewModel(data);
        Assert.AreEqual(1, vm.Headlines.Count);
        Assert.AreEqual("Welcome", vm.SelectedStory?.Title);
        Assert.AreEqual(0, vm.Results.Count);
        Assert.IsFalse(vm.HasResults);
        Assert.IsFalse(vm.CanOpenProfile);
    }

    [STATestMethod]
    public void ShellRetainsTheStartingChoiceWithoutApplyingAnAssignment()
    {
        var session = new NewGameSession("Test", "", "", "", "Test", [], 1);
        var choice = new StartingCompanyChoice(42, StartingCompanyRole.Booker);
        var avatar = new AvatarWorkerData { WorkerUid = 12, Name = "Selected Avatar" };
        var back = false;
        var shell = new GameShellViewModel(session.SaveName,
            new InsiderSnapshot("01 January 2010", [new("Welcome", "Welcome to Insider")], []),
            () => back = true, session: session, avatar: avatar, startingChoice: choice);
        Assert.AreSame(session, shell.Session);
        Assert.AreEqual(choice, shell.StartingChoice);
        Assert.AreSame(shell.News, shell.CurrentSection);
        Assert.AreEqual("SELECTED AVATAR", shell.News.SelectedStory?.PortraitName);
        Assert.IsTrue(shell.News.CanOpenProfile);
        Assert.IsFalse(back);
        shell.BackCommand.Execute(null);
        Assert.IsTrue(back);
    }

    [STATestMethod]
    public void CompanyChoiceCanNavigateWithoutRequiringADatabaseWrite()
    {
        CompanySelectionViewModel? visited = null;
        var vm = new CompanyPreview(page => visited = page);
        vm.PlayAsBookerCommand.Execute(null);
        Assert.AreSame(vm, visited);
        Assert.AreEqual(new StartingCompanyChoice(42, StartingCompanyRole.Booker), vm.PendingChoice);
    }

    private sealed class CompanyPreview : CompanySelectionViewModel
    {
        public CompanyPreview(System.Action<CompanySelectionViewModel> next)
            : base(new NewGameSession("Test", "", "", "", "", [], 1),
                new AvatarWorkerData { Name = "Preview" }, "", () => { },
                [new CompanySelectionData { CompanyUid = 42, Name = "Test Company" }], next) { }
    }
}
