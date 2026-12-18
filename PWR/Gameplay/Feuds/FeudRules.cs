using PWR.Validation;

namespace PWR.Gameplay.Feuds;

// Logical domain records only. Original Access identities, fields and types require reconciliation.
// No numeric Heat, progression stages, cooldown formula or private AI creative plan.
public sealed record Feud(int UID,int CompanyUID,DateOnly StartedOn,string PublicDescription,
    IReadOnlyList<int> WorkerUIDs,IReadOnlyList<int> ChampionshipUIDs);
public sealed record CompletedFeud(Feud Feud,DateOnly EndedOn);
public sealed record FeudState(IReadOnlyList<Feud> Active,IReadOnlyList<CompletedFeud> History);
public sealed record PublicFeud(int UID,IReadOnlyList<int> WorkerUIDs,string Description,
    IReadOnlyList<int> ChampionshipUIDs,int AgeDays);
public sealed record FeudOverview(bool Enabled,IReadOnlyList<PublicFeud> Feuds);

public static class FeudRules
{
    // TODO(PWR-FE-01): Actual AI booking generation/continuation/conclusion, contextual candidate eligibility,
    // previous rivalries and actual legacy duration/cooldown semantics; no invented thresholds.
    // TODO(PWR-FE-02): Actual association and historical participant mapping, legacy identity/fields and migration.
    // TODO(PWR-FE-03): Existing company profile binding and qualitative age wording; no ratings or private plans.
    public static FeudState Empty()=>new(Array.Empty<Feud>(),Array.Empty<CompletedFeud>());
    private static void ValidateIDs(IReadOnlyList<int> ids,bool required)
    {
        if((required&&ids.Count==0)||ids.Any(id=>id<=0)||ids.Distinct().Count()!=ids.Count)
            throw new ArgumentException("Valid unique identities required.");
    }
    public static Feud Preserve(Feud feud)
    {
        if(feud.UID<=0||feud.CompanyUID<=0)throw new ArgumentException("Actual Feud and company identities required.");
        ValidateIDs(feud.WorkerUIDs,true);ValidateIDs(feud.ChampionshipUIDs,false);
        DescriptiveTextRules.Validate(feud.PublicDescription,nameof(feud.PublicDescription));
        return feud with {WorkerUIDs=Array.AsReadOnly(feud.WorkerUIDs.ToArray()),
            ChampionshipUIDs=Array.AsReadOnly(feud.ChampionshipUIDs.ToArray())};
    }
    public static FeudState Preserve(FeudState state)
    {
        var active=state.Active.Select(Preserve).ToArray();
        var history=state.History.Select(h=>new CompletedFeud(Preserve(h.Feud),h.EndedOn)).ToArray();
        if(active.Select(f=>f.UID).Distinct().Count()!=active.Length||
            history.Select(h=>h.Feud.UID).Distinct().Count()!=history.Length||
            history.Any(h=>h.EndedOn<h.Feud.StartedOn)||
            active.Any(f=>history.Any(h=>h.Feud.UID==f.UID)))
            throw new ArgumentException("Duplicate Feud identity or invalid history.");
        return new(Array.AsReadOnly(active),Array.AsReadOnly(history));
    }
    internal static void RequireAi(int company,int? playerCompany)
    {
        if(company<=0||playerCompany is <=0||company==playerCompany)
            throw new InvalidOperationException("Feuds are managed only by AI companies.");
    }
    public static FeudState Start(FeudState state,Feud feud,int? playerCompanyUID,
        IReadOnlySet<int> eligibleWorkers,bool actualAiBookingDecision)
    {
        RequireAi(feud.CompanyUID,playerCompanyUID);
        if(!actualAiBookingDecision)return state;
        state=Preserve(state);feud=Preserve(feud);
        if(!feud.WorkerUIDs.All(eligibleWorkers.Contains))throw new ArgumentException("Use the actual eligible participant population.");
        if(state.Active.Any(f=>f.UID==feud.UID)||state.History.Any(h=>h.Feud.UID==feud.UID))
            throw new InvalidOperationException("Feud identity already exists.");
        return state with {Active=Array.AsReadOnly(state.Active.Append(feud).ToArray())};
    }
    // The existing AI booking owner supplies the factual public recap and championship stakes.
    // No reset of the start date or automatic progression/reward from this operation.
    public static FeudState Continue(FeudState state,int company,int feudUID,int? playerCompanyUID,
        string publicDescription,IReadOnlyList<int> championships,bool actualAiBookingDecision)
    {
        RequireAi(company,playerCompanyUID);
        if(!actualAiBookingDecision)return state;
        state=Preserve(state);
        var current=state.Active.Single(f=>f.UID==feudUID&&f.CompanyUID==company);
        var next=Preserve(current with {PublicDescription=publicDescription,ChampionshipUIDs=championships});
        return state with {Active=Array.AsReadOnly(state.Active.Select(f=>f.UID==feudUID?next:f).ToArray())};
    }
    public static FeudState Conclude(FeudState state,int company,int feudUID,int? playerCompanyUID,
        DateOnly end,bool actualAiBookingDecision)
    {
        RequireAi(company,playerCompanyUID);
        if(!actualAiBookingDecision)return state;
        state=Preserve(state);
        var prior=state.History.SingleOrDefault(h=>h.Feud.UID==feudUID);
        if(prior is not null)
        {
            if(prior.Feud.CompanyUID!=company||prior.EndedOn!=end)throw new InvalidOperationException("Conflicting historical Feud identity.");
            return state;
        }
        var current=state.Active.Single(f=>f.UID==feudUID&&f.CompanyUID==company);
        if(end<current.StartedOn)throw new ArgumentException("Feud cannot end before it begins.");
        return new(Array.AsReadOnly(state.Active.Where(f=>f.UID!=feudUID).ToArray()),
            Array.AsReadOnly(state.History.Append(new CompletedFeud(current,end)).ToArray()));
    }
    public static FeudOverview Overview(FeudState state,int company,int? playerCompanyUID,DateOnly date)
    {
        if(company<=0||playerCompanyUID is <=0)throw new ArgumentException("Actual company identity required.");
        if(company==playerCompanyUID)return new(false,Array.Empty<PublicFeud>());
        var rows=state.Active.Where(f=>f.CompanyUID==company).Select(f=>
        {
            f=Preserve(f);
            if(date<f.StartedOn)throw new ArgumentException("Overview date precedes Feud start.");
            return new PublicFeud(f.UID,f.WorkerUIDs,f.PublicDescription,f.ChampionshipUIDs,date.DayNumber-f.StartedOn.DayNumber);
        }).ToArray();
        return new(true,Array.AsReadOnly(rows));
    }
    // Only actual completed Feuds are history. Conversion is not a conclusion.
    public static IReadOnlyList<CompletedFeud> BookingHistory(FeudState state,int company,int? playerCompanyUID)
    {
        RequireAi(company,playerCompanyUID);
        return Array.AsReadOnly(Preserve(state).History.Where(h=>h.Feud.CompanyUID==company).ToArray());
    }
}
