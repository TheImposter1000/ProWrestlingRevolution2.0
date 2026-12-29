using System;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using PWR.Services;
using PWR.Simulation;
using PWR.ViewModels;
using PWR.Views;

namespace PWR.Tests;

[TestClass]
public sealed class OfficeDashboardTests
{
    [STATestMethod]
    public void InsiderRemainsLandingAndOfficeBriefcaseOpensOffice()
    {
        var snapshot = NewsDesignData.Preview() with { Office = OfficeDesignData.Preview() };
        var shell = new GameShellViewModel("Test", snapshot, () => { }, () => { });
        Assert.AreSame(shell.News, shell.CurrentSection);
        shell.OfficeCommand.Execute(null);
        Assert.AreSame(shell.Office, shell.CurrentSection);
        Assert.AreEqual("The Dynamic National Alliance office", shell.Office.Title);
        shell.BackCommand.Execute(null);
        Assert.AreSame(shell.News, shell.CurrentSection);
        shell.OfficeCommand.Execute(null);
        shell.NewsCommand.Execute(null);
        Assert.AreSame(shell.News, shell.CurrentSection);
    }

    [STATestMethod]
    public void ConfirmedPmUsesOnlyArtworkSlotsAllowedAtNight()
    {
        var shell = new GameShellViewModel("Test", NewsDesignData.Preview(), () => { }, () => { });
        var office = shell.Office;
        Assert.IsTrue(shell.IsAmLayout);
        Assert.AreEqual(51, office.VisibleSlots.Count);
        shell.ApplyGamePhase(GamePhase.PM);
        Assert.IsTrue(shell.IsPm);
        Assert.IsFalse(shell.IsAmLayout);
        Assert.IsTrue(office.IsPm);
        Assert.AreEqual(38, office.VisibleSlots.Count);
        var excluded = new[] { "Brand Split", "Broadcasting", "Events & TV", "Child Companies", "Company Info",
            "Developmental", "Wellness Policy", "Investments", "Alliances", "Talent Scout",
            "Relationships", "Talent Trades", "Resign" };
        CollectionAssert.AreEquivalent(excluded, OfficeViewModel.AllSlots
            .Where(s => !s.AvailableInPm).Select(s => s.Label).ToArray());
        Assert.IsFalse(office.VisibleSlots.Any(s => excluded.Contains(s.Label)));
        Assert.IsTrue(office.VisibleSlots.Any(s => s.Label == "Roster"));
        Assert.IsTrue(office.VisibleSlots.Any(s => s.Label == "Dirty Tricks"));
        shell.ApplyGamePhase(GamePhase.AM);
        Assert.AreEqual(51, office.VisibleSlots.Count);
        Assert.IsFalse(office.IsPm);
        Assert.IsTrue(OfficeViewModel.AllSlots.All(s => !s.IsConnected && s.X >= 904 && s.Y >= 73 &&
            s.X + s.Width <= 1592 && s.Y + s.Height <= 797));
    }

    [TestMethod]
    public void ScheduleUsesCompanyUidAndActualDatesRatherThanCompanyNameOrRecurrence()
    {
        DateTime today = new(2027, 1, 1);
        InsiderArchiveRow[] rows = [
            new("Past", "", today.AddDays(-1)) { CompanyUid = 5, IsEvent = true },
            new("Other company's event", "", today) { CompanyUid = 6, IsEvent = true },
            new("TV", "", today) { CompanyUid = 5, IsTelevision = true },
            new("Tomorrow event", "", today.AddDays(1)) { CompanyUid = 5, IsEvent = true },
            new("Unknown scope", "", today) { IsEvent = true },
        ];
        var scheduled = OfficeDashboardProjection.CompanySchedule(rows, 5, today);
        CollectionAssert.AreEqual(new[] { "TV", "Tomorrow event" }, scheduled.Select(r => r.Name).ToArray());
        Assert.AreEqual("The next TV show is scheduled to be TV, today.", OfficeDashboardProjection.NextShow(scheduled, today, true).Text);
        Assert.IsTrue(OfficeDashboardProjection.NextShow(scheduled, today, true).Important);
        Assert.AreEqual("The next event is scheduled to be Tomorrow event, tomorrow.", OfficeDashboardProjection.NextShow(scheduled, today, false).Text);
        Assert.IsFalse(OfficeDashboardProjection.NextShow(scheduled, today, false).Important);
        Assert.AreEqual("No upcoming event is recorded.", OfficeDashboardProjection.NextShow([], today, false).Text);
    }

    [TestMethod]
    public void LoadedSavedOwnerAndBookerUseExactWorkerAndCompanyReferences()
    {
        (int? Uid, string Name)[] workers = [(88, "Paxton Grey"), (99, "Other")];
        (int? Uid, string Name)[] companies = [(1, "First"), (10, "Dynamic National Alliance")];
        var owner = OfficeDashboardProjection.ResolveSavedPlayer([new(88, 10, 1)], workers, companies);
        Assert.IsNotNull(owner.Context);
        Assert.AreEqual(10, owner.Context.CompanyUid);
        Assert.AreEqual("Paxton Grey", owner.Context.PlayerName);
        Assert.AreEqual("Owner", owner.Context.Role);
        Assert.IsTrue(owner.Context.SinglePlayer);
        Assert.IsTrue(owner.Context.IsSavedAssignment);
        Assert.AreEqual("", owner.UnavailableReason);

        var booker = OfficeDashboardProjection.ResolveSavedPlayer([new(99, 10, 2)], workers, companies);
        Assert.IsNotNull(booker.Context);
        Assert.AreEqual("Other", booker.Context.PlayerName);
        Assert.AreEqual("Head Booker", booker.Context.Role);
    }

    [TestMethod]
    public void MissingUnemployedAndAmbiguousPlayersNeverSelectACompanyAutomatically()
    {
        (int? Uid, string Name)[] workers = [(88, "Paxton Grey")];
        (int? Uid, string Name)[] companies = [(10, "Dynamic National Alliance")];
        var missing = OfficeDashboardProjection.ResolveSavedPlayer([], workers, companies);
        Assert.IsNull(missing.Context);
        StringAssert.Contains(missing.UnavailableReason, "No player assignment");
        var unemployed = OfficeDashboardProjection.ResolveSavedPlayer([new(88, 10, 0)], workers, companies);
        Assert.IsNull(unemployed.Context);
        StringAssert.Contains(unemployed.UnavailableReason, "unemployed");
        var multi = OfficeDashboardProjection.ResolveSavedPlayer([new(88, 10, 1), new(99, 10, 2)], workers, companies);
        Assert.IsNull(multi.Context);
        StringAssert.Contains(multi.UnavailableReason, "active player");
        Assert.IsNull(OfficeDashboardProjection.ResolveSavedPlayer([new(88, 10, 42)], workers, companies).Context);
        Assert.IsNull(OfficeDashboardProjection.ResolveSavedPlayer([new(88, 10, null)], workers, companies).Context);
        Assert.IsNull(OfficeDashboardProjection.ResolveSavedPlayer([new(null, 10, 1)], workers, companies).Context);
        Assert.IsNull(OfficeDashboardProjection.ResolveSavedPlayer([new(88, 0, 1)], workers, companies).Context);
        Assert.IsNull(OfficeDashboardProjection.ResolveSavedPlayer([new(99, 10, 1)], workers, companies).Context);
        Assert.IsNull(OfficeDashboardProjection.ResolveSavedPlayer([new(88, 99, 1)], workers, companies).Context);
        Assert.IsNull(OfficeDashboardProjection.ResolveSavedPlayer([new(88, 10, 1)], workers.Concat(workers), companies).Context);
        Assert.IsNull(OfficeDashboardProjection.ResolveSavedPlayer([new(88, 10, 1)], workers, companies.Concat(companies)).Context);
    }

    [STATestMethod]
    public void OfficeTabsUseTheirOwnRecordedRowsAndHideUnavailableData()
    {
        var office = new OfficeViewModel(OfficeDesignData.Preview());
        Assert.AreEqual(6, office.Tabs.Count);
        Assert.AreEqual(OfficeQuickTab.Assistant, office.SelectedTab);
        Assert.AreEqual(4, office.PanelRows.Count);
        Assert.IsTrue(office.PanelRows[1].Important);
        office.SelectedTab = OfficeQuickTab.Diary;
        Assert.AreEqual("QUICK DIARY", office.PanelHeading);
        Assert.AreEqual(2, office.PanelRows.Count);
        office.SelectedTab = OfficeQuickTab.Roster;
        Assert.AreEqual("AJ Cassidy", office.PanelRows[0].Text);
        office.SelectedTab = OfficeQuickTab.Birthdays;
        Assert.AreEqual(1, office.PanelRows.Count);
        office.SelectedTab = OfficeQuickTab.Email;
        StringAssert.Contains(office.PanelRows.Single().Text, "not connected");
        var unknown = new OfficeViewModel(OfficeDashboardSnapshot.NoCompany());
        Assert.IsFalse(unknown.Data.HasCompany);
        Assert.AreEqual("Company office", unknown.Title);
        StringAssert.Contains(unknown.PanelRows.Single().Text, "No player company assignment");
    }
}
