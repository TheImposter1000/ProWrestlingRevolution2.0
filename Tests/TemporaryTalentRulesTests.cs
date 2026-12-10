using Microsoft.VisualStudio.TestTools.UnitTesting;
using PWR.Gameplay.ChildCompanies;
using PWR.Gameplay.CompanyRelationships;

namespace PWR.Tests;
[TestClass]
public sealed class TemporaryTalentRulesTests
{
    private static readonly DateOnly Date=new(2026,12,10);
    private static TalentContract<string> Contract(int worker=10,int employer=1,int id=100)=>new(new(id,worker,employer,employer,"Original terms"),Date.AddYears(2),6500m,200m);
    private static TemporaryTalentAssignment[] Empty()=>Array.Empty<TemporaryTalentAssignment>();
    private static TalentTransaction Offer(int uid,int a=1,int b=2)=>new(uid,a,b,TalentTransactionType.Offer,Date,null,0m,null,TalentTransactionStatus.Proposed);
    private static TalentTransactionWorker Worker(int uid,int transaction,int worker=10,int a=1,int b=2)=>new(uid,transaction,worker,worker*10,a,b,null,true);

    [TestMethod]
    public void AppearanceLoansCountCompletedShowsOnlyAndExpire()
    {
        var c=Contract();
        var loan=TemporaryTalentRules.AppearanceLoan(1,c,2,Date,Date.AddMonths(12),2,true,true,Empty());
        var first=TemporaryTalentRules.CompleteAppearance(loan,1,Date,2,true,true,Array.Empty<LoanAppearance>());
        Assert.AreEqual(1,first.Assignment.RemainingAppearances);
        Assert.AreEqual(200m,first.WorkerPayment);
        Assert.IsNotNull(TemporaryTalentRules.DepartureNotice(first.Assignment,Date,"Worker"));
        Assert.ThrowsExactly<InvalidOperationException>(()=>TemporaryTalentRules.CompleteAppearance(first.Assignment,1,Date,2,true,true,new[]{first.Appearance}));
        var last=TemporaryTalentRules.CompleteAppearance(first.Assignment,2,Date.AddDays(1),2,true,true,new[]{first.Appearance});
        Assert.AreEqual(TemporaryAssignmentStatus.Completed,last.Assignment.Status);
        Assert.IsFalse(TemporaryTalentRules.CanBook(last.Assignment,2,Date.AddDays(1),true));
        Assert.ThrowsExactly<InvalidOperationException>(()=>TemporaryTalentRules.AppearanceLoan(2,c,2,Date,Date.AddMonths(13),10,true,true,Empty()));
    }

    [TestMethod]
    public void DurationLoanPreservesContractAndRoutesWagesExactlyOnce()
    {
        var c=Contract();
        var loan=TemporaryTalentRules.DurationLoan(1,c,2,Date,6,true,true,true,Empty());
        var roster=TemporaryTalentRules.AssignRoster(loan,c.Contract,Date);
        Assert.AreEqual(1,roster.EmployerCompanyId);
        Assert.AreEqual(2,roster.RosterCompanyId);
        Assert.AreEqual(c.Contract.Terms,roster.Terms);
        Assert.IsFalse(TemporaryTalentRules.CanBook(loan,1,Date,true));
        Assert.IsTrue(TemporaryTalentRules.CanBook(loan,2,Date,true));
        Assert.AreEqual(new AssignmentWages(2,6500m),TemporaryTalentRules.BaseWagePayer(loan,c,Date));
        Assert.AreEqual(new AssignmentWages(1,6500m),TemporaryTalentRules.BaseWagePayer(loan,c,Date.AddMonths(6)));
        Assert.ThrowsExactly<InvalidOperationException>(()=>TemporaryTalentRules.Extend(loan,c,Date,Date.AddMonths(9),true,true,true));
        var extended=TemporaryTalentRules.Extend(loan,c,Date.AddMonths(6).AddDays(-30),Date.AddMonths(9),true,true,true);
        Assert.AreEqual((DateOnly?)Date.AddMonths(9),extended.ExpirationDate);
        Assert.ThrowsExactly<InvalidOperationException>(()=>TemporaryTalentRules.ExceptionalEnd(loan,Date.AddDays(1),false));
        var returned=TemporaryTalentRules.Return(loan,roster,Date.AddMonths(6));
        Assert.AreEqual(c.Contract,returned.Contract);
    }

    [TestMethod]
    public void ExcursionEligibilityUsesDestinationAndConsent()
    {
        var pop=Enumerable.Range(1,72).ToDictionary(i=>i,i=>i<=7?75m:10m);
        var canada=Enumerable.Range(1,7).ToHashSet();
        var other=Enumerable.Range(8,8).ToHashSet();
        Assert.AreEqual(75m,TemporaryTalentRules.DestinationPopularity(pop,canada));
        Assert.IsFalse(TemporaryTalentRules.ExcursionEligible(50m,30m,true));
        Assert.IsTrue(TemporaryTalentRules.ExcursionEligible(49m,75m,true));
        Assert.IsTrue(TemporaryTalentRules.ExcursionEligible(80m,10m,true));
        var relation=new CompanyRelationship(1,"Agreement",1,2,Company2AcceptExcursions:true);
        var loan=TemporaryTalentRules.Excursion(1,Contract(),2,Date,12,true,relation,80m,pop,other,true,true,true,true,4000m,1,Empty());
        Assert.AreEqual(new AssignmentWages(2,4000m),TemporaryTalentRules.BaseWagePayer(loan,Contract(),Date));
        Assert.AreEqual((int?)1,TemporaryTalentRules.Return(loan,TemporaryTalentRules.AssignRoster(loan,Contract().Contract,Date),Date.AddYears(1)).RestoreBaseLocation);
    }

    [TestMethod]
    public void NegotiatedLimitsCountOffersAndSurviveAgreementChanges()
    {
        var old=Enumerable.Range(1,3).Select(i=>Offer(i) with {AcceptanceDate=Date.AddDays(-i),Status=TalentTransactionStatus.Completed}).ToArray();
        var people=old.Select(t=>Worker(t.UID,t.UID)).ToArray();
        Assert.IsFalse(TalentTransactionRules.CheckRollingLimits(Offer(4),new[]{Worker(4,4)},Date,old,people).Accepted);
        Assert.IsFalse(TalentTransactionRules.CheckRollingLimits(Offer(4,1,3),new[]{Worker(4,4,b:3)},Date,old,people).Accepted);
        Assert.IsTrue(TalentTransactionRules.CheckRollingLimits(Offer(4),new[]{Worker(4,4,11)},Date,old,people).Accepted);
        Assert.IsTrue(TalentTransactionRules.CheckRollingLimits(Offer(4),new[]{Worker(4,4)},Date.AddMonths(6),old,people).Accepted);
        var ten=Enumerable.Range(1,10).Select(i=>Offer(i) with {AcceptanceDate=Date,Status=TalentTransactionStatus.Completed}).ToArray();
        Assert.IsFalse(TalentTransactionRules.CheckRollingLimits(Offer(11),new[]{Worker(11,11,99)},Date,ten,Array.Empty<TalentTransactionWorker>()).Accepted);
    }

    [TestMethod]
    public void PermanentTransferUsesRemainingWagesAndPreservesTerms()
    {
        var c=Contract() with {ExpirationDate=Date.AddYears(1)};
        var loan=TemporaryTalentRules.DurationLoan(1,c,2,Date,6,true,true,true,Empty());
        c=c with {Contract=TemporaryTalentRules.AssignRoster(loan,c.Contract,Date)};
        var proposal=Offer(1) with {Type=TalentTransactionType.Transfer,FinancialAmount=78000m,PayingCompanyUID=2};
        var worker=Worker(1,1) with {AssignmentUID=1};
        var result=TalentTransactionRules.AcceptTransfer(proposal,worker,loan,c,Date,true,true,1000m,100000m,
            Array.Empty<TalentTransaction>(),Array.Empty<TalentTransactionWorker>(),(_,_)=>throw new InvalidOperationException());
        Assert.AreEqual(79000m,result.Transaction.Company1Funds);
        Assert.AreEqual(22000m,result.Transaction.Company2Funds);
        Assert.AreEqual(2,result.Contract.EmployerCompanyId);
        Assert.AreEqual("Original terms",result.Contract.Terms);
        Assert.AreEqual(TemporaryAssignmentStatus.Transferred,result.Loan.Status);
        Assert.AreEqual(390000m,TalentTransactionRules.TransferFee(6500m,60m));
    }

    [TestMethod]
    public void DevelopmentalNoticeAndRecallReuseExistingTiming()
    {
        var r=new CompanyRelationship(1,"Agreement",1,2,Company2AcceptDevelopmentals:true);
        var c=Contract();
        var a=TemporaryTalentRules.Developmental(1,c,2,Date,r,false,true,Array.Empty<DevelopmentalTermination>(),Empty());
        var roster=TemporaryTalentRules.AssignRoster(a,c.Contract,Date);
        var recall=TemporaryTalentRules.RequestDevelopmentalRecall(a,roster,Date,true,false);
        Assert.AreEqual(Date.AddMonths(1),recall.EffectiveOn);
        var notice=TemporaryTalentRules.GiveDevelopmentalNotice(r,1,2,Date,Array.Empty<DevelopmentalTermination>());
        Assert.AreEqual(Date.AddDays(30),notice.EffectiveDate);
        Assert.IsFalse(TemporaryTalentRules.CanSendDevelopmental(r,1,2,new[]{notice},false));
        var ended=TemporaryTalentRules.EndDevelopmentalAgreement(notice,notice.EffectiveDate,false,new[]{a}).Single();
        Assert.AreEqual(TemporaryAssignmentStatus.Completed,ended.Status);
        Assert.AreEqual(1,TemporaryTalentRules.Return(ended,roster,notice.EffectiveDate).Contract.RosterCompanyId);
    }
}
