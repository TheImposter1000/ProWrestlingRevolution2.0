using System.IO;
using System.Data;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using PWR.Gameplay.Contracts;
using PWR.Services;
using PWR.ViewModels;

namespace PWR.Tests;

[TestClass]
public class ContractGameplayTests
{
    private static ContractTerms Terms(ContractPay pay=ContractPay.Monthly,decimal wage=1000m) =>
        new(ContractKind.Written,pay,wage,6,true,null,0m,ContractBonus.None,0m,0,0,0,ContractShows.All,
            false,false,false,false,false);
    private static ActiveContract Contract(ContractTerms? terms=null,int uid=1,int company=2) =>
        new(uid,5,company,new DateOnly(2010,1,1),terms??Terms());

    [TestMethod]
    public void ExactMarketAnchorsAndLocalAverage()
    {
        decimal[] ppa=[100,200,350,600,1000,2000,4000,8000,16000,35000];
        decimal[] monthly=[1200,2400,4200,7200,12000,24000,48000,96000,192000,420000];
        for (int i=0;i<10;i++)
        {
            Assert.AreEqual(ppa[i],ContractRules.MarketValue([(i+1)*10m],ContractPay.PerAppearance));
            Assert.AreEqual(monthly[i],ContractRules.MarketValue([(i+1)*10m],ContractPay.Monthly));
        }
        Assert.AreEqual(275m,ContractRules.MarketValue([10m,40m],ContractPay.PerAppearance));
        Assert.AreEqual(1200m,ContractRules.MarketValue([0m],ContractPay.Monthly));
        Assert.AreEqual(3300m,ContractRules.MarketValue([10m,40m],ContractPay.Monthly));
        foreach(var popularity in new decimal[]{0,9.3m,10,21.123m,49.5m,75.75m,100})
            Assert.AreEqual(12m*ContractRules.MarketValue([popularity],ContractPay.PerAppearance),
                ContractRules.MarketValue([popularity],ContractPay.Monthly));
        Assert.AreEqual("United States",ContractSaveService.HomeArea(16));
        Assert.AreEqual("Japan",ContractSaveService.HomeArea(51));
        Assert.ThrowsExactly<ArgumentException>(()=>ContractRules.MarketValue([],ContractPay.Monthly));
    }

    [TestMethod]
    public void CalendarExpiryAndRenegotiationBoundary()
    {
        var c=Contract();
        Assert.AreEqual(new DateOnly(2010,7,1),c.Expires);
        Assert.IsTrue(c.IsActive(new(2010,6,30)));
        Assert.IsFalse(c.IsActive(new(2010,7,1)));
        Assert.IsFalse(ContractRules.CanRenew(c,new(2010,5,31)));
        Assert.IsTrue(ContractRules.CanRenew(c,new(2010,6,1)));
        Assert.IsTrue(ContractRules.ExpiryAlert(c,new(2010,6,1)));
        Assert.IsFalse(ContractRules.ExpiryAlert(c,new(2010,6,2)));
        var h=Contract(Terms() with { Kind=ContractKind.Handshake,Months=-1 });
        Assert.IsNull(h.Expires);
        Assert.IsTrue(ContractRules.CanRenew(h,new(2011,1,1)));
        Assert.IsFalse(ContractRules.CanRenew(h with {Developmental=true},new(2011,1,1)));
    }

    [TestMethod]
    public void ProrationAndIronCladExcludeFutureExtras()
    {
        var c=Contract(Terms() with { IronClad=true, Bonus=ContractBonus.PerShow,BonusAmount=999m,MerchandiseCut=100 });
        Assert.AreEqual(1516.13m,ContractRules.TerminationFee(c,new(2010,5,16)));
        // May includes 16 of 31 days rather than precisely half a calendar month.
        Assert.AreEqual(0m,ContractRules.TerminationFee(c,new(2010,5,16),scandal:true));
        var a=Contract(Terms(ContractPay.PerAppearance,500m) with { IronClad=true,Downside=2000m });
        Assert.AreEqual(2000m,ContractRules.TerminationFee(a,new(2010,6,1)));
    }

    [TestMethod]
    public void MonthlyAndDownsideSettlement()
    {
        var month=new DateOnly(2010,1,1);
        var c=Contract(Terms(ContractPay.PerAppearance,500m) with {Downside=2000m});
        Assert.AreEqual(2000m,ContractRules.MonthlySettlement(c,month,month.AddMonths(1),0m,[]));
        Assert.AreEqual(0m,ContractRules.MonthlySettlement(c,month,month.AddMonths(1),2500m,[]));
        Assert.AreEqual(500m,ContractRules.MonthlySettlement(c,month,month.AddMonths(1),1500m,[]));
        var monthly=Contract(Terms(wage:3100m));
        Assert.AreEqual(2900m,ContractRules.MonthlySettlement(monthly,month,month.AddMonths(1),0m,[month,month.AddDays(1)]));
        Assert.AreEqual(1600m,ContractRules.MonthlySettlement(monthly with {Begins=month.AddDays(15)},month,month.AddMonths(1),0m,[]));
    }

    [TestMethod]
    public void CompletedShowDeduplicatesSegmentsAndConsumesOneAppearance()
    {
        var c=Contract(Terms(ContractPay.PerAppearance,500m) with {Appearances=1,Bonus=ContractBonus.PerEvent,BonusAmount=200m});
        var payment=ContractRules.CompletedShow([c,c,c],new(2010,2,1),ContractShowKind.Event).Single();
        Assert.AreEqual(500m,payment.Wage);
        Assert.AreEqual(200m,payment.Bonus);
        Assert.AreEqual(0,payment.Contract.Terms.Appearances);
        Assert.IsTrue(payment.Expires);
        Assert.IsFalse(payment.Contract.IsActive(new(2010,2,1)));
    }

    [TestMethod]
    public void CatalogueRestrictionsAndLegacyCodes()
    {
        foreach(var show in Enum.GetValues<ContractShows>())
            Assert.AreEqual(show,ContractRules.FromLegacyShows(ContractRules.ToLegacyShows(show)));
        Assert.ThrowsExactly<InvalidOperationException>(()=>ContractRules.FromLegacyShows(4));
        foreach(var role in Enum.GetValues<ContractRole>())
        {
            Assert.IsTrue(ContractRules.AllowsRole(0,role,true));
            Assert.IsFalse(ContractRules.AllowsRole(0,role,false));
            for(int code=1;code<=7;code++) Assert.AreEqual(code==(int)role,ContractRules.AllowsRole(code,role,true));
            Assert.AreEqual(role!=ContractRole.Wrestler,ContractRules.AllowsRole(8,role,true));
        }
        Assert.IsFalse(ContractRules.AllowsShow(ContractShows.NoHouseShows,ContractShowKind.House));
        Assert.IsFalse(ContractRules.AllowsShow(ContractShows.EventsAndATelevision,ContractShowKind.OtherTelevision));
        Assert.IsTrue(ContractRules.AllowsShow(ContractShows.EventsAndATelevision,ContractShowKind.ATelevision));
        Assert.IsFalse(ContractRules.AllowsShow(ContractShows.EventsOnly,ContractShowKind.ATelevision));
    }
    [TestMethod]
    public void ExclusivityAndWageMatchingAreIndependent()
    {
        var c=Contract();
        Assert.IsFalse(ContractRules.CanApproachRival(c,new(2010,5,31)));
        Assert.IsTrue(ContractRules.CanApproachRival(c,new(2010,6,1)));
        Assert.IsFalse(ContractRules.CanSign(Terms(),3,new(2010,6,1),[c]));
        Assert.IsTrue(ContractRules.CanSign(Terms(),3,new(2010,7,1),[c]));
        Assert.IsTrue(ContractRules.CanSign(Terms(),3,new(2010,6,1),[c],true));
        var matching=Contract(Terms(wage:500m) with {WageMatching=true},2);
        var unrelated=Contract(Terms(ContractPay.PerAppearance,10000m),3);
        var wages=ContractRules.WageMatching([c,matching,unrelated],new(2010,2,1));
        Assert.AreEqual(1000m,wages[2]); Assert.AreEqual(1,wages.Count);
    }

    [TestMethod]
    public void InterestLabelsAndProvisionalOfferRules()
    {
        Assert.AreEqual("Is completely uninterested",ContractNegotiationRules.Classification(10));
        Assert.AreEqual("Is very uninterested",ContractNegotiationRules.Classification(11));
        Assert.AreEqual("Is reluctant",ContractNegotiationRules.Classification(40));
        Assert.AreEqual("Is open to negotiations",ContractNegotiationRules.Classification(41));
        Assert.AreEqual("Is interested",ContractNegotiationRules.Classification(61));
        Assert.AreEqual("Is very interested",ContractNegotiationRules.Classification(76));
        Assert.AreEqual("Is extremely interested",ContractNegotiationRules.Classification(91));
        Assert.AreEqual(50m,ContractNegotiationRules.Interest(new()));
        Assert.AreEqual(62.5m,ContractNegotiationRules.Interest(new(WorkerRelationshipPercent:25)));
        var rich=Terms(wage:2000m);
        Assert.AreEqual(OfferResponse.Accepted,ContractNegotiationRules.Evaluate(rich,1000m,new(),0,true,false).Response);
        Assert.AreEqual(OfferResponse.Counteroffer,ContractNegotiationRules.Evaluate(rich,1000m,new(),0,true,false,90m).Response);
        Assert.AreEqual(OfferResponse.Rejected,ContractNegotiationRules.Evaluate(rich,1000m,new(),0,false,false).Response);
        Assert.AreEqual(OfferResponse.Accepted,ContractNegotiationRules.Evaluate(rich,1000m,new(WorkerAttributes:20),0,true,true).Response);
        var withdrawal=new DateOnly(2010,1,1);
        Assert.IsFalse(ContractNegotiationRules.MayApproach(withdrawal.AddDays(29),withdrawal));
        Assert.IsTrue(ContractNegotiationRules.MayApproach(withdrawal.AddDays(30),withdrawal));
    }

    [TestMethod]
    public void TravelAndMerchandiseAmounts()
    {
        var terms=Terms() with {TravelCover=true,MerchandiseCut=25};
        decimal[] costs=[0,25,75,150,250,350];
        foreach(var travel in Enum.GetValues<ContractTravel>())
            Assert.AreEqual(costs[(int)travel],ContractRules.TravelExpense(terms,travel));
        Assert.AreEqual(0m,ContractRules.TravelExpense(terms with {Touring=true},ContractTravel.International));
        Assert.AreEqual(250m,ContractRules.MerchRoyalty(terms,1000m,5m));
    }

    [TestMethod]
    public void RosterProjectionUsesNumericWageAndActualExpiry()
    {
        var table=new DataTable();
        foreach(var name in new[]{"UID","Employee","Employer","ContractType","Pay","ExpiresIn","ShowsControl"})
            table.Columns.Add(name,typeof(int));
        table.Columns.Add("ContractBegins",typeof(DateTime)); table.Columns.Add("Wage",typeof(decimal));
        table.Columns.Add("Exclusive",typeof(bool));
        var row=table.Rows.Add(1,2,3,1,2,6,0,new DateTime(2010,1,1),1200m,true);
        var result=ContractSaveService.Display(row,new(2010,1,1),"DNA");
        Assert.AreEqual("Exclusive Written",result.Type);
        Assert.AreEqual("$1,200 / month",result.Pay);
        Assert.AreEqual("01 Jul 2010",result.Expires);
        Assert.IsFalse(result.KeyPoints.Any(x=>x.Contains("Employer")));
        row["ExpiresIn"]=0;
        Assert.IsNotNull(ContractSaveService.Display(row,new(2010,1,1),"DNA").Error);
    }

    private static DataTable StartingTable()
    {
        var t=new DataTable();
        foreach(var field in new[]{"UID","Employee","Employer","ContractType","Pay","ExpiresIn","ShowsControl"})
            t.Columns.Add(field,typeof(int));
        t.Columns.Add("ContractBegins",typeof(DateTime));
        t.Columns.Add("Wage",typeof(decimal));
        return t;
    }

    [TestMethod]
    public void NewGameResolvesRandomAndBlankWageUsingSelectedEmployerAndPaymentType()
    {
        var t=StartingTable();
        var row=t.Rows.Add(23,5,2,1,2,0,0,DBNull.Value,DBNull.Value);
        var start=new DateOnly(2010,1,1);
        var updates=ContractSaveService.StartingUpdates(row,start,(worker,company,pay)=>
        {
            Assert.AreEqual(5,worker);
            Assert.AreEqual(2,company);
            Assert.AreEqual(ContractPay.Monthly,pay);
            return ContractRules.MarketValue([30m],pay);
        });
        Assert.AreEqual(new DateTime(2010,1,1),updates["ContractBegins"]);
        Assert.AreEqual(4200m,updates["Wage"]);
        Assert.IsTrue(ContractRules.FixedMonths.Contains((int)updates["ExpiresIn"]));
        // Planning is not a write to the editor row; only the save transaction applies it.
        Assert.AreEqual(DBNull.Value,row["Wage"]);
        Assert.AreEqual(0,row["ExpiresIn"]);
        foreach(var field in updates) row[field.Key]=field.Value;
        Assert.AreEqual(0,ContractSaveService.StartingUpdates(row,start,(_,_,_)=>throw new AssertFailedException("Existing wages must not reroll.")).Count);
        Assert.AreEqual(4200m,ContractSaveService.FromRow(row).Terms.Wage);
        Assert.IsNotNull(ContractSaveService.FromRow(row).Expires);
    }

    [TestMethod]
    public void StartingHandshakeIsOngoingAndExplicitWagesAndDatesDoNotChange()
    {
        var t=StartingTable();
        var row=t.Rows.Add(24,5,2,2,1,0,0,new DateTime(2009,10,1),500m);
        var changes=ContractSaveService.StartingUpdates(row,new DateOnly(2010,1,1),(_,_,_)=>throw new AssertFailedException("Explicit wage must be kept."));
        Assert.AreEqual(1,changes.Count);
        Assert.AreEqual(-1,changes["ExpiresIn"]);
        Assert.AreEqual(500m,row["Wage"]);
        Assert.AreEqual(new DateTime(2009,10,1),row["ContractBegins"]);
        row["ExpiresIn"]=-1;
        Assert.AreEqual(0,ContractSaveService.StartingUpdates(row,new DateOnly(2010,1,1),(_,_,_)=>0m).Count);
    }

    [TestMethod]
    public void UnversionedLegacyPayOrDateDurationIsFlaggedWithoutChangingSource()
    {
        var t=StartingTable();
        var row=t.Rows.Add(24,5,2,1,0,0,0,new DateTime(2010,1,1),500m);
        var start=new DateOnly(2010,1,1);
        Assert.ThrowsExactly<InvalidDataException>(()=>ContractSaveService.StartingUpdates(row,start,(_,_,_)=>0m));
        Assert.AreEqual(0,row["Pay"]);
        Assert.IsNotNull(ContractSaveService.Display(row,start,"DNA").Error);
        // Older generated exports stored a calendar date in the duration column.
        var legacy=StartingTable();
        legacy.Columns["ExpiresIn"]!.DataType=typeof(string);
        var imported=legacy.Rows.Add(25,5,2,1,2,"2010-12-31",0,new DateTime(2010,1,1),500m);
        Assert.ThrowsExactly<InvalidDataException>(()=>ContractSaveService.StartingUpdates(imported,start,(_,_,_)=>0m));
        Assert.AreEqual("2010-12-31",imported["ExpiresIn"]);
        StringAssert.Contains(ContractSaveService.Display(imported,start,"DNA").Error!, "ExpiresIn");
    }

    [TestMethod]
    public void NewWorkerWithoutPopularityRowReceivesZeroDefaultsAndMarketWage()
    {
        // The editor does not always create a related popularity row when creating a worker.
        var defaults=ContractSaveService.StartingPopularityDefaults(2203);
        Assert.AreEqual(73,defaults.Count);
        Assert.AreEqual(2203,defaults["WorkerUID"]);
        var popularity=new DataTable();
        popularity.Columns.Add("WorkerUID",typeof(int));
        foreach(var column in WorkerSpecializedLayouts.PopularityColumns)
        {
            Assert.AreEqual((byte)0,defaults[column]);
            popularity.Columns.Add(column,typeof(byte));
        }
        var row=popularity.NewRow();
        foreach(var field in defaults) row[field.Key]=field.Value;
        popularity.Rows.Add(row);
        var market=ContractSaveService.RegionalMarket(row,ContractSaveService.HomeArea(16),ContractPay.Monthly);
        Assert.AreEqual(1200m,market);
        var contracts=StartingTable();
        var draft=contracts.Rows.Add(1382,2203,92,1,2,0,0,new DateTime(2010,1,1),DBNull.Value);
        var updates=ContractSaveService.StartingUpdates(draft,new DateOnly(2010,1,1),(_,_,_)=>market);
        Assert.AreEqual(1200m,updates["Wage"]);
        Assert.IsTrue(ContractRules.FixedMonths.Contains((int)updates["ExpiresIn"]));
    }

    private sealed class FixedDraw(int draw) : Random
    {
        public override int Next(int maxValue) => draw>=0 && draw<maxValue ? draw
            : throw new AssertFailedException($"Draw {draw} outside {maxValue}.");
        public override int Next(int minValue,int maxValue) => minValue+Next(maxValue-minValue);
    }

    [TestMethod]
    public void RandomWrittenTermsUseExactWeightsAndNoOneMonth()
    {
        var start=new DateOnly(2010,1,1);
        var counts=Enumerable.Range(0,1000).Select(draw=>StartingContractRules.WrittenDuration(start,start,new FixedDraw(draw)))
            .GroupBy(code=>code).ToDictionary(g=>g.Key,g=>g.Count());
        CollectionAssert.AreEqual(new[]{50,150,100,300,100,150,80,30,20,10,4,3,2,1},
            new[]{3,6,9,12,18,24,36,48,60,72,84,96,108,120}.Select(code=>counts[code]).ToArray());
        Assert.IsFalse(counts.ContainsKey(1));
        Assert.AreEqual(6,StartingContractRules.WrittenDuration(start,start.AddMonths(3),new FixedDraw(0)));
        Assert.AreEqual(120,StartingContractRules.WrittenDuration(start,start.AddMonths(119),new FixedDraw(0)));
        Assert.ThrowsExactly<InvalidDataException>(()=>StartingContractRules.WrittenDuration(start,start.AddMonths(120),new FixedDraw(0)));
    }

    [TestMethod]
    public void AutomaticPushUsesRelativeHomeRegionRatherThanAbsolutePopularity()
    {
        Assert.AreEqual(6,StartingContractRules.AutomaticPush(60,50));
        Assert.AreEqual(5,StartingContractRules.AutomaticPush(55,50));
        Assert.AreEqual(4,StartingContractRules.AutomaticPush(50,50));
        Assert.AreEqual(4,StartingContractRules.AutomaticPush(46,50));
        Assert.AreEqual(3,StartingContractRules.AutomaticPush(45,50));
        Assert.AreEqual(2,StartingContractRules.AutomaticPush(35,50));
        Assert.AreEqual(1,StartingContractRules.AutomaticPush(25,50));
        Assert.AreEqual(4,StartingContractRules.AutomaticPush(0,0));
    }

    [TestMethod]
    public void RandomCareerLastTurnUsesExactWeightsAndDebutBoundary()
    {
        var date=new DateOnly(2010,1,1);
        // The first draw selects the classification; the second draw selects a date.
        var counts=Enumerable.Range(0,100).Select(draw=>StartingContractRules.CareerTurn(date,date.AddYears(-10),[],new SequenceDraw(draw,0))!)
            .GroupBy(turn=>turn.Code).ToDictionary(g=>g.Key,g=>g.Count());
        CollectionAssert.AreEqual(new[]{10,25,30,20,10,3,2},Enumerable.Range(1,7).Select(code=>counts[code]).ToArray());
        var recent=StartingContractRules.CareerTurn(date,date.AddDays(-1),[],new SequenceDraw(0,0))!;
        Assert.AreEqual(1,recent.Code);
        Assert.AreEqual(date.AddDays(-1),recent.Date);
        Assert.IsNull(StartingContractRules.CareerTurn(date,date.AddDays(1),[],new FixedDraw(0)));
        var manual=StartingContractRules.CareerTurn(date,date.AddYears(-10),[5,3],new FixedDraw(0))!;
        Assert.AreEqual(3,manual.Code);
        Assert.AreEqual(manual.Code,StartingContractRules.TurnCode(date,manual.Date));
        var veteran=StartingContractRules.CareerTurn(date,date.AddYears(-20),[7],new FixedDraw(0))!;
        Assert.AreEqual(7,StartingContractRules.TurnCode(date,veteran.Date));
    }

    private sealed class SequenceDraw(params int[] draws) : Random
    {
        private int index;
        public override int Next(int maxValue)
        {
            var draw=draws[index++];
            Assert.IsTrue(draw>=0 && draw<maxValue);
            return draw;
        }
    }

    [TestMethod]
    public void ExactMomentumAndUniformGimmickDistributions()
    {
        var counts=Enumerable.Range(0,100).Select(draw=>StartingContractRules.RandomMomentum(new FixedDraw(draw)))
            .GroupBy(code=>code).ToDictionary(g=>g.Key,g=>g.Count());
        CollectionAssert.AreEqual(new[]{1,2,4,8,15,40,15,8,5,2},Enumerable.Range(1,10).Select(code=>counts[code]).ToArray());
        Assert.AreEqual(55m,StartingContractRules.MomentumScore(6));
        for(int i=1;i<=6;i++) Assert.AreEqual(i,StartingContractRules.RandomGimmickRating(new FixedDraw(i-1)));
        for(int i=1;i<=4;i++) Assert.AreEqual(i,StartingContractRules.RandomGimmickStatus(new FixedDraw(i-1)));
    }

    [TestMethod]
    public void AutomaticMerchandiseUsesWorldwidePerceptionAtExactCutoffs()
    {
        foreach(var (pop,cut) in new (decimal,int)[]{(0,5),(19.99m,5),(20,10),(40,20),(60,30),(80,40),(100,40)})
            Assert.AreEqual(cut,StartingContractRules.AutomaticMerchandiseCut(Enumerable.Repeat(pop,72)));
        Assert.AreEqual(5,StartingContractRules.AutomaticMerchandiseCut(new[]{100m}.Concat(Enumerable.Repeat(0m,71))));
        Assert.ThrowsExactly<InvalidDataException>(()=>StartingContractRules.AutomaticMerchandiseCut([100m]));
    }

    [TestMethod]
    public void StartingPresentationWritesOnlyExplicitRandomOrAutomaticAndInitializesMomentumScores()
    {
        var t=new DataTable();
        foreach(var col in new[]{"Push","RosterUsage","LastTurn","Momentum","GimmickRating","GimmickStatus","MerchandiseCut"})
            t.Columns.Add(col,typeof(int));
        t.Columns.Add("Wrestler",typeof(bool));
        t.Columns.Add("PartTime",typeof(bool));
        t.Columns.Add("ShortTermMomentum",typeof(double));
        t.Columns.Add("LongTermMomentum",typeof(double));
        var row=t.Rows.Add(0,0,0,0,0,0,0,true,false,DBNull.Value,DBNull.Value);
        var updates=ContractSaveService.StartingPresentationUpdates(row,()=>4,()=>10,3,new FixedDraw(0));
        Assert.AreEqual(4,updates["Push"]);
        Assert.AreEqual(3,updates["LastTurn"]);
        Assert.AreEqual(1,updates["Momentum"]);
        Assert.AreEqual(5d,updates["ShortTermMomentum"]);
        Assert.AreEqual(5d,updates["LongTermMomentum"]);
        Assert.AreEqual(1,updates["GimmickRating"]);
        Assert.AreEqual(1,updates["GimmickStatus"]);
        Assert.AreEqual(10,updates["MerchandiseCut"]);
        Assert.AreEqual(0,row["Push"]);
        foreach(var field in updates) row[field.Key]=field.Value;
        Assert.AreEqual(0,ContractSaveService.StartingPresentationUpdates(row,()=>throw new AssertFailedException(),
            ()=>throw new AssertFailedException(),7,new FixedDraw(0)).Count);
        row["Push"]=0;row["RosterUsage"]=6;
        Assert.AreEqual(0,ContractSaveService.StartingPresentationUpdates(row,()=>throw new AssertFailedException(),
            ()=>throw new AssertFailedException(),7,new FixedDraw(0)).Count);
        row["GimmickRating"]=DBNull.Value;
        Assert.AreEqual(0,ContractSaveService.StartingPresentationUpdates(row,()=>throw new AssertFailedException(),
            ()=>throw new AssertFailedException(),7,new FixedDraw(0)).Count);
    }
}
