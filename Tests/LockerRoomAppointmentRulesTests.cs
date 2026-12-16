using Microsoft.VisualStudio.TestTools.UnitTesting;
using PWR.Gameplay.Attributes;
using PWR.Gameplay.Backstage;
using PWR.Gameplay.ChildCompanies;
using PWR.Gameplay.Incidents;
using PWR.Gameplay.Management;
using PWR.Gameplay.Morale;
using PWR.Gameplay.Workers;

namespace PWR.Tests;

[TestClass]
public sealed class LockerRoomAppointmentRulesTests
{
    private static readonly DateOnly Date=new(2026,12,16);
    private const LockerRoomPosition L=LockerRoomPosition.Leader,E=LockerRoomPosition.ChiefEnforcer;
    private static LockerRoomAppointments Empty()=>new(1,Array.Empty<LockerRoomAppointment>());
    private static LockerRoomWorker Worker(int uid=1,int age=25,decimal respect=65m,params int[] ids)=>
        new(1,uid,age,respect,95m,90m,PrimaryPersonality.Mediator,ids.ToHashSet(),true,true,false,true,true);
    private static LockerRoomRoleEffect Role(int uid,LockerRoomPosition p,decimal value,bool present=true,bool available=true)=>
        new(1,uid,p,value,present,available);
    private static IReadOnlySet<int> Ids(params int[] ids)=>ids.ToHashSet();
    private static LockerRoomAppointments Dual()=>LockerRoomAppointmentRules.Appoint(
        LockerRoomAppointmentRules.Appoint(Empty(),L,1,Worker(1,25,65,25),true,Date),E,1,Worker(1,25,65,25),true,Date);

    [TestMethod]
    public void EligibilityUsesExactAgeRespectCompanyAndAttributesNotWrestlingStatus()
    {
        Assert.IsTrue(LockerRoomAppointmentRules.Eligible(1,L,Worker(1,25,65,1)));
        Assert.IsTrue(LockerRoomAppointmentRules.Eligible(1,E,Worker(1,25,60,79)));
        Assert.IsFalse(LockerRoomAppointmentRules.Eligible(1,L,Worker(1,24,100,1)));
        Assert.IsFalse(LockerRoomAppointmentRules.Eligible(1,L,Worker(1,25,64.99m,1)));
        Assert.IsFalse(LockerRoomAppointmentRules.Eligible(1,E,Worker(1,25,59.99m,79)));
        Assert.IsFalse(LockerRoomAppointmentRules.Eligible(1,E,Worker(1,25,100,1)));
        Assert.IsFalse(LockerRoomAppointmentRules.Eligible(1,L,Worker()));
        Assert.IsFalse(LockerRoomAppointmentRules.Eligible(1,L,Worker(1,25,100,1) with {Contracted=false}));
        Assert.IsFalse(LockerRoomAppointmentRules.Eligible(2,L,Worker(1,25,100,1)));
        foreach(var p in new[]{PrimaryPersonality.Troublemaker,PrimaryPersonality.Agitator,PrimaryPersonality.Bully,
            PrimaryPersonality.Wild,PrimaryPersonality.Scumbag})
            Assert.IsFalse(LockerRoomAppointmentRules.Eligible(1,L,Worker(1,25,100,25) with {Personality=p}));
        Assert.IsTrue(LockerRoomAppointmentRules.Eligible(1,L,Worker(1,25,65,25,62,449)));
        Assert.AreEqual(9,LockerRoomAppointmentRules.QualifyingCount(L,Ids(1,3,7,24,25,34,36,61,138,72,79)));
        Assert.AreEqual(5,LockerRoomAppointmentRules.QualifyingCount(E,Ids(1,3,7,24,25,34,36,61,138,72,79)));
    }
    [TestMethod]
    public void SlotsValidateReplacementConsentCapacityAndDualRoles()
    {
        var state=Dual();
        Assert.AreEqual(2,state.Slots.Count);
        var refused=LockerRoomAppointmentRules.Appoint(state,L,1,Worker(2,25,90,25),false,Date.AddDays(1));
        Assert.AreEqual(1,refused.Slots.Single(s=>s.Position==L).WorkerUID);
        Assert.ThrowsExactly<InvalidOperationException>(()=>LockerRoomAppointmentRules.Appoint(state,L,2,Worker(1,25,80,25),true,Date));
        var replaced=LockerRoomAppointmentRules.Appoint(state,L,1,Worker(2,25,90,25),true,Date.AddDays(1));
        Assert.AreEqual(2,replaced.Slots.Single(s=>s.Position==L).WorkerUID);
        Assert.AreEqual(1,replaced.Slots.Single(s=>s.Position==E).WorkerUID);
        Assert.ThrowsExactly<InvalidOperationException>(()=>LockerRoomAppointmentRules.Appoint(state,L,6,Worker(3,25,90,25),true,Date));
        Assert.ThrowsExactly<InvalidOperationException>(()=>LockerRoomAppointmentRules.Appoint(state,E,4,Worker(3,25,90,25),true,Date));
        Assert.AreEqual(Date,LockerRoomAppointmentRules.Appoint(state,L,1,Worker(1,25,65,25),true,Date.AddDays(3)).Slots.Single(s=>s.Position==L).Started!.Value);
    }
    [TestMethod]
    public void DynamicQualificationDoesNotTreatAbsenceOrRespectAsRemoval()
    {
        var state=Dual();
        var absent=Worker(1,25,30,25) with {Present=false,Available=false};
        var kept=LockerRoomAppointmentRules.Maintain(state,new Dictionary<int,LockerRoomWorker>{{1,absent}});
        Assert.AreEqual(2,kept.Slots.Count);
        var effects=LockerRoomAppointmentRules.Effects(kept,new Dictionary<int,LockerRoomWorker>{{1,absent}},_=>50m);
        Assert.IsTrue(effects.All(x=>!x.Present));
        var onlyLeader=absent with {Attributes=Ids(1)};
        Assert.AreEqual(L,LockerRoomAppointmentRules.Maintain(state,new Dictionary<int,LockerRoomWorker>{{1,onlyLeader}}).Slots.Single().Position);
        Assert.AreEqual(0,LockerRoomAppointmentRules.Maintain(state,new Dictionary<int,LockerRoomWorker>{{1,absent with {Personality=PrimaryPersonality.Bully}}}).Slots.Count);
        Assert.AreEqual(0,LockerRoomAppointmentRules.Maintain(state,new Dictionary<int,LockerRoomWorker>{{1,absent with {PermanentlyDeparted=true}}}).Slots.Count);
        Assert.ThrowsExactly<InvalidOperationException>(()=>LockerRoomAppointmentRules.Maintain(state,new Dictionary<int,LockerRoomWorker>()));
    }
    [TestMethod]
    public void DerivedEffectivenessAndSeparateSharedRelationshipSuitability()
    {
        Assert.AreEqual(60m,LockerRoomAppointmentRules.Effectiveness(L,Worker(1,25,65,1),50));
        Assert.AreEqual(84m,LockerRoomAppointmentRules.Effectiveness(L,Worker(1,25,90,1,25,34),80));
        Assert.AreEqual(86.5m,LockerRoomAppointmentRules.Effectiveness(E,Worker(1,25,95,25,34,72),70));
        Assert.AreEqual(50m,BackstageRelationshipSuitabilityRules.Mean(Array.Empty<(int,decimal)>()));
        Assert.AreEqual(95m,BackstageRelationshipSuitabilityRules.ClassificationScore(RelationshipCategory.Professional,3));
        Assert.AreEqual(20m,BackstageRelationshipSuitabilityRules.ClassificationScore(RelationshipCategory.Personal,7));
        Assert.AreEqual(55m,BackstageRelationshipSuitabilityRules.Mean(new[]{(2,90m),(3,20m)}));
        Assert.ThrowsExactly<ArgumentException>(()=>BackstageRelationshipSuitabilityRules.Mean(new[]{(2,90m),(2,20m)}));
        Assert.AreEqual(3m,LockerRoomAppointmentRules.Contribution(L,80.1m));
    }
    [TestMethod]
    public void AtmosphereRanksSeparateSignsAndDeduplicatesDualRolesBeforeRanking()
    {
        var all=new[]{Role(1,L,95),Role(2,L,85),Role(3,L,75),Role(4,L,65),Role(5,L,55),
            Role(6,E,95),Role(7,E,85),Role(8,E,75)};
        var result=LockerRoomAppointmentRules.Atmosphere(1,all,Ids(1,2,3,4,5,6,7,8));
        Assert.AreEqual(7.5m,result.Leaders);Assert.AreEqual(3m,result.Enforcers);Assert.AreEqual(10.5m,result.Total);
        Assert.AreEqual(13.9m,LockerRoomAppointmentRules.Atmosphere(1,all.Select(r=>r with {Effectiveness=100m}),Ids(1,2,3,4,5,6,7,8)).Total);
        var mixed=new[]{Role(1,L,80),Role(2,L,70),Role(3,L,40),Role(4,L,50),Role(1,E,100),Role(5,E,100),Role(2,E,40)};
        var overlap=LockerRoomAppointmentRules.Atmosphere(1,mixed,Ids(1,2,3,4,5));
        // UID 1 tie -> Leader. UID 2 Enforcer magnitude 2 > Leader 1.
        Assert.AreEqual(-2.5m,overlap.Leaders);Assert.AreEqual(0m,overlap.Enforcers);
        Assert.AreEqual(0m,LockerRoomAppointmentRules.Atmosphere(1,all,Ids()).Total);
    }
    [TestMethod]
    public void BackstageViewAddsDerivedTermsOnceAndNeverWritesTemporaryFactors()
    {
        var workers=new[]{new BackstageWorker(1,"A",true,false,null,55m,null),new BackstageWorker(2,"B",true,true,null,55m,null)};
        var input=new AtmosphereInput(1,Date,BackstageView.EntireRoster,null,workers,Array.Empty<BackstageRelationship>(),
            BackstageFactorRules.Empty(1),new(1,new HashSet<BackstagePolicy>()),new[]{Role(1,L,100,false),Role(2,E,100)},
            new HeadOfTalentRelationsInfluence(1,2,3m,"Management is helping backstage."));
        var roster=BackstageManagementRules.Evaluate(input,_=>throw new InvalidOperationException());
        Assert.AreEqual(64m,roster.Rating);Assert.AreEqual(9m,roster.OtherFactorTotal);Assert.AreEqual(0,roster.ActiveFactors.Count);
        var show=BackstageManagementRules.Evaluate(input with {View=BackstageView.TonightsAttendees,ScheduleUID=1},_=>throw new InvalidOperationException());
        Assert.AreEqual(60m,show.Rating);Assert.AreEqual(0,input.Factors.Factors.Count);
        Assert.AreEqual(64m,BackstageManagementRules.Evaluate(input,_=>throw new InvalidOperationException()).Rating);
    }
    [TestMethod]
    public void WagesAddAllCompatibleAppointmentsForActualEmployerOnly()
    {
        var single=LockerRoomAppointmentRules.Remove(Dual(),E,1);
        Assert.AreEqual(5250m,ManagementAppointmentWageRules.WageDemand(5000,1,1,single));
        Assert.AreEqual(5500m,ManagementAppointmentWageRules.WageDemand(5000,1,1,Dual()));
        Assert.AreEqual(8000m,ManagementAppointmentWageRules.WageDemand(5000,1,1,Dual(),relations:new(1,1)));
        Assert.AreEqual(5000m,ManagementAppointmentWageRules.WageDemand(5000,2,1,Dual(),new(1,1,1,1),new(1,1)));
        Assert.AreEqual(7250m,TalentDevelopmentRules.WageDemand(5000,new(1,1,1,1),1));
        Assert.AreEqual(10250m,ManagementAppointmentWageRules.WageDemand(5000,1,1,Dual(),new(1,1,1,1),new(1,1)));
    }
    [TestMethod]
    public void PreventionUsesOnlyStrongestAvailableUninvolvedRole()
    {
        var roles=new[]{Role(1,E,95),Role(2,E,85),Role(3,L,95),Role(4,L,85,false)};
        Assert.AreEqual(.15m,LockerRoomInteractionRules.Prevent(1,.20m,PreventableConduct.BackstageArgument,roles,Ids()));
        Assert.AreEqual(.16m,LockerRoomInteractionRules.Prevent(1,.20m,PreventableConduct.BackstageArgument,roles,Ids(1)));
        Assert.AreEqual(.20m,LockerRoomInteractionRules.Prevent(1,.20m,PreventableConduct.InjuryOrIllness,roles,Ids()));
        Assert.AreEqual(0m,LockerRoomInteractionRules.Prevent(1,0m,PreventableConduct.BackstageArgument,roles,Ids()));
        Assert.AreEqual(.20m,LockerRoomInteractionRules.Prevent(1,.20m,PreventableConduct.PhysicalAltercation,roles,Ids(1,2)));
    }
    [TestMethod]
    public void InterventionSuccessIsConditionalAndDualRoleUsesIncidentResponsibility()
    {
        var roles=new[]{Role(1,L,95),Role(1,E,95),Role(2,L,95)};
        var selected=LockerRoomInteractionRules.InterventionRole(1,1,InterventionConduct.PhysicalAltercation,roles,Ids());
        Assert.AreEqual(E,selected!.Position);
        Assert.AreEqual(.6175m,LockerRoomInteractionRules.ConditionalSuccess(selected,InterventionConduct.PhysicalAltercation,IncidentSignificance.Major));
        Assert.AreEqual(.463125m,LockerRoomInteractionRules.ConditionalSuccess(roles[2],InterventionConduct.PhysicalAltercation,IncidentSignificance.Major));
        Assert.IsNull(LockerRoomInteractionRules.InterventionRole(1,1,InterventionConduct.PersonalArgument,roles,Ids(1)));
        Assert.IsTrue(LockerRoomInteractionRules.Resolve(InterventionOutcome.Successful,true).ReferToFormalManagement);
        Assert.IsTrue(LockerRoomInteractionRules.Resolve(InterventionOutcome.Negative,false).MayWorsenConflict);
    }
    [TestMethod]
    public void CourtIsPossibleWithoutAppointmentAndCannotReplaceFormalDiscipline()
    {
        Assert.IsTrue(LockerRoomInteractionRules.CourtEligible(CourtConduct.MinorPracticalJoke,IncidentSignificance.Moderate));
        Assert.IsFalse(LockerRoomInteractionRules.CourtEligible(CourtConduct.Harassment,IncidentSignificance.Minor));
        Assert.IsFalse(LockerRoomInteractionRules.CourtEligible(CourtConduct.Etiquette,IncidentSignificance.Significant));
        var worker=Worker(1,25,90,25,72);
        var ordinary=LockerRoomInteractionRules.Judge(1,worker,true,70m,Empty(),Ids());
        Assert.AreEqual(89.5m,ordinary!.Suitability);Assert.AreEqual(0m,ordinary.AppointmentModifier);
        var dual=LockerRoomInteractionRules.Judge(1,worker,true,70m,Dual(),Ids());
        Assert.AreEqual(.50m,dual!.AppointmentModifier);Assert.AreEqual(.50m,dual.AttributeModifier);
        Assert.IsNull(LockerRoomInteractionRules.Judge(1,worker,true,70m,Dual(),Ids(1)));
        Assert.IsTrue(LockerRoomInteractionRules.CourtRefersToManagement(CourtOutcome.ReferralToManagement));
    }
    [TestMethod]
    public void MentorshipUsesExistingProbabilityAndManagementRoutingHasNoInformalAuthority()
    {
        var mentor=Worker(1,30,90,25);var protege=Worker(2,22,60,60);
        Assert.IsTrue(LockerRoomInteractionRules.MentorshipEligible(1,mentor,protege,false,false,false,false));
        Assert.IsFalse(LockerRoomInteractionRules.MentorshipEligible(1,mentor,protege,true,false,false,false));
        Assert.IsFalse(LockerRoomInteractionRules.MentorshipEligible(1,mentor,protege,false,true,false,false));
        Assert.IsFalse(LockerRoomInteractionRules.MentorshipEligible(1,mentor,protege,false,false,true,false));
        var modifier=LockerRoomInteractionRules.MentorshipModifier(1,1,new[]{Role(1,L,95),Role(1,E,95)});
        Assert.AreEqual(.75m,modifier);Assert.AreEqual(.35m,LockerRoomInteractionRules.MentorshipProbability(.20m,modifier));
        Assert.AreEqual(InformalManagementRoute.HeadBooker,LockerRoomInteractionRules.ReportTo(1,new(1,3,true,true),new(1,4,true,false)));
        Assert.AreEqual(InformalManagementRoute.ExistingEscalation,LockerRoomInteractionRules.ReportTo(1,null,new(1,4,true,true)));
        Assert.AreEqual(.30m,LockerRoomInteractionRules.DiscretionaryCooperation(.20m,4));
        Assert.AreEqual(.05m,LockerRoomInteractionRules.DiscretionaryCooperation(.20m,9));
    }
    [TestMethod]
    public void MoraleAndCollectiveReactionsUseSharedTermsAndActualOrigin()
    {
        Assert.AreEqual(14m,LockerRoomInteractionRules.Morale(InformalMoraleReaction.ProfessionalAdvice).Duration);
        Assert.AreEqual(-5m,LockerRoomInteractionRules.Morale(InformalMoraleReaction.CourtUnfair).Influence);
        Assert.IsNull(LockerRoomInteractionRules.MoraleEvent("appointment:1","Appointment","Recognition",InformalMoraleReaction.AppointmentRecognition,Date,true,true,true,false));
        Assert.IsNull(LockerRoomInteractionRules.MoraleEvent("event:1","Support","Advice",InformalMoraleReaction.Neutral,Date,true,true,false,false));
        var morale=LockerRoomInteractionRules.MoraleEvent("event:2","Removal","Unhappy with removal",InformalMoraleReaction.UnwantedRemoval,Date,true,true,false,false);
        Assert.AreEqual("event:2",morale!.Origin);Assert.AreEqual(-10m,morale.BaseInfluence);
        Assert.IsTrue(morale.AdditionalReasons!.Contains(AttributeMoraleReason.UnwantedAuthorityRemoval));
        var first=LockerRoomInteractionRules.Collective(BackstageFactorRules.Empty(1),"case:1",Date,true,CollectiveDisciplineReaction.StrongApproval,"Approved");
        Assert.IsTrue(first.Applied);Assert.AreEqual(3m,first.State.Factors.Single().Points);
        Assert.AreEqual(Date.AddDays(14),first.State.Factors.Single().Expires!.Value);
        Assert.IsFalse(LockerRoomInteractionRules.Collective(first.State,"case:1",Date,true,CollectiveDisciplineReaction.MildApproval,"Approved").Applied);
        var behaviour=new WorkerBehaviour(1,50m,0,0,0,0,0);
        var context=new DisciplinaryContext(1,1,2,"Informal intervention");
        Assert.IsNull(LockerRoomInteractionRules.Behaviour(behaviour,context,true,false,false,BehaviourReaction.MinorPositive,(_,_)=>50m,(_,_)=>0));
        Assert.AreEqual(1,LockerRoomInteractionRules.Behaviour(behaviour,context,true,true,false,BehaviourReaction.MinorPositive,(_,_)=>55m,(_,_)=>5)!.Behaviour.MinorPositive);
    }
    [TestMethod]
    public void AiProbabilitiesStabilityAndUnknownPolicyAreExplicit()
    {
        Assert.AreEqual(.56m,LockerRoomAiRules.MonthlyAssessment(Empty(),L,CompanySize.Regional,AtmosphereClassification.Poor,false,false,Ids())!.Value);
        Assert.IsNull(LockerRoomAiRules.MonthlyAssessment(Empty(),E,CompanySize.Local,AtmosphereClassification.Poor,false,false,Ids()));
        Assert.AreEqual(.21m,LockerRoomAiRules.MonthlyAssessment(Empty(),E,CompanySize.Local,AtmosphereClassification.Poor,false,true,Ids())!.Value);
        Assert.IsNull(LockerRoomAiRules.MonthlyAssessment(Empty(),L,CompanySize.Regional,AtmosphereClassification.Poor,true,false,Ids()));
        Assert.AreEqual(1m,LockerRoomAiRules.MonthlyAssessment(Empty(),L,CompanySize.Global,AtmosphereClassification.Toxic,false,false,Ids(102))!.Value);
        Assert.ThrowsExactly<InvalidOperationException>(()=>LockerRoomAiRules.MonthlyAssessment(Empty(),L,CompanySize.Regional,AtmosphereClassification.Poor,false,false,Ids(99,102)));
        var incumbent=Dual().Slots.Single(s=>s.Position==L);
        Assert.AreEqual(false,LockerRoomAiRules.OrdinaryReplacement(incumbent,Date.AddDays(89),68m,83m,true,true,true)!.Value);
        Assert.AreEqual(true,LockerRoomAiRules.OrdinaryReplacement(incumbent,Date.AddDays(90),68m,83m,true,true,true)!.Value);
        Assert.AreEqual(false,LockerRoomAiRules.OrdinaryReplacement(incumbent,Date.AddDays(90),68m,82.99m,true,true,true)!.Value);
        Assert.IsNull(LockerRoomAiRules.OrdinaryReplacement(incumbent with {Started=null},Date.AddDays(90),68m,83m,true,true,true));
        Assert.AreEqual(LockerRoomCandidatePreference.HighlyPreferred,LockerRoomAiRules.CandidatePreference(80.1m));
        Assert.AreEqual(LockerRoomReviewPreference.StronglyPreferRetention,LockerRoomAiRules.ReviewPreference(81m));
    }
    [TestMethod]
    public void AiCandidateRankingAndReviewScheduleUseActualInputs()
    {
        var candidates=new[]{new LockerRoomCandidateAssessment(Worker(1,25,95,25),90m,true),
            new LockerRoomCandidateAssessment(Worker(2,25,95,25),85m,true),
            new LockerRoomCandidateAssessment(Worker(3,25,95,25),100m,false),
            new LockerRoomCandidateAssessment(Worker(4,24,95,25),99m,true)};
        var ranked=LockerRoomAiRules.RankCandidates(Empty(),L,candidates);
        CollectionAssert.AreEqual(new[]{1,2},ranked.Select(x=>x.Worker.WorkerUID).ToArray());
        Assert.IsNull(LockerRoomAiRules.ReviewDue(null,Date));
        Assert.AreEqual(false,LockerRoomAiRules.ReviewDue(Date,Date.AddMonths(3).AddDays(-1))!.Value);
        Assert.AreEqual(true,LockerRoomAiRules.ReviewDue(Date,Date.AddMonths(3))!.Value);
    }

}
