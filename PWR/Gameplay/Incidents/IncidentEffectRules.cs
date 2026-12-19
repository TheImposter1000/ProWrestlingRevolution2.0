using PWR.Gameplay.Backstage;
using PWR.Gameplay.Attributes;
using PWR.Gameplay.Morale;
using PWR.Gameplay.Management;
using PWR.Gameplay.Relationships;
using PWR.Gameplay.Workers;

namespace PWR.Gameplay.Incidents;

// These are logical origin purposes, not new tables, and must be committed with the actual owner state.
public enum IncidentEffectPurpose { IndividualMorale,Relationship,Behaviour,CollectiveIncident,CollectiveDiscipline,Finance,Absence,Employment,Health,Publicity }
public sealed record IncidentEffectKey(string Origin,IncidentEffectPurpose Purpose,int? CompanyUID,int? WorkerUID,int? OtherWorkerUID,string Context);
public sealed record IncidentEffectState(IReadOnlySet<IncidentEffectKey> Completed);
public sealed record IncidentEffectChange<T>(IncidentEffectState Effects,T OwnerState,bool Applied);

public static class IncidentEffectRules
{
    // TODO(PWR-BI-08): Persist atomic source/purpose/recipient checkpoints with each actual owner.
    public static IncidentEffectState Empty()=>new(new HashSet<IncidentEffectKey>());
    public static IncidentEffectChange<T> Apply<T>(IncidentEffectState state,IncidentEffectKey key,T ownerState,
        bool qualifiedCompletedConsequence,Func<T,T> ownerOperation)
    {
        if(string.IsNullOrWhiteSpace(key.Origin)||string.IsNullOrWhiteSpace(key.Context)||
            !Enum.IsDefined(key.Purpose)||key.CompanyUID is <=0||key.WorkerUID is <=0||key.OtherWorkerUID is <=0)
            throw new ArgumentException("Invalid consequence identity.");
        if(key.Purpose is IncidentEffectPurpose.Relationship or IncidentEffectPurpose.Behaviour)
        {
            if(key.CompanyUID.HasValue||!key.WorkerUID.HasValue)throw new ArgumentException("Global worker consequence required.");
            if(key.Purpose==IncidentEffectPurpose.Relationship&&(!key.OtherWorkerUID.HasValue||key.WorkerUID.Value>=key.OtherWorkerUID.Value))
                throw new ArgumentException("Use canonical pair orientation.");
        }
        if(!qualifiedCompletedConsequence||state.Completed.Contains(key))return new(state,ownerState,false);
        var result=ownerOperation(ownerState);
        var completed=state.Completed.ToHashSet();completed.Add(key);
        return new(new(completed),result,true);
    }
    // Existing owner performs progression and canonical origin/category dedup, not another rating.
    public static RelationshipChange RelationshipProgress(IncidentRecord incident,RelationshipState relationship,
        RelationshipCategory category,IncidentSignificance individualSignificance,RelationshipDirection direction,
        bool independentlyQualified,ContextualRelationship context=ContextualRelationship.Preserve,bool actualRefusal=false)
    {
        var pair=relationship.Relationship.Pair;
        if(!incident.Participants.Any(p=>p.WorkerUID==pair.First)||!incident.Participants.Any(p=>p.WorkerUID==pair.Second))
            throw new ArgumentException("Relationship participants must be actual participants.");
        return WorkerRelationshipRules.Progress(relationship,incident.Origin,category,individualSignificance,direction,
            independentlyQualified,context,actualRefusal);
    }
    // Owner preserves the original 026 ledger, disabled policy, grievance and duration calculations.
    // Authoritative employer scope is supplied by the source, including eligible non-employer developments.
    public static MoraleChange PostMorale(IncidentRecord incident,MoraleLedger ledger,MoraleEvent evt,
        IReadOnlySet<MoraleKey> qualifiedRecipients,IReadOnlySet<int> attributes,Func<int> allocateUID,
        bool enabled,Func<bool> recordWhileDisabled,Func<decimal,decimal> combinedDuration,Func<decimal,decimal> fractionalDuration,
        bool authorizedEscalation=false)
    {
        if(evt.Origin!=incident.Origin||evt.Date!=incident.Date)throw new ArgumentException("Use the canonical actual incident source.");
        if(!qualifiedRecipients.Contains(ledger.Key))return new(ledger,false);
        return WorkerMoraleRules.Post(ledger,evt,attributes,allocateUID,enabled,recordWhileDisabled,combinedDuration,fractionalDuration,authorizedEscalation);
    }
    // Actual eligible conduct only; one global checkpoint per worker and qualified origin.
    public static IncidentEffectChange<WorkerBehaviour> ApplyBehaviour(IncidentEffectState state,IncidentRecord incident,
        WorkerBehaviour worker,DisciplinaryContext context,BehaviourReaction? qualifiedReaction,bool qualifyingPositiveDisciplinaryReaction)
    {
        if(context.WorkerUID!=worker.WorkerUID||!incident.Participants.Any(p=>p.WorkerUID==worker.WorkerUID))
            throw new ArgumentException("Use the actual qualifying worker.");
        return Apply(state,new(incident.Origin,IncidentEffectPurpose.Behaviour,null,worker.WorkerUID,null,"Conduct"),
            worker,qualifiedReaction.HasValue,w=>WorkerBehaviourRules.React(w,context,qualifiedReaction,qualifyingPositiveDisciplinaryReaction)!.Behaviour);
    }
    // Separate actual decision origin from original event, even if both concern the same incident.
    public static OtherFactorChange RecordCollectiveIncident(OtherFactorState state,IncidentRecord incident,
        CollectiveImpact actualImpact,IncidentOutcome collectiveOutcome,string factualDescription)
    {
        if(incident.CompanyUID!=state.CompanyUID)throw new ArgumentException("Company mismatch.");
        return BackstageFactorRules.RecordIncident(state,"incident:"+incident.Origin,incident.Date,
            BackstageIncidentRules.CollectiveSeverity(actualImpact,collectiveOutcome),factualDescription);
    }
    public static OtherFactorChange RecordCollectiveDiscipline(OtherFactorState state,IncidentDisciplineState decisions,
        string decisionOrigin,IEnumerable<IndividualCollectiveReaction> reactions,string factualDescription)
    {
        var decision=decisions.Committed.SingleOrDefault(d=>d.Origin==decisionOrigin);
        if(decision is null)return new(state,false);
        if(decision.CompanyUID!=state.CompanyUID)throw new ArgumentException("Company mismatch.");
        var reaction=BackstageIncidentRules.CollectiveDiscipline(reactions);
        return reaction.HasValue?BackstageFactorRules.RecordDiscipline(state,"discipline:"+decision.Origin,decision.Date,reaction.Value,factualDescription):new(state,false);
    }
}
