using PWR.Gameplay.Attributes;
using PWR.Gameplay.Incidents;

namespace PWR.Gameplay.Morale;

public enum MoraleSeriousAction { InformalComplaint,FormalComplaint,DemandResolution,ReleaseRequest,Notice,SitOut }
public sealed record MoraleStreak(MoraleKey Key,MoraleClass Classification,DateOnly Since,DateOnly LastObserved);
public sealed record MoraleConsequenceState(MoraleKey Key,DateOnly? LastWeeklyEvaluation,DateOnly? LastOptionalIntervention,
    IReadOnlySet<string> ProcessedImmediateOrigins);
public sealed record MoraleConsequenceFacts(bool ActiveContract,bool ActiveGrievance,bool SeriousUnresolvedGrievance,bool FailedResolutionOrRefusedRelease,
    bool PendingDecision,bool ContractPermitsNotice,bool SecureEmployment,bool ExceptionalContext);
public sealed record MoraleConsequenceEvaluation(MoraleConsequenceState State,MoraleSeriousAction? Action,bool Evaluated);
public sealed record MoraleInterventionEvaluation(MoraleConsequenceState State,bool Attempt,bool Evaluated);
public static class MoraleManagementRules
{
    // TODO(PWR-MO-13): Consecutive threshold transitions, daily history and action selection.
    // TODO(PWR-MO-14): Combined probability weighting, competing actions, immediate exceptional context.
    // TODO(PWR-MO-15): AI intervention selection and authoritative weekly/immediate checkpoints.
    // TODO(PWR-MO-16): Actual feedback, private projections, settings and runtime persistence.
    public static MoraleStreak Observe(MoraleStreak? previous,MoraleKey key,MoraleClass current,DateOnly date,
        Func<MoraleStreak,MoraleClass,DateOnly,DateOnly> transition)
    {
        if(key.WorkerUID<=0||key.CompanyUID<=0||!Enum.IsDefined(current))throw new ArgumentException("Invalid streak.");
        if(previous is null)return new(key,current,date,date);
        if(previous.Key!=key||previous.Since>previous.LastObserved||date<previous.LastObserved)throw new ArgumentException("Invalid chronology.");
        if(date>previous.LastObserved.AddDays(1))throw new InvalidOperationException("Restore actual intervening daily eligibility observations.");
        var since=previous.Classification==current?previous.Since:transition(previous,current,date);
        if(since<previous.Since||since>date)throw new InvalidOperationException("Invalid threshold transition.");
        return new(key,current,since,date);
    }
    public static int MinimumDays(MoraleClass c)=>c switch
    {MoraleClass.Discontent=>30,MoraleClass.Unhappy or MoraleClass.VeryUnhappy=>14,MoraleClass.Miserable=>7,MoraleClass.Furious=>1,_=>int.MaxValue};
    public static int Days(MoraleStreak streak,Func<MoraleStreak,int> elapsedPolicy)
    {
        int days=elapsedPolicy(streak);
        if(days<0||days>streak.LastObserved.DayNumber-streak.Since.DayNumber+1)throw new InvalidOperationException("Invalid calendar duration.");
        return days;
    }
    public static decimal ReleaseChance(MoraleClass c)=>c switch {MoraleClass.VeryUnhappy=>.05m,MoraleClass.Miserable=>.15m,MoraleClass.Furious=>.30m,_=>0m};
    public static decimal InterventionChance(MoraleClass c)=>c switch {MoraleClass.Discontent=>.05m,MoraleClass.Unhappy=>.15m,
        MoraleClass.VeryUnhappy=>.35m,MoraleClass.Miserable=>.60m,MoraleClass.Furious=>.85m,_=>0m};
    public static IReadOnlyList<MoraleSeriousAction> Eligible(MoraleClass c,int consecutiveDays,MoraleConsequenceFacts facts,bool enabled)
    {
        if(consecutiveDays<0||!Enum.IsDefined(c))throw new ArgumentOutOfRangeException();
        if(!enabled||!facts.ActiveContract||!facts.ActiveGrievance||facts.PendingDecision||c>=MoraleClass.Neutral)return Array.Empty<MoraleSeriousAction>();
        if(consecutiveDays<MinimumDays(c)&&!facts.ExceptionalContext)return Array.Empty<MoraleSeriousAction>();
        var result=new List<MoraleSeriousAction>();
        if(c==MoraleClass.Discontent)result.Add(MoraleSeriousAction.InformalComplaint);
        if(c==MoraleClass.Unhappy)result.Add(MoraleSeriousAction.FormalComplaint);
        if(c==MoraleClass.VeryUnhappy)result.Add(MoraleSeriousAction.DemandResolution);
        if(c<=MoraleClass.VeryUnhappy)result.Add(MoraleSeriousAction.ReleaseRequest);
        if(c<=MoraleClass.Miserable&&facts.ContractPermitsNotice)result.Add(MoraleSeriousAction.Notice);
        if(c==MoraleClass.Furious&&consecutiveDays>=14&&facts.SeriousUnresolvedGrievance&&facts.FailedResolutionOrRefusedRelease)result.Add(MoraleSeriousAction.SitOut);
        return result.AsReadOnly();
    }
    public static decimal AdjustProbability(decimal basis,IReadOnlySet<int> ids,bool secure,bool confrontational,
        Func<IReadOnlyList<decimal>,decimal> combine)
    {
        var modifiers=new List<decimal>();
        foreach(int id in new[]{1,3,92})if(ids.Contains(id))modifiers.Add(-.50m);
        if(secure&&ids.Contains(95))modifiers.Add(-.25m);
        if(confrontational&&ids.Contains(449))modifiers.Add(.50m);
        decimal fraction=modifiers.Count==0?0m:modifiers.Count==1?modifiers[0]:combine(modifiers.AsReadOnly());
        return AttributeEffectRules.Probability(basis,fraction);
    }
    private static bool Draw(decimal chance,Func<decimal> roll)
    {
        if(chance is <0m or >1m)throw new ArgumentOutOfRangeException(nameof(chance));
        if(chance==0m)return false;
        decimal draw=roll();if(draw is <0m or >=1m)throw new ArgumentOutOfRangeException(nameof(roll));
        return draw<chance;
    }
    public static MoraleConsequenceEvaluation EvaluateWeekly(MoraleConsequenceState state,MoraleStreak streak,DateOnly date,
        int consecutiveDays,MoraleConsequenceFacts facts,bool enabled,IReadOnlySet<int> ids,
        Func<IReadOnlyList<MoraleSeriousAction>,MoraleSeriousAction?> select,
        Func<MoraleSeriousAction,decimal> unresolvedBase,Func<IReadOnlyList<decimal>,decimal> combine,Func<decimal> roll,Func<MoraleSeriousAction,bool> confrontational)
    {
        if(state.Key!=streak.Key||streak.LastObserved!=date||state.LastWeeklyEvaluation>date)throw new ArgumentException("Actual daily eligibility required.");
        if(!enabled||state.LastWeeklyEvaluation.HasValue&&date<state.LastWeeklyEvaluation.Value.AddDays(7))return new(state,null,false);
        var options=Eligible(streak.Classification,consecutiveDays,facts,enabled);
        var next=state with {LastWeeklyEvaluation=date};
        var action=options.Count==0?null:select(options);
        if(!action.HasValue)return new(next,null,true);
        if(!options.Contains(action.Value))throw new InvalidOperationException("Ineligible consequence.");
        bool bypass=consecutiveDays<MinimumDays(streak.Classification);
        decimal basis=bypass?unresolvedBase(action.Value):action.Value switch
        {MoraleSeriousAction.ReleaseRequest=>ReleaseChance(streak.Classification),MoraleSeriousAction.SitOut=>.15m,_=>unresolvedBase(action.Value)};
        decimal chance=AdjustProbability(basis,ids,facts.SecureEmployment,confrontational(action.Value),combine);
        return new(next,Draw(chance,roll)?action:null,true);
    }
    public static MoraleInterventionEvaluation EvaluateAI(MoraleConsequenceState state,MoraleClass classification,DateOnly date,bool enabled,
        string? immediateOrigin,bool mandatoryObligation,Func<decimal> roll)
    {
        if(state.LastOptionalIntervention>date)throw new ArgumentException("Invalid evaluation date.");
        // Mandatory obligations handled by owning systems, not gated by optional roll.
        if(mandatoryObligation)return new(state,true,false);
        if(!enabled)return new(state,false,false);
        if(immediateOrigin is not null&&string.IsNullOrWhiteSpace(immediateOrigin))throw new ArgumentException("Actual event identity required.");
        if(immediateOrigin is not null?state.ProcessedImmediateOrigins.Contains(immediateOrigin):
            state.LastOptionalIntervention.HasValue&&date<state.LastOptionalIntervention.Value.AddDays(7))return new(state,false,false);
        var next=immediateOrigin is null?state with {LastOptionalIntervention=date}:state with
            {ProcessedImmediateOrigins=state.ProcessedImmediateOrigins.Append(immediateOrigin).ToHashSet(StringComparer.Ordinal)};
        return new(next,Draw(InterventionChance(classification),roll),true);
    }
}
