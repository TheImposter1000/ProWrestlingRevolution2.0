using System;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using PWR.Services;
using PWR.ViewModels;
using PWR.Views;

namespace PWR.Tests;

[TestClass]
public sealed class CompanySelectionTests
{
    [STATestMethod]
    public void CompanyDesignerPopulatesEveryPanelWithoutOpeningDatabase()
    {
        var vm = new CompanySelectionDesignData();
        Assert.IsNotNull(vm.SelectedCompany);
        Assert.AreEqual("Dynamic National Alliance", vm.SelectedCompany.Name);
        Assert.AreEqual(6, vm.SelectedCompany.Profile.Count);
        Assert.AreEqual(6, vm.SelectedCompany.Status.Count);
        Assert.AreEqual(8, vm.SelectedCompany.Personnel.Count);
        Assert.AreEqual(18, vm.RosterPage.Count);
        Assert.AreEqual(2, vm.SelectedCompany.Shows.Count);
        Assert.IsTrue(vm.Companies.Count > 20);
    }

    [STATestMethod]
    public void FilterMatchesInitialsAndNameAndRestoresSelection()
    {
        var vm = new CompanySelectionDesignData();
        vm.FilterText = "DNA";
        Assert.AreEqual(1, vm.Companies.Count);
        Assert.AreEqual("Dynamic National Alliance", vm.SelectedCompany?.Name);
        vm.FilterText = "not a company";
        Assert.AreEqual(0, vm.Companies.Count);
        Assert.IsNull(vm.SelectedCompany);
        Assert.IsFalse(vm.HasCompany);
        vm.FilterText = "Canadian";
        Assert.AreEqual("Canadian Golden Combat", vm.SelectedCompany?.Name);
        vm.FilterText = "";
        Assert.AreEqual("Canadian Golden Combat", vm.SelectedCompany?.Name);
        vm.OrderCommand.Execute(null);
        Assert.AreEqual("Ordered: Size", vm.OrderText);
        Assert.AreEqual("Dynamic National Alliance", vm.Companies[0].Name);
        Assert.AreEqual("Canadian Golden Combat", vm.SelectedCompany?.Name);
        vm.OrderCommand.Execute(null);
        Assert.AreEqual("Ordered: Name", vm.OrderText);
    }

    [STATestMethod]
    public void RosterArrowsPageAllRowsAndResetWhenCompanyChanges()
    {
        var vm = new PagingPreview();
        Assert.AreEqual(18, vm.RosterPage.Count);
        Assert.IsTrue(vm.CanNextRosterPage);
        Assert.IsFalse(vm.CanPreviousRosterPage);
        vm.NextRosterCommand.Execute(null);
        Assert.AreEqual("Worker 19", vm.RosterPage[0]);
        vm.NextRosterCommand.Execute(null);
        Assert.AreEqual(5, vm.RosterPage.Count);
        Assert.IsFalse(vm.CanNextRosterPage);
        vm.NextRosterCommand.Execute(null);
        Assert.AreEqual("Worker 37", vm.RosterPage[0]);
        vm.PreviousRosterCommand.Execute(null);
        Assert.AreEqual("Worker 19", vm.RosterPage[0]);
        vm.SelectedCompany = vm.Companies[1];
        Assert.AreEqual(0, vm.RosterPage.Count);
        Assert.IsFalse(vm.CanPreviousRosterPage);
    }

    [STATestMethod]
    public void ExistingOwnerIsInitiallySelectedByWorkerUidEvenWhenAnotherCompanyHasTheirContract()
    {
        var vm = new AssignmentPreview(92,
        [
            new CompanySelectionData { CompanyUid = 1, Name = "A Different Company", ContractedWorkerUids = [92], ExclusiveWorkerUids = [92] },
            new CompanySelectionData { CompanyUid = 2, Name = "Another Paxton", Personnel = [new("Paxton Grey", "Owner")] },
            new CompanySelectionData { CompanyUid = 3, Name = "Dynamic National Alliance", OwnerWorkerUid = 92, HeadBookerWorkerUid = 92 }
        ]);
        Assert.AreEqual(3, vm.SelectedCompany?.CompanyUid);
        Assert.AreEqual(3, vm.Companies.Count);
        vm.SelectedCompany = vm.Companies[0];
        Assert.AreEqual(1, vm.SelectedCompany?.CompanyUid);
        vm.OrderCommand.Execute(null);
        Assert.AreEqual(1, vm.SelectedCompany?.CompanyUid);
    }

    [STATestMethod]
    public void AssignmentPriorityUsesBookerThenExclusiveThenOtherContractAndLeavesFreeAgentsUnchanged()
    {
        CompanySelectionData[] companies =
        [
            new() { CompanyUid = 1, Name = "A", ContractedWorkerUids = [7, 8, 9] },
            new() { CompanyUid = 2, Name = "B", ContractedWorkerUids = [7, 8], ExclusiveWorkerUids = [7, 8] },
            new() { CompanyUid = 3, Name = "C", HeadBookerWorkerUid = 7 }
        ];
        Assert.AreEqual(3, new AssignmentPreview(7, companies).SelectedCompany?.CompanyUid);
        Assert.AreEqual(2, new AssignmentPreview(8, companies).SelectedCompany?.CompanyUid);
        Assert.AreEqual(1, new AssignmentPreview(9, companies).SelectedCompany?.CompanyUid);
        Assert.AreEqual(1, new AssignmentPreview(100, companies).SelectedCompany?.CompanyUid);
        Assert.AreEqual(1, new AssignmentPreview(0, companies).SelectedCompany?.CompanyUid);
        Assert.IsNull(new AssignmentPreview(7, []).SelectedCompany);
    }

    private sealed class AssignmentPreview : CompanySelectionViewModel
    {
        internal AssignmentPreview(int uid, CompanySelectionData[] companies) :
            base(new NewGameSession("Test", "", "", "", "", [], 1),
                new AvatarWorkerData { WorkerUid = uid, Name = "Paxton Grey" }, "", () => { }, companies) { }
    }

    private sealed class PagingPreview : CompanySelectionViewModel
    {
        public PagingPreview() : base(new NewGameSession("Test", "", "", "", "", [], 1),
            new AvatarWorkerData { Name = "Preview" }, "", () => { },
            [
                new CompanySelectionData { CompanyUid = 1, Name = "A", Roster = Enumerable.Range(1, 41).Select(i => $"Worker {i}").ToArray() },
                new CompanySelectionData { CompanyUid = 2, Name = "B" }
            ]) { }
    }
}
