using PWR.Gameplay.Attributes;
using PWR.Gameplay.Morale;
using PWR.Gameplay.Ratings;
using PWR.Gameplay.Preferences;

namespace PWR.Gameplay.Management;

// Logical roles and assessment direction only; never new database classifications.
public enum FigureheadRole { Figurehead, Heir }
public enum FigureheadDirection { Negative, Neutral, Positive }
public sealed record FigureheadWorker(int CompanyUid, int WorkerUid, string Name, bool Contracted,
    bool ActiveWrestler, bool Face, bool Heel, ContractPush? Push, decimal? StarQuality, decimal? Charisma,
    decimal? WorldwidePopularity, IReadOnlySet<int> PermanentAttributes, bool AttributeEvidenceComplete = true);
public sealed record FigureheadState(int CompanyUid, int? FigureheadUid, int FigureheadDays, int? HeirUid, int HeirDays);
public sealed record FigureheadAssessmentLine(string Text, bool Positive);
public sealed record FigureheadAssessment(int CompanyUid, int WorkerUid, IReadOnlyList<FigureheadAssessmentLine> Lines, bool Complete)
{
    public int Green => Lines.Count(l => l.Positive);
    public int Red => Lines.Count(l => !l.Positive);
    // Unknown evidence cannot be treated as neutral or used to change business.
    public FigureheadDirection? Direction => !Complete ? null : Green > Red ? FigureheadDirection.Positive
        : Red > Green ? FigureheadDirection.Negative : FigureheadDirection.Neutral;
}
public enum FigureheadMoraleReason { Appointed, VoluntaryRemoval, MonthlyPositive, MonthlyNegative }
public sealed record FigureheadMoraleIntent(int CompanyUid, int WorkerUid, FigureheadRole Role, FigureheadMoraleReason Reason)
{
    // Reuse the existing Figurehead appointment event. Heir and monthly severity
    // are intentionally unresolved until the existing morale classifications are approved.
    public MoralePotential? ExistingPotential => Role == FigureheadRole.Figurehead && Reason is
        FigureheadMoraleReason.Appointed or FigureheadMoraleReason.VoluntaryRemoval
        ? MoraleSourceRules.AppointmentPotential(MoraleAppointment.Figurehead, Reason == FigureheadMoraleReason.VoluntaryRemoval) : null;
}
public sealed record FigureheadChange(FigureheadState State, IReadOnlyList<FigureheadMoraleIntent> Morale);
public sealed record FigureheadLifecycleFacts(int WorkerUid, bool LeftCompany, bool RetiredFromWrestling, bool Deceased);
public sealed record FigureheadAnnouncement(int CompanyUid, int ShowUid, int WorkerUid, bool PubliclyAnnounced);
public sealed record FigureheadAppearance(int CompanyUid, int ShowUid, int WorkerUid, DateOnly Date);
public sealed record FigureheadModifiers(decimal Attendance, decimal Viewership, decimal Merchandise, decimal WageDemand);

public static class FigureheadRules
{
    public const int EstablishedDays = 360;
    public const int FullEffectDays = 1800;

    private static readonly IReadOnlyDictionary<int, bool> Attributes = new Dictionary<int, bool>
        { [139]=true,[140]=true,[141]=false,[142]=false,[143]=true,[298]=false,[299]=false,[300]=true,[301]=true };

    public static FigureheadState Validate(FigureheadState state)
    {
        if (state.CompanyUid <= 0 || state.FigureheadUid is <= 0 || state.HeirUid is <= 0 ||
            state.FigureheadDays < 0 || state.HeirDays < 0 ||
            (!state.FigureheadUid.HasValue && state.FigureheadDays != 0) ||
            (!state.HeirUid.HasValue && state.HeirDays != 0) ||
            (state.FigureheadUid.HasValue && state.FigureheadUid == state.HeirUid))
            throw new ArgumentException("Invalid company Figurehead appointments or tenure.");
        return state;
    }

    public static decimal? WorldwidePopularity(IEnumerable<decimal?> regions)
    {
        var values = regions.ToArray();
        if (values.Length != 72 || values.Any(v => v is null or < 0m or > 100m)) return null;
        return values.Average(v => v!.Value);
    }

    public static bool Eligible(FigureheadState state, FigureheadRole role, FigureheadWorker worker)
    {
        Validate(state);
        if (!Enum.IsDefined(role)) throw new ArgumentOutOfRangeException(nameof(role));
        if (worker.CompanyUid != state.CompanyUid || worker.WorkerUid <= 0 || !worker.Contracted ||
            !worker.ActiveWrestler || !worker.Face || worker.Heel) return false;
        // Selecting the current Heir for Figurehead is a promotion; it never creates dual occupancy.
        return role == FigureheadRole.Figurehead ? worker.Push == ContractPush.MainEventer
            : state.FigureheadUid != worker.WorkerUid;
    }
    public static IReadOnlyList<FigureheadWorker> Candidates(FigureheadState state, FigureheadRole role, IEnumerable<FigureheadWorker> roster) =>
        Array.AsReadOnly(roster.Where(w => Eligible(state, role, w)).OrderBy(w => w.Name, StringComparer.OrdinalIgnoreCase)
            .ThenBy(w => w.WorkerUid).ToArray());

    private static bool Valid(decimal? value) => value is >= 0m and <= 100m;

    public static FigureheadAssessment Assess(FigureheadWorker worker, IEnumerable<FigureheadWorker> roster)
    {
        if (worker.CompanyUid <= 0 || worker.WorkerUid <= 0) throw new ArgumentException("Use the actual company worker.");
        var rows = roster.Where(w => w.CompanyUid == worker.CompanyUid && w.WorkerUid != worker.WorkerUid &&
            w.Contracted && w.ActiveWrestler).ToArray();
        if (rows.Select(r => r.WorkerUid).Distinct().Count() != rows.Length)
            throw new ArgumentException("Use one current record per contracted worker.");
        var complete = Valid(worker.StarQuality) && Valid(worker.Charisma) && Valid(worker.WorldwidePopularity) &&
            worker.AttributeEvidenceComplete && rows.All(r => r.Push.HasValue && Enum.IsDefined(r.Push.Value));
        var lines = new List<FigureheadAssessmentLine>();
        void Add(string s,bool positive) => lines.Add(new((positive ? "(+) " : "(-) ") + s,positive));
        void Band(decimal? score, string name)
        {
            if (!Valid(score)) return;
            if (score >= 80) Add("Exceptional " + name,true);
            else if (score >= 68) Add("Good " + name,true);
            else if (score >= 55) Add("Slightly lacking in " + name,false);
            else Add("Lacking in " + name,false);
        }
        Band(worker.StarQuality,"star quality");
        Band(worker.Charisma,"charisma");
        if (Valid(worker.WorldwidePopularity))
        {
            if (worker.WorldwidePopularity >= 75) Add("Extremely over",true);
            else if (worker.WorldwidePopularity >= 60) Add("Very over with the fans",true);
            else if (worker.WorldwidePopularity >= 45) Add("Moderately over with the fans",true);
            else Add("Not yet over enough with the fans",false);
        }
        foreach (var rival in rows.Where(w => w.Push == ContractPush.MainEventer).OrderBy(w => w.Name,StringComparer.OrdinalIgnoreCase).ThenBy(w => w.WorkerUid))
        {
            void Compare(decimal? a, decimal? b, string phrase)
            {
                if (!Valid(a) || !Valid(b)) { complete = false; return; }
                if (a > b) Add(rival.Name + " " + phrase,false);
            }
            Compare(rival.StarQuality,worker.StarQuality,"has more star quality");
            Compare(rival.Charisma,worker.Charisma,"is more charismatic");
            Compare(rival.WorldwidePopularity,worker.WorldwidePopularity,"is more over");
        }
        foreach (var (id, positive) in Attributes.OrderBy(p => p.Key))
            if (worker.PermanentAttributes.Contains(id))
                Add(WorkerAttributeRegistry.Definitions[id].Name, positive);
        if (worker.Heel) Add("Currently aligned as a Heel",false);
        return new(worker.CompanyUid, worker.WorkerUid, Array.AsReadOnly(lines.ToArray()),complete);
    }

    public static decimal TenureMultiplier(int days) => days < 0 ? throw new ArgumentOutOfRangeException(nameof(days))
        : days < EstablishedDays ? 0m : Math.Min(days / (decimal)FullEffectDays,1m);

    public static FigureheadChange Appoint(FigureheadState state, FigureheadRole role, FigureheadWorker worker)
    {
        Validate(state);
        if (!Enum.IsDefined(role)) throw new ArgumentOutOfRangeException(nameof(role));
        int? current = role == FigureheadRole.Figurehead ? state.FigureheadUid : state.HeirUid;
        // A retained incumbent is not being newly appointed; do not erase accrued tenure or issue morale twice.
        if (worker.CompanyUid == state.CompanyUid && current == worker.WorkerUid) return new(state,[]);
        if (!Eligible(state, role, worker)) throw new InvalidOperationException("Worker is not currently eligible for this appointment.");
        var events = new List<FigureheadMoraleIntent>();
        if (current is int old) events.Add(new(state.CompanyUid,old,role,FigureheadMoraleReason.VoluntaryRemoval));
        events.Add(new(state.CompanyUid,worker.WorkerUid,role,FigureheadMoraleReason.Appointed));
        if (role == FigureheadRole.Figurehead)
        {
            bool promotion = state.HeirUid == worker.WorkerUid;
            state = state with { FigureheadUid = worker.WorkerUid, FigureheadDays = promotion ? Math.Min(state.HeirDays,EstablishedDays) : 0,
                HeirUid = promotion ? null : state.HeirUid, HeirDays = promotion ? 0 : state.HeirDays };
        }
        else state = state with { HeirUid = worker.WorkerUid, HeirDays = 0 };
        return new(Validate(state), Array.AsReadOnly(events.ToArray()));
    }
    public static FigureheadChange Remove(FigureheadState state, FigureheadRole role, bool voluntary)
    {
        Validate(state);
        if (!Enum.IsDefined(role)) throw new ArgumentOutOfRangeException(nameof(role));
        int? uid = role == FigureheadRole.Figurehead ? state.FigureheadUid : state.HeirUid;
        state = role == FigureheadRole.Figurehead ? state with {FigureheadUid=null,FigureheadDays=0}
            : state with {HeirUid=null,HeirDays=0};
        return new(state,voluntary && uid is int worker ? [new(state.CompanyUid,worker,role,FigureheadMoraleReason.VoluntaryRemoval)] : []);
    }
    // Lifecycle uses the actual departure/retirement/death facts, never push, alignment or temporary absence.
    public static FigureheadState ReconcileLifecycle(FigureheadState state, IEnumerable<FigureheadLifecycleFacts> facts)
    {
        Validate(state);
        foreach (var f in facts.Where(f => f.LeftCompany || f.RetiredFromWrestling || f.Deceased))
        {
            if (state.FigureheadUid == f.WorkerUid) state = Remove(state,FigureheadRole.Figurehead,false).State;
            if (state.HeirUid == f.WorkerUid) state = Remove(state,FigureheadRole.Heir,false).State;
        }
        return state;
    }
    // Owning advancement applies exactly once per completed game day, including absences.
    public static FigureheadState CompleteDay(FigureheadState state, IEnumerable<FigureheadLifecycleFacts> facts)
    {
        state=ReconcileLifecycle(state,facts);
        return state with {FigureheadDays=state.FigureheadUid.HasValue?checked(state.FigureheadDays+1):0,
            HeirDays=state.HeirUid.HasValue?checked(state.HeirDays+1):0};
    }

    private static FigureheadDirection? IncumbentDirection(FigureheadState state, FigureheadAssessment? assessment)
    {
        Validate(state);
        return state.FigureheadUid.HasValue && assessment is not null && assessment.CompanyUid==state.CompanyUid &&
            assessment.WorkerUid==state.FigureheadUid ? assessment.Direction : null;
    }
    private static FigureheadModifiers Modifiers(FigureheadState state, FigureheadAssessment? assessment)
    {
        var m=TenureMultiplier(state.FigureheadDays);
        return IncumbentDirection(state,assessment) switch
        {
            FigureheadDirection.Positive => new(.20m*m,.20m*m,.50m*m,.25m*m),
            FigureheadDirection.Negative => new(-.10m*m,-.10m*m,-.25m*m,0m),
            _ => new(0m,0m,0m,0m)
        };
    }
    public static FigureheadModifiers Business(FigureheadState state, FigureheadAssessment? assessment, int showUid,
        PreferenceSettings preferences, IEnumerable<FigureheadAnnouncement> announcements, DateOnly date, IEnumerable<FigureheadAppearance> appearances)
        => Business(state,assessment,showUid,IncumbentDirection(state,assessment)==FigureheadDirection.Negative
            ? preferences.AdvanceBookingPenalties : preferences.AdvanceBookingBonuses,announcements,date,appearances);

    public static FigureheadModifiers Business(FigureheadState state, FigureheadAssessment? assessment, int showUid,
        bool advanceBookingEffectsEnabled, IEnumerable<FigureheadAnnouncement> announcements,
        DateOnly date, IEnumerable<FigureheadAppearance> appearances)
    {
        var mods=Modifiers(state,assessment);
        // One modifier per show regardless of how many matches or angles announce the Figurehead.
        bool announced=state.FigureheadUid.HasValue && showUid>0 && advanceBookingEffectsEnabled &&
            announcements.Any(a=>a.CompanyUid==state.CompanyUid && a.ShowUid==showUid && a.WorkerUid==state.FigureheadUid && a.PubliclyAnnounced);
        // Previous two calendar months, excluding the boundary exactly two months ago.
        bool recent=state.FigureheadUid.HasValue && appearances.Any(a=>a.CompanyUid==state.CompanyUid && a.ShowUid>0 &&
            a.WorkerUid==state.FigureheadUid && a.Date<=date && a.Date>date.AddMonths(-2));
        return new(announced?mods.Attendance:0m,announced?mods.Viewership:0m,recent?mods.Merchandise:0m,0m);
    }
    // Apply to the existing market/management wage demand, not a signed wage or another employer.
    public static decimal WageDemand(decimal existing, FigureheadState state, FigureheadAssessment? assessment,
        int companyUid, int workerUid, bool negotiatingNewOrRenewal, bool currentContract)
    {
        if (existing<0m) throw new ArgumentOutOfRangeException(nameof(existing));
        return negotiatingNewOrRenewal && currentContract && state.CompanyUid==companyUid && state.FigureheadUid==workerUid
            ? existing*(1m+Modifiers(state,assessment).WageDemand):existing;
    }
    public static FigureheadMoraleIntent? MonthlyMorale(FigureheadState state, FigureheadAssessment? assessment,
        bool actualMonthlyBoundary, bool moraleEnabled)
    {
        if (!actualMonthlyBoundary || !moraleEnabled || TenureMultiplier(state.FigureheadDays)==0m) return null;
        return IncumbentDirection(state,assessment) switch
        {
            FigureheadDirection.Positive => new(state.CompanyUid,state.FigureheadUid!.Value,FigureheadRole.Figurehead,FigureheadMoraleReason.MonthlyPositive),
            FigureheadDirection.Negative => new(state.CompanyUid,state.FigureheadUid!.Value,FigureheadRole.Figurehead,FigureheadMoraleReason.MonthlyNegative),
            _ => null
        };
    }
    public static bool MonthlyRelationshipCheck(FigureheadState state,bool actualMonthlyBoundary,bool relationshipEffectsEnabled) =>
        Validate(state).FigureheadUid.HasValue && state.HeirUid.HasValue && actualMonthlyBoundary && relationshipEffectsEnabled &&
        Math.Min(state.FigureheadDays,state.HeirDays)>=EstablishedDays;
    // Input to existing behaviour/creative-control processing; no guaranteed refusal or separate random roll.
    public static bool EstablishedHeelTurnResistance(FigureheadState state,int workerUid,bool proposedHeelTurn) =>
        Validate(state).FigureheadUid==workerUid && TenureMultiplier(state.FigureheadDays)>0m && proposedHeelTurn;
    // The owning AI records its actual review boundary. First-review anchor and decision
    // policy are supplied by the existing AI, not an invented numeric suitability model.
    public static bool? AiReviewDue(DateOnly? lastActualReview,DateOnly date)
    {
        if (lastActualReview is null) return null;
        if (lastActualReview>date) throw new ArgumentException("Review date is in the future.");
        return date>=lastActualReview.Value.AddMonths(6);
    }
    public static bool AiConsiderVoluntaryChange(FigureheadState state, FigureheadRole role, bool reviewDue,
        bool sustainedNegative, bool clearlyStrongerSuccessor)
    {
        Validate(state);
        if (!Enum.IsDefined(role)) throw new ArgumentOutOfRangeException(nameof(role));
        return reviewDue && ((role==FigureheadRole.Figurehead?state.FigureheadUid:state.HeirUid) is null ||
            sustainedNegative || clearlyStrongerSuccessor);
    }
}
