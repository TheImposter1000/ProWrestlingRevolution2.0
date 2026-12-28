using System;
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
        Assert.AreEqual(3, news.Headlines.Count);
        Assert.AreEqual(6, news.Results.Count);
        Assert.AreEqual("DNA Ignition", news.Results[0].Name);
        Assert.AreEqual("DNA King of Kings", news.Results[5].Name);
        Assert.AreEqual("1. Your #1 Wrestling Resource", news.Headlines[0].HeadlineText);
        Assert.AreEqual("AJ CASSIDY", news.SelectedStory?.PortraitName);
        news.SelectedStory = news.Headlines[2];
        Assert.AreEqual("The Face of Wrestling", news.SelectedStory.Title);
        Assert.AreEqual("AJ Cassidy", news.SelectedStory.FeaturedWorker?.Name);
        Assert.IsTrue(news.CanOpenProfile);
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

    [TestMethod]
    public void StarterNewsUsesCurrentEraAndLatestRecordedPower500NumberOne()
    {
        var era = new InsiderEra(new DateTime(2022, 8, 1), "Summer 2022", "The approved era overview.", 4460, 94);
        var entries = new InsiderPower500Entry[]
        {
            new(2021, 1, 11),
            new(2022, 1, 22),
            new(2022, 2, 33),
            new(2023, 1, 44)
        };
        var worker = new InsiderFeaturedWorker(22, "Recorded Leader", "Recorded bio", ["DNA"], ["World Title"]);
        var stories = InsiderNewsService.BuildStartingStories(era, entries, uid => uid == 22 ? worker : null);
        CollectionAssert.AreEqual(new[] { "Your #1 Wrestling Resource", "The State of the Wrestling Industry", "The Face of Wrestling" },
            stories.Select(story => story.Title).ToArray());
        StringAssert.Contains(stories[1].Body, "August 2022");
        StringAssert.Contains(stories[1].Body, "The approved era overview.");
        StringAssert.Contains(stories[1].Body, "94 active promotions");
        Assert.AreEqual(22, stories[2].FeaturedWorker?.WorkerUid);
        StringAssert.Contains(stories[2].Body, "2022 Power 500");
        StringAssert.Contains(stories[2].Body, "World Title");
    }

    [TestMethod]
    public void LatestEditionWithoutNumberOneNeverSubstitutesAnotherWorker()
    {
        var era = new InsiderEra(new DateTime(2022, 8, 1), "", "", null, null);
        var entries = new InsiderPower500Entry[] { new(2021, 1, 11), new(2022, 2, 33), new(2023, 1, 44) };
        var lookedUp = false;
        var stories = InsiderNewsService.BuildStartingStories(era, entries, _ =>
        {
            lookedUp = true;
            return null;
        });
        Assert.IsFalse(lookedUp);
        Assert.AreEqual(3, stories.Count);
        Assert.IsNull(stories[2].FeaturedWorker);
        StringAssert.Contains(stories[2].Body, "2022 Power 500");
        StringAssert.Contains(stories[2].Body, "could not be verified");
    }

    [TestMethod]
    public void NoPower500EditionDoesNotManufactureAFeature()
    {
        var stories = InsiderNewsService.BuildStartingStories(
            new InsiderEra(new DateTime(2010, 1, 1), "", "", null, null),
            [new InsiderPower500Entry(2011, 1, 1)], _ => throw new InvalidOperationException("Future ranking used"));
        Assert.AreEqual(3, stories.Count);
        Assert.IsNull(stories[2].FeaturedWorker);
        StringAssert.Contains(stories[2].Body, "No Power 500 edition");
    }

    [TestMethod]
    public void ResultsAreCompletedShowOccurrencesInDescendingDateOrder()
    {
        var date = new DateTime(2022, 8, 2);
        var shows = new InsiderResult[]
        {
            new("DNA Ignition", date.AddDays(-7), 1),
            new("DNA XGEN Elite", date.AddDays(-4), 2),
            new("DNA Ignition", date, 3),
            new("Tokyo Rumble", date.AddDays(-2), 4),
            new("Friday Night Clash", date.AddDays(-5), 5),
            new("SummerSonic", date.AddDays(-3), 6),
            new("Unplayed show", date.AddDays(1), 7),
            new("Undated show", null, 8),
            new("", date, 9)
        };

        var results = InsiderNewsService.CompletedShows(shows, date);
        Assert.AreEqual(6, results.Count);
        CollectionAssert.AreEqual(new[] { 3, 4, 6, 2, 5, 1 },
            results.Select(show => show.ShowHistoryUid!.Value).ToArray());
        Assert.AreEqual(2, results.Count(show => show.Name == "DNA Ignition"));
        Assert.IsTrue(results.All(show => show.ShowDate <= date));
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
