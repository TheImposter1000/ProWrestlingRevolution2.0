using Microsoft.VisualStudio.TestTools.UnitTesting;
using PWR.Booking;
using PWR.Gameplay.ChildCompanies;
using PWR.Gameplay.Venues;

namespace PWR.Tests;
[TestClass]
public sealed class VenueInvestmentRulesTests
{
    private static readonly DateOnly Date=new(2026,12,1);
    private static VenueInvestmentResult Construct(int capacity=5000,decimal funds=100_000_000m)=>
        VenueInvestmentRules.Construct(10,1,1,3,CompanySize.Regional,"Arena","Description",5,capacity,Date,funds,
            new HashSet<int>{5},Array.Empty<NamedVenue>(),Array.Empty<VenueOwnership>(),Array.Empty<VenueInvestmentTransaction>());
    private static ScheduledShow Show(int schedule,int company)=>AdvanceBookingRules.CreateOccurrence(schedule,company,1,Date.AddDays(10),5);

    [TestMethod]
    public void ConstructionAndExpansionUseCurrentCapacity()
    {
        Assert.IsFalse(VenueInvestmentRules.CanConstruct(CompanySize.Territorial));
        Assert.IsTrue(VenueInvestmentRules.CanConstruct(CompanySize.Regional));
        Assert.AreEqual(125000m,VenueInvestmentRules.ConstructionCost(250));
        Assert.AreEqual(50_000_000m,VenueInvestmentRules.ConstructionCost(100000));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(()=>VenueInvestmentRules.ConstructionCost(249));
        Assert.ThrowsExactly<InvalidOperationException>(()=>Construct(funds:1m));
        var built=Construct(65000);
        Assert.AreEqual(32_500_000m,built.Ownership.ConstructionCost);
        Assert.AreEqual(67_500_000m,built.FundsAfter);
        Assert.AreEqual(new VenueExpansionQuote(6500,71500,3250000m,true),VenueInvestmentRules.QuoteExpansion(65000,VenueUpgrade.Minor));
        Assert.AreEqual(new VenueExpansionQuote(9750,74750,4875000m,true),VenueInvestmentRules.QuoteExpansion(65000,VenueUpgrade.Medium));
        Assert.AreEqual(new VenueExpansionQuote(13000,78000,6500000m,true),VenueInvestmentRules.QuoteExpansion(65000,VenueUpgrade.Major));
        var expanded=VenueInvestmentRules.Expand(built.Venue,built.Ownership,3,2,VenueUpgrade.Major,Date,built.FundsAfter,new[]{built.Transaction});
        Assert.AreEqual(78000,expanded.Venue.Capacity);
        Assert.AreEqual(39_000_000m,expanded.Ownership.TotalInvestment);
        Assert.AreEqual(29_250_000m,expanded.Ownership.SalePrice);
        Assert.IsFalse(VenueInvestmentRules.QuoteExpansion(95000,VenueUpgrade.Minor).WithinMaximum);
        Assert.ThrowsExactly<InvalidOperationException>(()=>VenueInvestmentRules.Expand(expanded.Venue,expanded.Ownership,3,2,VenueUpgrade.Minor,Date,expanded.FundsAfter,new[]{expanded.Transaction}));
    }

    [TestMethod]
    public void OnlyOwnerEditsAndSellsWithoutChangingVenueIdentity()
    {
        var built=Construct();
        var edited=VenueInvestmentRules.EditDetails(built.Venue,built.Ownership,3,Date,"New Name",null);
        Assert.AreEqual(built.Venue.Region,edited.Region);
        Assert.AreEqual(built.Venue.UID,edited.UID);
        Assert.ThrowsExactly<InvalidOperationException>(()=>VenueInvestmentRules.EditDetails(edited,built.Ownership,4,Date,"Child",null));
        var sold=VenueInvestmentRules.Sell(edited,built.Ownership,3,2,Date.AddDays(1),built.FundsAfter,new[]{built.Transaction});
        Assert.AreEqual(1_875_000m,sold.Transaction.TransactionAmount);
        Assert.AreEqual(built.FundsAfter+1_875_000m,sold.FundsAfter);
        Assert.AreEqual(edited,sold.Venue);
        Assert.AreEqual(new VenueAccess(true,false),VenueInvestmentRules.Access(10,99,null,Date.AddDays(1),new[]{sold.Ownership}));
        Assert.ThrowsExactly<InvalidOperationException>(()=>VenueInvestmentRules.Sell(sold.Venue,sold.Ownership,3,3,Date.AddDays(2),sold.FundsAfter,new[]{sold.Transaction}));
    }

    [TestMethod]
    public void ParentChildReservationsShareDateConflictAndNoHireFees()
    {
        var built=Construct();var owners=new[]{built.Ownership};
        var parent=Show(1,3);var child=Show(2,4);var other=Show(3,5);
        DateOnly ScheduleDate(int _)=>parent.ShowDate;
        var empty=Array.Empty<VenueReservation>();
        Assert.IsFalse(VenueReservationRules.CanReserve(other,built.Venue,Date,0m,1000m,true,true,empty,ScheduleDate,owners));
        Assert.IsTrue(VenueReservationRules.CanReserve(child,built.Venue,Date,500m,-50m,false,true,empty,ScheduleDate,owners,3));
        var booked=VenueReservationRules.Confirm(1,parent,built.Venue,Date,500m,1000m,1000,false,true,empty,ScheduleDate,owners);
        Assert.AreEqual(0m,booked.Reservation.BookingFee);
        Assert.AreEqual(0,booked.Reservation.RequiredAttendance);
        Assert.AreEqual(1000m,booked.FundsAfter);
        Assert.IsFalse(VenueReservationRules.CanReserve(child,built.Venue,Date,0m,0m,true,true,new[]{booked.Reservation},ScheduleDate,owners,3));
        var completed=VenueReservationRules.Complete(booked.Reservation,null,parent.ShowDate,200,0,(_,_)=>throw new InvalidOperationException(),owners);
        Assert.IsNull(completed.Faith);
        Assert.IsNull(completed.Failure);
        Assert.IsFalse(completed.AttendanceRequirementMissed);
        var cancelled=VenueReservationRules.Cancel(booked.Reservation,null,Date,0,owners);
        Assert.IsNull(cancelled.Faith);
        var sold=VenueInvestmentRules.Sell(built.Venue,built.Ownership,3,2,Date.AddDays(1),built.FundsAfter,new[]{built.Transaction});
        Assert.IsFalse(VenueReservationRules.CanReserve(parent,sold.Venue,Date.AddDays(1),500m,1000m,false,true,empty,ScheduleDate,new[]{sold.Ownership}));
        var independent=VenueReservationRules.Confirm(2,parent,sold.Venue,Date.AddDays(1),500m,1000m,100,true,true,empty,ScheduleDate,new[]{sold.Ownership});
        Assert.AreEqual(500m,independent.Reservation.BookingFee);
    }

    [TestMethod]
    public void MaintenanceUsesStandardPriceAndCannotRepeat()
    {
        var built=Construct();
        Assert.AreEqual(12500m,VenueInvestmentRules.MonthlyMaintenance(5000,25m));
        Assert.AreEqual(250000m,VenueInvestmentRules.MonthlyMaintenance(100000,25m));
        Assert.AreEqual(25000m,VenueInvestmentRules.MonthlyMaintenance(5000,25m,.20m));
        var monthly=VenueInvestmentRules.ProcessMaintenance(built.Venue,built.Ownership,1,Date,25m,100000m,Array.Empty<VenueMaintenanceEntry>());
        Assert.IsTrue(monthly.Applied);
        Assert.AreEqual(3,monthly.Entry!.CompanyUID);
        Assert.AreEqual(87500m,monthly.FundsAfter);
        var duplicate=VenueInvestmentRules.ProcessMaintenance(built.Venue,built.Ownership,2,Date.AddDays(20),25m,monthly.FundsAfter,new[]{monthly.Entry!});
        Assert.IsFalse(duplicate.Applied);
        Assert.AreEqual(monthly.FundsAfter,duplicate.FundsAfter);
        var sold=VenueInvestmentRules.Sell(built.Venue,built.Ownership,3,2,Date.AddDays(1),built.FundsAfter,new[]{built.Transaction});
        Assert.IsFalse(VenueInvestmentRules.ProcessMaintenance(sold.Venue,sold.Ownership,3,Date.AddMonths(1),25m,sold.FundsAfter,Array.Empty<VenueMaintenanceEntry>()).Applied);
    }
}
