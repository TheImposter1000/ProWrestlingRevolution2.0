using Microsoft.VisualStudio.TestTools.UnitTesting;
using PWR.Gameplay.Ratings;
using PWR.Gameplay.Commentary;

namespace PWR.Tests;

[TestClass]
public sealed class MatchRatingRulesTests
{
    private static RatedParticipant P(int id,decimal performance,decimal crowd=50m,decimal seconds=60m)=>new(id,performance,crowd,seconds);
    [TestMethod]
    public void WeightingIsExactAndBattleRoyalUsesTimeOnlyForWrestling()
    {
        var two=new[]{P(1,95m),P(2,20m)};
        Assert.AreEqual(80m,MatchRatingRules.Weighted(two,false));
        Assert.AreEqual(80m,MatchRatingRules.Weighted(new[]{P(1,95m,95m),P(2,20m,20m)},true));
        Assert.AreEqual(57.5m,MatchRatingRules.Weighted(two,false,true));
        Assert.AreEqual(35m,MatchRatingRules.Weighted(two,false,dominant:2));
        for(int n=2;n<=12;n++)
        {
            var rows=Enumerable.Range(1,n).Select(i=>P(i,80m)).ToArray();
            Assert.IsTrue(Math.Abs(MatchRatingRules.Weighted(rows,false)-80m)<.0000001m);
            Assert.IsTrue(Math.Abs(MatchRatingRules.Weighted(rows,true)-50m)<.0000001m);
        }
        var royal=new[]{P(1,100m,100m,10m),P(2,50m,50m,90m)};
        Assert.AreEqual(55m,MatchRatingRules.BattleRoyalWrestling(royal));
        Assert.AreEqual(80m,MatchRatingRules.BattleRoyalCrowd(royal));
    }
    [TestMethod]
    public void ProductDurationAndAdditiveFinalRating()
    {
        foreach(var (feature,expected) in new[]{(MatchProductFeature.Mainstream,100m),(MatchProductFeature.Traditional,75m),(MatchProductFeature.Pure,60m)})
        {
            var p=MatchRatingRules.Product(new Dictionary<MatchProductFeature,int>{{feature,5}});
            Assert.AreEqual(expected,MatchRatingRules.DurationCeiling(5m,p.MinimumMinutes,false));
            Assert.AreEqual(100m,MatchRatingRules.DurationCeiling(1m,p.MinimumMinutes,true));
        }
        Assert.AreEqual(88m,MatchRatingRules.FinalSegment(80m,new[]{new RatingModifier("Bonus",.15m),new RatingModifier("Penalty",-.05m)}));
        Assert.AreEqual(0m,MatchRatingRules.FinalSegment(50m,new[]{new RatingModifier("Penalty",-2m)}));
    }
    [TestMethod]
    public void DurationCeilingUsesTheFractionOfTheProductMinimum()
    {
        foreach (var (minutes, ceiling) in new[]
        {
            (0m, 40m), (1.99m, 40m), (2m, 60m), (4m, 75m), (6m, 85m),
            (8m, 95m), (9.99m, 95m), (10m, 100m), (15m, 100m)
        })
        {
            Assert.AreEqual(ceiling, MatchRatingRules.DurationCeiling(minutes, 10m, false));
            Assert.AreEqual(ceiling, MatchRatingRules.DurationCeiling(2m * minutes, 20m, false));
        }
    }
    [TestMethod]
    public void IndividualPerformanceBandsAndProtection()
    {
        Assert.AreEqual(2m,MatchWorkerRules.VariationLimit(100m,false,false));
        Assert.AreEqual(2.25m,MatchWorkerRules.VariationLimit(100m,true,true));
        Assert.AreEqual(.05m,MatchWorkerRules.StaminaPenalty(25.01m,25m,false));
        Assert.AreEqual(.35m,MatchWorkerRules.StaminaPenalty(60m,25m,false));
        Assert.AreEqual(0m,MatchWorkerRules.StaminaPenalty(60m,25m,true));
        Assert.AreEqual(.18m,MatchWorkerRules.FatigueOrRust(100m));
        Assert.AreEqual(-.10m,MatchWorkerRules.MoraleModifier(0m));
        Assert.AreEqual(.16m,MatchWorkerRules.BodyPenalty(1m));
        Assert.ThrowsExactly<InvalidOperationException>(()=>MatchWorkerRules.BodyPenalty(0m));
        Assert.AreEqual(.50m,MatchWorkerRules.Mitigation(100m));
        var protect=MatchWorkerRules.Progression(new(KeepStrong:true,Protect:true,KeepItSimple:true));
        Assert.AreEqual(.25m,protect.PopularityLoss);
        Assert.AreEqual(.50m,protect.MomentumLoss);
        Assert.AreEqual(.25m,protect.OwnBotchRisk);
    }
    [TestMethod]
    public void StaffWorkloadGuestAndCommentaryThresholds()
    {
        var producer=MatchStaffRules.Producer(new(1,90m,90m,90m,150m),16m);
        Assert.AreEqual(80m,producer.EffectiveAbility);
        Assert.AreEqual(75m,MatchStaffRules.AssistedPsychology(60m,90m));
        var guest=MatchStaffRules.EvaluateReferees(new(2,10m,false,95m,0m),null,20m,null,5);
        Assert.AreEqual(0m,guest.Modifier);
        Assert.AreEqual(.10m,guest.GuestCrowdBonus);
        Assert.AreEqual(.25m,guest.GuestOverusePenalty);
        Assert.AreEqual(6,CommentaryExperienceRules.SkillBonus(CommentaryExperienceRules.Classify(501)));
        var commentary=MatchStaffRules.Commentary(true,new[]{new CommentatorSkills(1,70m,80m),new CommentatorSkills(2,50m,60m)},
            new[]{new CommentaryExperienceEntry(1,"Pair",1,2,CommentaryExperienceLevel.Excellent,501)},
            _=>MatchChemistryLevel.Great,60m);
        Assert.AreEqual((decimal?)86m,commentary.PlayByPlay);
        Assert.AreEqual((decimal?)96m,commentary.Colour);
        Assert.AreEqual(.06m,commentary.Modifier);
    }
    [TestMethod]
    public void ChemistryNoRelationshipDoesNotRerollAndManagingIsDirectional()
    {
        var key=ChemistryKey.Create(1,2,MatchChemistryType.FightingAgainst);
        Assert.AreEqual(key,ChemistryKey.Create(2,1,MatchChemistryType.FightingAgainst));
        Assert.AreNotEqual(ChemistryKey.Create(1,2,MatchChemistryType.Managing),ChemistryKey.Create(2,1,MatchChemistryType.Managing));
        var established=new Dictionary<ChemistryKey,MatchChemistryLevel>();
        var first=MatchChemistryRules.Discover(key,established,new HashSet<ChemistryKey>(),()=>50m);
        Assert.IsNull(first.Level);Assert.IsTrue(first.NewlyEvaluated);
        var repeat=MatchChemistryRules.Discover(key,established,new HashSet<ChemistryKey>{key},()=>throw new InvalidOperationException());
        Assert.IsNull(repeat.Level);Assert.IsFalse(repeat.NewlyEvaluated);
    }
    [TestMethod]
    public void FinishCompatibilityAndFallSequences()
    {
        var finish=new FinishSelection(ExactFinish.FlashPinfall,FinishType.Tainted,VictoryCondition.Pinfall,1);
        var allowed=new HashSet<VictoryCondition>{VictoryCondition.Pinfall};
        Assert.IsTrue(MatchBookingRules.CompatibleFinish(finish,allowed,_=>false));
        Assert.AreEqual(.675m,MatchBookingRules.ResultProgressionFactor(finish));
        Assert.IsFalse(MatchBookingRules.CompatibleFinish(finish with {Condition=VictoryCondition.Submission},allowed,_=>false));
        Assert.AreEqual(45,Enum.GetValues<ExactFinish>().Length);
        var falls=SpecializedMatchRules.TwoOfThree(1,2,1,TwoOfThreeOutcome.WinnerTwoOneLostFirst,ExactFinish.FlashPinfall,allowed,
            _=>ExactFinish.Pinfall,_=>true);
        CollectionAssert.AreEqual(new[]{2,1,1},falls.Falls.Select(f=>f.WinningSide).ToArray());
        Assert.AreEqual(ExactFinish.FlashPinfall,falls.Falls.Last().Finish);
        Assert.AreEqual(.05m,SpecializedMatchRules.TwoOfThreeDominationPenalty(falls,1));
    }
    [TestMethod]
    public void HeatAndStorylineModifiersAreIndependent()
    {
        Assert.AreEqual(.15m,MatchRatingRules.StorylineModifier(81m,40m));
        Assert.AreEqual(-.15m,MatchRatingRules.StorylineModifier(40m,81m));
        Assert.AreEqual(0m,MatchRatingRules.HeatModifier(100m,false));
        Assert.AreEqual(50m,MatchRatingRules.NextHeat(new(MatchAim.Epic,AimOutcome.Success,90m,90m),100m,false,(_,_)=>throw new InvalidOperationException()));
        Assert.AreEqual(68m,MatchRatingRules.NextHeat(new(MatchAim.WorkCrowd,AimOutcome.Success,90m,56m),92m,true,(_,_)=>throw new InvalidOperationException()));
    }
    [TestMethod]
    public void EliminationTimelineValidatesActualParticipationAndJointCredit()
    {
        var notes=new EliminationInstructions(new Dictionary<int,int>(),new Dictionary<int,int>(),new Dictionary<int,IReadOnlySet<int>>(),
            1,new HashSet<int>{1,2},null,new HashSet<int>(),null,new HashSet<int>());
        var timeline=new[]{new EliminationParticipant(1,1,1,0,null,null,Array.Empty<int>()),
            new EliminationParticipant(2,2,2,0,60,2,new[]{1}),new EliminationParticipant(3,3,3,0,20,1,new[]{1,2})};
        var result=SpecializedMatchRules.ValidateElimination(new Dictionary<int,int>{{1,1},{2,2},{3,3}},MatchRule.Elimination,
            EntranceType.Regular,60,1,notes,new Dictionary<int,IndividualFocus>(),timeline,id=>id.ToString());
        Assert.AreEqual(2,result.Records.Single(r=>r.WorkerUID==1).Eliminations);
        Assert.AreEqual(1,result.Records.Single(r=>r.WorkerUID==2).Eliminations);
        Assert.AreEqual(20,result.Records.Single(r=>r.WorkerUID==3).SurvivalSeconds);
    }
}
