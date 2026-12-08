using Microsoft.VisualStudio.TestTools.UnitTesting;
using PWR.Booking;
using PWR.Gameplay.Management;
using PWR.Gameplay.TrainingFacilities;

namespace PWR.Tests;

[TestClass]
public sealed class TalentDevelopmentRulesTests
{
    private static readonly DateOnly Date=new(2026,12,8);
    private static TalentWorker Worker(int uid,TrainingDivision division,decimal experience,bool retired=false)=>
        new(uid,true,!retired,retired,true,true,division,60m,60m,60m,experience,60m,60m,
            Enum.GetValues<PotentialCategory>().ToDictionary(c=>c,_=>PotentialLevel.Average));
    private static FacilityConfiguration Centre()=>new(1,1,2,TrainingFacilityType.PerformanceCenter,true,true,6,60,60,3,null);
    private static Dictionary<int,int?> Parents()=>new(){{1,null},{2,1},{3,1},{4,null}};
    private static FacilityTryout[] Empty()=>Array.Empty<FacilityTryout>();
    [TestMethod]
    public void OptionalAppointmentsAndWageDemandUseExistingRoles()
    {
        var retired=Worker(10,TrainingDivision.Mens,80m,true);
        var active=Worker(11,TrainingDivision.Womens,80m);
        var appointments=new TalentAppointments(1,null,null,null);
        appointments=TalentDevelopmentRules.Appoint(appointments,TalentDevelopmentPosition.HeadMensTrainer,retired);
        appointments=TalentDevelopmentRules.Appoint(appointments,TalentDevelopmentPosition.HeadWomensTrainer,retired);
        Assert.AreEqual(7800m,TalentDevelopmentRules.WageDemand(6500m,appointments,10,(_,_)=>throw new InvalidOperationException()));
        Assert.IsFalse(TalentDevelopmentRules.Eligible(TalentDevelopmentPosition.HeadOfTalentDevelopment,active));
        Assert.IsTrue(TalentDevelopmentRules.Eligible(TalentDevelopmentPosition.HeadOfTalentDevelopment,retired));
        appointments=TalentDevelopmentRules.Appoint(appointments,TalentDevelopmentPosition.HeadWomensTrainer,null);
        Assert.AreEqual(7150m,TalentDevelopmentRules.WageDemand(6500m,appointments,10,(_,_)=>throw new InvalidOperationException()));
    }
    [TestMethod]
    public void DrillsUseDivisionExperienceAndActualAvailability()
    {
        var show=AdvanceBookingRules.CreateOccurrence(1,1,1,Date,1);
        var roster=new[]{Worker(10,TrainingDivision.Womens,80m,true),Worker(11,TrainingDivision.Mens,49m),
            Worker(12,TrainingDivision.Mens,50m),Worker(13,TrainingDivision.Womens,10m),
            Worker(14,TrainingDivision.Mens,10m) with {MedicallyAvailable=false},Worker(15,TrainingDivision.Unrestricted,10m)};
        var appointments=new TalentAppointments(1,10,null,null);
        TrainingDrillResult Run(IReadOnlySet<int> processed)=>TalentDevelopmentRules.ProcessDrills(show,appointments,Date,roster,processed,
            (_,skills)=>skills.Average(),(_,_,_,_)=>.1m,(_,_)=>false);
        var first=Run(new HashSet<int>());
        Assert.AreEqual(4,first.Improvements.Count);
        Assert.IsTrue(first.Improvements.All(i=>i.WorkerUID==11&&i.TrainerUID==10));
        Assert.AreEqual(0,first.MentorshipOpportunities.Count);
        Assert.IsFalse(Run(new HashSet<int>{1}).Applied);
    }
    [TestMethod]
    public void OrganizationAndConductorSelectionRespectLocalAppointments()
    {
        var f=Centre();var parents=Parents();
        Assert.IsTrue(PerformanceCentreTryoutRules.SameOrganization(2,3,parents));
        Assert.IsFalse(PerformanceCentreTryoutRules.SameOrganization(1,4,parents));
        Assert.AreEqual((int?)20,PerformanceCentreTryoutRules.ResolveConductor(f,parents,c=>c==2?20:10,(_,_)=>true));
        Assert.AreEqual((int?)10,PerformanceCentreTryoutRules.ResolveConductor(f,parents,c=>c==2?null:10,(_,_)=>true));
        Assert.IsNull(PerformanceCentreTryoutRules.ResolveConductor(f with {GraduationMonth=0},parents,_=>10,(_,_)=>true));
        Assert.IsNull(PerformanceCentreTryoutRules.ResolveConductor(f with {Type=TrainingFacilityType.Dojo},parents,_=>10,(_,_)=>true));
    }
    [TestMethod]
    public void TryoutLocksConfigurationAndCommitsFixedGraduationCount()
    {
        var f=Centre();var graduation=Date.AddMonths(6);
        var scheduled=PerformanceCentreTryoutRules.Schedule(1,f,graduation,10,Empty());
        Assert.AreEqual(Date,scheduled.StartDate);
        Assert.AreEqual(Date.AddDays(2),scheduled.EndDate);
        Assert.AreEqual(15000m,scheduled.Cost);
        var start=PerformanceCentreTryoutRules.Begin(f,scheduled,Date,20000m,10,new[]{scheduled});
        Assert.AreEqual(5000m,start.FundsAfter);
        Assert.IsTrue(PerformanceCentreTryoutRules.IsLocked(1,new[]{start.Cycle}));
        Assert.ThrowsExactly<InvalidOperationException>(()=>PerformanceCentreTryoutRules.Edit(f,f with {TrainingQuality=65},Parents(),new[]{start.Cycle}));
        Assert.ThrowsExactly<InvalidOperationException>(()=>PerformanceCentreTryoutRules.Begin(f,scheduled,Date,5000m,10,new[]{start.Cycle}));
        Assert.ThrowsExactly<InvalidOperationException>(()=>PerformanceCentreTryoutRules.Conclude(f,start.Cycle,scheduled.EndDate,0,(_,cap)=>new(cap+1,50m)));
        var conclusion=PerformanceCentreTryoutRules.Conclude(f,start.Cycle,scheduled.EndDate,0,(_,cap)=>new(cap-1,50m));
        Assert.AreEqual(6,conclusion.Cycle.ExpectedGraduates);
        Assert.IsFalse(PerformanceCentreTryoutRules.UseOrdinaryGraduation(f,graduation,new[]{conclusion.Cycle}));
        var completed=PerformanceCentreTryoutRules.CompleteGraduation(f,conclusion.Cycle,graduation,6);
        Assert.IsFalse(PerformanceCentreTryoutRules.IsLocked(1,new[]{completed}));
        Assert.IsFalse(PerformanceCentreTryoutRules.CanSchedule(f,graduation,10,new[]{completed}));
    }
    [TestMethod]
    public void GraduationMonthChangeIsDelayedAndCannotBypassLock()
    {
        foreach(var type in Enum.GetValues<TrainingFacilityType>())
        {
            var f=Centre() with {Type=type};
            var request=PerformanceCentreTryoutRules.RequestGraduationMonth(f,7,Date,Empty(),(_,_)=>60);
            Assert.AreEqual((byte)6,request.Facility.GraduationMonth);
            Assert.AreEqual((DateOnly?)Date.AddDays(60),request.Facility.GraduationChangeDate);
            Assert.AreEqual(request.Facility,PerformanceCentreTryoutRules.ApplyGraduationMonth(request.Facility,Date.AddDays(59),Empty(),(_,_,_)=>true));
            Assert.AreEqual((byte)7,PerformanceCentreTryoutRules.ApplyGraduationMonth(request.Facility,Date.AddDays(60),Empty(),(_,_,_)=>true).GraduationMonth);
        }
        var centre=Centre();var scheduled=PerformanceCentreTryoutRules.Schedule(1,centre,Date.AddMonths(6),10,Empty());
        var active=PerformanceCentreTryoutRules.Begin(centre,scheduled,Date,20000m,10,new[]{scheduled}).Cycle;
        Assert.ThrowsExactly<InvalidOperationException>(()=>PerformanceCentreTryoutRules.RequestGraduationMonth(centre,7,Date,new[]{active},(_,_)=>30));
    }
    [TestMethod]
    public void AdvisoryRecommendationsRemainScopedAndDeduplicated()
    {
        var advisor=Worker(10,TrainingDivision.Mens,80m,true);
        var recommendation=new DevelopmentRecommendation(2,10,11,DevelopmentRecommendationType.CallUp,
            DevelopmentCommunicationChannel.Email,"progress-changed","Consider a main roster callup.");
        Assert.AreEqual(recommendation,TalentDevelopmentRules.Recommend(1,2,advisor,10,11,
            DevelopmentResponsibility.DevelopmentalProgression,Parents(),Array.Empty<DevelopmentRecommendation>(),_=>recommendation));
        Assert.IsNull(TalentDevelopmentRules.Recommend(1,2,advisor,10,11,
            DevelopmentResponsibility.DevelopmentalProgression,Parents(),new[]{recommendation},_=>recommendation));
        Assert.IsFalse(TalentDevelopmentRules.CanOversee(2,1,Parents()));
    }
}
