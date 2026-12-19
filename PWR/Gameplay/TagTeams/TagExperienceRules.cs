using PWR.Gameplay.Ratings;

namespace PWR.Gameplay.TagTeams;

public sealed record TagMatchWorker(int WorkerUID,int Side);
public sealed record TagMatchContext(string Origin,int CompanyUID,int MatchUID,IReadOnlyList<TagMatchWorker> ActualWrestlers);
public sealed record TagPairSnapshot(TagPair Pair,decimal Experience);
public sealed record TagMatchSnapshot(TagMatchContext Match,IReadOnlyList<TagPairSnapshot> Pairs);
public sealed record TagExperienceUpdate(TagPair Pair,decimal Before,decimal After);
public sealed record TagMatchReceipt(string Origin,int CompanyUID,int MatchUID,IReadOnlyList<TagMatchWorker> ActualWrestlers,
    IReadOnlyList<TagExperienceUpdate> Updates);
public sealed record TagMatchResult(TagTeamState State,IReadOnlyList<TagExperienceUpdate> Updates,bool Applied);

public static class TagExperienceRules
{
    // TODO(PWR-TT-04): Confirm inactive/nonlocal eligibility and actual same-side participant mapping.
    // TODO(PWR-TT-05): Persist pre-match snapshot, authoritative completed match and global pair changes atomically.
    // TODO(PWR-TT-06): Resolve overlapping pair rating contribution aggregation with 020A/022.
    public static decimal Validate(decimal value)=>value is >=0m and <=100m?value:
        throw new ArgumentOutOfRangeException(nameof(value));
    public static int Display(decimal value)=>(int)Validate(value);
    public static decimal Increment(decimal value)=>Validate(value) switch
    {<20m=>.50m,<40m=>.40m,<60m=>.25m,<80m=>.20m,<90m=>.10m,<100m=>.05m,_=>0m};
    public static decimal Advance(decimal value)=>Math.Min(100m,value+Increment(value));
    public static decimal Bonus(decimal value)=>Math.Max(0,(Display(value)-1)/10)*.01m;
    public static decimal AdjustContribution(decimal combined,decimal experience)
    {
        if(combined is <0m or >100m)throw new ArgumentOutOfRangeException(nameof(combined));
        return combined*(1m+Bonus(experience));
    }
    private static void ValidateMatch(TagMatchContext match)
    {
        if(string.IsNullOrWhiteSpace(match.Origin)||match.CompanyUID<=0||match.MatchUID<=0||
            match.ActualWrestlers.Count<2||match.ActualWrestlers.Any(w=>w.WorkerUID<=0)||
            match.ActualWrestlers.Select(w=>w.WorkerUID).Distinct().Count()!=match.ActualWrestlers.Count)
            throw new ArgumentException("Actual match and distinct wrestling participants required.");
    }
    private static bool SameSide(TagMatchContext match,TagPair pair)
    {
        pair.Validate();
        var a=match.ActualWrestlers.SingleOrDefault(w=>w.WorkerUID==pair.Worker1);
        var b=match.ActualWrestlers.SingleOrDefault(w=>w.WorkerUID==pair.Worker2);
        return a is not null&&b is not null&&a.Side==b.Side;
    }
    private static bool SameMatch(TagMatchContext match,TagMatchReceipt receipt)=>
        match.CompanyUID==receipt.CompanyUID&&match.MatchUID==receipt.MatchUID&&
        match.ActualWrestlers.ToHashSet().SetEquals(receipt.ActualWrestlers);
    // Active company-specific registration is established. Inactive/global-only/nonlocal cases
    // need the approved booking eligibility decision; never automatically reform or create a team.
    public static TagMatchSnapshot Capture(TagTeamState state,TagMatchContext match,
        Func<TagPair,IReadOnlyList<TagTeam>,bool>? approvedOtherEligibility=null)
    {
        ValidateMatch(match);
        state=TagTeamRules.Preserve(state);
        var prior=state.ProcessedMatches.SingleOrDefault(r=>r.Origin==match.Origin);
        if(prior is not null)
        {
            if(!SameMatch(match,prior))throw new InvalidOperationException("Conflicting match origin.");
            return new(match with {ActualWrestlers=Array.AsReadOnly(match.ActualWrestlers.ToArray())},
                Array.AsReadOnly(prior.Updates.Select(u=>new TagPairSnapshot(u.Pair,u.Before)).ToArray()));
        }
        var pairs=new List<TagPairSnapshot>();
        foreach(var group in state.Teams.GroupBy(t=>t.Pair).Where(g=>SameSide(match,g.Key)))
        {
            var records=Array.AsReadOnly(group.ToArray());
            bool localActive=records.Any(t=>t.Company==match.CompanyUID&&TagTeamRules.Active(t.TeamType));
            if(!localActive)
            {
                if(approvedOtherEligibility is null)throw new InvalidOperationException("Unresolved nonlocal or inactive pairing eligibility.");
                if(!approvedOtherEligibility(group.Key,records))continue;
            }
            pairs.Add(new(group.Key,TagTeamRules.Experience(state,group.Key.Worker1,group.Key.Worker2)));
        }
        return new(match with {ActualWrestlers=Array.AsReadOnly(match.ActualWrestlers.ToArray())},pairs.AsReadOnly());
    }
    public static IReadOnlyList<TagExperiencePair> RatingPairs(TagMatchSnapshot snapshot)=>
        Array.AsReadOnly(snapshot.Pairs.Select(p=>new TagExperiencePair(p.Pair.Worker1,p.Pair.Worker2,Validate(p.Experience))).ToArray());
    // Use the same pre-match snapshot as rating; stale/forged pairs do not create new Experience.
    // A receipt also records a completed match with zero eligible pairs. Durable receipt storage
    // belongs to existing match processing, NOT tblTagTeamExperience.
    public static TagMatchResult Complete(TagTeamState state,TagMatchSnapshot snapshot,bool actuallyOccurred,bool finalized,
        Func<TagPair,IReadOnlyList<TagTeam>,bool>? approvedOtherEligibility=null)
    {
        if(!actuallyOccurred||!finalized)return new(state,Array.Empty<TagExperienceUpdate>(),false);
        var match=snapshot.Match;ValidateMatch(match);
        state=TagTeamRules.Preserve(state);
        var prior=state.ProcessedMatches.SingleOrDefault(r=>r.Origin==match.Origin);
        if(prior is not null)
        {
            if(!SameMatch(match,prior))throw new InvalidOperationException("Conflicting match origin.");
            return new(state,prior.Updates,false);
        }
        var actual=Capture(state,match,approvedOtherEligibility);
        if(snapshot.Pairs.Select(p=>p.Pair).Distinct().Count()!=snapshot.Pairs.Count||
            !snapshot.Pairs.ToHashSet().SetEquals(actual.Pairs))
            throw new InvalidOperationException("Stale or inconsistent pre-match Experience snapshot; reconcile before committing.");
        var values=state.Experience.ToDictionary(x=>x.Key,x=>x.Value);
        var changes=snapshot.Pairs.Select(p=>new TagExperienceUpdate(p.Pair,p.Experience,Advance(p.Experience))).ToArray();
        foreach(var change in changes)values[change.Pair]=change.After;
        var receipt=new TagMatchReceipt(match.Origin,match.CompanyUID,match.MatchUID,actual.Match.ActualWrestlers,Array.AsReadOnly(changes));
        return new(state with {Experience=TagTeamRules.Freeze(values),
            ProcessedMatches=Array.AsReadOnly(state.ProcessedMatches.Append(receipt).ToArray())},receipt.Updates,true);
    }
    // Existing 020A callers may present duplicate global/company projections; normalize and
    // collapse only identical values. Conflicting authoritative values require reconciliation.
    public static IReadOnlyList<TagExperiencePair> NormalizeRatingPairs(IEnumerable<TagExperiencePair> source)
    {
        var rows=source.GroupBy(p=>TagPair.Of(p.Worker1,p.Worker2)).Select(g=>
        {
            var values=g.Select(p=>Validate(p.Experience)).Distinct().ToArray();
            if(values.Length!=1)throw new InvalidOperationException("Conflicting shared pair Experience.");
            return new TagExperiencePair(g.Key.Worker1,g.Key.Worker2,values[0]);
        }).ToArray();
        return Array.AsReadOnly(rows);
    }
}
