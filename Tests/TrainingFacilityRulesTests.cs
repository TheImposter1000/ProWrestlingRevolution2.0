using Microsoft.VisualStudio.TestTools.UnitTesting;
using PWR.Gameplay.TrainingFacilities;

namespace PWR.Tests;

[TestClass]
public sealed class TrainingFacilityRulesTests
{
    [TestMethod]
    public void EstablishmentTermsAndAvailability()
    {
        Assert.AreEqual(new EstablishmentTerms(RequiredCompanySize.Local, 50_000m, 20, 20),
            TrainingFacilityRules.Establishment(TrainingFacilityType.WrestlingSchool));
        Assert.AreEqual(new EstablishmentTerms(RequiredCompanySize.Regional, 250_000m, 40, 40),
            TrainingFacilityRules.Establishment(TrainingFacilityType.Dojo));
        Assert.AreEqual(new EstablishmentTerms(RequiredCompanySize.National, 2_500_000m, 60, 60),
            TrainingFacilityRules.Establishment(TrainingFacilityType.PerformanceCenter));
        var type = TrainingFacilityType.PerformanceCenter;
        Assert.IsFalse(TrainingFacilityRules.CanEstablish(type, new(2009,12,31), true, 2_500_000m, true));
        Assert.IsTrue(TrainingFacilityRules.CanEstablish(type, new(2010,1,1), true, 2_500_000m, true));
        Assert.IsFalse(TrainingFacilityRules.CanEstablish(type, new(2010,1,1), true, 2_499_999m, true));
        Assert.IsFalse(TrainingFacilityRules.CanEstablish(type, new(2010,1,1), false, 2_500_000m, true));
        Assert.IsFalse(TrainingFacilityRules.CanEstablish(type, new(2010,1,1), true, 2_500_000m, false));
    }

    [TestMethod]
    public void UpgradeBracketsAndCap()
    {
        var brackets = new (int Start, int End, decimal Training, decimal Facilities)[]
        {
            (0,19,5_000m,10_000m), (20,39,10_000m,25_000m), (40,59,25_000m,50_000m),
            (60,79,50_000m,100_000m), (80,89,100_000m,250_000m), (90,99,250_000m,500_000m)
        };
        foreach (var b in brackets)
        for (var rating = b.Start; rating <= b.End; rating++)
        {
            Assert.AreEqual(new RatingUpgrade(Math.Min(100,rating+5), b.Training), TrainingFacilityRules.Upgrade(rating,true));
            Assert.AreEqual(new RatingUpgrade(Math.Min(100,rating+5), b.Facilities), TrainingFacilityRules.Upgrade(rating,false));
        }
        Assert.AreEqual(new RatingUpgrade(100,0m), TrainingFacilityRules.Upgrade(100,true));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => TrainingFacilityRules.Upgrade(-1,true));
    }

    [TestMethod]
    public void GraduateCapacityAndCalendar()
    {
        var expected = new[] { 2,2,3,4,5,6,7,8,9,10,12 };
        for (var i=0; i<=100; i++)
            Assert.AreEqual(expected[i/10], TrainingFacilityRules.AnnualGraduateCapacity(i));
        var blocked = TrainingFacilityRules.FirstPermittedGraduation(new(2010,3,15));
        Assert.AreEqual(new DateOnly(2011,3,15), blocked);
        Assert.IsFalse(TrainingFacilityRules.IsGraduationEligible(new(2011,3,14),blocked,true,true,0,60,0));
        Assert.IsTrue(TrainingFacilityRules.IsGraduationEligible(new(2011,3,15),blocked,true,true,3,60,6));
        Assert.IsFalse(TrainingFacilityRules.IsGraduationEligible(new(2011,3,15),blocked,true,true,0,60,7));
        Assert.IsFalse(TrainingFacilityRules.IsGraduationEligible(new(2011,3,15),blocked,true,true,4,60,0));
        Assert.IsFalse(TrainingFacilityRules.IsGraduationEligible(new(2011,3,15),blocked,true,false,0,60,0));
        Assert.IsFalse(TrainingFacilityRules.IsGraduationEligible(new(2011,3,15),blocked,false,true,0,60,0));
        Assert.AreEqual(0, TrainingFacilityRules.RemainingGraduateCapacity(20,5));
    }

    [TestMethod]
    public void RoleDistributionMatchesSpecificationExactly()
    {
        var roles = Enumerable.Range(0,100).Select(i =>
            TrainingFacilityRules.DetermineGraduateRole(TrainingFacilityType.PerformanceCenter,i)).ToArray();
        var expected = new[] { 70,8,8,5,5,4 };
        for (var i=0;i<expected.Length;i++)
            Assert.AreEqual(expected[i], roles.Count(x => x == (GraduateRole)i));
        foreach (var type in new[] { TrainingFacilityType.WrestlingSchool, TrainingFacilityType.Dojo })
            Assert.IsTrue(Enumerable.Range(0,100).All(i => TrainingFacilityRules.DetermineGraduateRole(type,i) == GraduateRole.Wrestler));
    }

    [TestMethod]
    public void CoachingAndTrainingCapacitiesRemainSeparate()
    {
        var expected = new[] { new CoachingCapacity(1,0,0), new CoachingCapacity(1,0,1),
            new CoachingCapacity(1,0,2), new CoachingCapacity(1,1,2), new CoachingCapacity(1,1,3) };
        for (var i=0;i<=100;i++)
        {
            var band = Math.Min(i/20,4);
            Assert.AreEqual(expected[band], TrainingFacilityRules.CoachCapacity(i));
            Assert.AreEqual((band+1)*5, TrainingFacilityRules.ContractedWorkerCapacity(TrainingFacilityType.PerformanceCenter,i));
            Assert.AreEqual(0, TrainingFacilityRules.ContractedWorkerCapacity(TrainingFacilityType.Dojo,i));
        }
        Assert.IsFalse(TrainingFacilityRules.CanAppointCoach(100,CoachPosition.Coach,3,4,true,true,true,false));
        Assert.IsFalse(TrainingFacilityRules.CanAppointCoach(100,CoachPosition.HeadCoach,0,0,true,false,true,false));
        Assert.IsFalse(TrainingFacilityRules.CanAppointCoach(100,CoachPosition.HeadCoach,0,0,true,true,true,true));
        Assert.IsTrue(TrainingFacilityRules.CanAppointCoach(100,CoachPosition.HeadCoach,0,0,true,true,true,false));
    }

    [TestMethod]
    public void AssignmentAndCompletionGates()
    {
        var type = TrainingFacilityType.PerformanceCenter;
        Assert.IsTrue(TrainingFacilityRules.CanAssignWorker(type,60,19,true,true,true,false,true,false,false));
        Assert.IsFalse(TrainingFacilityRules.CanAssignWorker(type,60,20,true,true,true,false,true,false,false));
        Assert.IsFalse(TrainingFacilityRules.CanAssignWorker(type,60,0,true,true,true,true,true,false,false));
        Assert.IsFalse(TrainingFacilityRules.CanAssignWorker(type,60,0,true,true,true,false,true,true,false));
        Assert.IsTrue(TrainingFacilityRules.CanRequestWeightLoss(250,220,200,300));
        Assert.IsFalse(TrainingFacilityRules.CanRequestWeightLoss(250,260,200,300));
        Assert.IsTrue(TrainingFacilityRules.IsRingRustObjectiveComplete(0));
        Assert.IsFalse(TrainingFacilityRules.IsRingRustObjectiveComplete(1));
        Assert.IsTrue(TrainingFacilityRules.IsWeightLossObjectiveComplete(219,220));
    }

    [TestMethod]
    public void AffiliationOwnershipAndClosureRules()
    {
        Assert.IsTrue(TrainingFacilityRules.CanAffiliate(TrainingFacilityType.WrestlingSchool,true,true));
        Assert.IsFalse(TrainingFacilityRules.CanAffiliate(TrainingFacilityType.Dojo,true,true));
        Assert.AreEqual(2_500m,TrainingFacilityRules.AffiliationContribution(10_000m));
        Assert.IsTrue(TrainingFacilityRules.CanTransferOwnership(true,true,true));
        Assert.IsFalse(TrainingFacilityRules.CanTransferOwnership(true,true,false));
        Assert.IsFalse(TrainingFacilityRules.RequiresClosure(false,false,false,true));
        Assert.IsTrue(TrainingFacilityRules.RequiresClosure(false,false,true,true));
        Assert.IsTrue(TrainingFacilityRules.RequiresClosure(true,true,false,false));
    }
}
