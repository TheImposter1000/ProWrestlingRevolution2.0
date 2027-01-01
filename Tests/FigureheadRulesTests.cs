using Microsoft.VisualStudio.TestTools.UnitTesting;
using PWR.Gameplay.Management;
using PWR.Gameplay.Ratings;
using PWR.Gameplay.Contracts;
using PWR.Gameplay.Preferences;

namespace PWR.Tests;

[TestClass]
public sealed class FigureheadRulesTests
{
    private static readonly DateOnly Date = new(2010, 7, 1);
    private static FigureheadState Empty => new(10,null,0,null,0);
    private static FigureheadWorker Worker(int id,int company=10,ContractPush? push=ContractPush.MainEventer,
        bool face=true,bool heel=false,bool contracted=true,bool wrestler=true,decimal? star=80m,decimal? charisma=80m,
        decimal? popularity=75m,params int[] attributes)
        => new(company,id,$"Worker {id}",contracted,wrestler,face,heel,push,star,charisma,popularity,attributes.ToHashSet());
    private static FigureheadState Established(int days=1800) => new(10,1,days,2,500);
    private static FigureheadAssessment Positive => FigureheadRules.Assess(Worker(1),[]);
    private static FigureheadAssessment Negative => FigureheadRules.Assess(Worker(1,star:40,charisma:40,popularity:40),[]);
    private static FigureheadAssessment Neutral => FigureheadRules.Assess(Worker(1,star:68,charisma:40,popularity:40,attributes:[139]),[]);

    [TestMethod]
    public void RoleEligibilityRequiresActiveContractedFaceAndOnlyFigureheadRequiresMainEventPush()
    {
        var mid=Worker(2,push:ContractPush.Midcard);
        Assert.IsFalse(FigureheadRules.Eligible(Empty,FigureheadRole.Figurehead,mid));
        Assert.IsTrue(FigureheadRules.Eligible(Empty,FigureheadRole.Heir,mid));
        Assert.IsFalse(FigureheadRules.Eligible(Empty,FigureheadRole.Heir,Worker(3,face:false,heel:true)));
        Assert.IsFalse(FigureheadRules.Eligible(Empty,FigureheadRole.Heir,Worker(3,face:false)));
        Assert.IsFalse(FigureheadRules.Eligible(Empty,FigureheadRole.Heir,Worker(3,contracted:false)));
        Assert.IsFalse(FigureheadRules.Eligible(Empty,FigureheadRole.Heir,Worker(3,wrestler:false)));
        Assert.IsFalse(FigureheadRules.Eligible(Empty,FigureheadRole.Figurehead,Worker(3,company:99)));
        var automatic=(ContractPush)StartingContractRules.AutomaticPush(40,30);
        Assert.IsTrue(FigureheadRules.Eligible(Empty,FigureheadRole.Figurehead,Worker(3,push:automatic)));
        Assert.IsFalse(FigureheadRules.Eligible(Established(),FigureheadRole.Heir,Worker(1)));
        Assert.IsTrue(FigureheadRules.Eligible(Established(),FigureheadRole.Figurehead,Worker(2)));
    }

    [TestMethod]
    public void AssessmentUsesExactIndividualBandsStrictComparisonsEveryRivalAndNoSeverityWeights()
    {
        var worker=Worker(1,star:68,charisma:68,popularity:45,attributes:[139,140,141,142,143,298,299,300,301,100,469]);
        var roster=new[]{worker,Worker(2,star:69,charisma:68,popularity:45),Worker(3,face:false,heel:true,star:88,charisma:89,popularity:70),
            Worker(4,star:68,charisma:69,popularity:46),Worker(5,push:ContractPush.UpperMidcard,star:100,charisma:100,popularity:100),
            Worker(6,contracted:false,star:100,charisma:100,popularity:100),Worker(7,company:99,star:100,charisma:100,popularity:100)};
        var result=FigureheadRules.Assess(worker,roster);
        Assert.IsTrue(result.Complete);
        Assert.AreEqual(8,result.Green); // 3 descriptive bands + 5 approved positive attributes.
        Assert.AreEqual(10,result.Red); // 4 approved negative attributes + 6 strictly higher criteria.
        Assert.AreEqual(FigureheadDirection.Negative,result.Direction);
        Assert.AreEqual(1,result.Lines.Count(l=>l.Text.Contains("Worker 2")));
        Assert.AreEqual(3,result.Lines.Count(l=>l.Text.Contains("Worker 3")));
        Assert.AreEqual(2,result.Lines.Count(l=>l.Text.Contains("Worker 4")));
        Assert.IsFalse(result.Lines.Any(l=>l.Text.Contains("Worker 5")||l.Text.Contains("Worker 6")||l.Text.Contains("Worker 7")));
        Assert.IsFalse(result.Lines.Any(l=>l.Text.Contains("much more",StringComparison.OrdinalIgnoreCase)));
        Assert.AreEqual(FigureheadDirection.Neutral,Neutral.Direction);
    }

    [TestMethod]
    public void WorldwideMeanUsesAll72RegionsAndMissingDataCannotProduceBusinessDirection()
    {
        Assert.AreEqual(100m/72m,FigureheadRules.WorldwidePopularity(Enumerable.Repeat<decimal?>(0,71).Append(100)));
        Assert.IsNull(FigureheadRules.WorldwidePopularity(Enumerable.Repeat<decimal?>(10,71)));
        Assert.IsNull(FigureheadRules.WorldwidePopularity(Enumerable.Repeat<decimal?>(10,71).Append(null)));
        var incomplete=FigureheadRules.Assess(Worker(1,star:null),[]);
        Assert.IsFalse(incomplete.Complete);
        Assert.IsNull(incomplete.Direction);
        Assert.IsNull(FigureheadRules.Assess(Worker(1),[Worker(2,push:null)]).Direction);
        Assert.AreEqual(1000m,FigureheadRules.WageDemand(1000,Established(),incomplete,10,1,true,true));
    }

    [TestMethod]
    public void HeelTurnAddsExactlyOneRedAndReturningFaceRemovesItWithoutClearingTenure()
    {
        var state=Established(720);
        var face=FigureheadRules.Assess(Worker(1),[]);
        var heel=FigureheadRules.Assess(Worker(1,face:false,heel:true,push:ContractPush.Midcard),[]);
        Assert.AreEqual(face.Green,heel.Green);
        Assert.AreEqual(face.Red+1,heel.Red);
        Assert.AreEqual(state,FigureheadRules.ReconcileLifecycle(state,[]));
        Assert.IsTrue(FigureheadRules.EstablishedHeelTurnResistance(state,1,true));
        Assert.IsFalse(FigureheadRules.EstablishedHeelTurnResistance(state,2,true));
        Assert.IsFalse(FigureheadRules.EstablishedHeelTurnResistance(Established(359),1,true));
    }

    [TestMethod]
    public void TenureIncrementsIndependentlyAndPromotionTransfersAtMost360Days()
    {
        var appointed=FigureheadRules.Appoint(Empty,FigureheadRole.Heir,Worker(2));
        Assert.AreEqual(new FigureheadState(10,null,0,2,0),appointed.State);
        Assert.AreEqual(FigureheadMoraleReason.Appointed,appointed.Morale.Single().Reason);
        Assert.IsNull(appointed.Morale.Single().ExistingPotential); // exact smaller Heir event is unresolved.
        var starting=new FigureheadState(10,1,900,2,720);
        var duringAbsence=FigureheadRules.CompleteDay(starting,[]);
        Assert.AreEqual(901,duringAbsence.FigureheadDays);
        Assert.AreEqual(721,duringAbsence.HeirDays);
        Assert.AreEqual(starting,FigureheadRules.Appoint(starting,FigureheadRole.Figurehead,Worker(1)).State);
        var promoted=FigureheadRules.Appoint(starting,FigureheadRole.Figurehead,Worker(2));
        Assert.AreEqual(new FigureheadState(10,2,360,null,0),promoted.State);
        Assert.AreEqual(2,promoted.Morale.Count);
        Assert.AreEqual(1,promoted.Morale.Count(m=>m.Reason==FigureheadMoraleReason.VoluntaryRemoval && m.WorkerUid==1));
        Assert.AreEqual(1,promoted.Morale.Count(m=>m.Reason==FigureheadMoraleReason.Appointed && m.WorkerUid==2));
        Assert.IsTrue(promoted.Morale.All(m=>m.ExistingPotential is not null));
        Assert.AreEqual(90,FigureheadRules.Appoint(starting with {HeirDays=90},FigureheadRole.Figurehead,Worker(2)).State.FigureheadDays);
        Assert.ThrowsExactly<InvalidOperationException>(()=>FigureheadRules.Appoint(starting,FigureheadRole.Figurehead,Worker(2,push:ContractPush.Midcard)));
        var removed=FigureheadRules.Remove(starting,FigureheadRole.Figurehead,true);
        Assert.AreEqual(0,removed.State.FigureheadDays);
        Assert.AreEqual(0,FigureheadRules.Appoint(removed.State,FigureheadRole.Figurehead,Worker(1)).State.FigureheadDays);
    }

    [TestMethod]
    public void AutomaticLifecycleRemovalNeverPromotesHeirAndHasNoVoluntaryPenalty()
    {
        var state=Established();
        foreach(var facts in new[]{new FigureheadLifecycleFacts(1,true,false,false),new(1,false,true,false),new(1,false,false,true)})
        {
            var after=FigureheadRules.ReconcileLifecycle(state,[facts]);
            Assert.IsNull(after.FigureheadUid);
            Assert.AreEqual(0,after.FigureheadDays);
            Assert.AreEqual(2,after.HeirUid);
            Assert.AreEqual(500,after.HeirDays);
        }
        Assert.AreEqual(0,FigureheadRules.Remove(state,FigureheadRole.Figurehead,false).Morale.Count);
        Assert.ThrowsExactly<ArgumentException>(()=>FigureheadRules.Validate(new(10,1,0,1,0)));
    }

    [TestMethod]
    public void ApprovedTenureBoundariesAndBusinessMagnitudeDoNotDependOnMargin()
    {
        CollectionAssert.AreEqual(new[]{0m,.2m,.4m,.6m,.8m,1m,1m},new[]{359,360,720,1080,1440,1800,1801}
            .Select(FigureheadRules.TenureMultiplier).ToArray());
        var state=Established(720);
        var announced=new[]{new FigureheadAnnouncement(10,99,1,true),new FigureheadAnnouncement(10,99,1,true)};
        var appeared=new[]{new FigureheadAppearance(10,98,1,Date.AddDays(-1))};
        Assert.AreEqual(new FigureheadModifiers(.08m,.08m,.20m,0m),FigureheadRules.Business(state,Positive,99,true,announced,Date,appeared));
        Assert.AreEqual(new FigureheadModifiers(-.04m,-.04m,-.10m,0m),FigureheadRules.Business(state,Negative,99,true,announced,Date,appeared));
        Assert.AreEqual(new FigureheadModifiers(0m,0m,0m,0m),FigureheadRules.Business(state,Neutral,99,true,announced,Date,appeared));
        Assert.AreEqual(new FigureheadModifiers(0m,0m,0m,0m),FigureheadRules.Business(Established(359),Positive,99,true,announced,Date,appeared));
        Assert.AreEqual(new FigureheadModifiers(0m,0m,0m,0m),FigureheadRules.Business(state,FigureheadRules.Assess(Worker(2),[]),99,true,announced,Date,appeared));
    }

    [TestMethod]
    public void PublicOnlyOncePerShowAndTwoMonthActualAppearanceGate()
    {
        var state=Established();
        var privateBooking=new[]{new FigureheadAnnouncement(10,99,1,false),new FigureheadAnnouncement(10,98,1,true),new FigureheadAnnouncement(20,99,1,true)};
        Assert.AreEqual(0m,FigureheadRules.Business(state,Positive,99,true,privateBooking,Date,[]).Attendance);
        var announced=new[]{new FigureheadAnnouncement(10,99,1,true)};
        var oldAppearance=new[]{new FigureheadAppearance(10,88,1,Date.AddMonths(-2)),new FigureheadAppearance(20,88,1,Date.AddDays(-1))};
        Assert.AreEqual(0m,FigureheadRules.Business(state,Positive,99,true,announced,Date,oldAppearance).Merchandise);
        Assert.AreEqual(0m,FigureheadRules.Business(state,Positive,99,false,announced,Date,[]).Viewership);
        Assert.AreEqual(.5m,FigureheadRules.Business(state,Positive,99,false,[],Date,[new(10,98,1,Date.AddDays(-1))]).Merchandise);
        var prefs = new PreferenceSettings(new(true,true,true,true,true),AdvanceBookingBonuses:false,AdvanceBookingPenalties:true);
        Assert.AreEqual(0m,FigureheadRules.Business(state,Positive,99,prefs,announced,Date,[]).Attendance);
        Assert.AreEqual(-.10m,FigureheadRules.Business(state,Negative,99,prefs,announced,Date,[]).Attendance);
    }

    [TestMethod]
    public void WageDemandChangesOnlyPositiveCurrentIncumbentNegotiatingCurrentEmployer()
    {
        var state=Established(720);
        Assert.AreEqual(1100m,FigureheadRules.WageDemand(1000m,state,Positive,10,1,true,true));
        Assert.AreEqual(1000m,FigureheadRules.WageDemand(1000m,state,Negative,10,1,true,true));
        Assert.AreEqual(1000m,FigureheadRules.WageDemand(1000m,state,Positive,11,1,true,true));
        Assert.AreEqual(1000m,FigureheadRules.WageDemand(1000m,state,Positive,10,1,false,true));
        Assert.AreEqual(1000m,FigureheadRules.WageDemand(1000m,state,Positive,10,1,true,false));
        Assert.AreEqual(1000m,FigureheadRules.WageDemand(1000m,state,Positive,10,2,true,true));
    }

    [TestMethod]
    public void MonthlyMoraleAndRelationshipChecksRespectExistingPreferencesAndConcurrentTenure()
    {
        var state=Established(720);
        Assert.AreEqual(FigureheadMoraleReason.MonthlyPositive,FigureheadRules.MonthlyMorale(state,Positive,true,true)!.Reason);
        Assert.AreEqual(FigureheadMoraleReason.MonthlyNegative,FigureheadRules.MonthlyMorale(state,Negative,true,true)!.Reason);
        Assert.IsNull(FigureheadRules.MonthlyMorale(state,Neutral,true,true));
        Assert.IsNull(FigureheadRules.MonthlyMorale(state,Positive,false,true));
        Assert.IsNull(FigureheadRules.MonthlyMorale(state,Positive,true,false));
        Assert.IsNull(FigureheadRules.MonthlyMorale(Established(359),Positive,true,true));
        Assert.IsTrue(FigureheadRules.MonthlyRelationshipCheck(state,true,true));
        Assert.IsFalse(FigureheadRules.MonthlyRelationshipCheck(state with {HeirDays=359},true,true));
        Assert.IsFalse(FigureheadRules.MonthlyRelationshipCheck(state,false,true));
        Assert.IsFalse(FigureheadRules.MonthlyRelationshipCheck(state,true,false));
        var promoted=FigureheadRules.Appoint(state,FigureheadRole.Figurehead,Worker(2)).State;
        var newHeir=FigureheadRules.Appoint(promoted,FigureheadRole.Heir,Worker(3)).State;
        Assert.IsFalse(FigureheadRules.MonthlyRelationshipCheck(newHeir,true,true));
    }

    [TestMethod]
    public void AiUsesSameCandidateEligibilityAndOnlyReviewsEverySixMonths()
    {
        Assert.AreEqual(false,FigureheadRules.AiReviewDue(Date,Date.AddMonths(6).AddDays(-1))!.Value);
        Assert.AreEqual(true,FigureheadRules.AiReviewDue(Date,Date.AddMonths(6))!.Value);
        Assert.IsNull(FigureheadRules.AiReviewDue(null,Date));
        Assert.IsFalse(FigureheadRules.AiConsiderVoluntaryChange(Established(),FigureheadRole.Figurehead,true,false,false));
        Assert.IsTrue(FigureheadRules.AiConsiderVoluntaryChange(Established(),FigureheadRole.Figurehead,true,true,false));
        Assert.IsFalse(FigureheadRules.AiConsiderVoluntaryChange(Established(),FigureheadRole.Figurehead,false,true,true));
        var workers=new[]{Worker(1),Worker(2,face:false,heel:true),Worker(3,push:ContractPush.Midcard)};
        CollectionAssert.AreEqual(new[]{1},FigureheadRules.Candidates(Empty,FigureheadRole.Figurehead,workers).Select(w=>w.WorkerUid).ToArray());
        CollectionAssert.AreEqual(new[]{1,3},FigureheadRules.Candidates(Empty,FigureheadRole.Heir,workers).Select(w=>w.WorkerUid).ToArray());
    }
}
