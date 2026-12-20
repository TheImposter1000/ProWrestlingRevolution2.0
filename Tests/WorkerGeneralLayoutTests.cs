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
    public void BiographyUsesExistingTextLengthLimit()
    {
        Assert.AreEqual(5000, PWR.Validation.DescriptiveTextRules.MaxCharacters);
    }
}
