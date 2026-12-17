using Microsoft.VisualStudio.TestTools.UnitTesting;
using PWR.Gameplay.Attributes;
using PWR.Gameplay.Ratings;
using PWR.Gameplay.Workers;
namespace PWR.Tests;

[TestClass]
public sealed class WorkerAttributeRulesTests
{
    private static IReadOnlySet<int> Ids(params int[] ids)=>ids.ToHashSet();
    private static AttributeAssignment A(int uid,int attr,bool hidden=false,bool permanent=false)=>new(uid,1,attr,hidden,permanent);
    [TestMethod]
    public void FixedCatalogueAndVisibility()
    {
        var d=WorkerAttributeRegistry.Definitions;
        CollectionAssert.AreEqual(Enumerable.Range(1,500).ToArray(),d.Keys.OrderBy(x=>x).ToArray());
        Assert.AreEqual(500,d.Values.Select(x=>x.Name).Distinct(StringComparer.OrdinalIgnoreCase).Count());
        Assert.AreEqual(162,d.Values.Count(x=>x.Category==AttributeCategory.Personality));
        Assert.AreEqual(161,d.Values.Count(x=>x.Category==AttributeCategory.Performance));
        Assert.AreEqual(25,d.Values.Count(x=>x.Category==AttributeCategory.Addictions));
        Assert.AreEqual(152,d.Values.Count(x=>x.Category==AttributeCategory.Other));
        Assert.AreEqual(29,d.Values.Count(x=>x.Primary));
        Assert.IsTrue(d.Values.All(x=>!string.IsNullOrWhiteSpace(x.Description)&&!string.IsNullOrWhiteSpace(x.GameplayRule)));
        var rows=new[]{A(1,1,true),A(2,497),A(3,143)};
        Assert.AreEqual((PrimaryPersonality?)PrimaryPersonality.Professional,WorkerAttributeRegistry.Personality(rows));
        Assert.IsNull(WorkerAttributeRegistry.Personality(rows,true));
        CollectionAssert.AreEqual(new[]{"Amazing Babyface","Promo Specialist"},WorkerAttributeRegistry.Profile(rows).Select(x=>x.Name).ToArray());
        Assert.AreEqual((int?)123,WorkerAttributeRegistry.LegacyByName("Workhorse"));
    }
    [TestMethod]
    public void CompatibilityIsReciprocalAndNotTransitive()
    {
        Assert.IsTrue(WorkerAttributeRegistry.Incompatible(1,29));
        Assert.IsTrue(WorkerAttributeRegistry.Incompatible(123,128));
        Assert.IsFalse(WorkerAttributeRegistry.Incompatible(122,128));
        Assert.IsTrue(WorkerAttributeRegistry.Incompatible(54,53));
        Assert.IsFalse(WorkerAttributeRegistry.Incompatible(53,55));
        Assert.IsTrue(WorkerAttributeRegistry.Incompatible(125,123));
        Assert.IsFalse(WorkerAttributeRegistry.Incompatible(167,168));
        Assert.IsFalse(WorkerAttributeRegistry.Incompatible(442,488));
    }
    [TestMethod]
    public void EditorReplacesAllConflictsButNaturalAssignmentIsAtomic()
    {
        var rows=new[]{A(1,53,true,true),A(2,55),A(3,143)};
        var rejected=AttributeAssignmentRules.Assign(rows,A(4,54),Ids(1),false,_=>true);
        Assert.IsFalse(rejected.Accepted);Assert.AreEqual(3,rejected.Assignments.Count);
        var accepted=AttributeAssignmentRules.Assign(rows,A(4,54),Ids(1),true,_=>false);
        CollectionAssert.AreEquivalent(new[]{1,2},accepted.RemovedUIDs.ToArray());
        Assert.AreEqual(2,accepted.Assignments.Count);
        Assert.IsFalse(AttributeAssignmentRules.Assign(accepted.Assignments,A(5,54),Ids(1),true,_=>true).Accepted);
        Assert.IsFalse(AttributeAssignmentRules.Remove(rows,1,false).Accepted);
        Assert.IsTrue(AttributeAssignmentRules.Remove(rows,1,true).Accepted);
        Assert.IsTrue(AttributeAssignmentRules.Validate(new[]{A(1,1),A(2,17)},Ids(1)).Count>0);
    }
    [TestMethod]
    public void TemporaryLifetimeDoesNotRerollAndPermanentOverridesExpiration()
    {
        DateOnly date=new(2026,12,14);
        var state=new AttributeLifecycleState(new[]{A(1,417),A(2,413,permanent:true),A(3,495)},Array.Empty<AttributeLifetime>(),new HashSet<(int,int)>());
        state=AttributeLifecycleRules.Initialize(state,date,(min,_)=>min,_=>null);
        Assert.AreEqual(date.AddMonths(3),state.Lifetimes.Single(l=>l.AssignmentUID==1).Expires);
        state=AttributeLifecycleRules.Initialize(state,date.AddDays(1),(_,_)=>throw new InvalidOperationException(),_=>null);
        state=AttributeLifecycleRules.Expire(state,date.AddMonths(36));
        Assert.AreEqual(2,state.Assignments.Single().UID);
        Assert.IsTrue(state.CareerAchievements.Contains((1,495)));
        Assert.IsTrue(AttributeLifecycleRules.BackyarderRemoval(60,60));
        Assert.IsFalse(AttributeLifecycleRules.BackyarderRemoval(60,59));
    }
    [TestMethod]
    public void SpecialtyCapsAndWeightThresholds()
    {
        var features=new HashSet<AttributeMatchFeature>{AttributeMatchFeature.Chain,AttributeMatchFeature.Cage};
        decimal Run(int[] ids,decimal gap)=>AttributeEffectRules.Match(Ids(ids),new(Features:features,OpponentWeightDifferences:new[]{gap}),MatchAim.Regular,MatchRule.OneFall,new(),new(),10,false);
        Assert.AreEqual(.10m,Run(new[]{172,173},0));
        Assert.AreEqual(.10m,Run(new[]{450},100));
        Assert.AreEqual(0m,Run(new[]{450},99));
        Assert.AreEqual(.10m,Run(new[]{451},-100));
        Assert.AreEqual(-4m,AttributeEffectRules.UnderdogLoss(Ids(429),-4m,new[]{99m}));
        Assert.AreEqual(-2m,AttributeEffectRules.UnderdogLoss(Ids(429),-4m,new[]{100m}));
        Assert.AreEqual(-2m,AttributeEffectRules.UnderdogLoss(Ids(429),-4m,new[]{101m}));
        Assert.AreEqual(-2m,AttributeEffectRules.UnderdogLoss(Ids(429),-4m,new[]{100m,101m}));
        Assert.IsTrue(AttributeEffectRules.UnderdogRestriction(Ids(429),new(Domination:true)));
        Assert.IsTrue(AttributeEffectRules.UnderdogRestriction(Ids(429),new(KeepStrong:true)));
        Assert.IsTrue(AttributeEffectRules.TagSpecialist(Ids(217),Ids(217),15,null));
        Assert.IsFalse(AttributeEffectRules.TagSpecialist(Ids(217),Ids(217),14,null));
        Assert.IsFalse(AttributeEffectRules.TagSpecialist(Ids(217),Ids(217),15,MatchChemistryLevel.Poor));
    }
    [TestMethod]
    public void NumericalEffectsAndPrimaryImmunity()
    {
        Assert.AreEqual(90m,AttributeEffectRules.Rating(75m,AttributeCalculation.MatchPerformance,.20m));
        Assert.AreEqual(.50m,AttributeEffectRules.Cap(AttributeCalculation.MatchPerformance,.90m));
        Assert.AreEqual(.03m,AttributeEffectRules.Probability(.01m,2m));
        Assert.AreEqual(0m,AttributeEffectRules.Probability(.01m,2m,true));
        Assert.AreEqual(.10m,AttributeEffectRules.Penalty(.20m,new[]{.50m}));
        Assert.AreEqual(.05m,AttributeEffectRules.Penalty(.20m,new[]{.50m,.50m}));
        Assert.AreEqual(0m,AttributeEffectRules.MoraleChange(Ids(8,65),-10m,AttributeMoraleReason.Ordinary));
        Assert.AreEqual(15m,AttributeEffectRules.MoraleChange(Ids(63),10m,AttributeMoraleReason.Ordinary));
        Assert.IsTrue(AttributeLifecycleRules.PreventsAddiction(Ids(292,486),291));
        Assert.IsFalse(AttributeLifecycleRules.PreventsAddiction(Ids(292),289));
        Assert.AreEqual(0m,AttributeEffectRules.RefereeContribution(Ids(499),-.10m));
    }
    [TestMethod]
    public void AchievementUsesRollingHistoryAndBothThresholds()
    {
        DateOnly date=new(2026,12,14);
        var history=Enumerable.Range(1,10).Select(i=>new AttributeMatchAchievement(i,1,date.AddMonths(-i),85m,90m)).ToArray();
        Assert.IsTrue(AttributeLifecycleRules.FiveStarEligible(1,date,history));
        Assert.IsFalse(AttributeLifecycleRules.FiveStarEligible(1,date,history.Take(9).Append(history[0])));
        Assert.IsFalse(AttributeLifecycleRules.FiveStarEligible(1,date,history.Take(9).Append(history[9] with {IndividualPerformance=89m})));
        Assert.AreEqual(.10m,AttributeEffectRules.FiveStarBonus(Ids(461),85m));
        Assert.AreEqual(0m,AttributeEffectRules.FiveStarBonus(Ids(461),84m));
        Assert.IsTrue(AttributeLifecycleRules.SignatureEligible(36,12));
        Assert.IsFalse(AttributeLifecycleRules.SignatureEligible(36,11));
    }
    [TestMethod]
    public void ProducerSpecialtiesRetainTheirOriginalAttributeUidsAndLegacyImportAliases()
    {
        Assert.AreEqual("Producer Of The Old School",WorkerAttributeRegistry.Get(240).Name);
        Assert.AreEqual((int?)240,WorkerAttributeRegistry.LegacyByName("Agent Of The Old School"));
        Assert.AreEqual((int?)240,WorkerAttributeRegistry.LegacyByName("Producer Of The Old School"));
        Assert.AreEqual("Producer Of Tag Teams",WorkerAttributeRegistry.Get(241).Name);
        Assert.AreEqual((int?)241,WorkerAttributeRegistry.LegacyByName("Agent Of Tag Teams"));
        Assert.AreEqual((int?)241,WorkerAttributeRegistry.LegacyByName("Producer Of Tag Teams"));
        Assert.AreEqual("Producer Of Rumbles",WorkerAttributeRegistry.Get(242).Name);
        Assert.AreEqual((int?)242,WorkerAttributeRegistry.LegacyByName("Agent Of Rumbles"));
        Assert.AreEqual((int?)242,WorkerAttributeRegistry.LegacyByName("Producer Of Rumbles"));
        Assert.AreEqual("Producer Of Epics",WorkerAttributeRegistry.Get(243).Name);
        Assert.AreEqual((int?)243,WorkerAttributeRegistry.LegacyByName("Agent Of Epics"));
        Assert.AreEqual((int?)243,WorkerAttributeRegistry.LegacyByName("Producer Of Epics"));
        Assert.AreEqual("Producer Of Stories",WorkerAttributeRegistry.Get(244).Name);
        Assert.AreEqual((int?)244,WorkerAttributeRegistry.LegacyByName("Agent Of Stories"));
        Assert.AreEqual((int?)244,WorkerAttributeRegistry.LegacyByName("Producer Of Stories"));
        Assert.AreEqual("Producer Of Chaos",WorkerAttributeRegistry.Get(245).Name);
        Assert.AreEqual((int?)245,WorkerAttributeRegistry.LegacyByName("Agent Of Chaos"));
        Assert.AreEqual((int?)245,WorkerAttributeRegistry.LegacyByName("Producer Of Chaos"));
        Assert.AreEqual("Producer Of Comedy",WorkerAttributeRegistry.Get(246).Name);
        Assert.AreEqual((int?)246,WorkerAttributeRegistry.LegacyByName("Agent Of Comedy"));
        Assert.AreEqual((int?)246,WorkerAttributeRegistry.LegacyByName("Producer Of Comedy"));
        Assert.AreEqual("Producer Of Stunt Shows",WorkerAttributeRegistry.Get(247).Name);
        Assert.AreEqual((int?)247,WorkerAttributeRegistry.LegacyByName("Agent Of Stunt Shows"));
        Assert.AreEqual((int?)247,WorkerAttributeRegistry.LegacyByName("Producer Of Stunt Shows"));
        Assert.AreEqual("Producer Of Technique",WorkerAttributeRegistry.Get(248).Name);
        Assert.AreEqual((int?)248,WorkerAttributeRegistry.LegacyByName("Agent Of Technique"));
        Assert.AreEqual((int?)248,WorkerAttributeRegistry.LegacyByName("Producer Of Technique"));
        Assert.AreEqual("Producer Of Spectacles",WorkerAttributeRegistry.Get(249).Name);
        Assert.AreEqual((int?)249,WorkerAttributeRegistry.LegacyByName("Agent Of Spectacles"));
        Assert.AreEqual((int?)249,WorkerAttributeRegistry.LegacyByName("Producer Of Spectacles"));
        Assert.AreEqual("Producer Of Squashes",WorkerAttributeRegistry.Get(250).Name);
        Assert.AreEqual((int?)250,WorkerAttributeRegistry.LegacyByName("Agent Of Squashes"));
        Assert.AreEqual((int?)250,WorkerAttributeRegistry.LegacyByName("Producer Of Squashes"));
        Assert.AreEqual("Producer Of Stipulations",WorkerAttributeRegistry.Get(251).Name);
        Assert.AreEqual((int?)251,WorkerAttributeRegistry.LegacyByName("Agent Of Stipulations"));
        Assert.AreEqual((int?)251,WorkerAttributeRegistry.LegacyByName("Producer Of Stipulations"));
        Assert.AreEqual("Producer Of Development",WorkerAttributeRegistry.Get(252).Name);
        Assert.AreEqual((int?)252,WorkerAttributeRegistry.LegacyByName("Agent Of Development"));
        Assert.AreEqual((int?)252,WorkerAttributeRegistry.LegacyByName("Producer Of Development"));
        Assert.AreEqual("Producer Of Drama",WorkerAttributeRegistry.Get(253).Name);
        Assert.AreEqual((int?)253,WorkerAttributeRegistry.LegacyByName("Agent Of Drama"));
        Assert.AreEqual((int?)253,WorkerAttributeRegistry.LegacyByName("Producer Of Drama"));
        Assert.AreEqual("Future Producer",WorkerAttributeRegistry.Get(401).Name);
        Assert.AreEqual((int?)401,WorkerAttributeRegistry.LegacyByName("Future Road Agent"));
        Assert.AreEqual((int?)401,WorkerAttributeRegistry.LegacyByName("Future Producer"));
        Assert.AreEqual((int?)401,WorkerAttributeRegistry.LegacyByName("  future road agent  "));
    }
}
