using PWR.Gameplay.Management;
using PWR.Booking;
using PWR.Gameplay.CompanySizes;
using PWR.Gameplay.Ratings;

namespace PWR.Gameplay.Backstage;

public enum BackstageActivity { WorkerFood,WorkerGathering,WorkerCelebration,TeamBuilding,MajorCelebration }
public enum BackstageIncidentSeverity { MinorPositive,ModeratePositive,MajorPositive,MinorNegative,ModerateNegative,MajorNegative }
public enum BackstageManagementDecision { ComplimentaryMeal,SocialGathering,RosterWideBonus,MajorCelebration,UnpaidWages,WidespreadWageReductions,MassLayoffs }
public enum CollectiveDisciplineReaction { StrongApproval,MildApproval,Neutral,MildDisapproval,StrongDisapproval }
public enum OtherFactorKind { Activity,Incident,ShowPerformance,SizeChange,Management,Discipline }
// All types below are logical runtime state, not approved new tables/fields.
// A shared canonical event identity must be supplied by the originating system, regardless of descriptive category.
public sealed record OtherFactor(string Origin,int CompanyUID,OtherFactorKind Kind,string Circumstance,
    decimal Points,DateOnly Activated,DateOnly? Expires,string Description);
public sealed record OtherFactorState(int CompanyUID,IReadOnlyList<OtherFactor> Factors,IReadOnlySet<string> ProcessedOrigins,
    DateOnly? LastQualifyingShowDate);
public sealed record OtherFactorChange(OtherFactorState State,bool Applied);
public sealed record FactorTerms(decimal Points,int? Days);

public static class BackstageFactorRules
{
    // TODO(PWR-BS-08): Actual activity/incident/management eligibility, severity, costs, event identity and descriptions.
    // TODO(PWR-BS-09): Integrate authoritative pre-show regional popularity, completed show result, kind and completion order.
    // TODO(PWR-BS-10): Confirm repeated factor stacking and multiple Size change replacement; explicit selection policy.
    // TODO(PWR-BS-11): Integrate collective disciplinary reaction with existing WorkerBehaviourRules; no separate reaction generator.
    // TODO(PWR-BS-12): Reconcile durable origin/checkpoint, activation/expiry/resolution and existing tblLockerRoom storage.
    public static OtherFactorState Empty(int companyUID)=>companyUID>0?
        new(companyUID,Array.Empty<OtherFactor>(),new HashSet<string>(StringComparer.Ordinal),null):
        throw new ArgumentOutOfRangeException(nameof(companyUID));

    public static FactorTerms ActivityTerms(BackstageActivity activity)=>activity switch
    {
        BackstageActivity.WorkerFood=>new(1m,7),BackstageActivity.WorkerGathering=>new(2m,14),
        BackstageActivity.WorkerCelebration or BackstageActivity.TeamBuilding=>new(3m,14),
        BackstageActivity.MajorCelebration=>new(5m,30),_=>throw new ArgumentOutOfRangeException(nameof(activity))
    };
    public static FactorTerms IncidentTerms(BackstageIncidentSeverity severity)=>severity switch
    {
        BackstageIncidentSeverity.MinorPositive=>new(1m,7),BackstageIncidentSeverity.ModeratePositive=>new(3m,14),
        BackstageIncidentSeverity.MajorPositive=>new(5m,30),BackstageIncidentSeverity.MinorNegative=>new(-1m,7),
        BackstageIncidentSeverity.ModerateNegative=>new(-3m,14),BackstageIncidentSeverity.MajorNegative=>new(-5m,30),
        _=>throw new ArgumentOutOfRangeException(nameof(severity))
    };
    public static FactorTerms ManagementTerms(BackstageManagementDecision decision)=>decision switch
    {
        BackstageManagementDecision.ComplimentaryMeal=>new(1m,7),BackstageManagementDecision.SocialGathering=>new(2m,14),
        BackstageManagementDecision.RosterWideBonus=>new(3m,14),BackstageManagementDecision.MajorCelebration=>new(5m,30),
        BackstageManagementDecision.UnpaidWages=>new(-5m,null),
        BackstageManagementDecision.WidespreadWageReductions or BackstageManagementDecision.MassLayoffs=>new(-5m,30),
        _=>throw new ArgumentOutOfRangeException(nameof(decision))
    };
    public static FactorTerms DisciplineTerms(CollectiveDisciplineReaction reaction)=>reaction switch
    {
        CollectiveDisciplineReaction.StrongApproval=>new(3m,14),CollectiveDisciplineReaction.MildApproval=>new(1m,7),
        CollectiveDisciplineReaction.Neutral=>new(0m,0),CollectiveDisciplineReaction.MildDisapproval=>new(-1m,7),
        CollectiveDisciplineReaction.StrongDisapproval=>new(-3m,14),_=>throw new ArgumentOutOfRangeException(nameof(reaction))
    };
    public static FactorTerms ShowTerms(int finalRating,int priorHostPopularity)
    {
        BackstageInfluenceRules.Score(finalRating);BackstageInfluenceRules.Score(priorHostPopularity);
        int difference=finalRating-priorHostPopularity,magnitude=Math.Abs(difference),sign=Math.Sign(difference);
        return magnitude<=10?new(0m,0):magnitude<=20?new(sign,7):magnitude<=40?new(3m*sign,14):new(5m*sign,30);
    }
    public static bool EligibleShow(SupplementaryShowKind kind)=>kind is SupplementaryShowKind.Event or SupplementaryShowKind.TVSpecial;
    private static void Validate(OtherFactorState state)
    {
        if(state.CompanyUID<=0||state.ProcessedOrigins.Any(string.IsNullOrWhiteSpace)||
            state.Factors.Any(f=>f.CompanyUID!=state.CompanyUID||string.IsNullOrWhiteSpace(f.Origin)||
                string.IsNullOrWhiteSpace(f.Circumstance)||string.IsNullOrWhiteSpace(f.Description)||
                !Enum.IsDefined(f.Kind)||f.Points==0m||f.Expires.HasValue&&f.Expires.Value<=f.Activated||
                !state.ProcessedOrigins.Contains(f.Origin)||
                f.Kind==OtherFactorKind.ShowPerformance&&(!state.LastQualifyingShowDate.HasValue||state.LastQualifyingShowDate.Value!=f.Activated))||
            state.Factors.Select(f=>f.Origin).Distinct(StringComparer.Ordinal).Count()!=state.Factors.Count||
            state.Factors.Count(f=>f.Kind==OtherFactorKind.ShowPerformance)>1)
            throw new InvalidOperationException("Invalid persisted Other Factor state.");
    }

    // Process completed, authoritative events only. Never call merely to recalculate a view.
    // Caller must atomically commit returned state plus originating event/effects; reuse existing history/checkpoints.
    private static OtherFactorChange Add(OtherFactorState state,string origin,DateOnly date,OtherFactorKind kind,
        string circumstance,FactorTerms terms,string description)
    {
        Validate(state);
        if(string.IsNullOrWhiteSpace(origin)||string.IsNullOrWhiteSpace(description)||string.IsNullOrWhiteSpace(circumstance))
            throw new ArgumentException("A factual originating event and description are required.");
        if(state.ProcessedOrigins.Contains(origin))return new(state,false);
        if(kind==OtherFactorKind.ShowPerformance&&state.LastQualifyingShowDate.HasValue&&date<state.LastQualifyingShowDate.Value)
            throw new InvalidOperationException("Process qualifying shows in authoritative completion order.");
        var factors=state.Factors.Where(f=>kind!=OtherFactorKind.ShowPerformance||f.Kind!=OtherFactorKind.ShowPerformance).ToList();
        if(terms.Points!=0m)
            factors.Add(new(origin,state.CompanyUID,kind,circumstance,terms.Points,date,terms.Days.HasValue?date.AddDays(terms.Days.Value):null,description));
        var processed=new HashSet<string>(state.ProcessedOrigins,StringComparer.Ordinal){origin};
        var next=new OtherFactorState(state.CompanyUID,factors.AsReadOnly(),processed,
            kind==OtherFactorKind.ShowPerformance?date:state.LastQualifyingShowDate);
        Validate(next);return new(next,true);
    }
    public static OtherFactorChange RecordActivity(OtherFactorState state,string origin,DateOnly date,BackstageActivity activity,string description,
        MoraleOfficerCoordination? coordination=null)
    {
        // Actual activity execution only; replay preserves original points and duration.
        Validate(state);
        if(state.ProcessedOrigins.Contains(origin))return new(state,false);
        return Add(state,origin,date,OtherFactorKind.Activity,activity.ToString(),
            MoraleOfficerRules.ActivityTerms(state.CompanyUID,origin,date,activity,coordination),description);
    }
    public static OtherFactorChange RecordIncident(OtherFactorState state,string origin,DateOnly date,BackstageIncidentSeverity? severity,string description)
    {
        if(!severity.HasValue)return new(state,false);
        return Add(state,origin,date,OtherFactorKind.Incident,severity.Value.ToString(),IncidentTerms(severity.Value),description);
    }
    public static OtherFactorChange RecordManagement(OtherFactorState state,string origin,DateOnly date,BackstageManagementDecision decision,string description)=>
        Add(state,origin,date,OtherFactorKind.Management,decision.ToString(),ManagementTerms(decision),description);
    public static OtherFactorChange RecordDiscipline(OtherFactorState state,string origin,DateOnly date,CollectiveDisciplineReaction reaction,string description)=>
        Add(state,origin,date,OtherFactorKind.Discipline,reaction.ToString(),DisciplineTerms(reaction),description);

    // Actual exposure incident only; no daily penalty just for a confidential appointment.
    // TODO(PWR-SO-12): Actual exposure severity/awareness and durable source identity.
    public static FactorTerms StoogeExposureTerms(StoogeExposure exposure)=>exposure switch
    {
        StoogeExposure.Unknown=>new(0m,0),StoogeExposure.MinorSuspicion=>new(-1m,7),
        StoogeExposure.DiscoveredReporting=>new(-3m,14),StoogeExposure.WidespreadResentment=>new(-5m,30),
        StoogeExposure.ExposedManipulating=>new(-10m,60),_=>throw new ArgumentOutOfRangeException(nameof(exposure))
    };
    public static OtherFactorChange RecordStoogeExposure(OtherFactorState state,string origin,DateOnly date,bool actualExposure,StoogeExposure exposure)
    {
        var terms=StoogeExposureTerms(exposure);
        if(!actualExposure||terms.Points==0m)return new(state,false);
        // No source name or confidential worker UID is exposed in the shared Other Factors notice.
        return Add(state,origin,date,OtherFactorKind.Incident,$"StoogeExposure:{exposure}",terms,
            "Workers are unhappy about information being reported to management.");
    }

    // Supplied pre-performance snapshot must be the host-region whole Popularity BEFORE CompanyPopularity processing.
    // Same-day events must be presented in actual completion order; stable ScheduleUID is the origin.
    public static OtherFactorChange RecordShow(OtherFactorState state,ScheduledShow show,SupplementaryShowKind kind,
        ShowRatingResult rating,int priorHostPopularity,string publicShowName)
    {
        Validate(state);
        if(!Enum.IsDefined(kind))throw new ArgumentOutOfRangeException(nameof(kind));
        if(!EligibleShow(kind))return new(state,false);
        if(show.CompanyUID!=state.CompanyUID||show.ScheduleUID<=0||show.Status!=ScheduledShowStatus.Completed||
            show.Region<=0||rating.ScheduleUID!=show.ScheduleUID||rating.CompanyUID!=state.CompanyUID||
            rating.DisplayRating!=MatchRatingRules.Display(rating.FinalRating)||string.IsNullOrWhiteSpace(publicShowName))
            throw new InvalidOperationException("Use the authoritative completed qualifying show result.");
        var terms=ShowTerms(rating.DisplayRating,priorHostPopularity);
        string description=terms.Points>0m?$"The locker room is still buzzing following the success of {publicShowName}.":
            terms.Points<0m?$"The locker room is disappointed by the recent performance of {publicShowName}.":$"{publicShowName} performed within expectations.";
        return Add(state,$"show:{show.ScheduleUID}",show.ShowDate,OtherFactorKind.ShowPerformance,"QualifyingShow",terms,description);
    }
    public static OtherFactorChange RecordSizeChange(OtherFactorState state,string origin,DateOnly date,CompanySizeChange change,string companyName)
    {
        Validate(state);
        if(change.State.CompanyUID!=state.CompanyUID)throw new InvalidOperationException("Company identity mismatch.");
        if(!change.Changed)return new(state,false);
        int prior=CompanySizeRules.Code(change.PreviousSize),current=CompanySizeRules.Code(change.State.CurrentSize);
        if(prior==current||string.IsNullOrWhiteSpace(companyName))throw new InvalidOperationException("An actual official Size change is required.");
        bool growth=current>prior;
        return Add(state,origin,date,OtherFactorKind.SizeChange,"SizeChange",new(growth?5m:-5m,30),
            growth?$"There is considerable excitement following {companyName} becoming a {change.State.CurrentSize} company.":
            $"The locker room is disappointed by {companyName}'s recent decline in size.");
    }
    // Only the authoritative resolution of the underlying ongoing circumstance may remove it.
    // Processed origin remains, so reopening the old incident cannot recreate the factor.
    public static OtherFactorChange ResolveOngoing(OtherFactorState state,string origin,DateOnly resolutionDate)
    {
        Validate(state);
        var factor=state.Factors.SingleOrDefault(f=>f.Origin==origin);
        if(factor is null)return new(state,false);
        if(factor.Expires.HasValue||resolutionDate<factor.Activated)
            throw new InvalidOperationException("Only an unresolved ongoing circumstance can be resolved here.");
        return new(state with {Factors=Array.AsReadOnly(state.Factors.Where(f=>f.Origin!=origin).ToArray())},true);
    }
    // Start inclusive, expiry exclusive. Expired factors are read-only ignored, not renewed.
    public static bool Active(OtherFactor factor,DateOnly date)=>factor.Activated<=date&&(!factor.Expires.HasValue||date<factor.Expires.Value);
    public static IReadOnlyList<OtherFactor> ActiveFactors(OtherFactorState state,DateOnly date,
        Func<IReadOnlyList<OtherFactor>,IReadOnlySet<string>> repeatedFactorPolicy)
    {
        Validate(state);
        var active=state.Factors.Where(f=>Active(f,date)).ToArray();
        // Distinct sources combine; the exact overlap policy for repeated circumstances and Size changes is explicitly supplied.
        // Never suppress the single most recent show factor through an unrelated policy.
        var selected=new List<OtherFactor>();
        foreach(var group in active.GroupBy(f=>(f.Kind,f.Circumstance)))
        {
            var rows=group.ToArray();
            if(rows.Length==1){selected.Add(rows[0]);continue;}
            var ids=repeatedFactorPolicy(Array.AsReadOnly(rows));
            if(!ids.IsSubsetOf(rows.Select(f=>f.Origin)))throw new InvalidOperationException("Invalid repeated factor selection.");
            selected.AddRange(rows.Where(f=>ids.Contains(f.Origin)));
        }
        return selected.AsReadOnly();
    }
}
