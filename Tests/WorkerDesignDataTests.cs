using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using PWR.Views;
using PWR.ViewModels;

namespace PWR.Tests;

[TestClass]
public sealed class WorkerDesignDataTests
{
    [STATestMethod]
    public void AvatarDesignerPreviewsAllFourTabsWithoutDatabase()
    {
        AvatarSelectionDesignData[] previews =
        [
            new AvatarSelectionDesignData(),
            new AvatarSelectionSkillsDesignData(),
            new AvatarSelectionPopularityDesignData(),
            new AvatarSelectionAttributesDesignData()
        ];
        CollectionAssert.AreEqual(new[] { "Status", "Skills", "Popularity", "Attributes" },
            previews.Select(preview => preview.ActiveTab).ToArray());
        foreach (var preview in previews)
        {
            Assert.AreEqual(3, preview.FilteredWorkers.Count);
            Assert.IsNotNull(preview.SelectedWorker);
            Assert.IsTrue(preview.PrimaryMentalSkills.Count > 0);
            Assert.AreEqual(72, preview.PopCol1Areas.Concat(preview.PopCol2Areas)
                .Concat(preview.PopCol3Areas).Concat(preview.PopCol4Areas)
                .Sum(group => group.Regions.Count));
            Assert.IsTrue(preview.HasAttributes);
        }
    }

    [TestMethod]
    public void WorkerGeneralPreviewUsesRealFieldTypesAndChoices()
    {
        var preview = new WorkerGeneralDesignData();
        Assert.IsTrue(preview.Background.Take(5).All(field => field.IsCodedSelection && field.CodeOptions.Count > 0));
        Assert.IsTrue(preview.Background[5].CodeOptions.Count > 0);
        Assert.IsTrue(preview.Health.All(field => field.IsNumber && field.Available));
        Assert.IsTrue(preview.Languages.All(field => field.IsCodedSelection && field.CodeOptions.Count > 0));
        Assert.AreEqual<int?>(5, preview.Languages[0].SelectedCode);
    }

    [TestMethod]
    public void DedicatedWorkerPreviewsPopulateEveryBoundPanel()
    {
        var skills = new WorkerSkillsDesignData();
        Assert.IsTrue(WorkerSpecializedLayouts.SkillColumns.All(skills.FieldMap.ContainsKey));
        Assert.AreEqual(72, new WorkerPopularityDesignData().FieldMap.Count);
        var business = new WorkerBusinessSkillsDesignData();
        Assert.IsTrue(business.BusinessOwnerFields.Count >= 11);
        Assert.IsTrue(business.BusinessBookerFields.Count >= 5);
        var attributes = new WorkerAttributesDesignData();
        Assert.IsTrue(attributes.AvailableAttributes.Count > 0);
        Assert.IsNotNull(attributes.SelectedRecord);
        Assert.IsFalse(string.IsNullOrWhiteSpace(attributes.CurrentAttributeDescription));
        Assert.IsTrue(attributes.FieldMap["Hidden"].Available);
        Assert.IsTrue(attributes.FieldMap["Permanent"].Available);
        var contracts = new WorkerContractsDesignData();
        Assert.IsNotNull(contracts.SelectedContract);
        Assert.AreEqual(8, contracts.ContractPanels.Count);
        Assert.AreEqual(49, contracts.ContractPanels.Sum(panel => panel.Fields.Count));
        Assert.IsTrue(contracts.ContractPanels[0].Fields[1].IsCodedSelection);
        Assert.IsNotNull(new WorkerAlterEgosDesignData().SelectedRecord);
        Assert.IsNotNull(new WorkerHistoryDesignData().SelectedRecord);
        Assert.AreEqual("BUSINESS HISTORY", new WorkerBusinessHistoryDesignData().Header);
    }

    [TestMethod]
    public void WorkerNamePreviewContainsAllGroupsAndSelectedExample()
    {
        var preview = new WorkerNameDesignData();
        Assert.IsTrue(preview.Groups.Count > 50);
        Assert.IsTrue(preview.Groups.Any(group => group.IsChecked));
        Assert.IsTrue(preview.Groups.Any(group => !group.IsChecked));
        Assert.IsFalse(string.IsNullOrWhiteSpace(preview.Name));
    }
}
