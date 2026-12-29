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
        var shell = new GameShellViewModel("Test", snapshot, () => { });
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
        var shell = new GameShellViewModel("Test", NewsDesignData.Preview(), () => { });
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
        StringAssert.Contains(unknown.PanelRows.Single().Text, "No company is assigned");
    }
}
