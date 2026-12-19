using PWR.Gameplay.Preferences;
using PWR.Validation;
namespace PWR.Booking;

public enum ScheduledShowStatus { Scheduled,Completed,Cancelled } // Domain values; MDB ShowStatus codes unverified.
public enum AdvanceSegmentKind { Match,Angle }
public enum BookingObjectionResponse { AcceptRequest,NegotiateCompromise,Insist }
public enum TicketSalesAssessment { SellingMuchSlowerThanExpected,SellingSlowerThanExpected,SellingAsExpected,SellingFasterThanExpected,SellingMuchFasterThanExpected,SoldOut }
public sealed record ScheduledShow(int ScheduleUID,int CompanyUID,int ProgrammeUID,DateOnly ShowDate,int Region,
    bool Announced,DateOnly? AnnouncedDate,int TicketsSold,decimal TicketRevenue,int ProjectedAttendance,
    int InitialProjectedAttendance,DateOnly? LastTicketProcessing,ScheduledShowStatus Status,
    bool IsCharityEvent=false,byte? CharityCause=null,bool HasCountdownShow=false,bool HasPostShow=false,bool IsCounterprogramming=false,
    int? TargetCompanyUID=null,int? TargetShowUID=null);
public sealed record AdvanceParticipant(int? WorkerUID,bool Revealed);
public sealed record AdvanceMatchDetails(int MatchTypeUID,int DurationSeconds,IReadOnlyList<AdvanceParticipant> Competitors,
    IReadOnlyList<int> ChampionshipUIDs,IReadOnlyList<string> ProducerNotes);
public sealed record AdvanceAnglePart(string Name,int DurationSeconds,IReadOnlyList<int> WorkerUIDs,
    IReadOnlyList<string> Roles,string Location,string Type,bool Live,string ContentType);
public sealed record AdvanceAngleDetails(IReadOnlyList<AdvanceAnglePart> Parts,int Importance,bool Dialogue,string? Output,bool PreserveOutput);
public sealed record AdvanceSegment(int UID,int ScheduleUID,string Name,AdvanceSegmentKind Kind,bool Announced,
    DateOnly? AnnouncedDate,DateOnly CreatedDate,AdvanceMatchDetails? Match,AdvanceAngleDetails? Angle);
public sealed record BookingIssue(int WorkerUID,string Message,string ProducerName);
public sealed record TicketSaleResult(ScheduledShow Show,int NewTickets,decimal NewRevenue,bool Applied);
public sealed record AdvanceBookingEffects(bool AttendanceBonus,bool AttendancePenalty,bool ShowRatingPenalty);

public static class AdvanceBookingRules
{
    // TODO(PWR-AB-01): Verify existing schedule/booking field types, approved additions and status mappings.
    // TODO(PWR-AB-02): Finalize match/angle booking details, roles, notes, generic written output and worker objections/reactions.
    // TODO(PWR-AB-03): Finalize announcement value, storyline changes, attendance and missing-segment penalty calculations.
    // TODO(PWR-AB-04): Finalize ticket demand, expected progression/assessment thresholds, capacity and prices.
    // TODO(PWR-AB-05): Finalize schedule creation, month-start announcement edge cases and once-daily ticket processing.
    // TODO(PWR-AB-06): Connect manual booking sheet import, modifications/removals/moves, worker availability and AI.

    public static bool CanPlan(ScheduledShow show,DateOnly date)=>show.Status==ScheduledShowStatus.Scheduled&&show.ShowDate>=date;
    public static ScheduledShow CreateOccurrence(int scheduleUID,int companyUID,int programmeUID,DateOnly showDate,int homeRegion,bool hasCountdownShow=false,bool hasPostShow=false)=>
        new(scheduleUID,companyUID,programmeUID,showDate,homeRegion,false,null,0,0m,0,0,null,ScheduledShowStatus.Scheduled,HasCountdownShow:hasCountdownShow,HasPostShow:hasPostShow);

    public static bool ShouldAnnounce(ScheduledShow show,DateOnly date)=>
        date.Day==1&&CanPlan(show,date)&&!show.Announced&&show.ShowDate.Year==date.Year&&show.ShowDate.Month==date.Month;

    public static ScheduledShow AnnounceMonthOccurrence(ScheduledShow show,DateOnly date,int initialProjection)
    {
        if(!ShouldAnnounce(show,date))return show;
        ArgumentOutOfRangeException.ThrowIfNegative(initialProjection);
        return show with {Announced=true,AnnouncedDate=date,InitialProjectedAttendance=initialProjection,ProjectedAttendance=initialProjection};
    }

    public static AdvanceSegment CreateMatch(int uid,ScheduledShow show,string name,DateOnly date,AdvanceMatchDetails details)
    {
        if(!CanPlan(show,date)||details.DurationSeconds<=0||
            details.Competitors.Any(c=>c.Revealed&&!c.WorkerUID.HasValue))
            throw new InvalidOperationException("Invalid advance match.");
        return new(uid,show.ScheduleUID,name,AdvanceSegmentKind.Match,false,null,date,
            details with {Competitors=Array.AsReadOnly(details.Competitors.ToArray()),
                ChampionshipUIDs=Array.AsReadOnly(details.ChampionshipUIDs.ToArray()),
                ProducerNotes=Array.AsReadOnly(details.ProducerNotes.ToArray())},null);
    }

    public static AdvanceSegment CreateAngle(int uid,ScheduledShow show,string name,DateOnly date,AdvanceAngleDetails details)
    {
        if(!CanPlan(show,date)||details.Parts.Count is <1 or >5||details.Parts.Any(p=>p.DurationSeconds<0||p.Roles.Count!=p.WorkerUIDs.Count))
            throw new InvalidOperationException("Invalid advance angle.");
        DescriptiveTextRules.Validate(details.Output,nameof(details.Output));
        var parts=details.Parts.Select(p=>p with {WorkerUIDs=Array.AsReadOnly(p.WorkerUIDs.ToArray()),Roles=Array.AsReadOnly(p.Roles.ToArray())}).ToArray();
        return new(uid,show.ScheduleUID,name,AdvanceSegmentKind.Angle,false,null,date,null,
            details with {Parts=Array.AsReadOnly(parts)});
    }

    public static AdvanceSegment SetAnnounced(AdvanceSegment segment,bool announced,DateOnly date)=>
        segment.Announced==announced?segment:segment with {Announced=announced,AnnouncedDate=announced?date:null};

    public static string ParticipantLabel(AdvanceParticipant participant,Func<int,string> name,bool publicView)=>
        !participant.WorkerUID.HasValue||(publicView&&!participant.Revealed)?"To Be Announced":name(participant.WorkerUID.Value);

    public static IReadOnlyList<int> PromotionalWorkerUIDs(AdvanceSegment segment,bool advanceBookingEnabled)=>
        !advanceBookingEnabled||!segment.Announced?Array.Empty<int>():
        Array.AsReadOnly((segment.Kind==AdvanceSegmentKind.Match
            ?segment.Match!.Competitors.Where(p=>p.Revealed&&p.WorkerUID.HasValue).Select(p=>p.WorkerUID!.Value)
            :segment.Angle!.Parts.SelectMany(p=>p.WorkerUIDs)).Distinct().ToArray());

    // Private planning is unaffected. Final policy evaluates actual announcement fulfillment; no penalty amount here.
    public static AdvanceBookingEffects Effects(bool enabled,bool announced,bool occurred)=>
        Effects(enabled,enabled,announced,occurred);
    public static AdvanceBookingEffects Effects(bool bonuses,bool penalties,bool announced,bool occurred)=>
        new(bonuses&&announced,penalties&&announced&&!occurred,penalties&&announced&&!occurred);
    public static AdvanceBookingEffects Effects(PlayerPreferenceContext preferences,int companyUID,bool announced,bool occurred)=>
        Effects(PlayerPreferenceRules.Enabled(preferences,companyUID,PlayerPreference.AdvanceBookingBonuses),
            PlayerPreferenceRules.Enabled(preferences,companyUID,PlayerPreference.AdvanceBookingPenalties),announced,occurred);

    public static AdvanceSegment Move(AdvanceSegment segment,ScheduledShow destination,DateOnly date)=>
        CanPlan(destination,date)?segment with {ScheduleUID=destination.ScheduleUID}:
        throw new InvalidOperationException("Destination show is not available for advance booking.");

    // Explicit import only; no automatic population, no implicit removal from advance plans.
    public static bool CanImport(AdvanceSegment segment,int activeScheduleUID,bool playerRequested)=>
        playerRequested&&segment.ScheduleUID==activeScheduleUID;

    public static string ResolveAngleOutput(AdvanceAngleDetails details,Func<AdvanceAngleDetails,string> genericDescription)=>
        string.IsNullOrWhiteSpace(details.Output)?genericDescription(details):details.Output;

    public static bool ValidObjectionResponse(BookingObjectionResponse response)=>Enum.IsDefined(response);

    // Supplied sales and projection are outputs of the future Attendance engine. Only actual capacity and
    // approved phase/date gates are enforced. One processing result per occurrence per date.
    public static TicketSaleResult ProcessTickets(ScheduledShow show,DateOnly date,int capacity,int requestedSales,
        decimal ticketPrice,int projectedAttendance)
    {
        if(capacity<0||requestedSales<0||ticketPrice<0m||projectedAttendance<0||show.TicketsSold<0||show.TicketsSold>capacity)
            throw new ArgumentOutOfRangeException(nameof(capacity));
        if(!show.Announced||!CanPlan(show,date)||show.AnnouncedDate.HasValue&&date<show.AnnouncedDate.Value||
            show.LastTicketProcessing.HasValue&&date<=show.LastTicketProcessing.Value)
            return new(show,0,0m,false);
        var sold=Math.Min(requestedSales,capacity-show.TicketsSold);
        var revenue=sold*ticketPrice;
        return new(show with {TicketsSold=show.TicketsSold+sold,TicketRevenue=show.TicketRevenue+revenue,
            ProjectedAttendance=Math.Clamp(projectedAttendance,show.TicketsSold+sold,capacity),LastTicketProcessing=date},sold,revenue,true);
    }

    public static TicketSalesAssessment AssessSales(int sold,int capacity,decimal expectedSales,
        Func<int,decimal,TicketSalesAssessment> progressionEvaluator)
    {
        if(sold<0||capacity<0||sold>capacity||expectedSales<0)throw new ArgumentOutOfRangeException(nameof(sold));
        if(capacity>0&&sold==capacity)return TicketSalesAssessment.SoldOut;
        var result=progressionEvaluator(sold,expectedSales);
        if(!Enum.IsDefined(result)||result==TicketSalesAssessment.SoldOut)
            throw new InvalidOperationException("Assessment must use expected sales progression.");
        return result;
    }
}
