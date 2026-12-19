using Microsoft.VisualStudio.TestTools.UnitTesting;
using PWR.ViewModels;

namespace PWR.Tests;

[TestClass]
public sealed class EditorSectionCatalogTests
{
    [TestMethod]
    public void EachApprovedTableHasExactlyOneLocation()
    {
        var independent = EditorSectionCatalog.IndependentSections.Select(s => s.Table);
        var attached = EditorSectionCatalog.AttachedTables.Keys;
        var details = EditorSectionCatalog.DatabaseDetailsTables;
        var all = independent.Concat(attached).Concat(details).ToArray();

        Assert.AreEqual(55, EditorSectionCatalog.IndependentSections.Count);
        Assert.AreEqual(25, EditorSectionCatalog.AttachedTables.Count);
        Assert.AreEqual(2, EditorSectionCatalog.DatabaseDetailsTables.Count);
        Assert.AreEqual(82, all.Length);
        Assert.AreEqual(82, all.Distinct(StringComparer.OrdinalIgnoreCase).Count());
    }

    [TestMethod]
    public void NamePoolsAlwaysOccupyFinalFivePositions()
    {
        var lastFive = EditorSectionCatalog.IndependentSections.TakeLast(5).ToArray();
        CollectionAssert.AreEqual(
            new[] { "Worker Names", "Show Names", "Stable Names", "Tag Team Names", "Title Names" },
            lastFive.Select(s => s.Name).ToArray());
        CollectionAssert.AreEqual(
            new[] { "tblGenerateName", "tblGenerateShow", "tblGenerateStable", "tblGenerateTeam", "tblGenerateTitle" },
            lastFive.Select(s => s.Table).ToArray());
    }

    [TestMethod]
    public void DropdownIncludesOnlyExistingIndependentTablesInApprovedOrder()
    {
        var installed = EditorSectionCatalog.IndependentSections
            .Select(s => s.Table).Reverse()
            .Concat(EditorSectionCatalog.AttachedTables.Keys)
            .Concat(EditorSectionCatalog.DatabaseDetailsTables)
            .Append("tblOther");

        var visible = EditorSectionCatalog.ForTables(installed);
        CollectionAssert.AreEqual(
            EditorSectionCatalog.IndependentSections.Select(s => s.Table).ToArray(),
            visible.Select(s => s.Table).ToArray());

        var subset = EditorSectionCatalog.ForTables(
            new[] { "tblInfo", "tblGameAreaStatus", "tblWorkerBio", "TBLGENERATENAME", "tblCompanyRelationship" });
        CollectionAssert.AreEqual(
            new[] { "tblCompanyRelationship", "tblGenerateName" },
            subset.Select(s => s.Table).ToArray());
    }

    [DataTestMethod]
    [DataRow("tblAlternative", "Alter Egos")]
    [DataRow("tblCommercialBrand", "Brands")]
    [DataRow("tblCompanySponsorship", "Sponsorships")]
    [DataRow("tblStartAway", "Starting Absences")]
    [DataRow("tblTitleLineage", "Title Lineage")]
    [DataRow("tblGraduate", "Graduates")]
    public void SectionLabelsMatchApprovedNames(string table, string expected)
    {
        Assert.AreEqual(expected, EditorSectionCatalog.ForTables(new[] { table }).Single().Name);
    }
}
