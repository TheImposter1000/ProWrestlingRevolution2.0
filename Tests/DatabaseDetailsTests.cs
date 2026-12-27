using Microsoft.VisualStudio.TestTools.UnitTesting;
using PWR.Database;
using PWR.Editor;
using PWR.ViewModels;

namespace PWR.Tests;

[TestClass]
public sealed class DatabaseDetailsTests
{
    [TestMethod]
    public void CurrentDatabaseInfoLayoutContains69IndependentNamedColumns()
    {
        var columns = DatabaseDetailsStorage.Columns;
        Assert.AreEqual(69, columns.Count);
        Assert.AreEqual(69, columns.Distinct(StringComparer.OrdinalIgnoreCase).Count());
        Assert.AreEqual(11, DatabaseDetailsStorage.AreaDefinitions.Count);
        var schema = new Dictionary<string, IReadOnlyCollection<string>>
        {
            ["tblDatabaseInfo"] = columns.ToArray(),
            ["tblInfo"] = new[] { "DatabaseTitle" }
        };
        var part = DatabaseDetailsStorage.ResolveLayout(schema).Single();
        Assert.AreEqual("tblDatabaseInfo", part.Table);
        CollectionAssert.AreEqual(columns.ToArray(), part.Columns.ToArray());
        foreach (var prefix in DatabaseDetailsStorage.AreaPrefixes)
        {
            Assert.IsTrue(columns.Contains(prefix + "IndustryLevel"));
            Assert.IsTrue(columns.Contains(prefix + "EconomyLevel"));
            Assert.IsTrue(columns.Contains(prefix + "MensIndyShows"));
            Assert.IsTrue(columns.Contains(prefix + "WomensIndyShows"));
        }
    }

    [TestMethod]
    public void EarlierSplitLayoutResolvesAllFieldsWithoutRenamingOrDroppingColumns()
    {
        var schema = new Dictionary<string, IReadOnlyCollection<string>>(StringComparer.OrdinalIgnoreCase)
        {
            ["tblInfo"] = DatabaseDetailsStorage.IdentityColumns.ToArray(),
            ["tblGameAreaStatus"] = DatabaseDetailsStorage.Columns.Except(DatabaseDetailsStorage.IdentityColumns).ToArray()
        };
        var parts = DatabaseDetailsStorage.ResolveLayout(schema);
        Assert.AreEqual(2, parts.Count);
        CollectionAssert.AreEquivalent(DatabaseDetailsStorage.Columns.ToArray(), parts.SelectMany(p => p.Columns).ToArray());
        Assert.AreEqual("tblInfo", parts[0].Table);
        Assert.AreEqual("tblGameAreaStatus", parts[1].Table);
    }

    [TestMethod]
    public void MissingColumnsAreRejectedRatherThanInvented()
    {
        var schema = new Dictionary<string, IReadOnlyCollection<string>>
        {
            ["tblDatabaseInfo"] = DatabaseDetailsStorage.Columns.Where(c => c != "USAEconomyLevel").ToArray()
        };
        Assert.ThrowsExactly<InvalidOperationException>(() => DatabaseDetailsStorage.ResolveLayout(schema));
    }

    [TestMethod]
    public void EconomyAndIndustryAreIndependentAndUnrecognizedCodesArePreserved()
    {
        var row = new DatabaseAreaConditionViewModel("USA", "USA", true, () => { });
        row.LoadValues(true, 1, 6, 2, 3);
        Assert.AreEqual("High and Rising", DatabaseClassificationCatalog.Label(row.IndustryOptions, row.IndustryLevel));
        Assert.AreEqual("Low and Falling", DatabaseClassificationCatalog.Label(row.EconomyOptions, row.EconomyLevel));
        row.EconomyLevel = 4;
        Assert.AreEqual(1, row.IndustryLevel);
        row.LoadValues(true, 99, 0, 2, 3);
        Assert.AreEqual("Unknown code (99)", DatabaseClassificationCatalog.Label(row.IndustryOptions, 99));
        Assert.IsFalse(DatabaseClassificationCatalog.Contains(DatabaseClassificationCatalog.DatabaseDetails.WrestlingIndustry, 99));
    }

    [TestMethod]
    public void AccessFlagStorageUsesZeroAndOneForLegacyNumericColumns()
    {
        Assert.AreEqual((byte)1, DatabaseDetailsStorage.ToStorageValue(true, typeof(byte)));
        Assert.AreEqual((byte)0, DatabaseDetailsStorage.ToStorageValue(false, typeof(byte)));
        Assert.AreEqual((short)1, DatabaseDetailsStorage.ToStorageValue(true, typeof(short)));
        Assert.AreEqual(1, DatabaseDetailsStorage.ToStorageValue(true, typeof(int)));
        Assert.AreEqual(true, DatabaseDetailsStorage.ToStorageValue(true, typeof(bool)));
        Assert.AreSame(DBNull.Value, DatabaseDetailsStorage.ToStorageValue(null, typeof(byte)));
    }

    [TestMethod]
    public void AlternativeDetailsTablesAreNotRecordEditorSections()
    {
        Assert.AreEqual(0, EditorSectionCatalog.ForTables(EditorSectionCatalog.AlternateDatabaseDetailsTables).Count);
        var preview = new DatabaseDetailsDesignData();
        Assert.AreEqual(11, preview.Areas.Count);
        Assert.AreSame(DatabaseClassificationCatalog.DatabaseDetails.StartMonth, preview.GameStartMonthOptions);
    }
}
