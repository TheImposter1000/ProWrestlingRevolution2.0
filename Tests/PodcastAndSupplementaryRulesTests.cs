using Microsoft.VisualStudio.TestTools.UnitTesting;
using PWR.Booking;
using PWR.Gameplay.ChildCompanies;
using PWR.Gameplay.Podcasts;

namespace PWR.Tests;
[TestClass]
public sealed class PodcastAndSupplementaryRulesTests
{
    private static readonly DateOnly Date=new(2026,12,8);
    private static Podcast Pod(bool independent=false)=>new(1,"Podcast",null,null,PodcastType.Interviews,PodcastFormat.AudioOnly,
        independent?null:1,independent?10:null,Date.AddYears(-6),null,PodcastFrequency.Weekly,Date,null,null,true);
    private static PodcastHost Host()=>new(1,1,10,Date.AddYears(-6),null);
    private static Dictionary<int,decimal> Pop(decimal p)=>Enumerable.Range(1,72).ToDictionary(id=>id,_=>p);
    private static HashSet<int> World()=>Enumerable.Range(1,72).ToHashSet();
    private static ProgrammeWorker Worker(int id,bool contracted=true)=>new(id,"Worker "+id,Pop(59.9m),true,true,contracted,contracted?0m:100m);
    [TestMethod]
    public void CreationUpgradeAndValuationUseApprovedRules()
    {
        var proposed=Pod() with {EstablishmentDate=Date};
        var hosts=new[]{Host() with {AssignmentStartDate=Date}};
        var created=PodcastOwnershipRules.Create(proposed,CompanySize.Local,25000m,hosts,new HashSet<int>(),(_,_)=>true);
        Assert.AreEqual(20000m,created.FundsAfter);
        Assert.IsFalse(PodcastOwnershipRules.CanCreate(CompanySize.Local,PodcastFormat.AudioAndVideo));
        var upgrade=PodcastOwnershipRules.Upgrade(created.Podcast,1,CompanySize.Regional,Date,20000m);
        Assert.AreEqual(PodcastFormat.AudioAndVideo,upgrade.Podcast.Format);
        Assert.AreEqual(0m,upgrade.FundsAfter);
        Assert.AreEqual(10_000_000m,PodcastOwnershipRules.AcquisitionValue(Pod(true),Date,new[]{Host()},_=>Pop(85m)));
        Assert.AreEqual(20_000m,PodcastOwnershipRules.RevenueBasedPay(100_000m,20));
    }
    [TestMethod]
    public void DistributionIsExclusiveAndAcquisitionRequiresHostAgreement()
    {
        var p=Pod(true);var empty=Array.Empty<PodcastAgreement>();
        var a=PodcastOwnershipRules.SignDistribution(1,p,1,CompanySize.Regional,Date,Date,12,5000m,true,empty);
        Assert.AreEqual((int?)1,PodcastOwnershipRules.RevenueCompany(p,Date,new[]{a}));
        Assert.ThrowsExactly<InvalidOperationException>(()=>PodcastOwnershipRules.SignDistribution(2,p,2,CompanySize.Regional,
            Date,Date,12,5000m,true,new[]{a}));
        var offers=new[]{new PodcastHostContractOffer(10,100,false,Date.AddYears(2),20,true)};
        Assert.ThrowsExactly<InvalidOperationException>(()=>PodcastOwnershipRules.Acquire(2,p,1,CompanySize.National,Date,
            100m,100m,true,new[]{Host()},new[]{a},offers,_=>true,()=>1));
        Assert.ThrowsExactly<InvalidOperationException>(()=>PodcastOwnershipRules.Acquire(2,p,1,CompanySize.National,Date,
            100m,100m,true,new[]{Host()},empty,Array.Empty<PodcastHostContractOffer>(),_=>true,()=>1));
        var acquired=PodcastOwnershipRules.Acquire(2,p,1,CompanySize.National,Date,100m,100m,true,
            new[]{Host()},empty,offers,_=>true,()=>1);
        Assert.AreEqual(p with {OwnerCompanyUID=1,OwnerWorkerUID=null},acquired.Podcast);
        Assert.AreEqual(0m,acquired.FundsAfter);
        Assert.IsTrue(acquired.Employment.Single().AddPersonalityRole);
    }
    [TestMethod]
    public void EpisodeAutomaticallyAdvancesScheduleAndCannotReleaseTwice()
    {
        var p=Pod();var assignments=new[]{Host()};
        var plan=PodcastEpisodeRules.Plan(1,p,Date,PodcastEpisodeContext.StandardEpisode,null,false,new[]{10},new[]{20},
            assignments,(_,_)=>true,_=>true,_=>true,Array.Empty<PodcastEpisodePlan>());
        var workers=new Dictionary<int,ProgrammeWorker>{{10,Worker(10)},{20,Worker(20,false)}};
        int next=0;
        PodcastEpisodeResult Release(IEnumerable<PodcastEpisode> history)=>PodcastEpisodeRules.Release(p,plan,Date,history,
            assignments,workers,World(),Array.Empty<PodcastAgreement>(),new[]{new VerifiedDiscussionTopic(1,"They discussed a previous match.")},
            _=>new[]{1},_=>ProgrammeReception.Good,(_,_,_)=>2000m,(_,_)=>.2m,(_,_)=>HostFeedbackClass.Positive,()=>++next,()=>++next);
        var result=Release(Array.Empty<PodcastEpisode>());
        Assert.AreEqual((DateOnly?)Date.AddDays(7),result.Podcast.NextReleaseDate);
        Assert.AreEqual(250m,result.Episode.ProductionCost);
        Assert.AreEqual(100m,result.Episode.GuestAppearanceExpenses);
        Assert.AreEqual(1,result.Feedback.Count);
        Assert.IsTrue(result.PrivateEmailBody.Contains("Well Known to Star"));
        Assert.ThrowsExactly<InvalidOperationException>(()=>Release(new[]{result.Episode}));
    }
    [TestMethod]
    public void EventWorkflowSkipsUnavailableSectionsAndHypeIsOccurrenceSpecific()
    {
        var show=AdvanceBookingRules.CreateOccurrence(1,1,1,Date,1,true,true);
        CollectionAssert.AreEqual(new[]{PreShowSection.SelectVenueOrLocation,PreShowSection.ChooseBroadcasters,
            PreShowSection.PreShowIncidents,PreShowSection.CountdownShow,PreShowSection.BookingTeamMeeting,
            PreShowSection.LockerRoomIncidents,PreShowSection.AddressLockerRoom},
            EventSupplementaryProgrammeRules.PreShowSections(show,false).ToArray());
        var panel=EventSupplementaryProgrammeRules.SelectPanel(show,Date,new[]{10},(_,_)=>true,_=>true);
        var workers=new Dictionary<int,ProgrammeWorker>{{10,Worker(10)},{20,Worker(20,false)}};
        int next=0;
        var first=EventSupplementaryProgrammeRules.Process(1,show,EventSupplementaryType.CountdownShow,Date,panel,new[]{20},
            workers,World(),Array.Empty<EventSupplementaryProgramme>(),Array.Empty<EventSupplementaryParticipant>(),
            Array.Empty<VerifiedDiscussionTopic>(),_=>Array.Empty<int>(),_=>ProgrammeReception.Good,(_,_)=>.1m,
            (_,_)=>2m,(_,_)=>throw new InvalidOperationException(),()=>++next);
        Assert.AreEqual(2m,EventSupplementaryProgrammeRules.EventHype(show,new[]{first.Programme}));
        Assert.AreEqual(0m,EventSupplementaryProgrammeRules.EventHype(show with {ScheduleUID=2},new[]{first.Programme}));
        var completed=show with {Status=ScheduledShowStatus.Completed};
        Assert.AreEqual(0m,EventSupplementaryProgrammeRules.EventHype(completed,new[]{first.Programme}));
        var post=EventSupplementaryProgrammeRules.Process(2,completed,EventSupplementaryType.EventPostShow,Date,panel,
            Array.Empty<int>(),workers,World(),new[]{first.Programme},first.Participants,Array.Empty<VerifiedDiscussionTopic>(),
            _=>Array.Empty<int>(),_=>ProgrammeReception.Good,(_,_)=>.1m,(_,_)=>throw new InvalidOperationException(),
            (_,_)=> (.1m,new[]{3}),()=>++next);
        Assert.AreEqual(0m,post.Programme.HypeModifier);
        Assert.AreEqual(.1m,post.FanLoyaltyChange);
        Assert.AreEqual(10,post.Participants.Single().WorkerUID);
    }
    [TestMethod]
    public void PayrollAndDistributionUseExistingMonthlyCheckpoints()
    {
        var c=new PodcastContractCompensation(1,100,1,20,Date.AddMonths(-1),Date.AddYears(1));
        var month=new DateOnly(Date.Year,Date.Month,1);
        var pay=PodcastEpisodeRules.Payroll(c,month,true,100000m,Array.Empty<PodcastPayrollAmount>())!;
        Assert.AreEqual(20000m,pay.BasePay);
        Assert.IsNull(PodcastEpisodeRules.Payroll(c,month,true,100000m,new[]{pay}));
    }
}
