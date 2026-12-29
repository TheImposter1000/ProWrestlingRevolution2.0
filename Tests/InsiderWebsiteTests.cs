using System;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using PWR.Services;
using PWR.ViewModels;
using PWR.Views;

namespace PWR.Tests;

[TestClass]
public sealed class InsiderWebsiteTests
{
    [STATestMethod]
    public void EveryRightHandDestinationOpensAndReturnsToTheExistingNewsHub()
    {
        var shell = new GameShellViewModel("Test", NewsDesignData.Preview(), () => { }, () => { });
        var destinations = new[]
        {
            (shell.News.SelectNewsCommand, InsiderSection.News), (shell.News.SelectDiaryCommand, InsiderSection.Diary),
            (shell.News.SelectRankingCommand, InsiderSection.Ranking), (shell.News.SelectPower500Command, InsiderSection.Power500),
            (shell.News.SelectHallOfImmortalsCommand, InsiderSection.HallOfImmortals),
            (shell.News.SelectHallOfFameCommand, InsiderSection.HallOfFame),
            (shell.News.SelectAnnualAwardsCommand, InsiderSection.AnnualAwards),
            (shell.News.SelectMostPopularCommand, InsiderSection.MostPopular),
            (shell.News.SelectRecordsCommand, InsiderSection.Records), (shell.News.SelectOnThisDayCommand, InsiderSection.OnThisDay)
        };
        foreach (var (command, destination) in destinations)
        {
            command.Execute(null);
            Assert.IsInstanceOfType<InsiderWebsitePageViewModel>(shell.CurrentSection);
            var page = (InsiderWebsitePageViewModel)shell.CurrentSection;
            Assert.AreEqual(destination, page.Section);
            Assert.AreSame(shell.News, page.News);
            page.BackCommand.Execute(null);
            Assert.AreSame(shell.News, shell.CurrentSection);
        }
        shell.News.SelectPower500Command.Execute(null);
        shell.NewsCommand.Execute(null);
        Assert.AreSame(shell.News, shell.CurrentSection);
    }

    [TestMethod]
    public void RankingsUseRecordedCompletedEditionsAndRejectConflictingEntries()
    {
        var a = new InsiderFeaturedWorker(1, "A", "", [], []);
        var b = new InsiderFeaturedWorker(2, "B", "", [], []);
        var entries = InsiderWebsiteProjection.Rankings(
            [new(2025, 3, a), new(2025, 1, b), new(2026, 2, a), new(2027, 1, a),
             new(2024, 1, a), new(2024, 1, b), new(2023, 1, a), new(2023, 1, a)],
            new DateTime(2026, 7, 1));
        CollectionAssert.AreEqual(new[] { 2025, 2025, 2023 }, entries.Select(r => r.Year).ToArray());
        CollectionAssert.AreEqual(new[] { 1, 3, 1 }, entries.Select(r => r.Position).ToArray());
    }

    [STATestMethod]
    public void SelectingPower500YearAndWorkerChangesOnlyThatYearsHistory()
    {
        var snapshot = NewsDesignData.Preview();
        var page = new InsiderWebsitePageViewModel(InsiderSection.Power500, new NewsViewModel(snapshot), snapshot.Archive, () => { });
        Assert.AreEqual(2021, page.RankingYear);
        Assert.AreEqual(1, page.SelectedRank?.Position);
        StringAssert.Contains(page.Review!.Placement, "up from #3 in 2020");
        Assert.AreEqual("1 wins, 0 draws, 1 losses", page.Review.Record);
        Assert.AreEqual("92", page.Review.Average);
        Assert.AreEqual(2, page.Review.Matches.Count);
        page.SelectedRank = page.RankingEntries[1];
        Assert.AreEqual("Aaron Andrews", page.SelectedRank.Worker.Name);
        page.RankingYear = 2020;
        Assert.AreEqual(1, page.SelectedRank?.Position);
        Assert.AreEqual(0, page.Review!.Matches.Count);
        page.RankSearch = "AJ Cassidy";
        Assert.AreEqual("AJ Cassidy", page.SelectedRank?.Worker.Name);
        Assert.AreEqual(3, page.SelectedRank?.Position);
    }

    [TestMethod]
    public void ReviewDoesNotTurnNoContestIntoWinOrCountOtherYears()
    {
        var a = new InsiderFeaturedWorker(1, "A", "", [], []);
        var rank = new InsiderRankedWorker(2025, 4, a);
        var date = new DateTime(2025, 5, 1);
        var rows = new InsiderHistoricalMatch[]
        {
            new(1, date, "A wins", "Show", 96, 1, 1, [new(1, 1), new(2, 2)]),
            new(2, date.AddDays(1), "A draws", "Show", 90, 7, 0, [new(1, 1), new(2, 2)]),
            new(3, date.AddDays(2), "No contest", "Show", 75, 10, 0, [new(1, 1), new(2, 2)]),
            new(4, date.AddYears(-1), "Previous year", "Show", 100, 1, 1, [new(1, 1)]),
            new(5, date, "Other wrestlers", "Show", 100, 1, 1, [new(2, 1), new(3, 2)])
        };
        var review = InsiderWebsiteProjection.Review(rank, [rank], rows, new DateTime(2026, 1, 1));
        Assert.AreEqual(3, review.Matches.Count);
        Assert.AreEqual("1 wins, 1 draws, 0 losses, 1 other/unclassified", review.Record);
        StringAssert.Contains(review.High, "96");
        StringAssert.Contains(review.Low, "75");
    }

    [STATestMethod]
    public void HallAndAnniversarySelectionsUseExistingRecordsOnly()
    {
        var snapshot = NewsDesignData.Preview();
        var news = new NewsViewModel(snapshot);
        var fame = new InsiderWebsitePageViewModel(InsiderSection.HallOfFame, news, snapshot.Archive, () => { });
        Assert.AreEqual(2, fame.HallEntries.Count);
        Assert.IsFalse(fame.IsTag);
        fame.SelectedHall = fame.HallEntries.Single(h => h.IsTag);
        Assert.IsTrue(fame.IsTag);
        Assert.AreEqual("Aaron Andrews", fame.SelectedHall.Second?.Name);
        var immortals = new InsiderWebsitePageViewModel(InsiderSection.HallOfImmortals, news, snapshot.Archive, () => { });
        Assert.IsTrue(immortals.HallEntries.All(h => h.IsImmortal));
        var anniv = new InsiderWebsitePageViewModel(InsiderSection.OnThisDay, news, snapshot.Archive, () => { });
        Assert.AreEqual("AJ Cassidy", anniv.AnniversaryRows.Single().Label);
        anniv.SelectedCategory = InsiderAnniversaryCategory.Deaths;
        Assert.AreEqual(0, anniv.AnniversaryRows.Count);
        anniv.SelectedCategory = InsiderAnniversaryCategory.LegendaryMatches;
        StringAssert.Contains(anniv.AnniversaryRows.Single().Value, "96");
        Assert.IsTrue(InsiderWebsiteProjection.Anniversary(new DateTime(2000, 8, 1), new DateTime(2022, 8, 1)));
        Assert.IsFalse(InsiderWebsiteProjection.Anniversary(new DateTime(2023, 8, 1), new DateTime(2022, 8, 1)));
    }
}
