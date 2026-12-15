using Microsoft.VisualStudio.TestTools.UnitTesting;
using PWR.Booking;
using PWR.Gameplay.Popularity;
using PWR.Gameplay.CompanyPopularity;
using PWR.Gameplay.CompanySizes;
using PWR.Gameplay.ChildCompanies;
using PWR.Gameplay.Broadcasting;
using PWR.Gameplay.Ratings;
using PWR.Gameplay.Attributes;
using PWR.Gameplay.Gimmicks;
using PWR.Gameplay.Incidents;
using PWR.Gameplay.CommercialPartnerships;
using PWR.Gameplay.Backstage;

namespace PWR.Tests;

[TestClass]
public sealed class WorkerPopularityRulesTests
{
    private static readonly DateOnly Date=new(2026,12,14);
    private static readonly Dictionary<int,string> Geo=CompanySizeCalculator.RegionKeys.Select((key,i)=>(key,i)).ToDictionary(x=>x.i+1,x=>x.key);
    private static int Region(string key)=>Geo.Single(x=>x.Value==key).Key;
    private static readonly int Home=Region("Canada/Ontario");
    private static readonly int Away=Region("Canada/Quebec");
    private static IReadOnlySet<int> Ids(params int[] ids)=>ids.ToHashSet();
    private static WorkerPopularityState Start(int worker,int popularity)=>WorkerPopularityLifecycleRules.Initialize(worker,Geo.Keys.ToDictionary(r=>r,_=>popularity),Geo,null);
    private static ScheduledShow Show(int uid,DateOnly? date=null)=>AdvanceBookingRules.CreateOccurrence(uid,1,1,date??Date,Home) with {Status=ScheduledShowStatus.Completed};
    private static WorkerPopularityFloorPolicy Floors()=>new(f=>(int)decimal.Floor(f),(r,f)=>r with {Popularity=f,Balance=f==100?Math.Min(0m,r.Balance):r.Balance});
    private static WorkerShowPolicies Policies()=>new(_=>throw new InvalidOperationException("Zero audience expectation pending."),
        _=>throw new InvalidOperationException("Delayed policy pending."),_=>throw new InvalidOperationException("Mixed scope pending."),
        _=>throw new InvalidOperationException("Reduced roles pending."),_=>throw new InvalidOperationException("Final Boss scope pending."),
        _=>throw new InvalidOperationException("Multiple passive roles pending."),Floors());
    private static WorkerBroadcastExposure Broadcast(int uid,int region,int coverage,decimal actual=100m,bool authorized=true)=>
        new(uid,new(uid,region,(CoverageLevel)coverage,authorized,Date,1m),actual,100m);
    private static WorkerMatchOutcome Match(bool won,int opponent,IndividualFocus? focus=null,FinishType type=FinishType.Clean,
        decimal charisma=75m,decimal weightDifference=0m,WorkerTitleOutcome? title=null,bool boss=false)=>
        new(won,new(ExactFinish.Pinfall,type,VictoryCondition.Pinfall,1),focus??new(),charisma,new[]{new PopularityOpponent(opponent,weightDifference,won,boss)},title);
    private static WorkerPopularityAppearance Appearance(int segment,decimal crowd,decimal? performance,WorkerMatchOutcome? match=null,bool reduced=false)=>
        new(match is null?WorkerAppearanceKind.Angle:WorkerAppearanceKind.Match,segment,crowd,performance,reduced,match);
    private static WorkerShowParticipation Participant(int worker,params WorkerPopularityAppearance[] appearances)=>
        new(worker,false,appearances,Array.Empty<PassiveDutyAppearance>(),Ids(),null,null);
    private static WorkerShowPopularityResult Run(ScheduledShow show,PopularityShowType type,int attendance,IReadOnlyList<WorkerShowParticipation> workers,
        IReadOnlyDictionary<int,WorkerPopularityState> world,WorkerBroadcastExposure[]? sources=null,
        IReadOnlySet<(int,int)>? processed=null,WorkerShowPolicies? policies=null)=>
        WorkerPopularityLifecycleRules.CompleteShow(show,type,attendance,world,workers,Geo,sources??Array.Empty<WorkerBroadcastExposure>(),
            processed??new HashSet<(int,int)>(),policies??Policies());
    private static WorkerRegionalChange Change(WorkerShowPopularityResult result,int worker,int region)=>
        result.Workers.Single(w=>w.State.WorkerUID==worker).Changes.Single(r=>r.RegionUID==region);
    private static Dictionary<int,WorkerPopularityState> World(params WorkerPopularityState[] workers)=>workers.ToDictionary(w=>w.WorkerUID);

    [TestMethod]
    public void SharedMapHasAll72Sources207DirectedEdgesAndCorrectFloors()
    {
        Assert.AreEqual(72,StandardSpillover.Map.Count);
        Assert.AreEqual(207,StandardSpillover.Map.Values.Sum(x=>x.Count));
        Assert.AreEqual(11,StandardSpillover.Map.Keys.Select(x=>x.Split('/')[0]).Distinct().Count());
        Assert.IsTrue(StandardSpillover.Map["Mexico/Centro"].Any(x=>x.Destination=="Mexico/Noreste"&&x.Rate==.60m));
        Assert.AreEqual(0,StandardSpillover.Map["America/Puerto Rico"].Count);
        Assert.AreEqual(0,StandardSpillover.Map["Oceania/New Zealand"].Count);
        var values=Geo.Keys.ToDictionary(r=>r,_=>0);values[Home]=80;
        var floors=StandardSpillover.Floors(values,Geo);
        Assert.AreEqual(32m,floors[Away]);Assert.AreEqual(32m,floors[Region("Canada/Manitoba")]);
        Assert.AreEqual(24m,floors[Region("America/Great Lakes")]);Assert.AreEqual(16m,floors[Region("America/Tri State")]);
        Assert.AreEqual(0m,floors[Region("Canada/The Maritimes")]); // no recursive propagation
        values[Region("America/Tri State")]=100;
        Assert.AreEqual(40m,StandardSpillover.Floors(values,Geo)[Region("America/Great Lakes")]);
        Assert.AreEqual(56m,StandardSpillover.Floors(values,Geo,.75m)[Away]);
    }

    [TestMethod]
    public void BaseAndAveragingUseOnlyIndividualCrowd()
    {
        foreach(var (gap,amount) in new[]{(0,0m),(5,0m),(6,.10m),(10,.10m),(11,.20m),(20,.20m),(21,.30m),(30,.30m),(31,.40m),(40,.40m),(41,.50m)})
        {
            Assert.AreEqual(amount,WorkerPopularityRules.BaseChange(50+gap,50));
            Assert.AreEqual(-amount,WorkerPopularityRules.BaseChange(50-gap,50));
        }
        int avg=WorkerPopularityRules.AverageCrowd(new[]{45m,95m,84m});Assert.AreEqual(75,avg);
        Assert.AreEqual(.30m,WorkerPopularityRules.BaseChange(avg,50));Assert.AreEqual(.10m,WorkerPopularityRules.BaseChange(avg,65));
        Assert.AreEqual(-.10m,WorkerPopularityRules.BaseChange(avg,85));
        Assert.AreEqual(1.50m,WorkerPopularityRules.PerformanceFactor(95m));
        Assert.AreEqual(1.20m,WorkerPopularityRules.PerformanceFactor(88m));
        Assert.AreEqual(1m,WorkerPopularityRules.PerformanceFactor(null));
        Assert.AreEqual(0m,WorkerPopularityRules.BaseChange(100,95));
    }

    [TestMethod]
    public void AttendanceCoverageViewershipAndTapingAreIndependent()
    {
        Assert.AreEqual(1.75m,WorkerPopularityRules.AttendanceFactor(25000));
        Assert.AreEqual(0m,WorkerPopularityRules.AttendanceFactor(0));
        CollectionAssert.AreEqual(new[]{0m,.25m,.50m,.75m,1m,1.25m,1.50m,1.75m,2m},Enumerable.Range(0,9).Select(x=>WorkerPopularityRules.CoverageFactor((CoverageLevel)x)).ToArray());
        foreach(var (actual,factor) in new[]{(0m,0m),(1m,.25m),(25m,.50m),(50m,.75m),(75m,.90m),(90m,1m),(110m,1.10m),(125m,1.25m),(150m,1.50m),(200m,2m)})
            Assert.AreEqual(factor,WorkerPopularityRules.ViewershipFactor(actual,100m,_=>throw new InvalidOperationException()));
        var sources=new[]{Broadcast(1,Home,8),Broadcast(2,Home,7),Broadcast(3,Home,4),Broadcast(4,Home,8),Broadcast(5,Home,8,authorized:false)};
        decimal Factor(WorkerBroadcastExposure[] s)=>WorkerPopularityRules.BroadcastFactors(Date,PopularityShowType.MajorEvent,Geo,s,Policies().ZeroExpectedAudience,Policies().DelayedBroadcast)[Home];
        Assert.AreEqual(6.75m,Factor(sources));
        sources[1]=sources[1] with {ActualAudience=150m};sources[2]=sources[2] with {ActualAudience=50m};
        Assert.AreEqual(7.375m,Factor(sources));
        var session=new TelevisionTaping(Date,new[]{Date,Date.AddDays(7),Date.AddDays(14),Date.AddDays(21)});
        for(int i=0;i<4;i++)
        {
            var source=Broadcast(1,Home,8);source=source with {Source=source.Source with {Taping=session,EpisodePosition=i+1,BroadcastDate=session.BroadcastDates[i]}};
            decimal result=WorkerPopularityRules.BroadcastFactors(Date,PopularityShowType.ATelevision,Geo,new[]{source},Policies().ZeroExpectedAudience,Policies().DelayedBroadcast)[Home];
            Assert.AreEqual(2m*(1m-.10m*i),result);
        }
    }

    [TestMethod]
    public void ShowCapBeforeDiminishingAndDistinctRegions()
    {
        var sources=new[]{Broadcast(1,Home,8),Broadcast(2,Home,7),Broadcast(3,Home,4),Broadcast(4,Home,8),Broadcast(5,Away,4)};
        var participant=Participant(1,Appearance(1,75m,50m));
        var result=Run(Show(1),PopularityShowType.MajorEvent,25000,new[]{participant},World(Start(1,50)),sources);
        Assert.AreEqual(3.60m,Change(result,1,Home).DirectChange); // raw .30*1.75*8.50=4.4625, cap4 then .9
        Assert.AreEqual(.4725m,Change(result,1,Away).DirectChange);
        Assert.AreEqual(0m,Change(result,1,Region("Japan/Kanto")).DirectChange);
        Assert.AreEqual(-2m,WorkerPopularityRules.CapShow(-20m,PopularityShowType.MajorEvent,95));
        Assert.AreEqual(.50m,WorkerPopularityRules.CapShow(20m,PopularityShowType.FlagshipEvent,97));
        Assert.AreEqual(0m,WorkerPopularityRules.CapShow(20m,PopularityShowType.FlagshipEvent,100));
    }

    [TestMethod]
    public void ActualWinsOpponentSnapshotFinishTitleAndFocus()
    {
        var winner=Participant(1,Appearance(1,70m,50m,Match(true,2)));
        var loser=Participant(2,Appearance(1,70m,95m,Match(false,1)));
        var snapshot=World(Start(1,40),Start(2,90));
        var result=Run(Show(1),PopularityShowType.MajorEvent,1001,new[]{winner,loser},snapshot);
        Assert.AreEqual(.7875m,Change(result,1,Home).DirectChange);
        Assert.AreEqual(-.35m,Change(result,2,Home).DirectChange);
        var reverse=Run(Show(1),PopularityShowType.MajorEvent,1001,new[]{loser,winner},snapshot);
        Assert.AreEqual(Change(result,1,Home),Change(reverse,1,Home));
        foreach(var (type,expected) in new[]{(FinishType.Clean,.7500m),(FinishType.Tainted,.6875m),(FinishType.Cheap,.5625m)})
            Assert.AreEqual(expected,.50m*(1m+WorkerPopularityRules.EffectiveVictoryBonus(Match(true,2,type:type),40,_=>90)));
        Assert.AreEqual(.50m,WorkerPopularityRules.ChampionshipBonus(new(95m,true,false)));
        Assert.AreEqual(.25m,WorkerPopularityRules.ChampionshipBonus(new(95m,false,true)));
        Assert.AreEqual(.6125m,.50m*(1m+WorkerPopularityRules.EffectiveVictoryBonus(Match(true,2,new(Domination:true),charisma:95m),50,_=>50)));
        Assert.AreEqual(.125m,WorkerPopularityRules.ApplyFocus(.50m,Match(true,2,new(Protect:true)),Ids()));
        Assert.AreEqual(-.125m,WorkerPopularityRules.ApplyFocus(-.50m,Match(false,2,new(Protect:true,KeepStrong:true)),Ids()));
        Assert.AreEqual(0m,WorkerPopularityRules.ApplyFocus(.50m,Match(false,2,new(Burial:true)),Ids()));
        Assert.AreEqual(-.75m,WorkerPopularityRules.ApplyFocus(-.50m,Match(false,2,new(Burial:true)),Ids()));
    }

    [TestMethod]
    public void MixedScopedProgressionRequiresPolicyAndDoesNotAwardPerSegment()
    {
        var p=Participant(1,Appearance(1,80m,50m,Match(false,2,new(Burial:true))),Appearance(2,80m,50m));
        var world=World(Start(1,40),Start(2,40));
        Assert.ThrowsExactly<InvalidOperationException>(()=>Run(Show(1),PopularityShowType.ATelevision,1001,new[]{p},world));
        // Illustrative supplied test policy only, not an approved production allocation.
        var policy=Policies() with {MixedScope=c=>new(c.EarnedAfterPerformance*.50m)};
        var result=Run(Show(1),PopularityShowType.ATelevision,1001,new[]{p},world,policies:policy);
        Assert.AreEqual(.20m,Change(result,1,Home).DirectChange);
    }

    [TestMethod]
    public void HouseShowsAndPassiveRolesNeverStackWithStandardAppearance()
    {
        var worker=Start(1,40);var p=Participant(1) with {HouseParticipant=true};
        var processed=new HashSet<(int,int)>();
        for(int i=1;i<=8;i++)
        {
            var result=Run(Show(i,Date.AddDays(i)),PopularityShowType.House,500,new[]{p},World(worker),processed:processed);
            worker=result.Workers.Single().State;processed.Add((i,1));
        }
        Assert.AreEqual(.40m,worker.Regions.Single(r=>r.RegionUID==Home).Balance);
        Assert.IsFalse(Run(Show(8,Date.AddDays(8)),PopularityShowType.House,500,new[]{p},World(worker),processed:processed).Applied);
        var commentator=Participant(2) with {PassiveDuties=new[]{new PassiveDutyAppearance(PassivePublicDuty.Commentator,false)},PassiveResetsInactivity=false};
        var sources=new[]{Broadcast(1,Home,8)};
        var passive=Run(Show(9),PopularityShowType.ATelevision,25000,new[]{commentator},World(Start(2,40)),sources);
        Assert.AreEqual(.05m,Change(passive,2,Home).DirectChange);
        var prominent=commentator with {Appearances=new[]{Appearance(1,40m,95m)}};
        var normal=Run(Show(9),PopularityShowType.ATelevision,25000,new[]{prominent},World(Start(2,40)),sources);
        Assert.AreEqual(0m,Change(normal,2,Home).DirectChange);
    }

    [TestMethod]
    public void SignedBalancesAndExternalPublicityAndPerception()
    {
        var region=new RegionalWorkerPopularity(Home,50,0m);
        for(int i=0;i<4;i++)region=WorkerPopularityLifecycleRules.Accumulate(region,.30m);
        Assert.AreEqual(new RegionalWorkerPopularity(Home,51,.20m),region);
        Assert.AreEqual(new RegionalWorkerPopularity(Home,100,0m),WorkerPopularityLifecycleRules.Accumulate(new(Home,99,.90m),.90m));
        var traits=new WorkerGimmickEffects(GimmickClass.Legendary,new(GimmickAdvantage.AudienceConnection,null));
        Assert.AreEqual(3.10m,2m*(1m+WorkerPopularityRules.PositiveModifier(Ids(301),traits)));
        Assert.AreEqual(.75m,WorkerPopularityRules.SpilloverModifier(Ids(494),new(GimmickClass.Average,new(GimmickAdvantage.CultFollowing,null))));
        var mainstream=new WorkerGimmickEffects(GimmickClass.Average,new(GimmickAdvantage.MainstreamAppeal,null));
        var evt=new WorkerPublicityEvent("media:1",1,Date,IncidentSignificance.Major,PublicityOutcome.Positive,Ids(Home),true,true);
        var result=WorkerPopularityLifecycleRules.ApplyPublicity(Start(1,40),evt,Geo,Ids(412),mainstream,null,new HashSet<WorkerPopularityEventKey>(),Floors());
        Assert.AreEqual(3.75m,result.Changes.Single(x=>x.RegionUID==Home).DirectChange);
        Assert.IsTrue(result.Changes.Where(x=>x.RegionUID!=Home).All(x=>x.DirectChange==0m));
        Assert.IsFalse(WorkerPopularityLifecycleRules.ApplyPublicity(result.State,evt,Geo,Ids(412),mainstream,null,new HashSet<WorkerPopularityEventKey>{new(1,"media:1")},Floors()).Applied);
        Assert.AreEqual(-3.125m,WorkerPopularityRules.PublicityChange(IncidentSignificance.Major,PublicityOutcome.Negative,40,Ids(412),mainstream,true));
        foreach(var (pop,perception) in new[]{(0,WorldwidePerception.Unknown),(20,WorldwidePerception.Recognisable),(40,WorldwidePerception.WellKnown),(60,WorldwidePerception.Star),(80,WorldwidePerception.MajorStar)})
            Assert.AreEqual(perception,WorkerPopularityLifecycleRules.Perception(Start(1,pop),Geo));
        Assert.AreEqual(.50m,BackstageInfluenceRules.PerceptionMultiplier(BackstageInfluenceRules.FromWorldwidePerception(WorldwidePerception.Unknown)));
        var sparse=WorkerPopularityLifecycleRules.Initialize(1,Geo.Keys.ToDictionary(x=>x,x=>x==Home?72:0),Geo,null);
        Assert.AreEqual(1m,WorkerPopularityLifecycleRules.WorldwideAverage(sparse,Geo));
    }

    [TestMethod]
    public void InactivityAndBreakoutUseGlobalHistoryAndDistinctOccurrences()
    {
        foreach(var (months,loss) in new[]{(5,0m),(6,.10m),(11,.10m),(12,.25m),(24,.50m),(36,.75m)})
            Assert.AreEqual(loss,WorkerPopularityRules.InactivityLoss(months));
        var monthEnd=new DateOnly(2026,12,31);
        var state=Start(1,40) with {LastPublicActivity=Date.AddMonths(-7)};
        var tick=WorkerPopularityLifecycleRules.EndMonth(state,monthEnd,Geo,(_,_)=>7,Ids(),null,Floors());
        Assert.IsTrue(tick.State.Regions.All(r=>r.Balance==-.10m));
        Assert.IsFalse(WorkerPopularityLifecycleRules.EndMonth(tick.State,monthEnd,Geo,(_,_)=>throw new InvalidOperationException(),Ids(),null,Floors()).Applied);
        var history=Enumerable.Range(1,10).Select(i=>new BreakoutAppearance(1,i,Date.AddDays(-i),Home,40,60m,1m)).ToArray();
        decimal Gap(IReadOnlyList<BreakoutAppearance> rows)=>rows.Average(x=>x.Crowd-x.PreShowPopularity);
        IReadOnlyDictionary<int,decimal> Growth(IReadOnlyList<BreakoutAppearance> rows)=>rows.GroupBy(x=>x.RegionUID).ToDictionary(g=>g.Key,g=>g.Sum(x=>x.ActualDirectGain));
        Assert.IsTrue(WorkerPopularityLifecycleRules.BreakoutEligible(1,Date,history,new HashSet<(int,int)>(),Gap,Growth));
        Assert.IsFalse(WorkerPopularityLifecycleRules.BreakoutEligible(1,Date,history,new HashSet<(int,int)>{(1,495)},Gap,Growth));
        Assert.IsFalse(WorkerPopularityLifecycleRules.BreakoutEligible(1,Date,history.Take(9),new HashSet<(int,int)>(),Gap,Growth));
    }

    [TestMethod]
    public void CompanyUsesSameMapButStillOnlyStrongestCoverage()
    {
        var state=CompanyPopularityRules.Initialize(1,Geo.Keys.ToDictionary(x=>x,x=>x==Home?80:0),Geo);
        var size=new CompanySizeState(1,CompanySize.National,0,SizeTransitionStatus.WarmingUp,Date.AddDays(90));
        var sources=new[]{Broadcast(1,Home,8).Source,Broadcast(2,Home,7).Source};
        var result=CompanyPopularityRules.CompleteShowWithStandardSpillover(Show(1),state,size,"Canada/Ontario",Geo,PopularityShowType.RegularEvent,100,
            sources,Ids(),_=>throw new InvalidOperationException(),_=>throw new InvalidOperationException(),f=>(int)decimal.Floor(f),
            (_,_)=>throw new InvalidOperationException(),"Company",true,true,true);
        Assert.AreEqual(32,result.State.Regions.Single(r=>r.RegionUID==Away).Popularity);
        Assert.AreEqual(.15m,result.Adjustments.Single(x=>x.RegionUID==Home).Direct);
        Assert.AreEqual(.06m,result.Adjustments.Single(x=>x.RegionUID==Home).Broadcast);
    }
}
