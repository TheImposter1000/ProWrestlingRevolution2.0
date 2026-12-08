using Microsoft.VisualStudio.TestTools.UnitTesting;
using PWR.Booking;
using PWR.Gameplay.ChildCompanies;
using PWR.Gameplay.CommercialPartnerships;
using PWR.Gameplay.Venues;

namespace PWR.Tests;

[TestClass]
public sealed class CompanySponsorshipRulesTests
{
    private static readonly DateOnly Date=new(2026,12,1);
    private static CommercialBrand Brand(int id,EndorsementSignificance significance=EndorsementSignificance.Major)=>
        new(id,"Brand "+id,significance);
    private static CompanySponsorship[] Empty()=>Array.Empty<CompanySponsorship>();
    private static VenueOwnership[] Owners()=>new[]{new VenueOwnership(1,10,1,Date.AddYears(-1),null,5_000_000m,0m)};
    private static NamedVenue Arena()=>new(10,1,10000,VenueManagementType.Balanced,null,"Original Arena","");
    private static SponsorshipProposal Proposal(int brand=1,int company=1,decimal annual=1_200_000m,int months=36)=>
        new(company,brand,SponsorshipType.CorporatePartner,months,annual,Date);
    private static CompanySponsorship Sign(int uid,SponsorshipProposal p,CommercialBrand brand,
        IEnumerable<CompanySponsorship> history,DateOnly? date=null,CompanySize size=CompanySize.Regional)=>
        CompanySponsorshipRules.Sign(uid,p,brand,size,date??Date,true,false,false,"Company",Arena(),Owners(),history).Agreement;

    [TestMethod]
    public void ValuesDurationsAndApprovalAreIndependentOfWorkerEndorsements()
    {
        Assert.IsFalse(CompanySponsorshipRules.FeatureAvailable(CompanySize.Territorial));
        Assert.IsTrue(CompanySponsorshipRules.FeatureAvailable(CompanySize.Regional));
        CollectionAssert.AreEqual(new[]{6,12,24,36,48,60},CompanySponsorshipRules.Durations(SponsorshipType.CorporatePartner).ToArray());
        CollectionAssert.AreEqual(new[]{12,24,36,60,120,240},CompanySponsorshipRules.Durations(SponsorshipType.VenueNamingRights).ToArray());
        Assert.AreEqual(25_000m,CompanySponsorshipRules.BaseAnnualValue(EndorsementSignificance.Minor));
        Assert.AreEqual(10_000_000m,CompanySponsorshipRules.BaseAnnualValue(EndorsementSignificance.Landmark));
        Assert.AreEqual(100_000m,CompanySponsorshipRules.MonthlyPayment(1_200_000m));
        Assert.AreEqual(3_600_000m,CompanySponsorshipRules.TotalValue(1_200_000m,36));
        var p=Proposal();
        Assert.AreEqual(p,CompanySponsorshipRules.RequestApproval(4,p,true).Proposal);
        Assert.ThrowsExactly<InvalidOperationException>(()=>CompanySponsorshipRules.Sign(1,p,Brand(1),
            CompanySize.Regional,Date,true,true,false,"Company",null,Owners(),Empty()));
        Assert.ThrowsExactly<InvalidOperationException>(()=>Sign(1,p,Brand(1),Empty(),size:CompanySize.Local));
        var signing=CompanySponsorshipRules.Sign(1,p,Brand(1),CompanySize.Regional,Date,true,true,true,
            "Company",null,Owners(),Empty());
        Assert.IsFalse(signing.Announcement.PublicBody.Contains("$"));
        Assert.IsTrue(signing.Announcement.PrivateBody.Contains("$3,600,000"));
    }

    [TestMethod]
    public void CombinedLimitAndBrandExclusivityApplyAcrossTypes()
    {
        var corporate=Sign(1,Proposal(),Brand(1),Empty());
        var naming=Proposal(2) with {Type=SponsorshipType.VenueNamingRights,VenueUID=10,SponsoredVenueName="Brand Arena"};
        var named=Sign(2,naming,Brand(2,EndorsementSignificance.Landmark),new[]{corporate});
        var rows=new[]{corporate,named};
        Assert.ThrowsExactly<InvalidOperationException>(()=>Sign(3,Proposal(3),Brand(3),rows));
        Assert.ThrowsExactly<InvalidOperationException>(()=>Sign(3,Proposal(1,2),Brand(1),rows));
        Assert.ThrowsExactly<InvalidOperationException>(()=>Sign(3,naming with {BrandUID=3},
            Brand(3,EndorsementSignificance.Minor),rows));
        Assert.ThrowsExactly<InvalidOperationException>(()=>Sign(3,naming with {CompanyUID=2,BrandUID=3},
            Brand(3,EndorsementSignificance.Minor),rows));
        var minor=Sign(3,Proposal(3),Brand(3,EndorsementSignificance.Minor),rows);
        Assert.AreEqual(SponsorshipStatus.Active,minor.Status);
    }

    [TestMethod]
    public void RenewalStartsAtExpiryAndRemovesWarning()
    {
        var a=Sign(1,Proposal(),Brand(1),Empty());
        var date=a.ExpiryDate.AddDays(-30);
        var p=Proposal() with {StartDate=a.ExpiryDate,AnnualValue=2_400_000m,PreviousAgreementUID=a.UID};
        Assert.AreEqual(0,CompanySponsorshipRules.ExpiryNotices(1,date.AddDays(-1),new[]{a},_=>"Brand").Count);
        Assert.AreEqual(1,CompanySponsorshipRules.ExpiryNotices(1,date,new[]{a},_=>"Brand").Count);
        var b=Sign(2,p,Brand(1),new[]{a},date);
        Assert.AreEqual(SponsorshipStatus.Scheduled,b.Status);
        Assert.IsTrue(CompanySponsorshipRules.Active(a,date));
        Assert.IsFalse(CompanySponsorshipRules.Active(b,date));
        Assert.AreEqual(0,CompanySponsorshipRules.ExpiryNotices(1,date,new[]{a,b},_=>"Brand").Count);
        Assert.AreEqual(SponsorshipStatus.Expired,CompanySponsorshipRules.ProcessDate(a,a.ExpiryDate).Status);
        Assert.AreEqual(SponsorshipStatus.Active,CompanySponsorshipRules.ProcessDate(b,b.StartDate).Status);
        Assert.AreEqual(200_000m,CompanySponsorshipRules.MonthlyPayment(b.AnnualValue));
    }

    [TestMethod]
    public void MonthlyIncomeSupplementsOrdinaryIncomeAndCannotRepeat()
    {
        var a=Sign(1,Proposal(),Brand(1),Empty());
        var b=Sign(2,Proposal(2,annual:900_000m),Brand(2),new[]{a});
        var empty=Array.Empty<SponsorshipPayment>();
        var first=CompanySponsorshipRules.ProcessMonth(a,Date,empty,(_,_)=>1m)!;
        var second=CompanySponsorshipRules.ProcessMonth(b,Date,empty,(_,_)=>1m)!;
        Assert.AreEqual(225_000m,CompanySponsorshipRules.TotalSponsorshipIncome(50_000m,new[]{first,second}));
        Assert.IsNull(CompanySponsorshipRules.ProcessMonth(a,Date,new[]{first},(_,_)=>throw new InvalidOperationException()));
        Assert.IsNull(CompanySponsorshipRules.ProcessMonth(a,a.ExpiryDate,empty,(_,_)=>throw new InvalidOperationException()));
        Assert.ThrowsExactly<InvalidOperationException>(()=>CompanySponsorshipRules.TotalSponsorshipIncome(0m,new[]{first,first}));
    }

    [TestMethod]
    public void VenueSaleAndTerminationPreserveIdentityAndHistoricalName()
    {
        var p=Proposal() with {Type=SponsorshipType.VenueNamingRights,VenueUID=10,SponsoredVenueName="Sponsored Arena"};
        var a=Sign(1,p,Brand(1),Empty());
        var arena=Arena();
        Assert.AreEqual("Sponsored Arena",CompanySponsorshipRules.VenueName(arena,Date,new[]{a}));
        Assert.AreEqual("Original Arena",CompanySponsorshipRules.VenueName(arena,a.ExpiryDate,new[]{a}));
        Assert.AreEqual(600_000m,CompanySponsorshipRules.VoluntaryPenalty(a,2_400_000m));
        var terminated=CompanySponsorshipRules.Terminate(a,Date.AddYears(1),SponsorshipTerminationReason.VoluntaryCompanyTermination,
            1_000_000m,2_400_000m,false,false,0m);
        Assert.AreEqual(400_000m,terminated.FundsAfter);
        Assert.AreEqual("Sponsored Arena",CompanySponsorshipRules.VenueName(arena,Date,new[]{terminated.Agreement}));
        Assert.AreEqual("Original Arena",CompanySponsorshipRules.VenueName(arena,Date.AddYears(1),new[]{terminated.Agreement}));
        var sale=VenueInvestmentRules.Sell(arena,Owners()[0],1,10,Date.AddDays(1),0m,Array.Empty<VenueInvestmentTransaction>());
        var result=CompanySponsorshipRules.OnVenueSale(sale,new[]{a},_=>0m);
        Assert.AreEqual(SponsorshipTerminationReason.VenueSale,result.Agreements.Single().TerminationReason);
        Assert.AreEqual("Original Arena",CompanySponsorshipRules.VenueName(sale.Venue,Date.AddDays(1),result.Agreements));
        Assert.AreEqual(10,sale.Venue.UID);
    }

    [TestMethod]
    public void StartingAgreementsAndScandalTerminationDoNotRequireSigning()
    {
        var a=Sign(1,Proposal(),Brand(1),Empty());
        Assert.AreEqual(a,CompanySponsorshipRules.PreserveStartingAgreement(a,Date));
        Assert.ThrowsExactly<InvalidOperationException>(()=>CompanySponsorshipRules.Terminate(a,Date.AddDays(1),
            SponsorshipTerminationReason.CommercialBrandTermination,0m,0m,false,false,0m));
        var ended=CompanySponsorshipRules.Terminate(a,Date.AddDays(1),SponsorshipTerminationReason.CommercialBrandTermination,
            100m,0m,true,false,0m);
        Assert.AreEqual(100m,ended.FundsAfter);
        Assert.AreEqual(SponsorshipStatus.Terminated,ended.Agreement.Status);
    }
}
