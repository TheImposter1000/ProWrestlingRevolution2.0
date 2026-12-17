using Microsoft.VisualStudio.TestTools.UnitTesting;
using PWR.Gameplay.Attributes;
using PWR.Gameplay.Backstage;
using PWR.Gameplay.ChildCompanies;
using PWR.Gameplay.Management;
using PWR.Gameplay.Morale;
using PWR.Gameplay.Workers;

namespace PWR.Tests;

[TestClass]
public sealed class MoraleOfficerRulesTests
{
    private static readonly DateOnly Date=new(2026,12,16);
    private static IReadOnlySet<int> Ids(params int[] ids)=>ids.ToHashSet();
    private static LockerRoomWorker Worker(PrimaryPersonality personality,int uid=1,int age=18,params int[] attrs)=>
        new(1,uid,age,0m,0m,0m,personality,Ids(attrs),true,true,false,true,true);
    private static SeniorStaffAppointments EmptyStaff()=>new(1,Array.Empty<SeniorStaffAppointment>());
    private static MoraleOfficerAppointment Vacant()=>new(1,null,null);
    private static MoraleOfficerEffect Effect(decimal e,int worker=1,bool present=true,bool available=true)=>new(1,worker,e,present,available);
    private static MoraleSnapshot Morale(decimal value,bool enabled=true)=>new(1,Date,enabled,new Dictionary<int,decimal>{{1,value}});
    private static AtmosphereInput Input(params int[] workers)=>new(1,Date,BackstageView.EntireRoster,null,
        workers.Select(i=>new BackstageWorker(i,$"Worker {i}",true,true,null,55m,null)).ToArray(),Array.Empty<BackstageRelationship>(),
        BackstageFactorRules.Empty(1),new(1,new HashSet<BackstagePolicy>()));
    private static AtmosphereResult Run(AtmosphereInput input)=>BackstageManagementRules.Evaluate(input,_=>throw new InvalidOperationException());
    private static DirectAppointmentTerm Raw(int uid,DirectAtmosphereRole role,decimal points)=>new(1,uid,role,points,role.ToString());

    [TestMethod]
    public void QualificationUsesPrimaryAndSupportingAttributesNotWrestlingSkills()
    {
        Assert.IsTrue(MoraleOfficerRules.Eligible(1,Worker(PrimaryPersonality.Professional),EmptyStaff()));
        Assert.IsFalse(MoraleOfficerRules.Eligible(1,Worker(PrimaryPersonality.Professional,age:17),EmptyStaff()));
        Assert.IsFalse(MoraleOfficerRules.Eligible(1,Worker(PrimaryPersonality.Professional) with {Contracted=false},EmptyStaff()));
        Assert.IsFalse(MoraleOfficerRules.Eligible(1,Worker(PrimaryPersonality.Stalwart),EmptyStaff()));
        Assert.IsTrue(MoraleOfficerRules.Eligible(1,Worker(PrimaryPersonality.Selfish,attrs:new[]{34}),EmptyStaff()));
        Assert.IsFalse(MoraleOfficerRules.Eligible(1,Worker(PrimaryPersonality.Bully,attrs:new[]{34,48,138}),EmptyStaff()));
        Assert.IsTrue(MoraleOfficerRules.Eligible(1,Worker(PrimaryPersonality.PeoplePerson,attrs:new[]{130}),EmptyStaff()));
        Assert.IsTrue(MoraleOfficerRules.Eligible(1,Worker(PrimaryPersonality.PeoplePerson,attrs:new[]{131}),EmptyStaff()));
        Assert.ThrowsExactly<ArgumentException>(()=>MoraleOfficerRules.Eligible(1,Worker(PrimaryPersonality.PeoplePerson,attrs:new[]{1,7}),EmptyStaff()));
        Assert.ThrowsExactly<ArgumentException>(()=>MoraleOfficerRules.Eligible(1,Worker(PrimaryPersonality.PeoplePerson) with {Personality=null},EmptyStaff()));
        Assert.AreEqual(50m,MoraleOfficerRules.SupportingSuitability(Ids(1)));
        Assert.AreEqual(85m,MoraleOfficerRules.SupportingSuitability(Ids(34,48)));
    }
    [TestMethod]
    public void CompatibilityChecksBothDirections()
    {
        var stooge=new SeniorStaffAppointments(1,new[]{new SeniorStaffAppointment(SeniorStaffPosition.Stooge,1,Date)});
        Assert.IsFalse(MoraleOfficerRules.Eligible(1,Worker(PrimaryPersonality.PeoplePerson),stooge));
        Assert.IsFalse(SeniorStaffAppointmentRules.StoogeCompatible(1,1,new(new(1,Array.Empty<LockerRoomAppointment>()),null,1)));
        Assert.ThrowsExactly<InvalidOperationException>(()=>MoraleOfficerRules.ValidateCompatibility(new(1,1,Date),stooge));
    }
    [TestMethod]
    public void RefusedReplacementAndReplayPreserveIncumbentAndDate()
    {
        var original=new MoraleOfficerAppointment(1,2,Date.AddDays(-40));
        var candidate=Worker(PrimaryPersonality.PeoplePerson);
        var refused=MoraleOfficerRules.Offer(original,candidate,EmptyStaff(),false,Date,"offer:1",new HashSet<string>());
        Assert.AreEqual(original,refused.Appointment);
        Assert.IsFalse(refused.Accepted);
        var replay=MoraleOfficerRules.Offer(original,candidate,EmptyStaff(),true,Date,"offer:1",new HashSet<string>{"offer:1"});
        Assert.AreEqual(original,replay.Appointment);Assert.IsFalse(replay.Processed);
        Assert.AreEqual(new MoraleOfficerAppointment(1,1,Date),MoraleOfficerRules.Offer(original,candidate,EmptyStaff(),true,Date,"offer:2",new HashSet<string>()).Appointment);
    }
    [TestMethod]
    public void TemporaryAbsenceRetainsAppointmentAndPermanentQualificationLossRemoves()
    {
        var original=new MoraleOfficerAppointment(1,1,Date);
        var worker=Worker(PrimaryPersonality.Selfish,attrs:new[]{34});
        Assert.AreEqual(original,MoraleOfficerRules.Maintain(original,worker with {Present=false,Available=false},EmptyStaff()));
        Assert.AreEqual(Vacant(),MoraleOfficerRules.Maintain(original,worker with {Attributes=Ids()},EmptyStaff()));
        Assert.AreEqual(Vacant(),MoraleOfficerRules.Maintain(original,worker with {PermanentlyDeparted=true},EmptyStaff()));
        Assert.AreEqual(Vacant(),MoraleOfficerRules.Remove(original));
    }
    [TestMethod]
    public void ApprovedEffectivenessExamplesAndDisabledMorale()
    {
        Assert.AreEqual(96m,MoraleOfficerRules.Effectiveness(Worker(PrimaryPersonality.PeoplePerson,attrs:new[]{34,48,138}),90m,Morale(90m)));
        Assert.AreEqual(74.5m,MoraleOfficerRules.Effectiveness(Worker(PrimaryPersonality.Professional,attrs:new[]{34}),75m,Morale(60m)));
        Assert.AreEqual(36m,MoraleOfficerRules.Effectiveness(Worker(PrimaryPersonality.Selfish,attrs:new[]{34}),35m,Morale(35m)));
        Assert.AreEqual(70.5m,MoraleOfficerRules.Effectiveness(Worker(PrimaryPersonality.PeoplePerson),50m,Morale(0m,false)));
        Assert.AreEqual(50m,BackstageRelationshipSuitabilityRules.Mean(Array.Empty<(int,decimal)>()));
        Assert.ThrowsExactly<ArgumentException>(()=>MoraleOfficerRules.Effectiveness(Worker(PrimaryPersonality.PeoplePerson),50m,Morale(90m) with {CompanyUID=2}));
    }
    [TestMethod]
    public void FractionalEffectivenessBoundariesMatchAllApprovedTables()
    {
        decimal[] endpoints={40m,50m,60m,70m,80m,90m,100m};
        decimal[] points={-5m,-3m,0m,1.5m,3m,4.5m,6m};
        decimal[] activity={-.20m,-.10m,0m,.10m,.20m,.30m,.40m};
        decimal[] interaction={-.20m,-.10m,0m,.10m,.20m,.35m,.50m};
        for(int i=0;i<endpoints.Length;i++)
        {
            decimal e=endpoints[i];
            Assert.AreEqual(points[i],MoraleOfficerRules.Contribution(e));
            Assert.AreEqual(activity[i],MoraleOfficerRules.ActivityModifier(e));
            Assert.AreEqual(interaction[i],MoraleOfficerInteractionRules.PositiveInteractionModifier(e));
            if(i+1<endpoints.Length)
            {
                Assert.AreEqual(points[i+1],MoraleOfficerRules.Contribution(e+.01m));
                Assert.AreEqual(activity[i+1],MoraleOfficerRules.ActivityModifier(e+.01m));
                Assert.AreEqual(interaction[i+1],MoraleOfficerInteractionRules.PositiveInteractionModifier(e+.01m));
            }
        }
        decimal[] adviceEnds={20m,40m,60m,80m,90m,100m},advice={.20m,.40m,.60m,.80m,.90m,.95m};
        for(int i=0;i<advice.Length;i++)
        {
            Assert.AreEqual(advice[i],MoraleOfficerRules.RecommendationAccuracy(adviceEnds[i]));
            if(i+1<advice.Length)Assert.AreEqual(advice[i+1],MoraleOfficerRules.RecommendationAccuracy(adviceEnds[i]+.01m));
        }
    }
    [TestMethod]
    public void OfficerOnlyAppliesToCorrectViewAndAllVacanciesAreNeutral()
    {
        Assert.AreEqual(55m,Run(Input(1)).Rating);
        var input=Input(1) with {MoraleOfficer=Effect(95m,1,false,false)};
        Assert.AreEqual(61m,Run(input).Rating);
        Assert.AreEqual(55m,Run(input with {View=BackstageView.TonightsAttendees,ScheduleUID=1}).Rating);
        Assert.AreEqual(50m,Run(input with {MoraleOfficer=Effect(35m)}).Rating);
        Assert.AreEqual(55m,Run(Input(2) with {MoraleOfficer=Effect(95m)}).Rating);
    }
    [TestMethod]
    public void OverlapSelectsOnceBeforeLeaderWeightsAndPreservesOrdinaryActivity()
    {
        var input=Input(1,2,3) with
        {
            MoraleOfficer=Effect(95m),
            LockerRoomRoles=new[]{new LockerRoomRoleEffect(1,1,LockerRoomPosition.Leader,95m,true,true),
                new LockerRoomRoleEffect(1,2,LockerRoomPosition.Leader,95m,true,true),
                new LockerRoomRoleEffect(1,3,LockerRoomPosition.Leader,95m,true,true),
                new LockerRoomRoleEffect(1,1,LockerRoomPosition.ChiefEnforcer,85m,true,true)},
            Factors=BackstageFactorRules.RecordActivity(BackstageFactorRules.Empty(1),"activity:1",Date,BackstageActivity.WorkerFood,"Food provided").State
        };
        var r=Run(input);
        var ordinary=Run(input with {Workers=input.Workers.Select(w=>w.WorkerUID==1?w with {Personality=PrimaryPersonality.PeoplePerson}:w).ToArray(),
            Relationships=new[]{new BackstageRelationship(1,2,0,2,0,0,false)}});
        Assert.AreEqual(3m,ordinary.PersonalityTotal);Assert.AreEqual(1m,ordinary.RelationshipTotal);
        Assert.AreEqual(14m,ordinary.OtherFactorTotal);
        Assert.AreEqual(14m,r.OtherFactorTotal); // 6 + 4 + 3 + 1; not two roles for UID 1.
        Assert.AreEqual(4,r.Presentation.NotableOtherFactors.Count);
        Assert.AreEqual(1,r.ActiveFactors.Count);
    }
    [TestMethod]
    public void TieRulesPreferNegativeThenApprovedRolePriority()
    {
        var a=AppointmentAtmosphereRules.Resolve(1,new[]{Raw(1,DirectAtmosphereRole.MoraleOfficer,3m),Raw(1,DirectAtmosphereRole.LockerRoomLeader,-3m)});
        Assert.AreEqual(-3m,a.Single().Points);
        Assert.AreEqual(DirectAtmosphereRole.SeniorRoadAgent,AppointmentAtmosphereRules.Resolve(1,new[]{
            Raw(1,DirectAtmosphereRole.SeniorReferee,2m),Raw(1,DirectAtmosphereRole.SeniorRoadAgent,2m)}).Single().Role);
        Assert.AreEqual(DirectAtmosphereRole.HeadOfTalentRelations,AppointmentAtmosphereRules.Resolve(1,new[]{
            Raw(1,DirectAtmosphereRole.MoraleOfficer,6m),Raw(1,DirectAtmosphereRole.HeadOfTalentRelations,6m)}).Single().Role);
        Assert.ThrowsExactly<ArgumentException>(()=>AppointmentAtmosphereRules.Resolve(1,new[]{
            Raw(1,DirectAtmosphereRole.MoraleOfficer,6m),Raw(1,DirectAtmosphereRole.MoraleOfficer,6m)}));
    }
    [TestMethod]
    public void DistinctOptimalHoldersReachApprovedMaximum()
    {
        var input=Input(Enumerable.Range(1,13).ToArray()) with {
            MoraleOfficer=Effect(100m,2),TalentRelations=new(1,1,8m,"Talent Relations supports workers."),
            LockerRoomRoles=Enumerable.Range(3,5).Select(i=>new LockerRoomRoleEffect(1,i,LockerRoomPosition.Leader,100m,true,true))
                .Concat(Enumerable.Range(8,3).Select(i=>new LockerRoomRoleEffect(1,i,LockerRoomPosition.ChiefEnforcer,100m,true,true))).ToArray(),
            SeniorStaffRoles=new[]{new SeniorStaffRoleEffect(1,11,SeniorStaffPosition.SeniorRoadAgent,100m,true,true),
                new SeniorStaffRoleEffect(1,12,SeniorStaffPosition.SeniorReferee,100m,true,true),
                new SeniorStaffRoleEffect(1,13,SeniorStaffPosition.TravelOrganiser,100m,true,true)},
            Policies=new(1,new HashSet<BackstagePolicy>{BackstagePolicy.TransportationOrganized})
        };
        Assert.AreEqual(33.9m,Run(input).OtherFactorTotal);
        Assert.AreEqual(89.9m,Run(input).Rating); // 55 + 33.9 plus existing +1 transport policy.
    }
    [TestMethod]
    public void CompletedActivitySnapshotsAreSingleAndReplayDoesNotChangeAmountOrDuration()
    {
        var c=new MoraleOfficerCoordination("activity:1",Date,BackstageActivity.MajorCelebration,Effect(95m),true);
        var x=BackstageFactorRules.RecordActivity(BackstageFactorRules.Empty(1),c.Origin,Date,c.Activity,"Celebration completed",c);
        Assert.AreEqual(7m,x.State.Factors.Single().Points);
        Assert.AreEqual(Date.AddDays(30),x.State.Factors.Single().Expires!.Value);
        Assert.IsFalse(BackstageFactorRules.RecordActivity(x.State,c.Origin,Date,c.Activity,"Celebration completed",c with {Officer=Effect(35m)}).Applied);
        Assert.AreEqual(.8m,MoraleOfficerRules.ActivityTerms(1,c.Origin,Date,BackstageActivity.WorkerFood,
            c with {Activity=BackstageActivity.WorkerFood,Officer=Effect(35m)}).Points);
        Assert.AreEqual(5m,MoraleOfficerRules.ActivityTerms(1,c.Origin,Date,c.Activity,c with {Officer=Effect(35m,available:false)}).Points);
        Assert.AreEqual(5m,MoraleOfficerRules.ActivityTerms(1,c.Origin,Date,c.Activity,null).Points);
        Assert.AreEqual(BackstageActivity.TeamBuilding,MoraleOfficerRules.RecommendedActivity(OfficerActivityCircumstance.IntegrationOrCooperationDifficulty));
    }
    [TestMethod]
    public void InteractionStageAndStrongestParticipantWeightAreSeparate()
    {
        Assert.AreEqual(.30m,MoraleOfficerInteractionRules.PositiveInteractionStage(.20m,1,2,Effect(95m),true));
        Assert.AreEqual(.20m,MoraleOfficerInteractionRules.PositiveInteractionStage(.20m,1,2,Effect(95m),false));
        Assert.AreEqual(.50m,MoraleOfficerInteractionRules.ParticipantModifier(Date,Date.AddDays(-5),35m,true,true,true,90));
        Assert.AreEqual(.25m,MoraleOfficerInteractionRules.ParticipantModifier(Date,Date.AddDays(-31),55m,false,false,false,0));
        Assert.AreEqual(0m,MoraleOfficerInteractionRules.ParticipantModifier(Date,Date.AddDays(-91),55m,false,false,true,89));
        Assert.AreEqual(OfficerSupportPriority.VeryHigh,MoraleOfficerInteractionRules.Priority(20m));
    }
    [TestMethod]
    public void ReferralsAndDiscretionaryCommunicationKeepFormalAuthoritySeparate()
    {
        var state=new MoraleOfficerAppointment(1,1,Date);
        Assert.AreEqual(new OfficerReferralResult(OfficerReferral.HeadBooker,2),MoraleOfficerInteractionRules.Referral(state,OfficerConcern.SeriousMisconduct,null,2));
        Assert.AreEqual(OfficerReferral.DirectFormalResponsibility,MoraleOfficerInteractionRules.Referral(state,OfficerConcern.Harassment,1,2).Route);
        Assert.AreEqual(OfficerReferral.None,MoraleOfficerInteractionRules.Referral(state,OfficerConcern.MinorIsolation,3,2).Route);
        Assert.AreEqual(.10m,MoraleOfficerInteractionRules.DiscretionaryCooperation(1,2,.20m,8,false)!.Value);
        Assert.IsNull(MoraleOfficerInteractionRules.DiscretionaryCooperation(1,2,.20m,8,true));
        Assert.IsNull(MoraleOfficerInteractionRules.DiscretionaryCooperation(1,1,.20m,8,false));
    }
    [TestMethod]
    public void IndividualReactionsAreConditionalAndUseExistingMoraleAdapters()
    {
        Assert.AreEqual(5m,MoraleOfficerInteractionRules.Morale(OfficerMoraleReaction.SettlingIn).Influence);
        Assert.AreEqual(30m,MoraleOfficerInteractionRules.Morale(OfficerMoraleReaction.SettlingIn).Duration);
        Assert.AreEqual(-20m,MoraleOfficerInteractionRules.Morale(OfficerMoraleReaction.DeliberateMistreatment).Influence);
        Assert.IsNull(MoraleOfficerInteractionRules.MoraleEvent("e","Support","Encouragement",OfficerMoraleReaction.Encouragement,Date,false,true,true));
        Assert.IsNull(MoraleOfficerInteractionRules.AppointmentReaction("e","Appointment","Recognition",InformalMoraleReaction.AppointmentAppreciated,Date,true,true,true,false));
        var exclusion=MoraleOfficerInteractionRules.ExclusionReaction("e","Exclusion","Disappointed",SeniorStaffMoraleReaction.ExclusionDisappointed,Date,true,true,false,true);
        Assert.IsTrue(exclusion!.AdditionalReasons!.Contains(AttributeMoraleReason.PoliticalExclusion));
    }
    [TestMethod]
    public void WagesAreAdditiveEmployerSpecificAndRejectStoogeConflict()
    {
        var state=new MoraleOfficerAppointment(1,1,Date);
        var locker=new LockerRoomAppointments(1,new[]{new LockerRoomAppointment(LockerRoomPosition.Leader,1,1,Date),new LockerRoomAppointment(LockerRoomPosition.ChiefEnforcer,1,1,Date)});
        Assert.AreEqual(5500m,ManagementAppointmentWageRules.WageDemand(5000m,1,1,moraleOfficer:state));
        Assert.AreEqual(6000m,ManagementAppointmentWageRules.WageDemand(5000m,1,1,lockerRoom:locker,moraleOfficer:state));
        Assert.AreEqual(5000m,ManagementAppointmentWageRules.WageDemand(5000m,2,1,moraleOfficer:state));
        Assert.AreEqual(5000m,ManagementAppointmentWageRules.WageDemand(5000m,1,1,moraleOfficer:MoraleOfficerRules.Remove(state)));
        var stooge=new SeniorStaffAppointments(1,new[]{new SeniorStaffAppointment(SeniorStaffPosition.Stooge,1,Date)});
        Assert.ThrowsExactly<InvalidOperationException>(()=>ManagementAppointmentWageRules.WageDemand(5000m,1,1,seniorStaff:stooge,moraleOfficer:state));
    }
    [TestMethod]
    public void AiUsesApprovedMonthlyParametersAndSharedReviewStability()
    {
        Assert.AreEqual(.49m,MoraleOfficerAiRules.MonthlyAssessment(Vacant(),CompanySize.Regional,AtmosphereClassification.Poor,false,true,Ids())!.Value);
        Assert.AreEqual(.54m,MoraleOfficerAiRules.MonthlyAssessment(Vacant(),CompanySize.Global,AtmosphereClassification.Exceptional,false,true,Ids())!.Value);
        Assert.IsNull(MoraleOfficerAiRules.MonthlyAssessment(Vacant(),CompanySize.Global,AtmosphereClassification.Poor,true,true,Ids()));
        Assert.ThrowsExactly<InvalidOperationException>(()=>MoraleOfficerAiRules.MonthlyAssessment(Vacant(),CompanySize.Regional,AtmosphereClassification.Poor,false,true,Ids(108)));
        Assert.AreEqual(SeniorStaffCandidatePreference.HighlyPreferred,MoraleOfficerAiRules.CandidatePreference(80.01m));
        Assert.AreEqual(LockerRoomReviewPreference.ConsiderRemoval,MoraleOfficerAiRules.ReviewPreference(40.01m));
        var incumbent=new MoraleOfficerAppointment(1,1,Date);
        Assert.IsFalse(MoraleOfficerAiRules.OrdinaryReplacement(incumbent,Date.AddDays(89),60m,75m,true,true,true)!.Value);
        Assert.IsTrue(MoraleOfficerAiRules.OrdinaryReplacement(incumbent,Date.AddDays(90),60m,75m,true,true,true)!.Value); 
    }
}
