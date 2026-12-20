using Microsoft.VisualStudio.TestTools.UnitTesting;
using PWR.ViewModels;

namespace PWR.Tests;

[TestClass]
public sealed class WorkerGeneralLayoutTests
{
    [TestMethod]
    public void GeneralScreenContainsAllMappedWorkerFieldsExactlyOnce()
    {
        var groups = new[]
        {
            WorkerGeneralLayout.Personal, WorkerGeneralLayout.Background,
            WorkerGeneralLayout.Physical, WorkerGeneralLayout.Roles,
            WorkerGeneralLayout.Status, WorkerGeneralLayout.StatusStorage,
            WorkerGeneralLayout.Locations,
            WorkerGeneralLayout.Languages, WorkerGeneralLayout.Other
        };
        var columns = groups.SelectMany(group => group.Select(field => field.Column)).ToArray();
        Assert.AreEqual(74, columns.Length);
        Assert.AreEqual(columns.Length, columns.Distinct(StringComparer.OrdinalIgnoreCase).Count());
        Assert.IsFalse(columns.Contains("WorkerUID"));
        Assert.IsFalse(columns.Contains("Picture"));
        Assert.IsTrue(WorkerGeneralLayout.Background.Any(f => f.Column == "Hometown"));
        Assert.IsTrue(WorkerGeneralLayout.Personal.Any(f => f.Column == "OrganicBio"));
        Assert.IsTrue(WorkerGeneralLayout.Other.Any(f => f.Column == "CareerGoals"));
    }

    [TestMethod]
    public void RolesStatusesAndLocationsUseApprovedFieldNames()
    {
        CollectionAssert.AreEqual(
            new[] { "Wrestler", "Part_Time", "Manager", "Personality",
                "PlayByPlay", "Color", "Referee", "Producer" },
            WorkerGeneralLayout.Roles.Select(f => f.Column).ToArray());
        CollectionAssert.AreEqual(
            new[] { "User", "Regen" },
            WorkerGeneralLayout.Status.Select(f => f.Column).ToArray());
        CollectionAssert.AreEqual(
            new[] { "Active", "LeftTheBusiness", "Deceased", "Dead",
                "Retired", "NonWrestler", "Famous", "GameStatus", "InRingStatus" },
            WorkerGeneralLayout.StatusStorage.Select(f => f.Column).ToArray());
        CollectionAssert.AreEqual(
            new[] { "USA", "Canada", "Mexico", "SouthAmerica", "Japan", "UK", "Europe",
                "OZ", "India", "ContinentalAsia", "Africa" },
            WorkerGeneralLayout.Locations.Select(f => f.Column).ToArray());
    }

    [TestMethod]
    public void FameIsNumericAndNotABooleanCheckbox()
    {
        var fame = new WorkerGeneralField("Famous", "Fame");
        fame.Load((byte)4, typeof(byte));
        Assert.IsFalse(fame.IsBoolean);
        Assert.IsTrue(fame.IsCodedSelection);
        Assert.AreEqual("4", fame.Text);
    }

    [TestMethod]
    public void LanguagesExposeSelectableProficiencyValuesWithoutChangingDatabaseType()
    {
        var language = new WorkerGeneralField("Speak_English", "English");
        language.Load((byte)4, typeof(byte));
        Assert.IsTrue(language.IsCodedSelection);
        Assert.AreEqual("4", language.Text);
        Assert.AreEqual(6, language.LanguageOptions.Count);
        Assert.AreEqual("None", language.LanguageOptions[0].Label);
        Assert.AreEqual("Native", language.LanguageOptions[5].Label);
    }

    [TestMethod]
    public void DesignTimeWorkerDataContainsTwoStatusDropdownsAndFame()
    {
        var preview = new PWR.Views.WorkerGeneralDesignData();
        CollectionAssert.AreEqual(new[] { "Active", "Left the Business", "Deceased" },
            preview.GameStatusOptions.ToArray());
        CollectionAssert.AreEqual(new[] { "Active", "Retired", "Not a Wrestler" },
            preview.InRingStatusOptions.ToArray());
        Assert.AreEqual(5, preview.FameOptions.Count);
        Assert.AreEqual("No Celebrity", preview.FameOptions[0].Label);
        Assert.AreEqual("A-List", preview.FameOptions[4].Label);
        Assert.AreEqual(2, preview.Status.Count);
        Assert.IsTrue(preview.Status.All(x => x.IsBoolean));
    }

    [TestMethod]
    public void DesignerXamlIncludesRealStatusFameAndLanguageDropdowns()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "WorkerGeneralView.xaml");
        Assert.IsTrue(File.Exists(path), "The worker editor XAML should be copied to the test output.");
        var xaml = File.ReadAllText(path);
        Assert.IsTrue(xaml.Contains("ItemsSource=\"{Binding GameStatusOptions}\"", StringComparison.Ordinal),
            "Game Status dropdown must exist in the visual editor.");
        Assert.IsTrue(xaml.Contains("ItemsSource=\"{Binding InRingStatusOptions}\"", StringComparison.Ordinal),
            "In-Ring Status dropdown must exist in the visual editor.");
        Assert.IsTrue(xaml.Contains("ItemsSource=\"{Binding FameOptions}\"", StringComparison.Ordinal),
            "Fame dropdown must exist in the visual editor.");
        Assert.IsTrue(xaml.Contains("ItemsSource=\"{Binding CodeOptions}\"", StringComparison.Ordinal),
            "Language inputs must remain dropdowns.");
    }

    [TestMethod]
    public void FaceAndHeelGimmickNamesAreTextFieldsNotDropdowns()
    {
        foreach (var name in new[] { "FaceGimmicks", "HeelGimmicks" })
        {
            var field = new WorkerGeneralField(name, name);
            // Prior distinct database values must not turn a free-text field
            // back into a selection box.
            field.Load("Original Gimmick", typeof(string),
                new[] { "Old Gimmick", "Another Gimmick" });
            Assert.IsTrue(field.IsPlainText, name + " must use a TextBox.");
            Assert.IsFalse(field.IsSelection);
            Assert.IsFalse(field.IsCodedSelection);
            field.Text = "New Custom Gimmick";
            Assert.IsTrue(field.IsDirty);
            Assert.AreEqual("New Custom Gimmick", field.Text);
        }
    }

    [TestMethod]
    public void GimmickBasisFieldsRemainDropdowns()
    {
        foreach (var name in new[] { "FaceGimmicks_Basis", "HeelGimmicks_Basis" })
        {
            var field = new WorkerGeneralField(name, name);
            field.Load((byte)1, typeof(byte));
            Assert.IsTrue(field.IsCodedSelection, name + " must keep its basis dropdown.");
            Assert.IsFalse(field.IsPlainText);
        }
    }

    [TestMethod]
    public void BiographyUsesExistingTextLengthLimit()
    {
        Assert.AreEqual(5000, PWR.Validation.DescriptiveTextRules.MaxCharacters);
    }
}
