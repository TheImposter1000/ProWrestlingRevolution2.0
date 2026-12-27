using Microsoft.VisualStudio.TestTools.UnitTesting;
using PWR.Editor;
using PWR.Database;
using PWR.ViewModels;
using PWR.Views;

namespace PWR.Tests;

[TestClass]
public sealed class WorkerSectionPortTests
{
    [TestMethod]
    public void AllOriginalWorkerEditorSectionsHaveASeparateDatabaseMapping()
    {
        var sections = WorkerSectionCatalog.Sections;
        Assert.AreEqual(8, sections.Count);
        Assert.AreEqual(8, sections.Select(s => s.Key)
            .Distinct(StringComparer.OrdinalIgnoreCase).Count());
        Assert.IsTrue(sections.Any(s => s.Key == "skills" && s.Table == "tblWorkerSkills"));
        Assert.IsTrue(sections.Any(s => s.Key == "attributes" && s.Table == "tblAttribute"));
        Assert.IsTrue(sections.Any(s => s.Key == "popularity" && s.Table == "tblWorkerPopularity"));
        Assert.IsTrue(sections.Any(s => s.Key == "business" && s.Table == "tblWorkerBusinessSkills"));
        Assert.IsTrue(sections.Any(s => s.Key == "alteregos" && s.Table == "tblAlternative"));
        Assert.IsTrue(sections.Any(s => s.Key == "contracts" && s.Table == "tblContract"));
        Assert.IsTrue(sections.Any(s => s.Key == "jobhistory" && s.Table == "tblJobHistory"));
        Assert.IsTrue(sections.Any(s => s.Key == "businesshistory" && s.Table == "tblBusinessHistory"));
    }

    [TestMethod]
    public void AlterEgoCompanyDropdownIsVisibleAndDirectlySelectableInDesigner()
    {
        var preview = new WorkerAlterEgosDesignData();
        var company = preview.AlterEgoSettingsFields[1];
        Assert.AreEqual("Company", company.Column);
        Assert.IsTrue(company.IsCodedSelection);
        Assert.AreEqual("No Restrictions", company.CodeOptions[0].Label);

        var xaml = File.ReadAllText(Path.Combine(AppContext.BaseDirectory,
            "WorkerAlterEgosView.xaml"));
        StringAssert.Contains(xaml, "x:Name=\"CompanyInput\"");
        StringAssert.Contains(xaml,
            "ItemsSource=\"{Binding AlterEgoSettingsFields[1].CodeOptions}\"");
        StringAssert.Contains(xaml, "x:Name=\"CompanyEditor\"");
        StringAssert.Contains(xaml, "x:Name=\"CompanyLabel\"");
        StringAssert.Contains(xaml, "Text=\"Company\"");
        Assert.IsFalse(xaml.Contains("d:SelectedIndex=\"0\"", StringComparison.Ordinal));
        Assert.IsFalse(xaml.Contains("<ContentControl", StringComparison.Ordinal));
    }

    [TestMethod]
    public void AlterEgoNewRecordUsesParentWorkerColumnInBothRealDatabaseLayouts()
    {
        // The original PWR tblAlternative used WorkerUID for the record's
        // primary key, and Worker for its parent worker reference.
        var original = WorkerSectionDatabaseService.ResolveAlterEgoIdentityColumns(
        [
            new WorkerSectionColumn("WorkerUID", typeof(int), true, true, 0),
            new WorkerSectionColumn("Worker", typeof(int), false, false, 0),
            new WorkerSectionColumn("Name", typeof(string), false, false, 255)
        ]);
        Assert.IsNotNull(original);
        Assert.AreEqual("Worker", original.Value.WorkerColumn);
        Assert.AreEqual("WorkerUID", original.Value.KeyColumn);

        // Renamed schema: UID identifies the alter ego, WorkerUID its owner.
        var renamed = WorkerSectionDatabaseService.ResolveAlterEgoIdentityColumns(
        [
            new WorkerSectionColumn("UID", typeof(int), true, true, 0),
            new WorkerSectionColumn("WorkerUID", typeof(int), false, false, 0),
            new WorkerSectionColumn("Name", typeof(string), false, false, 255)
        ]);
        Assert.IsNotNull(renamed);
        Assert.AreEqual("WorkerUID", renamed.Value.WorkerColumn);
        Assert.AreEqual("UID", renamed.Value.KeyColumn);
    }

    [TestMethod]
    public void AlterEgoDesignerPreviewExposesNewAndEditCommandsAndFieldData()
    {
        var preview = new WorkerAlterEgosDesignData();
        Assert.IsTrue(preview.Available);
        Assert.IsTrue(preview.Records.Count > 0);
        Assert.IsNotNull(preview.AlterEgoNewCommand);
        Assert.IsTrue(preview.AlterEgoNewCommand.CanExecute(null));
        Assert.IsNotNull(preview.AlterEgoOpenCommand);
        Assert.IsTrue(preview.AlterEgoOpenCommand.CanExecute(null));
        Assert.AreEqual(4, preview.AlterEgoIdentityFields.Count);
        Assert.AreEqual(10, preview.AlterEgoSettingsFields.Count);
    }

    [TestMethod]
    public void OriginalFameCategoriesUseOnlyTheApprovedFiveCodes()
    {
        var options = DatabaseClassificationCatalog.WorkerProfile.Famous;
        CollectionAssert.AreEqual(new[] { 1, 2, 3, 4, 5 },
            options.Select(option => option.Code!.Value).ToArray());
        CollectionAssert.AreEqual(new[] { "No Celebrity", "D-List", "C-List", "B-List", "A-List" },
            options.Select(option => option.Label).ToArray());
    }

    [TestMethod]
    public void LanguageProficiencyRetainsLegacyDatabaseCodes()
    {
        var options = DatabaseClassificationCatalog.WorkerProfile.LanguageProficiency;
        CollectionAssert.AreEqual(new[] { 0, 1, 2, 3, 4, 5 },
            options.Select(option => option.Code!.Value).ToArray());
        CollectionAssert.AreEqual(new[] { "None", "Basic", "Casual",
            "Fair", "Fluent", "Native" }, options.Select(option => option.Label).ToArray());
        var english = new WorkerGeneralField("Speak_English", "English");
        english.Load((byte)2, typeof(byte));
        Assert.AreEqual(2, english.SelectedCode);
        english.SelectedCode = 5;
        Assert.AreEqual("5", english.Text);
        Assert.IsTrue(english.IsDirty);
    }

    [TestMethod]
    public void WorkerReferenceOptionsStoreNumericIdsInsteadOfLabels()
    {
        var choices = new[] { new WorkerOption(null, "None"),
            new WorkerOption(42, "Example Company") };
        var loyalty = new WorkerGeneralField("Loyalty", "Loyalty");
        loyalty.Load(42, typeof(int), codedOptions: choices);
        Assert.IsTrue(loyalty.IsCodedSelection);
        Assert.AreEqual(42, loyalty.SelectedCode);
        Assert.AreEqual("Example Company", loyalty.CodeOptions[1].Label);
        loyalty.SelectedCode = null;
        Assert.AreEqual("", loyalty.Text);
    }

    [TestMethod]
    public void OriginalSkillAndBusinessDropdownDefinitionsArePorted()
    {
        Assert.IsTrue(DatabaseClassificationCatalog.WorkerDevelopment.Skills.Values.Any(d => d.Column == "PotentialPrimary"));
        Assert.IsTrue(DatabaseClassificationCatalog.WorkerDevelopment.Skills.Values.Any(d => d.Column == "ScoutingInRing"));
        Assert.IsTrue(DatabaseClassificationCatalog.WorkerDevelopment.Business.Values.Any(d => d.Column == "PersonalWealth"));
        Assert.IsTrue(DatabaseClassificationCatalog.WorkerDevelopment.Business.Values.Any(d => d.Column == "HiringPreference"));
        Assert.IsNotNull(DatabaseClassificationCatalog.WorkerDevelopment.JobHistory);
        Assert.IsNotNull(DatabaseClassificationCatalog.WorkerDevelopment.BusinessHistory);
    }

    [TestMethod]
    public void WorkerSectionUiIsRegisteredAndOffersAccessToAllFields()
    {
        var sectionXaml = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "WorkerSectionView.xaml"));
        var generalXaml = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "WorkerGeneralView.xaml"));
        var windowXaml = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "MainWindow.xaml"));
        Assert.IsTrue(sectionXaml.Contains("ItemsSource=\"{Binding Fields}\""));
        Assert.IsTrue(sectionXaml.Contains("SelectedValue=\"{Binding SelectedCode"));
        Assert.IsTrue(generalXaml.Contains("ItemsSource=\"{Binding Navigation}\""));
        Assert.IsTrue(windowXaml.Contains("vm:WorkerSectionViewModel"));
        Assert.IsTrue(windowXaml.Contains("<views:WorkerSectionView/>"));
    }
}
