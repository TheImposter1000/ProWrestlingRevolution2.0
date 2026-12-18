using PWR.Validation;
using System.Collections.ObjectModel;

namespace PWR.Gameplay.TagTeams;

// Logical records, not verified physical MDB types.
public enum TeamType : byte { PermanentUnit=1,Unit=2,Individuals=3,InactivePermanentUnit=4,InactiveUnit=5,InactiveIndividuals=6 }
public readonly record struct TagPair
{
    public int Worker1 {get;}
    public int Worker2 {get;}
    private TagPair(int a,int b){Worker1=a;Worker2=b;}
    public static TagPair Of(int a,int b)=>a>0&&b>0&&a!=b?new(Math.Min(a,b),Math.Max(a,b)):
        throw new ArgumentException("Two distinct original Worker identities required.");
    public TagPair Validate()=>this==Of(Worker1,Worker2)?this:throw new ArgumentException("Invalid normalized pair.");
}
public sealed record TagTeam(int UID,string RecordName,string TeamName,int Partner1,int Partner2,int? Company,TeamType TeamType,
    DateOnly Formed,DateOnly? Disbanded,DateOnly? Reformed,int? Manager,string Finisher,string FinisherDescription,string Biography)
{
    public TagPair Pair=>TagPair.Of(Partner1,Partner2);
}
public sealed record TagTeamState(IReadOnlyList<TagTeam> Teams,IReadOnlyDictionary<TagPair,decimal> Experience,
    IReadOnlyList<TagMatchReceipt> ProcessedMatches);
public sealed record LegacyTagExperience(int TeamUID,int Partner1,int Partner2,string? OriginalValue,decimal? ParsedExperience);
public sealed record TagExperienceConflict(TagPair? Pair,string Reason,IReadOnlyList<LegacyTagExperience> OriginalRows);
public sealed record TagExperienceMigration(IReadOnlyDictionary<TagPair,decimal> Consistent,
    IReadOnlyList<TagExperienceConflict> Conflicts);

public static class TagTeamRules
{
    // TODO(PWR-TT-01): Physical Default/Save schema, exact types/keys, migration and legacy values.
    // TODO(PWR-TT-02): Existing editor/authorization and actual team management, worker/manager/company references and lifecycle history.
    // TODO(PWR-TT-03): Actual AI roster/booking decisions; no new probability or interval.
    public static TagTeamState Empty()=>new(Array.Empty<TagTeam>(),Freeze(new Dictionary<TagPair,decimal>()),Array.Empty<TagMatchReceipt>());
    internal static IReadOnlyDictionary<TagPair,decimal> Freeze(IDictionary<TagPair,decimal> values)=>
        new ReadOnlyDictionary<TagPair,decimal>(new Dictionary<TagPair,decimal>(values));
    public static bool Active(TeamType type)=>Enum.IsDefined(type)?(int)type<=3:throw new ArgumentOutOfRangeException(nameof(type));
    public static TagTeam Preserve(TagTeam team)
    {
        _=team.Pair;
        if(team.UID<=0||team.Company is <=0||team.Manager is <=0||!Enum.IsDefined(team.TeamType)||
            string.IsNullOrWhiteSpace(team.RecordName)||string.IsNullOrWhiteSpace(team.TeamName)||
            team.Disbanded<team.Formed||team.Reformed<team.Formed)
            throw new ArgumentException("Invalid team identity or dates.");
        DescriptiveTextRules.Validate(team.FinisherDescription,nameof(team.FinisherDescription));
        DescriptiveTextRules.Validate(team.Biography,nameof(team.Biography));
        return team;
    }
    public static decimal Experience(TagTeamState state,int first,int second)
    {
        var key=TagPair.Of(first,second);
        return state.Experience.TryGetValue(key,out var value)?TagExperienceRules.Validate(value):
            throw new InvalidOperationException("Registered pairing Experience must be reconciled.");
    }
    public static TagTeamState Preserve(TagTeamState state)
    {
        var teams=state.Teams.Select(Preserve).ToArray();
        if(teams.Select(t=>t.UID).Distinct().Count()!=teams.Length)throw new ArgumentException("Duplicate team UID.");
        foreach(var (pair,value) in state.Experience){pair.Validate();TagExperienceRules.Validate(value);}
        if(teams.Any(t=>!state.Experience.ContainsKey(t.Pair)))throw new InvalidOperationException("Missing shared Experience.");
        if(state.ProcessedMatches.Select(r=>r.Origin).Distinct(StringComparer.Ordinal).Count()!=state.ProcessedMatches.Count)
            throw new InvalidOperationException("Duplicate completed match receipt.");
        return new(Array.AsReadOnly(teams),Freeze(state.Experience.ToDictionary(p=>p.Key,p=>p.Value)),
            Array.AsReadOnly(state.ProcessedMatches.ToArray()));
    }
    private static TagTeamState Reference(TagTeamState state,TagTeam team,IReadOnlySet<int> actualWorkers)
    {
        if(!actualWorkers.Contains(team.Partner1)||!actualWorkers.Contains(team.Partner2)||
            team.Manager.HasValue&&!actualWorkers.Contains(team.Manager.Value))throw new ArgumentException("Use existing Worker identities.");
        var values=state.Experience.ToDictionary(x=>x.Key,x=>x.Value);
        values.TryAdd(team.Pair,0m);
        return state with {Experience=Freeze(values)};
    }
    public static TagTeamState Register(TagTeamState state,TagTeam team,IReadOnlySet<int> actualWorkers,bool authorized)
    {
        if(!authorized)return state;
        state=Preserve(state);team=Preserve(team);
        if(state.Teams.Any(t=>t.UID==team.UID))throw new InvalidOperationException("Team UID exists.");
        state=Reference(state,team,actualWorkers);
        return state with {Teams=Array.AsReadOnly(state.Teams.Append(team).ToArray())};
    }
    // Ordinary identity editing is not a formal breakup/reformation. Members may change but the
    // old pair remains in the shared ledger. Scope and partner display order remain independent.
    public static TagTeamState Edit(TagTeamState state,TagTeam edited,IReadOnlySet<int> actualWorkers,bool authorized)
    {
        if(!authorized)return state;
        state=Preserve(state);edited=Preserve(edited);
        var prior=state.Teams.Single(t=>t.UID==edited.UID);
        if(Active(prior.TeamType)!=Active(edited.TeamType)||prior.Formed!=edited.Formed||
            prior.Disbanded!=edited.Disbanded||prior.Reformed!=edited.Reformed)
            throw new InvalidOperationException("Use formal lifecycle actions; ordinary edits do not change historical dates.");
        state=Reference(state,edited,actualWorkers);
        return Replace(state,edited);
    }
    private static TagTeamState Replace(TagTeamState state,TagTeam team)=>
        state with {Teams=Array.AsReadOnly(state.Teams.Select(t=>t.UID==team.UID?team:t).ToArray())};
    public static TagTeamState Disband(TagTeamState state,int teamUID,DateOnly date,bool authorized)
    {
        if(!authorized)return state;
        state=Preserve(state);var t=state.Teams.Single(x=>x.UID==teamUID);
        if(!Active(t.TeamType))return state;
        if(date<t.Formed||date<t.Disbanded||date<t.Reformed)throw new ArgumentException("Invalid formal disbandment date.");
        return Replace(state,t with {TeamType=(TeamType)((int)t.TeamType+3),Disbanded=date});
    }
    public static TagTeamState Reform(TagTeamState state,int teamUID,TeamType activeType,DateOnly date,bool authorized)
    {
        if(!authorized)return state;
        state=Preserve(state);var t=state.Teams.Single(x=>x.UID==teamUID);
        if(!Active(activeType)||Active(t.TeamType))throw new InvalidOperationException("Reformation requires inactive team and active destination.");
        if(date<t.Formed||date<t.Disbanded||date<t.Reformed)throw new ArgumentException("Invalid reformation date.");
        return Replace(state,t with {TeamType=activeType,Reformed=date});
    }
    public static TagTeamState SetExperience(TagTeamState state,int a,int b,decimal value,bool authorizedEditor)
    {
        if(!authorizedEditor)return state;
        state=Preserve(state);var key=TagPair.Of(a,b);
        _=Experience(state,a,b);
        var values=state.Experience.ToDictionary(x=>x.Key,x=>x.Value);
        values[key]=TagExperienceRules.Validate(value);
        return state with {Experience=Freeze(values)};
    }
    // Dry-run migration only. Return original rows for every unresolved group; never choose a value
    // by average/max/sum. Importer supplies parsed values alongside untouched original representation.
    public static TagExperienceMigration AnalyzeLegacy(IEnumerable<LegacyTagExperience> source,IReadOnlySet<int> actualWorkers)
    {
        var conflicts=new List<TagExperienceConflict>();
        var groups=new Dictionary<TagPair,List<LegacyTagExperience>>();
        foreach(var row in source)
        {
            if(row.TeamUID<=0||row.Partner1<=0||row.Partner2<=0||row.Partner1==row.Partner2||
                !actualWorkers.Contains(row.Partner1)||!actualWorkers.Contains(row.Partner2))
            {
                conflicts.Add(new(null,"Invalid legacy identity or worker reference",Array.AsReadOnly(new[]{row})));continue;
            }
            var pair=TagPair.Of(row.Partner1,row.Partner2);
            if(!groups.TryGetValue(pair,out var group)){group=new();groups.Add(pair,group);}
            group.Add(row);
        }
        var values=new Dictionary<TagPair,decimal>();
        foreach(var (pair,group) in groups)
        {
            if(group.Any(r=>!r.ParsedExperience.HasValue||r.ParsedExperience.Value is <0m or >100m))
                conflicts.Add(new(pair,"Missing, unreadable or out-of-range Experience",group.AsReadOnly()));
            else if(group.Select(r=>r.ParsedExperience!.Value).Distinct().Count()!=1)
                conflicts.Add(new(pair,"Conflicting legacy Experience",group.AsReadOnly()));
            else values.Add(pair,group[0].ParsedExperience!.Value);
        }
        return new(Freeze(values),conflicts.AsReadOnly());
    }
}
