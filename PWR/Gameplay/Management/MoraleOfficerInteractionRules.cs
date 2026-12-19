using PWR.Gameplay.Attributes;
using PWR.Gameplay.Backstage;
using PWR.Gameplay.Morale;

namespace PWR.Gameplay.Management;

public enum OfficerSupportPriority { VeryHigh,High,Moderate,Normal,Low }
public enum OfficerConcern { MinorIsolation,OrdinaryDissatisfaction,PersistentSeriousGrievance,ContractualComplaint,Bullying,Harassment,SeriousMisconduct,DisciplinaryDispute }
public enum OfficerReferral { None,HeadOfTalentRelations,HeadBooker,DirectFormalResponsibility }
public sealed record OfficerReferralResult(OfficerReferral Route,int? RecipientUID);
public enum OfficerMoraleReaction { None,Encouragement,IncludedInActivity,SettlingIn,AchievementRecognition,DifficultPeriodSupport,
    OvercomingIsolation,SeriousPersonalDifficulty,UnwantedEncouragement,ExcludedFromActivity,PreferentialTreatment,DismissedConcerns,
    PublicEmbarrassment,DeliberateMistreatment,ManagementRecognition,MeaningfulRecommendationAccepted,ManagementSupport,
    RecommendationRejected,RepeatedDismissal,DeliberatelyUndermined }

public static class MoraleOfficerInteractionRules
{
    // TODO(PWR-OFF-07): Owning Backstage Incidents base/combination/eligibility, participant selection and actual interactions.
    // TODO(PWR-OFF-08): Authoritative recent developmental promotion and post-return applicability windows.
    // TODO(PWR-OFF-09): Actual recipient reactions through 026, relationships/progression, mandatory formal referrals and canonical origins.
    // No independent passive morale or progression, autonomous expenditure or authority.
    public static decimal PositiveInteractionModifier(decimal effectiveness)=>new[]{-.20m,-.10m,0m,.10m,.20m,.35m,.50m}[LockerRoomAppointmentRules.Band(effectiveness)];
    public static decimal PositiveInteractionStage(decimal eligibleBase,int company,int participantUID,MoraleOfficerEffect? officer,bool actualEligiblePair)
    {
        if(eligibleBase is <0m or >1m||participantUID<=0)throw new ArgumentException("Eligible probability and participant required.");
        MoraleOfficerRules.CheckEffect(company,officer);
        return actualEligiblePair&&officer is not null&&officer.WorkerUID!=participantUID&&officer.Present&&officer.Available?
            eligibleBase*(1m+PositiveInteractionModifier(officer.Effectiveness)):eligibleBase;
    }
    // Actual owning-system promotion/post-return windows supplied as booleans. Days absent must meet the approved 90-day condition.
    public static decimal ParticipantModifier(DateOnly today,DateOnly signed,decimal companyMorale,bool noPositiveRelationships,
        bool recentlyPromoted,bool applicablePostReturnWindow,int absenceDays)
    {
        if(signed>today||absenceDays<0)throw new ArgumentException("Actual dates and absence history required.");
        BackstageInfluenceRules.Score(companyMorale);
        int days=today.DayNumber-signed.DayNumber;
        if(days<=30||companyMorale<41m)return .50m;
        return days<=90||recentlyPromoted||(applicablePostReturnWindow&&absenceDays>=90)||noPositiveRelationships ? .25m : 0m;
    }
    public static OfficerSupportPriority Priority(decimal companyMorale)=>WorkerMoraleRules.Classify(companyMorale) switch
    {
        MoraleClass.Furious or MoraleClass.Miserable=>OfficerSupportPriority.VeryHigh,
        MoraleClass.VeryUnhappy or MoraleClass.Unhappy=>OfficerSupportPriority.High,
        MoraleClass.Discontent=>OfficerSupportPriority.Moderate,
        MoraleClass.Neutral or MoraleClass.Content=>OfficerSupportPriority.Normal,
        _=>OfficerSupportPriority.Low
    };
    public static OfficerReferralResult Referral(MoraleOfficerAppointment state,OfficerConcern concern,int? talentRelationsUID,int headBookerUID)
    {
        state=MoraleOfficerRules.Validate(state);
        if(!Enum.IsDefined(concern)||talentRelationsUID is <=0||headBookerUID<=0)throw new ArgumentException("Actual concern and management identity required.");
        if(!state.WorkerUID.HasValue||concern is OfficerConcern.MinorIsolation or OfficerConcern.OrdinaryDissatisfaction)return new(OfficerReferral.None,null);
        int recipient=talentRelationsUID??headBookerUID;
        return recipient==state.WorkerUID?new(OfficerReferral.DirectFormalResponsibility,null):
            new(talentRelationsUID.HasValue?OfficerReferral.HeadOfTalentRelations:OfficerReferral.HeadBooker,recipient);
    }
    // Null = no discretionary roll (mandatory reporting or same individual); never block the mandatory referral.
    public static decimal? DiscretionaryCooperation(int officerUID,int otherUID,decimal eligibleBase,int professionalCode,bool mandatory)
    {
        if(officerUID<=0||otherUID<=0||eligibleBase is <0m or >1m)throw new ArgumentException("Actual individuals and probability required.");
        return mandatory||officerUID==otherUID?null:LockerRoomInteractionRules.DiscretionaryCooperation(eligibleBase,professionalCode);
    }
    public static MoralePotential Morale(OfficerMoraleReaction reaction)=>MoraleSourceRules.Standard(reaction switch
    {
        OfficerMoraleReaction.None=>0m,
        OfficerMoraleReaction.Encouragement or OfficerMoraleReaction.IncludedInActivity or OfficerMoraleReaction.ManagementRecognition=>2m,
        OfficerMoraleReaction.SettlingIn or OfficerMoraleReaction.AchievementRecognition or OfficerMoraleReaction.DifficultPeriodSupport or
            OfficerMoraleReaction.MeaningfulRecommendationAccepted or OfficerMoraleReaction.ManagementSupport=>5m,
        OfficerMoraleReaction.OvercomingIsolation or OfficerMoraleReaction.SeriousPersonalDifficulty=>10m,
        OfficerMoraleReaction.UnwantedEncouragement or OfficerMoraleReaction.RecommendationRejected=>-2m,
        OfficerMoraleReaction.ExcludedFromActivity or OfficerMoraleReaction.PreferentialTreatment or OfficerMoraleReaction.DismissedConcerns or
            OfficerMoraleReaction.RepeatedDismissal=>-5m,
        OfficerMoraleReaction.PublicEmbarrassment or OfficerMoraleReaction.DeliberatelyUndermined=>-10m,
        OfficerMoraleReaction.DeliberateMistreatment=>-20m,
        _=>throw new ArgumentOutOfRangeException(nameof(reaction))
    });
    public static MoraleEvent? MoraleEvent(string origin,string circumstance,string description,OfficerMoraleReaction actualReaction,
        DateOnly date,bool completed,bool applicableRecipient,bool interpersonal,AttributeMoraleReason reason=AttributeMoraleReason.Ordinary)
    {
        var value=Morale(actualReaction);
        if(!completed||!applicableRecipient||value.Influence==0m)return null;
        if(string.IsNullOrWhiteSpace(origin)||string.IsNullOrWhiteSpace(circumstance)||string.IsNullOrWhiteSpace(description))
            throw new ArgumentException("Actual event identity and factual description required.");
        return MoraleEventAdapters.Candidate(origin,circumstance,description,value,date,true,true,reason,interpersonal);
    }
    public static MoraleEvent? AppointmentReaction(string origin,string circumstance,string description,InformalMoraleReaction actualReaction,
        DateOnly date,bool completed,bool applicableRecipient,bool startingAppointment,bool interpersonal)=>
        SeniorStaffIncidentRules.AppointmentReaction(origin,circumstance,description,actualReaction,date,completed,applicableRecipient,startingAppointment,interpersonal);
    public static MoraleEvent? ExclusionReaction(string origin,string circumstance,string description,SeniorStaffMoraleReaction actualReaction,
        DateOnly date,bool completed,bool actualInterestedRecipient,bool startingAppointment,bool aware)
    {
        if(actualReaction is not (SeniorStaffMoraleReaction.ExclusionDisappointed or SeniorStaffMoraleReaction.ExclusionRequested or
            SeniorStaffMoraleReaction.ExclusionRival or SeniorStaffMoraleReaction.ExclusionDeliberate))
            throw new ArgumentException("Actual appointment exclusion reaction required.");
        return startingAppointment?null:SeniorStaffIncidentRules.MoraleEvent(origin,circumstance,description,actualReaction,date,
            completed,actualInterestedRecipient,aware,true);
    }
}
