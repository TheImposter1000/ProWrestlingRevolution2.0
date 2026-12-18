using PWR.Gameplay.Storylines;

namespace PWR.Gameplay.Feuds;

// The converter receives approved identity/Heat/stage/role/history mapping, never fabricates it.
// Private Storyline snapshots are retained in internal conversion history, not public Feud views.
public sealed record FeudToStoryline(int FeudUID,Storyline Destination);
public sealed record StorylineToFeud(int StorylineUID,Feud Destination);
public sealed record FeudControlRequest(string Origin,int? PreviousPlayerCompanyUID,int? NextPlayerCompanyUID,DateOnly Date,
    IReadOnlyList<FeudToStoryline> Incoming,IReadOnlyList<StorylineToFeud> Outgoing);
public sealed record FeudControlReceipt(string Origin,int? PreviousPlayerCompanyUID,int? NextPlayerCompanyUID,DateOnly Date,
    IReadOnlyList<FeudToStoryline> Incoming,IReadOnlyList<StorylineToFeud> Outgoing,
    IReadOnlyList<Feud> FormerFeuds,IReadOnlyList<Storyline> FormerStorylines);
public sealed record NarrativeControlState(int? PlayerCompanyUID,FeudState Feuds,IReadOnlyList<Storyline> Storylines,
    IReadOnlyList<FeudControlReceipt> Transfers);
public sealed record FeudControlResult(NarrativeControlState State,bool Applied,IReadOnlyList<string> Pending);

public static class FeudControlRules
{
    // TODO(PWR-FE-04): Approved destination identity, established Heat, stage/roles/importance,
    // Fan Success, public championship and history linkage across both representations.
    // TODO(PWR-FE-05): Draft, held and transitioned-record reconciliation; do not silently discard,
    // expose or activate private plans or treat historically concluded stories as ongoing.
    // TODO(PWR-FE-06): Actual control switch and transactional source/history/checkpoints, previously
    // processed segments/rewards, private plans and owner binding. No operational DB mutation here.
    private static FeudControlResult Pending(NarrativeControlState state,params string[] reason)=>
        new(state,false,Array.AsReadOnly(reason));
    private static bool SameIDs(IEnumerable<int> a,IEnumerable<int> b)=>a.ToHashSet().SetEquals(b);
    private static IEnumerable<int> CurrentWorkers(Storyline story)=>story.Participants.Where(p=>p.Status!=ParticipantStatus.Departed).Select(p=>p.WorkerUID);
    // Maps must be supplied by the eventual approved integration. This rule merely validates and moves
    // completed facts atomically in memory; no Storyline introduction, payoff, conclusion or reward function is called.
    public static FeudControlResult Convert(NarrativeControlState state,FeudControlRequest request,
        bool actualAuthorizedControlChange,bool approvedMappingAndHistory)
    {
        if(string.IsNullOrWhiteSpace(request.Origin)||request.PreviousPlayerCompanyUID is <=0||request.NextPlayerCompanyUID is <=0||
            request.PreviousPlayerCompanyUID==request.NextPlayerCompanyUID)
            throw new ArgumentException("Actual distinct company control identities required.");
        var retry=state.Transfers.SingleOrDefault(x=>x.Origin==request.Origin);
        if(retry is not null)
        {
            if(retry.PreviousPlayerCompanyUID!=request.PreviousPlayerCompanyUID||retry.NextPlayerCompanyUID!=request.NextPlayerCompanyUID||
                retry.Date!=request.Date)throw new InvalidOperationException("Conflicting control-change origin.");
            return new(state,false,Array.Empty<string>());
        }
        if(!actualAuthorizedControlChange||state.PlayerCompanyUID!=request.PreviousPlayerCompanyUID)
            return Pending(state,"Actual authorized control change required.");
        var feuds=FeudRules.Preserve(state.Feuds);
        if(state.Storylines.Select(s=>s.UID).Distinct().Count()!=state.Storylines.Count||
            feuds.Active.Any(f=>f.CompanyUID==state.PlayerCompanyUID))
            throw new InvalidOperationException("Invalid active narrative ownership or duplicate identity.");
        var sourceStories=state.Storylines.Where(s=>s.CompanyUID==request.PreviousPlayerCompanyUID).ToArray();
        if(sourceStories.Any(s=>s.Status is StorylineStatus.Draft or StorylineStatus.OnHold))
            return Pending(state,"Private draft or held Storyline requires approved handling.");
        var outgoing=sourceStories.Where(s=>s.Status==StorylineStatus.Active).ToArray();
        if(outgoing.Any(s=>!s.StartedOn.HasValue))
            return Pending(state,"Unintroduced or incomplete Storyline requires approved handling.");
        var incoming=feuds.Active.Where(f=>f.CompanyUID==request.NextPlayerCompanyUID).ToArray();
        if((outgoing.Length!=0||incoming.Length!=0)&&!approvedMappingAndHistory)
            return Pending(state,"Approved conversion mapping and historical linkage required.");
        if(request.Incoming.Select(m=>m.FeudUID).Distinct().Count()!=request.Incoming.Count||
            request.Outgoing.Select(m=>m.StorylineUID).Distinct().Count()!=request.Outgoing.Count||
            !SameIDs(request.Incoming.Select(m=>m.FeudUID),incoming.Select(f=>f.UID))||
            !SameIDs(request.Outgoing.Select(m=>m.StorylineUID),outgoing.Select(s=>s.UID)))
            return Pending(state,"Every ongoing narrative requires exactly one mapping.");
        var newStories=new List<Storyline>();
        var newFeuds=new List<Feud>();
        foreach(var source in incoming)
        {
            var mapped=request.Incoming.Single(m=>m.FeudUID==source.UID).Destination;
            if(mapped.UID<=0||mapped.CompanyUID!=source.CompanyUID||mapped.StartedOn!=source.StartedOn||
                mapped.Status!=StorylineStatus.Active||!SameIDs(CurrentWorkers(mapped),source.WorkerUIDs)||
                mapped.Description!=source.PublicDescription||mapped.Heat is null||
                request.Date<source.StartedOn)
                return Pending(state,"Incoming Storyline requires approved preserved start, participants, public context and existing calculation inputs.");
            newStories.Add(StorylineLifecycleRules.PreserveStartingStoryline(mapped));
        }
        foreach(var source in outgoing)
        {
            var mapped=FeudRules.Preserve(request.Outgoing.Single(m=>m.StorylineUID==source.UID).Destination);
            if(mapped.CompanyUID!=source.CompanyUID||mapped.StartedOn!=source.StartedOn||
                !SameIDs(mapped.WorkerUIDs,CurrentWorkers(source))||request.Date<mapped.StartedOn)
                return Pending(state,"Outgoing Feud must preserve original company, start and current participants.");
            // Public description/stakes are supplied from established public facts, never copied from
            // the private Storyline description or StorylinePlan. The caller must approve that projection.
            newFeuds.Add(mapped);
        }
        var remainingStories=state.Storylines.Where(s=>!outgoing.Any(o=>o.UID==s.UID)).ToArray();
        var remainingFeuds=feuds.Active.Where(f=>!incoming.Any(o=>o.UID==f.UID)).ToArray();
        // No collision with current or historical destination identity. Stable-ID reuse across
        // conversions is subject to explicit approved reconciliation, not a guessed allocation.
        if(newStories.Select(s=>s.UID).Distinct().Count()!=newStories.Count||
            newStories.Any(s=>remainingStories.Any(r=>r.UID==s.UID)||
                state.Transfers.SelectMany(t=>t.FormerStorylines).Any(r=>r.UID==s.UID))||
            newFeuds.Select(f=>f.UID).Distinct().Count()!=newFeuds.Count||
            newFeuds.Any(f=>remainingFeuds.Any(r=>r.UID==f.UID)||feuds.History.Any(h=>h.Feud.UID==f.UID)||
                state.Transfers.SelectMany(t=>t.FormerFeuds).Any(r=>r.UID==f.UID)))
            return Pending(state,"Destination identity collision requires approved stable identity reconciliation.");
        var receipt=new FeudControlReceipt(request.Origin,request.PreviousPlayerCompanyUID,request.NextPlayerCompanyUID,request.Date,
            Array.AsReadOnly(request.Incoming.Select(m=>new FeudToStoryline(m.FeudUID,newStories.Single(s=>s.UID==m.Destination.UID))).ToArray()),
            Array.AsReadOnly(request.Outgoing.Select(m=>new StorylineToFeud(m.StorylineUID,newFeuds.Single(f=>f.UID==m.Destination.UID))).ToArray()),
            Array.AsReadOnly(incoming),Array.AsReadOnly(outgoing));
        return new(new NarrativeControlState(request.NextPlayerCompanyUID,
            new FeudState(Array.AsReadOnly(remainingFeuds.Concat(newFeuds).ToArray()),feuds.History),
            Array.AsReadOnly(remainingStories.Concat(newStories).ToArray()),
            Array.AsReadOnly(state.Transfers.Append(receipt).ToArray())),true,Array.Empty<string>());
    }
}
