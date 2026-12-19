using Microsoft.VisualStudio.TestTools.UnitTesting;
using PWR.Booking;
using PWR.Gameplay.Gimmicks;
using PWR.Gameplay.Management;
using PWR.Gameplay.Ratings;

namespace PWR.Tests;

[TestClass]
public sealed class GimmickRulesTests
{
    private static readonly DateOnly Date=new(2026,1,1);
    private static IReadOnlySet<int> Ids(params int[] ids)=>ids.ToHashSet();
    private static IReadOnlyDictionary<GimmickSkill,decimal> Skills()=>new Dictionary<GimmickSkill,decimal>
    {{GimmickSkill.Charisma,85m},{GimmickSkill.StarQuality,75m},{GimmickSkill.Acting,80m},{GimmickSkill.Menace,70m},{GimmickSkill.Technical,75m},{GimmickSkill.Microphone,70m}};
    private static GimmickTraits NoTraits()=>new(null,null);
    private static decimal MinLife(GimmickClass rating)=>GimmickRules.LifespanRange(rating).Min;
    private static decimal NoPolicy(decimal _)=>throw new InvalidOperationException("Pending fractional policy.");
    private static decimal NewLife(GimmickClass rating,decimal _)=>MinLife(rating);
    private static ScheduledShow Show(int id,DateOnly date)=>AdvanceBookingRules.CreateOccurrence(id,1,1,date,1) with {Status=ScheduledShowStatus.Completed};
    private static ContractGimmickState Initialize(decimal score,decimal consumption,decimal lifespan,GimmickTraits? traits=null)=>
        GimmickLifecycleRules.Initialize(GimmickLifecycleRules.Empty(1,1,1,GimmickAlignment.Babyface),10,new("Character",GimmickBasis.Swagger),
            GimmickRules.Classify(score),GimmickRules.Status(consumption,lifespan),Date,()=>throw new InvalidOperationException(),
            _=>score,_=>lifespan,_=>traits??NoTraits(),()=>throw new InvalidOperationException(),(_,_)=>consumption,Date,null);

    [TestMethod]
    public void CanonicalBasisAndClassificationMappings()
    {
        CollectionAssert.AreEqual(Enumerable.Range(1,15).ToArray(),GimmickRules.Definitions.Keys.Select(x=>(int)x).OrderBy(x=>x).ToArray());
        Assert.AreEqual(0,(int)GimmickBasis.None);
        Assert.AreEqual(GimmickClass.Awful,GimmickRules.Classify(24.9m));
        Assert.AreEqual(GimmickClass.Poor,GimmickRules.Classify(25m));
        Assert.AreEqual(GimmickClass.Average,GimmickRules.Classify(45m));
        Assert.AreEqual(GimmickClass.VeryGood,GimmickRules.Classify(65m));
        Assert.AreEqual(GimmickClass.Great,GimmickRules.Classify(80m));
        Assert.AreEqual(GimmickClass.Legendary,GimmickRules.Classify(95m));
        Assert.AreEqual(GimmickStatus.BrandNew,GimmickRules.Status(0m,60m));
        Assert.AreEqual(GimmickStatus.Established,GimmickRules.Status(6m,60m));
        Assert.AreEqual(GimmickStatus.Stale,GimmickRules.Status(60m,60m));
        Assert.AreEqual(GimmickStatus.VeryStale,GimmickRules.Status(90m,60m));
        Assert.AreEqual(0m,MatchRatingRules.GimmickModifier(GimmickClass.Legendary,GimmickStatus.VeryStale));
        Assert.AreEqual(.25m,MatchRatingRules.GimmickModifier(GimmickClass.Legendary,GimmickStatus.BrandNew));
    }
    [TestMethod]
    public void InitialCalculationAndSharedProficiencies()
    {
        Assert.AreEqual(81m,GimmickRules.Base(GimmickBasis.Swagger,Skills()));
        Assert.AreEqual(99.8m,GimmickRules.Initial(GimmickBasis.Swagger,Skills(),8m,Ids(153),false,0m,0m,0m,-7m));
        Assert.AreEqual(.20m,GimmickRules.Proficiency(GimmickBasis.Cartoonish,Ids(148)));
        Assert.AreEqual(-.20m,GimmickRules.Proficiency(GimmickBasis.Occult,Ids(160)));
        Assert.AreEqual(0m,GimmickRules.Proficiency(GimmickBasis.Standard,Ids(145)));
        Assert.AreEqual(-20m,GimmickRules.DebutPenalty(Date,Date.AddMonths(2)));
        Assert.AreEqual(-10m,GimmickRules.DebutPenalty(Date,Date.AddMonths(3)));
        Assert.AreEqual(-5m,GimmickRules.DebutPenalty(Date,Date.AddMonths(6)));
        Assert.AreEqual(0m,GimmickRules.DebutPenalty(Date,Date.AddMonths(12)));
        Assert.AreEqual(10m,GimmickRules.PromotionPoints(GimmickClass.Great));
    }
    [TestMethod]
    public void MonthlyConsumptionAndDeduplication()
    {
        Assert.AreEqual(5.35m,new[]{5,8,3,0,10,4}.Sum(GimmickRules.Consumption));
        Assert.AreEqual(.25m,GimmickRules.Deterioration(5,true,NoTraits(),(_,_,_)=>throw new InvalidOperationException()));
        var state=Initialize(85m,0m,48m);
        var show=Show(1,Date.AddDays(1));
        var comparisons=new[]{new GimmickDevelopmentComparison(1,80m,65m),new(2,87m,65m),new(3,79m,65m)};
        state=GimmickLifecycleRules.CompleteShow(state,show,10,true,false,comparisons,Ids(),NoPolicy,(_,_,_)=>throw new InvalidOperationException(),NewLife).State;
        Assert.AreEqual(1,state.QualifyingShows.Count);
        Assert.AreEqual(85m+1m/3m,state.Active!.Effectiveness);
        Assert.IsFalse(GimmickLifecycleRules.CompleteShow(state,show,10,true,false,comparisons,Ids(),NoPolicy,(_,_,_)=>throw new InvalidOperationException(),NewLife).Applied);
        var tick=GimmickLifecycleRules.EndMonth(state,Date.AddMonths(1).AddDays(-1),false,true,(_,_,_)=>throw new InvalidOperationException());
        Assert.AreEqual(.25m,tick.State.Active!.Consumed);
        Assert.AreEqual(0,tick.State.QualifyingShows.Count);
        Assert.IsFalse(GimmickLifecycleRules.EndMonth(tick.State,Date.AddMonths(1).AddDays(-1),false,true,(_,_,_)=>throw new InvalidOperationException()).Applied);
    }
    [TestMethod]
    public void AdjustmentSuccessAndFailureUseSameCooldown()
    {
        Assert.AreEqual(78m,GimmickRules.AdjustmentChance(GimmickAdjustment.Moderate,80m,70m,GimmickBasis.Swagger,Ids()));
        Assert.AreEqual(93.6m,GimmickRules.AdjustmentChance(GimmickAdjustment.Moderate,80m,70m,GimmickBasis.Swagger,Ids(153)));
        Assert.AreEqual(62.4m,GimmickRules.AdjustmentChance(GimmickAdjustment.Moderate,80m,70m,GimmickBasis.Swagger,Ids(163)));
        var state=Initialize(86m,57.6m,48m,new(null,GimmickDisadvantage.DifficultToMarket));
        var result=GimmickLifecycleRules.Adjust(state,1,Date,GimmickAdjustment.Moderate,80m,70m,Ids(),true,()=>0m,NewLife);
        Assert.IsTrue(result.Success);
        Assert.IsTrue(result.DisadvantageRemoved);
        Assert.AreEqual(.84m,result.Change.State.Active!.Consumed/result.Change.State.Active.Lifespan);
        Assert.AreEqual(GimmickStatus.Established,result.Change.State.Active.Status);
        Assert.AreEqual((DateOnly?)Date.AddMonths(6),result.Change.State.Active.AdjustmentAvailable);
        Assert.ThrowsExactly<InvalidOperationException>(()=>GimmickLifecycleRules.Adjust(result.Change.State,2,Date.AddMonths(1),GimmickAdjustment.Minor,80m,70m,Ids(),true,()=>0m,NewLife));
        var failed=GimmickLifecycleRules.Adjust(state,1,Date,GimmickAdjustment.Major,80m,70m,Ids(),true,()=>99m,NewLife);
        Assert.IsFalse(failed.Success);
        Assert.AreEqual(76m,failed.Change.State.Active!.Effectiveness);
        Assert.AreEqual(1.2m,failed.Change.State.Active.Consumed/failed.Change.State.Active.Lifespan);
        Assert.AreEqual((DateOnly?)Date.AddMonths(12),failed.Change.State.Active.AdjustmentAvailable);
    }
    [TestMethod]
    public void PlannedDebutAndReturningCharacterDoNotReroll()
    {
        var state=Initialize(85m,48m,48m);
        var planned=GimmickLifecycleRules.Plan(state,new(1,11,"New Character",GimmickBasis.Swagger,null,false),true);
        Assert.AreEqual(10,planned.Active!.CharacterUID);
        var change=GimmickLifecycleRules.Debut(planned,1,Show(1,Date.AddMonths(1)),true,true,Skills(),0m,Ids(),false,null,0m,()=>0m,MinLife,_=>NoTraits());
        Assert.AreEqual(61m,change.State.Active!.Effectiveness);
        Assert.AreEqual(GimmickStatus.BrandNew,change.State.Active.Status);
        Assert.AreEqual(48m,change.State.Previous.Single().Consumed);
        Assert.IsFalse(GimmickLifecycleRules.Debut(change.State,1,Show(1,Date.AddMonths(1)),true,true,Skills(),0m,Ids(),false,null,0m,()=>throw new InvalidOperationException(),MinLife,_=>NoTraits()).Applied);
        var returning=GimmickLifecycleRules.Plan(change.State,new(2,10,"Character",GimmickBasis.Swagger,null,true),true);
        var restored=GimmickLifecycleRules.Return(returning,2,Show(2,Date.AddMonths(13)),true,true,(old,_)=>old.AdjustmentAvailable,(old,_)=>old);
        Assert.AreEqual(85m,restored.State.Active!.Effectiveness);
        Assert.AreEqual(33.6m,restored.State.Active.Consumed);
        Assert.AreEqual(48m,restored.State.Active.Lifespan);
    }
    [TestMethod]
    public void SignatureAndTurnRetainIndependentRecognition()
    {
        var state=Initialize(97m,60m,60m);
        Assert.IsFalse(GimmickLifecycleRules.SignatureEligible(state.Active!,Date.AddMonths(35)));
        var first=GimmickLifecycleRules.Recognize(new(1,Ids()),state,Date.AddMonths(36),false);
        Assert.IsTrue(first.NewlyRecognized);
        Assert.IsTrue(first.NeedsAttributeAssignment);
        Assert.IsTrue(GimmickLifecycleRules.IsRecognized(first.State,1,10));
        var turned=GimmickLifecycleRules.RetainTurn(state,1,Show(1,Date.AddMonths(36)),GimmickAlignment.Heel,GimmickClass.Great,true);
        Assert.AreEqual(48m,turned.State.Active!.Consumed);
        Assert.AreEqual(97m,turned.State.Active.Effectiveness);
        Assert.AreEqual(10,turned.State.Active.CharacterUID);
        Assert.AreEqual(-.30m,GimmickRules.TurnPenalty(Date,Date.AddMonths(2)));
    }
    [TestMethod]
    public void TraitChancesAndFutureModifiers()
    {
        Assert.AreEqual((100m,5m),GimmickRules.TraitChances(GimmickClass.Legendary));
        Assert.AreEqual(30m,GimmickRules.AiChance(GimmickClass.Legendary,GimmickStatus.VeryStale));
        Assert.AreEqual(3m,GimmickRules.SignatureReplacementWillingness(30m,true,true));
        Assert.AreEqual(30m,GimmickRules.SignatureReplacementWillingness(30m,true,false));
        Assert.ThrowsExactly<InvalidOperationException>(()=>GimmickRules.ValidateTraits(new(GimmickAdvantage.HighlyMarketable,GimmickDisadvantage.DifficultToMarket)));
        var traits=new GimmickTraits(GimmickAdvantage.AudienceConnection,null);
        Assert.AreEqual(.775m,.50m*(1m+GimmickRules.PositivePopularityModifier(GimmickClass.Legendary,traits)+.20m));
    }
    [TestMethod]
    public void CreativeQualityRevisionDoesNotAlterCosts()
    {
        Assert.AreEqual(76m,CreativeIdeaRules.WorkerIdeaQuality(CreativeIdeaType.GimmickIdea,80m,70m));
        Assert.AreEqual(74m,CreativeIdeaRules.WorkerIdeaQuality(CreativeIdeaType.AngleIdea,80m,70m));
        Assert.AreEqual(74m,CreativeIdeaRules.WorkerIdeaQuality(CreativeIdeaType.StorylineIdea,80m,70m));
        Assert.AreEqual(50m,CreativeIdeaRules.Cost(CreativeIdeaType.GimmickIdea));
        Assert.ThrowsExactly<InvalidOperationException>(()=>CreativeIdeaRules.WorkerIdeaQuality(CreativeIdeaType.CharacterIdea,80m,70m));
    }
}
