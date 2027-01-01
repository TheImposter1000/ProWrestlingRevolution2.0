using System.Data;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using PWR.Gameplay.CompanyRelationships;
using PWR.Gameplay.Contracts;
using PWR.Services;
using PWR.ViewModels;

namespace PWR.Tests;

[TestClass]
public class GlobalWorkerStatusTests
{
    private static DataRow Worker(bool usa = true)
    {
        var table = new DataTable();
        table.Columns.Add("USA", typeof(bool));
        table.Columns.Add("UK", typeof(bool));
        table.Columns.Add("CompetesAgainst", typeof(int));
        return table.Rows.Add(usa, true, 3);
    }

    private static DataRow Contract(int employer = 2, int kind = 1, int months = 6, bool exclusive = true)
    {
        var table = new DataTable();
        foreach (var col in new[] { "UID", "Employee", "Employer", "ContractType", "Pay", "ExpiresIn" })
            table.Columns.Add(col, typeof(int));
        table.Columns.Add("ContractBegins", typeof(DateTime));
        table.Columns.Add("Exclusive", typeof(bool));
        table.Columns.Add("Wage", typeof(decimal));
        return table.Rows.Add(1, 7, employer, kind, 2, months, new DateTime(2010, 1, 1), exclusive, 1000m);
    }

    private static string Feedback(DataRow worker, DataRow[] contracts, DateOnly date,
        CompanyRelationship[]? relationships = null, bool unresolved = false,
        HashSet<string>? active = null, bool avatar = false) =>
        GlobalWorkersService.NegotiationFeedback(worker, contracts, unresolved, 1, "United States",
            active ?? new HashSet<string> { "United States", "British Isles" }, date,
            relationships ?? [], new HashSet<int>(), avatar);

    [TestMethod]
    public void LocalMarketUsesOnlyBuyingCompanyGameArea()
    {
        var table = new DataTable();
        foreach (var region in WorkerSpecializedLayouts.PopularityRegions)
            table.Columns.Add(region.Column, typeof(decimal));
        var row = table.NewRow();
        foreach (var region in WorkerSpecializedLayouts.PopularityRegions)
            row[region.Column] = region.Area == "United States" ? 20m : 90m;
        table.Rows.Add(row);
        Assert.AreEqual(2400m, GlobalWorkersService.EstimateCost(row, "United States", ContractPay.Monthly));
        Assert.AreEqual(200m, GlobalWorkersService.EstimateCost(row, "United States", ContractPay.PerAppearance));
        row[WorkerSpecializedLayouts.PopularityRegions.First(r => r.Area == "United States").Column] = DBNull.Value;
        Assert.IsNull(GlobalWorkersService.EstimateCost(row, "United States", ContractPay.Monthly));
    }

    [TestMethod]
    public void RegionAndExclusiveContractRestrictionsPrecedeInterest()
    {
        var before = new DateOnly(2010, 5, 31);
        var final30 = new DateOnly(2010, 6, 1);
        Assert.AreEqual("Not willing to work in United States", Feedback(Worker(false), [], before));
        Assert.AreEqual("The company's home Game Area is unavailable", Feedback(Worker(), [], before, active: []));
        Assert.AreEqual("Under an exclusive written contract elsewhere", Feedback(Worker(), [Contract()], before));
        StringAssert.Contains(Feedback(Worker(), [Contract()], final30), "before signing");
        StringAssert.Contains(Feedback(Worker(), [Contract(kind: 2, months: -1)], before), "before signing");
        Assert.AreEqual("Is open to negotiations", Feedback(Worker(), [Contract(exclusive: false)], before));
        Assert.AreEqual("Already contracted; renewal opens in the final 30 days", Feedback(Worker(), [Contract(employer: 1)], before));
        StringAssert.Contains(Feedback(Worker(), [Contract(employer: 1)], final30), "for renewal");
    }

    [TestMethod]
    public void UnknownEmploymentAndCompanyRestrictionsAreNotFreeAgentRecommendations()
    {
        var date = new DateOnly(2010, 6, 1);
        Assert.AreEqual("Employment record requires review before negotiations", Feedback(Worker(), [], date, unresolved: true));
        Assert.AreEqual("Cannot negotiate with your own avatar", Feedback(Worker(), [], date, avatar: true));
        StringAssert.Contains(Feedback(Worker(), [Contract(exclusive: false)], date,
            [new CompanyRelationship(1, "Agreement", 1, 2, NoStealing: true)]), "No Stealing");
        Assert.AreEqual(true, CreativeSaveReader.Employment(Contract(), new DateTime(2010, 6, 30)));
        Assert.AreEqual(false, CreativeSaveReader.Employment(Contract(), new DateTime(2010, 7, 1)));
        Assert.AreEqual(false, CreativeSaveReader.Employment(Contract(), new DateTime(2009, 12, 31)));
        Assert.IsNull(CreativeSaveReader.Employment(Contract(months: 0), new DateTime(2010, 1, 1)));
    }

    [TestMethod]
    public void PreferencesComeFromTheWorkerInsteadOfCurrentCharacterOrGender()
    {
        Assert.AreEqual("Better as a heel", GlobalWorkersService.AlignmentPreference(new HashSet<int> { 141 }));
        Assert.AreEqual("Strongly prefers to work as a babyface", GlobalWorkersService.AlignmentPreference(new HashSet<int> { 139 }));
        Assert.AreEqual("No stated alignment preference", GlobalWorkersService.AlignmentPreference(new HashSet<int>()));
        Assert.AreEqual("Competes in the women's division only", GlobalWorkersService.CompetitionPreference(Worker(), null, true));
        Assert.AreEqual("Does not compete in the ring", GlobalWorkersService.CompetitionPreference(Worker(), null, false));
    }
}
