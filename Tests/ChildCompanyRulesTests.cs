using Microsoft.VisualStudio.TestTools.UnitTesting;
using PWR.Gameplay.ChildCompanies;
using PWR.Gameplay.TrainingFacilities;

namespace PWR.Tests;

[TestClass]
public sealed class ChildCompanyRulesTests
{
    private sealed record Terms(decimal Salary, DateOnly Expiration, string Conditions);

    [TestMethod]
    public void EstablishmentCostsSizeAndOpening()
    {
        foreach (var size in Enum.GetValues<CompanySize>())
            Assert.AreEqual(size is CompanySize.National or CompanySize.Continental or CompanySize.International or CompanySize.Global,
                ChildCompanyRules.MeetsParentSize(size));
        Assert.AreEqual(250_000m, ChildCompanyRules.EstablishmentCost(CompanySize.Local));
        Assert.AreEqual(1_000_000m, ChildCompanyRules.EstablishmentCost(CompanySize.Territorial));
        Assert.AreEqual(5_000_000m, ChildCompanyRules.EstablishmentCost(CompanySize.Regional));
        Assert.IsFalse(ChildCompanyRules.CanEstablish(CompanySize.Global, CompanySize.National, 50_000_000m,true));
        Assert.IsFalse(ChildCompanyRules.CanEstablish(CompanySize.National, CompanySize.Regional, 4_999_999m,true));
        var settings = new ChildCompanySettings("Development","DEV","dev.png",1,2,CompanySize.Territorial,3,4);
        var date = new DateOnly(2020,6,15);
        var result = ChildCompanyRules.Establish(settings,9,CompanySize.National,2_000_000m,true,date,
            (region,size) => { Assert.AreEqual(1,region); Assert.AreEqual(CompanySize.Territorial,size);
                return new Dictionary<int,decimal>{{1,42m}}; });
        Assert.IsTrue(result.IsOperational);
        Assert.IsTrue(result.IsAiControlled);
        Assert.AreEqual(date,result.OpenedOn);
        Assert.AreEqual(1_000_000m,result.ParentFundsAfter);
        Assert.AreEqual(0m,result.ChildBalance);
        Assert.AreEqual(42m,result.StartingPopularity[1]);
        Assert.AreEqual(4,ChildCompanyRules.ManagementAreas.Count);
    }

    [TestMethod]
    public void FinancialConsolidationTransfersNetOnce()
    {
        foreach (var amount in new[] {100m,-100m,0m})
        {
            var result = ChildCompanyRules.ConsolidateMonth(500m,amount,false);
            Assert.AreEqual(500m+amount,result.ParentFundsAfter);
            Assert.AreEqual(0m,result.ChildBalanceAfter);
            Assert.AreEqual(amount,result.AmountTransferred);
            Assert.AreEqual(500m+amount,ChildCompanyRules.ConsolidateMonth(result.ParentFundsAfter,amount,true).ParentFundsAfter);
        }
        Assert.IsFalse(ChildCompanyRules.CanEnterIndependentBankruptcy(true));
    }

    [TestMethod]
    public void AssignAndCallUpKeepOriginalContract()
    {
        var terms = new Terms(1500m,new(2022,1,1),"Existing conditions");
        var contract = new RosterContract<Terms>(1,2,3,3,terms);
        var assigned = ChildRosterRules.SendToChild(contract,3,4,true,true,true);
        Assert.AreEqual(4,assigned.RosterCompanyId);
        Assert.AreEqual(3,assigned.EmployerCompanyId);
        Assert.AreSame(terms,assigned.Terms);
        var call = ChildRosterRules.InitiateCallUp(assigned,3,4,new(2021,6,15),true,true,false);
        Assert.AreEqual(new DateOnly(2021,7,15),call.EffectiveOn);
        Assert.IsFalse(ChildRosterRules.IsDue(call,new(2021,7,14)));
        Assert.IsTrue(ChildRosterRules.CanCancel(call,new(2021,7,14)));
        Assert.IsFalse(ChildRosterRules.CanCancel(call,new(2021,7,15)));
        Assert.IsTrue(ChildRosterRules.ShouldNotify(call,new(2021,7,14),3,false));
        Assert.IsFalse(ChildRosterRules.ShouldNotify(call,new(2021,7,14),3,true));
        Assert.AreEqual(CallUpStatus.Cancelled,ChildRosterRules.Cancel(call,new(2021,7,14)).Status);
        var result = ChildRosterRules.Complete(assigned,call,new(2021,7,15),new[]{7,8,7});
        Assert.AreEqual(1,result.Contract.ContractId);
        Assert.AreSame(terms,result.Contract.Terms);
        Assert.AreEqual(3,result.Contract.EmployerCompanyId);
        Assert.AreEqual(3,result.Contract.RosterCompanyId);
        Assert.AreEqual(CallUpStatus.Completed,result.CallUp.Status);
        Assert.AreEqual(2,result.ChampionshipsToVacate.Count);
        Assert.AreEqual(call.EffectiveOn,result.ReignEndDate);
    }

    [TestMethod]
    public void CalendarMonthAndClosureTransfersChildHiresImmediately()
    {
        var terms = new Terms(1500m,new(2022,1,1),"Existing conditions");
        var hired = new RosterContract<Terms>(1,2,4,4,terms);
        var loan = new RosterContract<Terms>(2,5,3,4,terms);
        var other = new RosterContract<Terms>(3,6,7,7,terms);
        var call = ChildRosterRules.InitiateCallUp(hired,3,4,new(2021,1,31),true,true,false);
        Assert.AreEqual(new DateOnly(2021,2,28),call.EffectiveOn);
        var result = ChildRosterRules.Close(3,4,true,true,new(2021,2,1),new[]{hired,loan,other},new[]{call});
        Assert.AreEqual(2,result.TransferredContracts.Count);
        Assert.IsTrue(result.TransferredContracts.All(c => c.EmployerCompanyId==3 && c.RosterCompanyId==3 && ReferenceEquals(c.Terms,terms)));
        Assert.AreEqual(CallUpStatus.Completed,result.ResolvedCallUps.Single().Status);
        Assert.AreEqual(new DateOnly(2021,2,1),result.ClosedOn);
    }

    [TestMethod]
    public void SharedFacilitiesAndTrainingRemainSeparate()
    {
        Assert.IsTrue(ChildCompanyRules.CanAccessParentTrainingFacility(4,3,3,true));
        Assert.IsFalse(ChildCompanyRules.CanAccessParentTrainingFacility(4,3,7,true));
        Assert.IsTrue(ChildCompanyRules.CanRecruitParentFacilityGraduate(4,3,3,true,true));
        Assert.IsTrue(ChildCompanyRules.MayParticipateInTraining(TrainingParticipation.Trainee,true,false));
        Assert.IsTrue(ChildCompanyRules.MayParticipateInTraining(TrainingParticipation.DevelopmentalWorker,true,false));
        Assert.IsFalse(ChildCompanyRules.MayParticipateInTraining(TrainingParticipation.MainRosterWorker,true,false));
        Assert.IsTrue(ChildCompanyRules.MayParticipateInTraining(TrainingParticipation.MainRosterWorker,true,true));
    }

    [TestMethod]
    public void SeminarReportHasOneGainPerWorkerAndTwoRecipients()
    {
        Assert.AreEqual(SeminarFrequency.Rare,SeminarRules.Frequency(SeminarMentorStatus.ActiveMainRosterWrestler));
        Assert.AreEqual(SeminarFrequency.Occasional,SeminarRules.Frequency(SeminarMentorStatus.RetiredWrestler));
        var result=SeminarRules.CreateReport("Colby Potter","DNA Performance Center","Performance Center",
            SeminarOutcome.Excellent,3,4,new[]{new SeminarParticipantGain(1,"Worker A",0.75m),
            new SeminarParticipantGain(2,"Worker B",0m)});
        Assert.AreEqual("Colby Potter visits DNA Performance Center",result.News.Headline);
        Assert.IsFalse(result.News.Article.Contains("0.75"));
        Assert.AreEqual("Colby Potter visited Performance Center",result.Email.Subject);
        Assert.IsTrue(result.Email.Message.Contains("Worker A: +0.75 Experience"));
        Assert.IsFalse(result.Email.Message.Contains("Worker B"));
        Assert.AreEqual(2,result.Email.RecipientCompanyIds.Count);
        Assert.AreEqual(1,result.ExperienceGains.Count);
        var none=SeminarRules.CreateReport("Mentor","Facility","Dojo",SeminarOutcome.Poor,3,null,
            Array.Empty<SeminarParticipantGain>());
        Assert.IsTrue(none.Email.Message.Contains("No workers"));
        Assert.AreEqual(1,none.Email.RecipientCompanyIds.Count);
        Assert.AreEqual(0,none.ExperienceGains.Count);
    }
}
