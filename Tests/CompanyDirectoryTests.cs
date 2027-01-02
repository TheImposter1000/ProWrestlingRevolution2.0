using System;
using System.Linq;
using System.Collections.Generic;
using PWR.Editor;
using System.IO;
using System.Xml.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using PWR.Services;
using PWR.ViewModels;
using PWR.Views;

namespace PWR.Tests;

[TestClass]
public sealed class CompanyDirectoryTests
{
    private static InsiderNewsService.Row Row(params (string Field, object? Value)[] fields)
    {
        var row = new InsiderNewsService.Row();
        foreach (var (field, value) in fields) row[field] = value;
        return row;
    }

    [STATestMethod]
    public void DirectoryUsesRecordedLeadershipAndActiveContractsFromTheSave()
    {
        var date = new DateTime(2010, 1, 1);
        int alberta = DatabaseClassificationCatalog.CompanyGeneral.Location.Single(o => o.Label == "Alberta").Code!.Value;
        var tables = new Dictionary<string, List<InsiderNewsService.Row>>
        {
            ["tblCompany"] = [Row(("FedUID", 1), ("Name", "Company A"), ("Based_In", alberta),
                ("CompanySize", 3), ("Ranking", 7), ("TheFace", 3)),
                Row(("FedUID", 2), ("Name", "Company B")),
                Row(("FedUID", 3), ("Name", "Company C"))],
            ["tblCompanyPower"] = [Row(("FedUID", 1), ("Owner", 1), ("HeadBooker", 2)),
                Row(("FedUID", 2), ("Owner", 0), ("HeadBooker", 0))],
            ["tblPlayerInfo"] = [Row(("CompanyUID", 2), ("WorkerUID", 2), ("Role", 2))],
            ["tblWorker"] = [Row(("WorkerUID", 1), ("Name", "Owner Name")),
                Row(("WorkerUID", 2), ("Name", "Booker Name")),
                Row(("WorkerUID", 3), ("Name", "Active Wrestler")),
                Row(("WorkerUID", 4), ("Name", "Expired Wrestler")),
                Row(("WorkerUID", 5), ("Name", "Future Wrestler")),
                Row(("WorkerUID", 6), ("Name", "Missing Term"))],
            ["tblContract"] = [
                Row(("UID", 1), ("Employer", 1), ("Employee", 3), ("ContractType", 1),
                    ("ContractBegins", date), ("ExpiresIn", 12), ("Wrestler", true)),
                Row(("UID", 2), ("Employer", 1), ("Employee", 3), ("ContractType", 2),
                    ("ContractBegins", date.AddMonths(-1)), ("ExpiresIn", -1)),
                Row(("Employer", 1), ("Employee", 4), ("ContractType", 1),
                    ("ContractBegins", date.AddMonths(-12)), ("ExpiresIn", 12)),
                Row(("Employer", 1), ("Employee", 5), ("ContractType", 1),
                    ("ContractBegins", date.AddDays(1)), ("ExpiresIn", 12)),
                Row(("Employer", 1), ("Employee", 6), ("ContractType", 1), ("ContractBegins", date))],
            ["tblCompanyPopularity"] = [Row(("FedUID", 1), ("Over12", 81), ("Over15", 23))]
        };
        var snapshot = InsiderNewsService.ReadCompanyDirectory(date,
            table => tables.GetValueOrDefault(table) ?? [], tables.Keys.ToHashSet(), [], "", 2, true);
        var company = snapshot.Companies.Single(c => c.CompanyUid == 1);
        CollectionAssert.Contains(company.Company.Personnel.ToArray(), new CompanySelectionLine("Owner Name", "Owner"));
        CollectionAssert.Contains(company.Company.Personnel.ToArray(), new CompanySelectionLine("Booker Name", "Head Booker"));
        CollectionAssert.Contains(company.Company.Personnel.ToArray(), new CompanySelectionLine("Active Wrestler", "Figurehead"));
        CollectionAssert.AreEqual(new[] { "Active Wrestler" }, company.Company.Roster.ToArray());
        Assert.AreEqual("1 workers", company.Company.RosterCount);
        Assert.AreEqual<int?>(3, company.Company.SizeCode);
        Assert.AreEqual("Ranked #7 in world", company.Company.Ranking);
        Assert.AreEqual(81, company.HomeAreaPopularity.Single(r => r.Name == "Alberta").Score);
        Assert.AreEqual(23, company.HomeAreaPopularity.Single(r => r.Name == "Ontario").Score);
        var second = snapshot.Companies.Single(c => c.CompanyUid == 2);
        CollectionAssert.Contains(second.Company.Personnel.ToArray(), new CompanySelectionLine("Unassigned", "Owner"));
        CollectionAssert.Contains(second.Company.Personnel.ToArray(), new CompanySelectionLine("Booker Name", "Head Booker"));
        var third = snapshot.Companies.Single(c => c.CompanyUid == 3);
        CollectionAssert.Contains(third.Company.Personnel.ToArray(), new CompanySelectionLine("Not recorded", "Owner"));
    }

    [TestMethod]
    public void SharedXamlRetainsEnabledCompaniesHotspotAndDirectoryTemplate()
    {
        var shell = XDocument.Load(Path.Combine(AppContext.BaseDirectory, "GameShellView.xaml"));
        XNamespace wpf = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
        var button = shell.Descendants(wpf + "Button").Single(b =>
            (string?)b.Attribute("Canvas.Left") == "17" && (string?)b.Attribute("Canvas.Top") == "328");
        Assert.AreEqual("{Binding CompaniesCommand}", (string?)button.Attribute("Command"));
        Assert.AreNotEqual("False", (string?)button.Attribute("IsEnabled"));
        Assert.AreEqual("{StaticResource FrameHotspot}", (string?)button.Attribute("Style"));
        var template = shell.Descendants(wpf + "DataTemplate").Single(t =>
            (string?)t.Attribute("DataType") == "{x:Type vm:CompanyDirectoryViewModel}");
        Assert.IsTrue(template.Elements().Any(e => e.Name.LocalName == "CompanyDirectoryView"));
    }

    [TestMethod]
    public void SidebarPwrButtonIsAnEnabledMainMenuHotspotInBothPhases()
    {
        var shell = XDocument.Load(Path.Combine(AppContext.BaseDirectory, "GameShellView.xaml"));
        XNamespace wpf = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
        XNamespace xaml = "http://schemas.microsoft.com/winfx/2006/xaml";
        var button = shell.Descendants(wpf + "Button")
            .Single(b => (string?)b.Attribute(xaml + "Name") == "MainMenuButton");
        Assert.AreEqual("17", (string?)button.Attribute("Canvas.Left"));
        Assert.AreEqual("860", (string?)button.Attribute("Canvas.Top"));
        Assert.AreEqual("{Binding ReturnToMainMenuCommand}", (string?)button.Attribute("Command"));
        Assert.AreEqual("Return to Main Menu", (string?)button.Attribute("ToolTip"));
        Assert.AreEqual("{StaticResource FrameHotspot}", (string?)button.Attribute("Style"));
        Assert.AreNotEqual("False", (string?)button.Attribute("IsEnabled"));
        Assert.IsNull(button.Attribute("Visibility"));
    }

    [STATestMethod]
    public void MainMenuCommandLeavesTheGameDirectlyFromEverySection()
    {
        int menuCalls = 0, backCalls = 0;
        var shell = new GameShellViewModel("Test", NewsDesignData.Preview(),
            () => backCalls++, () => menuCalls++);
        var destinations = new[] { shell.NewsCommand, shell.OfficeCommand,
            shell.CompaniesCommand, shell.News.SelectDiaryCommand, shell.News.SelectPower500Command };
        foreach (var destination in destinations)
        {
            destination.Execute(null);
            var previousSection = shell.CurrentSection;
            shell.ReturnToMainMenuCommand.Execute(null);
            Assert.AreSame(previousSection, shell.CurrentSection,
                "Returning to the main menu must not navigate back inside the game.");
        }
        Assert.AreEqual(destinations.Length, menuCalls);
        Assert.AreEqual(0, backCalls);

        shell.ApplyGamePhase(PWR.Simulation.GamePhase.PM);
        shell.OfficeCommand.Execute(null);
        shell.ReturnToMainMenuCommand.Execute(null);
        Assert.AreEqual(destinations.Length + 1, menuCalls);
        Assert.AreEqual(0, backCalls);

        shell.BackCommand.Execute(null);
        Assert.AreSame(shell.News, shell.CurrentSection);
        Assert.AreEqual(destinations.Length + 1, menuCalls);
        Assert.AreEqual(0, backCalls);
    }

    [STATestMethod]
    public void CompanyIconOpensNativeDirectoryWithoutChangingOfficeOrInsider()
    {
        var shell = new GameShellViewModel("Test", NewsDesignData.Preview(), () => { }, () => { });
        Assert.AreSame(shell.News, shell.CurrentSection);
        shell.CompaniesCommand.Execute(null);
        Assert.AreSame(shell.Companies, shell.CurrentSection);
        Assert.AreEqual("Dynamic National Alliance (DNA), User controlled", shell.Companies.Title);
        Assert.AreEqual(8, shell.Companies.DetailButtons.Count);
        shell.OfficeCommand.Execute(null);
        Assert.AreSame(shell.Office, shell.CurrentSection);
        shell.NewsCommand.Execute(null);
        Assert.AreSame(shell.News, shell.CurrentSection);
    }

    [STATestMethod]
    public void DirectoryFiltersAndOrdersByRealNameOrInitialsAndSupportsAllRosterPages()
    {
        var a = new CompanyDirectoryEntry(new CompanySelectionData {
            CompanyUid = 5, Name = "Alpine", Initials = "AW", SizeCode = 1,
            Roster = Enumerable.Range(1, 39).Select(i => $"Worker {i}").ToArray()
        }, false, [], []);
        var b = new CompanyDirectoryEntry(new CompanySelectionData {
            CompanyUid = 6, Name = "Coastal", Initials = "CW", SizeCode = 3
        }, true, [], []);
        var vm = new CompanyDirectoryViewModel(new([a, b], 5));
        Assert.AreEqual(5, vm.SelectedCompany!.CompanyUid);
        Assert.AreEqual(18, vm.RosterPage.Count);
        Assert.IsTrue(vm.CanNextRosterPage);
        vm.NextRosterCommand.Execute(null);
        Assert.AreEqual("Worker 19", vm.RosterPage.First());
        vm.NextRosterCommand.Execute(null);
        Assert.AreEqual(3, vm.RosterPage.Count);
        Assert.IsFalse(vm.CanNextRosterPage);
        vm.PreviousRosterCommand.Execute(null);
        Assert.AreEqual("Worker 19", vm.RosterPage.First());
        vm.OrderCommand.Execute(null);
        Assert.AreEqual("Coastal", vm.Companies[0].Name);
        Assert.AreSame(a, vm.SelectedCompany);
        vm.FilterText = "cw";
        Assert.AreSame(b, vm.SelectedCompany);
        Assert.IsFalse(vm.CanPreviousRosterPage);
        Assert.IsFalse(vm.CanNextRosterPage);
        vm.FilterText = "nothing";
        Assert.AreEqual(0, vm.Companies.Count);
        Assert.IsNull(vm.SelectedCompany);
        Assert.AreEqual(0, vm.RecentHeadlines.Count);
        Assert.AreEqual("No companies found", vm.Title);
    }

    [TestMethod]
    public void CurrentDirectoryExcludesFutureAndClosedCompanies()
    {
        var today = new DateTime(2027, 1, 1);
        Assert.IsTrue(CompanyDirectoryProjection.IsOpen(today, null, false, today));
        Assert.IsFalse(CompanyDirectoryProjection.IsOpen(today.AddDays(1), null, false, today));
        Assert.IsFalse(CompanyDirectoryProjection.IsOpen(null, today, false, today));
        Assert.IsFalse(CompanyDirectoryProjection.IsOpen(null, null, true, today));
        Assert.IsTrue(CompanyDirectoryProjection.IsOpen(today.AddYears(-1), today.AddDays(1), false, today));
        Assert.IsFalse(CompanyDirectoryProjection.IsOpen(null, null, false, null));
    }

    [TestMethod]
    public void NewsAndResultsUseNumericCompanyIdentityActualDatesAndThreeMostRecent()
    {
        var today = new DateTime(2027, 1, 1);
        InsiderStory[] stories = [
            new("Other company's DNA headline", "") { PublishedDate = today, RelatedCompanyUid = 9 },
            new("Unscoped DNA headline", "") { PublishedDate = today },
            new("Future", "") { PublishedDate = today.AddDays(1), RelatedCompanyUid = 5 },
            new("Old", "") { PublishedDate = today.AddDays(-4), RelatedCompanyUid = 5 },
            new("Latest", "") { PublishedDate = today, RelatedCompanyUid = 5 },
            new("Second", "") { PublishedDate = today.AddDays(-1), RelatedCompanyUid = 5 },
            new("Third", "") { PublishedDate = today.AddDays(-2), RelatedCompanyUid = 5 }
        ];
        CollectionAssert.AreEqual(new[] { "Latest", "Second", "Third" },
            CompanyDirectoryProjection.RecentNews(stories, 5, today).Select(s => s.Title).ToArray());
        CompanyRecentResult[] results = [
            new(5, 1, "Old", today.AddDays(-4), 1, 70),
            new(5, 2, "Third", today.AddDays(-2), 1, 81),
            new(5, 3, "Second", today.AddDays(-1), 2, 85),
            new(5, 4, "Latest", today, 2, 90),
            new(9, 5, "Other", today, 1, 95),
            new(5, 6, "Future", today.AddDays(1), 2, 99)
        ];
        var recent = CompanyDirectoryProjection.RecentResults(results, 5, today);
        CollectionAssert.AreEqual(new[] { "Latest", "Second", "Third" }, recent.Select(r => r.Name).ToArray());
        StringAssert.Contains(recent[0].DisplayText, "(TV)");
        StringAssert.Contains(recent[0].DisplayText, "Rating: 90");
        Assert.IsNull(new CompanyDirectoryEntry(new CompanySelectionData { CompanyUid = 5, Name = "DNA" },
            null, [], []).UserControlled);
        Assert.AreEqual("DNA", new CompanyDirectoryEntry(new CompanySelectionData { CompanyUid = 5, Name = "DNA" },
            null, [], []).Title);
    }
}
