namespace PWR.Gameplay.Workers;

// Catalogue keys are domain names, not verified legacy MDB Reason values.
public enum WorkerAvailability { FullyAvailable,NonphysicalOnly,Unavailable }
public enum AbsencePhase { AM,PM }
public enum SurgeryOutcome { Successful,Unsuccessful }
public enum AbsenceNoticeKind { UpcomingReturn,ReturningToday,UpcomingAbsence }
public sealed record AbsenceReasonDefinition(int Code,string Name,bool Injury);
public sealed record RecoveryHealth(decimal? Head,decimal? Body,decimal? Arms,decimal? Legs);
public sealed record WorkerAbsence(int UID,int WorkerUID,int Reason,string ReasonName,int DaysLeft,
    bool Surgery,RecoveryHealth ReturnHealth);
public sealed record AbsenceRecovery(int AbsenceUID,int WorkerUID,RecoveryHealth Health);
public sealed record AbsenceDayResult(IReadOnlyList<WorkerAbsence> Active,IReadOnlyList<WorkerAbsence> Resolved,
    IReadOnlyList<AbsenceRecovery> InjuryRecoveries,DateOnly ProcessedThrough);
public sealed record AbsenceNotice(int WorkerUID,int LinkUID,AbsenceNoticeKind Kind,DateOnly RelevantDate);
public sealed record ScheduledAbsence(int UID,int WorkerUID,DateOnly BeginsOn);
public sealed record AbsenceDisplayEntry(int WorkerUID,string Name,string Picture,string Reason,
    int DaysLeft,DateOnly ExpectedReturn,WorkerAvailability Availability,bool SurgeryAvailable,bool IsSuspension);

public static class WorkerAbsenceRules
{
    // TODO(PWR-WA-01): Verify tblAway, tblStartAway, tblStartInjury physical types and existing Reason/Surgery codes.
    // TODO(PWR-WA-02): Finalize injury-specific availability, recovery health calculations and simultaneous injury recovery.
    // TODO(PWR-WA-03): Finalize surgery eligibility, risk information, probabilities, duration/health adjustments.
    // TODO(PWR-WA-04): Finalize leave/outside obligation durations, pay obligations, morale and AI decisions.
    // TODO(PWR-WA-05): Connect global daily checkpoint, starting data, suspensions, booking and Assistant; no new fields.
    public static IReadOnlyList<string> InitialReasons { get; }=Array.AsReadOnly(new[]{
        "Injury","Illness","Paid Time Off","Unpaid Time Off","Personal Leave","Maternity Leave",
        "Paternity Leave","Movie Filming","Music Tour","Other Commitments"});
    public static bool CanAccess(AbsencePhase phase)=>phase is AbsencePhase.AM or AbsencePhase.PM;

    public static WorkerAbsence Create(int uid,int workerUID,AbsenceReasonDefinition reason,int days,
        RecoveryHealth health)
    {
        if(uid<=0||workerUID<=0||days<=0||string.IsNullOrWhiteSpace(reason.Name))
            throw new ArgumentException("Invalid absence.");
        return new(uid,workerUID,reason.Code,reason.Name,days,false,health);
    }

    public static DateOnly ExpectedReturn(DateOnly date,int daysLeft)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(daysLeft);
        return date.AddDays(daysLeft);
    }

    // Global processing includes unemployed workers. Persist the result and existing day checkpoint atomically.
    // Injury classification is resolved from the verified reason catalogue; no guessed numeric reason codes.
    public static AbsenceDayResult ProcessDay(IEnumerable<WorkerAbsence> absences,DateOnly processedThrough,
        DateOnly date,Func<int,bool> isInjuryReason)
    {
        var rows=absences.ToArray();
        if(rows.Select(a=>a.UID).Distinct().Count()!=rows.Length||rows.Any(a=>a.DaysLeft<0))
            throw new InvalidOperationException("Invalid absence records.");
        if(date<=processedThrough)
            return new(Array.AsReadOnly(rows),Array.Empty<WorkerAbsence>(),Array.Empty<AbsenceRecovery>(),processedThrough);
        if(date!=processedThrough.AddDays(1)) throw new InvalidOperationException("Process each day in sequence.");
        var decremented=rows.Select(a=>a with {DaysLeft=Math.Max(0,a.DaysLeft-1)}).ToArray();
        var resolved=decremented.Where(a=>a.DaysLeft==0).ToArray();
        return new(Array.AsReadOnly(decremented.Where(a=>a.DaysLeft>0).ToArray()),Array.AsReadOnly(resolved),
            Array.AsReadOnly(resolved.Where(a=>isInjuryReason(a.Reason))
                .Select(a=>new AbsenceRecovery(a.UID,a.WorkerUID,a.ReturnHealth)).ToArray()),date);
    }

    // Combine every active absence and applicable suspension restriction, retaining the most restrictive.
    public static WorkerAvailability EffectiveAvailability(int workerUID,IEnumerable<WorkerAbsence> absences,
        Func<WorkerAbsence,WorkerAvailability> restriction,IEnumerable<WorkerAvailability> suspensionRestrictions)
    {
        var values=absences.Where(a=>a.WorkerUID==workerUID&&a.DaysLeft>0)
            .Select(restriction).Concat(suspensionRestrictions).ToArray();
        if(values.Any(v=>!Enum.IsDefined(v))) throw new InvalidOperationException("Unknown availability.");
        return values.DefaultIfEmpty(WorkerAvailability.FullyAvailable).Max();
    }

    public static bool CanBook(WorkerAvailability availability,bool compatibleNonphysicalSegment)=>availability switch
    {
        WorkerAvailability.FullyAvailable=>true,
        WorkerAvailability.NonphysicalOnly=>compatibleNonphysicalSegment,
        _=>false
    };

    public static bool RequiresBookingWarning(WorkerAvailability availability,bool compatibleNonphysicalSegment)=>
        !CanBook(availability,compatibleNonphysicalSegment);

    public static bool CanAuthorizeSurgery(WorkerAbsence absence,bool injuryReason,bool definitionPermits)=>
        injuryReason&&definitionPermits&&!absence.Surgery&&absence.DaysLeft>=21;

    // Risk disclosure is required before authorization. Outcome/health policy is supplied, never randomized here.
    // A surgery is marked so the same absence cannot be operated on repeatedly; review legacy status semantics.
    public static WorkerAbsence AuthorizeSurgery(WorkerAbsence absence,bool injuryReason,bool definitionPermits,
        bool risksDisclosed,bool authorized,SurgeryOutcome outcome,int adjustedDays,RecoveryHealth adjustedHealth)
    {
        if(!CanAuthorizeSurgery(absence,injuryReason,definitionPermits)||!risksDisclosed||!authorized||
            !Enum.IsDefined(outcome)||adjustedDays<0)
            throw new InvalidOperationException("Surgery is not authorized or eligible.");
        if((outcome==SurgeryOutcome.Successful&&adjustedDays>absence.DaysLeft)||
            (outcome==SurgeryOutcome.Unsuccessful&&adjustedDays<absence.DaysLeft))
            throw new ArgumentException("Recovery adjustment contradicts surgery outcome.");
        return absence with {Surgery=true,DaysLeft=adjustedDays,ReturnHealth=adjustedHealth};
    }

    // No automatic rewrite of booking. Caller selects applicable company employees for display/notifications.
    // Returning today is generated from today's resolved absences, not erased with the active row.
    public static IReadOnlyList<AbsenceNotice> Notices(DateOnly date,IEnumerable<WorkerAbsence> active,
        IEnumerable<WorkerAbsence> resolvedToday,IEnumerable<ScheduledAbsence> scheduled)
    {
        var result=active.Where(a=>a.DaysLeft is >=1 and <=7)
            .Select(a=>new AbsenceNotice(a.WorkerUID,a.UID,AbsenceNoticeKind.UpcomingReturn,ExpectedReturn(date,a.DaysLeft)))
            .Concat(resolvedToday.Select(a=>new AbsenceNotice(a.WorkerUID,a.UID,AbsenceNoticeKind.ReturningToday,date)))
            .Concat(scheduled.Where(a=>a.BeginsOn>=date&&a.BeginsOn.DayNumber-date.DayNumber<=7)
                .Select(a=>new AbsenceNotice(a.WorkerUID,a.UID,AbsenceNoticeKind.UpcomingAbsence,a.BeginsOn)));
        return Array.AsReadOnly(result.Distinct().ToArray());
    }

    public static IReadOnlyList<AbsenceDisplayEntry> ForCompany(IEnumerable<AbsenceDisplayEntry> absences,
        IEnumerable<AbsenceDisplayEntry> separateSuspensionRows,IReadOnlySet<int> employeeUIDs)=>
        Array.AsReadOnly(absences.Concat(separateSuspensionRows).Where(a=>employeeUIDs.Contains(a.WorkerUID)).ToArray());
}
