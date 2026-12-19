using Microsoft.VisualStudio.TestTools.UnitTesting;
using PWR.Booking;
using PWR.Gameplay.ChildCompanies;
using PWR.Gameplay.CompanySizes;
using PWR.Gameplay.Ratings;

namespace PWR.Tests;
[TestClass]
public sealed class OverallShowRatingRulesTests
{
    private static readonly DateOnly Date=new(2026,12,13);
    private static ScheduledShow Show()=>AdvanceBookingRules.CreateOccurrence(1,1,1,Date,1) with {Status=ScheduledShowStatus.Completed};
    private static CompletedShowSegment Match(int uid,int order,decimal rating,ShowCardSection section=ShowCardSection.MainCard,
        decimal minutes=10m,MatchAim aim=MatchAim.Regular,AimOutcome outcome=AimOutcome.Success,params int[] stories)=>
        new(uid,1,section,order,ShowSegmentKind.Match,minutes,rating,aim,outcome,stories.ToHashSet());
    private static CompletedShowSegment Angle(int uid,int order,decimal rating,ShowCardSection section=ShowCardSection.MainCard,decimal minutes=10m,params int[] stories)=>
        new(uid,1,section,order,ShowSegmentKind.Angle,minutes,rating,null,null,stories.ToHashSet());
    private static Dictionary<MatchProductFeature,int> Product(params MatchProductFeature[] features)=>features.ToDictionary(x=>x,_=>5);
    private static ProductionCompany Company(int uid=1,CompanySize size=CompanySize.National,int region=1,int country=1,int continent=1,
        ShowProductionLevels? levels=null)=>new(uid,size,region,country,continent,true,levels??new(1,1,1,1));
    private static ShowRatingInput Input(params CompletedShowSegment[] segments)=>new(Show(),new(1,CompanySize.National,0,SizeTransitionStatus.None,null),
        segments,Product(),ShowRatioCategory.Event,100m,50m,false,0,Company(),Array.Empty<ProductionCompany>(),true,
        Array.Empty<AnnouncementFulfillment>(),new Dictionary<int,decimal>());
    private static ShowRatingResult Run(ShowRatingInput input)=>OverallShowRatingRules.Evaluate(input,new HashSet<int>());
    private static AnnouncementFulfillment Announcement(int uid,bool publicized=true,AnnouncementChangeReason reason=AnnouncementChangeReason.Voluntary)=>
        new(uid,1,publicized,false,new HashSet<int>{10},new HashSet<int>(),1,null,new HashSet<int>(),new HashSet<int>(),reason);

    [TestMethod]
    public void ProductWeightsReuseExistingEmphasisAndDefault()
    {
        foreach(var feature in Enum.GetValues<MatchProductFeature>())
        {
            var weights=OverallShowRatingRules.ProductWeights(Product(feature));
            decimal expected=feature switch {MatchProductFeature.Mainstream or MatchProductFeature.Comedy or MatchProductFeature.Risque=>.30m,
                MatchProductFeature.Modern or MatchProductFeature.Realism or MatchProductFeature.HyperRealism or MatchProductFeature.Pure=>.70m,_=>.50m};
            Assert.AreEqual(expected,weights.Matches);
            Assert.AreEqual(1m,weights.Matches+weights.Angles);
        }
        Assert.AreEqual(new ProductShowWeights(.5m,.5m),OverallShowRatingRules.ProductWeights(Product()));
        Assert.AreEqual(new ProductShowWeights(.5m,.5m),OverallShowRatingRules.ProductWeights(Product(MatchProductFeature.Modern,MatchProductFeature.Mainstream)));
    }
    [TestMethod]
    public void ThreeRingCircusKeepsMainEventAndAllowsSupportingCards()
    {
        var result=Run(Input(Match(1,1,90m,ShowCardSection.PreShow),Match(2,1,80m),Match(3,2,60m),
            Angle(4,3,100m),Match(5,1,99m,ShowCardSection.PostShow)));
        Assert.AreEqual(3,result.MainEventUID);
        CollectionAssert.AreEqual(new[]{3,5,1},result.QualifyingMatchUIDs.ToArray());
        Assert.AreEqual(83m,result.MatchRating);
        Assert.AreEqual(60m,Run(Input(Match(3,1,60m))).MatchRating);
        Assert.AreEqual(70m,Run(Input(Match(2,1,80m),Match(3,2,60m))).MatchRating);
    }
    [TestMethod]
    public void ConsistentAnglesAndMatchOnlyCards()
    {
        var input=Input(Match(1,1,85m),Angle(2,1,90m,ShowCardSection.PreShow),Angle(3,2,85m),
            Angle(4,3,92m),Angle(5,4,88m),Angle(6,1,95m,ShowCardSection.PostShow));
        var result=Run(input);
        Assert.AreEqual((decimal?)90m,result.AverageAngleRating);
        Assert.AreEqual((decimal?)96.75m,result.AdjustedAngleRating);
        Assert.AreEqual(90.875m,result.BaseRating);
        Assert.AreEqual((decimal?)100m,Run(Input(Match(1,1,100m),Angle(2,2,100m))).AdjustedAngleRating);
        var only=Run(Input(Match(1,1,85m)) with {Product=Product(MatchProductFeature.Mainstream)});
        Assert.AreEqual(85m,only.BaseRating);Assert.IsNull(only.AdjustedAngleRating);
        Assert.IsTrue(OverallShowRatingRules.CanRun(new[]{(ShowCardSection.MainCard,ShowSegmentKind.Match,true)}));
        Assert.IsFalse(OverallShowRatingRules.CanRun(new[]{(ShowCardSection.MainCard,ShowSegmentKind.Angle,true)}));
        Assert.ThrowsExactly<InvalidOperationException>(()=>Run(Input(Angle(1,1,85m))));
        Assert.ThrowsExactly<InvalidOperationException>(()=>Run(Input(Match(1,1,85m,ShowCardSection.PreShow))));
    }
    [TestMethod]
    public void RatioUsesActualMinutesAndBothDirections()
    {
        var result=Run(Input(Match(1,1,90m,minutes:90m),Angle(2,2,90m,minutes:30m)) with {EventMatchRatio=50m});
        Assert.AreEqual(75m,result.ActualMatchRatio);
        Assert.AreEqual(-.05m,result.Modifiers.Single(m=>m.Name=="Match Ratio").Fraction);
        Assert.AreEqual(.025m,OverallShowRatingRules.MatchRatioPenalty(30m,45m));
        Assert.AreEqual(.15m,OverallShowRatingRules.MatchRatioPenalty(100m,40m));
        Assert.AreEqual(0m,OverallShowRatingRules.MatchRatioPenalty(60m,50m));
    }
    [TestMethod]
    public void AimAndStorylineRequirementsDeduplicateAndRequireSuccess()
    {
        var features=Product(MatchProductFeature.Modern,MatchProductFeature.Daredevil,MatchProductFeature.Hardcore,
            MatchProductFeature.Traditional,MatchProductFeature.Mainstream);
        var input=Input(Match(1,1,90m,aim:MatchAim.CarCrash,stories:new[]{10}),
            Match(2,2,80m,aim:MatchAim.Storytelling,outcome:AimOutcome.ExecutionFailure,stories:new[]{10}),
            Angle(3,3,90m,stories:new[]{10,11})) with {Product=features};
        var result=Run(input);
        CollectionAssert.AreEqual(new[]{ProductAimRequirement.Storytelling},result.MissingAims.ToArray());
        Assert.AreEqual(0,result.MissingStorylines);
        var missing=Run(input with {Segments=new[]{input.Segments[0]}});
        Assert.AreEqual(1,missing.MissingStorylines);
        Assert.AreEqual(-.05m,missing.Modifiers.Single(x=>x.Name=="Storyline coverage").Fraction);
        Assert.AreEqual(3,OverallShowRatingRules.StorylinesRequired(CompanySize.Global,features));
    }
    [TestMethod]
    public void CommentaryAndProductionCapsUseEligibleRivals()
    {
        CollectionAssert.AreEqual(new[]{.10m,.05m,0m,0m},Enumerable.Range(0,4).Select(n=>OverallShowRatingRules.CommentaryPenalty(true,n)).ToArray());
        Assert.AreEqual(0m,OverallShowRatingRules.CommentaryPenalty(false,0));
        var own=Company();var rival=Company(2,CompanySize.Regional,region:2,levels:new(4,3,3,2));
        Assert.AreEqual(.10m,OverallShowRatingRules.ProductionPenalty(own,new[]{rival},true));
        Assert.AreEqual(.10m,OverallShowRatingRules.ProductionPenalty(own,new[]{rival},false));
        Assert.AreEqual(0m,OverallShowRatingRules.ProductionPenalty(own,new[]{rival with {CountryUID=2}},true));
        var broadcastOnly=rival with {Levels=new(1,1,4,1)};
        Assert.AreEqual(.07m,OverallShowRatingRules.ProductionPenalty(own,new[]{broadcastOnly},true));
        Assert.AreEqual(0m,OverallShowRatingRules.ProductionPenalty(own,new[]{broadcastOnly},false));
    }
    [TestMethod]
    public void PublicAnnouncementPenaltiesUseOneRecordAndLegitimateReason()
    {
        var pop=new Dictionary<int,decimal>{{10,95m}};
        Assert.AreEqual(.05m,OverallShowRatingRules.PrebookingPenalty(true,1,new[]{Announcement(1,reason:AnnouncementChangeReason.InjuryOrIllness)},pop));
        Assert.AreEqual(.05m,OverallShowRatingRules.PrebookingPenalty(true,1,new[]{Announcement(1,reason:AnnouncementChangeReason.UnavoidableAbsence)},pop));
        Assert.AreEqual(.10m,OverallShowRatingRules.PrebookingPenalty(true,1,new[]{Announcement(1,reason:AnnouncementChangeReason.AuthorizedAbsence)},pop));
        Assert.AreEqual(0m,OverallShowRatingRules.PrebookingPenalty(true,1,new[]{Announcement(1,false)},pop));
        Assert.AreEqual(0m,OverallShowRatingRules.PrebookingPenalty(false,1,new[]{Announcement(1)},pop));
        Assert.AreEqual(.20m,OverallShowRatingRules.PrebookingPenalty(true,1,Enumerable.Range(1,3).Select(i=>Announcement(i)),pop));
        var delivered=Announcement(1) with {Delivered=true,ActualWorkers=new HashSet<int>{10,99},ActualMatchTypeUID=1};
        Assert.AreEqual(0m,OverallShowRatingRules.PrebookingPenalty(true,1,new[]{delivered},pop));
        Assert.AreEqual(.10m,OverallShowRatingRules.PrebookingPenalty(true,1,new[]{delivered with {ActualMatchTypeUID=2}},pop));
    }
    [TestMethod]
    public void AdditiveFinalRatingAndDuplicateGuard()
    {
        var input=Input(Match(1,1,90m)) with {EventMatchRatio=85m,IsBroadcast=true,CommentatorCount=1,
            Announcements=new[]{Announcement(1)},AdvertisedRegionalPopularity=new Dictionary<int,decimal>{{10,55m}}};
        var result=Run(input);
        Assert.AreEqual(90m*(1m-.025m-.05m-.04m),result.FinalRating);
        Assert.AreEqual(80,result.DisplayRating);
        Assert.ThrowsExactly<InvalidOperationException>(()=>OverallShowRatingRules.Evaluate(input,new HashSet<int>{1}));
        Assert.AreEqual(0m,MatchRatingRules.FinalSegment(100m,new[]{new RatingModifier("Combined",-1.1m)}));
        CollectionAssert.AreEquivalent(new[]{"FinalShowRating","Feedback"},typeof(ShowRatingView).GetProperties().Select(p=>p.Name).ToArray());
    }
}
