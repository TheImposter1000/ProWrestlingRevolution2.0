using PWR.Gameplay.Backstage;
using PWR.Gameplay.ChildCompanies;

namespace PWR.Gameplay.Management;

public static class MoraleOfficerAiRules
{
    // TODO(PWR-OFF-10): Actual need/affordability, candidate observable knowledge, shared multi-modifier policy, acceptance,
    // emergency consideration, resignation/removal, requests, monthly/quarterly checkpoints and initial date anchors.
    public static decimal BaseProbability(CompanySize size)=>size switch
    {
        CompanySize.Local=>.10m,CompanySize.Territorial=>.20m,CompanySize.Regional=>.35m,CompanySize.National=>.50m,
        CompanySize.Continental=>.65m,CompanySize.International=>.80m,CompanySize.Global=>.90m,
        _=>throw new ArgumentOutOfRangeException(nameof(size))
    };
    public static decimal AtmosphereModifier(AtmosphereClassification classification)=>classification==AtmosphereClassification.Exceptional?
        -.40m:SeniorStaffAiRules.StoogeAtmosphereModifier(classification);
    public static IReadOnlyList<decimal> ManagementModifiers(IReadOnlySet<int> decisionMakerAttributes)
    {
        var terms=new (int UID,decimal Modifier)[]{(99,-.25m),(102,.50m),(103,-.15m),(104,.15m),(108,.50m)};
        return Array.AsReadOnly(terms.Where(t=>decisionMakerAttributes.Contains(t.UID)).Select(t=>t.Modifier).ToArray());
    }
    public static decimal? MonthlyAssessment(MoraleOfficerAppointment state,CompanySize size,AtmosphereClassification atmosphere,bool alreadyProcessed,
        bool actualNeedConsidered,IReadOnlySet<int> decisionMakerAttributes,Func<decimal,IReadOnlyList<decimal>,decimal>? combine=null)
    {
        MoraleOfficerRules.Validate(state);
        decimal basis=BaseProbability(size);
        if(state.WorkerUID.HasValue||alreadyProcessed||!actualNeedConsidered)return null;
        var modifiers=ManagementModifiers(decisionMakerAttributes).Append(AtmosphereModifier(atmosphere)).Where(m=>m!=0m).ToArray();
        decimal adjusted=modifiers.Length switch
        {
            0=>basis,1=>basis*(1m+modifiers[0]),
            _=>combine is null?throw new InvalidOperationException("Shared AI modifier composition unresolved."):combine(basis,Array.AsReadOnly(modifiers))
        };
        return Math.Clamp(adjusted,0m,1m);
    }
    public static SeniorStaffCandidatePreference CandidatePreference(decimal effectiveness)=>SeniorStaffAiRules.CandidatePreference(effectiveness);
    public static LockerRoomReviewPreference ReviewPreference(decimal effectiveness)=>LockerRoomAiRules.ReviewPreference(effectiveness);
    public static bool? ReviewDue(DateOnly? lastActualReview,DateOnly currentDate)=>LockerRoomAiRules.ReviewDue(lastActualReview,currentDate);
    public static bool? OrdinaryReplacement(MoraleOfficerAppointment incumbent,DateOnly gameDate,decimal incumbentEffectiveness,
        decimal candidateEffectiveness,bool eligible,bool affordable,bool accepted)
    {
        MoraleOfficerRules.Validate(incumbent);
        if(!incumbent.WorkerUID.HasValue)throw new ArgumentException("Actual incumbent required.");
        return LockerRoomAiRules.OrdinaryReplacement(incumbent.Started,gameDate,incumbentEffectiveness,candidateEffectiveness,eligible,affordable,accepted);
    }
}
