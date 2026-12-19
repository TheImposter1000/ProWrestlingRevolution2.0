using Microsoft.VisualStudio.TestTools.UnitTesting;
using PWR.Booking;
using PWR.Gameplay.Commentary;

namespace PWR.Tests;

[TestClass]
public sealed class CommentaryExperienceRulesTests
{
    private static readonly DateOnly Date=new(2026,12,8);
    private static ScheduledShow Show(int uid=1,int company=1)=>AdvanceBookingRules.CreateOccurrence(uid,company,1,Date,1)
        with {Status=ScheduledShowStatus.Completed};
    private static CommentaryExperienceEntry[] Empty()=>Array.Empty<CommentaryExperienceEntry>();
    private static CommentaryExperienceEntry Entry(int uid,int a,int b,int count)=>new(uid,"Pair",a,b,
        CommentaryExperienceRules.Classify(count)!.Value,count);

    [TestMethod]
    public void ClassificationsAndStartingCountsMatchLegacy()
    {
        Assert.AreEqual((CommentaryExperienceLevel?)CommentaryExperienceLevel.VeryLow,CommentaryExperienceRules.Classify(0));
        foreach(var (count,level) in new[]{(1,CommentaryExperienceLevel.VeryLow),(100,CommentaryExperienceLevel.VeryLow),
            (101,CommentaryExperienceLevel.Low),(250,CommentaryExperienceLevel.Low),(251,CommentaryExperienceLevel.Adequate),
            (500,CommentaryExperienceLevel.Adequate),(501,CommentaryExperienceLevel.Excellent),(1000,CommentaryExperienceLevel.Excellent)})
            Assert.AreEqual((CommentaryExperienceLevel?)level,CommentaryExperienceRules.Classify(count));
        var starting=Enum.GetValues<CommentaryExperienceLevel>().Select((level,i)=>
            new StartingCommentaryExperience(i+1,"Pair",i+1,10,level));
        var result=CommentaryExperienceRules.InitializeStarting(starting,CommentaryExperienceRules.ProposedStartingShows);
        CollectionAssert.AreEqual(new[]{0,101,251,501},result.Select(r=>r.ShowsTogether).ToArray());
        var saved=Entry(1,1,2,74);
        Assert.AreEqual(saved,CommentaryExperienceRules.PreserveSaved(new[]{saved}).Single());
    }

    [TestMethod]
    public void AssignmentsAndPairIdentityAreOrderIndependent()
    {
        Assert.AreEqual(new CommentaryPair(2,1),new CommentaryPair(1,2));
        Assert.IsFalse(CommentaryExperienceRules.ValidAssignments(new[]{1,1}));
        Assert.IsFalse(CommentaryExperienceRules.ValidAssignments(new[]{1,2,3,4}));
        Assert.AreEqual(0,CommentaryExperienceRules.Pairs(new[]{1}).Count);
        Assert.AreEqual(3,CommentaryExperienceRules.Pairs(new[]{3,1,2}).Count);
        Assert.ThrowsExactly<ArgumentException>(()=>CommentaryExperienceRules.PreserveSaved(
            new[]{Entry(1,1,2,25),Entry(2,2,1,26)}));
    }

    [TestMethod]
    public void EvaluationUsesHighestSkillsAndHighestPair()
    {
        var result=CommentaryExperienceRules.Evaluate(true,new[]{new CommentatorSkills(1,90m,95m),
            new CommentatorSkills(2,50m,40m),new CommentatorSkills(3,70m,80m)},
            new[]{Entry(1,1,2,25),Entry(2,1,3,76),Entry(3,2,3,501)});
        Assert.AreEqual((decimal?)90m,result.PlayByPlay);
        Assert.AreEqual((decimal?)95m,result.Colour);
        Assert.AreEqual((CommentaryExperienceLevel?)CommentaryExperienceLevel.Excellent,result.HighestExperience);
        Assert.AreEqual(CommentaryExperienceEffect.SkillBonus,result.ExperienceEffect);
        var solo=CommentaryExperienceRules.Evaluate(true,new[]{new CommentatorSkills(1,90m,95m)},Empty());
        Assert.AreEqual(CommentaryExperienceEffect.NotApplicable,solo.ExperienceEffect);
        Assert.IsFalse(solo.MissingCommentaryPenalty);
    }

    [TestMethod]
    public void BroadcastRequirementAndEffectsAreOccurrenceSpecific()
    {
        Assert.IsTrue(CommentaryExperienceRules.Evaluate(true,Array.Empty<CommentatorSkills>(),Empty()).MissingCommentaryPenalty);
        Assert.IsFalse(CommentaryExperienceRules.Evaluate(false,Array.Empty<CommentatorSkills>(),Empty()).MissingCommentaryPenalty);
        var team=new[]{new CommentatorSkills(1,90m,90m),new CommentatorSkills(2,50m,50m)};
        Assert.AreEqual(CommentaryExperienceEffect.NoModifier,CommentaryExperienceRules.Evaluate(true,team,new[]{Entry(1,1,2,25)}).ExperienceEffect);
        Assert.AreEqual(CommentaryExperienceEffect.SkillBonus,CommentaryExperienceRules.Evaluate(true,team,new[]{Entry(1,1,2,101)}).ExperienceEffect);
        Assert.AreEqual(CommentaryExperienceEffect.NoModifier,CommentaryExperienceRules.Evaluate(true,team,new[]{Entry(1,1,2,76)}).ExperienceEffect);
        Assert.AreEqual(CommentaryExperienceEffect.NoModifier,CommentaryExperienceRules.Evaluate(true,team,Empty()).ExperienceEffect);
        Assert.AreEqual(CommentaryExperienceEffect.NotApplicable,CommentaryExperienceRules.Evaluate(false,team,new[]{Entry(1,1,2,25)}).ExperienceEffect);
    }

    [TestMethod]
    public void CompletedShowUpdatesAllPairsAndOnlyOnceAcrossEmployers()
    {
        int next=1;
        var first=CommentaryExperienceRules.CompleteShow(Show(),new[]{1,2,3},new[]{Entry(1,2,1,100)},
            new HashSet<int>(),()=>++next,_=>"Pair");
        Assert.IsTrue(first.Applied);
        Assert.AreEqual(3,first.UpdatedPairs.Count);
        Assert.AreEqual(101,first.History.Single(r=>r.UID==1).ShowsTogether);
        Assert.AreEqual(CommentaryExperienceLevel.Low,first.History.Single(r=>r.UID==1).Experience);
        Assert.AreEqual(2,first.History.Count(r=>r.ShowsTogether==1));
        CollectionAssert.AreEqual(new[]{1,2,3},first.SkillDevelopmentWorkerUIDs.ToArray());
        var repeat=CommentaryExperienceRules.CompleteShow(Show(),new[]{1,2,3},first.History,
            new HashSet<int>{1},()=>throw new InvalidOperationException(),_=>throw new InvalidOperationException());
        Assert.IsFalse(repeat.Applied);
        Assert.AreEqual(0,repeat.UpdatedPairs.Count);
        Assert.AreEqual(0,repeat.SkillDevelopmentWorkerUIDs.Count);
        var other=CommentaryExperienceRules.CompleteShow(Show(2,99),new[]{2,1},first.History,
            new HashSet<int>{1},()=>throw new InvalidOperationException(),_=>throw new InvalidOperationException());
        Assert.AreEqual(102,other.UpdatedPairs.Single().ShowsTogether);
        Assert.AreEqual(3,other.History.Count);
        var solo=CommentaryExperienceRules.CompleteShow(Show(3),new[]{1},other.History,new HashSet<int>{1,2},
            ()=>throw new InvalidOperationException(),_=>throw new InvalidOperationException());
        Assert.AreEqual(0,solo.UpdatedPairs.Count);
        Assert.AreEqual(1,solo.SkillDevelopmentWorkerUIDs.Single());
        Assert.ThrowsExactly<InvalidOperationException>(()=>CommentaryExperienceRules.CompleteShow(
            Show() with {Status=ScheduledShowStatus.Cancelled},new[]{1,2},Empty(),new HashSet<int>(),()=>1,_=>"Pair"));
    }
}
