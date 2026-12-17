using PWR.Gameplay.Attributes;

namespace PWR.Gameplay.Relationships;

// Conditional descriptors only. Caller supplies the factual context and authorized shared calculation.
// Never disclose these UIDs or fractions through a player/AI relationship projection.
public enum RelationshipAttributeContext
{
    Reconciliation,DefendingFriend,DeliberateBetrayal,UnnecessaryConflict,FriendshipFormation,Infidelity,Separation,Dating,
    PositiveRomanticProgression,EngagementOrMarriage,QualifyingRomanticDispute,Mentoring,SharingKnowledge,LearningOpportunity,
    ProtectingProtege,PositiveProfessionalProgression,DiscretionaryPersonalBookingObjection,MediationSuccess,OrdinaryDisagreement,
    InitiatingBackstageArgument,VoluntaryIntervention,EscalationSeverity,GossipDisclosure,SpreadingGossip,
    SusceptibilityToManipulation,PersonalAdvantage,DeliberateAllyBetrayal,ManipulationBackfire,DefendingMistreatedColleague,
    ReconciliationAmidUnresolvedSeriousMisconduct,PracticalJoke,JoiningExistingPhysicalAltercation
}
public sealed record RelationshipAttributeEffect(int UID,RelationshipAttributeContext Context,decimal Fraction,bool HookNeedsVerification=false);
public static class RelationshipAttributeRules
{
    // TODO(PWR-WR-12): Verify full original Stage 15 list, broad mentoring/escalation/progression hooks and shared stacking policy.
    // Existing 022 owns caps, compatibility and separate Morale/skill/etc. effects.
    public static IReadOnlyList<RelationshipAttributeEffect> Effects {get;}=Array.AsReadOnly(new RelationshipAttributeEffect[]
    {
        new(44,RelationshipAttributeContext.Reconciliation,-.50m),new(68,RelationshipAttributeContext.Reconciliation,.50m),
        new(133,RelationshipAttributeContext.DefendingFriend,.50m),new(133,RelationshipAttributeContext.DeliberateBetrayal,-.50m),
        new(138,RelationshipAttributeContext.UnnecessaryConflict,-.25m),new(484,RelationshipAttributeContext.FriendshipFormation,.50m),
        new(37,RelationshipAttributeContext.Infidelity,-.90m),new(37,RelationshipAttributeContext.Separation,-.50m),
        new(38,RelationshipAttributeContext.Dating,.50m),new(38,RelationshipAttributeContext.Separation,.50m),
        new(38,RelationshipAttributeContext.Infidelity,.75m),new(39,RelationshipAttributeContext.Infidelity,1m),
        new(40,RelationshipAttributeContext.PositiveRomanticProgression,.50m,true),
        new(41,RelationshipAttributeContext.EngagementOrMarriage,-.50m),new(41,RelationshipAttributeContext.Separation,.50m),
        new(42,RelationshipAttributeContext.QualifyingRomanticDispute,.50m),
        new(52,RelationshipAttributeContext.Mentoring,.50m,true),new(58,RelationshipAttributeContext.SharingKnowledge,.75m,true),
        new(60,RelationshipAttributeContext.LearningOpportunity,.50m,true),new(61,RelationshipAttributeContext.ProtectingProtege,.75m,true),
        new(62,RelationshipAttributeContext.SharingKnowledge,-.75m,true),
        new(48,RelationshipAttributeContext.PositiveProfessionalProgression,.50m,true),
        new(132,RelationshipAttributeContext.DiscretionaryPersonalBookingObjection,-.50m),
        new(25,RelationshipAttributeContext.MediationSuccess,.25m,true),
        new(76,RelationshipAttributeContext.OrdinaryDisagreement,-.50m),new(78,RelationshipAttributeContext.InitiatingBackstageArgument,.50m),
        new(79,RelationshipAttributeContext.VoluntaryIntervention,.50m),new(80,RelationshipAttributeContext.EscalationSeverity,.50m,true),
        new(43,RelationshipAttributeContext.GossipDisclosure,-.75m),new(74,RelationshipAttributeContext.SpreadingGossip,.75m),
        new(134,RelationshipAttributeContext.SusceptibilityToManipulation,.50m),new(135,RelationshipAttributeContext.SusceptibilityToManipulation,-.50m),
        new(136,RelationshipAttributeContext.PersonalAdvantage,.50m),new(137,RelationshipAttributeContext.DeliberateAllyBetrayal,1m),
        new(477,RelationshipAttributeContext.ManipulationBackfire,.75m),new(34,RelationshipAttributeContext.DefendingMistreatedColleague,.50m),
        new(36,RelationshipAttributeContext.ReconciliationAmidUnresolvedSeriousMisconduct,-.50m),
        new(70,RelationshipAttributeContext.PracticalJoke,.75m),new(71,RelationshipAttributeContext.JoiningExistingPhysicalAltercation,.50m)
    });
    public static IReadOnlyList<RelationshipAttributeEffect> Applicable(IReadOnlySet<int> assigned,RelationshipAttributeContext context,
        bool qualifiedContext,IReadOnlySet<int> alreadyApplied)
    {
        if(!Enum.IsDefined(context))throw new ArgumentOutOfRangeException(nameof(context));
        return qualifiedContext?Effects.Where(e=>e.Context==context&&assigned.Contains(e.UID)&&!alreadyApplied.Contains(e.UID)).ToArray():
            Array.Empty<RelationshipAttributeEffect>();
    }
    public static decimal EventProbability(decimal basis,IReadOnlySet<int> assigned,RelationshipAttributeContext context,
        bool eligible,bool qualifiedContext,IReadOnlySet<int> alreadyApplied,Func<IReadOnlyList<RelationshipAttributeEffect>,decimal>? approvedCombination=null)
    {
        if(basis is <0m or >1m)throw new ArgumentOutOfRangeException(nameof(basis));
        if(!eligible)return 0m;
        var effects=Applicable(assigned,context,qualifiedContext,alreadyApplied);
        if(effects.Any(e=>e.HookNeedsVerification))throw new InvalidOperationException("Use the verified owning calculation, not an assumed probability hook.");
        decimal fraction=effects.Count switch {0=>0m,1=>effects[0].Fraction,_=>approvedCombination?.Invoke(effects)??
            throw new InvalidOperationException("Shared modifier combination requires approved policy.")};
        return AttributeEffectRules.Probability(basis,fraction);
    }
}
