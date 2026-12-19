namespace PWR.Gameplay.Workers;

// 028 approved logical range and counters; physical Access types remain unverified.
public sealed record WorkerBehaviour(int WorkerUID,decimal OverallBehaviour,int MinorPositive,
    int MajorPositive,int MinorNegative,int MajorNegative,int BestBehaviour);
public enum BehaviourReaction { MinorPositive,MajorPositive,MinorNegative,MajorNegative }
public enum BehaviourIncidentCategory { ApplicableNegativeConduct,Injury,Illness,LegitimateCreativeDisagreement,OtherUnrelated }
public sealed record DisciplinaryContext(int WorkerUID,int CompanyUID,int IncidentUID,string DisciplinaryAction);
public sealed record AttributeChange(int AttributeUID,bool IsPermanent,bool Add);
public sealed record BehaviourReactionResult(WorkerBehaviour Behaviour,BehaviourReaction Reaction);
public sealed record BehaviourDayResult(IReadOnlyList<WorkerBehaviour> Records,DateOnly ProcessedThrough);

public static class WorkerBehaviourRules
{
    // TODO(PWR-WB-01): Verify tblBehave physical types, original values and one global row per worker; 028 logical range/initial value approved.
    // TODO(PWR-WB-02): Actual qualifying reaction probability/context; 028 weights and counter treatment approved.
    // TODO(PWR-WB-03): Actual qualifying disciplinary reaction and durable protection checkpoint; 028 durations/renewal approved.
    // TODO(PWR-WB-04): Finalize nonpermanent Attribute development; 028 negative conduct modifier bands approved.
    // TODO(PWR-WB-05): Finalize AI disciplinary choices and independent morale effects; persist daily/event processing once.
    public static WorkerBehaviour Initialize(int workerUID)=>workerUID>0?new(workerUID,50m,0,0,0,0,0):
        throw new ArgumentOutOfRangeException(nameof(workerUID));
    public static WorkerBehaviour EnsureRecord(int workerUID,IEnumerable<WorkerBehaviour> existing)=>
        EnsureRecord(workerUID,existing,Initialize);
    public static decimal NegativeIncidentModifier(WorkerBehaviour worker,BehaviourIncidentCategory category)
    {
        if(category!=BehaviourIncidentCategory.ApplicableNegativeConduct)return 0m;
        return worker.OverallBehaviour switch
        {
            <0m or >100m=>throw new ArgumentOutOfRangeException(nameof(worker)),
            <=20m=>.50m,<=40m=>.25m,<=60m=>0m,<=80m=>-.25m,_=>-.50m
        };
    }
    public static decimal Adjustment(BehaviourReaction reaction)=>reaction switch
    {
        BehaviourReaction.MinorPositive=>1m,BehaviourReaction.MajorPositive=>3m,
        BehaviourReaction.MinorNegative=>-1m,BehaviourReaction.MajorNegative=>-3m,
        _=>throw new ArgumentOutOfRangeException(nameof(reaction))
    };
    public static int ProtectionDays(BehaviourReaction reaction)=>reaction switch
    {
        BehaviourReaction.MinorPositive=>7,BehaviourReaction.MajorPositive=>30,
        BehaviourReaction.MinorNegative or BehaviourReaction.MajorNegative=>0,
        _=>throw new ArgumentOutOfRangeException(nameof(reaction))
    };
    // Actual reaction and positive disciplinary protection eligibility are independently established.
    public static BehaviourReactionResult? React(WorkerBehaviour current,DisciplinaryContext context,
        BehaviourReaction? qualifiedReaction,bool qualifyingPositiveDisciplinaryReaction)
    {
        if(current.WorkerUID!=context.WorkerUID)throw new InvalidOperationException("Worker identity mismatch.");
        if(!qualifiedReaction.HasValue)return null;
        var reaction=qualifiedReaction.Value;
        if(current.OverallBehaviour is <0m or >100m)throw new InvalidOperationException("Reconcile existing Behaviour range before applying.");
        return ReactCore(current,context,reaction,
            Math.Clamp(current.OverallBehaviour+Adjustment(reaction),0m,100m),
            qualifyingPositiveDisciplinaryReaction?Math.Max(current.BestBehaviour,ProtectionDays(reaction)):current.BestBehaviour);
    }
    // Legacy initializer no longer determines the approved 028 starting value.
    public static WorkerBehaviour EnsureRecord(int workerUID,IEnumerable<WorkerBehaviour> existing,
        Func<int,WorkerBehaviour> approvedNeutralInitializer)
    {
        if(workerUID<=0)throw new ArgumentOutOfRangeException(nameof(workerUID));
        var found=existing.Where(r=>r.WorkerUID==workerUID).ToArray();
        if(found.Length>1) throw new InvalidOperationException("Duplicate global behaviour record.");
        var record=found.Length==1?found[0]:Initialize(workerUID);
        if(record.WorkerUID!=workerUID || record.BestBehaviour<0 || record.MinorPositive<0 ||
            record.MajorPositive<0 || record.MinorNegative<0 || record.MajorNegative<0)
            throw new InvalidOperationException("Invalid behaviour record.");
        return record;
    }

    // Compatibility adapter: legacy callbacks no longer own approved numerical values.
    // Reaction selection remains contextual. The old disciplinary entry point is eligible for
    // protection when an actual positive reaction has been supplied.
    [Obsolete("Use the 028 qualified reaction overload; numeric callbacks are superseded.")]
    public static BehaviourReactionResult React(WorkerBehaviour current,DisciplinaryContext context,
        Func<WorkerBehaviour,DisciplinaryContext,BehaviourReaction> reactionEvaluator,
        Func<WorkerBehaviour,BehaviourReaction,decimal> overallEvaluator,
        Func<WorkerBehaviour,BehaviourReaction,int> bestBehaviourEvaluator)=>
        React(current,context,reactionEvaluator(current,context),true)!;

    private static BehaviourReactionResult ReactCore(WorkerBehaviour current,DisciplinaryContext context,
        BehaviourReaction reaction,decimal overall,int best)
    {
        if(current.WorkerUID!=context.WorkerUID)throw new InvalidOperationException("Worker identity mismatch.");
        var counted=reaction switch
        {
            BehaviourReaction.MinorPositive=>current with {MinorPositive=checked(current.MinorPositive+1)},
            BehaviourReaction.MajorPositive=>current with {MajorPositive=checked(current.MajorPositive+1)},
            BehaviourReaction.MinorNegative=>current with {MinorNegative=checked(current.MinorNegative+1)},
            BehaviourReaction.MajorNegative=>current with {MajorNegative=checked(current.MajorNegative+1)},
            _=>throw new ArgumentOutOfRangeException(nameof(reaction))
        };
        return new(counted with {OverallBehaviour=overall,BestBehaviour=best},reaction);
    }

    public static bool AllowsIncident(WorkerBehaviour record,BehaviourIncidentCategory category)=>
        record.BestBehaviour<=0 || category!=BehaviourIncidentCategory.ApplicableNegativeConduct;

    public static IReadOnlyList<AttributeChange> PermittedAttributeChanges(IEnumerable<AttributeChange> proposed)=>
        Array.AsReadOnly(proposed.Where(c=>!c.IsPermanent).ToArray());

    // Persist returned records and the existing global processing checkpoint in one transaction.
    // No new tblBehave field; require sequential daily processing and no second decrement.
    public static BehaviourDayResult ProcessDay(IEnumerable<WorkerBehaviour> records,DateOnly processedThrough,DateOnly date)
    {
        var rows=records.ToArray();
        if(rows.Select(r=>r.WorkerUID).Distinct().Count()!=rows.Length || rows.Any(r=>r.BestBehaviour<0))
            throw new InvalidOperationException("Invalid global behaviour records.");
        if(date<=processedThrough) return new(Array.AsReadOnly(rows),processedThrough);
        if(date!=processedThrough.AddDays(1)) throw new InvalidOperationException("Process each day in sequence.");
        return new(Array.AsReadOnly(rows.Select(r=>r with {BestBehaviour=Math.Max(0,r.BestBehaviour-1)}).ToArray()),date);
    }
}
