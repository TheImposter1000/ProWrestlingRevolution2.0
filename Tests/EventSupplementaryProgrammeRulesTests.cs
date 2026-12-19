using Microsoft.VisualStudio.TestTools.UnitTesting;
using PWR.Booking;
using PWR.Gameplay.Ratings;

namespace PWR.Tests;
[TestClass]
public sealed class EventSupplementaryProgrammeRulesTests
{
    private static readonly DateOnly Date=new(2026,12,13);
    private static ScheduledShow Show()=>AdvanceBookingRules.CreateOccurrence(1,1,1,Date,1,true,true);
    private static SupplementaryPresenter Presenter(int uid,decimal score=85m)=>new(uid,"Presenter "+uid,true,true,
        score,score,score,score,score,55m,0m);
    private static SupplementaryMatch Match(int uid=1,decimal popularity=85m,decimal? heat=null)=>new(uid,1,true,true,"the advertised match",
        new[]{20,21},new[]{popularity,popularity},popularity,heat.HasValue?new[]{new SupplementaryStoryline(uid,heat.Value)}:Array.Empty<SupplementaryStoryline>());
    private static SupplementaryBooking Booking(EventSupplementaryType type=EventSupplementaryType.CountdownShow,int minutes=15)=>
        new(1,type,minutes,10,new[]{11},new[]{1});
    private static SupplementaryPolicies Policy()=>new((_,_,score)=>score,(_,_,_)=>throw new InvalidOperationException("Repeated storyline policy pending."),_=>true,(_,_)=>true);
    private static Dictionary<int,SupplementaryPresenter> Presenters(decimal score=85m)=>new(){{10,Presenter(10,score)},{11,Presenter(11,score)}};
    private static ShowRatingResult CompletedRating()=>new(1,1,1,new[]{1},85m,null,null,new(.5m,.5m),85m,100m,
        Array.Empty<ProductAimRequirement>(),0,Array.Empty<RatingModifier>(),85m,85,Array.Empty<string>());
    private static EventSupplementaryResult Run(SupplementaryBooking? booking=null,decimal score=85m,SupplementaryMatch[]? matches=null,
        IReadOnlySet<SupplementaryCompletionKey>? processed=null)
    {
        booking??=Booking();bool post=booking.Type==EventSupplementaryType.EventPostShow;
        return EventSupplementaryProgrammeRules.Process(post?Show() with {Status=ScheduledShowStatus.Completed}:Show(),
            SupplementaryShowKind.Event,Date,booking,Presenters(score),matches??new[]{Match(heat:95m)},new HashSet<int>{20,21,22},
            post?CompletedRating():null,processed??new HashSet<SupplementaryCompletionKey>(),Policy());
    }
    [TestMethod]
    public void EligibilityAndTeamSizeAreValidated()
    {
        foreach(var kind in Enum.GetValues<SupplementaryShowKind>())
            Assert.AreEqual(kind is SupplementaryShowKind.Event or SupplementaryShowKind.TVSpecial,EventSupplementaryProgrammeRules.Eligible(kind));
        var weekly=EventSupplementaryProgrammeRules.Snapshot(Show(),new(true,true),SupplementaryShowKind.WeeklyTelevision);
        Assert.IsFalse(weekly.HasCountdownShow);Assert.IsFalse(weekly.HasPostShow);
        Assert.ThrowsExactly<InvalidOperationException>(()=>Run(Booking() with {PanelistUIDs=Array.Empty<int>()}));
        Assert.ThrowsExactly<InvalidOperationException>(()=>Run(Booking() with {PanelistUIDs=new[]{11,12,13,14}}));
        Assert.ThrowsExactly<InvalidOperationException>(()=>Run(Booking() with {PanelistUIDs=new[]{10}}));
        Assert.ThrowsExactly<InvalidOperationException>(()=>Run(matches:new[]{Match() with {ScheduleUID=2}}));
        Assert.ThrowsExactly<InvalidOperationException>(()=>Run(matches:new[]{Match() with {Prebooked=false}}));
        Assert.ThrowsExactly<InvalidOperationException>(()=>Run(Booking(EventSupplementaryType.EventPostShow),matches:new[]{Match() with {Completed=false}}));
    }
    [TestMethod]
    public void PresenterAndDiscussionWeightsAreIndependent()
    {
        var p=Presenter(10) with {Microphone=100m,Charisma=80m,StarQuality=60m,Acting=40m};
        Assert.AreEqual(80m,EventSupplementaryProgrammeRules.PresenterPerformance(p,true));
        Assert.AreEqual(76m,EventSupplementaryProgrammeRules.PresenterPerformance(p,false));
        Assert.AreEqual(89.5m,EventSupplementaryProgrammeRules.DiscussionRating(85m,90m,95m));
        Assert.AreEqual(79m,EventSupplementaryProgrammeRules.DiscussionRating(85m,90m,60m));
        Assert.AreEqual(85m,EventSupplementaryProgrammeRules.BaseDiscussion(EventSupplementaryType.CountdownShow,Match()));
        Assert.AreEqual(85m,EventSupplementaryProgrammeRules.BaseDiscussion(EventSupplementaryType.EventPostShow,Match()));
        var panel=new[]{new SupplementaryPresenterRating(10,90m,40m,0m,0m),new SupplementaryPresenterRating(11,60m,100m,0m,0m),
            new SupplementaryPresenterRating(12,80m,60m,0m,0m)};
        Assert.AreEqual(80m,EventSupplementaryProgrammeRules.PanelPerformance(panel,10));
        Assert.AreEqual(85m,AngleRatingRules.PrincipalWeighted(panel.Select(x=>x.Crowd).ToArray(),false));
    }
    [TestMethod]
    public void CoverageAndIndividualDiscussionAreCalculatedSeparately()
    {
        Assert.AreEqual(.20m,EventSupplementaryProgrammeRules.CoveragePenalty(60,2));
        Assert.AreEqual(.40m,EventSupplementaryProgrammeRules.CoveragePenalty(120,1));
        Assert.AreEqual(0m,EventSupplementaryProgrammeRules.CoveragePenalty(15,2));
        var result=Run(Booking(minutes:60) with {MatchUIDs=new[]{1,2}},matches:new[]{Match(1,95m),Match(2,60m)});
        Assert.AreEqual(2,result.Discussions.Count);
        Assert.IsTrue(result.Discussions[0].Rating>result.Discussions[1].Rating);
        Assert.AreEqual(result.Discussions.Average(x=>x.Rating)*.80m,result.ProgrammeRating);
        Assert.AreEqual(2,result.Consequences.PresenterPopularity.Count);
    }
    [TestMethod]
    public void CountdownHypeAndStorylineHeatMayHaveOppositeSigns()
    {
        var result=Run();
        Assert.AreEqual(.06m,result.Consequences.MatchHype.Single().Fraction);
        Assert.AreEqual(-2m,result.Consequences.StorylineChanges[1]);
        Assert.AreEqual(15m,result.Consequences.StartingCrowdHeatChange);
        Assert.AreEqual(65m,EventSupplementaryProgrammeRules.ApplyStartingHeat(50m,true,result.Consequences,Show()));
        Assert.AreEqual(50m,EventSupplementaryProgrammeRules.ApplyStartingHeat(90m,false,result.Consequences,Show()));
        Assert.IsTrue(result.Consequences.WorkerMorale.Values.All(x=>x==3m));
        Assert.AreEqual(3,result.Consequences.WorkerMorale.Count);
        Assert.IsTrue(result.Consequences.PresenterPopularity.Values.All(x=>x==.15m));
        var poor=Run(score:5m,matches:new[]{Match(popularity:5m)});
        Assert.AreEqual(-.10m,poor.Consequences.MatchHype.Single().Fraction);
        Assert.AreEqual(-25m,poor.Consequences.StartingCrowdHeatChange);
        Assert.IsTrue(poor.Consequences.WorkerMorale.Values.All(x=>x==-5m));
        Assert.IsTrue(poor.Consequences.PresenterPopularity.Values.All(x=>x==0m));
        Assert.AreEqual(0m,EventSupplementaryProgrammeRules.StorylineChange(50m,50m));
        Assert.AreEqual(2m,EventSupplementaryProgrammeRules.StorylineChange(51m,50m));
        Assert.AreEqual(-10m,EventSupplementaryProgrammeRules.StorylineChange(9m,50m));
    }
    [TestMethod]
    public void HypeIsScopedToMatchOccurrenceAndConsumption()
    {
        var effects=Run().Consequences.MatchHype;
        Assert.AreEqual(.06m,EventSupplementaryProgrammeRules.MatchCrowdHype(Show(),1,effects,new HashSet<int>()));
        Assert.AreEqual(0m,EventSupplementaryProgrammeRules.MatchCrowdHype(Show(),2,effects,new HashSet<int>()));
        Assert.AreEqual(0m,EventSupplementaryProgrammeRules.MatchCrowdHype(Show(),1,effects,new HashSet<int>{1}));
        Assert.AreEqual(0m,EventSupplementaryProgrammeRules.MatchCrowdHype(Show() with {ScheduleUID=2},1,effects,new HashSet<int>()));
        Assert.AreEqual(0m,EventSupplementaryProgrammeRules.MatchCrowdHype(Show() with {Status=ScheduledShowStatus.Completed},1,effects,new HashSet<int>()));
    }
    [TestMethod]
    public void PostShowHasSignedLoyaltyButCannotModifyShowRatings()
    {
        var positive=Run(Booking(EventSupplementaryType.EventPostShow));
        Assert.AreEqual(.30m,positive.Consequences.FanLoyaltyChange);
        Assert.AreEqual(0m,positive.Consequences.StartingCrowdHeatChange);
        Assert.AreEqual(0,positive.Consequences.MatchHype.Count);
        Assert.AreEqual(0,positive.Consequences.WorkerMorale.Count);
        Assert.AreEqual(-.50m,Run(Booking(EventSupplementaryType.EventPostShow),5m,new[]{Match(popularity:5m)}).Consequences.FanLoyaltyChange);
        Assert.IsFalse(positive.Notifications.Any(n=>n.Category is SupplementaryNoticeCategory.WorkerReaction or SupplementaryNoticeCategory.LockerRoomAndCrowd));
        Assert.AreEqual(SupplementaryNoticeCategory.OverallPerformance,positive.Notifications.Last().Category);
        Assert.AreEqual(SupplementaryNoticeCategory.OverallPerformance,Run().Notifications.Last().Category);
        Assert.ThrowsExactly<InvalidOperationException>(()=>Run(processed:new HashSet<SupplementaryCompletionKey>{new(1,EventSupplementaryType.CountdownShow)}));
        Assert.IsTrue(positive.Notifications.All(n=>!n.Message.Contains("Programme Rating")));
    }
}
