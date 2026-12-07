namespace PWR.Gameplay.Workers;

// Provisional domain numeric types, not verified Access field types or approved ranges.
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
    // TODO(PWR-WB-01): Verify tblBehave physical types/ranges and neutral initialization; one global row per worker.
    // TODO(PWR-WB-02): Finalize reaction probability and overall behaviour weighting, thresholds/counter treatment.
    // TODO(PWR-WB-03): Finalize Best Behaviour entry, duration and renewal/stacking rules.
    // TODO(PWR-WB-04): Finalize nonpermanent personality/attribute development and incident likelihood.
    // TODO(PWR-WB-05): Finalize AI disciplinary choices and independent morale effects; persist daily/event processing once.
    public static WorkerBehaviour EnsureRecord(int workerUID,IEnumerable<WorkerBehaviour> existing,
        Func<int,WorkerBehaviour> approvedNeutralInitializer)
    {
        var found=existing.Where(r=>r.WorkerUID==workerUID).ToArray();
        if(found.Length>1) throw new InvalidOperationException("Duplicate global behaviour record.");
        var record=found.Length==1?found[0]:approvedNeutralInitializer(workerUID);
        if(record.WorkerUID!=workerUID || record.BestBehaviour<0 || record.MinorPositive<0 ||
            record.MajorPositive<0 || record.MinorNegative<0 || record.MajorNegative<0)
            throw new InvalidOperationException("Invalid behaviour record.");
        return record;
    }

    // Evaluators receive the incident/action context; personality, attributes, relationships and severity
    // are resolved by the caller. No assumption about severity of discipline versus reaction.
    public static BehaviourReactionResult React(WorkerBehaviour current,DisciplinaryContext context,
        Func<WorkerBehaviour,DisciplinaryContext,BehaviourReaction> reactionEvaluator,
        Func<WorkerBehaviour,BehaviourReaction,decimal> overallEvaluator,
        Func<WorkerBehaviour,BehaviourReaction,int> bestBehaviourEvaluator)
    {
        if(current.WorkerUID!=context.WorkerUID) throw new InvalidOperationException("Worker identity mismatch.");
        var reaction=reactionEvaluator(current,context);
        var counted=reaction switch
        {
            BehaviourReaction.MinorPositive=>current with {MinorPositive=checked(current.MinorPositive+1)},
            BehaviourReaction.MajorPositive=>current with {MajorPositive=checked(current.MajorPositive+1)},
            BehaviourReaction.MinorNegative=>current with {MinorNegative=checked(current.MinorNegative+1)},
            BehaviourReaction.MajorNegative=>current with {MajorNegative=checked(current.MajorNegative+1)},
            _=>throw new ArgumentOutOfRangeException(nameof(reaction))
        };
        var overall=overallEvaluator(counted,reaction);
        var best=reaction is BehaviourReaction.MinorPositive or BehaviourReaction.MajorPositive
            ?bestBehaviourEvaluator(counted,reaction):current.BestBehaviour;
        if(best<0) throw new InvalidOperationException("Best Behaviour duration cannot be negative.");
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
