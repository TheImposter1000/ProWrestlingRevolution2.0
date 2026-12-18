using Microsoft.VisualStudio.TestTools.UnitTesting;
using PWR.Gameplay.TagTeams;
using PWR.Gameplay.Ratings;

namespace PWR.Tests;

[TestClass]
public sealed class TagTeamRulesTests
{
    private static readonly DateOnly Date=new(2026,12,18);
    private static readonly IReadOnlySet<int> Workers=new HashSet<int>{1,2,3,4,5,6};
    private static TagTeam Team(int uid,int a,int b,int? company=null)=>new(uid,"Record"+uid,"Team"+uid,a,b,company,
        TeamType.PermanentUnit,Date,null,null,null,"Finish","Description","Biography");
    private static TagTeamState Register(params TagTeam[] teams)=>teams.Aggregate(TagTeamRules.Empty(),(s,t)=>TagTeamRules.Register(s,t,Workers,true));
    private static TagMatchContext Match(string origin="match:1")=>new(origin,10,1,
        new[]{new TagMatchWorker(1,1),new TagMatchWorker(2,1),new TagMatchWorker(3,1),new TagMatchWorker(4,2),new TagMatchWorker(5,2),new TagMatchWorker(6,2)});
    [TestMethod]
    public void SharedPairSurvivesCompanyIdentityChangesAndMultipleMemberships()
    {
        var s=Register(Team(1,1,2),Team(2,2,1,10),Team(3,1,2,20),Team(4,1,3,10));
        Assert.AreEqual(2,s.Experience.Count);
        Assert.AreEqual(TagPair.Of(1,2),TagPair.Of(2,1));
        s=TagTeamRules.SetExperience(s,2,1,78.95m,true);
        Assert.AreEqual(78,TagExperienceRules.Display(TagTeamRules.Experience(s,1,2)));
        Assert.AreEqual(78.95m,TagTeamRules.Experience(s,2,1));
        s=TagTeamRules.Edit(s,s.Teams.Single(t=>t.UID==2) with {TeamName="New",TeamType=TeamType.Unit,Company=30},Workers,true);
        Assert.AreEqual(78.95m,TagTeamRules.Experience(s,1,2));
        s=TagTeamRules.Edit(s,s.Teams.Single(t=>t.UID==2) with {Partner1=3,Partner2=1},Workers,true);
        Assert.AreEqual(0m,TagTeamRules.Experience(s,1,3));Assert.AreEqual(78.95m,TagTeamRules.Experience(s,1,2));
        Assert.ThrowsExactly<ArgumentException>(()=>TagTeamRules.Register(s,Team(5,1,1),Workers,true));
        Assert.ThrowsExactly<ArgumentException>(()=>TagTeamRules.Edit(s,s.Teams[0] with {Biography=new string('x',5001)},Workers,true));
    }
    [TestMethod]
    public void LocalDisbandAndReformPreserveIdentityAndExperience()
    {
        var s=Register(Team(1,1,2),Team(2,1,2,10),Team(3,1,2,20));
        s=TagTeamRules.SetExperience(s,1,2,55m,true);
        var breakup=Date.AddDays(5);var reunion=Date.AddDays(10);
        s=TagTeamRules.Disband(s,2,breakup,true);
        Assert.AreEqual(TeamType.InactivePermanentUnit,s.Teams[1].TeamType);
        Assert.AreEqual(TeamType.PermanentUnit,s.Teams[0].TeamType);
        Assert.AreEqual(TeamType.PermanentUnit,s.Teams[2].TeamType);
        s=TagTeamRules.Reform(s,2,TeamType.Individuals,reunion,true);
        Assert.AreEqual(Date,s.Teams[1].Formed);Assert.AreEqual((DateOnly?)breakup,s.Teams[1].Disbanded);
        Assert.AreEqual((DateOnly?)reunion,s.Teams[1].Reformed);
        Assert.AreEqual(55m,TagTeamRules.Experience(s,1,2));
    }
    [TestMethod]
    public void Exactly570MatchesFromZeroAndFractionalBands()
    {
        decimal value=0m;
        var boundaries=new Dictionary<int,decimal>{{40,20m},{90,40m},{170,60m},{270,80m},{370,90m},{570,100m}};
        for(int i=1;i<=570;i++){value=TagExperienceRules.Advance(value);if(boundaries.TryGetValue(i,out var expected))Assert.AreEqual(expected,value);}
        Assert.AreEqual(100m,value);Assert.AreEqual(100m,TagExperienceRules.Advance(99.98m));
        Assert.AreEqual(100m,TagExperienceRules.Advance(100m));
        Assert.AreEqual(.40m,TagExperienceRules.Increment(20m));
        Assert.AreEqual(.25m,TagExperienceRules.Increment(40m));
        Assert.AreEqual(.20m,TagExperienceRules.Increment(60m));
        Assert.AreEqual(.10m,TagExperienceRules.Increment(80m));
        Assert.AreEqual(.05m,TagExperienceRules.Increment(90m));
        Assert.AreEqual(.07m,MatchRatingRules.TagBonus(80.95m));
        Assert.AreEqual(.08m,MatchRatingRules.TagBonus(81m));
        Assert.AreEqual(.09m,MatchRatingRules.TagBonus(100m));
        Assert.AreEqual(73.5m,TagExperienceRules.AdjustContribution(70m,55m));
    }
    [TestMethod]
    public void ActualSameSidePairsProgressOnceAndUsePriorExperience()
    {
        var s=Register(Team(1,1,2,10),Team(2,2,1),Team(3,1,3,10),Team(4,2,3,10),Team(5,1,4,10));
        s=TagTeamRules.SetExperience(s,1,2,20m,true);
        var snap=TagExperienceRules.Capture(s,Match());
        Assert.AreEqual(3,snap.Pairs.Count);
        Assert.AreEqual(20m,TagExperienceRules.RatingPairs(snap).Single(p=>p.Worker1==1&&p.Worker2==2).Experience);
        Assert.IsFalse(TagExperienceRules.Complete(s,snap,false,true).Applied);
        Assert.IsFalse(TagExperienceRules.Complete(s,snap,true,false).Applied);
        var done=TagExperienceRules.Complete(s,snap,true,true);
        Assert.IsTrue(done.Applied);Assert.AreEqual(3,done.Updates.Count);
        Assert.AreEqual(20.40m,TagTeamRules.Experience(done.State,1,2));
        Assert.AreEqual(.50m,TagTeamRules.Experience(done.State,1,3));
        Assert.AreEqual(.50m,TagTeamRules.Experience(done.State,2,3));
        Assert.AreEqual(0m,TagTeamRules.Experience(done.State,1,4));
        Assert.IsFalse(done.State.Experience.ContainsKey(TagPair.Of(4,5)));
        Assert.IsFalse(TagExperienceRules.Complete(done.State,snap,true,true).Applied);
        Assert.AreEqual(20m,TagExperienceRules.Capture(done.State,Match()).Pairs.Single(p=>p.Pair==TagPair.Of(1,2)).Experience);
    }
    [TestMethod]
    public void InactiveAndNonlocalEligibilityIsExplicit()
    {
        var s=Register(Team(1,1,2,10),Team(2,1,3,20));
        s=TagTeamRules.Disband(s,1,Date,true);
        Assert.ThrowsExactly<InvalidOperationException>(()=>TagExperienceRules.Capture(s,Match()));
        var snap=TagExperienceRules.Capture(s,Match(),(pair,_)=>pair==TagPair.Of(1,2));
        var done=TagExperienceRules.Complete(s,snap,true,true,(pair,_)=>pair==TagPair.Of(1,2));
        Assert.AreEqual(TeamType.InactivePermanentUnit,done.State.Teams[0].TeamType);
        Assert.AreEqual(.50m,TagTeamRules.Experience(done.State,1,2));
        Assert.AreEqual(0m,TagTeamRules.Experience(done.State,1,3));
    }
    [TestMethod]
    public void MigrationRetainsConflictsAndRatingPairsDeduplicate()
    {
        var rows=new[]{new LegacyTagExperience(1,1,2,"45.50",45.50m),new LegacyTagExperience(2,2,1,"45.50",45.50m),
            new LegacyTagExperience(3,1,3,"10",10m),new LegacyTagExperience(4,3,1,"20",20m),
            new LegacyTagExperience(5,3,4,"unreadable",null),new LegacyTagExperience(6,5,99,"2",2m)};
        var result=TagTeamRules.AnalyzeLegacy(rows,Workers);
        Assert.AreEqual(1,result.Consistent.Count);Assert.AreEqual(45.50m,result.Consistent[TagPair.Of(1,2)]);
        Assert.AreEqual(3,result.Conflicts.Count);Assert.AreEqual(2,result.Conflicts.Single(c=>c.Pair==TagPair.Of(1,3)).OriginalRows.Count);
        Assert.AreEqual(1,TagExperienceRules.NormalizeRatingPairs(new[]{new TagExperiencePair(1,2,45m),new TagExperiencePair(2,1,45m)}).Count);
        Assert.ThrowsExactly<InvalidOperationException>(()=>TagExperienceRules.NormalizeRatingPairs(new[]{new TagExperiencePair(1,2,45m),new TagExperiencePair(2,1,46m)}));
    }
}
