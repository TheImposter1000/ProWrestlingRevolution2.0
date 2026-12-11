using Microsoft.VisualStudio.TestTools.UnitTesting;
using PWR.Gameplay.ChildCompanies;
using PWR.Gameplay.Broadcasting;

namespace PWR.Tests;

[TestClass]
public sealed class BroadcastingRulesTests
{
    private static readonly DateOnly Start = new(2020,1,1);
    private static BroadcasterDefinition Broadcaster(int id=1, int? owner=null) =>
        new(id,"Network","","",null,owner,BroadcasterSize.Huge,BroadcastType.CableCommercial,
            BroadcastStyle.NoFocus,WrestlingStance.Neutral,BroadcastRisk.Medium,
            null,null,BroadcastClosureType.SoftClose,
            new(CompanySize.Regional,null,30,1,null,1,1,1,2,3),
            new Dictionary<int,int>{{1,6},{2,0}});
    private static BroadcastingCompany Company(int id=3,int? parent=null) =>
        new(id,parent,null,CompanySize.Regional,1,2,2,2,new Dictionary<int,decimal>{{1,40m},{2,100m}});
    private static BroadcastingAgreement Agreement() =>
        new(1,1,3,new(ProgrammeKind.Television,10),Start,Start.AddYears(5),null,
            BroadcastTimeSlot.PrimeTime,60,BroadcastPurpose.Default,
            new(BroadcastPaymentArrangement.BroadcastingRights,50_000_000m,0m,0m),
            new(false,new HashSet<int>{1},false));

    [TestMethod]
    public void LookupTypesRetainAllSixteenCombinations()
    {
        Assert.AreEqual(16,Enum.GetValues<BroadcastType>().Length);
        foreach(var type in Enum.GetValues<BroadcastType>())
        {
            var parts=BroadcasterRules.TypeComponents(type);
            Assert.AreEqual(((int)type-1)/4,(int)parts.Platform);
            Assert.AreEqual(((int)type-1)%4,(int)parts.RevenueModel);
        }
    }

    [TestMethod]
    public void ClosureUsesInitialDateForSoftClose()
    {
        var b=Broadcaster() with { ClosesOn=Start.AddYears(1) };
        Assert.IsTrue(BroadcasterRules.IsOperational(b,Start,Start.AddYears(2)));
        Assert.IsFalse(BroadcasterRules.IsOperational(b,Start.AddYears(1),Start.AddYears(2)));
        Assert.IsFalse(BroadcasterRules.IsOperational(b with { ClosureType=BroadcastClosureType.HardClose },Start,Start.AddYears(1)));
        Assert.IsFalse(BroadcasterRules.IsOperational(b with { OpensOn=Start.AddDays(1) },Start,Start));
    }

    [TestMethod]
    public void OwnershipEligibilityCoverageAndCapacity()
    {
        var b=Broadcaster(owner:3);
        Assert.IsTrue(BroadcasterRules.OwnershipAllows(b,Company(4,3)));
        Assert.IsFalse(BroadcasterRules.OwnershipAllows(b,Company(4)));
        var result=BroadcasterRules.EvaluateEligibility(b,Company(),true,true,null,new HashSet<int>{4},1,false,false);
        Assert.IsTrue(result.Eligible);
        Assert.AreEqual(1,result.QualifyingRegions);
        result=BroadcasterRules.EvaluateEligibility(b,Company(),true,true,null,new HashSet<int>{4,5},3,false,false);
        Assert.IsFalse(result.Eligible);
        Assert.IsTrue(BroadcasterRules.AllowsAction(false,true,BroadcastAction.Continue));
        Assert.IsTrue(BroadcasterRules.AllowsAction(false,true,BroadcastAction.WeakerTimeSlot));
        Assert.IsFalse(BroadcasterRules.AllowsAction(false,true,BroadcastAction.Renew));
        Assert.IsFalse(BroadcasterRules.AllowsAction(false,true,BroadcastAction.ImproveTerms));
    }

    [TestMethod]
    public void CoverageAndPopularityAreNotStacked()
    {
        var b=Broadcaster();
        var other=Broadcaster(2) with { Size=BroadcasterSize.Small };
        Assert.AreEqual(.30m,BroadcasterRules.StrongestRegionalMultiplier(1,new[]{b,other}));
        Assert.AreEqual(0m,BroadcasterRules.StrongestRegionalMultiplier(2,new[]{b,other}));
        Assert.AreEqual(.45m,BroadcasterRules.BaseGrowthCeiling(CompanySize.Local));
        Assert.AreEqual(.15m,BroadcasterRules.BaseGrowthCeiling(CompanySize.Global));
        Assert.AreEqual(75m,BroadcasterRules.CombinedRegionalReach(new[]{6,5},level=>(int)level*10m,_=>75m));
        Assert.AreEqual(8,BroadcasterRules.ApplyCoverageChange(7,10));
        Assert.AreEqual(0,BroadcasterRules.ApplyCoverageChange(2,-10));
        var warning=BroadcasterRules.RespondToContentWarning(
            BroadcasterRules.RequiresContentWarning(BroadcastRisk.High,BroadcastRisk.Medium),ContentWarningResponse.Proceed);
        Assert.IsTrue(warning.Warn);
        Assert.IsTrue(warning.MayPerformForLiveAudience);
        Assert.IsTrue(warning.MayRefuseBroadcastOrPenalize);
    }

    [TestMethod]
    public void RenewalAndProtectedRights()
    {
        var a=Agreement();
        Assert.IsTrue(BroadcastAgreementRules.ValidTerm(a.StartsOn,a.ExpiresOn));
        Assert.IsFalse(BroadcastAgreementRules.ValidTerm(a.StartsOn,a.ExpiresOn.AddDays(1)));
        Assert.IsFalse(BroadcastAgreementRules.InRenewalWindow(a,a.ExpiresOn.AddDays(-31)));
        Assert.IsTrue(BroadcastAgreementRules.InRenewalWindow(a,a.ExpiresOn.AddDays(-30)));
        Assert.IsFalse(BroadcastAgreementRules.MayNegotiateReplacement(a,a.ExpiresOn.AddDays(-30),a.ExpiresOn.AddDays(-1)));
        Assert.IsTrue(BroadcastAgreementRules.MayNegotiateReplacement(a,a.ExpiresOn.AddDays(-30),a.ExpiresOn));
        var p=a with { Id=2,BroadcasterId=2,Exclusivity=new(false,new HashSet<int>(),false) };
        Assert.IsTrue(BroadcastAgreementRules.ProtectedRightsConflict(a,p,new HashSet<int>{1},new HashSet<int>{1},false,false));
        Assert.IsFalse(BroadcastAgreementRules.ProtectedRightsConflict(a,p,new HashSet<int>{1},new HashSet<int>{2},false,false));
        Assert.IsFalse(BroadcastAgreementRules.ProtectedRightsConflict(a with { Exclusivity=a.Exclusivity with { OwnBroadcasterException=true } },
            p,new HashSet<int>{1},new HashSet<int>{1},true,false));
        Assert.IsFalse(BroadcastAgreementRules.ProtectedRightsConflict(a,p with { StartsOn=a.ExpiresOn,ExpiresOn=a.ExpiresOn.AddYears(1) },
            new HashSet<int>{1},new HashSet<int>{1},false,false));
    }

    [TestMethod]
    public void MonthlyGuaranteedPaymentsReconcileWithoutViewership()
    {
        var v=BroadcastAgreementRules.CalculateWholeMonthValues(Agreement().FinancialTerms,60);
        Assert.AreEqual(250_000_000m,v.TotalGuaranteedIncome);
        decimal paid=0;
        for(int month=1;month<=60;month++)
        {
            var payment=BroadcastAgreementRules.CalculatePayment(v,month/60m,paid,0m);
            paid=payment.GuaranteedIncomePaidAfter;
            Assert.AreEqual(0m,BroadcastAgreementRules.CalculatePayment(v,month/60m,paid,0m).GuaranteedIncomeDue);
        }
        Assert.AreEqual(250_000_000m,paid);
        Assert.AreEqual(500m,BroadcastAgreementRules.AudienceRevenue(1000m,.5m).CompanyShare);
    }

    [TestMethod]
    public void FailuresRestrictionsAndRecovery()
    {
        var a=Agreement();
        Assert.IsNull(BroadcastComplianceRules.ClassifyRatingFailure(60,60,_=>BroadcastFailureSeverity.Minor));
        Assert.AreEqual((BroadcastFailureSeverity?)BroadcastFailureSeverity.Minor,
            BroadcastComplianceRules.ClassifyRatingFailure(58,60,_=>BroadcastFailureSeverity.Minor));
        var f=BroadcastComplianceRules.CreateFailure(a,8,Start,BroadcastFailureKind.BelowMinimumRating,BroadcastFailureSeverity.Minor);
        Assert.IsNull(BroadcastComplianceRules.CreateFine(f,false,0m));
        Assert.AreEqual(BroadcasterSatisfaction.Satisfied,
            BroadcastComplianceRules.EvaluateSatisfaction(BroadcasterSatisfaction.Concerned,new[]{f},(_,_)=>BroadcasterSatisfaction.Satisfied));
        var r=BroadcastComplianceRules.CreateRestriction(3,BroadcasterSize.Huge,
            RestrictionCircumstance.SevereContractualViolations,Start,(size,_)=>size);
        Assert.IsTrue(BroadcastComplianceRules.IsRestricted(3,BroadcasterSize.Enormous,Start,new[]{r}));
        Assert.IsFalse(BroadcastComplianceRules.IsRestricted(3,BroadcasterSize.Big,Start,new[]{r}));
        Assert.IsFalse(BroadcastComplianceRules.IsRestricted(3,BroadcasterSize.Huge,Start.AddMonths(24),new[]{r}));
        Assert.AreEqual(BroadcastReputationImpact.None,
            BroadcastComplianceRules.ReputationImpact(BroadcastTerminationReason.NormalExpiration));
        Assert.AreEqual(BroadcastReputationImpact.None,
            BroadcastComplianceRules.CloseBroadcaster(1,Start.AddDays(1),new[]{a}).Single().ReputationImpact);
    }

    [TestMethod]
    public void HistoryAndNotificationsRemainPerAgreement()
    {
        var a=Agreement() with { ShowsLeft=2 };
        var history=BroadcastAgreementRules.CreateHistory(a,8,Start,new(1000,null));
        Assert.AreEqual(1000L,history.Viewership);
        Assert.AreEqual((int?)1,BroadcastAgreementRules.DeliverBroadcast(a,Start).ShowsLeft);
        var date=a.ExpiresOn.AddDays(-20);
        var notifications=BroadcastComplianceRules.Notifications(a,date,null,7,true,false);
        Assert.IsTrue(notifications.Any(n=>n.Kind==BroadcastNotificationKind.RenewalAvailable));
        Assert.IsTrue(notifications.Any(n=>n.Kind==BroadcastNotificationKind.BroadcasterWarning));
        Assert.IsFalse(BroadcastComplianceRules.Notifications(a,date,null,7,false,false)
            .Any(n=>n.Kind==BroadcastNotificationKind.BroadcasterWarning));
        Assert.AreEqual(0,BroadcastComplianceRules.Notifications(a,a.ExpiresOn,null,7,true,true).Count);
    }
}
