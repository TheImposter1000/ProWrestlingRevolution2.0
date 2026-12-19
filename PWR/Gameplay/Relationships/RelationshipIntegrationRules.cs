using PWR.Gameplay.Backstage;
using PWR.Gameplay.Morale;
using PWR.Gameplay.Incidents;
using PWR.Gameplay.Attributes;
using PWR.Gameplay.Management;

namespace PWR.Gameplay.Relationships;

public enum FamilyCloseness { Close,Extended }
public enum RelationshipEmploymentEvent { Hiring,Departure }
public sealed record RelationshipEmploymentReaction(decimal KnownPositive,decimal KnownNegative,IReadOnlyList<string> Unresolved)
{
    public bool Complete=>Unresolved.Count==0;
    public decimal Net=>Complete?KnownPositive+KnownNegative:throw new InvalidOperationException("Reaction requires source reconciliation.");
}
public sealed record SocialIsolation(int PositiveColleagues,int NegativeColleagues,MoralePotential Potential);
public sealed record RelationshipSuitabilityInput(int CoworkerUID,PersonalRelationship Personal,
    ProfessionalRelationship Professional,decimal PersonalScore,decimal ProfessionalScore);
public enum RelationshipDevelopment
{
    PersonalFriendship,PersonalCloseFriendship,PersonalMeaningfulSupport,PersonalCrisisSupport,PersonalReconciliation,
    PersonalPositiveInteraction,PersonalMinorDisagreement,PersonalSeriousArgument,PersonalCloseFriendshipDeterioration,PersonalFriendshipLoss,
    PersonalBetrayal,PersonalExceptionalConflict,
    ProfessionalRecognition,ProfessionalAssistance,ProfessionalTrust,ProfessionalSubstantialSupport,ProfessionalDisrespect,ProfessionalDistrust,
    ProfessionalUndermining,ProfessionalBetrayal,ProfessionalSabotage,
    RomanticBeginning,RomanticEngagement,RomanticMarriage,RomanticReconciliation,RomanticMinorDisagreement,RomanticSeriousDisagreement,
    RomanticAmicableSeparation,RomanticUnwantedBreakup,RomanticInfidelity,RomanticUnwantedDivorce,RomanticPermanentSplit,
    MentorEstablished,MentorAdvice,MentorEncouragement,MentorSupport,ProtegeAccomplishment,MentorRecognition,MentorEndingDisagreement,
    MentorMistreatment,MentorBetrayal
}
public static class RelationshipIntegrationRules
{
    // TODO(PWR-WR-13): Known-only AI/player management actions, confidentiality, actual editor/runtime and Windows verification.
    // TODO(PWR-WR-06): Actual roster/attendee/cooperation scope; 016D relationship suitability selection still owned by 016D.
    public static decimal PairPoints(WorkerRelationship r)
    {
        var p=WorkerRelationshipRules.Validate(r).Projection;
        return BackstageInfluenceRules.RelationshipPoints(RelationshipCategory.Family,p.Family)+
            BackstageInfluenceRules.RelationshipPoints(RelationshipCategory.Personal,p.Personal)+
            BackstageInfluenceRules.RelationshipPoints(RelationshipCategory.Professional,p.Professional)+
            BackstageInfluenceRules.RelationshipPoints(RelationshipCategory.Romantic,p.Romantic)+
            BackstageInfluenceRules.RelationshipPoints(RelationshipCategory.MentorProtege,p.MentorProtege?1:0);
    }
    public static IReadOnlyList<BackstageRelationship> Projection(IEnumerable<WorkerRelationship> relationships)
    {
        var rows=relationships.Select(WorkerRelationshipRules.Validate).Distinct().ToArray();
        if(rows.Select(r=>r.Pair).Distinct().Count()!=rows.Length)throw new InvalidOperationException("Contradictory authoritative pair state.");
        return rows.Select(r=>r.Projection).ToArray();
    }
    public static IReadOnlyDictionary<int,decimal> ColleaguePoints(int worker,IReadOnlySet<int> eligibleColleagues,
        IEnumerable<WorkerRelationship> relationships)
    {
        if(worker<=0||eligibleColleagues.Any(x=>x<=0))throw new ArgumentException("Actual workers required.");
        var rows=relationships.Select(WorkerRelationshipRules.Validate).Distinct().ToArray();
        if(rows.Select(r=>r.Pair).Distinct().Count()!=rows.Length)throw new InvalidOperationException("Contradictory authoritative pair state.");
        var points=rows.Where(r=>r.Pair.Contains(worker)&&eligibleColleagues.Contains(r.Pair.Other(worker)))
            .ToDictionary(r=>r.Pair.Other(worker),PairPoints);
        return eligibleColleagues.Where(c=>c!=worker).ToDictionary(c=>c,c=>points.GetValueOrDefault(c));
    }
    // Shared 016C/D/E/G inputs, keeping suitability separate from signed Atmosphere contributions.
    // Selection of one score per coworker remains with the authoritative 016D resolver.
    public static IReadOnlyList<RelationshipSuitabilityInput> SuitabilityInputs(int worker,IReadOnlySet<int> eligibleColleagues,
        IEnumerable<WorkerRelationship> relationships)
    {
        var rows=relationships.Select(WorkerRelationshipRules.Validate).Distinct().ToArray();
        ColleaguePoints(worker,eligibleColleagues,rows); // Same identity and duplicate validation.
        var pairs=rows.Where(r=>r.Pair.Contains(worker)).ToDictionary(r=>r.Pair.Other(worker));
        return eligibleColleagues.Where(c=>c!=worker).Select(c=>
        {
            var pair=pairs.GetValueOrDefault(c);
            var personal=pair?.Personal??PersonalRelationship.None;
            var professional=pair?.Professional??ProfessionalRelationship.None;
            return new RelationshipSuitabilityInput(c,personal,professional,
                BackstageRelationshipSuitabilityRules.ClassificationScore(RelationshipCategory.Personal,(int)personal),
                BackstageRelationshipSuitabilityRules.ClassificationScore(RelationshipCategory.Professional,(int)professional));
        }).ToArray();
    }
    private static (decimal Positive,decimal Negative) Extremes(IEnumerable<decimal> values)
    {
        var rows=values.Append(0m).ToArray();
        return (rows.Max(),rows.Min());
    }
    public static decimal EmploymentFraction(int worker,IReadOnlySet<int> eligibleColleagues,IEnumerable<WorkerRelationship> relationships)
    {
        var (positive,negative)=Extremes(ColleaguePoints(worker,eligibleColleagues,relationships).Values);
        return Math.Clamp(.05m*(positive+negative),-.25m,.25m);
    }
    // TODO(PWR-WR-07): Actual signing/renewal eligibility, contract interest pipeline and relative modifier combination.
    public static decimal EmploymentInterest(decimal eligibleBasis,decimal relationshipFraction,bool otherwiseEligible)
    {
        if(eligibleBasis is <0m or >1m||relationshipFraction is <-.25m or >.25m)throw new ArgumentOutOfRangeException();
        return otherwiseEligible?Math.Clamp(eligibleBasis*(1m+relationshipFraction),0m,1m):0m;
    }
    public static SocialIsolation Isolation(int worker,IReadOnlySet<int> eligibleColleagues,IEnumerable<WorkerRelationship> relationships)
    {
        var points=ColleaguePoints(worker,eligibleColleagues,relationships).Values;
        int positive=points.Count(x=>x>0m),negative=points.Count(x=>x<0m);
        return new(positive,negative,MoraleSourceRules.Isolation(positive,negative));
    }
    // TODO(PWR-WR-08): Actual employer assessment, dated origin and qualifying worker context; atomic reconciliation in 026.
    public const string IsolationGrievance="relationship:social-isolation";
    public static MoraleChange ReconcileIsolation(MoraleLedger ledger,SocialIsolation assessment,string origin,DateOnly date,
        bool completedEligibleAssessment,IReadOnlySet<int> attributes,Func<int> allocateUID,bool enabled,Func<bool> recordWhileDisabled,
        Func<decimal,decimal> combinedDuration,Func<decimal,decimal> fractionalDuration)
    {
        ledger=WorkerMoraleRules.Preserve(ledger);
        if(!completedEligibleAssessment)return new(ledger,false);
        var potential=MoraleSourceRules.Isolation(assessment.PositiveColleagues,assessment.NegativeColleagues);
        if(potential!=assessment.Potential)throw new ArgumentException("Isolation must use the authoritative threshold.");
        var active=ledger.Incidents.SingleOrDefault(i=>i.Grievance==IsolationGrievance&&i.Ongoing&&!i.ResolvedOn.HasValue);
        if(potential.Influence==0m)return WorkerMoraleRules.Resolve(ledger,IsolationGrievance,origin,date,true);
        var description=potential.Influence==-10m?"Feels severely isolated backstage.":"Feels isolated backstage.";
        var candidate=MoraleEventAdapters.Candidate(origin,"Social isolation",description,potential,date,true,true,
            grievance:IsolationGrievance);
        return WorkerMoraleRules.Post(ledger,candidate,attributes,allocateUID,enabled,recordWhileDisabled,combinedDuration,fractionalDuration,active!=null&&active.Significance!=potential.Significance);
    }
    private static decimal Base(MoraleCircumstance c)=>MoraleSourceRules.Conditional(c).Influence;
    // TODO(PWR-WR-09): Verify six unrecovered Professional departure rows and exact remaining Family closeness grouping.
    // Incomplete candidates explicitly block final evaluation; no guessed zero or fabricated severity.
    public static RelationshipEmploymentReaction EmploymentReaction(WorkerRelationship relationship,RelationshipEmploymentEvent situation,
        FamilyCloseness? verifiedFamilyCloseness=null)
    {
        var r=WorkerRelationshipRules.Validate(relationship);
        if(!Enum.IsDefined(situation)||verifiedFamilyCloseness.HasValue&&!Enum.IsDefined(verifiedFamilyCloseness.Value))
            throw new ArgumentOutOfRangeException();
        bool hire=situation==RelationshipEmploymentEvent.Hiring;
        var values=new List<decimal>();
        var missing=new List<string>();
        values.Add((hire,r.Personal) switch
        {
            (true,PersonalRelationship.Respect)=>Base(MoraleCircumstance.RelationshipHireRespect),
            (true,PersonalRelationship.Friendship)=>Base(MoraleCircumstance.RelationshipHireFriendship),
            (true,PersonalRelationship.StrongFriendship)=>Base(MoraleCircumstance.RelationshipHireStrongFriendship),
            (true,PersonalRelationship.BestFriends)=>Base(MoraleCircumstance.RelationshipHireBestFriends),
            (true,PersonalRelationship.Loyalty)=>Base(MoraleCircumstance.RelationshipHireLoyalty),
            (true,PersonalRelationship.Dislike)=>Base(MoraleCircumstance.RelationshipHireDislike),
            (true,PersonalRelationship.StrongDislike)=>Base(MoraleCircumstance.RelationshipHireStrongDislike),
            (true,PersonalRelationship.Hatred)=>Base(MoraleCircumstance.RelationshipHireHatred),
            (true,PersonalRelationship.BitterRivals)=>Base(MoraleCircumstance.RelationshipHireBitterRivals),
            (false,PersonalRelationship.Friendship)=>Base(MoraleCircumstance.RelationshipReleaseFriendship),
            (false,PersonalRelationship.StrongFriendship)=>Base(MoraleCircumstance.RelationshipReleaseStrongFriendship),
            (false,PersonalRelationship.BestFriends)=>Base(MoraleCircumstance.RelationshipReleaseBestFriends),
            (false,PersonalRelationship.Loyalty)=>Base(MoraleCircumstance.RelationshipReleaseLoyalty),
            (false,PersonalRelationship.Dislike)=>Base(MoraleCircumstance.RelationshipReleaseDislike),
            (false,PersonalRelationship.StrongDislike)=>Base(MoraleCircumstance.RelationshipReleaseStrongDislike),
            (false,PersonalRelationship.Hatred)=>Base(MoraleCircumstance.RelationshipReleaseHatred),
            (false,PersonalRelationship.BitterRivals)=>Base(MoraleCircumstance.RelationshipReleaseBitterRivals),
            _=>0m
        });
        if(hire)values.Add(r.Professional switch
        {
            ProfessionalRelationship.None or ProfessionalRelationship.ProfessionalRivalry=>0m,
            ProfessionalRelationship.ProfessionalRespect or ProfessionalRelationship.FriendlyCompetition=>2m,
            ProfessionalRelationship.StrongProfessionalRespect=>5m,ProfessionalRelationship.TrustedColleagues=>10m,
            ProfessionalRelationship.ProfessionalLoyalty=>20m,ProfessionalRelationship.ProfessionalDistrust=>-5m,
            ProfessionalRelationship.ProfessionalResentment=>-10m,ProfessionalRelationship.RefusesToWorkTogether=>-20m,
            _=>throw new ArgumentOutOfRangeException()
        });
        else if(r.Professional==ProfessionalRelationship.ProfessionalResentment)values.Add(5m);
        else if(r.Professional==ProfessionalRelationship.RefusesToWorkTogether)values.Add(10m);
        else if(r.Professional is not (ProfessionalRelationship.None or ProfessionalRelationship.ProfessionalRivalry))
            missing.Add($"Professional departure: {r.Professional}");
        if(r.Family is FamilyRelationship.ParentChild or FamilyRelationship.Siblings or FamilyRelationship.HalfSiblings)
            values.Add(hire?Base(MoraleCircumstance.RelationshipHireImmediateFamily):Base(MoraleCircumstance.RelationshipReleaseCloseFamily));
        else if(r.Family!=FamilyRelationship.None)
        {
            if(!verifiedFamilyCloseness.HasValue)missing.Add($"Family closeness: {r.Family}");
            else values.Add(verifiedFamilyCloseness==FamilyCloseness.Close?
                hire?Base(MoraleCircumstance.RelationshipHireCloseRelative):Base(MoraleCircumstance.RelationshipReleaseCloseFamily):
                hire?Base(MoraleCircumstance.RelationshipHireDistantRelative):-2m);
        }
        if(r.Romantic is RomanticRelationship.Dating or RomanticRelationship.Engaged or RomanticRelationship.Married)
            values.Add(hire?r.Romantic==RomanticRelationship.Dating?Base(MoraleCircumstance.RelationshipHireDating):Base(MoraleCircumstance.RelationshipHireEngagedOrMarried):
                Base(MoraleCircumstance.RelationshipReleaseRomanticPartner));
        if(r.MentorUID.HasValue)values.Add(Base(hire?MoraleCircumstance.ProfessionalHireMentor:MoraleCircumstance.ProfessionalReleaseMentor));
        var (positive,negative)=Extremes(values);
        return new(positive,negative,missing.AsReadOnly());
    }
    // TODO(PWR-WR-10): Departure reason/individual reaction context, nonstandard net significance and actual employer reaction scope.
    public static MoraleEvent? EmploymentCandidate(RelationshipEmploymentReaction reaction,string origin,string description,DateOnly date,
        bool completedEmploymentEvent,bool qualifyingReaction,Func<decimal,IncidentSignificance>? approvedNonstandardTier=null)
    {
        if(!completedEmploymentEvent||!qualifyingReaction)return null;
        decimal influence=reaction.Net;
        if(influence==0m)return null;
        MoralePotential potential;
        if(Math.Abs(influence) is 2m or 5m or 10m or 20m or 35m or 50m)potential=MoraleSourceRules.Standard(influence);
        else
        {
            var tier=approvedNonstandardTier?.Invoke(influence)??throw new InvalidOperationException("Nonstandard employment reaction requires approved significance.");
            if(tier==IncidentSignificance.Insignificant)throw new ArgumentException("Nonzero reaction requires significance.");
            potential=new(tier,influence,WorkerMoraleRules.Duration(tier));
        }
        return MoraleEventAdapters.Candidate(origin,"Relationship employment change",description,potential,date,true,true,interpersonal:true);
    }
    public static MoralePotential Development(RelationshipDevelopment circumstance)=>MoraleSourceRules.Standard(circumstance switch
    {
        RelationshipDevelopment.PersonalFriendship=>Base(MoraleCircumstance.PersonalFriendship),
        RelationshipDevelopment.PersonalCloseFriendship or RelationshipDevelopment.PersonalCrisisSupport=>10m,
        RelationshipDevelopment.PersonalMeaningfulSupport=>5m,
        RelationshipDevelopment.PersonalReconciliation=>Base(MoraleCircumstance.PersonalReconciliation),
        RelationshipDevelopment.PersonalPositiveInteraction=>Base(MoraleCircumstance.PersonalPositiveInteraction),
        RelationshipDevelopment.PersonalMinorDisagreement=>Base(MoraleCircumstance.PersonalMinorDisagreement),
        RelationshipDevelopment.PersonalSeriousArgument=>Base(MoraleCircumstance.PersonalSeriousArgument),
        RelationshipDevelopment.PersonalCloseFriendshipDeterioration=>-5m,
        RelationshipDevelopment.PersonalFriendshipLoss=>Base(MoraleCircumstance.PersonalFriendshipBreakdown),
        RelationshipDevelopment.PersonalBetrayal=>Base(MoraleCircumstance.PersonalBetrayal),
        RelationshipDevelopment.PersonalExceptionalConflict=>Base(MoraleCircumstance.PersonalSevereConflict),
        RelationshipDevelopment.ProfessionalRecognition=>Base(MoraleCircumstance.ProfessionalRespect),
        RelationshipDevelopment.ProfessionalAssistance=>Base(MoraleCircumstance.ProfessionalAssistance),
        RelationshipDevelopment.ProfessionalTrust=>Base(MoraleCircumstance.ProfessionalTrustedPartnership),
        RelationshipDevelopment.ProfessionalSubstantialSupport=>10m,
        RelationshipDevelopment.ProfessionalDisrespect=>Base(MoraleCircumstance.ProfessionalDisagreement),
        RelationshipDevelopment.ProfessionalDistrust=>Base(MoraleCircumstance.ProfessionalDistrust),
        RelationshipDevelopment.ProfessionalUndermining=>-10m,
        RelationshipDevelopment.ProfessionalBetrayal=>Base(MoraleCircumstance.ProfessionalBetrayal),
        RelationshipDevelopment.ProfessionalSabotage=>-35m,
        RelationshipDevelopment.RomanticBeginning=>Base(MoraleCircumstance.RomanticRelationship),
        RelationshipDevelopment.RomanticEngagement=>Base(MoraleCircumstance.RomanticEngagement),
        RelationshipDevelopment.RomanticMarriage=>Base(MoraleCircumstance.RomanticMarriage),
        RelationshipDevelopment.RomanticReconciliation=>20m,RelationshipDevelopment.RomanticMinorDisagreement=>-2m,
        RelationshipDevelopment.RomanticSeriousDisagreement=>-10m,
        RelationshipDevelopment.RomanticAmicableSeparation=>Base(MoraleCircumstance.RomanticAmicableSeparation),
        RelationshipDevelopment.RomanticUnwantedBreakup=>Base(MoraleCircumstance.RomanticUnwantedBreakup),
        RelationshipDevelopment.RomanticInfidelity=>Base(MoraleCircumstance.RomanticInfidelity),
        RelationshipDevelopment.RomanticUnwantedDivorce=>Base(MoraleCircumstance.RomanticUnwantedDivorce),
        RelationshipDevelopment.RomanticPermanentSplit=>-50m,
        RelationshipDevelopment.MentorEstablished=>Base(MoraleCircumstance.ProfessionalMentoring),
        RelationshipDevelopment.MentorAdvice or RelationshipDevelopment.MentorEncouragement=>2m,
        RelationshipDevelopment.MentorSupport or RelationshipDevelopment.MentorRecognition=>5m,
        RelationshipDevelopment.ProtegeAccomplishment=>Base(MoraleCircumstance.ProfessionalProtegeAccomplishment),
        RelationshipDevelopment.MentorEndingDisagreement=>-5m,RelationshipDevelopment.MentorMistreatment=>-10m,
        RelationshipDevelopment.MentorBetrayal=>-20m,_=>throw new ArgumentOutOfRangeException(nameof(circumstance))
    });
    // TODO(PWR-WR-11): Actual individual reaction selection/overlap, qualified employer ledgers, Behaviour, management and confidential feedback.
    public static MoraleEvent? DevelopmentCandidate(RelationshipDevelopment development,string origin,string description,DateOnly date,
        bool completed,bool actualEligibleReaction)
    {
        if(!completed||!actualEligibleReaction)return null;
        var reason=development switch
        {
            RelationshipDevelopment.RomanticBeginning or RelationshipDevelopment.RomanticEngagement or RelationshipDevelopment.RomanticMarriage or
                RelationshipDevelopment.RomanticReconciliation or RelationshipDevelopment.RomanticMinorDisagreement or RelationshipDevelopment.RomanticSeriousDisagreement or
                RelationshipDevelopment.RomanticAmicableSeparation or RelationshipDevelopment.RomanticUnwantedBreakup or
                RelationshipDevelopment.RomanticUnwantedDivorce or RelationshipDevelopment.RomanticPermanentSplit=>AttributeMoraleReason.RomanticDevelopment,
            RelationshipDevelopment.RomanticInfidelity=>AttributeMoraleReason.Infidelity,
            _=>AttributeMoraleReason.Ordinary
        };
        return MoraleEventAdapters.Candidate(origin,"Relationship development",description,Development(development),date,true,true,reason,true);
    }
}
