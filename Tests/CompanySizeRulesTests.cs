using Microsoft.VisualStudio.TestTools.UnitTesting;
using PWR.Gameplay.ChildCompanies;
using PWR.Gameplay.CompanySizes;

namespace PWR.Tests;

[TestClass]
public sealed class CompanySizeRulesTests
{
    private static readonly DateOnly Date=new(2026,12,10);
    private static Dictionary<string,int> Ratings(params (string Key,int Value)[] values)=>values.ToDictionary(x=>x.Key,x=>x.Value);
    private static Dictionary<string,int> National()=>Ratings(("America/Great Lakes",60),("America/Tri State",40),
        ("America/New England",40),("America/Mid West",40),("America/Mid South",40),("America/South East",40),("America/South West",40));
    private static CompanySizeChange Evaluate(CompanySizeState state,IReadOnlyDictionary<string,int> ratings,DateOnly date,
        Func<CompanySize,CompanySize,CompanySize>? decline=null)=>
        CompanySizeRules.Evaluate(state,"Great Lakes",ratings,date,"PWR",true,true,true,
            decline??((_,_)=>throw new InvalidOperationException("Decline policy is pending.")));

    [TestMethod]
    public void OriginalGeographyAndSequentialQualificationsArePreserved()
    {
        Assert.AreEqual(72,CompanySizeCalculator.HomeRegionNames.Count);
        Assert.AreEqual(CompanySize.Local,CompanySizeCalculator.Calculate("Great Lakes",Ratings()));
        Assert.AreEqual(CompanySize.Territorial,CompanySizeCalculator.Calculate("Great Lakes",Ratings(("America/Great Lakes",20))));
        Assert.AreEqual(CompanySize.Territorial,CompanySizeCalculator.Calculate("Great Lakes",Ratings(("America/Great Lakes",40),("America/Hawaii",20))));
        Assert.AreEqual(CompanySize.Regional,CompanySizeCalculator.Calculate("Great Lakes",Ratings(("America/Great Lakes",40),("America/Tri State",20))));
        Assert.AreEqual(CompanySize.National,CompanySizeCalculator.Calculate("Great Lakes",National()));
        var incomplete=National();incomplete.Remove("America/South West");
        Assert.AreEqual(CompanySize.Regional,CompanySizeCalculator.Calculate("Great Lakes",incomplete));
        Assert.AreEqual(CompanySize.Regional,CompanySizeCalculator.Calculate("Great Lakes",National(),3));
        foreach(var size in Enum.GetValues<CompanySize>())Assert.AreEqual(size,CompanySizeRules.FromCode(CompanySizeRules.Code(size)));
    }

    [TestMethod]
    public void ContinentalExceptionRequiresCompleteHomeMarketWithoutDomesticAlternative()
    {
        var regions=new[]{"Northern South America","Andean Region","Brazil","Southern Cone","Other South America"};
        var pop=regions.ToDictionary(r=>"South America/"+r,_=>75);
        Assert.AreEqual(CompanySize.Continental,CompanySizeCalculator.Calculate("Brazil",pop));
        pop["South America/Other South America"]=74;
        Assert.AreEqual(CompanySize.National,CompanySizeCalculator.Calculate("Brazil",pop));
        var usa=National().ToDictionary(p=>p.Key,_=>75);
        Assert.AreEqual(CompanySize.National,CompanySizeCalculator.Calculate("Great Lakes",usa));
        foreach(string region in new[]{"Alberta","British Columbia","Manitoba","Ontario","Quebec","Saskatchewan","The Maritimes"})
            usa["Canada/"+region]=50;
        Assert.AreEqual(CompanySize.Continental,CompanySizeCalculator.Calculate("Great Lakes",usa));
        usa["Canada/Alberta"]=49;
        Assert.AreEqual(CompanySize.National,CompanySizeCalculator.Calculate("Great Lakes",usa));
    }

    [TestMethod]
    public void StartingSizeAndMaximumDoNotCreateTransitions()
    {
        var start=CompanySizeRules.Initialize(1,"Great Lakes",National(),3);
        Assert.AreEqual(CompanySize.Regional,start.CurrentSize);
        Assert.AreEqual(SizeTransitionStatus.None,start.TransitionStatus);
        Assert.IsNull(start.TransitionEndDate);
        var invalid=CompanySizeRules.ChangeMaximum(start,2);
        Assert.IsFalse(invalid.Accepted);
        Assert.AreEqual(CompanySizeRules.InvalidMaximumMessage,invalid.Message);
        Assert.AreEqual(start,invalid.State);
        var removed=CompanySizeRules.ChangeMaximum(start,0);
        Assert.IsTrue(removed.Accepted);
        Assert.AreEqual(CompanySize.Regional,removed.State.CurrentSize);
        Assert.AreEqual(SizeTransitionStatus.None,removed.State.TransitionStatus);
        Assert.AreEqual(CompanySize.National,Evaluate(removed.State,National(),Date).State.CurrentSize);
    }

    [TestMethod]
    public void GrowthCannotSkipAndLockEndsExactlyAfterNinetyDays()
    {
        var initial=CompanySizeRules.Initialize(1,"Great Lakes",Ratings(),0);
        var first=Evaluate(initial,National(),Date);
        Assert.IsTrue(first.Changed);
        Assert.AreEqual(CompanySize.National,first.CalculatedSize);
        Assert.AreEqual(CompanySize.Territorial,first.State.CurrentSize);
        Assert.AreEqual(new CompanySizeAdjustments(5,10,5,10),first.Adjustments);
        Assert.AreEqual(SizeTransitionStatus.WarmingUp,first.State.TransitionStatus);
        Assert.AreEqual((DateOnly?)Date.AddDays(90),first.State.TransitionEndDate);
        Assert.IsTrue(CompanySizeRules.MeetsMinimum(first.State,CompanySize.Territorial));
        Assert.IsFalse(CompanySizeRules.MeetsMinimum(first.State,CompanySize.Regional));
        var locked=Evaluate(first.State,Ratings(),Date.AddDays(89));
        Assert.IsFalse(locked.Changed);
        Assert.AreEqual(new CompanySizeAdjustments(0,0,0,0),locked.Adjustments);
        Assert.IsNull(locked.NewsHeadline);
        var raised=CompanySizeRules.ChangeMaximum(first.State,7).State;
        Assert.AreEqual(first.State.TransitionEndDate,raised.TransitionEndDate);
        var second=Evaluate(CompanySizeRules.PreserveSaved(raised),National(),Date.AddDays(90));
        Assert.AreEqual(CompanySize.Regional,second.State.CurrentSize);
        Assert.AreEqual((DateOnly?)Date.AddDays(180),second.State.TransitionEndDate);
    }

    [TestMethod]
    public void DeclinePolicyIsExplicitAndCoolingDownBlocksRecovery()
    {
        var start=CompanySizeRules.Initialize(1,"Great Lakes",National(),0);
        Assert.ThrowsExactly<InvalidOperationException>(()=>Evaluate(start,Ratings(),Date));
        var decline=Evaluate(start,Ratings(),Date,(_,qualified)=>qualified);
        Assert.AreEqual(CompanySize.Local,decline.State.CurrentSize);
        Assert.AreEqual(new CompanySizeAdjustments(-5,-10,-5,-10),decline.Adjustments);
        Assert.AreEqual(SizeTransitionStatus.CoolingDown,decline.State.TransitionStatus);
        Assert.IsFalse(Evaluate(decline.State,National(),Date.AddDays(89)).Changed);
        var expired=Evaluate(decline.State,Ratings(),Date.AddDays(90));
        Assert.IsFalse(expired.Changed);
        Assert.AreEqual(SizeTransitionStatus.None,expired.State.TransitionStatus);
        Assert.IsNull(expired.State.TransitionEndDate);
        Assert.AreEqual(new CompanySizeAdjustments(0,0,0,0),expired.Adjustments);
    }

    [TestMethod]
    public void MaximumAndDisplayUseOperationalSizeWhilePopularityChanges()
    {
        var start=CompanySizeRules.Initialize(1,"Great Lakes",Ratings(),1);
        Assert.IsFalse(Evaluate(start,National(),Date).Changed);
        var grown=Evaluate(CompanySizeRules.ChangeMaximum(start,0).State,National(),Date);
        var view=CompanySizeRules.Describe(grown.State,"Great Lakes",National(),Date.AddDays(15));
        Assert.AreEqual(75,view.RemainingDays);
        Assert.AreEqual("Laying the Foundation",view.Milestone);
        Assert.AreEqual(CompanySize.National,view.CalculatedSize);
        Assert.AreEqual(CompanySize.Territorial,view.CurrentSize);
        Assert.AreEqual(7,view.Criteria.Count);
        Assert.IsNotNull(grown.PlayerEmail);
        var repeat=Evaluate(grown.State,National(),Date);
        Assert.IsNull(repeat.PlayerEmail);
    }
}
