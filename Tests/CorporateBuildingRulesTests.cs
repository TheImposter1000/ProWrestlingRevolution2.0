using Microsoft.VisualStudio.TestTools.UnitTesting;
using PWR.Gameplay.Investments;

namespace PWR.Tests;

[TestClass]
public sealed class CorporateBuildingRulesTests
{
    private static readonly DateOnly Date=new(2026,12,7);
    private static CorporateBuildingState Company(decimal prestige=80m)=>new(1,false,null,false,prestige);

    [TestMethod]
    public void HeadquartersRequiresFundsAndCanBeConstructedOnce()
    {
        var company=Company();
        Assert.IsFalse(CorporateBuildingRules.CanConstruct(company,CorporateBuilding.Headquarters,14_999_999m,0));
        var result=CorporateBuildingRules.Construct(company,CorporateBuilding.Headquarters,15_000_000m,0,Date);
        Assert.IsTrue(result.Company.HasCorporateHeadquarters);
        Assert.AreEqual((DateOnly?)Date,result.Company.CorporateHeadquartersConstructionDate);
        Assert.AreEqual(15_000_000m,result.ConstructionExpense);
        Assert.AreEqual(0m,result.FundsAfter);
        Assert.AreEqual(88m,result.Company.Prestige);
        Assert.ThrowsExactly<InvalidOperationException>(()=>CorporateBuildingRules.Construct(
            result.Company,CorporateBuilding.Headquarters,30_000_000m,100,Date));
    }

    [TestMethod]
    public void HallOfFameRequiresFifteenInducteesAndFunds()
    {
        var company=Company(60m);
        Assert.IsFalse(CorporateBuildingRules.CanConstruct(company,CorporateBuilding.PhysicalHallOfFame,10_000_000m,14));
        Assert.IsFalse(CorporateBuildingRules.CanConstruct(company,CorporateBuilding.PhysicalHallOfFame,9_999_999m,15));
        var result=CorporateBuildingRules.Construct(company,CorporateBuilding.PhysicalHallOfFame,10_000_000m,15,Date);
        Assert.IsTrue(result.Company.HasPhysicalHallOfFame);
        Assert.AreEqual(63m,result.Company.Prestige);
        Assert.AreEqual(0m,result.FundsAfter);
        Assert.IsFalse(CorporateBuildingRules.CanConstruct(result.Company,CorporateBuilding.PhysicalHallOfFame,20_000_000m,100));
    }

    [TestMethod]
    public void PrestigeIncreasesAreRelativeAndCapped()
    {
        foreach(var pair in new[]{(40m,44m),(50m,55m),(60m,66m),(70m,77m),(80m,88m),(90m,99m),(95m,100m)})
            Assert.AreEqual(pair.Item2,CorporateBuildingRules.PrestigeAfterConstruction(pair.Item1,CorporateBuilding.Headquarters));
        Assert.AreEqual(100m,CorporateBuildingRules.PrestigeAfterConstruction(99m,CorporateBuilding.PhysicalHallOfFame));
        Assert.AreEqual(52.5m,CorporateBuildingRules.PrestigeAfterConstruction(50m,CorporateBuilding.PhysicalHallOfFame));
    }

    [TestMethod]
    public void ExistingBuildingsDoNotTriggerConstructionRewardsAndInfluenceDoesNotAccumulate()
    {
        var existing=Company(50m) with {HasCorporateHeadquarters=true,HasPhysicalHallOfFame=true};
        Assert.AreEqual(existing,CorporateBuildingRules.PreserveExistingOwnership(existing));
        Assert.IsNull(existing.CorporateHeadquartersConstructionDate);
        Assert.AreEqual(40_000m,CorporateBuildingRules.AdditionalMonthlyAdministration(existing));
        Assert.AreEqual(.40m,CorporateBuildingRules.ProposedAdditiveInfluenceFraction(existing));
        Assert.AreEqual(140m,CorporateBuildingRules.EffectiveInfluence(100m,existing,CorporateBuildingRules.ProposedAdditiveInfluenceFraction));
        Assert.AreEqual(140m,CorporateBuildingRules.EffectiveInfluence(100m,existing,CorporateBuildingRules.ProposedAdditiveInfluenceFraction));
        Assert.AreEqual(125m,CorporateBuildingRules.EffectiveInfluence(100m,existing with {HasPhysicalHallOfFame=false},
            _=>throw new InvalidOperationException()));
        Assert.AreEqual(115m,CorporateBuildingRules.EffectiveInfluence(100m,existing with {HasCorporateHeadquarters=false},
            _=>throw new InvalidOperationException()));
    }

    [TestMethod]
    public void MonthlyAdministrationIsCombinedAndDeductedOnce()
    {
        var company=Company() with {HasCorporateHeadquarters=true,HasPhysicalHallOfFame=true};
        var first=CorporateBuildingRules.ProcessMonthlyAdministration(company,Date,null,10_000m);
        Assert.IsTrue(first.Applied);
        Assert.AreEqual(40_000m,first.AdditionalAdministrativeExpense);
        Assert.AreEqual(-30_000m,first.FundsAfter);
        var repeated=CorporateBuildingRules.ProcessMonthlyAdministration(company,Date.AddDays(1),first.ProcessingMonth,first.FundsAfter);
        Assert.IsFalse(repeated.Applied);
        Assert.AreEqual(-30_000m,repeated.FundsAfter);
        var next=CorporateBuildingRules.ProcessMonthlyAdministration(company,Date.AddMonths(1),first.ProcessingMonth,first.FundsAfter);
        Assert.AreEqual(-70_000m,next.FundsAfter);
    }
}
