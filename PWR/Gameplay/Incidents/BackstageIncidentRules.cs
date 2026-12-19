using PWR.Gameplay.Attributes;
using PWR.Gameplay.Backstage;
using PWR.Gameplay.Management;
using PWR.Gameplay.Workers;

namespace PWR.Gameplay.Incidents;

// Semantic domain values, never physical MDB codes. Specialist events retain their original owner.
public enum IncidentOutcome { Positive,Neutral,Negative }
public enum IncidentMode { Active,Passive }
public enum IncidentStatus { Pending,InProgress,Resolved,Unresolved,Dismissed }
public enum IncidentOpportunityKind { BeforeShow,DuringShow,AfterShow,CompanyMeeting,Training,SocialActivity,SharedTravel,OutsideWork,NoInteraction }
public enum IncidentParticipantRole { Initiator,Recipient,Witness,InterveningWorker }
public enum OrganicIncidentCategory { PositiveSocial,PositiveProfessional,NegativePersonal,NegativeProfessional,RuleViolation,Reliability,SeriousMisconduct,PhysicalAltercation }
public enum BackstageIncidentType
{
    SocialBonding,WelcomingNewWorker,PersonalSupport,PracticalJoke,ResolvingDisagreement,Generosity,
    ProfessionalAdvice,Mentoring,ProfessionalRecognition,ProfessionalAssistance,DefendingColleague,SuccessfulCollaboration,
    MinorDisagreement,VerbalArgument,PersonalInsult,OffensivePracticalJoke,Gossip,Bullying,Betrayal,PhysicalAltercation,
    ProfessionalDisagreement,RefusalToCooperate,ProfessionalDisrespect,UnderminingColleague,AbuseOfAuthority,ProfessionalSabotage,DeliberateEndangerment,
    DrugViolation,AlcoholViolation,SmokingViolation,LateArrival,UnauthorizedDeparture,DressCodeViolation,UnauthorizedGuest,
    FailureToAttend,UnprofessionalConduct,DisruptiveBehaviour,Insubordination,Theft,PropertyDamage,
    SpecialistSource
}
public enum InitiatorResponse { Continuation,Escalation,Withdrawal,Remorse,Apology,Defensiveness }
public enum RecipientResponse { Appreciation,Acceptance,Indifference,Objection,Retaliation,Withdrawal,Reporting }
public enum WitnessResponse { Support,Disapprove,RemainNeutral,Intervene,Report,SpreadInformation }
public enum IncidentReaction { StrongApproval,MildApproval,Neutral,MildDisapproval,StrongDisapproval }
public enum EscalationStage { MinorDisagreement,VerbalArgument,SeriousConfrontation,PhysicalAltercation }
public enum CollectiveImpact { Neutral,Minor,Moderate,Major }
public sealed record IncidentParticipant(int WorkerUID,IncidentParticipantRole Role,bool Eligible,bool Present);
public sealed record IncidentOpportunity(string Origin,DateOnly Date,int? CompanyUID,IncidentOpportunityKind Context,
    BackstageIncidentType Type,OrganicIncidentCategory Category,IReadOnlyList<IncidentParticipant> Participants,
    bool ActualOpportunity,bool EligibleConduct,bool ProtectedCircumstance,bool ConfirmedSource,
    bool ActualRequiredAttendanceFailure=false);
public sealed record IncidentProbabilityInput(AtmosphereClassification? Atmosphere,decimal IndividualAttributeFraction,
    WorkerBehaviour? Initiator,BehaviourIncidentCategory BehaviourContext,BackstagePolicies? Policies,
    PreventableConduct PreventionContext,IReadOnlyList<LockerRoomRoleEffect> Officials,
    IReadOnlyList<decimal> DistinctApprovedRelativeEffects);
public sealed record IncidentGenerationResult(bool Occurred,decimal? Probability,bool ConfirmedSource);
public sealed record IncidentGenerationReceipt(IncidentOpportunity Opportunity,IncidentGenerationResult Result);
public sealed record IncidentGenerationState(IReadOnlyList<IncidentGenerationReceipt> Receipts);
public sealed record IncidentGenerationChange(IncidentGenerationState State,IncidentGenerationResult Result,bool Applied);
public sealed record IncidentRecord(string Origin,DateOnly Date,int? CompanyUID,BackstageIncidentType Type,
    IReadOnlyList<IncidentParticipant> Participants,IncidentSignificance Significance,IncidentOutcome Outcome,
    IncidentMode Mode,IncidentStatus Status);
public sealed record IncidentLifecycleReceipt(string TransitionOrigin,IncidentRecord Record);
public sealed record IncidentLifecycleState(IReadOnlyList<IncidentLifecycleReceipt> History);
public sealed record IncidentLifecycleChange(IncidentLifecycleState State,IncidentRecord Record,bool Applied);
public sealed record IndividualCollectiveReaction(int WorkerUID,bool Relevant,bool Aware,IncidentReaction Reaction);
public sealed record InterventionDistribution(decimal Successful,decimal PartiallySuccessful,decimal Unsuccessful,decimal Negative);

public static class BackstageIncidentRules
{
    // TODO(PWR-BI-01): Actual opportunity scheduling, specialist event identity, category/participant selection weights and source mappings.
    // TODO(PWR-BI-02): Saturated intermediate probability order and overlapping individual/context effects; no duplicate global relationship factor.
    // TODO(PWR-BI-03): Individual reactions, contextual escalation, intervention initiation and actual impact breadth.
    // TODO(PWR-BI-08): Durable origin, scope, incident lifecycle and atomic cross-owner effects; no physical schema assumed.
    // TODO(PWR-BI-09): Simulation, known-only AI/reporting and existing UI integration.
    private static decimal Chance(decimal value)=>value is >=0m and <=1m?value:throw new ArgumentOutOfRangeException(nameof(value));
    private static decimal Sample(decimal value)=>value is >=0m and <1m?value:throw new ArgumentOutOfRangeException(nameof(value));
    public static decimal BaseProbability(OrganicIncidentCategory category)=>category switch
    {
        OrganicIncidentCategory.PositiveSocial or OrganicIncidentCategory.PositiveProfessional=>.15m,
        OrganicIncidentCategory.NegativePersonal or OrganicIncidentCategory.NegativeProfessional=>.05m,
        OrganicIncidentCategory.RuleViolation or OrganicIncidentCategory.Reliability=>.03m,
        OrganicIncidentCategory.SeriousMisconduct=>.01m,OrganicIncidentCategory.PhysicalAltercation=>.0025m,
        _=>throw new ArgumentOutOfRangeException(nameof(category))
    };
    public static AttributeIncident AttributeContext(OrganicIncidentCategory category)=>category switch
    {
        OrganicIncidentCategory.PositiveSocial or OrganicIncidentCategory.PositiveProfessional=>AttributeIncident.PositiveInteraction,
        OrganicIncidentCategory.PhysicalAltercation=>AttributeIncident.PhysicalAltercation,
        OrganicIncidentCategory.Reliability=>AttributeIncident.Unreliability,
        OrganicIncidentCategory.NegativePersonal or OrganicIncidentCategory.NegativeProfessional or
            OrganicIncidentCategory.RuleViolation or OrganicIncidentCategory.SeriousMisconduct=>AttributeIncident.NegativeInteraction,
        _=>throw new ArgumentOutOfRangeException(nameof(category))
    };
    public static PolicyIncidentCategory PolicyContext(BackstageIncidentType type)=>type switch
    {
        BackstageIncidentType.DrugViolation=>PolicyIncidentCategory.Drugs,
        BackstageIncidentType.AlcoholViolation=>PolicyIncidentCategory.Alcohol,
        BackstageIncidentType.SmokingViolation=>PolicyIncidentCategory.Smoking,
        BackstageIncidentType.LateArrival=>PolicyIncidentCategory.LatenessOrPreparation,
        BackstageIncidentType.UnauthorizedDeparture=>PolicyIncidentCategory.UnauthorizedEarlyDeparture,
        BackstageIncidentType.DressCodeViolation=>PolicyIncidentCategory.DressCode,
        BackstageIncidentType.UnauthorizedGuest=>PolicyIncidentCategory.UnauthorizedOutsiders,
        _ when Enum.IsDefined(type)=>PolicyIncidentCategory.Other,
        _=>throw new ArgumentOutOfRangeException(nameof(type))
    };
    private static void Validate(IncidentOpportunity opportunity)
    {
        if(string.IsNullOrWhiteSpace(opportunity.Origin)||opportunity.CompanyUID is <=0||
            !Enum.IsDefined(opportunity.Context)||!Enum.IsDefined(opportunity.Type)||!Enum.IsDefined(opportunity.Category)||
            opportunity.Participants.Any(p=>p.WorkerUID<=0||!Enum.IsDefined(p.Role))||
            opportunity.Participants.Select(p=>(p.WorkerUID,p.Role)).Distinct().Count()!=opportunity.Participants.Count)
            throw new ArgumentException("Invalid incident origin or participants.");
    }
    public static bool Eligible(IncidentOpportunity opportunity,BackstagePolicies? policies)
    {
        Validate(opportunity);
        if(policies is not null&&policies.CompanyUID!=opportunity.CompanyUID)throw new ArgumentException("Company mismatch.");
        if(!opportunity.ActualOpportunity||!opportunity.EligibleConduct||opportunity.ProtectedCircumstance||
            opportunity.Context==IncidentOpportunityKind.NoInteraction||opportunity.Participants.Count==0||
            opportunity.Participants.Any(p=>!p.Eligible))return false;
        bool attendanceFailure=opportunity.Type==BackstageIncidentType.FailureToAttend&&opportunity.ActualRequiredAttendanceFailure;
        if(opportunity.Type==BackstageIncidentType.FailureToAttend&&!attendanceFailure)return false;
        if(opportunity.Participants.Any(p=>!p.Present&&!(attendanceFailure&&p.Role==IncidentParticipantRole.Initiator)))return false;
        if(opportunity.Category==OrganicIncidentCategory.RuleViolation)
        {
            var policy=PolicyContext(opportunity.Type);
            if(policy==PolicyIncidentCategory.Other||policies is null||!BackstagePolicyRules.Definitions.Any(d=>d.Incident==policy&&policies.Enabled.Contains(d.Policy)))return false;
        }
        return true;
    }
    // One capped 022 combined individual fraction supplied by its owner. Distinct approved effects
    // exclude anything already included in that fraction, atmosphere, behaviour, policy or prevention.
    // Saturation is deliberately delegated rather than guessing the unresolved intermediate order.
    public static decimal Probability(IncidentOpportunity opportunity,IncidentProbabilityInput input,
        Func<decimal,decimal>? approvedSaturation=null)
    {
        if(opportunity.ConfirmedSource)throw new InvalidOperationException("A confirmed source is not a generation probability.");
        if(!Eligible(opportunity,input.Policies))return 0m;
        if(input.Initiator is not null&&!opportunity.Participants.Any(p=>p.WorkerUID==input.Initiator.WorkerUID&&p.Role==IncidentParticipantRole.Initiator))
            throw new ArgumentException("Use the actual initiating worker.");
        if(!Enum.IsDefined(input.BehaviourContext))throw new ArgumentOutOfRangeException(nameof(input));
        var category=opportunity.Category;
        bool positive=category is OrganicIncidentCategory.PositiveSocial or OrganicIncidentCategory.PositiveProfessional;
        if(!positive&&input.Initiator is not null&&!WorkerBehaviourRules.AllowsIncident(input.Initiator,input.BehaviourContext))return 0m;
        decimal p=BaseProbability(category);
        if(input.Atmosphere.HasValue)p=BackstageManagementRules.AdjustIncidentProbability(p,input.Atmosphere.Value,positive);
        p*=1m+AttributeEffectRules.Cap(AttributeCalculation.EventProbability,input.IndividualAttributeFraction);
        if(!positive&&input.Initiator is not null)
            p*=1m+WorkerBehaviourRules.NegativeIncidentModifier(input.Initiator,input.BehaviourContext);
        if(input.Policies is not null)p*=1m+BackstagePolicyRules.IncidentModifier(input.Policies,PolicyContext(opportunity.Type));
        foreach(var effect in input.DistinctApprovedRelativeEffects)
        {
            if(effect< -1m)throw new ArgumentOutOfRangeException(nameof(input));
            p*=1m+effect;
        }
        if(p>1m)p=approvedSaturation is null?throw new InvalidOperationException("Approved saturation policy required."):Chance(approvedSaturation(p));
        if(opportunity.CompanyUID.HasValue)
            p=LockerRoomInteractionRules.Prevent(opportunity.CompanyUID.Value,p,input.PreventionContext,input.Officials,
                opportunity.Participants.Where(x=>x.Role is IncidentParticipantRole.Initiator or IncidentParticipantRole.Recipient).Select(x=>x.WorkerUID).ToHashSet());
        else if(input.Officials.Count!=0||input.Policies is not null||input.Atmosphere.HasValue)
            throw new ArgumentException("Company context required for company effects.");
        return Chance(p);
    }
    public static IncidentGenerationState EmptyGeneration()=>new(Array.Empty<IncidentGenerationReceipt>());
    // The sample is lazy: confirmed facts, ineligible opportunities and retries consume no random sample.
    // Persist even a negative generation result when the opportunity has actually completed.
    public static IncidentGenerationChange Generate(IncidentGenerationState state,IncidentOpportunity opportunity,
        IncidentProbabilityInput input,Func<decimal> sample,Func<decimal,decimal>? approvedSaturation=null)
    {
        Validate(opportunity);
        var previous=state.Receipts.SingleOrDefault(r=>r.Opportunity.Origin==opportunity.Origin);
        if(previous is not null)
        {
            var prior=previous.Opportunity;
            if(prior.Date!=opportunity.Date||prior.CompanyUID!=opportunity.CompanyUID||prior.Type!=opportunity.Type||
                prior.Context!=opportunity.Context||prior.Category!=opportunity.Category||prior.ConfirmedSource!=opportunity.ConfirmedSource||
                prior.ActualOpportunity!=opportunity.ActualOpportunity||prior.EligibleConduct!=opportunity.EligibleConduct||
                prior.ProtectedCircumstance!=opportunity.ProtectedCircumstance||prior.ActualRequiredAttendanceFailure!=opportunity.ActualRequiredAttendanceFailure||
                !prior.Participants.ToHashSet().SetEquals(opportunity.Participants))
                throw new InvalidOperationException("Conflicting origin identity.");
            return new(state,previous.Result,false);
        }
        IncidentGenerationResult result;
        if(opportunity.ConfirmedSource)
        {
            // Confirmed occurrence is not erased by prospective protection or policy prevention.
            if(opportunity.Participants.Count==0)throw new ArgumentException("Confirmed source must identify actual participants.");
            result=new(true,null,true);
        }
        else
        {
            var p=Probability(opportunity,input,approvedSaturation);
            result=new(p>0m&&(p==1m||Sample(sample())<p),p,false);
        }
        var snapshot=opportunity with {Participants=Array.AsReadOnly(opportunity.Participants.ToArray())};
        return new(new(Array.AsReadOnly(state.Receipts.Append(new IncidentGenerationReceipt(snapshot,result)).ToArray())),result,true);
    }
    public static IncidentLifecycleState EmptyLifecycle()=>new(Array.Empty<IncidentLifecycleReceipt>());
    // The existing event owner determines factual lifecycle status. Do not infer it from significance.
    // A new material development requires its own transition identity, never a new original incident.
    public static IncidentLifecycleChange RecordLifecycle(IncidentLifecycleState state,IncidentGenerationState generation,
        string transitionOrigin,IncidentRecord record,bool actualCompletedTransition,bool materialNewCircumstance)
    {
        if(string.IsNullOrWhiteSpace(transitionOrigin)||string.IsNullOrWhiteSpace(record.Origin)||
            !Enum.IsDefined(record.Significance)||!Enum.IsDefined(record.Outcome)||!Enum.IsDefined(record.Mode)||!Enum.IsDefined(record.Status))
            throw new ArgumentException("Actual lifecycle facts required.");
        var receipt=generation.Receipts.SingleOrDefault(r=>r.Opportunity.Origin==record.Origin);
        if(receipt is null||!receipt.Result.Occurred||receipt.Opportunity.Date!=record.Date||
            receipt.Opportunity.CompanyUID!=record.CompanyUID||receipt.Opportunity.Type!=record.Type)
            throw new InvalidOperationException("Use an actual originating occurrence.");
        var retry=state.History.SingleOrDefault(r=>r.TransitionOrigin==transitionOrigin);
        if(retry is not null)
        {
            if(retry.Record.Origin!=record.Origin)throw new InvalidOperationException("Conflicting lifecycle origin.");
            return new(state,retry.Record,false);
        }
        var previous=state.History.LastOrDefault(r=>r.Record.Origin==record.Origin);
        if(!actualCompletedTransition||previous is not null&&
            (previous.Record.Status is IncidentStatus.Resolved or IncidentStatus.Dismissed)&&!materialNewCircumstance)
            return new(state,previous?.Record??record,false);
        if(record.Participants.Any(p=>p.WorkerUID<=0||!Enum.IsDefined(p.Role))||
            record.Participants.Select(p=>(p.WorkerUID,p.Role)).Distinct().Count()!=record.Participants.Count)
            throw new ArgumentException("Actual participant identities required.");
        var snapshot=record with {Participants=Array.AsReadOnly(record.Participants.ToArray())};
        return new(new(Array.AsReadOnly(state.History.Append(new IncidentLifecycleReceipt(transitionOrigin,snapshot)).ToArray())),snapshot,true);
    }
    public static decimal EscalationBase(EscalationStage stage)=>stage switch
    {
        EscalationStage.MinorDisagreement=>.20m,EscalationStage.VerbalArgument=>.10m,
        EscalationStage.SeriousConfrontation or EscalationStage.PhysicalAltercation=>.05m,
        _=>throw new ArgumentOutOfRangeException(nameof(stage))
    };
    public static decimal EscalationProbability(EscalationStage stage,bool actualOpportunity,bool escalationStopped,
        decimal approvedRelativeFraction=0m)=>actualOpportunity&&!escalationStopped?
        AttributeEffectRules.Probability(EscalationBase(stage),approvedRelativeFraction):0m;
    public static decimal SignificanceScale(IncidentSignificance significance)=>significance switch
    {
        IncidentSignificance.Insignificant or IncidentSignificance.Minor=>1m,IncidentSignificance.Moderate=>.90m,
        IncidentSignificance.Significant=>.80m,IncidentSignificance.Major=>.65m,
        IncidentSignificance.Exceptional=>.50m,IncidentSignificance.Phenomenal=>.25m,
        _=>throw new ArgumentOutOfRangeException(nameof(significance))
    };
    public static decimal InterventionProbability(int company,int worker,InterventionConduct conduct,IncidentSignificance significance,
        bool actualAttempt,bool present,bool available,IReadOnlySet<int> involved,IEnumerable<LockerRoomRoleEffect> roles,
        decimal approvedIndividualFraction=0m)
    {
        if(company<=0||worker<=0)throw new ArgumentOutOfRangeException();
        if(!actualAttempt||!present||!available||involved.Contains(worker))return 0m;
        var role=LockerRoomInteractionRules.InterventionRole(company,worker,conduct,roles,involved);
        decimal basis=role is null?.40m*SignificanceScale(significance):LockerRoomInteractionRules.ConditionalSuccess(role,conduct,significance);
        return AttributeEffectRules.Probability(basis,approvedIndividualFraction);
    }
    public static InterventionDistribution InterventionOutcomes(decimal conditionalSuccess)
    {
        var p=Chance(conditionalSuccess);
        return new(p*.80m,p*.20m,(1m-p)*.90m,(1m-p)*.10m);
    }
    public static InterventionOutcome SelectIntervention(decimal conditionalSuccess,decimal sample)
    {
        var d=InterventionOutcomes(conditionalSuccess);var s=Sample(sample);
        return s<d.Successful?InterventionOutcome.Successful:s<d.Successful+d.PartiallySuccessful?
            InterventionOutcome.PartiallySuccessful:s<d.Successful+d.PartiallySuccessful+d.Unsuccessful?
            InterventionOutcome.Unsuccessful:InterventionOutcome.Negative;
    }
    // Court outcome weights and judge combination remain supplied by the actual selection owner.
    // TODO(PWR-BI-04): Candidate weighting and court outcome selection; no arbitrary default distribution.
    public static decimal CourtProbability(CourtConduct conduct,IncidentSignificance severity,bool actualCase,bool eligibleJudge)=>
        actualCase&&eligibleJudge&&LockerRoomInteractionRules.CourtEligible(conduct,severity)?.15m:0m;
    public static bool MediationEligible(bool actualDispute,bool impartialAvailable,DateOnly? lastAttempt,DateOnly date,bool materialChange)=>
        actualDispute&&impartialAvailable&&(!lastAttempt.HasValue||date>=lastAttempt.Value&&
            (materialChange||date.DayNumber-lastAttempt.Value.DayNumber>=30));
    public static decimal ReactionWeight(IncidentReaction reaction)=>reaction switch
    {
        IncidentReaction.StrongApproval=>2m,IncidentReaction.MildApproval=>1m,IncidentReaction.Neutral=>0m,
        IncidentReaction.MildDisapproval=>-1m,IncidentReaction.StrongDisapproval=>-2m,
        _=>throw new ArgumentOutOfRangeException(nameof(reaction))
    };
    public static CollectiveDisciplineReaction? CollectiveDiscipline(IEnumerable<IndividualCollectiveReaction> reactions)
    {
        var applicable=reactions.Where(r=>r.Relevant&&r.Aware).GroupBy(r=>r.WorkerUID).Select(g=>
        {
            if(g.Key<=0||g.Select(r=>r.Reaction).Distinct().Count()!=1)throw new ArgumentException("Conflicting aware reaction.");
            return ReactionWeight(g.First().Reaction);
        }).ToArray();
        if(applicable.Length==0)return null;
        var mean=applicable.Average();
        return mean<=-1.25m?CollectiveDisciplineReaction.StrongDisapproval:mean<-.25m?CollectiveDisciplineReaction.MildDisapproval:
            mean<=.25m?CollectiveDisciplineReaction.Neutral:mean<1.25m?CollectiveDisciplineReaction.MildApproval:CollectiveDisciplineReaction.StrongApproval;
    }
    public static BackstageIncidentSeverity? CollectiveSeverity(CollectiveImpact impact,IncidentOutcome actualCollectiveOutcome)=>
        (impact,actualCollectiveOutcome) switch
        {
            (CollectiveImpact.Minor,IncidentOutcome.Positive)=>BackstageIncidentSeverity.MinorPositive,
            (CollectiveImpact.Moderate,IncidentOutcome.Positive)=>BackstageIncidentSeverity.ModeratePositive,
            (CollectiveImpact.Major,IncidentOutcome.Positive)=>BackstageIncidentSeverity.MajorPositive,
            (CollectiveImpact.Minor,IncidentOutcome.Negative)=>BackstageIncidentSeverity.MinorNegative,
            (CollectiveImpact.Moderate,IncidentOutcome.Negative)=>BackstageIncidentSeverity.ModerateNegative,
            (CollectiveImpact.Neutral,_) or (_,IncidentOutcome.Neutral)=>null,
            (CollectiveImpact.Major,IncidentOutcome.Negative)=>BackstageIncidentSeverity.MajorNegative,
            _=>throw new ArgumentOutOfRangeException()
        };
    // TODO(PWR-BI-07): Actual media sources and 024 modifier combination, no duplicate publicity or invented leak.
    public static decimal PublicityBase(IncidentSignificance significance)=>significance switch
    {
        IncidentSignificance.Insignificant or IncidentSignificance.Minor=>0m,
        IncidentSignificance.Moderate=>.02m,IncidentSignificance.Significant=>.05m,
        IncidentSignificance.Major=>.15m,IncidentSignificance.Exceptional=>.35m,IncidentSignificance.Phenomenal=>.60m,
        _=>throw new ArgumentOutOfRangeException(nameof(significance))
    };
    public static decimal PublicityProbability(IncidentSignificance significance,bool legitimateSource,bool alreadyPublic,
        decimal approvedSourceFraction=0m)=>alreadyPublic?1m:legitimateSource?
        AttributeEffectRules.Probability(PublicityBase(significance),approvedSourceFraction):0m;
}
