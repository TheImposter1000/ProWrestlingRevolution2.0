using Microsoft.VisualStudio.TestTools.UnitTesting;
using PWR.Gameplay.Ratings;
using PWR.Gameplay.Commentary;
using PWR.Gameplay.Storylines;

namespace PWR.Tests;

[TestClass]
public sealed class AngleRatingRulesTests
{
    private static AngleWorker Worker(int id=1)=>new(id,"Worker "+id,25m,90m,55m,GimmickClass.Average,ContractPush.MainEventer,
        60m,80m,40m,50m,90m,70m,80m,60m,20m,95m,55m);
    private static AngleParticipant Participant(AngleRole role,int id=1,AngleWorker? w=null,bool? speaks=null)=>
        new(w??Worker(id),role,speaks??AngleParticipantRules.RequiresSpeech(role),true,AngleLanguage.Fluent);
    // Explicit test fixtures only: not production defaults for unresolved policies.
    private static AnglePolicies Policy()=>new(_=>ContractPush.MainEventer,_=>throw new InvalidOperationException(),
        (_,m)=>m,_=>0m,b=>b*.375m,(_,_)=>throw new InvalidOperationException("Supporting-only policy pending."),
        _=>throw new InvalidOperationException("No principal content policy pending."),(_,_)=>true,
        (previous,part)=>previous+part,_=>throw new InvalidOperationException("Fractional ceiling pending."),()=>50m);
    private static AnglePart Part(decimal minutes,params AngleParticipant[] people)=>new("Part",minutes,AngleLocation.InRing,
        AngleType.Angle,AngleStatus.Live,AngleContent.Generic,people,Array.Empty<Storyline>(),Array.Empty<AngleManagerLink>());
    private static AngleInput Input(params AnglePart[] parts)=>new(1,1,"Angle",AngleDialogue.Scripted,AngleImportance.Important,null,parts,
        new Dictionary<MatchProductFeature,int>(),new ProducerStats(90,65m,65m,65m,0m),false,Array.Empty<CommentatorSkills>(),
        Array.Empty<CommentaryExperienceEntry>(),50m,true,0,new Dictionary<ChemistryKey,MatchChemistryLevel>(),new HashSet<ChemistryKey>());
    private static AngleRatingResult Run(AngleInput input,AnglePolicies? policy=null)=>AngleRatingRules.Evaluate(input,policy??Policy(),new HashSet<int>());
    private static AngleIndividual Individual(int id,AngleRole role,decimal? performance,decimal? crowd)=>
        new(id,role,performance,performance,crowd,crowd,Array.Empty<RatingModifier>(),Array.Empty<RatingModifier>());

    [TestMethod]
    public void AllTwentyOneRolesUseApprovedBaseFormulas()
    {
        var expected=new Dictionary<AngleRole,decimal?>{
            {AngleRole.Attacker,75m},{AngleRole.BackgroundPlayer,null},{AngleRole.BeingInterviewed,76m},
            {AngleRole.Bodyguard,90m},{AngleRole.CameoAppearance,null},{AngleRole.CharacterDevelopment,62m},
            {AngleRole.ComicRelief,58m},{AngleRole.CuttingAPromo,70m},{AngleRole.DramaticActing,44m},
            {AngleRole.Fighting,75m},{AngleRole.Interviewer,78m},{AngleRole.Intimidation,75m},
            {AngleRole.MakingTheSave,75m},{AngleRole.NonSpeakingAppearance,null},{AngleRole.OffScreen,null},
            {AngleRole.SegmentHost,70m},{AngleRole.SellingAnInjury,48m},{AngleRole.SexAppeal,70m},
            {AngleRole.SubjectOfVideo,null},{AngleRole.Victim,47m},{AngleRole.WorkingTheCrowd,80m}};
        Assert.AreEqual(21,Enum.GetValues<AngleRole>().Length);
        foreach(var role in Enum.GetValues<AngleRole>())
        {
            Assert.AreEqual(expected[role],AngleParticipantRules.BasePerformance(Worker(),role),role.ToString());
            decimal? crowd=role==AngleRole.OffScreen?null:AngleParticipantRules.PopularityOnly(role)?25m:57.5m;
            Assert.AreEqual(crowd,AngleParticipantRules.CrowdBase(Participant(role),Policy()),role.ToString());
        }
        Assert.AreEqual((decimal?)57.5m,AngleParticipantRules.CrowdBase(Participant(AngleRole.CuttingAPromo,w:Worker() with {Push=ContractPush.Automatic}),Policy()));
        CollectionAssert.AreEqual(new[]{10m,25m,40m,55m,70m,90m,85m},Enum.GetValues<ContractPush>().Skip(1).Select(AngleParticipantRules.PushValue).ToArray());
    }
    [TestMethod]
    public void SupportingRolesReserveCollectiveAllowancesAndOffScreenAddsNoZero()
    {
        var people=new[]{Individual(1,AngleRole.BeingInterviewed,80m,80m),Individual(2,AngleRole.Interviewer,40m,40m),
            Individual(3,AngleRole.Interviewer,60m,60m),Individual(4,AngleRole.OffScreen,null,null)};
        Assert.AreEqual((decimal?)72.5m,AngleRatingRules.Aggregate(people,true,Policy()));
        Assert.AreEqual((decimal?)77m,AngleRatingRules.Aggregate(people,false,Policy()));
        var all=people.Append(Individual(5,AngleRole.Bodyguard,100m,100m)).Append(Individual(6,AngleRole.BackgroundPlayer,null,20m))
            .Append(Individual(7,AngleRole.CameoAppearance,null,60m)).ToArray();
        Assert.AreEqual((decimal?)75.5m,AngleRatingRules.Aggregate(all,true,Policy()));
        Assert.AreEqual((decimal?)69m,AngleRatingRules.Aggregate(all,false,Policy()));
        Assert.AreEqual((decimal?)60m,AngleRatingRules.Aggregate(new[]{Individual(1,AngleRole.CameoAppearance,null,60m)},false,Policy()));
        Assert.IsNull(AngleRatingRules.Aggregate(new[]{Individual(1,AngleRole.CameoAppearance,null,60m)},true,Policy()));
    }
    [TestMethod]
    public void EqualPartAggregationAndDurationCeilingApplyOnlyOverall()
    {
        var perfect=Worker() with {RegionalPopularity=100m,Momentum=55m};
        var cameo=Participant(AngleRole.NonSpeakingAppearance,w:perfect);
        var result=Run(Input(Part(1m,cameo),Part(2m,Participant(AngleRole.NonSpeakingAppearance,2,w:perfect with {UID=2,RegionalPopularity=82m})),
            Part(5m,Participant(AngleRole.SubjectOfVideo,3,w:perfect with {UID=3,RegionalPopularity=74m})) with {Type=AngleType.Video}));
        Assert.AreEqual(100m,result.Parts[0].Rating);
        Assert.AreEqual(256m/3m,result.PreliminaryRating);
        Assert.AreEqual(90m,result.DurationCeiling);
        Assert.AreEqual(256m/3m,result.FinalRating);
        for(int i=1;i<=18;i++)Assert.AreEqual(Math.Min(100m,50m+5m*i),AngleRatingRules.DurationCeiling(i,_=>throw new InvalidOperationException()));
        Assert.AreEqual(55m,Run(Input(Part(1m,cameo))).FinalRating);
        Assert.AreEqual(100m,Run(Input(Part(10m,Participant(AngleRole.SubjectOfVideo,w:perfect)) with {Type=AngleType.Video})).FinalRating);
    }
    [TestMethod]
    public void DialogueAndTapedVariationAndRoleDurationAreIndependent()
    {
        var p=Participant(AngleRole.CuttingAPromo);
        Assert.AreEqual(2m,AngleParticipantRules.VariationLimit(p,AngleDialogue.Unscripted,AngleStatus.Live,Policy()));
        Assert.AreEqual(1.5m,AngleParticipantRules.VariationLimit(p,AngleDialogue.Scripted,AngleStatus.Live,Policy()));
        Assert.AreEqual(1m,AngleParticipantRules.VariationLimit(p,AngleDialogue.Unscripted,AngleStatus.PreTaped,Policy()));
        Assert.AreEqual(.75m,AngleParticipantRules.VariationLimit(p,AngleDialogue.Scripted,AngleStatus.PreTaped,Policy()));
        Assert.AreEqual(-.25m,AngleParticipantRules.LanguageModifier(AngleLanguage.Basic));
        Assert.AreEqual(.05m,AngleParticipantRules.UnscriptedModifier(80m));
        Assert.AreEqual(.06m,AngleParticipantRules.StarQualityBonus(90m));
        Assert.AreEqual(.75m,AngleParticipantRules.RoleDurationPenalty(AngleRole.CameoAppearance,8m));
        Assert.AreEqual(.50m,AngleParticipantRules.RoleDurationPenalty(AngleRole.NonSpeakingAppearance,11m));
        Assert.AreEqual(0m,AngleParticipantRules.RoleDurationPenalty(AngleRole.SubjectOfVideo,11m));
        var silent=Participant(AngleRole.DramaticActing,w:Worker() with {Microphone=0m},speaks:false) with {Language=AngleLanguage.CannotSpeak};
        Assert.AreEqual((decimal?)44m,AngleParticipantRules.Evaluate(silent,Part(3m,silent),AngleDialogue.Unscripted,Policy(),0m).Performance);
    }
    [TestMethod]
    public void ProductAndSharedMatchCrowdWeightsAreCorrect()
    {
        Assert.AreEqual(.50m,AngleRatingRules.ProductEntertainment(new Dictionary<MatchProductFeature,int>()));
        Assert.AreEqual(.50m,AngleRatingRules.ProductEntertainment(new Dictionary<MatchProductFeature,int>{{MatchProductFeature.Comedy,5},{MatchProductFeature.Pure,5},{MatchProductFeature.Mainstream,4}}));
        Assert.AreEqual(65m,AngleRatingRules.ProductWeighted(null,65m,.70m));
        Assert.AreEqual(72m,AngleRatingRules.PrincipalWeighted(new[]{80m,60m},true));
        Assert.AreEqual(76m,AngleRatingRules.PrincipalWeighted(new[]{80m,60m},false));
        Assert.AreEqual(.80m,MatchRatingRules.HighestWeight(2,true));
        Assert.AreEqual(.20m,MatchRatingRules.HighestWeight(8,true));
        Assert.AreEqual(1m/9m,MatchRatingRules.HighestWeight(9,true));
        Assert.AreEqual(80m,MatchRatingRules.BattleRoyalCrowd(new[]{new RatedParticipant(1,100m,100m,60m),new RatedParticipant(2,50m,50m,60m)}));
    }
    [TestMethod]
    public void ContentHeatAndSurpriseAdditionalBenefits()
    {
        Assert.AreEqual(-.15m,AngleRatingRules.SkillContentModifier(AngleContent.Serious,20m));
        Assert.AreEqual(.10m,AngleRatingRules.SkillContentModifier(AngleContent.Comedy,100m));
        Assert.AreEqual(.075m,AngleRatingRules.SkillContentModifier(AngleContent.CharacterDevelopment,100m));
        Assert.AreEqual(12m,AngleRatingRules.HeatMovement(AngleContent.Hype,82m,80m,0,Policy()));
        Assert.AreEqual(15m,AngleRatingRules.HeatMovement(AngleContent.Surprise,82m,80m,1,Policy()));
        Assert.AreEqual(12.75m,AngleRatingRules.HeatMovement(AngleContent.Surprise,82m,80m,2,Policy()));
        Assert.AreEqual(6m,AngleRatingRules.HeatMovement(AngleContent.Surprise,82m,80m,5,Policy()));
        Assert.AreEqual(-3m,AngleRatingRules.HeatMovement(AngleContent.Surprise,35m,50m,5,Policy()));
        Assert.AreEqual(-12m,AngleRatingRules.HeatMovement(AngleContent.Comedy,82m,80m,0,Policy() with {SuccessfulComedy=(_,_)=>false}));
        var p=Part(2m,Participant(AngleRole.CuttingAPromo));
        Assert.AreEqual(.10m,AngleRatingRules.StartingHeatModifier(p,100m,true));
        Assert.AreEqual(.05m,AngleRatingRules.StartingHeatModifier(p with {Location=AngleLocation.Backstage},100m,true));
        Assert.AreEqual(0m,AngleRatingRules.StartingHeatModifier(p with {Status=AngleStatus.PreTaped},100m,true));
        Assert.AreEqual(50m,Run(Input(p) with {CrowdManagement=false,CrowdHeat=90m}).EndingHeat);
        Assert.AreEqual(-.10m,AngleRatingRules.ContentModifier(p with {Content=AngleContent.StorylineDevelopment},false,Policy()));
    }
    [TestMethod]
    public void StaffAndManagerChemistryUseSharedMechanics()
    {
        var worker=Participant(AngleRole.CuttingAPromo);
        var manager=Participant(AngleRole.Interviewer,2);
        var part=Part(10m,worker,manager) with {ManagerLinks=new[]{new AngleManagerLink(2,1)}};
        var key=ChemistryKey.Create(2,1,MatchChemistryType.Managing);
        var input=Input(part) with {Producer=new ProducerStats(90,95m,95m,95m,0m),IsBroadcast=true,
            Commentators=new[]{new CommentatorSkills(3,100m,100m)},EstablishedChemistry=new Dictionary<ChemistryKey,MatchChemistryLevel>{{key,MatchChemistryLevel.Great}}};
        var result=Run(input);
        Assert.AreEqual((decimal?)77m,result.Parts[0].Individuals.Single(x=>x.WorkerUID==1).Performance);
        Assert.AreEqual((decimal?)78m,result.Parts[0].Individuals.Single(x=>x.WorkerUID==2).Performance);
        Assert.AreEqual(.075m,result.OverallModifiers.Single(m=>m.Name=="Producer").Fraction);
        Assert.AreEqual(result.Commentary.Modifier*.50m,result.OverallModifiers.Single(m=>m.Name=="Commentary").Fraction);
        Assert.AreEqual(10m,result.Producer.AssignedMinutes);
        Assert.AreEqual(0m,Run(input with {IsBroadcast=false}).OverallModifiers.Single(m=>m.Name=="Commentary").Fraction);
    }
    [TestMethod]
    public void ValidityHistoryOutputAndVisibleRatingProjection()
    {
        var part=Part(2m,Participant(AngleRole.CuttingAPromo),Participant(AngleRole.OffScreen,2));
        var input=Input(part) with {CustomOutput="Exact custom text.",Importance=AngleImportance.Unimportant};
        var result=Run(input);
        Assert.IsFalse(result.PreserveHistory);
        Assert.AreEqual("Exact custom text.",result.Output);
        Assert.IsNull(result.IndividualHistoryRatings[2]);
        Assert.IsFalse(result.Progression.Single(p=>p.WorkerUID==2).AppearancePaymentReview);
        Assert.AreEqual(result.IndividualHistoryRatings[1],Run(Input(Part(2m,Participant(AngleRole.CuttingAPromo)))).IndividualHistoryRatings[1]);
        CollectionAssert.AreEquivalent(new[]{"CrowdHeatAtEnd","SegmentRating","Output","Feedback"},typeof(AngleResultsView).GetProperties().Select(p=>p.Name).ToArray());
        Assert.IsTrue(Run(Input(part)).Output.Contains("cut a promo"));
        Assert.ThrowsExactly<InvalidOperationException>(()=>Run(Input(Part(2m,Participant(AngleRole.OffScreen)))));
        Assert.ThrowsExactly<InvalidOperationException>(()=>Run(Input(Part(2m,Participant(AngleRole.BackgroundPlayer)))));
        Assert.ThrowsExactly<InvalidOperationException>(()=>Run(Input(Part(2m,Participant(AngleRole.MakingTheSave)))));
        Assert.ThrowsExactly<InvalidOperationException>(()=>Run(Input(Part(2m,Participant(AngleRole.SubjectOfVideo)))));
        Assert.ThrowsExactly<InvalidOperationException>(()=>AngleRatingRules.Evaluate(input,Policy(),new HashSet<int>{1}));
        Assert.AreEqual("Legendary",MatchRatingRules.Description(100));
    }
    [TestMethod]
    public void NewCustomAngleOutputHasInclusiveLengthLimit()
    {
        var text=new string('a',5000);
        var input=Input(Part(2m,Participant(AngleRole.CuttingAPromo)));
        Assert.AreEqual(text,Run(input with {CustomOutput=text}).Output);
        Assert.ThrowsExactly<ArgumentException>(()=>Run(input with {CustomOutput=text+"!"}));
    }
}
