using Microsoft.VisualStudio.TestTools.UnitTesting;
using PWR.Gameplay.Attributes;
using PWR.Gameplay.Backstage;
using PWR.Gameplay.ChildCompanies;
using PWR.Gameplay.Incidents;
using PWR.Gameplay.Management;
using PWR.Gameplay.Ratings;
using PWR.Gameplay.Workers;

namespace PWR.Tests;

[TestClass]
public sealed class SeniorStaffRulesTests
{
    private const SeniorStaffPosition A=SeniorStaffPosition.SeniorProducer,R=SeniorStaffPosition.SeniorReferee,T=SeniorStaffPosition.TravelOrganiser,S=SeniorStaffPosition.Stooge;
    private static readonly DateOnly Date=new(2026,12,16);
    private static IReadOnlySet<int> Ids(params int[] ids)=>ids.ToHashSet();
    private static SeniorStaffAppointments Empty()=>new(1,Array.Empty<SeniorStaffAppointment>());
    private static SeniorStaffConflictSnapshot Clear()=>new(new(1,Array.Empty<LockerRoomAppointment>()),null,null);
    private static SeniorStaffWorker Worker(int uid=1,int age=30,decimal respect=60m,params int[] ids)=>
        new(new(1,uid,age,respect,60m,60m,PrimaryPersonality.Professional,Ids(ids),true,true,false,true,true),
            70m,70m,75m,true,true,75m);
    private static SeniorStaffRoleEffect Role(SeniorStaffPosition p,decimal e=95m,int uid=1,bool present=true,bool available=true)=>
        new(1,uid,p,e,present,available);
    private static BackstagePolicies Policies(params BackstagePolicy[] policies)=>new(1,policies.ToHashSet());
    private static TravelArrangementEvidence Travel(TravelExpenseKind kind=TravelExpenseKind.OrganizedTransportation)=>
        new(1,1,10,"arrangement:1",kind,true);

    [TestMethod]
    public void EligibilityUsesExactEntryThresholdsAndRoleEnablement()
    {
        var w=Worker(1,30,60m,240,254,1);
        Assert.IsTrue(SeniorStaffAppointmentRules.CanApproach(1,A,w,Clear()));
        Assert.IsTrue(SeniorStaffAppointmentRules.CanApproach(1,R,w with {Worker=w.Worker with {Age=25,Respect=50m}},Clear()));
        Assert.IsFalse(SeniorStaffAppointmentRules.CanApproach(1,A,w with {ProducerRole=false},Clear()));
        Assert.IsFalse(SeniorStaffAppointmentRules.CanApproach(1,R,w with {RefereeRole=false},Clear()));
        Assert.IsFalse(SeniorStaffAppointmentRules.CanApproach(1,A,w with {Psychology=69.99m},Clear()));
        Assert.IsFalse(SeniorStaffAppointmentRules.CanApproach(1,A,w with {Experience=69.99m},Clear()));
        Assert.IsFalse(SeniorStaffAppointmentRules.CanApproach(1,R,w with {Refereeing=74.99m},Clear()));
        Assert.IsFalse(SeniorStaffAppointmentRules.CanApproach(1,A,w with {Worker=w.Worker with {Age=29}},Clear()));
        Assert.IsTrue(SeniorStaffAppointmentRules.CanApproach(1,T,Worker(1,21,0m,7),Clear()));
        Assert.IsTrue(SeniorStaffAppointmentRules.CanApproach(1,S,Worker(1,18,0m),Clear()));
        Assert.IsFalse(SeniorStaffAppointmentRules.CanApproach(1,R,Worker(1,25,100m,264),Clear()));
        Assert.IsFalse(SeniorStaffAppointmentRules.CanApproach(1,A,w with {Worker=w.Worker with {Personality=PrimaryPersonality.Bully}},Clear()));
        Assert.IsTrue(SeniorStaffAppointmentRules.CanApproach(1,S,w with {Worker=w.Worker with {Personality=PrimaryPersonality.Bully}},Clear()));
        Assert.AreEqual(21,SeniorStaffAppointmentRules.QualifyingCount(A,Ids(1,3,24,25,48,58,138,240,241,242,243,244,245,246,247,248,249,250,251,252,253,264,240)));
        Assert.AreEqual(19,SeniorStaffAppointmentRules.QualifyingCount(R,Ids(1,3,24,25,48,58,138,254,255,256,257,258,259,260,261,262,263,499,500,264)));
    }
    [TestMethod]
    public void OffersPreserveIncumbentsAndEnforceCompatibilityInBothDirections()
    {
        var accepted=SeniorStaffAppointmentRules.Offer(Empty(),Clear(),S,Worker(1,30,60m,130),true,Date,"offer:1",new HashSet<string>());
        Assert.IsTrue(accepted.Changed);
        var incumbent=accepted.Appointments;
        var refused=SeniorStaffAppointmentRules.Offer(incumbent,Clear(),S,Worker(2,30,60m,130),false,Date,"offer:2",new HashSet<string>());
        Assert.AreEqual(1,refused.Appointments.Slots.Single().WorkerUID);
        var leader=new LockerRoomAppointments(1,new[]{new LockerRoomAppointment(LockerRoomPosition.Leader,1,1,Date)});
        Assert.IsFalse(SeniorStaffAppointmentRules.CanApproach(1,S,Worker(1,30,65m,1),new(leader,null,null)));
        Assert.IsFalse(SeniorStaffAppointmentRules.CanApproach(1,S,Worker(),Clear() with {MoraleOfficerUID=1}));
        Assert.IsFalse(SeniorStaffAppointmentRules.CanApproach(1,S,Worker(),Clear() with {HeadOfTalentRelationsUID=1}));
        Assert.ThrowsExactly<InvalidOperationException>(()=>LockerRoomAppointmentRules.Appoint(Clear().LockerRoom,LockerRoomPosition.ChiefEnforcer,1,
            Worker(1,30,65m,79).Worker,true,Date,incumbent));
        var second=SeniorStaffAppointmentRules.Offer(incumbent,Clear(),A,Worker(1,30,65m,1),true,Date,"offer:3",new HashSet<string>());
        Assert.AreEqual(2,second.Appointments.Slots.Count);
    }
    [TestMethod]
    public void HiddenRefusalIsNotAnApproachFilterAndHasOneActualMoraleEvent()
    {
        var candidate=Worker(2,30,60m,130,131);
        Assert.IsTrue(SeniorStaffAppointmentRules.CanApproach(1,S,candidate,Clear()));
        Assert.AreEqual(60m,SeniorStaffAppointmentRules.CandidateEffectiveness(1,S,candidate,Clear(),50m,50m));
        var incumbent=new SeniorStaffAppointments(1,new[]{new SeniorStaffAppointment(S,1,Date)});
        var outcome=SeniorStaffAppointmentRules.Offer(incumbent,Clear(),S,candidate,true,Date,"actual:1",new HashSet<string>());
        Assert.IsFalse(outcome.Accepted);Assert.IsTrue(outcome.Processed);
        Assert.AreEqual(1,outcome.Appointments.Slots.Single().WorkerUID);
        Assert.AreEqual(-5m,outcome.RefusalMorale!.BaseInfluence);
        Assert.AreEqual(IncidentSignificance.Moderate,outcome.RefusalMorale.Significance);
        Assert.AreEqual(30m,outcome.RefusalMorale.DurationDays!.Value);
        Assert.IsNull(SeniorStaffAppointmentRules.Offer(incumbent,Clear(),S,candidate,true,Date,"actual:1",new HashSet<string>{"actual:1"}).RefusalMorale);
    }
    [TestMethod]
    public void RetentionSeparatesTemporarySkillDropAndAbsenceFromLossOfEligibility()
    {
        var state=new SeniorStaffAppointments(1,new[]{new SeniorStaffAppointment(A,1,Date),new SeniorStaffAppointment(S,1,null)});
        var w=Worker(1,30,15m,1) with {Psychology=20m,Experience=20m};
        w=w with {Worker=w.Worker with {Available=false,Present=false}};
        Assert.AreEqual(2,SeniorStaffAppointmentRules.Maintain(state,Clear(),new Dictionary<int,SeniorStaffWorker>{{1,w}}).Slots.Count);
        Assert.AreEqual(S,SeniorStaffAppointmentRules.Maintain(state,Clear(),new Dictionary<int,SeniorStaffWorker>{{1,w with {ProducerRole=false}}}).Slots.Single().Position);
        Assert.AreEqual(A,SeniorStaffAppointmentRules.Maintain(state,Clear(),new Dictionary<int,SeniorStaffWorker>{{1,w with {Worker=w.Worker with {Attributes=Ids(1,131)}}}}).Slots.Single().Position);
    }
    [TestMethod]
    public void EffectivenessExamplesAndMandatoryAuthoritativeInputs()
    {
        var w=Worker(1,30,90m,1,24,25,48,58) with {Psychology=95m,Experience=95m,Refereeing=95m,OverallBehaviour=95m};
        Assert.AreEqual(94.5m,SeniorStaffAppointmentRules.Effectiveness(A,w,85m));
        Assert.AreEqual(94.5m,SeniorStaffAppointmentRules.Effectiveness(R,w,85m));
        var travel=w with {Worker=w.Worker with {Attributes=Ids(1,3,7,10,24)}};
        Assert.AreEqual(97.25m,SeniorStaffAppointmentRules.Effectiveness(T,travel,90m));
        Assert.ThrowsExactly<InvalidOperationException>(()=>SeniorStaffAppointmentRules.Effectiveness(T,travel with {OverallBehaviour=null},90m));
        var stooge=w with {Worker=w.Worker with {Attributes=Ids(7,48,74,130)}};
        Assert.AreEqual(100m,SeniorStaffAppointmentRules.StoogeSuitability(stooge.Worker.Attributes));
        Assert.AreEqual(95m,SeniorStaffAppointmentRules.Effectiveness(S,stooge,90m,95m));
        Assert.ThrowsExactly<InvalidOperationException>(()=>SeniorStaffAppointmentRules.Effectiveness(S,stooge,90m));
        Assert.AreEqual(0m,SeniorStaffAppointmentRules.StoogeSuitability(Ids(43,449,479)));
    }
    [TestMethod]
    public void OrdinaryWorkloadReliefUsesExistingLossBeforeSkillAndMorale()
    {
        Assert.AreEqual(65m,MatchStaffRules.WorkloadEffective(80m,100m,160m,.25m));
        var producer=new ProducerStats(2,80m,80m,80m,180m);
        var actual=MatchStaffRules.Producer(producer,15m,supervisor:Role(A));
        Assert.AreEqual(65m,actual.EffectiveAbility);
        Assert.AreEqual(5m,actual.WorkloadRelief);
        Assert.AreEqual(60m,MatchStaffRules.Producer(producer,15m,supervisor:Role(A,present:false)).EffectiveAbility);
        Assert.AreEqual(0m,MatchStaffRules.Producer(producer with {PreviousAssignedMinutes=0m},15m,supervisor:Role(A)).WorkloadRelief);
        var referee=new RefereeStats(2,80m,true,50m,210m);
        Assert.AreEqual(65m,MatchStaffRules.Referee(referee,15m,supervisor:Role(R)).EffectiveAbility);
        Assert.AreEqual(60m,MatchStaffRules.Referee(referee with {RefereeRole=false},15m,supervisor:Role(R)).EffectiveAbility);
        Assert.AreEqual(.20m,SeniorStaffOperationsRules.WorkloadReduction(Role(A,80.1m),A));
        Assert.AreEqual(.75m,SeniorStaffOperationsRules.MentorshipModifier(Role(R),R,true));
        Assert.AreEqual(0m,SeniorStaffOperationsRules.MentorshipModifier(Role(R),R,false));
    }
    [TestMethod]
    public void TravelCostsApplyOnlyToActualOrganizedWorkAndNotContractEntitlement()
    {
        var policies=Policies(BackstagePolicy.TransportationOrganized);
        var adjustment=SeniorStaffOperationsRules.Expense(policies,Role(T,present:false),Travel(),TravelExpenseKind.OrganizedTransportation,20000m);
        Assert.AreEqual(16000m,adjustment.Adjusted);Assert.AreEqual(4000m,adjustment.Savings);
        Assert.AreEqual(22000m,SeniorStaffOperationsRules.Expense(policies,Role(T,40m),Travel(),TravelExpenseKind.OrganizedTransportation,20000m).Adjusted);
        Assert.AreEqual(20000m,SeniorStaffOperationsRules.Expense(policies,Role(T),Travel(),TravelExpenseKind.FixedContractPayment,20000m).Adjusted);
        Assert.AreEqual(20000m,SeniorStaffOperationsRules.Expense(Policies(BackstagePolicy.TransportationPaid),Role(T),Travel(),TravelExpenseKind.OrganizedTransportation,20000m).Adjusted);
        Assert.AreEqual(20000m,SeniorStaffOperationsRules.Expense(policies,Role(T),Travel() with {CompletedWhileAvailable=false},TravelExpenseKind.OrganizedTransportation,20000m).Adjusted);
        Assert.AreEqual(1500m,SeniorStaffOperationsRules.TravelNetBenefit(10000m,95m,5000m));
    }
    [TestMethod]
    public void TravelIncidentModifierPreservesUnavoidableEventsAndImmunity()
    {
        var policies=Policies(BackstagePolicy.TransportationOrganized);
        Assert.AreEqual(.12m,SeniorStaffOperationsRules.TravelIncident(policies,Role(T),Travel(),TravelDifficulty.AvoidableDelay,true,true,.20m,10));
        Assert.AreEqual(.20m,SeniorStaffOperationsRules.TravelIncident(policies,Role(T),Travel(),TravelDifficulty.SevereWeather,true,false,.20m));
        Assert.AreEqual(.20m,SeniorStaffOperationsRules.TravelIncident(policies,Role(T),Travel(),TravelDifficulty.MissedArrangedTransportation,true,false,.20m));
        Assert.AreEqual(0m,SeniorStaffOperationsRules.TravelIncident(policies,Role(T,40m),Travel(),TravelDifficulty.AvoidableDelay,false,true,.20m));
    }
    [TestMethod]
    public void AtmosphereOnlyUsesStrongestInternalContributionAndNegativeWinsTie()
    {
        var policies=Policies(BackstagePolicy.TransportationOrganized);
        var roles=new[]{Role(A,75m),Role(R,95m),Role(T,95m,2),Role(S,100m,3)};
        var result=SeniorStaffOperationsRules.Atmosphere(1,BackstageView.EntireRoster,null,policies,Ids(1,2,3),roles,Array.Empty<TravelArrangementEvidence>());
        Assert.AreEqual(4m,result.Total);
        Assert.AreEqual(2,result.Terms.Count);
        Assert.AreEqual(6m,SeniorStaffOperationsRules.Atmosphere(1,BackstageView.EntireRoster,null,policies,Ids(1,2,3),
            new[]{Role(A,95,1),Role(R,95,2),Role(T,95,3)},Array.Empty<TravelArrangementEvidence>()).Total);
        Assert.AreEqual(-2m,SeniorStaffOperationsRules.Atmosphere(1,BackstageView.EntireRoster,null,policies,Ids(1),
            new[]{Role(A,50m),Role(R,95m)},Array.Empty<TravelArrangementEvidence>()).Total);
    }
    [TestMethod]
    public void CompletedAbsentTravelWorkDoesNotAddPersonalityOrRelationshipToTonight()
    {
        var workers=new[]{new BackstageWorker(1,"Organizer",true,false,PrimaryPersonality.PeoplePerson,55m,null),
            new BackstageWorker(2,"Referee",true,true,null,55m,null)};
        var policies=Policies(BackstagePolicy.TransportationOrganized);
        var input=new AtmosphereInput(1,Date,BackstageView.TonightsAttendees,10,workers,Array.Empty<BackstageRelationship>(),
            BackstageFactorRules.Empty(1),policies,SeniorStaffRoles:new[]{Role(T,95m,1,false),Role(R,95m,2)},TravelArrangements:new[]{Travel()});
        var result=BackstageManagementRules.Evaluate(input,_=>throw new InvalidOperationException());
        Assert.AreEqual(0m,result.PersonalityTotal);Assert.AreEqual(4m,result.OtherFactorTotal);
        Assert.AreEqual(60m,result.Rating);
        Assert.AreEqual(58m,BackstageManagementRules.Evaluate(input with {TravelArrangements=Array.Empty<TravelArrangementEvidence>()},_=>throw new InvalidOperationException()).Rating);
        Assert.AreEqual(62m,BackstageManagementRules.Evaluate(input with
        {LockerRoomRoles=new[]{new LockerRoomRoleEffect(1,2,LockerRoomPosition.Leader,95m,true,true)}},_=>throw new InvalidOperationException()).Rating);
    }
    [TestMethod]
    public void WagesUseSharedAdditiveScopeAndDoNotMutateContracts()
    {
        var state=new SeniorStaffAppointments(1,new[]{new SeniorStaffAppointment(A,1,Date),new SeniorStaffAppointment(R,1,Date)});
        Assert.AreEqual(6500m,ManagementAppointmentWageRules.WageDemand(5000m,1,1,seniorStaff:state));
        Assert.AreEqual(5000m,ManagementAppointmentWageRules.WageDemand(5000m,2,1,seniorStaff:state));
        Assert.AreEqual(8250m,ManagementAppointmentWageRules.WageDemand(5000m,1,1,relations:new(1,1),
            seniorStaff:SeniorStaffAppointmentRules.Remove(state,R)));
        Assert.AreEqual(5000m,ManagementAppointmentWageRules.WageDemand(5000m,1,1,seniorStaff:Empty()));
    }
    [TestMethod]
    public void StoogeDiscoveryAndAccuracyAreSeparateAndOriginDeduplicated()
    {
        var stooge=Role(S,95m);
        var development=new StoogeDevelopment(1,"incident:1:revision:1",StoogeDevelopmentKind.Dissatisfaction,true,false,true);
        var none=new HashSet<string>();
        Assert.AreEqual(.90m,SeniorStaffIncidentRules.DiscoveryProbability(95m));
        Assert.AreEqual(.30m,SeniorStaffIncidentRules.DiscoveryProbability(50.01m));
        Assert.AreEqual(.95m,SeniorStaffIncidentRules.AccuracyProbability(Ids(1,36,106),false,false));
        Assert.AreEqual(.10m,SeniorStaffIncidentRules.AccuracyProbability(Ids(27,74,105,477),true,true));
        Assert.AreEqual(.75m,SeniorStaffIncidentRules.AccuracyProbability(Ids(130,105,477),false,false));
        var miss=SeniorStaffIncidentRules.Evaluate(stooge,development,none,Ids(),false,false,.95m,null);
        Assert.IsTrue(miss.Processed);Assert.IsFalse(miss.Discovered);Assert.IsNull(miss.Accurate);
        var accurate=SeniorStaffIncidentRules.Evaluate(stooge,development,none,Ids(),false,false,.89m,.70m);
        Assert.AreEqual(StoogeReportOutcome.Accurate,accurate.Outcome!.Value);
        Assert.IsFalse(SeniorStaffIncidentRules.Evaluate(stooge,development,new HashSet<string>{development.RevisionOrigin},Ids(),false,false,0m,0m).Processed);
        Assert.IsFalse(SeniorStaffIncidentRules.CanDiscover(stooge,development with {Kind=StoogeDevelopmentKind.HiddenStatistics},none));
        Assert.IsFalse(SeniorStaffIncidentRules.CanDiscover(stooge,development with {OrdinarilyReportedOrKnown=true},none));
        Assert.ThrowsExactly<InvalidOperationException>(()=>SeniorStaffIncidentRules.Evaluate(stooge,development,none,Ids(),false,false,0m,.90m));
        var inaccurate=SeniorStaffIncidentRules.Evaluate(stooge,development,none,Ids(),false,false,0m,.90m,()=>StoogeReportOutcome.Misleading);
        Assert.AreEqual(StoogeReportOutcome.Misleading,inaccurate.Outcome!.Value);
        var state=new SeniorStaffAppointments(1,new[]{new SeniorStaffAppointment(S,1,Date)});
        var report=SeniorStaffIncidentRules.PrivateReport(state,new(1,2,1,"Source"),inaccurate,"A concern about recent booking was alleged.");
        Assert.AreEqual(2,report.RecipientUID);Assert.IsFalse(report.Body.Contains("Misleading"));
        Assert.ThrowsExactly<ArgumentException>(()=>SeniorStaffIncidentRules.PrivateReport(state,new(1,2,1,"Source"),
            inaccurate with {CompanyUID=2},"A concern."));
    }
    [TestMethod]
    public void StoogeExposureUsesExistingTemporaryFactorsOnceAndSurvivesRemoval()
    {
        var factors=BackstageFactorRules.Empty(1);
        Assert.IsFalse(BackstageFactorRules.RecordStoogeExposure(factors,"e:1",Date,true,StoogeExposure.Unknown).Applied);
        var exposure=BackstageFactorRules.RecordStoogeExposure(factors,"e:2",Date,true,StoogeExposure.DiscoveredReporting);
        Assert.IsTrue(exposure.Applied);Assert.AreEqual(-3m,exposure.State.Factors.Single().Points);
        Assert.AreEqual(Date.AddDays(14),exposure.State.Factors.Single().Expires!.Value);
        Assert.IsFalse(BackstageFactorRules.RecordStoogeExposure(exposure.State,"e:2",Date,true,StoogeExposure.ExposedManipulating).Applied);
        Assert.AreEqual(-10m,BackstageFactorRules.StoogeExposureTerms(StoogeExposure.ExposedManipulating).Points);
    }
    [TestMethod]
    public void MoraleUsesSharedReactionsAndExistingPoliticalExclusionImmunity()
    {
        Assert.AreEqual(14m,SeniorStaffIncidentRules.Morale(SeniorStaffMoraleReaction.ProducerAdvice).Duration);
        Assert.AreEqual(-20m,SeniorStaffIncidentRules.Morale(SeniorStaffMoraleReaction.DeliberatelyTargeted).Influence);
        Assert.IsNull(SeniorStaffIncidentRules.MoraleEvent("e:1","Report","Betrayal",SeniorStaffMoraleReaction.Betrayal,Date,true,true,false,true));
        var excluded=SeniorStaffIncidentRules.MoraleEvent("e:2","Exclusion","Unhappy about selection",SeniorStaffMoraleReaction.ExclusionRival,Date,true,true,true,false);
        Assert.AreEqual(0m,AttributeEffectRules.MoraleChange(Ids(479),excluded!.BaseInfluence,excluded.Reason,excluded.AdditionalReasons));
        Assert.IsNull(SeniorStaffIncidentRules.AppointmentReaction("e:3","Appointment","Recognition",InformalMoraleReaction.AppointmentRecognition,Date,true,true,true,false));
    }
    [TestMethod]
    public void AiUsesApprovedRelativeTermsAndUnresolvedCompositionIsExplicit()
    {
        Assert.AreEqual(.45m,SeniorStaffAiRules.BaseProbability(CompanySize.National,A));
        Assert.AreEqual(.40m,SeniorStaffAiRules.BaseProbability(CompanySize.Global,S));
        Assert.IsNull(SeniorStaffAiRules.MonthlyAssessment(Empty(),R,CompanySize.Regional,false,new(true,1,StaffWorkloadNeed.None),Ids()));
        Assert.AreEqual(.10m,SeniorStaffAiRules.MonthlyAssessment(Empty(),R,CompanySize.Regional,false,new(true,2,StaffWorkloadNeed.None),Ids())!.Value);
        Assert.AreEqual(.40m,SeniorStaffAiRules.MonthlyAssessment(Empty(),S,CompanySize.Regional,false,new(true,Atmosphere:AtmosphereClassification.Toxic),Ids())!.Value);
        Assert.IsNull(SeniorStaffAiRules.MonthlyAssessment(Empty(),T,CompanySize.Global,false,new(true,OrganizedTravel:false),Ids()));
        Assert.AreEqual(.95m,SeniorStaffAiRules.MonthlyAssessment(Empty(),T,CompanySize.Global,false,new(true,OrganizedTravel:true,NetTravelBenefit:1500m),Ids(103))!.Value);
        Assert.ThrowsExactly<InvalidOperationException>(()=>SeniorStaffAiRules.MonthlyAssessment(Empty(),A,CompanySize.Global,false,new(true,7,StaffWorkloadNeed.Recurring),Ids(99)));
        Assert.AreEqual(SeniorStaffCandidatePreference.HighlyPreferred,SeniorStaffAiRules.CandidatePreference(80.1m));
        var incumbent=new SeniorStaffAppointment(R,1,Date);
        Assert.IsFalse(SeniorStaffAiRules.OrdinaryReplacement(incumbent,Date.AddDays(89),70m,85m,true,true,true)!.Value);
        Assert.IsTrue(SeniorStaffAiRules.OrdinaryReplacement(incumbent,Date.AddDays(90),70m,85m,true,true,true)!.Value);
        Assert.IsNull(SeniorStaffAiRules.OrdinaryReplacement(incumbent with {Started=null},Date.AddDays(90),70m,85m,true,true,true));
    }
    [TestMethod]
    public void SeniorProducerInfluenceUsesNewRoleNameWithoutChangingContribution()
    {
        var role=Role(SeniorStaffPosition.SeniorProducer);
        var result=SeniorStaffOperationsRules.Atmosphere(1,BackstageView.EntireRoster,null,Policies(),Ids(1),
            new[]{role},Array.Empty<TravelArrangementEvidence>());
        Assert.AreEqual(2m,result.Total);
        Assert.AreEqual(SeniorStaffPosition.SeniorProducer,result.Terms.Single().Position);
        StringAssert.Contains(result.Terms.Single().Notice.Description,"Senior Producer");
    }
}
