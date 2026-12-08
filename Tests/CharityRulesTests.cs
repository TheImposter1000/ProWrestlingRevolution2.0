using Microsoft.VisualStudio.TestTools.UnitTesting;
using PWR.Booking;
using PWR.Gameplay.Charity;
using PWR.Gameplay.ChildCompanies;

namespace PWR.Tests;
[TestClass]
public sealed class CharityRulesTests
{
    private static readonly DateOnly Date=new(2026,12,7);
    private static IReadOnlyList<CharityCauseDefinition> Causes=>CharityRules.InitialCauses;
    private static CharityHistoryEntry[] Empty()=>Array.Empty<CharityHistoryEntry>();
    private static CharityResult Direct(int uid,int company,DateOnly date,IEnumerable<CharityHistoryEntry> history)=>
        CharityRules.Donate(uid,company,CompanySize.Local,100m,1000m,date,5,Causes,history,
            new[]{10,10,11},_=>new CharityCompanyEffects(1m,0m,0m),
            (_,worker)=>new CharityWorkerReaction(worker,worker==10?2m:0m,0m,worker==10));
    private static ScheduledShow Event(int uid,DateOnly date,decimal tickets)=>
        CharityRules.DesignateEvent(AdvanceBookingRules.CreateOccurrence(uid,1,5,date,1),date,5,true,Causes)
            with {Status=ScheduledShowStatus.Completed,TicketRevenue=tickets};

    [TestMethod]
    public void CausesPreserveCodesAndAllowExtensions()
    {
        Assert.AreEqual(15,Causes.Count);
        CollectionAssert.AreEqual(Enumerable.Range(0,15).Select(i=>(byte)i).ToArray(),Causes.Select(c=>c.Code).ToArray());
        Assert.AreEqual(CharityBenefit.Prestige|CharityBenefit.WorkerMorale,CharityRules.ResolveCause(5,Causes).PotentialBenefits);
        var extended=Causes.Append(new CharityCauseDefinition(15,"Future Cause",CharityBenefit.None));
        Assert.AreEqual("Future Cause",CharityRules.ResolveCause(15,extended).Name);
    }

    [TestMethod]
    public void DirectDonationCooldownIsCompanySpecificAndInclusiveAtNinetyDays()
    {
        var first=Direct(1,1,Date,Empty());
        var history=new[]{first.Entry};
        Assert.AreEqual(900m,first.FundsAfter);
        Assert.AreEqual((DateOnly?)Date,CharityRules.LastDirectDonation(1,history));
        Assert.AreEqual((DateOnly?)Date.AddDays(90),CharityRules.NextDirectDonation(1,history));
        Assert.IsFalse(CharityRules.CanDonate(1,100m,1000m,Date.AddDays(89),history));
        Assert.IsTrue(CharityRules.CanDonate(1,100m,100m,Date.AddDays(90),history));
        Assert.IsTrue(CharityRules.CanDonate(2,100m,100m,Date,history));
        Assert.IsFalse(CharityRules.CanDonate(2,101m,100m,Date,history));
        Assert.IsFalse(CharityRules.CanDonate(2,0m,100m,Date,history));
        Assert.ThrowsExactly<InvalidOperationException>(()=>Direct(1,1,Date.AddDays(90),history));
        Assert.AreEqual(1,first.WorkerReactions.Count);
        Assert.AreEqual(10,first.WorkerReactions.Single().WorkerUID);
    }

    [TestMethod]
    public void EventContributesAllActualReceiptsWithoutCooldownOrDuplicateExpenses()
    {
        var direct=Direct(1,1,Date,Empty());
        var show=Event(8,Date,100000m);
        var finances=CharityRules.EventFinance(100000m,0m,45000m);
        Assert.AreEqual(100000m,finances.DonationAmount);
        Assert.AreEqual(-45000m,finances.NetCompanyResult);
        var result=CharityRules.DonateEventProceeds(2,show,CompanySize.Local,55000m,Date,Causes,
            new[]{direct.Entry},Array.Empty<int>(),context=>
            {
                Assert.AreEqual(100000m,context.DonationAmount);
                Assert.AreEqual(1,context.PreviousContributions.Count);
                return default;
            },(_,_)=>throw new InvalidOperationException());
        Assert.AreEqual(-45000m,result.FundsAfter);
        Assert.AreEqual((int?)8,result.Entry.ScheduleUID);
        var history=new[]{direct.Entry,result.Entry};
        Assert.AreEqual((DateOnly?)Date.AddDays(90),CharityRules.NextDirectDonation(1,history));
        Assert.AreEqual(100100m,CharityRules.LifetimeContributions(1,history));
        Assert.ThrowsExactly<InvalidOperationException>(()=>CharityRules.DonateEventProceeds(3,show,CompanySize.Local,55000m,Date,Causes,
            history,Array.Empty<int>(),_=>throw new InvalidOperationException(),(_,_)=>throw new InvalidOperationException()));
        var second=CharityRules.DonateEventProceeds(3,Event(9,Date,100m),CompanySize.Local,100m,Date,Causes,history,
            Array.Empty<int>(),_=>default,(_,_)=>throw new InvalidOperationException());
        Assert.AreEqual(100m,second.Entry.DonationAmount);
    }

    [TestMethod]
    public void UncompletedShowsCannotDonateAndZeroReceiptsHaveNoBenefits()
    {
        var show=Event(8,Date,0m);
        Assert.ThrowsExactly<InvalidOperationException>(()=>CharityRules.DonateEventProceeds(1,show with {Status=ScheduledShowStatus.Cancelled},
            CompanySize.Local,100m,Date,Causes,Empty(),new[]{10},_=>default,(_,_)=>throw new InvalidOperationException()));
        var result=CharityRules.DonateEventProceeds(1,show,CompanySize.Local,100m,Date,Causes,Empty(),new[]{10},
            _=>throw new InvalidOperationException(),(_,_)=>throw new InvalidOperationException());
        Assert.AreEqual(0m,result.Entry.DonationAmount);
        Assert.AreEqual(100m,result.FundsAfter);
        Assert.AreEqual(0,result.WorkerReactions.Count);
        Assert.IsNull(CharityRules.CreateNews(result.Entry,CharityRules.ResolveCause(5,Causes),"Company",true));
    }

    [TestMethod]
    public void BenefitsAndCommunicationsAreCauseSpecificAndNotGuaranteed()
    {
        var result=Direct(1,1,Date,Empty());
        var cause=CharityRules.ResolveCause(5,Causes);
        Assert.IsNull(CharityRules.CreateNews(result.Entry,cause,"Company",false));
        Assert.IsNotNull(CharityRules.CreateNews(result.Entry,cause,"Company",true));
        Assert.AreEqual(1,CharityRules.CreateWorkerEmails(result,cause,_=>"Worker").Count);
        Assert.ThrowsExactly<InvalidOperationException>(()=>CharityRules.Donate(2,1,CompanySize.Local,100m,1000m,Date,2,Causes,
            Empty(),new[]{10},_=>new CharityCompanyEffects(0m,1m,0m),(_,_)=>throw new InvalidOperationException()));
        var none=CharityRules.Donate(2,1,CompanySize.Global,100m,1000m,Date,5,Causes,Empty(),new[]{10},
            _=>default,(_,id)=>new(id,0m,0m,false));
        Assert.AreEqual(0m,none.Entry.PrestigeChange);
        Assert.AreEqual(0,none.WorkerReactions.Count);
    }
}
