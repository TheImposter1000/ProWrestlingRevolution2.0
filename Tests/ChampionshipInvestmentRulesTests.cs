using Microsoft.VisualStudio.TestTools.UnitTesting;
using PWR.Gameplay.Championships;

namespace PWR.Tests;

[TestClass]
public sealed class ChampionshipInvestmentRulesTests
{
    private static readonly DateOnly Date=new(2026,12,7);
    private static ChampionshipInvestmentAsset Belt(int id=1)=>new(id,"Historic Title","belt.jpg",10,10,
        new DateOnly(1980,1,1),85,ChampionshipStatus.Retired);
    private static CompanyOperatingStatus Status(int id)=>id switch
    {
        10 or 11=>CompanyOperatingStatus.Defunct,20 or 21=>CompanyOperatingStatus.Active,_=>CompanyOperatingStatus.Unknown
    };
    private static ChampionshipOwnershipTransfer[] Empty()=>Array.Empty<ChampionshipOwnershipTransfer>();

    [TestMethod]
    public void PrestigePriceBracketsIncludeEveryBoundary()
    {
        var cases=new (int Prestige,decimal Price)[]{(0,5000m),(19,5000m),(20,10000m),(39,10000m),
            (40,25000m),(59,25000m),(60,50000m),(79,50000m),(80,100000m),(89,100000m),
            (90,250000m),(100,250000m)};
        foreach(var item in cases)Assert.AreEqual(item.Price,ChampionshipInvestmentRules.PurchasePrice(item.Prestige));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(()=>ChampionshipInvestmentRules.PurchasePrice(-1));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(()=>ChampionshipInvestmentRules.PurchasePrice(101));
    }

    [TestMethod]
    public void OnlyRetiredTitlesFromDefunctCompaniesAreEligible()
    {
        var b=Belt();
        Assert.IsTrue(ChampionshipInvestmentRules.Eligible(b,Status,Empty()));
        Assert.IsFalse(ChampionshipInvestmentRules.Eligible(b with {Status=ChampionshipStatus.Active},Status,Empty()));
        Assert.IsFalse(ChampionshipInvestmentRules.Eligible(b with {OriginalCompanyUID=20},Status,Empty()));
        Assert.IsFalse(ChampionshipInvestmentRules.Eligible(b with {CurrentCompanyUID=20},Status,Empty()));
        Assert.IsFalse(ChampionshipInvestmentRules.Eligible(b with {OriginalCompanyUID=null},Status,Empty()));
        Assert.IsFalse(ChampionshipInvestmentRules.Eligible(b with {CurrentCompanyUID=99},Status,Empty()));
        Assert.IsTrue(ChampionshipInvestmentRules.Eligible(b with {CurrentCompanyUID=null},Status,Empty()));
        var options=ChampionshipInvestmentRules.Catalogue(new[]{b,Belt(2) with {Status=ChampionshipStatus.Active}},Status,Empty());
        Assert.AreEqual(b,options.Single().Championship);
        Assert.AreEqual(100000m,options.Single().PurchasePrice);
    }

    [TestMethod]
    public void PurchaseChangesOnlyCurrentOwnerAndChargesOnce()
    {
        var b=Belt();
        Assert.IsFalse(ChampionshipInvestmentRules.CanPurchase(b,20,99999m,Status,Empty()));
        Assert.IsFalse(ChampionshipInvestmentRules.CanPurchase(b,10,100000m,Status,Empty()));
        var purchase=ChampionshipInvestmentRules.Purchase(b,20,1,Date,100000m,Status,Empty());
        Assert.AreEqual(0m,purchase.FundsAfter);
        Assert.AreEqual(b with {CurrentCompanyUID=20},purchase.Championship);
        Assert.AreEqual(ChampionshipStatus.Retired,purchase.Championship.Status);
        Assert.AreEqual(100000m,purchase.Transfer.AcquisitionCost);
        Assert.AreEqual((int?)10,purchase.Transfer.PreviousCompanyUID);
        Assert.AreEqual(0,ChampionshipInvestmentRules.Catalogue(new[]{purchase.Championship},Status,new[]{purchase.Transfer}).Count);
        Assert.IsFalse(ChampionshipInvestmentRules.Eligible(b,Status,new[]{purchase.Transfer}));
        Assert.IsFalse(ChampionshipInvestmentRules.Eligible(b with {CurrentCompanyUID=11},Status,new[]{purchase.Transfer}));
        Assert.ThrowsExactly<InvalidOperationException>(()=>ChampionshipInvestmentRules.Purchase(b,21,2,Date,100000m,Status,new[]{purchase.Transfer}));
    }

    [TestMethod]
    public void TakeoverTransfersAllCurrentlyOwnedTitlesWithoutFeesOrStatusChanges()
    {
        var active=Belt() with {CurrentCompanyUID=20,Status=ChampionshipStatus.Active};
        var retired=Belt(2) with {CurrentCompanyUID=20};
        var unrelated=Belt(3);
        int next=0;
        var result=ChampionshipInvestmentRules.TransferForTakeover(new[]{active,retired,unrelated},20,21,Date,Empty(),()=>++next);
        Assert.AreEqual(0m,result.AdditionalCost);
        Assert.AreEqual(2,result.Transfers.Count);
        Assert.IsTrue(result.Transfers.All(t=>t.TransferType==ChampionshipTransferType.CompanyTakeover&&t.AcquisitionCost==0m));
        Assert.AreEqual(active with {CurrentCompanyUID=21},result.Championships[0]);
        Assert.AreEqual(retired with {CurrentCompanyUID=21},result.Championships[1]);
        Assert.AreEqual(unrelated,result.Championships[2]);
        var repeat=ChampionshipInvestmentRules.TransferForTakeover(result.Championships,20,21,Date,result.Transfers,()=>++next);
        Assert.AreEqual(0,repeat.Transfers.Count);
    }
}
