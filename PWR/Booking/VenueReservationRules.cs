using PWR.Gameplay.Venues;

namespace PWR.Booking;

// Approved persisted lookup codes; infrastructure and faith labels are domain concepts.
public enum VenueManagementType : byte { WrestlingFriendly=0,Accommodating=1,Balanced=2,Conservative=3,HighlySelective=4 }
public enum ReservationStatus : byte { Confirmed=0,Cancelled=1,Completed=2 }
public enum RegionalInfrastructure { VeryLimited,Limited,Moderate,Developed,HighlyDeveloped,Metropolitan }
public enum VenueFaithLabel { Hostile,VeryPoor,Poor,Neutral,Good,VeryGood,Excellent }
public sealed record NamedVenue(int UID,int Region,int Capacity,VenueManagementType ManagementType,decimal? HireCost,string Name="",string Description="");
public sealed record VenueReservation(int UID,int ScheduleUID,int CompanyUID,int VenueUID,DateOnly BookingDate,
    decimal BookingFee,int RequiredAttendance,ReservationStatus Status,DateOnly? CancellationDate);
public sealed record VenueFaith(int CompanyUID,int VenueUID,int Faith);
public sealed record VenueFailure(int UID,int ReservationUID,int CompanyUID,int VenueUID,DateOnly FailureDate,
    byte FailureType,byte FailureSeverity,DateOnly? ExpiryDate);
public sealed record VenueConfirmation(VenueReservation Reservation,decimal FundsAfter);
public sealed record VenueCancellation(VenueReservation Reservation,VenueFaith? Faith,decimal Refund);
public sealed record VenueCompletion(VenueReservation Reservation,VenueFaith? Faith,bool AttendanceRequirementMissed,VenueFailure? Failure);

public static class VenueReservationRules
{
    // TODO(PWR-AB-07): Finalize management acceptance, rental fees, attendance requirements and notice effects.
    // TODO(PWR-AB-08): Finalize initial Faith, attendance/cancellation changes, repeated failures, failure codes and expiry.
    // TODO(PWR-AB-09): Assign all 72 regional infrastructure levels and generic venue rental cost formula.
    // TODO(PWR-AB-10): Persist approved venue tables, financial entries and reservations atomically; reconcile existing schema.
    public static VenueManagementType DefaultManagement=>VenueManagementType.Balanced;

    public static int GenericCapacity(RegionalInfrastructure infrastructure)=>infrastructure switch
    {
        RegionalInfrastructure.VeryLimited=>1000,RegionalInfrastructure.Limited=>3000,
        RegionalInfrastructure.Moderate=>8000,RegionalInfrastructure.Developed=>17000,
        RegionalInfrastructure.HighlyDeveloped=>35000,RegionalInfrastructure.Metropolitan=>60000,
        _=>throw new ArgumentOutOfRangeException(nameof(infrastructure))
    };

    public static VenueFaithLabel ClassifyFaith(int faith)
    {
        if(faith is <0 or >100)throw new ArgumentOutOfRangeException(nameof(faith));
        return faith switch {<10=>VenueFaithLabel.Hostile,<25=>VenueFaithLabel.VeryPoor,
            <40=>VenueFaithLabel.Poor,<60=>VenueFaithLabel.Neutral,<75=>VenueFaithLabel.Good,
            <90=>VenueFaithLabel.VeryGood,_=>VenueFaithLabel.Excellent};
    }

    public static VenueFaith GetOrEstablishFaith(int companyUID,int venueUID,IEnumerable<VenueFaith> existing,
        Func<int> approvedInitialFaith)
    {
        var found=existing.Where(f=>f.CompanyUID==companyUID&&f.VenueUID==venueUID).ToArray();
        if(found.Length>1)throw new InvalidOperationException("Duplicate company/venue relationship.");
        var result=found.Length==1?found[0]:new VenueFaith(companyUID,venueUID,approvedInitialFaith());
        _=ClassifyFaith(result.Faith);
        return result;
    }

    // TODO(PWR-VI-06): All gameplay callers must supply current ownership records and parent identity.
    // Null ownership collection represents an independent venue in legacy rule-only callers.
    // Resolve reservation dates through persistent schedule UID, not BookingDate (confirmation date).
    public static bool CanReserve(ScheduledShow show,NamedVenue venue,DateOnly date,decimal fee,decimal funds,
        bool managementAccepts,bool allianceLocationAllowed,IEnumerable<VenueReservation> existing,
        Func<int,DateOnly> scheduledDate,IEnumerable<VenueOwnership>? ownerships=null,int? parentCompanyUID=null)
    {
        var access=VenueInvestmentRules.Access(venue.UID,show.CompanyUID,parentCompanyUID,date,
            ownerships??Array.Empty<VenueOwnership>());
        if(!access.Allowed)return false;
        if(!AdvanceBookingRules.CanPlan(show,date)||show.Region!=venue.Region||venue.Capacity<show.TicketsSold||
            (!access.OwnedUse&&(fee<0m||funds<fee||!managementAccepts))||!allianceLocationAllowed)return false;
        return !existing.Any(r=>r.Status==ReservationStatus.Confirmed&&
            (r.ScheduleUID==show.ScheduleUID||(r.VenueUID==venue.UID&&scheduledDate(r.ScheduleUID)==show.ShowDate)));
    }

    public static VenueConfirmation Confirm(int uid,ScheduledShow show,NamedVenue venue,DateOnly date,
        decimal fee,decimal funds,int requiredAttendance,bool managementAccepts,bool allianceLocationAllowed,
        IEnumerable<VenueReservation> existing,Func<int,DateOnly> scheduledDate,
        IEnumerable<VenueOwnership>? ownerships=null,int? parentCompanyUID=null)
    {
        var owners=(ownerships??Array.Empty<VenueOwnership>()).ToArray();
        var access=VenueInvestmentRules.Access(venue.UID,show.CompanyUID,parentCompanyUID,date,owners);
        if(access.OwnedUse){fee=0m;requiredAttendance=0;}
        var rows=existing.ToArray();
        if(uid<=0||rows.Any(r=>r.UID==uid)||requiredAttendance<0||requiredAttendance>venue.Capacity||
            !CanReserve(show,venue,date,fee,funds,managementAccepts,allianceLocationAllowed,rows,scheduledDate,owners,parentCompanyUID))
            throw new InvalidOperationException("Venue reservation cannot be confirmed.");
        return new(new(uid,show.ScheduleUID,show.CompanyUID,venue.UID,date,fee,requiredAttendance,
            ReservationStatus.Confirmed,null),funds-fee);
    }

    private static void ValidateFaith(VenueReservation reservation,VenueFaith faith)
    {
        if(reservation.CompanyUID!=faith.CompanyUID||reservation.VenueUID!=faith.VenueUID)
            throw new InvalidOperationException("Venue relationship mismatch.");
        _=ClassifyFaith(faith.Faith);
    }

    public static VenueCancellation Cancel(VenueReservation reservation,VenueFaith? faith,DateOnly date,int approvedFaithLoss,
        IEnumerable<VenueOwnership>? ownerships=null,int? parentCompanyUID=null)
    {
        if(reservation.Status!=ReservationStatus.Confirmed||date<reservation.BookingDate)
            throw new InvalidOperationException("Invalid venue cancellation.");
        var access=VenueInvestmentRules.Access(reservation.VenueUID,reservation.CompanyUID,parentCompanyUID,date,
            ownerships??Array.Empty<VenueOwnership>());
        var cancelled=reservation with {Status=ReservationStatus.Cancelled,CancellationDate=date};
        if(access.OwnedUse)return new(cancelled,null,0m);
        if(!access.Allowed||faith is null||approvedFaithLoss<0)
            throw new InvalidOperationException("Independent venue cancellation requires a valid relationship.");
        ValidateFaith(reservation,faith);
        return new(cancelled,faith with {Faith=(int)Math.Max(0L,(long)faith.Faith-approvedFaithLoss)},0m);
    }

    // Required attendance is immutable after confirmation. Owned venues never create independent
    // management failures or Faith changes. Post-sale reservations require policy review (PWR-VI-04).
    public static VenueCompletion Complete(VenueReservation reservation,VenueFaith? faith,DateOnly date,int actualAttendance,
        int approvedFaithChange,Func<VenueReservation,DateOnly,VenueFailure?> failureEvaluator,
        IEnumerable<VenueOwnership>? ownerships=null,int? parentCompanyUID=null)
    {
        if(reservation.Status!=ReservationStatus.Confirmed||date<reservation.BookingDate||actualAttendance<0)
            throw new InvalidOperationException("Invalid venue completion.");
        var access=VenueInvestmentRules.Access(reservation.VenueUID,reservation.CompanyUID,parentCompanyUID,date,
            ownerships??Array.Empty<VenueOwnership>());
        var completed=reservation with {Status=ReservationStatus.Completed};
        if(access.OwnedUse)return new(completed,null,false,null);
        if(!access.Allowed||faith is null)throw new InvalidOperationException("Independent venue completion requires a valid relationship.");
        ValidateFaith(reservation,faith);
        bool missed=actualAttendance<reservation.RequiredAttendance;
        var failure=missed?failureEvaluator(reservation,date):null;
        if(failure is not null&&(failure.ReservationUID!=reservation.UID||failure.CompanyUID!=reservation.CompanyUID||
            failure.VenueUID!=reservation.VenueUID||failure.FailureDate!=date))
            throw new InvalidOperationException("Venue failure identity mismatch.");
        return new(completed,
            faith with {Faith=(int)Math.Clamp((long)faith.Faith+approvedFaithChange,0L,100L)},missed,failure);
    }

    // Generic venues do not create named reservations, faith or failures.
    public static decimal GenericRental(int finalAttendance,RegionalInfrastructure infrastructure,Func<int,decimal> costEvaluator)
    {
        if(finalAttendance<0||finalAttendance>GenericCapacity(infrastructure))
            throw new ArgumentOutOfRangeException(nameof(finalAttendance));
        var cost=costEvaluator(finalAttendance);
        if(cost<0m)throw new InvalidOperationException("Invalid generic venue rental cost.");
        return cost;
    }
}
