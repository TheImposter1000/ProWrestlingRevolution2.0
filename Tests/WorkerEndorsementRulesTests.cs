using Microsoft.VisualStudio.TestTools.UnitTesting;
using PWR.Gameplay.Alliances;
using PWR.Gameplay.Broadcasting;
using PWR.Gameplay.CommercialPartnerships;

namespace PWR.Tests;

[TestClass]
public sealed class WorkerEndorsementRulesTests
{
    private static readonly DateOnly Date=new(2026,12,8);
    private static IReadOnlyDictionary<AllianceArea,IReadOnlyList<int>> Geography()
    {
        int next=1;
        return Enum.GetValues<AllianceArea>().ToDictionary(a=>a,a=>
        {
            int count=OwnedBroadcasterRules.RegionCount(a);
            var result=(IReadOnlyList<int>)Enumerable.Range(next,count).ToArray();
            next+=count;
            return result;
        });
    }
    private static Dictionary<int,decimal> Popularity(decimal value)=>Enumerable.Range(1,72).ToDictionary(i=>i,_=>value);
    private static CommercialBrand Brand(int id=1,EndorsementSignificance significance=EndorsementSignificance.Landmark)=>
        new(id,"Nike",significance);
    private static WorkerEndorsement[] Empty()=>Array.Empty<WorkerEndorsement>();
    private static EndorsementResult Worldwide(decimal popularity=50m)=>
        WorkerEndorsementRules.Begin(1,10,"Colby Potter",Brand(),new(1,EndorsementReach.Worldwide,
            Enumerable.Range(1,72).ToArray(),60),Date,Popularity(popularity),Geography(),Empty(),
            new[]{3,3,4},id=>"Region "+id,a=>a.ToString());

    [TestMethod]
    public void SignificanceAndPerceptionUseExactApprovedBoundaries()
    {
        var cases=new[]{(EndorsementSignificance.Minor,1,3,6),(EndorsementSignificance.Moderate,3,6,12),
            (EndorsementSignificance.Significant,5,12,24),(EndorsementSignificance.Major,10,24,36),
            (EndorsementSignificance.Landmark,15,36,60)};
        foreach(var (significance,gain,first,second) in cases)
        {
            var terms=WorkerEndorsementRules.Terms(significance);
            Assert.AreEqual(gain,terms.PopularityIncrease);
            CollectionAssert.AreEqual(new[]{first,second},terms.DurationOptions.ToArray());
        }
        Assert.AreEqual(WorldwidePerception.Unknown,WorkerEndorsementRules.ClassifyPerception(19.99m));
        Assert.AreEqual(WorldwidePerception.Recognisable,WorkerEndorsementRules.ClassifyPerception(20m));
        Assert.AreEqual(WorldwidePerception.WellKnown,WorkerEndorsementRules.ClassifyPerception(40m));
        Assert.AreEqual(WorldwidePerception.Star,WorkerEndorsementRules.ClassifyPerception(60m));
        Assert.AreEqual(WorldwidePerception.MajorStar,WorkerEndorsementRules.ClassifyPerception(80m));
    }

    [TestMethod]
    public void WorldwideAwardCapsPopularityAndRecalculatesPerception()
    {
        var result=Worldwide();
        Assert.AreEqual(72,result.Regions.Count);
        Assert.IsTrue(result.Popularity.Values.All(v=>v==65m));
        Assert.AreEqual(WorldwidePerception.WellKnown,result.Agreement.PreviousPerception);
        Assert.AreEqual(WorldwidePerception.Star,result.Agreement.NewPerception);
        Assert.AreEqual(Date.AddYears(5),result.Agreement.ExpiryDate);
        Assert.AreEqual(2,result.Emails.Count);
        Assert.IsTrue(result.Emails.All(e=>e.Body.Contains("Well Known to Star")&&!e.Body.Contains('\n')));
        Assert.IsTrue(result.News.Body.Contains("five years"));
        var capped=Worldwide(95m);
        Assert.IsTrue(capped.Popularity.Values.All(v=>v==100m));
        Assert.IsTrue(capped.Regions.All(r=>r.NewPopularity-r.PreviousPopularity==5m));
        Assert.IsFalse(capped.Emails[0].Body.Contains("Perception"));
    }

    [TestMethod]
    public void ReachUsesActualGeographyAndOnlyAffectedRegionsChange()
    {
        var geo=Geography();
        var japan=geo[AllianceArea.Japan];
        var result=WorkerEndorsementRules.Begin(2,10,"Worker",Brand(2,EndorsementSignificance.Major),
            new(2,EndorsementReach.National,japan,24),Date,Popularity(25m),geo,Empty(),
            Array.Empty<int>(),id=>"Region "+id,a=>a.ToString());
        Assert.AreEqual(japan.Count,result.Regions.Count);
        Assert.IsTrue(result.Popularity.Where(p=>japan.Contains(p.Key)).All(p=>p.Value==35m));
        Assert.IsTrue(result.Popularity.Where(p=>!japan.Contains(p.Key)).All(p=>p.Value==25m));
        Assert.AreEqual(0,result.Emails.Count);
        Assert.IsFalse(WorkerEndorsementRules.ValidReach(EndorsementReach.National,japan.Take(1).ToArray(),geo));
        Assert.IsTrue(WorkerEndorsementRules.ValidReach(EndorsementReach.International,japan.Concat(geo[AllianceArea.Canada]).ToArray(),geo));
        Assert.IsFalse(WorkerEndorsementRules.ValidReach(EndorsementReach.Regional,new[]{1,1},geo));
    }

    [TestMethod]
    public void ExclusivityAndExpirationDoNotReversePopularityOrRenew()
    {
        var result=Worldwide();
        var active=result.Agreement;
        var history=new[]{active};
        Assert.IsFalse(WorkerEndorsementRules.CanReceive(10,Brand(),Date,history));
        Assert.IsFalse(WorkerEndorsementRules.CanReceive(10,Brand(2,EndorsementSignificance.Major),Date,history));
        Assert.IsTrue(WorkerEndorsementRules.CanReceive(10,Brand(2,EndorsementSignificance.Significant),Date,history));
        Assert.IsTrue(WorkerEndorsementRules.CanReceive(11,Brand(),Date,history));
        Assert.AreEqual(EndorsementStatus.Expired,WorkerEndorsementRules.Expire(active,active.ExpiryDate).Status);
        Assert.IsTrue(WorkerEndorsementRules.CanReceive(10,Brand(),active.ExpiryDate,history));
        var ended=WorkerEndorsementRules.Terminate(active,Date.AddDays(1),true);
        Assert.AreEqual(EndorsementStatus.Terminated,ended.Status);
        Assert.IsTrue(WorkerEndorsementRules.CanReceive(10,Brand(),Date.AddDays(1),new[]{ended}));
        Assert.AreEqual(ended,WorkerEndorsementRules.Expire(ended,active.ExpiryDate));
        Assert.IsTrue(result.Popularity.Values.All(v=>v==65m));
        Assert.ThrowsExactly<InvalidOperationException>(()=>WorkerEndorsementRules.Begin(1,10,"Worker",Brand(),
            new(1,EndorsementReach.Worldwide,Enumerable.Range(1,72).ToArray(),60),active.ExpiryDate,
            result.Popularity,Geography(),history,Array.Empty<int>(),_=>"Region",_=>"Area"));
    }

    [TestMethod]
    public void OpportunityHasNoPerceptionGateAndReceivesActiveAgreementContext()
    {
        var brands=new[]{Brand(1,EndorsementSignificance.Minor),Brand(2,EndorsementSignificance.Major)};
        var geo=Geography();
        var opportunity=WorkerEndorsementRules.EvaluateOpportunity(10,Date,Popularity(0m),10m,10m,brands,Empty(),geo,c=>
        {
            Assert.AreEqual(WorldwidePerception.Unknown,c.Perception);
            Assert.AreEqual(2,c.AvailableBrands.Count);
            return new EndorsementOpportunity(1,EndorsementReach.Regional,new[]{1},3);
        });
        Assert.IsNotNull(opportunity);
        var active=Worldwide().Agreement;
        var none=WorkerEndorsementRules.EvaluateOpportunity(10,Date,Popularity(65m),70m,70m,brands,new[]{active},geo,
            _=>throw new InvalidOperationException("No eligible brands."));
        Assert.IsNull(none);
    }
}
