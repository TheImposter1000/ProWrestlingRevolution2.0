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
        Assert.AreEqual(72, columns.Length);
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
                "Retired", "NonWrestler", "Famous" },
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
        fame.Load((byte)7, typeof(byte));
        Assert.IsFalse(fame.IsBoolean);
        Assert.IsTrue(fame.IsNumber);
        Assert.AreEqual("7", fame.Text);
    }

    [TestMethod]
    public void LanguagesExposeSelectableProficiencyValuesWithoutChangingDatabaseType()
    {
        var language = new WorkerGeneralField("Speak_English", "English");
        language.Load((byte)75, typeof(byte));
        Assert.IsTrue(language.IsNumber);
        Assert.AreEqual("75", language.Text);
        Assert.AreEqual(101, language.LanguageOptions.Count);
        Assert.AreEqual("0", language.LanguageOptions[0]);
        Assert.AreEqual("100", language.LanguageOptions[100]);
    }

    [TestMethod]
    public void DesignTimeWorkerDataContainsTwoStatusDropdownsAndFame()
    {
        var preview = new PWR.Views.WorkerGeneralDesignData();
        CollectionAssert.AreEqual(new[] { "Active", "Left the Business", "Deceased" },
            preview.GameStatusOptions.ToArray());
        CollectionAssert.AreEqual(new[] { "Active", "Retired", "Not a Wrestler" },
            preview.InRingStatusOptions.ToArray());
        Assert.AreEqual(256, preview.FameOptions.Count);
        Assert.AreEqual(0, preview.FameOptions[0]);
        Assert.AreEqual(255, preview.FameOptions[255]);
        Assert.AreEqual(2, preview.Status.Count);
        Assert.IsTrue(preview.Status.All(x => x.IsBoolean));
    }

    [TestMethod]
    public void BiographyUsesExistingTextLengthLimit()
    {
        Assert.AreEqual(5000, PWR.Validation.DescriptiveTextRules.MaxCharacters);
    }
}
