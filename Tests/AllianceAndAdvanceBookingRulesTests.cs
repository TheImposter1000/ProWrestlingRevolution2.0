using Microsoft.VisualStudio.TestTools.UnitTesting;
using PWR.Booking;
using PWR.Gameplay.Alliances;
using PWR.Gameplay.ChildCompanies;

namespace PWR.Tests;
[TestClass]
public sealed class AllianceAndAdvanceBookingRulesTests
{
    private static readonly DateOnly Date=new(2026,12,1);
    private static AllianceTypes Types()=>new(true,true,true,true,true,true);
    private static AllianceCompany Company(int id=1)=>new(id,AllianceArea.Canada,10,CompanySize.Regional);
    private static AllianceDefinition Alliance()=>new(1,"Alliance","","","",Date,null,2,true,Types(),
        new(new HashSet<AllianceArea>{AllianceArea.Canada},new HashSet<CompanySize>{CompanySize.Regional},
            new HashSet<AllianceProduct>{AllianceProduct.Traditional},new HashSet<AllianceGender>{AllianceGender.MenOnly}));
    private static ScheduledShow Show(int id=1,DateOnly? date=null)=>AdvanceBookingRules.CreateOccurrence(id,1,5,date??Date.AddDays(10),10);

    [TestMethod]
    public void AllianceMembershipAndRestrictions()
    {
        var a=Alliance();var active=new HashSet<int>{1};
        var m=AllianceRules.Join(1,"First",a,Company(),Date,Array.Empty<AllianceMembership>(),active,true,true,false,true);
        Assert.IsFalse(AllianceRules.CanJoin(a,Company(),Date,new[]{m},active,true,true,false));
        Assert.IsFalse(AllianceRules.CanDepart(m,AllianceDeparture.Voluntary));
        Assert.IsTrue(AllianceRules.CanDepart(m,AllianceDeparture.CompanyClosure));
        var departed=AllianceRules.Depart(m,Date.AddDays(1),AllianceDeparture.CompanyClosure);
        Assert.IsFalse(departed.CurrentMember);
        Assert.AreEqual(2,AllianceRules.Join(2,"Rejoined",a,Company(),Date.AddDays(2),new[]{departed},active,true,true,false,false).UID);
        Assert.IsTrue(AllianceRules.CanJoin(a,Company(2) with {HomeArea=AllianceArea.Japan},Date,new[]{m},active,false,false,true));
        var other=Company(2) with {HomeArea=AllianceArea.Japan,HomeRegion=20};
        Assert.IsFalse(AllianceRules.CanHoldShow(Types(),Company(),AllianceArea.Japan,20,new[]{other}));
        Assert.IsTrue(AllianceRules.CanHoldShow(Types(),Company(),AllianceArea.Canada,10,new[]{other}));
        Assert.IsFalse(AllianceRules.Dissolve(a,Date.AddDays(1),new[]{m}).Memberships.Single().CurrentMember);
        Assert.IsFalse(AllianceRules.CanAccessManagement(AlliancePhase.PM));
    }

    [TestMethod]
    public void ConsortiumConservesMoneyAndLoanTerms()
    {
        var allocations=AllianceRules.DistributeMonthly(Types(),new Dictionary<int,decimal>{{1,1000000m},{2,300000m},{3,100000m},{4,-200000m}});
        Assert.IsTrue(allocations.All(a=>a.AdjustedResult==300000m));
        Assert.AreEqual(0m,allocations.Sum(a=>a.Transfer));
        var residual=AllianceRules.DistributeMonthly(Types(),new Dictionary<int,decimal>{{1,-.01m},{2,0m},{3,0m}});
        Assert.AreEqual(-.01m,residual.Sum(a=>a.AdjustedResult));
        var loan=AllianceRules.CreateLoan(Types(),10,1,2,Date,101m,true,true,true,true);
        Assert.AreEqual(30m,loan.AdministrationFee);
        Assert.AreEqual(20m,AllianceRules.LoanAdministrationFee(0m));
        Assert.AreEqual(Date.AddMonths(2),loan.ExpiresOn);
        Assert.AreEqual(0,AllianceRules.ConsumeLoan(loan,Date,true,true).AppearancesLeft);
        Assert.IsFalse(AllianceRules.LoanAvailable(loan,loan.ExpiresOn,true,true));
    }

    [TestMethod]
    public void AdvanceBookingPrivateAndPublicRules()
    {
        var show=Show();
        var match=AdvanceBookingRules.CreateMatch(1,show,"Match",Date,new(1,600,
            new[]{new AdvanceParticipant(10,true),new AdvanceParticipant(20,false),new AdvanceParticipant(null,false)},
            Array.Empty<int>(),Array.Empty<string>()));
        Assert.IsFalse(match.Announced);
        Assert.AreEqual(0,AdvanceBookingRules.PromotionalWorkerUIDs(match,true).Count);
        match=AdvanceBookingRules.SetAnnounced(match,true,Date);
        Assert.AreEqual(10,AdvanceBookingRules.PromotionalWorkerUIDs(match,true).Single());
        Assert.AreEqual(0,AdvanceBookingRules.PromotionalWorkerUIDs(match,false).Count);
        Assert.IsTrue(AdvanceBookingRules.Effects(true,true,false).ShowRatingPenalty);
        Assert.IsFalse(AdvanceBookingRules.Effects(false,true,false).ShowRatingPenalty);
        Assert.IsFalse(AdvanceBookingRules.CanImport(match,show.ScheduleUID,false));
        Assert.IsTrue(AdvanceBookingRules.CanImport(match,show.ScheduleUID,true));
        Assert.IsTrue(AdvanceBookingRules.CanPlan(Show(date:Date.AddYears(10)),Date));
    }

    [TestMethod]
    public void TicketSalesAreCappedAndProcessedOnce()
    {
        var show=AdvanceBookingRules.AnnounceMonthOccurrence(Show(),Date,800);
        Assert.IsTrue(show.Announced);
        var result=AdvanceBookingRules.ProcessTickets(show,Date,1000,1200,10m,1200);
        Assert.AreEqual(1000,result.NewTickets);
        Assert.AreEqual(10000m,result.NewRevenue);
        Assert.IsFalse(AdvanceBookingRules.ProcessTickets(result.Show,Date,1000,1,10m,1000).Applied);
        Assert.AreEqual(TicketSalesAssessment.SoldOut,AdvanceBookingRules.AssessSales(1000,1000,800m,(_,_)=>throw new InvalidOperationException()));
        Assert.IsFalse(AdvanceBookingRules.ShouldAnnounce(Show(date:Date.AddMonths(1)),Date));
    }

    [TestMethod]
    public void VenueReservationPreservesFeeCapacityAndAttendanceRequirement()
    {
        var show=Show();var venue=new NamedVenue(1,10,1000,VenueManagementType.Balanced,500m);
        var existing=Array.Empty<VenueReservation>();
        var confirmed=VenueReservationRules.Confirm(1,show,venue,Date,500m,2000m,600,true,true,existing,_=>show.ShowDate);
        Assert.AreEqual(1500m,confirmed.FundsAfter);
        Assert.IsFalse(VenueReservationRules.CanReserve(Show(2),venue,Date,500m,2000m,true,true,new[]{confirmed.Reservation},_=>show.ShowDate));
        Assert.IsFalse(VenueReservationRules.CanReserve(show with {TicketsSold=1001},venue,Date,500m,2000m,true,true,existing,_=>show.ShowDate));
        var faith=new VenueFaith(1,1,50);
        var cancellation=VenueReservationRules.Cancel(confirmed.Reservation,faith,Date.AddDays(1),5);
        Assert.AreEqual(0m,cancellation.Refund);
        Assert.AreEqual(45,cancellation.Faith!.Faith);
        var completion=VenueReservationRules.Complete(confirmed.Reservation,faith,show.ShowDate,500,-3,(_,_)=>null);
        Assert.IsTrue(completion.AttendanceRequirementMissed);
        Assert.AreEqual(600,completion.Reservation.RequiredAttendance);
        Assert.AreEqual(60000,VenueReservationRules.GenericCapacity(RegionalInfrastructure.Metropolitan));
        Assert.AreEqual(VenueFaithLabel.Excellent,VenueReservationRules.ClassifyFaith(90));
    }
    [TestMethod]
    public void AdvanceAngleCustomDescriptionIsNotTruncated()
    {
        var text=new string('a',5000);
        var details=new AdvanceAngleDetails(new[]{new AdvanceAnglePart("Promo",60,new[]{10},new[]{"Promo"},"In Ring","Angle",true,"Generic")},1,false,text,true);
        var angle=AdvanceBookingRules.CreateAngle(1,Show(),"Promo",Date,details);
        Assert.AreEqual(text,angle.Angle!.Output);
        Assert.ThrowsExactly<ArgumentException>(()=>AdvanceBookingRules.CreateAngle(2,Show(),"Promo",Date,details with {Output=text+"!"}));
    }
}
