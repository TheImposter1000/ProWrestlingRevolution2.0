using PWR.Booking;
using PWR.Gameplay.ChildCompanies;

namespace PWR.Gameplay.Venues;

// Venue identity, region, name, description and capacity remain in the existing NamedVenue model.
// This record contains ownership only, not a second venue catalogue.
public sealed record VenueOwnership(int UID,int VenueUID,int CompanyUID,DateOnly OwnershipStartDate,
    DateOnly? OwnershipEndDate,decimal ConstructionCost,decimal TotalExpansionCost)
{
    public decimal TotalInvestment=>ConstructionCost+TotalExpansionCost;
    public decimal SalePrice=>TotalInvestment*.75m;
}
public enum VenueInvestmentType : byte { Construction=1,MinorExpansion=2,MediumExpansion=3,MajorExpansion=4,Sale=5 }
public enum VenueUpgrade { Minor,Medium,Major }
public sealed record VenueInvestmentTransaction(int UID,int VenueUID,int CompanyUID,DateOnly TransactionDate,
    VenueInvestmentType TransactionType,int PreviousCapacity,int NewCapacity,decimal TransactionAmount);
public sealed record VenueMaintenanceEntry(int UID,int VenueUID,int CompanyUID,DateOnly ProcessingMonth,
    int VenueCapacity,decimal StandardTicketPrice,decimal MaintenanceCost);
public readonly record struct VenueExpansionQuote(int AdditionalSeats,int NewCapacity,decimal Cost,bool WithinMaximum);
public sealed record VenueInvestmentResult(NamedVenue Venue,VenueOwnership Ownership,
    VenueInvestmentTransaction Transaction,decimal FundsAfter);
public sealed record VenueMaintenanceResult(VenueMaintenanceEntry? Entry,decimal FundsAfter,bool Applied);
public readonly record struct VenueAccess(bool Allowed,bool OwnedUse);

public static class VenueInvestmentRules
{
    public const decimal CostPerSeat=500m;
    public const int ProposedMinimumCapacity=250;
    public const int ProposedMaximumCapacity=100_000;
    public const decimal ProvisionalMaintenanceRate=.10m;
    // TODO(PWR-VI-01): Verify physical venue IDs/capacity types and three proposed save tables.
    // TODO(PWR-VI-02): Review proposed capacity bounds, fractional expansion rounding, Economy and maintenance rate.
    // TODO(PWR-VI-03): Finalize standard ticket price source, maintenance processing/proration and finance categories.
    // TODO(PWR-VI-04): Finalize sold venue independent terms, existing reservations and home arena references.
    // TODO(PWR-VI-05): Finalize AI construction/expansion/sale decision criteria; no invented thresholds.
    // TODO(PWR-VI-06): Wire existing selection/reservation interfaces and persist authoritative venue, ownership,
    // investment transaction and finance effects atomically. No duplicate venue catalogue or Default MDB changes.

    public static bool CanConstruct(CompanySize size)=>size is CompanySize.Regional or CompanySize.National
        or CompanySize.Continental or CompanySize.International or CompanySize.Global;

    public static decimal ConstructionCost(int capacity,int minimum=ProposedMinimumCapacity,int maximum=ProposedMaximumCapacity)
    {
        if(minimum<=0||maximum<minimum||capacity<minimum||capacity>maximum)
            throw new ArgumentOutOfRangeException(nameof(capacity));
        return capacity*CostPerSeat;
    }

    public static bool Active(VenueOwnership ownership,DateOnly date)=>
        date>=ownership.OwnershipStartDate&&(!ownership.OwnershipEndDate.HasValue||date<ownership.OwnershipEndDate.Value);

    public static VenueOwnership? ActiveOwnership(int venueUID,DateOnly date,IEnumerable<VenueOwnership> ownerships)
    {
        var rows=ownerships.Where(o=>o.VenueUID==venueUID&&Active(o,date)).ToArray();
        if(rows.Length>1)throw new InvalidOperationException("A venue may have only one active owner.");
        return rows.SingleOrDefault();
    }

    // No alliance membership input: an independently operated venue follows ordinary rental rules.
    public static VenueAccess Access(int venueUID,int companyUID,int? parentCompanyUID,DateOnly date,
        IEnumerable<VenueOwnership> ownerships)
    {
        var owner=ActiveOwnership(venueUID,date,ownerships);
        if(owner is null)return new(true,false);
        bool allowed=owner.CompanyUID==companyUID||owner.CompanyUID==parentCompanyUID;
        return new(allowed,allowed);
    }

    public static bool CanDesignateHomeArena(int venueUID,int companyUID,int? parentCompanyUID,DateOnly date,
        IEnumerable<VenueOwnership> ownerships)=>Access(venueUID,companyUID,parentCompanyUID,date,ownerships).Allowed;

    private static void ValidateTransaction(int transactionUID,IEnumerable<VenueInvestmentTransaction> history)
    {
        if(transactionUID<=0||history.Any(h=>h.UID==transactionUID))
            throw new InvalidOperationException("Invalid or already processed investment transaction.");
    }

    private static void ValidateOwner(NamedVenue venue,VenueOwnership ownership,int companyUID,DateOnly date)
    {
        if(ownership.VenueUID!=venue.UID||ownership.CompanyUID!=companyUID||!Active(ownership,date)||
            ownership.ConstructionCost<0m||ownership.TotalExpansionCost<0m)
            throw new InvalidOperationException("Only the current owner may manage the venue investment.");
    }

    public static VenueInvestmentResult Construct(int venueUID,int ownershipUID,int transactionUID,int companyUID,
        CompanySize size,string name,string? description,int region,int capacity,DateOnly date,decimal funds,
        IReadOnlySet<int> validRegions,IEnumerable<NamedVenue> venues,IEnumerable<VenueOwnership> ownerships,
        IEnumerable<VenueInvestmentTransaction> history,int minimum=ProposedMinimumCapacity,int maximum=ProposedMaximumCapacity)
    {
        ValidateTransaction(transactionUID,history);
        var cost=ConstructionCost(capacity,minimum,maximum);
        if(!CanConstruct(size)||venueUID<=0||ownershipUID<=0||companyUID<=0||string.IsNullOrWhiteSpace(name)||
            !validRegions.Contains(region)||venues.Any(v=>v.UID==venueUID)||
            ownerships.Any(o=>o.UID==ownershipUID||o.VenueUID==venueUID)||funds<cost)
            throw new InvalidOperationException("Venue cannot be constructed.");
        // Balanced and null hire cost are existing independent-venue defaults, not player selections.
        // Ownership overrides them until sale; ordinary hire pricing is resolved by the venue system.
        var venue=new NamedVenue(venueUID,region,capacity,VenueReservationRules.DefaultManagement,null,name,description??"");
        var ownership=new VenueOwnership(ownershipUID,venueUID,companyUID,date,null,cost,0m);
        return new(venue,ownership,new(transactionUID,venueUID,companyUID,date,VenueInvestmentType.Construction,0,capacity,cost),funds-cost);
    }

    public static NamedVenue EditDetails(NamedVenue venue,VenueOwnership ownership,int companyUID,DateOnly date,
        string name,string? description)
    {
        ValidateOwner(venue,ownership,companyUID,date);
        if(string.IsNullOrWhiteSpace(name))throw new ArgumentException("Venue name is required.",nameof(name));
        return venue with {Name=name,Description=description??""};
    }

    public static decimal ExpansionRate(VenueUpgrade upgrade)=>upgrade switch
    {
        VenueUpgrade.Minor=>.10m,VenueUpgrade.Medium=>.15m,VenueUpgrade.Major=>.20m,
        _=>throw new ArgumentOutOfRangeException(nameof(upgrade))
    };

    // Provisional technical convention: round additional seats to nearest integer, midpoint up.
    // Reject an upgrade exceeding the cap rather than silently providing a smaller expansion.
    public static VenueExpansionQuote QuoteExpansion(int capacity,VenueUpgrade upgrade,int maximum=ProposedMaximumCapacity)
    {
        if(capacity<=0||maximum<=0)throw new ArgumentOutOfRangeException(nameof(capacity));
        int added=checked((int)decimal.Round(capacity*ExpansionRate(upgrade),0,MidpointRounding.AwayFromZero));
        int next=checked(capacity+added);
        return new(added,next,added*CostPerSeat,added>0&&next<=maximum);
    }

    public static VenueInvestmentResult Expand(NamedVenue venue,VenueOwnership ownership,int companyUID,
        int transactionUID,VenueUpgrade upgrade,DateOnly date,decimal funds,
        IEnumerable<VenueInvestmentTransaction> history,int maximum=ProposedMaximumCapacity)
    {
        ValidateOwner(venue,ownership,companyUID,date);
        ValidateTransaction(transactionUID,history);
        var quote=QuoteExpansion(venue.Capacity,upgrade,maximum);
        if(!quote.WithinMaximum||funds<quote.Cost)throw new InvalidOperationException("Expansion exceeds capacity or available funds.");
        var kind=upgrade switch
        {
            VenueUpgrade.Minor=>VenueInvestmentType.MinorExpansion,VenueUpgrade.Medium=>VenueInvestmentType.MediumExpansion,
            VenueUpgrade.Major=>VenueInvestmentType.MajorExpansion,_=>throw new ArgumentOutOfRangeException(nameof(upgrade))
        };
        return new(venue with {Capacity=quote.NewCapacity},
            ownership with {TotalExpansionCost=ownership.TotalExpansionCost+quote.Cost},
            new(transactionUID,venue.UID,companyUID,date,kind,venue.Capacity,quote.NewCapacity,quote.Cost),funds-quote.Cost);
    }

    // Sale closes ownership rather than deleting/replacing the venue. Normal management and hire terms
    // already on the venue take effect; outstanding reservations/home arena references need integration review.
    public static VenueInvestmentResult Sell(NamedVenue venue,VenueOwnership ownership,int companyUID,int transactionUID,
        DateOnly date,decimal funds,IEnumerable<VenueInvestmentTransaction> history)
    {
        ValidateOwner(venue,ownership,companyUID,date);
        ValidateTransaction(transactionUID,history);
        var proceeds=ownership.SalePrice;
        return new(venue,ownership with {OwnershipEndDate=date},
            new(transactionUID,venue.UID,companyUID,date,VenueInvestmentType.Sale,venue.Capacity,venue.Capacity,proceeds),funds+proceeds);
    }

    public static decimal MonthlyMaintenance(int capacity,decimal standardTicketPrice,decimal rate=ProvisionalMaintenanceRate)
    {
        if(capacity<=0||standardTicketPrice<0m||rate<0m)throw new ArgumentOutOfRangeException(nameof(capacity));
        return decimal.Round(capacity*standardTicketPrice*rate,2,MidpointRounding.AwayFromZero);
    }
    public static DateOnly MonthStart(DateOnly date)=>new(date.Year,date.Month,1);

    // Caller supplies actual monthly processing date and standard price, never the selected event price.
    // Ownership must be active on that date; month-start/proration policy is deferred. Mandatory costs
    // can make balance negative. Persist the entry and resulting finance deduction in the same transaction.
    public static VenueMaintenanceResult ProcessMaintenance(NamedVenue venue,VenueOwnership ownership,
        int entryUID,DateOnly processingDate,decimal standardTicketPrice,decimal funds,
        IEnumerable<VenueMaintenanceEntry> history,decimal rate=ProvisionalMaintenanceRate)
    {
        if(venue.UID!=ownership.VenueUID)throw new ArgumentException("Venue ownership mismatch.");
        var month=MonthStart(processingDate);
        var rows=history.ToArray();
        if(!Active(ownership,processingDate)||rows.Any(h=>h.VenueUID==venue.UID&&MonthStart(h.ProcessingMonth)==month))
            return new(null,funds,false);
        if(entryUID<=0||rows.Any(h=>h.UID==entryUID))throw new InvalidOperationException("Invalid maintenance UID.");
        var cost=MonthlyMaintenance(venue.Capacity,standardTicketPrice,rate);
        return new(new(entryUID,venue.UID,ownership.CompanyUID,month,venue.Capacity,standardTicketPrice,cost),funds-cost,true);
    }
}
