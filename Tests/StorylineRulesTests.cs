using Microsoft.VisualStudio.TestTools.UnitTesting;
using PWR.Gameplay.Storylines;

namespace PWR.Tests;

[TestClass]
public sealed class StorylineRulesTests
{
    private static readonly DateOnly Date=new(2026,12,7);
    private static Storyline Draft(int id=1)=>StorylineLifecycleRules.CreateDraft(id,1,"Career","Private narrative",
        StorylineType.CareerDevelopment,Date,new[]{(10,ParticipantRole.Central),(20,ParticipantRole.Major)});
    private static StorylineAssociation Link(Storyline story,DevelopmentType type=DevelopmentType.ContinueStoryline,
        StorylineStage? target=null,bool resolution=false)=>new(story.UID,type,target,true,true,resolution,"Public development");
    private static CompletedStorylineSegment Segment(int id,bool performed=true,SegmentKind kind=SegmentKind.Match)=>
        new(new(kind,id),1,Date,80,performed,new Dictionary<int,decimal>{{10,85m},{20,70m}});
    private static decimal Average(Storyline s,IReadOnlyList<HeatSample> samples)=>samples.Average(x=>(decimal)x.Heat);
    private static StorylineSegmentResult Apply(Storyline story,StorylineAssociation a,CompletedStorylineSegment segment)=>
        StorylineSegmentRules.ApplyCompletedSegment(story,a,segment,(_,_,_)=>65,Average,(_,p)=>(int)p,_=>StorylineImportance.Standard);
    private static Storyline Advance(Storyline story,int id,StorylineStage stage)=>
        Apply(story,Link(story,DevelopmentType.AdvanceProgression,stage),Segment(id)).Storyline;
    private static Storyline Climax()
    {
        var story=Apply(Draft(),Link(Draft()),Segment(1)).Storyline;
        story=Advance(story,2,StorylineStage.Development);
        return Advance(story,3,StorylineStage.Escalation);
    }

    [TestMethod]
    public void DraftAndPrivatePlansDoNotGenerateHeat()
    {
        var story=Draft();
        Assert.IsNull(story.Heat);
        Assert.IsFalse(StorylineSegmentRules.CanReceiveRatingModifier(story,true));
        Assert.IsNull(StorylinePlanningRules.PublicView(story,"Public"));
        var plan=StorylinePlanningRules.CreatePlan(1,story,"Victory","Secret",Date,12,new[]{10});
        Assert.AreEqual(PlanStatus.Planned,plan.Status);
        Assert.IsNull(story.Heat);
        Assert.IsFalse(Apply(story,Link(story),Segment(1,false)).Applied);
        Assert.IsFalse(Apply(story,Link(story) with {Qualifying=false},Segment(1)).Applied);
        var intro=Apply(story,Link(story) with {PlanUID=1},Segment(1));
        Assert.AreEqual(StorylineStatus.Active,intro.Storyline.Status);
        Assert.AreEqual(65,intro.Storyline.Heat!.Starting);
        Assert.AreEqual(PlanStatus.Completed,StorylinePlanningRules.CompletePlan(plan,intro,Link(story) with {PlanUID=1}).Status);
    }

    [TestMethod]
    public void FiveStagesSinglePayoffAndResolution()
    {
        var story=Climax();
        Assert.AreEqual(StorylineStage.Escalation,story.Stage);
        Assert.ThrowsExactly<InvalidOperationException>(()=>Advance(story,4,StorylineStage.Resolution));
        Assert.ThrowsExactly<InvalidOperationException>(()=>Advance(story,4,StorylineStage.Development));
        var a=Link(story,DevelopmentType.StorylinePayoff,StorylineStage.Climax);
        Assert.IsTrue(StorylineSegmentRules.EligibleMatchPayoffBonus(story,a,SegmentKind.Match));
        Assert.AreEqual(2m,StorylineSegmentRules.MatchPayoffBonus(story,a,SegmentKind.Match,_=>2m));
        var payoff=Apply(story,a,Segment(4)).Storyline;
        Assert.AreEqual(StorylineStage.Climax,payoff.Stage);
        Assert.AreEqual(4,payoff.Payoff!.Segment.HistoryUID);
        Assert.IsFalse(StorylineSegmentRules.EligibleMatchPayoffBonus(payoff,a,SegmentKind.Match));
        Assert.IsFalse(Apply(payoff,a,Segment(4)).Applied);
        Assert.IsFalse(StorylineLifecycleRules.CanConclude(payoff,StorylineStatus.Completed));
        var resolved=Apply(payoff,Link(payoff,DevelopmentType.AdvanceProgression,StorylineStage.Resolution,true),Segment(5)).Storyline;
        Assert.IsTrue(StorylineLifecycleRules.CanConclude(resolved,StorylineStatus.Completed));
        Assert.IsFalse(StorylineLifecycleRules.CanConclude(resolved,StorylineStatus.Transitioned));
        var completed=StorylineLifecycleRules.Conclude(resolved,StorylineStatus.Completed,Date,false,(_,_)=>1m,_=>2m);
        Assert.AreEqual(StorylineStatus.Completed,completed.Storyline.Status);
        Assert.AreEqual(2,completed.Awards.Count);
        Assert.IsFalse(StorylineLifecycleRules.CanConclude(completed.Storyline,StorylineStatus.Completed));
        Assert.AreEqual(5,completed.Storyline.Developments.Count);
    }

    [TestMethod]
    public void TemporaryAbsenceAndHoldPreserveProgressAndFanSuccess()
    {
        var story=Climax();
        var before=story.Participants.Single(p=>p.WorkerUID==20);
        var absent=StorylineLifecycleRules.TemporarilyDepart(story,20,Date);
        Assert.IsFalse(absent.Participants.Single(p=>p.WorkerUID==20).FinalMomentumProcessed);
        var held=StorylineLifecycleRules.SetHold(absent,Date);
        Assert.IsFalse(StorylinePlanningRules.SatisfiesActiveRequirement(held,1));
        var resumed=StorylineLifecycleRules.Resume(held,Date);
        var returned=StorylineLifecycleRules.Return(resumed,20,Date);
        Assert.AreEqual(before.FanSuccess,returned.Participants.Single(p=>p.WorkerUID==20).FanSuccess);
        Assert.AreEqual(story.Stage,returned.Stage);
        Assert.AreEqual(story.Heat,returned.Heat);
        var departure=StorylineLifecycleRules.PermanentlyDepart(returned,20,Date,null,_=>1m,(_,_)=>60,Average);
        Assert.AreEqual(1m,departure.Award!.Adjustment);
        Assert.AreEqual(60,departure.Storyline.Heat!.Current);
        Assert.IsNull(StorylineLifecycleRules.PermanentlyDepart(departure.Storyline,20,Date,null,_=>99m,(_,_)=>0,Average).Award);
        var final=StorylineLifecycleRules.Conclude(departure.Storyline,StorylineStatus.Abandoned,Date,false,(_,_)=>-1m,_=>1m);
        Assert.AreEqual(1,final.Awards.Count);
        Assert.AreEqual(-1m,final.FanLoyaltyAdjustment);
    }

    [TestMethod]
    public void MultipleAssociationsRemainIndependentAndRewardsAreDeduplicated()
    {
        var a=Draft();var b=Draft(2);var segment=Segment(1);
        var first=Apply(a,Link(a),segment).Storyline;
        var second=Apply(b,Link(b),segment).Storyline;
        Assert.AreEqual(1,first.Developments.Count);
        Assert.AreEqual(1,second.Developments.Count);
        Assert.IsFalse(Apply(first,Link(first),segment).Applied);
        Assert.AreEqual(1L,first.Participants[0].FanSuccessSamples);
        Assert.AreEqual(FanSuccessClass.Excellent,StorylineSegmentRules.ClassifyFanSuccess(85));
        Assert.AreEqual(1,StorylineSegmentRules.OrdinarySegmentRewardWorkers(segment,new HashSet<int>{10}).Count);
        var recognized=StorylineSegmentRules.RecognizeAssociations(new[]{a,b},1,new HashSet<int>{10},
            new HashSet<int>{2},new HashSet<int>{1},_=>true);
        Assert.AreEqual(2,recognized.Single());
    }

    [TestMethod]
    public void ConnectionIsPrivateUntilIntroductionAndStartingStoriesArePreserved()
    {
        var story=Climax();
        var payoff=Apply(story,Link(story,DevelopmentType.StorylinePayoff,StorylineStage.Climax),Segment(4)).Storyline;
        var resolved=Apply(payoff,Link(payoff,DevelopmentType.AdvanceProgression,StorylineStage.Resolution,true),Segment(5)).Storyline;
        var final=StorylineLifecycleRules.Conclude(resolved,StorylineStatus.Transitioned,Date,true,(_,_)=>1m,_=>0m).Storyline;
        var next=Draft(2);
        var connection=StorylinePlanningRules.Connect(final,next,ContinuityType.DirectContinuation,Date,Array.Empty<StorylineConnection>());
        Assert.AreEqual(49,connection.InheritedHeat);
        Assert.IsNull(next.Heat);
        Assert.AreEqual(1,StorylinePlanningRules.IntroductionConnections(next,new[]{connection}).Count);
        var imported=StorylineLifecycleRules.PreserveStartingStoryline(story);
        Assert.AreEqual(StorylineStage.Escalation,imported.Stage);
        Assert.AreEqual(story.Heat!.Current,imported.Heat!.Current);
        Assert.AreEqual(story.Participants[0].FanSuccess,imported.Participants[0].FanSuccess);
    }

    [TestMethod]
    public void ProductAndOffscreenWriteOff()
    {
        var story=Climax();
        var assessment=StorylinePlanningRules.AssessProduct(1,new[]{story,Draft(2)},new(2,60),_=>true);
        Assert.IsFalse(assessment.Met);
        var a=Link(story,DevelopmentType.StorylineWriteOff) with {AffectedWorkerUIDs=new[]{20}};
        var segment=Segment(4,true,SegmentKind.Angle) with {IndividualPerformances=new Dictionary<int,decimal>{{10,80m}}};
        story=Apply(story,a,segment).Storyline;
        var departure=StorylineLifecycleRules.PermanentlyDepart(story,20,Date,segment.Reference,_=>0m,
            (_,_)=>throw new InvalidOperationException(),Average);
        Assert.IsTrue(departure.Storyline.Participants.Single(p=>p.WorkerUID==20).DepartureExplained);
    }
    [TestMethod]
    public void StorylineNarrativePlanAndDevelopmentDescriptionUseSharedLimit()
    {
        var text=new string('a',5000);
        var story=StorylineLifecycleRules.CreateDraft(1,1,"Story",text,StorylineType.CareerDevelopment,Date,new[]{(10,ParticipantRole.Central)});
        Assert.AreEqual(text,story.Description);
        Assert.ThrowsExactly<ArgumentException>(()=>StorylineLifecycleRules.CreateDraft(2,1,"Story",text+"!",StorylineType.CareerDevelopment,Date,new[]{(10,ParticipantRole.Central)}));
        var plan=StorylinePlanningRules.CreatePlan(1,story,"Plan",text,Date,null,new[]{10});
        Assert.AreEqual(text,plan.Description);
        Assert.ThrowsExactly<ArgumentException>(()=>StorylinePlanningRules.CreatePlan(2,story,"Plan",text+"!",Date,null,new[]{10}));
        Assert.ThrowsExactly<ArgumentException>(()=>StorylinePlanningRules.EditPlan(plan,"Plan",text+"!",Date,null,new[]{10}));
        Assert.AreEqual(text,Apply(story,Link(story) with {Description=text},Segment(1)).Development!.Description);
        Assert.ThrowsExactly<ArgumentException>(()=>Apply(story,Link(story) with {Description=text+"!"},Segment(1)));
    }
}
