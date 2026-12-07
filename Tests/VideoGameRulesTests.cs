using Microsoft.VisualStudio.TestTools.UnitTesting;
using PWR.Gameplay.ChildCompanies;
using PWR.Gameplay.VideoGames;

namespace PWR.Tests;

[TestClass]
public sealed class VideoGameRulesTests
{
    private static readonly DateOnly Start = new(2020,1,15);
    private static GameDeveloper Developer() => new(10,"Studio","studio.png",85,70,80,75,65,
        new(2000,1,1),null,new Dictionary<GameType,DeveloperLevel>
        {{GameType.WrestlingSimulation,DeveloperLevel.MajorStudio},{GameType.Action,DeveloperLevel.EstablishedStudio}},
        new HashSet<int>{1,2});
    private static DeveloperAgreement Agreement() => new(1,3,10,Start,Start.AddYears(3),
        new HashSet<GameType>{GameType.WrestlingSimulation,GameType.Action},
        new HashSet<GameType>{GameType.WrestlingSimulation},new(FundingArrangement.FullyFunded,1m,.8m));
    private static GameCommission Commission(DevelopmentPaymentMethod payment) =>
        new(20,3,"Wrestling Game",GameType.WrestlingSimulation,GameSize.Medium,InvestmentLevel.Standard,
            new[]{1,2},new[]{101},payment,null);
    private static GameProject Project(DevelopmentPaymentMethod payment = DevelopmentPaymentMethod.Monthly, int months = 18)
    {
        var d=Developer(); var a=Agreement(); var c=Commission(payment);
        var q=VideoGameInvestmentRules.Quote(DeveloperLevel.MajorStudio,c.Size,c.Investment,d.Popularity,
            a.Funding,0m,0m,months,Start);
        return VideoGameProjectRules.Begin(c,d,a,q,Start,new[]{101,102},10_000_000m,true);
    }

    [TestMethod]
    public void UnlockAndSpecializationPricing()
    {
        foreach(var size in Enum.GetValues<CompanySize>())
            Assert.AreEqual((int)size >= (int)CompanySize.Regional,VideoGameInvestmentRules.MeetsCompanySize(size));
        Assert.AreEqual(10,Enum.GetValues<GameType>().Length);
        Assert.AreEqual(DeveloperLevel.MajorStudio,VideoGameInvestmentRules.LevelFor(Developer(),GameType.WrestlingSimulation));
        Assert.AreEqual(DeveloperLevel.EstablishedStudio,VideoGameInvestmentRules.LevelFor(Developer(),GameType.Action));
        var costs = new[]{100_000m,350_000m,1_250_000m,4_000_000m,10_000_000m};
        foreach(var level in Enum.GetValues<DeveloperLevel>())
            Assert.AreEqual(costs[(int)level-1],VideoGameInvestmentRules.BaseDevelopmentCost(level));
        var multipliers = new[]{.50m,.65m,.75m,.85m,.95m,1m,1.15m,1.30m,1.50m,2m};
        for(int i=0;i<=100;i++)
            Assert.AreEqual(multipliers[Math.Min(i/10,9)],VideoGameInvestmentRules.PopularityMultiplier(i));
        var q=VideoGameInvestmentRules.Quote(DeveloperLevel.AAAStudio,GameSize.Large,InvestmentLevel.Premium,85,
            new(FundingArrangement.CoFunded,.5m,.5m),100_000m,0m,24,Start);
        Assert.AreEqual(60_000_000m,q.BaseCalculatedCost);
        Assert.AreEqual(60_100_000m,q.TotalDevelopmentCost);
        Assert.AreEqual(30_050_000m,q.CompanyContribution);
        Assert.AreEqual(Start.AddMonths(24),q.ExpectedReleaseDate);
    }

    [TestMethod]
    public void ExclusivityIsGenreSpecificAndHistorical()
    {
        var d=Developer(); var a=Agreement();
        Assert.IsFalse(VideoGameInvestmentRules.SpecializationAvailable(4,10,GameType.WrestlingSimulation,Start,new[]{a}));
        Assert.IsTrue(VideoGameInvestmentRules.SpecializationAvailable(4,10,GameType.Action,Start,new[]{a}));
        Assert.IsTrue(VideoGameInvestmentRules.SpecializationAvailable(4,10,GameType.WrestlingSimulation,a.ExpiresOn,new[]{a}));
        var other=a with { Id=2,CompanyId=4,ContractedSpecializations=new HashSet<GameType>{GameType.Action},
            ExclusiveSpecializations=new HashSet<GameType>() };
        Assert.IsTrue(VideoGameInvestmentRules.CanNegotiate(CompanySize.Regional,d,other,new[]{a}));
        Assert.IsFalse(VideoGameInvestmentRules.CanNegotiate(CompanySize.Regional,d,
            other with { ContractedSpecializations=new HashSet<GameType>{GameType.WrestlingSimulation} },new[]{a}));
        Assert.IsFalse(VideoGameInvestmentRules.DeveloperAvailable(d, new(1999,12,31)));
        var platforms=new Dictionary<int,GamingPlatform>{{1,new(1,"Maker","First",new(2010,1,1),null)},
            {2,new(2,"Maker","Second",new(2021,1,1),null)}};
        Assert.IsFalse(VideoGameInvestmentRules.CompatiblePlatforms(d,new[]{1,2},platforms,Start));
        Assert.IsTrue(VideoGameInvestmentRules.CompatiblePlatforms(d,new[]{1,2},platforms,new(2022,1,1)));
        Assert.IsFalse(VideoGameInvestmentRules.CompatiblePlatforms(d,new[]{1,2},platforms,new(2022,1,1),new HashSet<int>{1}));
    }

    [TestMethod]
    public void PaymentsReconcileAndDoNotRepeat()
    {
        var p=Project(); var funds=10_000_000m;
        var first=VideoGameProjectRules.CalculatePayment(p,1);
        Assert.IsTrue(first.AmountDue>0m);
        p=VideoGameProjectRules.ApplyPayment(p,1,funds);
        Assert.AreEqual(0m,VideoGameProjectRules.CalculatePayment(p,1).AmountDue);
        p=VideoGameProjectRules.ApplyPayment(p,18,funds);
        Assert.AreEqual(p.Quote.CompanyContribution,p.DevelopmentPaid);
        Assert.AreEqual(0m,VideoGameProjectRules.CalculatePayment(p,18).AmountDue);
        var upfront=Project(DevelopmentPaymentMethod.Upfront);
        Assert.AreEqual(upfront.Quote.CompanyContribution,upfront.DevelopmentPaid);
        Assert.AreEqual(0m,VideoGameProjectRules.CalculatePayment(upfront,18).AmountDue);
        var licensed=VideoGameInvestmentRules.Quote(DeveloperLevel.Independent,GameSize.Mini,InvestmentLevel.Budget,
            20,new(FundingArrangement.Licensed,0m,.1m),0m,0m,6,Start);
        Assert.AreEqual(0m,licensed.CompanyContribution);
    }

    [TestMethod]
    public void RostersLockAndReleasePreservesSnapshot()
    {
        var p=Project();
        Assert.AreEqual(Start.AddMonths(12),VideoGameProjectRules.RosterLockDate(Start,p.ExpectedReleaseDate));
        p=VideoGameProjectRules.Advance(p,Start.AddMonths(11),50,p.ExpectedReleaseDate,new[]{101,103});
        Assert.IsFalse(p.Roster.IsFinalized);
        p=VideoGameProjectRules.Advance(p,Start.AddMonths(12),65,p.ExpectedReleaseDate,new[]{101,104});
        Assert.IsTrue(p.Roster.IsFinalized);
        p=VideoGameProjectRules.Advance(p,Start.AddMonths(19),100,Start.AddMonths(19),new[]{101,105});
        Assert.IsTrue(p.Roster.WorkerIds.Contains(104));
        Assert.IsFalse(p.Roster.WorkerIds.Contains(105));
        var release=VideoGameProjectRules.Release(p,Start.AddMonths(19),"Company","Studio",new[]{"Platform"},
            new[]{"Star"},new(92,48),500_000,250,new[]{101,105});
        Assert.AreEqual(ProjectStatus.Released,release.Project.Status);
        Assert.AreEqual(1_250_000L,release.Game.Details.FirstMonthCopies);
        Assert.AreEqual(CommercialPerformance.Blockbuster,release.Game.Details.Performance);
        Assert.IsTrue(release.News.Article.Contains("Star"));
        Assert.IsTrue(release.News.Article.Contains("Acclaimed"));
        var awards=VideoGameSalesRules.WorkerPopularityAwards(release.Project,(_,cap)=>cap,false);
        Assert.AreEqual(20,awards.Single(a=>a.WorkerId==101).Increase);
        Assert.AreEqual(5,awards.Single(a=>a.WorkerId==104).Increase);
        Assert.AreEqual(0,VideoGameSalesRules.WorkerPopularityAwards(release.Project,(_,cap)=>cap,true).Count);
        Assert.IsTrue(Project(months:5).Roster.IsFinalized);
        Assert.IsTrue(Project(months:6).Roster.IsFinalized);
    }

    [TestMethod]
    public void SalesAndRevenueRangesAndLifetimeTail()
    {
        foreach(var size in Enum.GetValues<GameSize>())
        foreach(var performance in Enum.GetValues<CommercialPerformance>())
        {
            var expected=VideoGameSalesRules.ExpectedSalesRange(size);
            var band=VideoGameSalesRules.PerformancePercentRange(performance);
            Assert.AreEqual(performance,VideoGameSalesRules.ClassifyPerformance(band.Minimum));
            Assert.AreEqual(performance,VideoGameSalesRules.ClassifyPerformance(band.Maximum));
            Assert.AreEqual((long)decimal.Floor(expected.Maximum*band.Maximum/100m),
                VideoGameSalesRules.FirstMonthCopies(size,expected.Maximum,band.Maximum));
        }
        Assert.AreEqual(12_000_000L,VideoGameSalesRules.FirstMonthCopies(GameSize.Massive,3_000_000,400));
        Assert.AreEqual(new DecimalRange(.0025m,.02m),VideoGameSalesRules.LifetimeSalesFractionRange(120));
        Assert.AreEqual(new DecimalRange(0m,.01m),VideoGameSalesRules.LifetimeSalesFractionRange(121));
        var tail=VideoGameSalesRules.MonthlySales(GameSize.Medium,500_000,600,.01m,20m,.8m);
        Assert.AreEqual(5_000L,tail.Copies);
        Assert.AreEqual(80_000m,tail.CompanyRevenue);
        var ratings=VideoGameSalesRules.EvaluateReception(()=>95,()=>35);
        Assert.AreEqual(95,ratings.CriticalReception);
        Assert.AreEqual(35,ratings.ConsumerSatisfaction);
    }

    [TestMethod]
    public void MonthlySalesUpdatesHistoryOnlyOnce()
    {
        var p=Project();
        p=VideoGameProjectRules.Advance(p,p.ExpectedReleaseDate,100,p.ExpectedReleaseDate,new[]{101,102});
        var g=VideoGameProjectRules.Release(p,p.ExpectedReleaseDate,"Company","Studio",new[]{"Platform"},new[]{"Star"},
            new(70,80),100_000,100,new[]{101,102}).Game;
        var first=VideoGameSalesRules.ProcessMonth(g,1,1m,20m);
        Assert.AreEqual(100_000L,first.Game.LifetimeCopies);
        Assert.AreEqual(1_600_000m,first.Game.LifetimeCompanyRevenue);
        var repeat=VideoGameSalesRules.ProcessMonth(first.Game,1,1m,20m);
        Assert.IsFalse(repeat.Applied);
        Assert.AreEqual(first.Game,repeat.Game);
        var second=VideoGameSalesRules.ProcessMonth(first.Game,2,.5m,20m);
        Assert.AreEqual(150_000L,second.Game.LifetimeCopies);
        Assert.AreEqual(2_400_000m,second.Game.LifetimeCompanyRevenue);
        Assert.AreEqual(second.Game.LifetimeCompanyRevenue-g.Details.CompanyContribution,
            VideoGameSalesRules.ProjectProfitOrLoss(second.Game));
        Assert.AreEqual(second.Game.LifetimeCopies,VideoGameSalesRules.RecordsCandidate(second.Game).LifetimeCopies);
    }
}
