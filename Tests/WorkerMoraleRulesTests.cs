using Microsoft.VisualStudio.TestTools.UnitTesting;
using PWR.Gameplay.Morale;
using PWR.Gameplay.Incidents;
using PWR.Gameplay.Attributes;
using PWR.Gameplay.Ratings;
using PWR.Gameplay.Momentum;
using PWR.Gameplay.CommercialPartnerships;

namespace PWR.Tests;
[TestClass]
public sealed class WorkerMoraleRulesTests
{
    private static readonly DateOnly Date=new(2026,12,15);
    private static readonly MoraleKey Key=new(1,1);
    private static IReadOnlySet<int> Ids(params int[] ids)=>ids.ToHashSet();
    private static MoraleLedger Start(MoraleClass c=MoraleClass.Neutral)=>WorkerMoraleRules.Initialize(Key,c,Date,100,
        delta=>WorkerMoraleRules.StandardTier(delta));
    private static MoraleLedger Post(MoraleLedger state,int uid,decimal value,string? grievance=null,IReadOnlySet<int>? ids=null,
        bool actual=true,bool interpersonal=false,AttributeMoraleReason reason=AttributeMoraleReason.Ordinary,DateOnly? date=null,bool escalation=false)
    {
        var e=MoraleEventAdapters.Candidate($"event:{uid}","Test circumstance","Actual test event",MoraleSourceRules.Standard(value),
            date??Date,actual,true,reason,interpersonal,grievance);
        return WorkerMoraleRules.Post(state,e,ids??Ids(),()=>uid,true,()=>throw new InvalidOperationException(),
            _=>throw new InvalidOperationException(),_=>throw new InvalidOperationException(),escalation).Ledger;
    }
    [TestMethod]
    public void ExactDecimalBandsAndStartingValues()
    {
        Assert.AreEqual(55m,WorkerMoraleRules.Current(Start(),Date));
        for(int i=0;i<10;i++)
        {
            Assert.AreEqual((MoraleClass)i,WorkerMoraleRules.Classify(10m*(i+1)));
            Assert.AreEqual((i-5)*.02m,MatchWorkerRules.MoraleModifier(10m*(i+1)));
            if(i>0)Assert.AreEqual((MoraleClass)i,WorkerMoraleRules.Classify(i*10m+.01m));
        }
        Assert.AreEqual(MoraleClass.Furious,WorkerMoraleRules.Classify(0m));
        Assert.AreEqual(95m,WorkerMoraleRules.StartingValue(MoraleClass.Ecstatic));
        var s=Start(MoraleClass.Happy);
        Assert.AreEqual(75m,WorkerMoraleRules.Current(s,Date));
        Assert.AreEqual(55m,WorkerMoraleRules.Current(s,Date.AddDays(90)));
    }
    [TestMethod]
    public void SignedLinearDecayAndOngoingResolution()
    {
        foreach(decimal sign in new[]{-1m,1m})
        {
            var s=Post(Start(),1,20m*sign);
            Assert.AreEqual(55m+20m*sign,WorkerMoraleRules.Current(s,Date));
            Assert.AreEqual(55m+10m*sign,WorkerMoraleRules.Current(s,Date.AddDays(45)));
            Assert.AreEqual(55m,WorkerMoraleRules.Current(s,Date.AddDays(90)));
        }
        var ongoing=Post(Start(),1,-20m,"wages");
        Assert.AreEqual(35m,WorkerMoraleRules.Current(ongoing,Date.AddDays(200)));
        ongoing=Post(ongoing,2,-20m,"wages",date:Date.AddDays(200));
        Assert.AreEqual(1,ongoing.Incidents.Count);
        var resolved=WorkerMoraleRules.Resolve(ongoing,"wages","paid:1",Date.AddDays(200),true).Ledger;
        Assert.AreEqual(35m,WorkerMoraleRules.Current(resolved,Date.AddDays(200)));
        Assert.AreEqual(45m,WorkerMoraleRules.Current(resolved,Date.AddDays(245)));
        Assert.AreEqual(55m,WorkerMoraleRules.Current(resolved,Date.AddDays(290)));
    }
    [TestMethod]
    public void DiminishingByTierAndDirectionAndClampingOnlyDerivedScore()
    {
        var state=Start();
        for(int i=1;i<=5;i++)state=Post(state,i,5m);
        state=Post(state,6,-20m);
        Assert.AreEqual(48m,WorkerMoraleRules.Current(state,Date));
        state=Post(state,7,-50m);
        Assert.AreEqual(0m,WorkerMoraleRules.Current(state,Date));
        Assert.AreEqual(-50m,state.Incidents.Single(i=>i.UID==7).InitialInfluence);
        Assert.AreEqual(55m,WorkerMoraleRules.Current(state,Date.AddDays(365)));
    }
    [TestMethod]
    public void PersonalityAndContextAreAppliedOnce()
    {
        Assert.AreEqual(-15m,AttributeEffectRules.MoraleChange(Ids(1,65),-20m,AttributeMoraleReason.Ordinary));
        Assert.AreEqual(-45m,AttributeEffectRules.MoraleChange(Ids(15,65),-20m,AttributeMoraleReason.Ordinary));
        Assert.AreEqual(0m,AttributeEffectRules.MoraleChange(Ids(8,65),-20m,AttributeMoraleReason.Ordinary));
        Assert.AreEqual(-15m,AttributeEffectRules.MoraleChange(Ids(49),-10m,AttributeMoraleReason.PoorPerformance,new HashSet<AttributeMoraleReason>{AttributeMoraleReason.PoorGimmickReception}));
        Assert.AreEqual(0m,AttributeEffectRules.MoraleChange(Ids(121),-20m,AttributeMoraleReason.MajorShowOmission));
        Assert.AreEqual(-2.5m,AttributeEffectRules.MoraleChange(Ids(489),-10m,AttributeMoraleReason.AccidentalInjury));
        var state=Post(Start(),1,-20m,ids:Ids(1,65));
        Assert.AreEqual(40m,WorkerMoraleRules.Current(state,Date));
        Assert.AreEqual(135m,Post(Start(),2,-20m,ids:Ids(44),interpersonal:true).Incidents.Single().DurationDays);
        Assert.AreEqual(45m,Post(Start(),3,-20m,ids:Ids(68),interpersonal:true).Incidents.Single().DurationDays);
    }
    [TestMethod]
    public void PreviewDuplicateAndIndependentEmployers()
    {
        var state=Post(Start(),1,-20m,actual:false);
        Assert.AreEqual(0,state.Incidents.Count);
        state=Post(state,1,-20m);
        Assert.AreEqual(1,Post(state,1,-20m,date:Date.AddDays(365)).Incidents.Count);
        var other=WorkerMoraleRules.Initialize(new(1,2),MoraleClass.Neutral,Date,1,_=>throw new InvalidOperationException());
        Assert.AreEqual(35m,WorkerMoraleRules.Current(state,Date));Assert.AreEqual(55m,WorkerMoraleRules.Current(other,Date));
        Assert.AreEqual(55m,WorkerMoraleRules.Effective(state,Date,false));
        var snapshot=WorkerMoraleRules.Capture(1,Date,false,new[]{state});
        Assert.AreEqual(80m,snapshot.Contribution(1,80m));
        Assert.IsNull(WorkerMoraleRules.Assistant(state,"Worker",Date,false));
        var details=WorkerMoraleRules.Details(state,Date,true,true);
        Assert.AreEqual(1,details.Negative.Count);Assert.AreEqual("Actual test event",details.Negative[0].Description);
        Assert.ThrowsExactly<InvalidOperationException>(()=>WorkerMoraleRules.Details(state,Date,true,false));
    }
    [TestMethod]
    public void ConditionalSourceThresholdsAndNoAutomaticBookingReward()
    {
        foreach(var (rating,points) in new[]{(0m,-10m),(19m,-10m),(20m,-5m),(39m,-5m),(40m,0m),(89m,0m),(90m,2m),(95m,5m)})
            Assert.AreEqual(points,MoraleSourceRules.Performance(rating).Influence);
        Assert.AreEqual(0m,MoraleSourceRules.Performance(null).Influence);
        Assert.AreEqual(0m,MoraleSourceRules.CompetitiveResult(MomentumMatchResult.Victory,Ids()).Influence);
        Assert.AreEqual(2m,MoraleSourceRules.CompetitiveResult(MomentumMatchResult.Victory,Ids(117)).Influence);
        Assert.AreEqual(35m,MoraleSourceRules.Championship(95m,true,false,Ids()).Influence);
        Assert.AreEqual(0m,MoraleSourceRules.Championship(95m,false,false,Ids()).Influence);
        Assert.AreEqual(-20m,MoraleSourceRules.Championship(95m,false,false,Ids(98)).Influence);
        Assert.AreEqual(10m,MoraleSourceRules.StorylineFanSuccess(95).Influence);
        Assert.AreEqual(0m,MoraleSourceRules.SustainedMomentum(MomentumClass.IceCold,29,true,false,false).Influence);
        Assert.AreEqual(-10m,MoraleSourceRules.SustainedMomentum(MomentumClass.IceCold,30,true,false,false).Influence);
        Assert.AreEqual(0m,MoraleSourceRules.SustainedMomentum(MomentumClass.IceCold,30,true,true,false).Influence);
        Assert.AreEqual(0m,MoraleSourceRules.PerceptionChange(WorldwidePerception.Star,WorldwidePerception.WellKnown,30,false).Influence);
        Assert.AreEqual(20m,MoraleSourceRules.PerceptionChange(WorldwidePerception.Unknown,WorldwidePerception.Star,30,true).Influence);
        Assert.AreEqual(-20m,MoraleSourceRules.Promise(IncidentSignificance.Significant,false).Influence);
        Assert.AreEqual(90m,MoraleSourceRules.Promise(IncidentSignificance.Significant,false).Duration);
        Assert.AreEqual(-5m,MoraleSourceRules.Isolation(0,3).Influence);
        Assert.AreEqual(0m,MoraleSourceRules.Isolation(1,4).Influence);
        Assert.AreEqual(0m,MoraleSourceRules.CompanySize(false,10).Influence);
        Assert.AreEqual(10m,MoraleSourceRules.CompanySize(true,10).Influence);
    }
    [TestMethod]
    public void BonusAggregationAndLeaveThresholds()
    {
        foreach(var (amount,points) in new[]{(9m,0m),(10m,2m),(25m,5m),(50m,10m),(100m,20m),(200m,35m),(400m,50m)})
            Assert.AreEqual(points,MoraleSourceRules.Bonus(amount,100m).Influence);
        var evt=MoraleEventAdapters.Bonus(Key,Date,new[]{new DiscretionaryPayment(1,1,1,Date,15m,true),new DiscretionaryPayment(2,1,1,Date,15m,true)},100m,"Bonus",true);
        Assert.AreEqual(5m,evt.BaseInfluence);
        foreach(var (days,points) in new[]{(3,0m),(4,2m),(8,5m),(15,10m),(31,20m),(61,35m),(91,35m)})
            Assert.AreEqual(points,MoraleSourceRules.PaidLeave(days).Influence);
        Assert.ThrowsExactly<InvalidOperationException>(()=>MoraleSourceRules.UnpaidLeave(8,false,_=>IncidentSignificance.Minor));
    }
    [TestMethod]
    public void SeriousConsequencesAndAIWeeklyCheckpoints()
    {
        Assert.AreEqual(30,MoraleManagementRules.MinimumDays(MoraleClass.Discontent));
        Assert.AreEqual(.05m,MoraleManagementRules.ReleaseChance(MoraleClass.VeryUnhappy));
        Assert.AreEqual(.30m,MoraleManagementRules.ReleaseChance(MoraleClass.Furious));
        Assert.AreEqual(.075m,MoraleManagementRules.AdjustProbability(.15m,Ids(1),false,false,_=>throw new InvalidOperationException()));
        var state=new MoraleConsequenceState(Key,null,null,new HashSet<string>());
        var first=MoraleManagementRules.EvaluateAI(state,MoraleClass.Furious,Date,true,null,false,()=>.84m);
        Assert.IsTrue(first.Attempt);
        Assert.IsFalse(MoraleManagementRules.EvaluateAI(first.State,MoraleClass.Furious,Date,true,null,false,()=>throw new InvalidOperationException()).Evaluated);
        Assert.IsFalse(MoraleManagementRules.EvaluateAI(first.State,MoraleClass.Furious,Date.AddDays(7),false,null,false,()=>throw new InvalidOperationException()).Evaluated);
    }
}
