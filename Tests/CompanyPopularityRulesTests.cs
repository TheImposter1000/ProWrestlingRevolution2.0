using Microsoft.VisualStudio.TestTools.UnitTesting;
using PWR.Booking;
using PWR.Gameplay.Broadcasting;
using PWR.Gameplay.ChildCompanies;
using PWR.Gameplay.CompanySizes;
using PWR.Gameplay.CompanyPopularity;
using PWR.Resources;

namespace PWR.Tests;

[TestClass]
public sealed class CompanyPopularityRulesTests
{
    private static readonly DateOnly Date=new(2026,12,10);
    private static readonly Dictionary<int,string> Geography=CompanySizeCalculator.RegionKeys
        .Select((key,i)=>(key,i)).ToDictionary(p=>p.i+1,p=>p.key);
    private static readonly int Home=Geography.Single(p=>p.Value=="America/Great Lakes").Key;
    private static readonly int External=Geography.Single(p=>p.Value=="America/Tri State").Key;
    private static CompanyPopularityState Starting(int popularity=20)=>CompanyPopularityRules.Initialize(1,
        Geography.Keys.ToDictionary(id=>id,_=>popularity),Geography);
    private static CompanySizeState Size(CompanySize size=CompanySize.National)=>new(1,size,0,SizeTransitionStatus.WarmingUp,Date.AddDays(90));
    private static ScheduledShow Show(int uid=1)=>AdvanceBookingRules.CreateOccurrence(uid,1,1,Date,Home)
        with {Status=ScheduledShowStatus.Completed};
    private static RegionalCompanyPopularity Region(CompanyPopularityState state,int uid)=>state.Regions.Single(r=>r.RegionUID==uid);
    private static RegionalBroadcastExposure Source(int broadcaster,int region,CoverageLevel coverage,bool rights=true,decimal viewership=1m)=>
        new(broadcaster,region,coverage,rights,Date,viewership);
    private static CompanyPopularityPostShowResult Run(CompanyPopularityState state,CompanySizeState size,
        IEnumerable<RegionalBroadcastExposure> sources,PopularityShowType type=PopularityShowType.RegularEvent,int rating=100,
        int uid=1,IReadOnlySet<int>? processed=null,
        Func<IReadOnlyList<RegionalCompanyPopularity>,IReadOnlyDictionary<int,int>>? floors=null)=>
        CompanyPopularityRules.CompleteShow(Show(uid),state,size,"Great Lakes",Geography,type,rating,sources,
            processed??new HashSet<int>(),_=>throw new InvalidOperationException("No equal coverage expected."),
            _=>throw new InvalidOperationException("Delayed policy unresolved."),floors??(_=>new Dictionary<int,int>()),
            (_,_)=>throw new InvalidOperationException("Decline policy unresolved."),"Company",true,true,true);

    [TestMethod]
    public void SignedFractionalBalanceAccumulatesWithoutRoundingAndRespectsCaps()
    {
        var region=new RegionalCompanyPopularity(Home,20,0m);
        foreach(int i in Enumerable.Range(1,10))region=CompanyPopularityRules.Accumulate(region,.45m);
        Assert.AreEqual(24,region.Popularity);
        Assert.AreEqual(.50m,region.Balance);
        var mixed=CompanyPopularityRules.Accumulate(new(Home,40,.80m),-.30m);
        Assert.AreEqual(new RegionalCompanyPopularity(Home,40,.50m),mixed);
        Assert.AreEqual(new RegionalCompanyPopularity(Home,39,-.20m),
            CompanyPopularityRules.Accumulate(new(Home,40,-.80m),-.40m));
        Assert.AreEqual(new RegionalCompanyPopularity(Home,100,0m),
            CompanyPopularityRules.Accumulate(new(Home,99,.90m),.90m));
        Assert.AreEqual(new RegionalCompanyPopularity(Home,0,0m),
            CompanyPopularityRules.Accumulate(new(Home,0,0m),-10m));
        Assert.AreEqual(new RegionalCompanyPopularity(Home,100,-.30m),
            CompanyPopularityRules.Accumulate(new(Home,100,0m),-.30m));
        Assert.AreEqual(new RegionalCompanyPopularity(Home,0,.30m),
            CompanyPopularityRules.Accumulate(new(Home,0,0m),.30m));
        var external=CompanyPopularityRules.ApplyExternal(Starting(),Geography,new Dictionary<int,decimal>{{Home,.001m}});
        Assert.AreEqual(.001m,Region(CompanyPopularityRules.PreserveSaved(external,Geography),Home).Balance);
    }

    [TestMethod]
    public void ApprovedBasePerformanceAndEventValuesMatch()
    {
        CollectionAssert.AreEqual(new[]{.45m,.40m,.35m,.30m,.25m,.20m,.15m},
            Enum.GetValues<CompanySize>().Select(CompanyPopularityRules.BaseModifier).ToArray());
        var examples=new Dictionary<int,decimal>{{95,.30m},{85,.225m},{75,.15m},{70,.075m},{65,0m},
            {60,0m},{55,0m},{50,-.075m},{45,-.15m},{35,-.225m},{25,-.30m}};
        foreach(var p in examples)
            Assert.AreEqual(p.Value,CompanyPopularityRules.PerformanceAdjustedBase(CompanySize.National,PopularityShowType.RegularEvent,p.Key,60));
        Assert.AreEqual(.90m,CompanyPopularityRules.PerformanceAdjustedBase(CompanySize.Local,PopularityShowType.FlagshipEvent,100,40));
        Assert.AreEqual(.0375m,CompanyPopularityRules.PerformanceAdjustedBase(CompanySize.Global,PopularityShowType.BTelevision,100,40));
        Assert.AreEqual(0m,CompanyPopularityRules.ShowMultiplier(PopularityShowType.House));
        Assert.AreEqual(0m,CompanyPopularityRules.ShowMultiplier(PopularityShowType.Throwaway));
    }

    [TestMethod]
    public void HighestAuthorizedCoverageIsRegionalAndDoesNotStack()
    {
        var sources=new[]{Source(1,Home,CoverageLevel.Enormous),Source(2,Home,CoverageLevel.Huge),
            Source(3,External,CoverageLevel.Enormous,false),Source(4,External,CoverageLevel.Huge,viewership:.50m),
            Source(5,External,CoverageLevel.Small)};
        var result=Run(Starting(40),Size(),sources);
        Assert.AreEqual(.420m,Region(result.State,Home).Balance);
        Assert.AreEqual(.0525m,Region(result.State,External).Balance);
        Assert.IsTrue(result.State.Regions.Where(r=>r.RegionUID!=Home&&r.RegionUID!=External).All(r=>r.Balance==0m));
        Assert.AreEqual(2,result.Recap!.PositiveRegions);
        Assert.AreEqual("40",result.Recap.Regions.Single(r=>r.RegionUID==Home).DisplayText);
        Assert.AreEqual(72,result.Recap.Regions.Count);
        Assert.AreEqual(11,result.Recap.Regions.Select(r=>r.Area).Distinct().Count());
        var changed=CompanyPopularityRules.ApplyExternal(Starting(40),Geography,new Dictionary<int,decimal>{{External,45m}});
        var mixed=Run(changed,Size(),new[]{Source(1,External,CoverageLevel.Enormous)},rating:75);
        Assert.AreEqual(.30m,Region(mixed.State,Home).Balance);
        Assert.AreEqual(-.030m,Region(mixed.State,External).Balance);
        Assert.AreEqual(1,mixed.Recap!.NegativeRegions);
    }

    [TestMethod]
    public void FourEpisodesApplyTapingReductionToBroadcastOnly()
    {
        var session=new TelevisionTaping(Date,new[]{Date,Date.AddDays(7),Date.AddDays(14),Date.AddDays(21)});
        var state=Starting(40);var size=Size();
        var expected=new[]{.210m,.204m,.198m,.192m};
        var processed=new HashSet<int>();
        for(int i=0;i<4;i++)
        {
            var source=Source(1,Home,CoverageLevel.Enormous) with {BroadcastDate=session.BroadcastDates[i],Taping=session,EpisodePosition=i+1};
            var result=Run(state,size,new[]{source},PopularityShowType.ATelevision,uid:i+1,processed:processed);
            var a=result.Adjustments.Single(r=>r.RegionUID==Home);
            Assert.AreEqual(.150m,a.Direct);
            Assert.AreEqual(expected[i]-.150m,a.Broadcast);
            state=result.State;size=result.SizeChange!.State;processed.Add(i+1);
        }
        Assert.AreEqual(.804m,Region(state,Home).Balance);
        var repeat=Run(state,size,Array.Empty<RegionalBroadcastExposure>(),uid:4,processed:processed);
        Assert.IsFalse(repeat.Applied);
        Assert.AreEqual(.804m,Region(repeat.State,Home).Balance);
        Assert.IsNull(repeat.Recap);
        Assert.ThrowsExactly<ArgumentException>(()=>CompanyPopularityRules.ValidateTaping(new(Date,Enumerable.Repeat(Date.AddDays(1),5).ToArray())));
        Assert.ThrowsExactly<InvalidOperationException>(()=>CompanyPopularityRules.ExposureMultiplier(Date,PopularityShowType.ATelevision,
            Source(1,Home,CoverageLevel.Enormous) with {BroadcastDate=Date.AddDays(1)},_=>throw new InvalidOperationException()));
    }

    [TestMethod]
    public void UpdatedWholePopularityDrivesSizeAndSpilloverIsNotAdditive()
    {
        var state=Starting(0);
        state=CompanyPopularityRules.ApplyExternal(state,Geography,new Dictionary<int,decimal>{{Home,19.8m}});
        var size=new CompanySizeState(1,CompanySize.Local,0,SizeTransitionStatus.None,null);
        var first=Run(state,size,Array.Empty<RegionalBroadcastExposure>());
        Assert.AreEqual(20,Region(first.State,Home).Popularity);
        Assert.AreEqual(.25m,Region(first.State,Home).Balance);
        Assert.AreEqual(CompanySize.Territorial,first.SizeChange!.State.CurrentSize);
        Assert.AreEqual(Date.AddDays(90),first.SizeChange.State.TransitionEndDate);
        Assert.AreEqual("19 > 20",first.Recap!.Regions.Single(r=>r.RegionUID==Home).DisplayText);
        var second=Run(first.State,first.SizeChange.State,Array.Empty<RegionalBroadcastExposure>(),uid:2,
            floors:_=>new Dictionary<int,int>{{External,8}});
        Assert.AreEqual(.40m,second.Adjustments.Single(r=>r.RegionUID==Home).Direct);
        Assert.AreEqual(8,Region(second.State,External).Popularity);
        var third=Run(second.State,second.SizeChange!.State,Array.Empty<RegionalBroadcastExposure>(),uid:3,
            floors:_=>new Dictionary<int,int>{{External,8}});
        Assert.AreEqual(8,Region(third.State,External).Popularity);
        Assert.AreEqual(new RegionalCompanyPopularity(External,35,.1m),CompanyPopularityRules.ApplySpilloverFloor(new(External,35,.1m),24));
    }

    [TestMethod]
    public void StatisticalColourBandsCoverAllWholeValuesAndPinnacleIsDistinct()
    {
        Assert.AreEqual(10,StatisticalColourRules.Bands.Count);
        foreach(int i in Enumerable.Range(0,101))
            Assert.IsTrue(StatisticalColourRules.ForScore(i).Minimum<=i&&StatisticalColourRules.ForScore(i).Maximum>=i);
        Assert.AreEqual("#C0392B",StatisticalColourRules.ForScore(19).Hex);
        Assert.AreEqual("#E67E22",StatisticalColourRules.ForScore(20).Hex);
        Assert.AreEqual("#8055C5",StatisticalColourRules.ForScore(99).Hex);
        Assert.AreEqual("#F5D547",StatisticalColourRules.ForScore(100).Hex);
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(()=>StatisticalColourRules.ForScore(-1));
    }
}
