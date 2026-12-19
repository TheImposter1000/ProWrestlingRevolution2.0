using Microsoft.VisualStudio.TestTools.UnitTesting;
using PWR.Booking;
using PWR.Gameplay.Events;
using PWR.Gameplay.CompanyPopularity;
using PWR.Gameplay.CompanySizes;
using PWR.Gameplay.ChildCompanies;

namespace PWR.Tests;
[TestClass]
public sealed class EventRulesTests
{
    private static readonly DateOnly Date=new(2026,4,10);
    private static EventDefinition Event()=>EventDefinitionRules.Create(15,"WrestleDream",1,Date);
    private static CompanySizeState Size(int code)=>new(1,CompanySizeRules.FromCode(code),0,SizeTransitionStatus.None,null);
    private static EventAnnualEdition Slot(int id,EventClassification intent,bool finale=false,bool announced=false,bool occurred=false,bool cancelled=false)=>
        new(id,id,1,2026,intent,finale,announced,occurred,cancelled);
    [TestMethod]
    public void DefaultsNativeCodesAndReferenceValidation()
    {
        var e=Event();
        Assert.AreEqual(EventType.StandaloneEvent,e.EventType);Assert.AreEqual(EventSchedule.Annual,e.Schedule);
        Assert.AreEqual(EventStatus.Active,e.Status);Assert.AreEqual(EventClassification.Regular,e.Intent);
        Assert.AreEqual(0m,e.Importance);Assert.AreEqual(120,e.Length);
        Assert.AreEqual(8,Enum.GetValues<EventSchedule>().Length);Assert.AreEqual(24,Enum.GetValues<EventAIInstruction>().Length);
        Assert.AreEqual(5,Enum.GetValues<EventClassification>().Length);
        Assert.ThrowsExactly<ArgumentException>(()=>EventDefinitionRules.Preserve(e with {Length=30}));
        var refs=new EventReferences(new HashSet<int>{1},new Dictionary<int,int>{{12,1},{13,2}},
            new Dictionary<int,int>{{20,1}},new Dictionary<int,int>{{22,9}},new HashSet<int>{8,9});
        var special=EventDefinitionRules.ChangeType(e,EventType.TelevisionSpecial,12);
        EventDefinitionRules.ValidateReferences(special,refs);
        Assert.ThrowsExactly<ArgumentException>(()=>EventDefinitionRules.ValidateReferences(special with {AssociatedTVShow=13},refs));
        Assert.IsNull(EventDefinitionRules.ChangeType(special,EventType.StandaloneEvent,12).AssociatedTVShow);
        Assert.AreEqual(8,EventDefinitionRules.Location(e,8,refs).Region);
        Assert.AreEqual(9,EventDefinitionRules.Location(e with {FixVenue=22},8,refs).Region);
        Assert.ThrowsExactly<ArgumentException>(()=>EventDefinitionRules.Location(e with {FixVenue=22,FixAreaRegion=8},8,refs));
    }
    [TestMethod]
    public void AnnualLimitsUseOfficialSizeAndGrandfatherAnnouncedEditions()
    {
        var expected=new[]{new EventAllowance(2,0,0),new EventAllowance(3,1,0),new EventAllowance(4,2,1),
            new EventAllowance(6,4,2),new EventAllowance(8,6,3),new EventAllowance(12,8,4),new EventAllowance(24,12,4)};
        for(int i=1;i<=7;i++)Assert.AreEqual(expected[i-1],EventDefinitionRules.Allowances(Size(i)));
        var local=Size(1);
        var s=new[]{Slot(1,EventClassification.Special,true,false) with {SeasonFinale=false},Slot(2,EventClassification.Special),Slot(3,EventClassification.Special)};
        Assert.AreEqual(1,EventDefinitionRules.ReviewYear(local,2026,s).Issues.Count);
        Assert.AreEqual(0,EventDefinitionRules.ReviewYear(local,2026,s.Select(x=>x with {Announced=true})).Issues.Count);
        Assert.AreEqual(0,EventDefinitionRules.ReviewYear(local,2026,s.Select(x=>x.EditionUID==3?x with {EntirelyCancelled=true}:x)).Issues.Count);
        Assert.AreEqual(1,EventDefinitionRules.ReviewYear(Size(3),2026,new[]{Slot(4,EventClassification.Flagship)}).Issues.Count);
        Assert.AreEqual(0,EventDefinitionRules.ReviewYear(Size(3),2026,new[]{Slot(4,EventClassification.Flagship,true)}).Issues.Count);
        var four=Enumerable.Range(1,4).Select(i=>Slot(i,EventClassification.Flagship,i==1)).ToArray();
        Assert.AreEqual(0,EventDefinitionRules.ReviewYear(Size(7),2026,four).Issues.Count);
        Assert.AreEqual(1,EventDefinitionRules.ReviewYear(Size(7),2026,four.Append(Slot(5,EventClassification.Flagship))).Issues.Count);
    }
    [TestMethod]
    public void RegionalImportanceAnnualCapAndLegendaryBenefits()
    {
        Assert.AreEqual(4m,EventImportanceRules.RequestedChange(65,40));
        Assert.AreEqual(-.5m,EventImportanceRules.RequestedChange(65,75));
        Assert.AreEqual(3m,EventImportanceRules.RequestedChange(85,75));
        var e=Event() with {Importance=50m,ImportanceGrowthYear=2026,ImportanceGrowthThisYear=3.5m};
        var first=EventImportanceRules.Apply(e,2026,80,60);
        Assert.AreEqual(.5m,first.Actual);Assert.AreEqual(4m,first.Event.ImportanceGrowthThisYear);
        var loss=EventImportanceRules.Apply(first.Event,2026,65,75);
        Assert.AreEqual(-.5m,loss.Actual);Assert.AreEqual(4m,loss.Event.ImportanceGrowthThisYear);
        Assert.AreEqual(0m,EventImportanceRules.Apply(loss.Event,2026,99,60).Actual);
        Assert.AreEqual(4m,EventImportanceRules.Apply(loss.Event,2027,99,60).Actual);
        e=Event();
        for(int year=2026;year<2050;year++)e=EventImportanceRules.Apply(e,year,90,60).Event;
        Assert.AreEqual(96m,e.Importance);Assert.AreEqual(EventImportanceClass.Legendary,EventImportanceRules.Classify(e.Importance));
        Assert.AreEqual(2.40m,EventImportanceRules.PotentialGrowthMultiplier(EventClassification.Flagship,e.Importance));
        Assert.AreEqual(0m,EventImportanceRules.PotentialGrowthMultiplier(EventClassification.Throwaway,e.Importance));
        Assert.AreEqual(-1m,EventImportanceRules.PositiveGrowth(-1m,100m));
        Assert.AreEqual(1.2m,EventImportanceRules.PositiveGrowth(1m,100m));
        decimal ordinary=CompanyPopularityRules.PerformanceAdjustedBase(Size(7).CurrentSize,PopularityShowType.FlagshipEvent,90,40);
        Assert.AreEqual(ordinary*1.2m,CompanyPopularityRules.PerformanceAdjustedBase(Size(7).CurrentSize,PopularityShowType.FlagshipEvent,90,40,96m));
        Assert.AreEqual(-ordinary,CompanyPopularityRules.PerformanceAdjustedBase(Size(7).CurrentSize,PopularityShowType.FlagshipEvent,40,90,96m));
    }
    [TestMethod]
    public void MultiNightEditionRetainsIdentityAndCompletesOnce()
    {
        var e=EventDefinitionRules.SetDates(Event() with {NamePostfix=EventNamePostfix.RomanNumerals,NextPostfixNumber=10,
            Intent=EventClassification.Flagship,SeasonFinale=true},Date,3);
        var edition=EventEditionRules.Create(e,Date,new(8,null),new[]{100,101,102},10);
        Assert.AreEqual("WrestleDream X Night 1",edition.Nights[0].ShowName);
        Assert.AreEqual("WrestleDream X Night 3",edition.Nights[2].ShowName);
        Assert.IsTrue(edition.Nights.All(n=>n.EventEditionUID==100));
        Assert.AreEqual(Date.AddDays(2),edition.Nights[2].Show.ShowDate);
        var move=EventEditionRules.RescheduleNight(edition,101,Date.AddDays(5),true);
        Assert.AreEqual(101,move.Nights[1].Show.ScheduleUID);Assert.AreEqual(100,move.Nights[1].EventEditionUID);
        var done=edition with {Nights=edition.Nights.Select(n=>n with {Show=n.Show with {Status=ScheduledShowStatus.Completed}}).ToArray()};
        var results=new[]{new EventNightResult(100,60,50),new EventNightResult(101,70,50),new EventNightResult(102,80,50)};
        var first=EventEditionRules.Complete(e,done,results,new Dictionary<int,EventEditionReceipt>());
        Assert.IsTrue(first.Applied);Assert.AreEqual(4m,first.Event.Importance);Assert.AreEqual((int?)11,first.Event.NextPostfixNumber);
        var repeat=EventEditionRules.Complete(first.Event,done,results,new Dictionary<int,EventEditionReceipt>{{100,first.Receipt!}});
        Assert.IsFalse(repeat.Applied);Assert.AreEqual(4m,repeat.Event.Importance);
        var cancel=EventEditionRules.Cancel(edition,true);
        Assert.IsTrue(EventEditionRules.AnnualProjection(cancel,2026).EntirelyCancelled);
        Assert.IsFalse(EventEditionRules.Complete(e,cancel,Array.Empty<EventNightResult>(),new Dictionary<int,EventEditionReceipt>()).Applied);
    }
    [TestMethod]
    public void TVSpecialPreservesActualEpisodeAndAnnouncementLock()
    {
        var e=EventDefinitionRules.ChangeType(Event(),EventType.TelevisionSpecial,12);
        var episode=AdvanceBookingRules.CreateOccurrence(55,1,12,Date,8) with {Announced=true,AnnouncedDate=Date.AddDays(-9),TicketsSold=120,TicketRevenue=2400m};
        var edition=EventEditionRules.ReplaceTVEpisode(e,episode,12,Date,false,new(8,null));
        Assert.AreEqual(1,edition.Nights.Count);Assert.AreEqual(episode,edition.Nights[0].Show);
        Assert.AreEqual(15,edition.Nights[0].EventUID);Assert.AreEqual((int?)12,edition.Nights[0].TVShowUID);
        Assert.AreEqual(55,edition.EditionUID);
        Assert.ThrowsExactly<InvalidOperationException>(()=>EventEditionRules.Reclassify(edition,EventClassification.Special,false));
        Assert.ThrowsExactly<InvalidOperationException>(()=>EventEditionRules.ReplaceTVEpisode(e,episode,12,Date.AddDays(1),false,new(8,null)));
    }
    [TestMethod]
    public void RecurrenceHolidayAndDormancyDoNotResetIdentity()
    {
        var e=Event() with {Schedule=EventSchedule.Biweekly,PositioningShift=2,Importance=70m};
        Assert.AreEqual((DateOnly?)Date.AddDays(14),EventEditionRules.NextNominalDate(e,Date));
        Assert.AreEqual(Date.AddDays(2),EventEditionRules.PositionedDate(e,Date));
        var h=e with {AvoidHolidays=EventHolidayCalendar.All};
        Assert.AreEqual(Date.AddDays(1),EventEditionRules.AvoidHoliday(h,Date,2,false,(_,d)=>d==Date,
            new[]{Date.AddDays(1),Date.AddDays(2)}));
        var dormant=EventDefinitionRules.ApplyStatusDates(e with {GoesDormant=Date,Revives=Date.AddDays(20)},Date);
        Assert.AreEqual(EventStatus.Dormant,dormant.Status);Assert.AreEqual(70m,dormant.Importance);
        Assert.AreEqual(EventStatus.Active,EventDefinitionRules.ApplyStatusDates(dormant,Date.AddDays(20)).Status);
        var one=e with {Schedule=EventSchedule.OneTime};
        var edition=EventEditionRules.Create(one,Date,new(8,null),new[]{10});
        edition=edition with {Nights=edition.Nights.Select(n=>n with {Show=n.Show with {Status=ScheduledShowStatus.Completed}}).ToArray()};
        var done=EventEditionRules.Complete(one,edition,new[]{new EventNightResult(10,70,70)},new Dictionary<int,EventEditionReceipt>());
        Assert.AreEqual(EventStatus.Dormant,done.Event.Status);Assert.AreEqual(71m,done.Event.Importance);
        Assert.IsNull(EventEditionRules.NextNominalDate(one,Date));
    }
}
