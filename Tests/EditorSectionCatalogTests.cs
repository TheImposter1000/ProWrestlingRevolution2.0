using Microsoft.VisualStudio.TestTools.UnitTesting;
using PWR.ViewModels;

namespace PWR.Tests;

[TestClass]
public sealed class EditorSectionCatalogTests
{
    [TestMethod]
    public void All82PhysicalTablesKeepExactlyOneClassification()
    {
        var independent = EditorSectionCatalog.IndependentSections.Select(s => s.Table);
        var attached = EditorSectionCatalog.AttachedTables.Keys;
        var details = EditorSectionCatalog.DatabaseDetailsTables;
        var all = independent.Concat(attached).Concat(details).ToArray();

        Assert.AreEqual(55, EditorSectionCatalog.CurrentSections.Count);
        Assert.AreEqual(55, EditorSectionCatalog.IndependentSections.Count);
        Assert.AreEqual(25, EditorSectionCatalog.AttachedTables.Count);
        Assert.AreEqual(2, EditorSectionCatalog.DatabaseDetailsTables.Count);
        Assert.AreEqual(82, all.Length);
        Assert.AreEqual(82, all.Distinct(StringComparer.OrdinalIgnoreCase).Count());
    }

    [TestMethod]
    public void DropdownNamesFollowApprovedOrderWithRestoredIndependentSections()
    {
        var names = new[]
        {
            "Alliance Members",
            "Alliance",
            "Alter Egos",
            "Brands",
            "Broadcaster",
            "Broadcasting Agreement",
            "Chemistry",
            "Commentary Experience",
            "Company",
            "Company Relationship",
            "Contracts",
            "End Of Year Awards",
            "End Of Year Company Awards",
            "Events",
            "Excursions",
            "Free Pictures",
            "Gimmick Ideas",
            "Graduates",
            "Hall of Immortals",
            "Hall of Fame",
            "Injuries",
            "Injury History",
            "Mask And Hair History",
            "Match Types",
            "Media Group",
            "Movesets",
            "Moves",
            "Narrative",
            "On This Day",
            "Podcast",
            "Podcast Agreement",
            "Power 500",
            "Scandals",
            "Show History",
            "Show Names",
            "Sponsorship",
            "Stables",
            "Stable Names",
            "Starting Absences",
            "Starting Injuries",
            "Starting Morale",
            "Starting Storylines",
            "Tag Teams",
            "Tag Team Experience",
            "Tag Team Names",
            "Title",
            "Title Lineage",
            "Title Names",
            "Training Facilities",
            "Tribute Shows",
            "TV Show",
            "Venues and Location",
            "Worker Names",
            "Worker Relationship",
            "Worker",
        };
        var tables = new[]
        {
            "tblAllianceMembership",
            "tblAlliance",
            "tblAlternative",
            "tblCommercialBrand",
            "tblBroadcaster",
            "tblBroadcastingAgreement",
            "tblChemistry",
            "tblCommentaryExperience",
            "tblCompany",
            "tblCompanyRelationship",
            "tblContract",
            "tblEndOfYearAwards",
            "tblEndOfYearCompanyAwards",
            "tblEvent",
            "tblExcursion",
            "tblFreePics",
            "tblGimmick",
            "tblGraduate",
            "tblHallOfImmortals",
            "tblHallOfFame",
            "tblInjury",
            "tblInjuryHistory",
            "tblMaskHairHistory",
            "tblMatchType",
            "tblMediaGroup",
            "tblMoveSet",
            "tblWrestlingMove",
            "tblNarrative",
            "tblOnThisDay",
            "tblPodcast",
            "tblPodcastAgreement",
            "tblPower500",
            "tblScandal",
            "tblShowHistory",
            "tblGenerateShow",
            "tblCompanySponsorship",
            "tblStable",
            "tblGenerateStable",
            "tblStartAway",
            "tblStartInjury",
            "tblStartingMorale",
            "tblStartStoryline",
            "tblTagTeam",
            "tblTagTeamExperience",
            "tblGenerateTeam",
            "tblTitleBelt",
            "tblTitleLineage",
            "tblGenerateTitle",
            "tblTrainingFacility",
            "tblTribute",
            "tblTVShow",
            "tblVenuesAndLocations",
            "tblGenerateName",
            "tblWorkerRelationship",
            "tblWorker",
        };
        CollectionAssert.AreEqual(names, EditorSectionCatalog.CurrentSections.Select(s => s.Name).ToArray());
        CollectionAssert.AreEqual(tables, EditorSectionCatalog.CurrentSections.Select(s => s.Table).ToArray());
    }

    [TestMethod]
    public void IncludesAllIndependentSectionsAndExcludesAttachedAndDetailsTables()
    {
        var installed = EditorSectionCatalog.IndependentSections.Select(s => s.Table)
            .Reverse()
            .Concat(EditorSectionCatalog.AttachedTables.Keys)
            .Concat(EditorSectionCatalog.DatabaseDetailsTables)
            .Append("tblOther");
        CollectionAssert.AreEqual(
            EditorSectionCatalog.CurrentSections.Select(s => s.Table).ToArray(),
            EditorSectionCatalog.ForTables(installed).Select(s => s.Table).ToArray());

        CollectionAssert.AreEqual(
            new[] { "tblCompany", "tblCompanyRelationship", "tblTagTeamExperience", "tblGenerateTitle", "tblGenerateName" },
            EditorSectionCatalog.ForTables(
                new[] { "tblInfo", "tblGameAreaStatus", "tblWorkerBio", "TBLGENERATENAME", "tblCompanyRelationship", "tblCompany", "tblTagTeamExperience", "tblGenerateTitle" })
            .Select(s => s.Table).ToArray());
    }

    [DataTestMethod]
    [DataRow("tblAllianceMembership", "Alliance Members")]
    [DataRow("tblAlternative", "Alter Egos")]
    [DataRow("tblCommercialBrand", "Brands")]
    [DataRow("tblCommentaryExperience", "Commentary Experience")]
    [DataRow("tblCompany", "Company")]
    [DataRow("tblCompanySponsorship", "Sponsorship")]
    [DataRow("tblStartAway", "Starting Absences")]
    [DataRow("tblTitleLineage", "Title Lineage")]
    [DataRow("tblGraduate", "Graduates")]
    [DataRow("tblTagTeamExperience", "Tag Team Experience")]
    [DataRow("tblGenerateTitle", "Title Names")]
    public void SectionLabelsMatchUserFacingNames(string table, string expected)
    {
        Assert.AreEqual(expected, EditorSectionCatalog.ForTables(new[] { table }).Single().Name);
    }
}
