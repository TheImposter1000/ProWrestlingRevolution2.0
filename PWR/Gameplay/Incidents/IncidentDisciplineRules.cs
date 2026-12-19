using PWR.Gameplay.Backstage;
using PWR.Gameplay.Management;

namespace PWR.Gameplay.Incidents;

// Logical action and priority labels from 016D/028. No persisted lookup codes inferred.
public enum IncidentDisciplineAction { TakeNoAction,InformalDiscussion,FormalWarning,SternWarning,FinancialFine,Suspension,Termination }
public enum IncidentManagementPriority { NoIntervention,Low,Moderate,High,Critical }
public sealed record ComparableMisconduct(string Origin,DateOnly Date,int WorkerUID,bool Confirmed,bool Comparable,bool LegitimateCircumstance);
public sealed record DisciplineRecommendation(IncidentDisciplineAction Standard,int EscalationLevels);
public sealed record IncidentManagementContext(int CompanyUID,ManagementContact? TalentRelations,ManagementContact? HeadBooker,
    decimal? TalentRelationsEffectiveness);
public sealed record IncidentDisciplineDecision(string Origin,string IncidentOrigin,int CompanyUID,int WorkerUID,int DecisionMakerUID,
    DateOnly Date,IncidentSignificance Significance,IncidentDisciplineAction Action,bool Authorized,bool DirectApprovalRequired);
public sealed record IncidentDisciplineState(IReadOnlyList<IncidentDisciplineDecision> Committed);
public sealed record IncidentDisciplineChange(IncidentDisciplineState State,IncidentDisciplineDecision Decision,bool Applied);

public static class IncidentDisciplineRules
{
    // TODO(PWR-BI-05): Contract-specific eligibility, permissible fines, suspension terms, exact neighboring action and management Attribute overlap.
    // TODO(PWR-BI-06): Actual qualified individual Behaviour response and Attribute development; reuse WorkerBehaviourRules.
    // TODO(PWR-BI-08): Atomic authorization, history, actual finance/absence/employment consequences, durable checkpoints.
    public static IncidentDisciplineAction Standard(IncidentSignificance significance)=>significance switch
    {
        IncidentSignificance.Insignificant=>IncidentDisciplineAction.TakeNoAction,
        IncidentSignificance.Minor=>IncidentDisciplineAction.InformalDiscussion,
        IncidentSignificance.Moderate=>IncidentDisciplineAction.FormalWarning,
        IncidentSignificance.Significant=>IncidentDisciplineAction.SternWarning,
        IncidentSignificance.Major=>IncidentDisciplineAction.FinancialFine,
        IncidentSignificance.Exceptional=>IncidentDisciplineAction.Suspension,
        IncidentSignificance.Phenomenal=>IncidentDisciplineAction.Termination,
        _=>throw new ArgumentOutOfRangeException(nameof(significance))
    };
    public static int PreviousComparable(string currentOrigin,DateOnly date,int worker,IEnumerable<ComparableMisconduct> history)
    {
        if(worker<=0||string.IsNullOrWhiteSpace(currentOrigin))throw new ArgumentException("Actual case and worker required.");
        return history.Where(h=>h.WorkerUID==worker&&h.Origin!=currentOrigin&&h.Confirmed&&h.Comparable&&!h.LegitimateCircumstance&&
            h.Date<=date&&date.DayNumber-h.Date.DayNumber<=90).Select(h=>h.Origin).Distinct(StringComparer.Ordinal).Count();
    }
    public static int EscalationLevels(int count)=>count switch
    {
        <0=>throw new ArgumentOutOfRangeException(nameof(count)),<=1=>0,<=3=>1,_=>2
    };
    public static DisciplineRecommendation Recommend(IncidentSignificance significance,int previousComparable)=>
        new(Standard(significance),EscalationLevels(previousComparable));
    // Only eligible actions form the ladder. When the starting action is ineligible, caller must
    // supply the actually appropriate eligible action; do not guess an equivalent fine/suspension.
    public static IncidentDisciplineAction Increase(IncidentDisciplineAction appropriateEligible,int levels,
        IReadOnlySet<IncidentDisciplineAction> eligible)
    {
        if(levels<0||!eligible.Contains(appropriateEligible)||eligible.Any(a=>!Enum.IsDefined(a)))
            throw new ArgumentException("Use the approved eligible ladder.");
        var ladder=eligible.OrderBy(a=>a).ToArray();
        return ladder[Math.Min(ladder.Length-1,Array.IndexOf(ladder,appropriateEligible)+levels)];
    }
    public static bool RequiresDirectApproval(IncidentSignificance significance,IncidentDisciplineAction action)
    {
        if(!Enum.IsDefined(significance)||!Enum.IsDefined(action))throw new ArgumentOutOfRangeException();
        return significance is IncidentSignificance.Exceptional or IncidentSignificance.Phenomenal||
            action is IncidentDisciplineAction.Suspension or IncidentDisciplineAction.Termination;
    }
    public static decimal AppropriateResponse(decimal effectiveness)=>effectiveness switch
    {
        <0m or >100m=>throw new ArgumentOutOfRangeException(nameof(effectiveness)),<=20m=>.20m,<=40m=>.40m,
        <=60m=>.60m,<=80m=>.80m,<=90m=>.90m,_=>.95m
    };
    public static InformalManagementRoute Route(IncidentManagementContext context)=>
        LockerRoomInteractionRules.ReportTo(context.CompanyUID,context.TalentRelations,context.HeadBooker);
    public static decimal? AppropriateResponse(IncidentManagementContext context)=>Route(context) switch
    {
        InformalManagementRoute.HeadOfTalentRelations=>AppropriateResponse(context.TalentRelationsEffectiveness??
            throw new ArgumentException("Actual Talent Relations effectiveness required.")),
        InformalManagementRoute.HeadBooker=>.60m,
        _=>null
    };
    // 50/50 within the inappropriate pool, only when both eligible neighbors exist.
    // Return null if the selected direction cannot be evaluated without the outstanding edge policy.
    public static IncidentDisciplineAction? InappropriateResponse(IncidentDisciplineAction appropriate,
        IReadOnlySet<IncidentDisciplineAction> eligible,decimal sample)
    {
        if(sample is <0m or >=1m||!eligible.Contains(appropriate)||eligible.Any(a=>!Enum.IsDefined(a)))throw new ArgumentException();
        var ladder=eligible.OrderBy(a=>a).ToArray();var index=Array.IndexOf(ladder,appropriate);
        if(index==0||index==ladder.Length-1)return null;
        return ladder[index+(sample<.50m?-1:1)];
    }
    public static IncidentDisciplineAction? AttributeShift(IncidentDisciplineAction selected,IReadOnlySet<IncidentDisciplineAction> eligible,
        IReadOnlySet<int> attributes,decimal sample)
    {
        if(sample is <0m or >=1m||!eligible.Contains(selected)||eligible.Any(a=>!Enum.IsDefined(a)))throw new ArgumentException();
        bool strict=attributes.Contains(100),soft=attributes.Contains(101);
        if(strict&&soft)return null;
        if(sample>=.50m||!strict&&!soft)return selected;
        var ladder=eligible.OrderBy(a=>a).ToArray();int index=Array.IndexOf(ladder,selected)+(strict?1:-1);
        return index>=0&&index<ladder.Length?ladder[index]:null;
    }
    // Supplied factual circumstances take precedence over the indicative priority labels.
    // A low-severity private concern is not automatically a management task.
    public static IncidentManagementPriority Priority(IncidentSignificance significance,bool legitimateKnownConcern,
        bool appropriatelyResolved,bool immediateSafetyConcern,bool seriousMisconduct,bool majorUnresolvedConflict,
        bool repeatedDisciplinaryConcern)
    {
        if(!Enum.IsDefined(significance))throw new ArgumentOutOfRangeException(nameof(significance));
        if(!legitimateKnownConcern)return IncidentManagementPriority.NoIntervention;
        if(immediateSafetyConcern||significance==IncidentSignificance.Phenomenal)return IncidentManagementPriority.Critical;
        if(significance==IncidentSignificance.Exceptional||seriousMisconduct||majorUnresolvedConflict)return IncidentManagementPriority.High;
        if(appropriatelyResolved)return IncidentManagementPriority.NoIntervention;
        if(significance==IncidentSignificance.Significant||repeatedDisciplinaryConcern)return IncidentManagementPriority.Moderate;
        // Major circumstances require their actual serious/unresolved classification; do not invent a fixed priority.
        if(significance==IncidentSignificance.Major)throw new InvalidOperationException("Actual major incident priority context required.");
        return significance==IncidentSignificance.Insignificant?IncidentManagementPriority.NoIntervention:IncidentManagementPriority.Low;
    }
    public static IncidentDisciplineState Empty()=>new(Array.Empty<IncidentDisciplineDecision>());
    // A pending recommendation is not a committed punishment. One final decision per supplied
    // canonical decision identity; different actual subsequent decisions require distinct origins.
    public static IncidentDisciplineChange Commit(IncidentDisciplineState state,IncidentDisciplineDecision decision,
        IncidentManagementContext context,IReadOnlySet<IncidentDisciplineAction> contractEligibleActions,
        bool actualCaseEstablished,bool directApprovalConfirmed)
    {
        if(string.IsNullOrWhiteSpace(decision.Origin)||string.IsNullOrWhiteSpace(decision.IncidentOrigin)||
            decision.WorkerUID<=0||decision.DecisionMakerUID<=0||decision.CompanyUID!=context.CompanyUID)
            throw new ArgumentException("Actual decision identities required.");
        var prior=state.Committed.SingleOrDefault(d=>d.Origin==decision.Origin);
        if(prior is not null)return prior==decision?new(state,prior,false):throw new InvalidOperationException("Conflicting committed decision.");
        bool direct=RequiresDirectApproval(decision.Significance,decision.Action);
        if(decision.DirectApprovalRequired!=direct)throw new ArgumentException("Direct approval flag mismatch.");
        if(!actualCaseEstablished||!decision.Authorized||!contractEligibleActions.Contains(decision.Action))return new(state,decision,false);
        var route=Route(context);
        var authorized=direct?context.HeadBooker:route==InformalManagementRoute.HeadOfTalentRelations?context.TalentRelations:
            route==InformalManagementRoute.HeadBooker?context.HeadBooker:null;
        if(authorized is not {Available:true,Conflicted:false}||authorized.WorkerUID!=decision.DecisionMakerUID||
            direct&&!directApprovalConfirmed)return new(state,decision,false);
        return new(new(Array.AsReadOnly(state.Committed.Append(decision).ToArray())),decision,true);
    }
}
