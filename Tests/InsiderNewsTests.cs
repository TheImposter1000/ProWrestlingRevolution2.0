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
        Assert.IsFalse(news.CanOpenProfile);
        news.SelectedStory = news.Headlines[2];
        Assert.AreEqual("Male Wrestler of the Year: 2021", news.SelectedStory.Title);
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

    private static InsiderAwardResult Award(InsiderAwardCategory category, int uid, string name,
        InsiderFeaturedWorker? worker = null) => new(category, $"worker:{uid}", name, Worker: worker);

    [TestMethod]
    public void StarterNewsUsesLatestCompletedEditionAndOnlyMaleWrestlerOfTheYear()
    {
        var era = new InsiderEra(new DateTime(2027, 1, 1), 4460, 94, 6, 3);
        var worker = new InsiderFeaturedWorker(22, "Recorded Winner", "Recorded bio", ["DNA"], ["World Title"]);
        var entries = new InsiderAwardEdition[]
        {
            new(2025, [Award(InsiderAwardCategory.MaleWrestler, 11, "Old Winner")]),
            new(2026, [Award(InsiderAwardCategory.MaleWrestler, 22, worker.Name, worker),
                Award(InsiderAwardCategory.FemaleWrestler, 33, "Other Winner")]),
            new(2027, [Award(InsiderAwardCategory.MaleWrestler, 44, "Future Winner")])
        };
        var stories = InsiderNewsService.BuildStartingStories(era, entries);
        CollectionAssert.AreEqual(new[] { "Your #1 Wrestling Resource", "The State of the Wrestling Industry", "Male Wrestler of the Year: 2026" },
            stories.Select(story => story.Title).ToArray());
        StringAssert.Contains(stories[1].Body, "January 2027");
        StringAssert.Contains(stories[1].Body, "conditions are improving in 6 regions");
        StringAssert.Contains(stories[1].Body, "94 active promotions");
        Assert.AreEqual(22, stories[2].FeaturedWorker?.WorkerUid);
        StringAssert.Contains(stories[2].Body, "2026 PWR Insider Annual Awards");
        Assert.IsFalse(stories[2].Body.Contains("World Title"));
        Assert.IsFalse(stories[2].Body.Contains("Other Winner"));
        StringAssert.Contains(stories[2].Body, "first time");
    }

    [TestMethod]
    public void SpotlightKeepsBiographyAndCurrentAffiliationsInProfile()
    {
        var worker = new InsiderFeaturedWorker(22, "Brock Larkin",
            "His raw profile contains test text.", ["Crownline Pro Wrestling"], ["CPW Tag Team Championship"]);
        var stories = InsiderNewsService.BuildStartingStories(new InsiderEra(new DateTime(2027, 1, 1), 223, 3),
            [new InsiderAwardEdition(2026, [Award(InsiderAwardCategory.MaleWrestler, 22, worker.Name, worker)])]);
        StringAssert.Contains(stories[2].Body, "Brock Larkin has been named Male Wrestler of the Year");
        Assert.IsFalse(stories[2].Body.Contains("raw profile", StringComparison.OrdinalIgnoreCase));
        Assert.IsFalse(stories[2].Body.Contains("CPW Tag Team Championship"));
        StringAssert.Contains(stories[2].FeaturedWorker!.ProfileText, "raw profile");
        Assert.IsFalse(stories[1].Body.Contains("database", StringComparison.OrdinalIgnoreCase));
    }

    [TestMethod]
    public void MissingOrConflictingAwardDoesNotInventOrSubstituteWinner()
    {
        var old = Award(InsiderAwardCategory.MaleWrestler, 1, "Old Winner");
        var stories = InsiderNewsService.BuildStartingStories(
            new InsiderEra(new DateTime(2023, 8, 1), null, null),
            [new(2021, [old]), new(2022, [Award(InsiderAwardCategory.FemaleWrestler, 2, "Female Winner")]),
                new(2023, [old])]);
        Assert.AreEqual(3, stories.Count);
        Assert.IsNull(stories[2].FeaturedWorker);
        StringAssert.Contains(stories[2].Body, "2022");
        StringAssert.Contains(stories[2].Body, "not been confirmed");
        var conflict = InsiderAwardNews.StartingStory(new DateTime(2023, 1, 1),
            [new(2022, [old, Award(InsiderAwardCategory.MaleWrestler, 2, "Conflicting Winner")])]);
        StringAssert.Contains(conflict.Body, "not been confirmed");
        var missing = InsiderAwardNews.StartingStory(new DateTime(2010, 1, 1), [new(2011, [old])]);
        StringAssert.Contains(missing.Body, "not yet available");
    }

    [TestMethod]
    public void AnnualAwardsUseAllCategoriesAndOnlyPublishAfterYearEnd()
    {
        var winners = Enum.GetValues<InsiderAwardCategory>().Select((category, i) =>
            Award(category, i + 1, $"Winner {i + 1}")).ToArray();
        var editions = new InsiderAwardEdition[] { new(2026, winners), new(2027, winners) };
        var start = new DateTime(2026, 1, 1);
        Assert.AreEqual(0, InsiderAwardNews.AnnualStories(start, new DateTime(2026, 12, 31), editions).Count);
        var stories = InsiderAwardNews.AnnualStories(start, new DateTime(2027, 1, 1), editions);
        Assert.AreEqual(22, stories.Count);
        Assert.AreEqual(22, stories.Select(s => s.Origin).Distinct().Count());
        Assert.IsTrue(stories.All(s => s.Published == new DateTime(2027, 1, 1)));
        Assert.AreEqual(0, InsiderAwardNews.AnnualStories(new DateTime(2027, 1, 1), new DateTime(2027, 1, 2), editions).Count);
        Assert.AreEqual(3, InsiderNewsService.BuildStartingStories(new(new DateTime(2027, 1, 1), null, null), editions).Count);
    }

    [TestMethod]
    public void AwardCopyDistinguishesFirstRepeatAndConsecutiveWins()
    {
        var award = Award(InsiderAwardCategory.MaleWrestler, 22, "Winner");
        var other = Award(InsiderAwardCategory.MaleWrestler, 23, "Other Winner");
        var editions = new InsiderAwardEdition[]
        {
            new(2022, [award]), new(2023, [other]), new(2024, [award, award]),
            new(2025, [award]), new(2026, [other])
        };
        var articles = InsiderAwardNews.AnnualStories(new DateTime(2022, 1, 1), new DateTime(2027, 1, 1), editions);
        StringAssert.Contains(articles.Single(a => a.Published.Year == 2023).Story.Body, "For the first time");
        StringAssert.Contains(articles.Single(a => a.Published.Year == 2025).Story.Body, "For the second time");
        StringAssert.Contains(articles.Single(a => a.Published.Year == 2026).Story.Body, "For the second consecutive year");
        StringAssert.Contains(articles.Single(a => a.Published.Year == 2027).Story.Body, "For the second time");
    }

    [TestMethod]
    public void MidyearReportUsesFrozenSixMonthLeadersWithoutConferringAnAward()
    {
        var winner = Award(InsiderAwardCategory.MaleWrestler, 22, "Midyear Leader");
        var report = new InsiderMidyearReport(2026, new(2026, 1, 1), new(2026, 6, 30), [winner]);
        var start = new DateTime(2026, 1, 1);
        Assert.AreEqual(0, InsiderAwardNews.MidyearStories(start, new(2026, 6, 30), [report]).Count);
        Assert.AreEqual(0, InsiderAwardNews.MidyearStories(start.AddMonths(2), new(2026, 7, 1), [report]).Count);
        Assert.AreEqual(0, InsiderAwardNews.MidyearStories(start, new(2026, 7, 1),
            [report with { PeriodEnd = new DateTime(2026, 7, 1) }]).Count);
        var article = InsiderAwardNews.MidyearStories(start, new(2026, 7, 1), [report, report]).Single();
        Assert.AreEqual(new DateTime(2026, 7, 1), article.Published);
        Assert.AreEqual("The Year So Far: Male Wrestler of the Year", article.Story.Title);
        StringAssert.Contains(article.Story.Body, "Midyear Leader currently leads the race");
        Assert.IsFalse(article.Story.Body.Contains("has been named"));
        Assert.AreEqual(0, InsiderAwardNews.AnnualStories(start, new(2027, 1, 1), []).Count);
    }

    [TestMethod]
    public void FeedOrdersByDateAndDeduplicatesBySourceOccurrence()
    {
        var date = new DateTime(2027, 1, 1);
        var news = new InsiderDatedStory[]
        {
            new(date.AddDays(-1), "show:1", new("Older show", "Body")),
            new(date, "show:2", new("Latest show", "Body")),
            new(date, "show:2", new("Duplicate", "Body"))
        };
        var stories = InsiderNewsService.BuildFeed([new("Welcome", "Body")], news);
        CollectionAssert.AreEqual(new[] { "Latest show", "Older show", "Welcome" },
            stories.Select(a => a.Title).ToArray());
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
            () => back = true, () => { }, session: session, avatar: avatar, startingChoice: choice);
        Assert.AreSame(session, shell.Session);
        Assert.AreEqual(choice, shell.StartingChoice);
        Assert.AreSame(shell.News, shell.CurrentSection);
        Assert.AreSame(avatar, shell.Avatar);
        Assert.IsFalse(shell.News.CanOpenProfile);
        Assert.IsFalse(shell.News.SelectedStory!.Body.Contains(avatar.Name, StringComparison.OrdinalIgnoreCase));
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
