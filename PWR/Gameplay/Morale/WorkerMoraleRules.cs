using PWR.Gameplay.Incidents;
using PWR.Gameplay.Attributes;
using PWR.Gameplay.Ratings;
using PWR.Gameplay.Assistant;
using PWR.Gameplay.Backstage;

namespace PWR.Gameplay.Morale;

public enum MoraleClass { Furious,Miserable,VeryUnhappy,Unhappy,Discontent,Neutral,Content,Happy,VeryHappy,Ecstatic }
public readonly record struct MoraleKey(int WorkerUID,int CompanyUID);
public sealed record MoraleIncident(int UID,MoraleKey Key,string Circumstance,string Description,IncidentSignificance Significance,
    decimal InitialInfluence,DateOnly Date,decimal DurationDays,bool Ongoing,DateOnly? ResolvedOn,string Origin,string? Grievance=null,int? ShowUID=null);
public sealed record MoraleLedger(MoraleKey Key,IReadOnlyList<MoraleIncident> Incidents,IReadOnlySet<string> ProcessedOrigins);
public sealed record MoraleEvent(string Origin,string Circumstance,string Description,IncidentSignificance Significance,decimal BaseInfluence,
    DateOnly Date,bool Completed,bool Eligible,AttributeMoraleReason Reason=AttributeMoraleReason.Ordinary,
    bool Interpersonal=false,string? Grievance=null,int? ShowUID=null,decimal? DurationDays=null,IReadOnlySet<AttributeMoraleReason>? AdditionalReasons=null);
public sealed record MoraleChange(MoraleLedger Ledger,bool Applied);
public sealed record MoraleDetailRow(string Description,DateOnly Date);
public sealed record MoraleDetails(MoraleKey Key,MoraleClass Classification,IReadOnlyList<MoraleDetailRow> Positive,IReadOnlyList<MoraleDetailRow> Negative);
public sealed record MoraleSnapshot(int CompanyUID,DateOnly Date,bool Enabled,IReadOnlyDictionary<int,decimal> Values)
{
    public decimal For(int worker)=>!Enabled?55m:Values.TryGetValue(worker,out var v)?MatchWorkerRules.Score(v):throw new InvalidOperationException("Missing actual employer Morale.");
    public decimal Contribution(int worker,decimal ability)=>MatchWorkerRules.Clamp(MatchWorkerRules.Score(ability)*(1m+MatchWorkerRules.MoraleModifier(For(worker))));
}
public static class WorkerMoraleRules
{
    // TODO(PWR-MO-01): Actual employee/loan ownership and legacy initialization codes.
    // TODO(PWR-MO-02): Starting significance grouping, nonstandard magnitude classification.
    // TODO(PWR-MO-03): Fractional duration and combined duration modifiers.
    // TODO(PWR-MO-04): Actual event and grievance identity, escalation/overlap and atomic persistence.
    // TODO(PWR-MO-05): Disabled recording policy and effective value binding.
    public const decimal Neutral=55m;
    public static MoraleClass Classify(decimal value)=>(MoraleClass)MatchWorkerRules.Band(value);
    public static string Label(MoraleClass value)=>value switch
    {MoraleClass.VeryUnhappy=>"Very Unhappy",MoraleClass.VeryHappy=>"Very Happy",_=>Enum.IsDefined(value)?value.ToString():throw new ArgumentOutOfRangeException()};
    public static decimal StartingValue(MoraleClass value)=>Enum.IsDefined(value)?5m+10m*(int)value:throw new ArgumentOutOfRangeException();
    public static decimal Magnitude(IncidentSignificance tier)=>tier switch
    {IncidentSignificance.Insignificant=>0m,IncidentSignificance.Minor=>2m,IncidentSignificance.Moderate=>5m,
        IncidentSignificance.Significant=>10m,IncidentSignificance.Major=>20m,IncidentSignificance.Exceptional=>35m,
        IncidentSignificance.Phenomenal=>50m,_=>throw new ArgumentOutOfRangeException()};
    public static decimal Duration(IncidentSignificance tier)=>tier switch
    {IncidentSignificance.Insignificant=>0m,IncidentSignificance.Minor=>14m,IncidentSignificance.Moderate=>30m,
        IncidentSignificance.Significant=>60m,IncidentSignificance.Major=>90m,IncidentSignificance.Exceptional=>180m,
        IncidentSignificance.Phenomenal=>365m,_=>throw new ArgumentOutOfRangeException()};
    public static IncidentSignificance StandardTier(decimal influence)=>Math.Abs(influence) switch
    {0m=>IncidentSignificance.Insignificant,2m=>IncidentSignificance.Minor,5m=>IncidentSignificance.Moderate,
        10m=>IncidentSignificance.Significant,20m=>IncidentSignificance.Major,35m=>IncidentSignificance.Exceptional,
        50m=>IncidentSignificance.Phenomenal,_=>throw new InvalidOperationException("Nonstandard magnitude requires approved significance.")};
    public static decimal AdjustDuration(decimal days,decimal influence,bool interpersonal,IReadOnlySet<int> ids,
        Func<decimal,decimal> combined,Func<decimal,decimal> fractional)
    {
        if(days<=0m)throw new ArgumentOutOfRangeException(nameof(days));
        if(influence<0m&&interpersonal)
        {
            bool grudge=ids.Contains(44),forgiving=ids.Contains(68);
            days=grudge&&forgiving?combined(days):grudge?days*1.50m:forgiving?days*.50m:days;
        }
        if(days!=decimal.Truncate(days))days=fractional(days);
        return days>0m?days:throw new InvalidOperationException("Duration must be positive.");
    }
    public static decimal Influence(MoraleIncident i,DateOnly date)
    {
        if(i.DurationDays<=0m||i.ResolvedOn<i.Date||!i.Ongoing&&i.ResolvedOn.HasValue)throw new ArgumentException("Invalid incident duration/resolution.");
        if(date<i.Date)return 0m;
        if(i.Ongoing&&!i.ResolvedOn.HasValue)return i.InitialInfluence;
        decimal elapsed=date.DayNumber-(i.ResolvedOn??i.Date).DayNumber;
        return i.InitialInfluence*Math.Clamp((i.DurationDays-elapsed)/i.DurationDays,0m,1m);
    }
    public static decimal Weight(int index)=>index switch {<0=>throw new ArgumentOutOfRangeException(),0=>1m,1=>.75m,2=>.50m,3=>.25m,_=>.10m};
    public static MoraleLedger Preserve(MoraleLedger state)
    {
        if(state.Key.WorkerUID<=0||state.Key.CompanyUID<=0||state.Incidents.Any(i=>i.Key!=state.Key||i.UID<=0||
            i.InitialInfluence==0m||!Enum.IsDefined(i.Significance)||i.Significance==IncidentSignificance.Insignificant||
            string.IsNullOrWhiteSpace(i.Description)||string.IsNullOrWhiteSpace(i.Origin)||!state.ProcessedOrigins.Contains(i.Origin)||
            i.Ongoing!=!string.IsNullOrWhiteSpace(i.Grievance)||i.DurationDays<=0m||i.ResolvedOn<i.Date||!i.Ongoing&&i.ResolvedOn.HasValue)||
            state.Incidents.Select(i=>i.UID).Distinct().Count()!=state.Incidents.Count||
            state.Incidents.Where(i=>i.Ongoing&&!i.ResolvedOn.HasValue).GroupBy(i=>i.Grievance).Any(g=>g.Count()>1))
            throw new ArgumentException("Invalid saved Morale ledger.");
        return state with {Incidents=Array.AsReadOnly(state.Incidents.ToArray()),ProcessedOrigins=state.ProcessedOrigins.ToHashSet(StringComparer.Ordinal)};
    }
    public static decimal Current(MoraleLedger ledger,DateOnly date)
    {
        Preserve(ledger);
        decimal signed=ledger.Incidents.Select(i=>(i.Significance,Value:Influence(i,date))).Where(x=>x.Value!=0m)
            .GroupBy(x=>(x.Significance,Math.Sign(x.Value))).Sum(g=>g.OrderByDescending(x=>Math.Abs(x.Value)).Select((x,n)=>x.Value*Weight(n)).Sum());
        return Math.Clamp(Neutral+signed,0m,100m);
    }
    public static decimal Effective(MoraleLedger ledger,DateOnly date,bool enabled)=>enabled?Current(ledger,date):Neutral;
    public static MoraleLedger Initialize(MoraleKey key,MoraleClass configured,DateOnly date,int incidentUID,Func<decimal,IncidentSignificance> startingGroup)
    {
        var state=Preserve(new(key,Array.Empty<MoraleIncident>(),new HashSet<string>()));
        decimal delta=StartingValue(configured)-Neutral;
        if(delta==0m)return state;
        var tier=startingGroup(delta);const string origin="starting-morale";
        return Preserve(state with {Incidents=new[]{new MoraleIncident(incidentUID,key,"Starting morale","Existing employment circumstances",tier,delta,date,90m,false,null,origin)},
            ProcessedOrigins=new HashSet<string>{origin}});
    }
    private static MoraleLedger Mark(MoraleLedger s,string origin)=>s with {ProcessedOrigins=s.ProcessedOrigins.Append(origin).ToHashSet(StringComparer.Ordinal)};
    public static MoraleChange Post(MoraleLedger ledger,MoraleEvent evt,IReadOnlySet<int> attributes,Func<int> allocateUID,
        bool enabled,Func<bool> recordWhileDisabled,Func<decimal,decimal> combinedDuration,Func<decimal,decimal> fractionalDuration,
        bool authorizedEscalation=false)
    {
        ledger=Preserve(ledger);
        if(!evt.Completed||!evt.Eligible)return new(ledger,false);
        if(string.IsNullOrWhiteSpace(evt.Origin)||string.IsNullOrWhiteSpace(evt.Description)||string.IsNullOrWhiteSpace(evt.Circumstance)||
            evt.ShowUID is <=0||!Enum.IsDefined(evt.Significance)||evt.BaseInfluence!=0m&&evt.Significance==IncidentSignificance.Insignificant)
            throw new ArgumentException("Authoritative completed incident required.");
        if(ledger.ProcessedOrigins.Contains(evt.Origin))return new(ledger,false);
        if(!enabled&&!recordWhileDisabled())return new(Mark(ledger,evt.Origin),false);
        var existing=evt.Grievance is null?null:ledger.Incidents.SingleOrDefault(i=>i.Grievance==evt.Grievance&&i.Ongoing&&!i.ResolvedOn.HasValue);
        if(existing is not null&&!authorizedEscalation)return new(Mark(ledger,evt.Origin),false);
        decimal initial=AttributeEffectRules.MoraleChange(attributes,evt.BaseInfluence,evt.Reason,evt.AdditionalReasons);
        if(initial==0m)return new(Mark(ledger,evt.Origin),false);
        decimal duration=AdjustDuration(evt.DurationDays??Duration(evt.Significance),initial,evt.Interpersonal,attributes,combinedDuration,fractionalDuration);
        if(existing is not null&&evt.Date<existing.Date)throw new InvalidOperationException("Escalation cannot precede grievance.");
        var incident=new MoraleIncident(existing?.UID??allocateUID(),ledger.Key,evt.Circumstance,evt.Description,evt.Significance,initial,
            existing?.Date??evt.Date,duration,evt.Grievance is not null,null,evt.Origin,evt.Grievance,evt.ShowUID);
        return new(Preserve(Mark(ledger,evt.Origin) with {Incidents=Array.AsReadOnly(ledger.Incidents.Where(i=>i.UID!=existing?.UID).Append(incident).ToArray())}),true);
    }
    public static MoraleChange Resolve(MoraleLedger ledger,string grievance,string resolutionOrigin,DateOnly date,bool actualResolution)
    {
        ledger=Preserve(ledger);
        if(!actualResolution||ledger.ProcessedOrigins.Contains(resolutionOrigin))return new(ledger,false);
        if(string.IsNullOrWhiteSpace(grievance)||string.IsNullOrWhiteSpace(resolutionOrigin))throw new ArgumentException("Resolution identity required.");
        var active=ledger.Incidents.SingleOrDefault(i=>i.Grievance==grievance&&i.Ongoing&&!i.ResolvedOn.HasValue);
        if(active is null)return new(Mark(ledger,resolutionOrigin),false);
        if(date<active.Date)throw new ArgumentException("Resolution before incident.");
        return new(Preserve(Mark(ledger,resolutionOrigin) with {Incidents=ledger.Incidents.Select(i=>i.UID==active.UID?i with {ResolvedOn=date}:i).ToArray()}),true);
    }
    // Former employer ledger remains intact; only actually ended employment circumstances are resolved.
    public static MoraleLedger Depart(MoraleLedger ledger,DateOnly date,Func<MoraleIncident,bool> circumstanceEnded)=>
        Preserve(Preserve(ledger) with {Incidents=ledger.Incidents.Select(i=>i.Ongoing&&!i.ResolvedOn.HasValue&&circumstanceEnded(i)?i with {ResolvedOn=date}:i).ToArray()});
    public static MoraleSnapshot Capture(int company,DateOnly date,bool enabled,IEnumerable<MoraleLedger> ledgers)
    {
        var rows=ledgers.ToArray();
        if(company<=0||rows.Any(s=>s.Key.CompanyUID!=company)||rows.Select(s=>s.Key.WorkerUID).Distinct().Count()!=rows.Length)
            throw new ArgumentException("Use one ledger per actual employer relationship.");
        return new(company,date,enabled,new System.Collections.ObjectModel.ReadOnlyDictionary<int,decimal>(rows.ToDictionary(s=>s.Key.WorkerUID,s=>Current(s,date))));
    }
    public static MoraleDetails Details(MoraleLedger ledger,DateOnly date,bool enabled,bool authorized)
    {
        if(!authorized)throw new InvalidOperationException("Private employer Morale.");
        var active=Preserve(ledger).Incidents.Where(i=>Influence(i,date)!=0m).OrderByDescending(i=>i.Date).ThenBy(i=>i.UID).ToArray();
        return new(ledger.Key,Classify(Effective(ledger,date,enabled)),active.Where(i=>i.InitialInfluence>0m).Select(i=>new MoraleDetailRow(i.Description,i.Date)).ToArray(),
            active.Where(i=>i.InitialInfluence<0m).Select(i=>new MoraleDetailRow(i.Description,i.Date)).ToArray());
    }
    public static AssistantCandidate? Assistant(MoraleLedger ledger,string name,DateOnly date,bool enabled)=>
        enabled?AssistantRules.Morale(ledger.Key.WorkerUID,name,Current(ledger,date) is >30m and <=50m,Current(ledger,date)<=30m):null;
    public static BackstageWorker Backstage(BackstageWorker worker,MoraleSnapshot snapshot)=>worker with {CompanyMorale=snapshot.For(worker.WorkerUID)};
}
