using Microsoft.VisualStudio.TestTools.UnitTesting;
using PWR.Booking;
using PWR.Gameplay.Momentum;
using PWR.Gameplay.Ratings;
using PWR.Gameplay.Gimmicks;
using PWR.Gameplay.CompanyPopularity;
using PWR.Gameplay.CommercialPartnerships;
using PWR.Gameplay.Storylines;
using PWR.Gameplay.Attributes;

namespace PWR.Tests;
[TestClass]
public sealed class WorkerMomentumRulesTests
{
    private static readonly DateOnly Date=new(2026,12,15);
    private static readonly MomentumKey Key=new(1,1);
    private static decimal Gap(decimal _)=>throw new InvalidOperationException("Fractional gap policy pending.");
    private static WorkerMomentumState Start(decimal stm=55m,decimal ltm=55m,int apathy=0)=>new(Key,stm,ltm,apathy);
    private static FinishSelection Finish(FinishType type=FinishType.Clean,ExactFinish exact=ExactFinish.Pinfall)=>new(exact,type,VictoryCondition.Pinfall,1);
    private static MomentumShowPolicies Policies()=>new(Gap,_=>throw new InvalidOperationException("Ambiguous sequence pending."),
        (_,_)=>throw new InvalidOperationException("Ineligible apathy policy pending."),(_,_)=>throw new InvalidOperationException("Parent appearance overlap pending."),
        _=>throw new InvalidOperationException("Mixed traits pending."));
    private static MomentumActivity Activity(int uid,decimal value,bool meaningful=false)=>new(new(MomentumActivityKind.Angle,uid),value,meaningful);
    private static MomentumParticipation Participation(params MomentumActivity[] activities)=>new(1,WorldwidePerception.MajorStar,true,true,false,false,false,true,activities,null);
    private static ScheduledShow Show(int uid=1)=>AdvanceBookingRules.CreateOccurrence(uid,1,1,Date,1) with {Status=ScheduledShowStatus.Completed};
    private static MomentumShowResult Run(WorkerMomentumState s,MomentumParticipation p,PopularityShowType type=PopularityShowType.ATelevision,
        IReadOnlySet<(int,MomentumKey)>? processed=null,MomentumShowPolicies? policies=null)=>
        WorkerMomentumLifecycleRules.CompleteShow(Show(),type,new(1,new Dictionary<int,WorkerMomentumState>{{1,s}},true),
            new[]{p},processed??new HashSet<(int,MomentumKey)>(),new HashSet<(MomentumKey,MomentumOrigin)>(),policies??Policies());
    [TestMethod]
    public void StartingClassificationsAndCompanyContinuity()
    {
        var state=WorkerMomentumLifecycleRules.Initialize(Key);
        Assert.AreEqual(Start(),state);Assert.AreEqual(MomentumClass.Neutral,state.Classification);
        Assert.AreEqual(85m,WorkerMomentumLifecycleRules.Initialize(Key,MomentumClass.RedHot).STM);
        Assert.AreEqual(55m,WorkerMomentumLifecycleRules.ImportLegacy(Key,4,i=>i==4?MomentumClass.Neutral:throw new InvalidOperationException(),()=>throw new InvalidOperationException()).STM);
        Assert.AreEqual(10,Enum.GetValues<MomentumClass>().Length);
        CollectionAssert.AreEqual(new[]{5m,15m,25m,35m,45m,55m,65m,75m,85m,95m},Enum.GetValues<MomentumClass>().Select(WorkerMomentumRules.StartingScore).ToArray());
        Assert.AreEqual(Start(95m,85m,3),WorkerMomentumLifecycleRules.ContinueEmployment(Start(95m,85m,3),Key));
        Assert.AreEqual(55m,WorkerMomentumLifecycleRules.Initialize(new(1,2)).STM);
        Assert.ThrowsExactly<ArgumentException>(()=>WorkerMomentumLifecycleRules.ContinueEmployment(state,new(1,2)));
    }
    [TestMethod]
    public void NetCapAndBothEightShowTrajectories()
    {
        Assert.AreEqual(new MomentumResolution(60m,55m),WorkerMomentumLifecycleRules.Advance(Start(),5m,Gap));
        Assert.AreEqual(new MomentumResolution(80m,58m),WorkerMomentumLifecycleRules.Advance(Start(),45m,Gap));
        Assert.AreEqual(new MomentumResolution(30m,52m),WorkerMomentumLifecycleRules.Advance(Start(),-45m,Gap));
        var up=Start();var down=Start(95m,95m);
        decimal[] upSTM={70,85,100,100,100,100,100,100},upLTM={57,60,64,68,72,75,78,81};
        decimal[] downSTM={80,65,50,35,20,5,0,0},downLTM={93,90,86,81,76,71,66,61};
        for(int i=0;i<8;i++)
        {
            var a=WorkerMomentumLifecycleRules.Advance(up,15m,Gap);var b=WorkerMomentumLifecycleRules.Advance(down,-15m,Gap);
            Assert.AreEqual(new MomentumResolution(upSTM[i],upLTM[i]),a);Assert.AreEqual(new MomentumResolution(downSTM[i],downLTM[i]),b);
            up=up with {STM=a.STM,LTM=a.LTM};down=down with {STM=b.STM,LTM=b.LTM};
        }
        Assert.AreEqual(95m,WorkerMomentumRules.AdvanceLongTerm(100m,95m,Gap));
        Assert.AreEqual(5m,WorkerMomentumRules.AdvanceLongTerm(0m,5m,Gap));
        Assert.ThrowsExactly<InvalidOperationException>(()=>WorkerMomentumRules.AdvanceLongTerm(60.5m,55m,Gap));
    }
    [TestMethod]
    public void OpponentResultsFinishAndFocusUseSeparatePoints()
    {
        decimal P(MomentumMatchResult result,WorldwidePerception opponent,FinishSelection? finish=null,IndividualFocus? focus=null)=>
            WorkerMomentumRules.ResultPoints(result,new[]{opponent},finish??Finish(),focus??new());
        Assert.AreEqual(10m,P(MomentumMatchResult.Victory,WorldwidePerception.MajorStar));
        Assert.AreEqual(-8m,P(MomentumMatchResult.Defeat,WorldwidePerception.Recognisable));
        Assert.AreEqual(4m,P(MomentumMatchResult.Victory,WorldwidePerception.Recognisable));
        Assert.AreEqual(-2m,P(MomentumMatchResult.Defeat,WorldwidePerception.MajorStar));
        Assert.AreEqual(6m,WorkerMomentumRules.ResultPoints(MomentumMatchResult.Victory,new[]{WorldwidePerception.Unknown,WorldwidePerception.MajorStar},Finish(),new()));
        Assert.AreEqual(7.50m,P(MomentumMatchResult.Victory,WorldwidePerception.MajorStar,Finish(FinishType.Tainted)));
        Assert.AreEqual(-2m,P(MomentumMatchResult.Defeat,WorldwidePerception.Recognisable,Finish(FinishType.Cheap)));
        Assert.AreEqual(-7.20m,P(MomentumMatchResult.Defeat,WorldwidePerception.Recognisable,Finish(exact:ExactFinish.FlashPinfall)));
        Assert.AreEqual(-3m,P(MomentumMatchResult.Defeat,WorldwidePerception.Recognisable,Finish(FinishType.Tainted),new(KeepStrong:true)));
        Assert.AreEqual(5m,P(MomentumMatchResult.Victory,WorldwidePerception.MajorStar,focus:new(Protect:true)));
        Assert.AreEqual(15m,P(MomentumMatchResult.Victory,WorldwidePerception.MajorStar,focus:new(Domination:true)));
        Assert.AreEqual(-16m,P(MomentumMatchResult.Defeat,WorldwidePerception.Recognisable,focus:new(Burial:true)));
        Assert.AreEqual(0m,P(MomentumMatchResult.Victory,WorldwidePerception.MajorStar,focus:new(Burial:true)));
        Assert.AreEqual(0m,WorkerMomentumRules.ResultPoints(MomentumMatchResult.Draw,Array.Empty<WorldwidePerception>(),new(ExactFinish.TimeLimitDraw,null,VictoryCondition.TimeLimit,null),new()));
    }
    [TestMethod]
    public void AnglePerformanceTitleAndStorylineValues()
    {
        Assert.AreEqual(15m,WorkerMomentumRules.Outcome(BookingOutcome.ExtremelyPositive));
        Assert.AreEqual(-15m,WorkerMomentumRules.Outcome(BookingOutcome.ExtremelyNegative));
        Assert.AreEqual(-5m,WorkerMomentumRules.Outcome(BookingOutcome.VeryNegative)+WorkerMomentumRules.Performance(95m));
        Assert.AreEqual(3m,WorkerMomentumRules.Performance(85m));
        Assert.AreEqual(5m,WorkerMomentumRules.Performance(96m));
        Assert.AreEqual(0m,WorkerMomentumRules.Performance(null));
        Assert.AreEqual(10m,WorkerMomentumRules.Championship(new(95m,MomentumTitleResult.Won)));
        Assert.AreEqual(5m,WorkerMomentumRules.Championship(new(95m,MomentumTitleResult.Defended)));
        Assert.AreEqual(-10m,WorkerMomentumRules.Championship(new(95m,MomentumTitleResult.Lost)));
        decimal S(int fan,ParticipantRole role)=>WorkerMomentumRules.StorylineAward(new(1,role,ParticipantStatus.Active,Date,fan,1,1),_=>throw new InvalidOperationException());
        Assert.AreEqual(7.50m,S(85,ParticipantRole.Major));Assert.AreEqual(2.50m,S(72,ParticipantRole.Supporting));Assert.AreEqual(1.25m,S(65,ParticipantRole.Minor));
        Assert.AreEqual(15m,S(96,ParticipantRole.Central));
        Assert.AreEqual(-3.75m,S(10,ParticipantRole.Minor));
        Assert.AreEqual(1.25m,WorkerMomentumRules.ReducedStaffPerformance(new[]{95m,95m}));
        Assert.AreEqual(-1.25m,WorkerMomentumRules.ReducedStaffPerformance(new[]{15m}));
    }
    [TestMethod]
    public void ShowAggregationAndDuplicateProcessing()
    {
        var result=Run(Start(),Participation(Activity(1,5m),Activity(2,-10m),Activity(3,10m,true)));
        Assert.AreEqual(Start(60m,55m),result.Workers.Single().State);
        Assert.AreEqual(Start(80m,58m),Run(Start(),Participation(Activity(1,15m,true),Activity(2,15m),Activity(3,15m))).Workers.Single().State);
        Assert.IsFalse(Run(result.Workers.Single().State,Participation(Activity(1,5m)),processed:new HashSet<(int,MomentumKey)>{(1,Key)}).Applied);
        Assert.ThrowsExactly<ArgumentException>(()=>Run(Start(),Participation(Activity(1,5m),Activity(1,5m))));
        Assert.IsFalse(Run(Start(),Participation(),PopularityShowType.House).Applied);
    }
    [TestMethod]
    public void GimmickResetBeforeTurnAndTraitModifiers()
    {
        Assert.AreEqual(Start(),WorkerMomentumLifecycleRules.Reboot(Start(15m,25m),GimmickClass.Legendary));
        Assert.AreEqual(Start(30m,40m),WorkerMomentumLifecycleRules.Reboot(Start(30m,40m),GimmickClass.VeryGood));
        Assert.AreEqual(Start(65m,75m),WorkerMomentumLifecycleRules.Reboot(Start(65m,75m),GimmickClass.Legendary));
        var reboot=new MomentumActivity(new(MomentumActivityKind.GimmickDebut,1),0m,true,GimmickClass.Great);
        var turn=new MomentumActivity(new(MomentumActivityKind.Turn,1),WorkerMomentumRules.Turn(GimmickClass.Legendary),true);
        var result=Run(Start(15m,25m),Participation(reboot,turn,Activity(2,10m,true))).Workers.Single();
        Assert.IsTrue(result.Rebooted);Assert.AreEqual(Start(80m,58m),result.State);
        Assert.AreEqual(11.50m,WorkerMomentumRules.PositiveTrait(10m,new(GimmickAdvantage.CrowdFavourite,null)));
        Assert.AreEqual(8.50m,WorkerMomentumRules.PositiveTrait(10m,new(null,GimmickDisadvantage.DifficultToSustain)));
        Assert.AreEqual(-10m,WorkerMomentumRules.PositiveTrait(-10m,new(GimmickAdvantage.CrowdFavourite,null)));
    }
    [TestMethod]
    public void ApathyAndAbsenceAndDevelopmentalContinuity()
    {
        Assert.AreEqual(0m,WorkerMomentumRules.ApathyPenalty(8,WorldwidePerception.MajorStar));
        Assert.AreEqual(-1m,WorkerMomentumRules.ApathyPenalty(9,WorldwidePerception.MajorStar));
        Assert.AreEqual(-2m,WorkerMomentumRules.ApathyPenalty(14,WorldwidePerception.MajorStar));
        Assert.AreEqual(-5m,WorkerMomentumRules.ApathyPenalty(24,WorldwidePerception.MajorStar));
        Assert.AreEqual(0m,WorkerMomentumRules.ApathyPenalty(100,WorldwidePerception.Unknown));
        var s=Start(55m,55m,7);
        Assert.AreEqual(8,Run(s,Participation(Activity(1,0m))).Workers.Single().State.ApathyCount);
        var ninth=Run(s with {ApathyCount=8},Participation(Activity(1,0m))).Workers.Single();
        Assert.AreEqual(9,ninth.State.ApathyCount);Assert.AreEqual(54m,ninth.State.STM);Assert.AreEqual(55m,ninth.State.LTM);
        Assert.AreEqual(7,Run(s,Participation(Activity(1,0m)),PopularityShowType.BTelevision).Workers.Single().State.ApathyCount);
        Assert.AreEqual(0,Run(s,Participation(Activity(1,5m,true)),PopularityShowType.BTelevision).Workers.Single().State.ApathyCount);
        var absent=Participation() with {ApprovedAbsence=true,Available=false,EligibleParticipant=false};
        Assert.AreEqual(s,Run(s,absent).Workers.Single().State);
        Assert.AreEqual(s,Run(s,Participation() with {ParentDevelopmentalAssignment=true}).Workers.Single().State);
        Assert.AreEqual(Start(),WorkerMomentumLifecycleRules.ReturnFromAbsenceOrCallUp(s));
    }
    [TestMethod]
    public void RehireNormalizesFormerLTMNotSTM()
    {
        var history=WorkerMomentumLifecycleRules.Depart(Start(15m,95m,10),Date);
        foreach(var (months,score) in new[]{(2,95m),(4,85m),(8,75m),(18,65m),(36,55m)})
            Assert.AreEqual(Start(score,score),WorkerMomentumLifecycleRules.Rehire(Key,history,Date.AddMonths(months)));
        var cold=WorkerMomentumLifecycleRules.Depart(Start(90m,15m),Date);
        Assert.AreEqual(Start(35m,35m),WorkerMomentumLifecycleRules.Rehire(Key,cold,Date.AddMonths(8)));
    }
    [TestMethod]
    public void PreShowSTMAndDisabledEffects()
    {
        foreach(var (stm,gain,loss) in new[]{(15m,.40m,1.35m),(35m,.75m,1.10m),(55m,1m,1m),(75m,1.20m,.80m),(95m,1.50m,.50m)})
        {
            Assert.AreEqual(gain,WorkerMomentumRules.ModifyPopularity(1m,stm));Assert.AreEqual(-loss,WorkerMomentumRules.ModifyPopularity(-1m,stm));
        }
        var snapshot=new MomentumSnapshot(1,new Dictionary<int,WorkerMomentumState>{{1,Start(95m,85m)}},true);
        Assert.AreEqual(.15m,snapshot.Crowd(1));Assert.AreEqual(1.50m,snapshot.Popularity(1,1m));
        var disabled=snapshot with {Enabled=false};
        Assert.AreEqual(0m,disabled.Crowd(1));Assert.AreEqual(-1m,disabled.Popularity(1,-1m));
        Assert.AreEqual(0m,MatchRatingRules.MomentumModifier(95m,false));
    }
    [TestMethod]
    public void FinalBossSameCompanyAndPermanentProtection()
    {
        Assert.AreEqual(6.50m,MomentumResultRules.FinalBossBonus(13m,true));
        Assert.AreEqual(0m,MomentumResultRules.FinalBossBonus(-13m,true));
        var state=Start(95m,95m);
        var history=Enumerable.Range(1,20).Select(i=>new FinalBossSinglesResult(i,1,1,Date.AddDays(-i),
            MomentumMatchResult.Victory,Finish(),true)).ToArray();
        bool Eligible(WorkerMomentumState s,WorldwidePerception p,IEnumerable<FinalBossSinglesResult> rows)=>
            FinalBossRules.Eligible(s,p,Date,rows,_=>true,x=>x.Count,true);
        Assert.IsTrue(Eligible(state,WorldwidePerception.MajorStar,history));
        Assert.IsFalse(Eligible(Start(95m,85m),WorldwidePerception.MajorStar,history));
        Assert.IsFalse(Eligible(state,WorldwidePerception.Star,history));
        Assert.IsFalse(Eligible(state,WorldwidePerception.MajorStar,history.Take(19)));
        Assert.IsFalse(Eligible(state,WorldwidePerception.MajorStar,history.Select(x=>x with {CompanyUID=2})));
        var losses=Enumerable.Range(21,3).Select(i=>new FinalBossSinglesResult(i,1,1,Date.AddDays(-i),MomentumMatchResult.Defeat,Finish(),true)).ToArray();
        var assignment=new AttributeAssignment(1,1,440,false,false);
        Assert.IsTrue(FinalBossRules.RemovalEligible(assignment,Key,Date,losses));
        Assert.IsFalse(FinalBossRules.RemovalEligible(assignment with {Permanent=true},Key,Date,losses));
        Assert.IsFalse(FinalBossRules.RemovalEligible(assignment,Key,Date,losses.Take(1)));
    }
}
