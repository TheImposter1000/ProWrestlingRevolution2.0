using PWR.Gameplay.Management;

namespace PWR.Gameplay.TrainingFacilities;

public enum TryoutStatus { Scheduled,InProgress,AwaitingGraduation,Completed }
public sealed record FacilityConfiguration(int FacilityUID,int OwnerCompanyUID,int ManagingCompanyUID,
    TrainingFacilityType Type,bool Operational,bool AllowGraduations,byte GraduationMonth,
    int TrainingQuality,int Facilities,byte TryoutDuration,DateOnly? GraduationBlockedUntil,
    byte? PendingGraduationMonth=null,DateOnly? GraduationChangeDate=null);
public sealed record FacilityTryout(int UID,int FacilityUID,int ManagingCompanyUID,int HeadOfTalentDevelopmentUID,
    DateOnly StartDate,DateOnly EndDate,DateOnly GraduationDate,byte Duration,decimal Cost,
    int ExpectedGraduates,decimal RecruitmentQuality,TryoutStatus Status);
public sealed record TryoutStart(FacilityTryout Cycle,decimal FundsAfter);
public sealed record TryoutRecruitment(int ExpectedGraduates,decimal RecruitmentQuality);
public sealed record TryoutConclusion(FacilityTryout Cycle,string EmailBody);
public sealed record GraduationMonthRequest(FacilityConfiguration Facility,string EmailBody);

public static class PerformanceCentreTryoutRules
{
    public const decimal CostPerDay=5_000m;
    // TODO(PWR-TD-06): Reconcile facility management fields, organization authority and actual edit entrypoints.
    // TODO(PWR-TD-07): Finalize annual graduation day, first cycle, delayed month changes and conflicting schedules.
    // TODO(PWR-TD-08): Finalize applicant nationality, recruitment quality and hidden committed candidate generation.
    // TODO(PWR-TD-09): Finalize tryout expense posting, payer, insufficient funds and interrupted cycles.
    // TODO(PWR-TD-10): Persist cycle/candidate commitments, scheduling, lock and graduation atomically; integrate AI and editor.

    public static bool ValidDuration(byte days)=>days is >=1 and <=3;
    public static bool FormalSchedule(FacilityConfiguration f)=>f.Operational&&f.Type==TrainingFacilityType.PerformanceCenter&&
        f.AllowGraduations&&f.GraduationMonth is >=1 and <=12;
    private static bool ValidConfig(FacilityConfiguration f)=>f.FacilityUID>0&&f.OwnerCompanyUID>0&&f.ManagingCompanyUID>0&&
        Enum.IsDefined(f.Type)&&f.GraduationMonth<=12&&f.TrainingQuality is >=0 and <=100&&f.Facilities is >=0 and <=100&&
        ValidDuration(f.TryoutDuration);
    // Owner's wider organization (root parent and direct children). No ownership transfer.
    private static int Root(int company,IReadOnlyDictionary<int,int?> parents)=>parents[company]??company;
    public static bool SameOrganization(int first,int second,IReadOnlyDictionary<int,int?> parents)=>
        parents.ContainsKey(first)&&parents.ContainsKey(second)&&Root(first,parents)==Root(second,parents);
    public static bool IsLocked(int facilityUID,IEnumerable<FacilityTryout> cycles)=>
        cycles.Any(c=>c.FacilityUID==facilityUID&&c.Status is TryoutStatus.InProgress or TryoutStatus.AwaitingGraduation);
    public static void RequireEditable(FacilityConfiguration f,IEnumerable<FacilityTryout> cycles)
    {
        if(IsLocked(f.FacilityUID,cycles))
            throw new InvalidOperationException("Performance Centre configuration is locked until the committed graduating class graduates.");
    }
    // All existing facility edit commands (including upgrade, downgrade and other settings) must call RequireEditable.
    public static FacilityConfiguration Edit(FacilityConfiguration current,FacilityConfiguration proposed,
        IReadOnlyDictionary<int,int?> parents,IEnumerable<FacilityTryout> cycles)
    {
        RequireEditable(current,cycles);
        if(!ValidConfig(proposed)||current.FacilityUID!=proposed.FacilityUID||current.OwnerCompanyUID!=proposed.OwnerCompanyUID||
            current.Type!=proposed.Type||current.GraduationMonth!=proposed.GraduationMonth||
            current.PendingGraduationMonth!=proposed.PendingGraduationMonth||current.GraduationChangeDate!=proposed.GraduationChangeDate||
            !SameOrganization(proposed.OwnerCompanyUID,proposed.ManagingCompanyUID,parents)||
            proposed.ManagingCompanyUID!=current.ManagingCompanyUID&&proposed.Type!=TrainingFacilityType.PerformanceCenter)
            throw new InvalidOperationException("Invalid configuration change; request graduation month changes separately.");
        return proposed;
    }
    public static int? ResolveConductor(FacilityConfiguration f,IReadOnlyDictionary<int,int?> parents,
        Func<int,int?> appointedAdvisor,Func<int,int,bool> eligible)
    {
        if(!FormalSchedule(f)||!SameOrganization(f.OwnerCompanyUID,f.ManagingCompanyUID,parents))return null;
        int? local=appointedAdvisor(f.ManagingCompanyUID);
        if(local.HasValue&&eligible(f.ManagingCompanyUID,local.Value))return local;
        // Fallback only when child has no appointed advisor; ineligible incumbent remains unresolved.
        int root=Root(f.ManagingCompanyUID,parents);
        if(local.HasValue||root==f.ManagingCompanyUID)return null;
        int? parent=appointedAdvisor(root);
        return parent.HasValue&&eligible(root,parent.Value)?parent:null;
    }
    public static DateOnly TryoutDate(DateOnly graduationDate)=>graduationDate.AddMonths(-6);
    public static decimal TryoutCost(byte duration)=>ValidDuration(duration)?duration*CostPerDay:
        throw new ArgumentOutOfRangeException(nameof(duration));
    public static bool CanSchedule(FacilityConfiguration f,DateOnly graduationDate,int? conductor,
        IEnumerable<FacilityTryout> history)
    {
        return ValidConfig(f)&&FormalSchedule(f)&&conductor is >0&&graduationDate.Month==f.GraduationMonth&&
            (!f.GraduationBlockedUntil.HasValue||graduationDate>=f.GraduationBlockedUntil.Value)&&
            !IsLocked(f.FacilityUID,history)&&!history.Any(c=>c.FacilityUID==f.FacilityUID&&c.GraduationDate.Year==graduationDate.Year);
    }
    public static FacilityTryout Schedule(int uid,FacilityConfiguration f,DateOnly graduationDate,int conductor,
        IEnumerable<FacilityTryout> history)
    {
        var rows=history.ToArray();
        if(uid<=0||rows.Any(c=>c.UID==uid)||!CanSchedule(f,graduationDate,conductor,rows))
            throw new InvalidOperationException("Formal tryout cannot be scheduled.");
        var start=TryoutDate(graduationDate);
        return new(uid,f.FacilityUID,f.ManagingCompanyUID,conductor,start,start.AddDays(f.TryoutDuration-1),
            graduationDate,f.TryoutDuration,TryoutCost(f.TryoutDuration),0,0m,TryoutStatus.Scheduled);
    }
    public static TryoutStart Begin(FacilityConfiguration f,FacilityTryout scheduled,DateOnly date,decimal funds,
        int? confirmedConductor,IEnumerable<FacilityTryout> history)
    {
        var rows=history.ToArray();
        if(!ValidConfig(f)||!FormalSchedule(f)||scheduled.FacilityUID!=f.FacilityUID||scheduled.Status!=TryoutStatus.Scheduled||
            date!=scheduled.StartDate||scheduled.StartDate!=TryoutDate(scheduled.GraduationDate)||
            scheduled.GraduationDate.Month!=f.GraduationMonth||scheduled.Duration!=f.TryoutDuration||
            scheduled.EndDate!=date.AddDays(scheduled.Duration-1)||scheduled.Cost!=TryoutCost(scheduled.Duration)||
            scheduled.ManagingCompanyUID!=f.ManagingCompanyUID||confirmedConductor is not >0||
            !rows.Any(c=>c==scheduled)||rows.Any(c=>c.FacilityUID==f.FacilityUID&&c.UID!=scheduled.UID&&
                (c.GraduationDate.Year==scheduled.GraduationDate.Year||c.Status is TryoutStatus.InProgress or TryoutStatus.AwaitingGraduation)))
            throw new InvalidOperationException("Tryout cannot commence or has already commenced.");
        // Expense is mandatory when scheduled cycle starts. Deficit treatment pending Finance review.
        return new(scheduled with {Status=TryoutStatus.InProgress,HeadOfTalentDevelopmentUID=confirmedConductor.Value},
            funds-scheduled.Cost);
    }
    // Existing graduate generator must commit hidden candidate data with this result, not regenerate on load.
    // Recruitment evaluator receives location/skills through caller and the fixed capacity, duration and conducting advisor.
    public static TryoutConclusion Conclude(FacilityConfiguration f,FacilityTryout cycle,DateOnly date,
        int graduatesAlreadyCounted,Func<FacilityTryout,int,TryoutRecruitment> recruit)
    {
        if(cycle.FacilityUID!=f.FacilityUID||cycle.Status!=TryoutStatus.InProgress||date<cycle.EndDate||date>=cycle.GraduationDate)
            throw new InvalidOperationException("Tryout is not ready to conclude.");
        int capacity=TrainingFacilityRules.RemainingGraduateCapacity(f.Facilities,graduatesAlreadyCounted);
        var result=recruit(cycle,capacity);
        if(result.ExpectedGraduates<0||result.ExpectedGraduates>capacity||result.RecruitmentQuality<0m)
            throw new InvalidOperationException("Recruitment exceeds capacity or is invalid.");
        var updated=cycle with {ExpectedGraduates=result.ExpectedGraduates,RecruitmentQuality=result.RecruitmentQuality,
            Status=TryoutStatus.AwaitingGraduation};
        return new(updated,$"{result.ExpectedGraduates} successful candidates are scheduled to graduate on {cycle.GraduationDate:dd MMMM yyyy}.");
    }
    // Graduation commits the existing candidate class, using Training Quality/Facilities separately from recruitment.
    public static FacilityTryout CompleteGraduation(FacilityConfiguration f,FacilityTryout cycle,DateOnly date,int graduatedCount)
    {
        if(cycle.FacilityUID!=f.FacilityUID||cycle.Status!=TryoutStatus.AwaitingGraduation||date!=cycle.GraduationDate||
            graduatedCount!=cycle.ExpectedGraduates)
            throw new InvalidOperationException("Graduation must use the committed class.");
        return cycle with {Status=TryoutStatus.Completed};
    }
    public static bool UseOrdinaryGraduation(FacilityConfiguration f,DateOnly graduationDate,IEnumerable<FacilityTryout> cycles)=>
        !cycles.Any(c=>c.FacilityUID==f.FacilityUID&&c.GraduationDate.Year==graduationDate.Year&&c.Status!=TryoutStatus.Scheduled);
    public static GraduationMonthRequest RequestGraduationMonth(FacilityConfiguration f,byte month,DateOnly date,
        IEnumerable<FacilityTryout> cycles,Func<int,int,int> randomDays)
    {
        RequireEditable(f,cycles);
        if(!ValidConfig(f)||month>12||month==f.GraduationMonth||f.PendingGraduationMonth.HasValue||f.GraduationChangeDate.HasValue)
            throw new InvalidOperationException("Graduation change unavailable.");
        int delay=randomDays(30,90);
        if(delay is <30 or >90)throw new InvalidOperationException("Invalid implementation delay.");
        var due=date.AddDays(delay);
        return new(f with {PendingGraduationMonth=month,GraduationChangeDate=due},
            $"The graduation schedule change is scheduled for implementation on {due:dd MMMM yyyy}.");
    }
    // A pending change must never bypass a formal lock. Supplied policy checks six-month scheduling compatibility.
    public static FacilityConfiguration ApplyGraduationMonth(FacilityConfiguration f,DateOnly date,
        IEnumerable<FacilityTryout> cycles,Func<FacilityConfiguration,byte,DateOnly,bool> compatible)
    {
        if(!f.PendingGraduationMonth.HasValue||!f.GraduationChangeDate.HasValue||date<f.GraduationChangeDate.Value||
            IsLocked(f.FacilityUID,cycles)||!compatible(f,f.PendingGraduationMonth.Value,date))return f;
        return f with {GraduationMonth=f.PendingGraduationMonth.Value,PendingGraduationMonth=null,GraduationChangeDate=null};
    }
}
