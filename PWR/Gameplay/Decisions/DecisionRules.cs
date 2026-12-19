namespace PWR.Gameplay.Decisions;

// Logical projection of source-owned records, never a new stored category/status lookup.
// Each source retains its own payload, lifecycle, eligibility, response timing and effects.
public enum DecisionWorkflow { Instantaneous,Delayed,Exceptional,Informational }
public readonly record struct DecisionSourceKey(string Source,string Origin);
public sealed record DecisionPlayerScope(int PlayerUID,IReadOnlySet<int> ControlledCompanyUIDs);
public sealed record DecisionCandidate(DecisionSourceKey Key,int? ResponsiblePlayerUID,int? ResponsibleCompanyUID,
    DecisionWorkflow Workflow,bool ActualResponseOrOccurrence,bool MandatoryPlayerAction,bool Outstanding,
    string Subject,string Description,string ActionLabel);
public sealed record DecisionEntry(DecisionSourceKey Key,string Subject,string Description,string ActionLabel);
public sealed record DecisionView(IReadOnlyList<DecisionEntry> Outstanding)
{
    public bool IlluminatedYellow=>Outstanding.Count>0;
    public bool BlocksAdvancement=>Outstanding.Count>0;
}

public static class DecisionRules
{
    // TODO(PWR-DE-01): Reconcile actual source identities, WaitingForUser flags, player control and visibility.
    // TODO(PWR-DE-02): Bind every source adapter to actual pending state; no generic decision persistence.
    // TODO(PWR-DE-03): Integrate source-specific navigation and atomic successful resolution.
    // TODO(PWR-DE-04): Bind Company Office light bulb and refresh; never persist a toggle or counter.
    // TODO(PWR-DE-05): Enforce shared advancement entry/next safe boundary and save/load, independent of Mail.
    public static void ValidateScope(DecisionPlayerScope scope)
    {
        if(scope.PlayerUID<=0||scope.ControlledCompanyUIDs.Any(id=>id<=0))
            throw new ArgumentException("Use authoritative current player and company control.");
    }
    private static bool Owned(DecisionPlayerScope scope,DecisionCandidate candidate)=>
        (candidate.ResponsiblePlayerUID.HasValue||candidate.ResponsibleCompanyUID.HasValue)&&
        (!candidate.ResponsiblePlayerUID.HasValue||candidate.ResponsiblePlayerUID==scope.PlayerUID)&&
        (!candidate.ResponsibleCompanyUID.HasValue||scope.ControlledCompanyUIDs.Contains(candidate.ResponsibleCompanyUID.Value));
    private static void ValidateKey(DecisionSourceKey key)
    {
        if(string.IsNullOrWhiteSpace(key.Source)||string.IsNullOrWhiteSpace(key.Origin))
            throw new ArgumentException("Use canonical source-owned identity.");
    }
    public static bool IsActionable(DecisionPlayerScope scope,DecisionCandidate candidate)
    {
        ValidateScope(scope);
        if(!Enum.IsDefined(candidate.Workflow))throw new ArgumentException("Invalid workflow.");
        return Owned(scope,candidate)&&candidate.Outstanding&&candidate.ActualResponseOrOccurrence&&
            candidate.MandatoryPlayerAction&&candidate.Workflow is DecisionWorkflow.Delayed or DecisionWorkflow.Exceptional;
    }
    // Rebuild from authoritative current source state, including after save/load and every action.
    // Identical duplicate projections collapse; inconsistent snapshots must be reconciled, not silently ignored.
    // Source names and origin keys must be canonical across adapters, not generated on refresh.
    public static DecisionView Read(DecisionPlayerScope scope,IEnumerable<DecisionCandidate> sourceRecords)
    {
        ValidateScope(scope);
        var records=sourceRecords.Where(c=>Owned(scope,c)).ToArray();
        var entries=new List<DecisionEntry>();
        foreach(var group in records.GroupBy(c=>c.Key))
        {
            ValidateKey(group.Key);
            var distinct=group.Distinct().ToArray();
            if(distinct.Length!=1)throw new InvalidOperationException("Conflicting projections of the same source decision.");
            var candidate=distinct[0];
            if(!IsActionable(scope,candidate))continue;
            if(string.IsNullOrWhiteSpace(candidate.Subject)||string.IsNullOrWhiteSpace(candidate.Description)||
                string.IsNullOrWhiteSpace(candidate.ActionLabel))
                throw new ArgumentException("Actionable source must identify the matter and originating interface.");
            entries.Add(new(candidate.Key,candidate.Subject,candidate.Description,candidate.ActionLabel));
        }
        return new(Array.AsReadOnly(entries.ToArray()));
    }
    // View Awaiting Action obtains the actual source key; the source interface owns available
    // responses. No generic acceptance, dismissal, resolution or effect processor exists here.
    public static DecisionEntry ViewAwaitingAction(DecisionPlayerScope scope,IEnumerable<DecisionCandidate> current,
        DecisionSourceKey key)
    {
        ValidateKey(key);
        return Read(scope,current).Outstanding.SingleOrDefault(entry=>entry.Key==key)
            ??throw new InvalidOperationException("This matter is no longer actionable for the current player.");
    }
    // Both single and multi-day advancement must call this at entry; the simulation owner
    // must also query after its safe processing boundary before advancing another game day.
    public static bool CanAdvance(DecisionPlayerScope scope,IEnumerable<DecisionCandidate> current,bool independentRestrictionsAllow)=>
        independentRestrictionsAllow&&!Read(scope,current).BlocksAdvancement;
    public static void RequireAdvancementAllowed(DecisionPlayerScope scope,IEnumerable<DecisionCandidate> current,
        bool independentRestrictionsAllow)
    {
        if(!CanAdvance(scope,current,independentRestrictionsAllow))
            throw new InvalidOperationException("Resolve outstanding Decisions and other advancement restrictions first.");
    }
}
