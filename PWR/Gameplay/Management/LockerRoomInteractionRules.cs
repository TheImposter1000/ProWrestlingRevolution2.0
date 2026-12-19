using PWR.Gameplay.Attributes;
using PWR.Gameplay.Backstage;
using PWR.Gameplay.Incidents;
using PWR.Gameplay.Morale;
using PWR.Gameplay.Workers;

namespace PWR.Gameplay.Management;

// Context projections, not new incident codes. Only the final incident catalogue maps actual incidents here.
public enum PreventableConduct { PersonalDisagreement,ProfessionalDisagreement,BackstageArgument,BullyingOrIntimidation,
    PhysicalAltercation,DeliberateMisconduct,Unreliability,InjuryOrIllness,SubstanceAbuse,PersonalOrFamilyDifficulty,CreativeObjection,Other }
public enum InterventionConduct { HeatedDisagreement,PersonalArgument,ProfessionalDispute,Bullying,Intimidation,PhysicalAltercation,DisruptiveConduct }
public enum InterventionOutcome { Successful,PartiallySuccessful,Unsuccessful,Negative }
public enum CourtConduct { Etiquette,DisrespectOfVeterans,InconsiderateBehaviour,MinorPracticalJoke,ExcessiveBragging,MinorPersonalDisagreement,
    SeriousBullying,PhysicalAssault,Harassment,SeriousContractViolation,CriminalBehaviour,Other }
public enum CourtOutcome { Dismissed,VerbalWarning,Apology,HumorousPunishment,VoluntaryRefreshments,ReferralToManagement }
public sealed record JudgeTerms(decimal Suitability,decimal AppointmentModifier,decimal AttributeModifier);
public sealed record InformalInterventionResolution(InterventionOutcome Outcome,bool StopsEscalation,bool ContinuesOrdinaryResolution,
    bool MayWorsenConflict,bool ReferToFormalManagement);
public enum InformalManagementRoute { HeadOfTalentRelations,HeadBooker,ExistingEscalation }
public sealed record ManagementContact(int CompanyUID,int WorkerUID,bool Available,bool Conflicted);
public enum InformalMoraleReaction
{
    Support,Defended,SeriousDisputeResolved,Neutral,UnfairTreatment,Targeted,
    CourtLighthearted,CourtPositive,CourtDisliked,CourtUnfair,CourtTargeted,
    ProfessionalAdvice,Encouragement,SupportDuringDifficulty,IntegrationHelp,DefendedFromMistreatment,SeriousSupport,
    AppointmentRoutine,AppointmentAppreciated,AppointmentRequested,AppointmentStronglyDesired,AppointmentRecognition,
    VoluntaryResignation,AgreedRemoval,DisappointedRemoval,UnwantedRemoval,DeliberatelyUnfairRemoval,
    UnhappyLeaderConduct,UnhappyEnforcerIntervention,RepeatedPreferentialTreatment,SeriousAppointeeMistreatment
}

public static class LockerRoomInteractionRules
{
    // TODO(PWR-LR-06): Map catalogue conduct, actual availability/involvement and final incident probability pipeline.
    // TODO(PWR-LR-07): Intervention initiation, candidate choice, contextual success and four-outcome selection.
    // TODO(PWR-LR-08): Court frequency, judge selection weighting/modifier combination, outcome selection and presentation.
    // TODO(PWR-LR-09): Actual relationship formation, progression, mentorship opportunities, rare multiple mentors and skill growth.
    // TODO(PWR-LR-10): Actual concern reporting, cooperation context/frequency, management escalation and discipline authority.
    // TODO(PWR-LR-11): Shared morale/Behaviour/collective reaction selection, origin dedup and atomic resolution persistence.
    public static bool Prevents(LockerRoomPosition position,PreventableConduct conduct)
    {
        LockerRoomAppointmentRules.Capacity(position);
        if(!Enum.IsDefined(conduct))throw new ArgumentOutOfRangeException(nameof(conduct));
        return conduct switch
        {
            PreventableConduct.PersonalDisagreement or PreventableConduct.ProfessionalDisagreement=>position==LockerRoomPosition.Leader,
            PreventableConduct.BackstageArgument or PreventableConduct.BullyingOrIntimidation=>true,
            PreventableConduct.PhysicalAltercation or PreventableConduct.DeliberateMisconduct=>position==LockerRoomPosition.ChiefEnforcer,
            _=>false
        };
    }
    public static decimal PreventionReduction(LockerRoomPosition position,decimal effectiveness)=>
        (position switch {LockerRoomPosition.Leader=>new[]{0m,0m,0m,.05m,.10m,.15m,.20m},
            LockerRoomPosition.ChiefEnforcer=>new[]{0m,0m,0m,.10m,.15m,.20m,.25m},
            _=>throw new ArgumentOutOfRangeException(nameof(position))})[LockerRoomAppointmentRules.Band(effectiveness)];
    private static bool CanAct(LockerRoomRoleEffect role,IReadOnlySet<int> involved)=>role.Present&&role.Available&&!involved.Contains(role.WorkerUID);
    private static decimal Probability(decimal value)=>value is >=0m and <=1m?value:throw new ArgumentOutOfRangeException(nameof(value));
    public static decimal Prevent(int company,decimal existingAdjustedProbability,PreventableConduct conduct,
        IEnumerable<LockerRoomRoleEffect> effects,IReadOnlySet<int> involved)
    {
        Probability(existingAdjustedProbability);
        if(!Enum.IsDefined(conduct))throw new ArgumentOutOfRangeException(nameof(conduct));
        decimal strongest=LockerRoomAppointmentRules.CheckedEffects(company,effects)
            .Where(x=>CanAct(x,involved)&&Prevents(x.Position,conduct))
            .Select(x=>PreventionReduction(x.Position,x.Effectiveness)).DefaultIfEmpty(0m).Max();
        return existingAdjustedProbability*(1m-strongest);
    }
    public static LockerRoomPosition PrimaryRole(InterventionConduct conduct)=>conduct switch
    {
        InterventionConduct.HeatedDisagreement or InterventionConduct.PersonalArgument or InterventionConduct.ProfessionalDispute=>LockerRoomPosition.Leader,
        InterventionConduct.Bullying or InterventionConduct.Intimidation or InterventionConduct.PhysicalAltercation or
            InterventionConduct.DisruptiveConduct=>LockerRoomPosition.ChiefEnforcer,
        _=>throw new ArgumentOutOfRangeException(nameof(conduct))
    };
    // Selection of the intervening worker/attempt is owned by actual incident resolution. Once selected,
    // the strongest role in context is used once, not one roll per appointment.
    public static LockerRoomRoleEffect? InterventionRole(int company,int selectedWorker,InterventionConduct conduct,
        IEnumerable<LockerRoomRoleEffect> effects,IReadOnlySet<int> involved)
    {
        var primary=PrimaryRole(conduct);
        return LockerRoomAppointmentRules.CheckedEffects(company,effects)
            .Where(r=>r.WorkerUID==selectedWorker&&CanAct(r,involved))
            .OrderByDescending(r=>r.Position==primary).FirstOrDefault();
    }
    public static decimal ConditionalSuccess(LockerRoomRoleEffect role,InterventionConduct conduct,IncidentSignificance significance)
    {
        LockerRoomAppointmentRules.Capacity(role.Position);
        var basis=new[]{.20m,.30m,.40m,.55m,.70m,.85m,.95m}[LockerRoomAppointmentRules.Band(role.Effectiveness)];
        decimal scale=significance switch
        {
            IncidentSignificance.Insignificant or IncidentSignificance.Minor=>1m,
            IncidentSignificance.Moderate=>.90m,IncidentSignificance.Significant=>.80m,
            IncidentSignificance.Major=>.65m,IncidentSignificance.Exceptional=>.50m,IncidentSignificance.Phenomenal=>.25m,
            _=>throw new ArgumentOutOfRangeException(nameof(significance))
        };
        return basis*scale*(role.Position==PrimaryRole(conduct)?1m:.75m);
    }
    // No attempt to choose an outcome or erase misconduct already committed. The actual incident
    // resolver supplies whether formal discipline is required and the approved chosen outcome.
    public static InformalInterventionResolution Resolve(InterventionOutcome outcome,bool formalDisciplineRequired)=>outcome switch
    {
        InterventionOutcome.Successful=>new(outcome,true,false,false,formalDisciplineRequired),
        InterventionOutcome.PartiallySuccessful=>new(outcome,true,false,false,formalDisciplineRequired),
        InterventionOutcome.Unsuccessful=>new(outcome,false,true,false,formalDisciplineRequired),
        InterventionOutcome.Negative=>new(outcome,false,true,true,formalDisciplineRequired),
        _=>throw new ArgumentOutOfRangeException(nameof(outcome))
    };
    public static bool CourtEligible(CourtConduct conduct,IncidentSignificance severity)
    {
        if(!Enum.IsDefined(conduct)||!Enum.IsDefined(severity))throw new ArgumentOutOfRangeException();
        return (int)severity<=(int)IncidentSignificance.Moderate&&conduct is (CourtConduct.Etiquette or CourtConduct.DisrespectOfVeterans
            or CourtConduct.InconsiderateBehaviour or CourtConduct.MinorPracticalJoke or CourtConduct.ExcessiveBragging or CourtConduct.MinorPersonalDisagreement);
    }
    // Resolved underlying judge eligibility is supplied; informal appointment is not mandatory.
    public static JudgeTerms? Judge(int company,LockerRoomWorker worker,bool underlyingEligible,decimal backstageRelationshipScore,
        LockerRoomAppointments appointments,IReadOnlySet<int> involved)
    {
        appointments=LockerRoomAppointmentRules.Validate(appointments);
        if(appointments.CompanyUID!=company||worker.CompanyUID!=company||worker.WorkerUID<=0)
            throw new ArgumentException("Use the actual company and worker.");
        if(!underlyingEligible||!worker.Alive||worker.PermanentlyDeparted||!worker.Present||
            !worker.Available||involved.Contains(worker.WorkerUID))return null;
        decimal s=.40m*BackstageInfluenceRules.Score(worker.Respect)+.30m*BackstageInfluenceRules.Score(worker.Toughness)+
            .20m*BackstageInfluenceRules.Score(worker.Reputation)+.10m*BackstageInfluenceRules.Score(backstageRelationshipScore);
        var roles=appointments.Slots.Where(x=>x.WorkerUID==worker.WorkerUID&&
            LockerRoomAppointmentRules.RetainsQualification(company,x.Position,worker)).Select(x=>x.Position).ToArray();
        decimal mod=roles.Contains(LockerRoomPosition.ChiefEnforcer)?.50m:roles.Contains(LockerRoomPosition.Leader)?.25m:0m;
        // Do not combine these distinct effects without the approved shared selection policy.
        return new(s,mod,worker.Attributes.Contains(72)?.50m:0m);
    }
    public static bool CourtRefersToManagement(CourtOutcome outcome)=>Enum.IsDefined(outcome)?
        outcome==CourtOutcome.ReferralToManagement:throw new ArgumentOutOfRangeException(nameof(outcome));
    public static bool MentorshipEligible(int company,LockerRoomWorker mentor,LockerRoomWorker protege,
        bool seriouslyHostile,bool alreadyMentoringPair,bool existingMentor,bool approvedRareMultipleMentors)
    {
        if(mentor.CompanyUID!=company||protege.CompanyUID!=company||company<=0||mentor.WorkerUID<=0||protege.WorkerUID<=0)
            throw new ArgumentException("Use the actual company and workers.");
        return mentor.WorkerUID!=protege.WorkerUID&&mentor.Contracted&&protege.Contracted&&mentor.Alive&&protege.Alive&&
            !mentor.PermanentlyDeparted&&!protege.PermanentlyDeparted&&mentor.Present&&protege.Present&&mentor.Available&&protege.Available&&
            mentor.Age>protege.Age&&mentor.Respect>protege.Respect&&!seriouslyHostile&&!alreadyMentoringPair&&
            (!existingMentor||approvedRareMultipleMentors);
    }
    public static decimal MentorshipModifier(int company,int mentorUID,IEnumerable<LockerRoomRoleEffect> effects)=>
        LockerRoomAppointmentRules.CheckedEffects(company,effects).Where(r=>r.WorkerUID==mentorUID&&r.Present&&r.Available)
        .Select(r=>(r.Position==LockerRoomPosition.Leader?new[]{0m,0m,0m,.10m,.25m,.50m,.75m}:
            new[]{0m,0m,0m,.05m,.10m,.15m,.25m})[LockerRoomAppointmentRules.Band(r.Effectiveness)]).DefaultIfEmpty(0m).Max();
    // Relative standalone stage; caller handles final probability clamping and other attribute effects.
    public static decimal MentorshipProbability(decimal eligibleBase,decimal roleModifier)
    {
        Probability(eligibleBase);
        if(roleModifier is <0m or >.75m)throw new ArgumentOutOfRangeException(nameof(roleModifier));
        return eligibleBase*(1m+roleModifier);
    }
    public static InformalManagementRoute ReportTo(int company,ManagementContact? relations,ManagementContact? booker)
    {
        if(company<=0||new[]{relations,booker}.Any(c=>c is not null&&(c.CompanyUID!=company||c.WorkerUID<=0)))
            throw new ArgumentException("Use the actual company management contacts.");
        return relations is {Available:true,Conflicted:false}?InformalManagementRoute.HeadOfTalentRelations:
            booker is {Available:true,Conflicted:false}?InformalManagementRoute.HeadBooker:InformalManagementRoute.ExistingEscalation;
    }
    // Existing professional codes (021). The caller selects actual relationship context.
    public static decimal CooperationModifier(int professionalCode)=>professionalCode switch
    {
        0=>0m,1=>.15m,2=>.25m,3=>.35m,4=>.50m,5=>0m,6=>-.10m,7=>-.25m,8=>-.50m,9=>-.75m,
        _=>throw new ArgumentOutOfRangeException(nameof(professionalCode))
    };
    public static decimal DiscretionaryCooperation(decimal eligibleBase,int professionalCode)=>
        Probability(eligibleBase)*(1m+CooperationModifier(professionalCode));
    public static MoralePotential Morale(InformalMoraleReaction reaction)=>MoraleSourceRules.Standard(reaction switch
    {
        InformalMoraleReaction.Neutral or InformalMoraleReaction.AppointmentRoutine or InformalMoraleReaction.VoluntaryResignation
            or InformalMoraleReaction.AgreedRemoval=>0m,
        InformalMoraleReaction.Support or InformalMoraleReaction.CourtPositive or InformalMoraleReaction.ProfessionalAdvice
            or InformalMoraleReaction.Encouragement or InformalMoraleReaction.AppointmentAppreciated=>2m,
        InformalMoraleReaction.Defended or InformalMoraleReaction.CourtLighthearted or InformalMoraleReaction.SupportDuringDifficulty
            or InformalMoraleReaction.IntegrationHelp or InformalMoraleReaction.DefendedFromMistreatment or InformalMoraleReaction.AppointmentRequested=>5m,
        InformalMoraleReaction.SeriousDisputeResolved or InformalMoraleReaction.SeriousSupport or InformalMoraleReaction.AppointmentStronglyDesired=>10m,
        InformalMoraleReaction.AppointmentRecognition=>20m,
        InformalMoraleReaction.CourtDisliked=>-2m,
        InformalMoraleReaction.UnfairTreatment or InformalMoraleReaction.CourtUnfair or InformalMoraleReaction.DisappointedRemoval
            or InformalMoraleReaction.UnhappyLeaderConduct or InformalMoraleReaction.UnhappyEnforcerIntervention=>-5m,
        InformalMoraleReaction.Targeted or InformalMoraleReaction.CourtTargeted or InformalMoraleReaction.UnwantedRemoval
            or InformalMoraleReaction.RepeatedPreferentialTreatment=>-10m,
        InformalMoraleReaction.DeliberatelyUnfairRemoval or InformalMoraleReaction.SeriousAppointeeMistreatment=>-20m,
        _=>throw new ArgumentOutOfRangeException(nameof(reaction))
    });
    // Pass origin from the actual shared event, not a role-specific id. 026 applies Attribute modifiers,
    // durations, decay and dedup per worker/company; no separate morale state or starting appointment event.
    public static MoraleEvent? MoraleEvent(string origin,string circumstance,string description,InformalMoraleReaction actualReaction,
        DateOnly date,bool completed,bool eligible,bool startingAppointment,bool interpersonal,
        AttributeMoraleReason reason=AttributeMoraleReason.Ordinary)
    {
        var value=Morale(actualReaction);
        if(startingAppointment||!completed||!eligible||value.Influence==0m)return null;
        if(string.IsNullOrWhiteSpace(origin)||string.IsNullOrWhiteSpace(circumstance)||string.IsNullOrWhiteSpace(description))
            throw new ArgumentException("Actual event identity and description required.");
        bool unwanted=actualReaction is InformalMoraleReaction.UnwantedRemoval or InformalMoraleReaction.DeliberatelyUnfairRemoval;
        IReadOnlySet<AttributeMoraleReason>? reasons=unwanted?new HashSet<AttributeMoraleReason>{AttributeMoraleReason.UnwantedAuthorityRemoval}:null;
        return MoraleEventAdapters.Candidate(origin,circumstance,description,value,date,true,true,reason,interpersonal,additionalReasons:reasons);
    }
    // Only completed actual disciplinary/behaviour reactions use the shared global Behaviour evaluator.
    // The owning incident service supplies a durable checkpoint and commits the result atomically.
    public static BehaviourReactionResult? Behaviour(WorkerBehaviour current,DisciplinaryContext context,bool completed,
        bool actualBehaviourConcern,bool alreadyProcessed,BehaviourReaction? actualReaction,
        Func<WorkerBehaviour,BehaviourReaction,decimal> overall,Func<WorkerBehaviour,BehaviourReaction,int> bestBehaviour)
    {
        if(!completed||!actualBehaviourConcern||alreadyProcessed||!actualReaction.HasValue)return null;
        if(context.CompanyUID<=0||context.IncidentUID<=0)throw new ArgumentException("Actual disciplinary event required.");
        return WorkerBehaviourRules.React(current,context,(_,_)=>actualReaction.Value,overall,bestBehaviour);
    }
    public static OtherFactorChange Collective(OtherFactorState state,string origin,DateOnly date,bool completed,
        CollectiveDisciplineReaction actualReaction,string description)=>completed?
        BackstageFactorRules.RecordDiscipline(state,origin,date,actualReaction,description):new(state,false);
}
