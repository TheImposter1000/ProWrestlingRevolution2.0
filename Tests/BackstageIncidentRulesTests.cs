using Microsoft.VisualStudio.TestTools.UnitTesting;
using PWR.Gameplay.Incidents;
using PWR.Gameplay.Backstage;
using PWR.Gameplay.Management;
using PWR.Gameplay.Workers;
using PWR.Gameplay.Relationships;

namespace PWR.Tests;

[TestClass]
public sealed class BackstageIncidentRulesTests
{
    private static readonly DateOnly Date=new(2026,12,18);
    private static IncidentOpportunity Opportunity()=>new("event:1",Date,1,IncidentOpportunityKind.BeforeShow,
        BackstageIncidentType.MinorDisagreement,OrganicIncidentCategory.NegativePersonal,
        new[]{new IncidentParticipant(10,IncidentParticipantRole.Initiator,true,true),new IncidentParticipant(20,IncidentParticipantRole.Recipient,true,true)},
        true,true,false,false);
    private static IncidentProbabilityInput Input()=>new(AtmosphereClassification.Average,0m,null,
        BehaviourIncidentCategory.ApplicableNegativeConduct,null,PreventableConduct.Other,Array.Empty<LockerRoomRoleEffect>(),Array.Empty<decimal>());
    [TestMethod]
    public void ApprovedBasesAndAtmosphere()
    {
        CollectionAssert.AreEqual(new[]{.15m,.15m,.05m,.05m,.03m,.03m,.01m,.0025m},
            Enum.GetValues<OrganicIncidentCategory>().Select(BackstageIncidentRules.BaseProbability).ToArray());
        var op=Opportunity();
        Assert.AreEqual(.10m,BackstageIncidentRules.Probability(op,Input() with {Atmosphere=AtmosphereClassification.Toxic}));
        Assert.AreEqual(.005m,BackstageIncidentRules.Probability(op,Input() with {Atmosphere=AtmosphereClassification.Exceptional}));
        var official=new LockerRoomRoleEffect(1,30,LockerRoomPosition.Leader,95m,true,true);
        Assert.AreEqual(.075m,BackstageIncidentRules.Probability(op,Input() with {Atmosphere=AtmosphereClassification.Poor,
            IndividualAttributeFraction=.50m,PreventionContext=PreventableConduct.PersonalDisagreement,Officials=new[]{official}}));
    }
    [TestMethod]
    public void EligibilityProtectionPolicyAndConfirmedSource()
    {
        var op=Opportunity();var input=Input();
        Assert.AreEqual(0m,BackstageIncidentRules.Probability(op with {ActualOpportunity=false},input));
        Assert.AreEqual(0m,BackstageIncidentRules.Probability(op,input with {Initiator=WorkerBehaviourRules.Initialize(10) with {BestBehaviour=7}}));
        var rule=op with {Type=BackstageIncidentType.DrugViolation,Category=OrganicIncidentCategory.RuleViolation};
        var policy=new BackstagePolicies(1,new HashSet<BackstagePolicy>{BackstagePolicy.NoDrugs});
        Assert.AreEqual(0m,BackstageIncidentRules.Probability(rule,input));
        Assert.AreEqual(.015m,BackstageIncidentRules.Probability(rule,input with {Policies=policy}));
        var confirmed=op with {ConfirmedSource=true,ProtectedCircumstance=true};
        var result=BackstageIncidentRules.Generate(BackstageIncidentRules.EmptyGeneration(),confirmed,input,()=>throw new InvalidOperationException());
        Assert.IsTrue(result.Result.Occurred);
        var retry=BackstageIncidentRules.Generate(result.State,confirmed,input,()=>throw new InvalidOperationException());
        Assert.IsFalse(retry.Applied);Assert.AreEqual(result.Result,retry.Result);
    }
    [TestMethod]
    public void OrganicGenerationRetainsNegativeResultAndOrigin()
    {
        var op=Opportunity();var calls=0;
        var first=BackstageIncidentRules.Generate(BackstageIncidentRules.EmptyGeneration(),op,Input(),()=>{calls++;return .9m;});
        var retry=BackstageIncidentRules.Generate(first.State,op,Input(),()=>{calls++;return 0m;});
        Assert.IsFalse(first.Result.Occurred);Assert.IsFalse(retry.Applied);Assert.AreEqual(1,calls);
        Assert.AreEqual(0m,BackstageIncidentRules.Probability(op with {Participants=new[]{new IncidentParticipant(10,IncidentParticipantRole.Initiator,true,false)}},Input()));
    }
    [TestMethod]
    public void EscalationInterventionAndCourt()
    {
        CollectionAssert.AreEqual(new[]{.20m,.10m,.05m,.05m},Enum.GetValues<EscalationStage>().Select(BackstageIncidentRules.EscalationBase).ToArray());
        Assert.AreEqual(0m,BackstageIncidentRules.EscalationProbability(EscalationStage.VerbalArgument,true,true));
        var role=new LockerRoomRoleEffect(1,30,LockerRoomPosition.Leader,85m,true,true);
        var involved=new HashSet<int>{10,20};
        var p=BackstageIncidentRules.InterventionProbability(1,30,InterventionConduct.PersonalArgument,IncidentSignificance.Major,true,true,true,involved,new[]{role});
        Assert.AreEqual(.5525m,p);
        Assert.AreEqual(new InterventionDistribution(.442m,.1105m,.40275m,.04475m),BackstageIncidentRules.InterventionOutcomes(p));
        Assert.AreEqual(.414375m,BackstageIncidentRules.InterventionProbability(1,30,InterventionConduct.Bullying,IncidentSignificance.Major,true,true,true,involved,new[]{role}));
        Assert.AreEqual(.40m,BackstageIncidentRules.InterventionProbability(1,31,InterventionConduct.PersonalArgument,IncidentSignificance.Minor,true,true,true,involved,new[]{role}));
        Assert.AreEqual(InterventionOutcome.PartiallySuccessful,BackstageIncidentRules.SelectIntervention(p,.45m));
        Assert.IsTrue(LockerRoomInteractionRules.Resolve(InterventionOutcome.PartiallySuccessful,true).StopsEscalation);
        Assert.AreEqual(.15m,BackstageIncidentRules.CourtProbability(CourtConduct.ExcessiveBragging,IncidentSignificance.Minor,true,true));
        Assert.AreEqual(0m,BackstageIncidentRules.CourtProbability(CourtConduct.Harassment,IncidentSignificance.Minor,true,true));
        Assert.IsFalse(BackstageIncidentRules.MediationEligible(true,true,Date,Date.AddDays(29),false));
        Assert.IsTrue(BackstageIncidentRules.MediationEligible(true,true,Date,Date.AddDays(30),false));
    }
    [TestMethod]
    public void BehaviourApprovedValuesAndProtection()
    {
        var worker=WorkerBehaviourRules.Initialize(10);Assert.AreEqual(50m,worker.OverallBehaviour);
        var ctx=new DisciplinaryContext(10,1,7,"Warning");
        var major=WorkerBehaviourRules.React(worker,ctx,BehaviourReaction.MajorPositive,true)!.Behaviour;
        Assert.AreEqual(53m,major.OverallBehaviour);Assert.AreEqual(1,major.MajorPositive);Assert.AreEqual(30,major.BestBehaviour);
        var minor=WorkerBehaviourRules.React(major with {BestBehaviour=12},ctx,BehaviourReaction.MinorPositive,true)!.Behaviour;
        Assert.AreEqual(54m,minor.OverallBehaviour);Assert.AreEqual(12,minor.BestBehaviour);
        Assert.AreEqual(7,WorkerBehaviourRules.React(worker,ctx,BehaviourReaction.MinorPositive,true)!.Behaviour.BestBehaviour);
        Assert.AreEqual(0,WorkerBehaviourRules.React(worker,ctx,BehaviourReaction.MinorPositive,false)!.Behaviour.BestBehaviour);
        Assert.IsNull(WorkerBehaviourRules.React(worker,ctx,null,false));
        Assert.AreEqual(0m,WorkerBehaviourRules.React(worker with {OverallBehaviour=1},ctx,BehaviourReaction.MajorNegative,false)!.Behaviour.OverallBehaviour);
        Assert.AreEqual(100m,WorkerBehaviourRules.React(worker with {OverallBehaviour=99},ctx,BehaviourReaction.MajorPositive,true)!.Behaviour.OverallBehaviour);
        var values=new[]{0m,20m,20.01m,40m,40.01m,60m,60.01m,80m,80.01m,100m};
        CollectionAssert.AreEqual(new[]{.50m,.50m,.25m,.25m,0m,0m,-.25m,-.25m,-.50m,-.50m},
            values.Select(v=>WorkerBehaviourRules.NegativeIncidentModifier(worker with {OverallBehaviour=v},BehaviourIncidentCategory.ApplicableNegativeConduct)).ToArray());
        Assert.AreEqual(0m,WorkerBehaviourRules.NegativeIncidentModifier(worker with {OverallBehaviour=0},BehaviourIncidentCategory.LegitimateCreativeDisagreement));
    }
    [TestMethod]
    public void DisciplineAndAuthority()
    {
        CollectionAssert.AreEqual(Enum.GetValues<IncidentDisciplineAction>(),Enum.GetValues<IncidentSignificance>().Select(IncidentDisciplineRules.Standard).ToArray());
        CollectionAssert.AreEqual(new[]{0,0,1,1,2},Enumerable.Range(0,5).Select(IncidentDisciplineRules.EscalationLevels).ToArray());
        var history=new[]{new ComparableMisconduct("old",Date.AddDays(-90),10,true,true,false),
            new ComparableMisconduct("current",Date,10,true,true,false),new ComparableMisconduct("legit",Date,10,true,true,true),
            new ComparableMisconduct("stale",Date.AddDays(-91),10,true,true,false),new ComparableMisconduct("unconfirmed",Date,10,false,true,false)};
        Assert.AreEqual(1,IncidentDisciplineRules.PreviousComparable("current",Date,10,history));
        var context=new IncidentManagementContext(1,new ManagementContact(1,30,true,false),new ManagementContact(1,40,true,false),85m);
        Assert.AreEqual((decimal?).90m,IncidentDisciplineRules.AppropriateResponse(context));
        Assert.AreEqual((decimal?).60m,IncidentDisciplineRules.AppropriateResponse(context with {TalentRelations=null}));
        var all=Enum.GetValues<IncidentDisciplineAction>().ToHashSet();
        Assert.AreEqual((IncidentDisciplineAction?)IncidentDisciplineAction.FormalWarning,
            IncidentDisciplineRules.InappropriateResponse(IncidentDisciplineAction.SternWarning,all,.1m));
        Assert.AreEqual((IncidentDisciplineAction?)IncidentDisciplineAction.FinancialFine,
            IncidentDisciplineRules.InappropriateResponse(IncidentDisciplineAction.SternWarning,all,.9m));
        Assert.IsNull(IncidentDisciplineRules.InappropriateResponse(IncidentDisciplineAction.Termination,all,.1m));
        Assert.AreEqual((IncidentDisciplineAction?)IncidentDisciplineAction.FinancialFine,
            IncidentDisciplineRules.AttributeShift(IncidentDisciplineAction.SternWarning,all,new HashSet<int>{100},.1m));
        var decision=new IncidentDisciplineDecision("decision:1","incident:1",1,10,40,Date,IncidentSignificance.Exceptional,IncidentDisciplineAction.Suspension,true,true);
        var state=IncidentDisciplineRules.Empty();
        Assert.IsFalse(IncidentDisciplineRules.Commit(state,decision,context,all,true,false).Applied);
        var approved=IncidentDisciplineRules.Commit(state,decision,context,all,true,true);
        Assert.IsTrue(approved.Applied);
        Assert.IsFalse(IncidentDisciplineRules.Commit(approved.State,decision,context,all,true,true).Applied);
    }
    [TestMethod]
    public void CollectiveThresholdsAndSeparateFactors()
    {
        IndividualCollectiveReaction R(int id,IncidentReaction reaction,bool aware=true)=>new(id,true,aware,reaction);
        var votes=new[]{R(1,IncidentReaction.StrongApproval),R(2,IncidentReaction.MildApproval),R(3,IncidentReaction.Neutral),
            R(4,IncidentReaction.StrongApproval),R(4,IncidentReaction.StrongApproval),R(5,IncidentReaction.StrongDisapproval,false)};
        Assert.AreEqual((CollectiveDisciplineReaction?)CollectiveDisciplineReaction.StrongApproval,BackstageIncidentRules.CollectiveDiscipline(votes));
        Assert.IsNull(BackstageIncidentRules.CollectiveDiscipline(new[]{R(5,IncidentReaction.StrongApproval,false)}));
        Assert.AreEqual((CollectiveDisciplineReaction?)CollectiveDisciplineReaction.Neutral,
            BackstageIncidentRules.CollectiveDiscipline(new[]{R(1,IncidentReaction.MildDisapproval),R(2,IncidentReaction.Neutral),R(3,IncidentReaction.Neutral),R(4,IncidentReaction.Neutral)}));
        var incident=new IncidentRecord("event",Date,1,BackstageIncidentType.PhysicalAltercation,Opportunity().Participants,
            IncidentSignificance.Major,IncidentOutcome.Negative,IncidentMode.Active,IncidentStatus.InProgress);
        var state=IncidentEffectRules.RecordCollectiveIncident(BackstageFactorRules.Empty(1),incident,CollectiveImpact.Major,IncidentOutcome.Negative,"Actual conflict").State;
        var decision=new IncidentDisciplineDecision("decision","event",1,10,30,Date,IncidentSignificance.Major,IncidentDisciplineAction.FormalWarning,true,false);
        var committed=IncidentDisciplineRules.Commit(IncidentDisciplineRules.Empty(),decision,
            new(1,new(1,30,true,false),new(1,40,true,false),80),Enum.GetValues<IncidentDisciplineAction>().ToHashSet(),true,false).State;
        var combined=IncidentEffectRules.RecordCollectiveDiscipline(state,committed,"decision",votes,"Actual response").State;
        Assert.AreEqual(-2m,combined.Factors.Sum(f=>f.Points));
        Assert.AreEqual(-5m,combined.Factors.Where(f=>BackstageFactorRules.Active(f,Date.AddDays(14))).Sum(f=>f.Points));
        Assert.IsFalse(IncidentEffectRules.RecordCollectiveDiscipline(combined,committed,"decision",votes,"Actual response").Applied);
    }
    [TestMethod]
    public void PositiveOpportunityAndAllPolicyReductions()
    {
        var protectedWorker=WorkerBehaviourRules.Initialize(10) with {BestBehaviour=7};
        var positive=Opportunity() with {Type=BackstageIncidentType.SocialBonding,Category=OrganicIncidentCategory.PositiveSocial};
        Assert.AreEqual(.15m,BackstageIncidentRules.Probability(positive,Input() with {Initiator=protectedWorker}));
        var cases=new[]{
            (BackstageIncidentType.DrugViolation,BackstagePolicy.NoDrugs,.015m),
            (BackstageIncidentType.AlcoholViolation,BackstagePolicy.NoAlcohol,.015m),
            (BackstageIncidentType.SmokingViolation,BackstagePolicy.NoSmoking,.015m),
            (BackstageIncidentType.LateArrival,BackstagePolicy.ThreeHourArrival,.015m),
            (BackstageIncidentType.UnauthorizedDeparture,BackstagePolicy.StayUntilFinalMatch,.0075m),
            (BackstageIncidentType.DressCodeViolation,BackstagePolicy.DressCode,.0225m),
            (BackstageIncidentType.UnauthorizedGuest,BackstagePolicy.NoOutsidersAllowed,.0075m)};
        foreach(var (type,policy,expected) in cases)
        {
            var active=new BackstagePolicies(1,new HashSet<BackstagePolicy>{policy});
            Assert.AreEqual(expected,BackstageIncidentRules.Probability(Opportunity() with {Type=type,Category=OrganicIncidentCategory.RuleViolation},Input() with {Policies=active}));
            Assert.AreEqual(.05m,BackstageIncidentRules.Probability(Opportunity(),Input() with {Policies=active}));
        }
        Assert.AreEqual(50m,WorkerBehaviourRules.EnsureRecord(10,Array.Empty<WorkerBehaviour>()).OverallBehaviour);
    }
    [TestMethod]
    public void ActualLifecycleAndRelationshipOwner()
    {
        var op=Opportunity() with {ConfirmedSource=true};
        var generation=BackstageIncidentRules.Generate(BackstageIncidentRules.EmptyGeneration(),op,Input(),()=>throw new InvalidOperationException()).State;
        var record=new IncidentRecord(op.Origin,Date,1,op.Type,op.Participants,IncidentSignificance.Moderate,IncidentOutcome.Negative,IncidentMode.Active,IncidentStatus.Resolved);
        var initial=BackstageIncidentRules.EmptyLifecycle();
        var closed=BackstageIncidentRules.RecordLifecycle(initial,generation,"transition:1",record,true,false);
        Assert.IsTrue(closed.Applied);
        Assert.IsFalse(BackstageIncidentRules.RecordLifecycle(closed.State,generation,"transition:1",record,true,false).Applied);
        Assert.IsFalse(BackstageIncidentRules.RecordLifecycle(closed.State,generation,"transition:2",record with {Status=IncidentStatus.Unresolved},true,false).Applied);
        var relationship=WorkerRelationshipRules.Begin(WorkerRelationshipRules.Initialize(new RelationshipSeed(10,20,Personal:PersonalRelationship.Friendship)) with {PersonalProgress=35});
        var change=IncidentEffectRules.RelationshipProgress(record,relationship,RelationshipCategory.Personal,IncidentSignificance.Moderate,RelationshipDirection.Negative,true);
        Assert.AreEqual(30,change.State.Relationship.PersonalProgress);
        Assert.AreEqual(PersonalRelationship.Respect,change.State.Relationship.Personal);
        Assert.IsFalse(IncidentEffectRules.RelationshipProgress(record,change.State,RelationshipCategory.Personal,IncidentSignificance.Moderate,RelationshipDirection.Negative,true).Applied);
        var worker=WorkerBehaviourRules.Initialize(10);
        var first=IncidentEffectRules.ApplyBehaviour(IncidentEffectRules.Empty(),record,worker,new(10,1,1,"Warning"),BehaviourReaction.MinorNegative,false);
        var retry=IncidentEffectRules.ApplyBehaviour(first.Effects,record,first.OwnerState,new(10,1,1,"Warning"),BehaviourReaction.MinorNegative,false);
        Assert.AreEqual(49m,retry.OwnerState.OverallBehaviour);Assert.IsFalse(retry.Applied);
    }
    [TestMethod]
    public void PublicityAndGlobalCheckpoint()
    {
        CollectionAssert.AreEqual(new[]{0m,0m,.02m,.05m,.15m,.35m,.60m},Enum.GetValues<IncidentSignificance>().Select(BackstageIncidentRules.PublicityBase).ToArray());
        Assert.AreEqual(0m,BackstageIncidentRules.PublicityProbability(IncidentSignificance.Phenomenal,false,false));
        Assert.AreEqual(1m,BackstageIncidentRules.PublicityProbability(IncidentSignificance.Major,true,true));
        var key=new IncidentEffectKey("event",IncidentEffectPurpose.Relationship,null,10,20,"Personal");
        var first=IncidentEffectRules.Apply(IncidentEffectRules.Empty(),key,35,true,x=>x-5);
        var retry=IncidentEffectRules.Apply(first.Effects,key,first.OwnerState,true,x=>throw new InvalidOperationException());
        Assert.AreEqual(30,retry.OwnerState);Assert.IsFalse(retry.Applied);
    }
}
