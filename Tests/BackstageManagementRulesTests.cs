using Microsoft.VisualStudio.TestTools.UnitTesting;
using PWR.Booking;
using PWR.Gameplay.Backstage;
using PWR.Gameplay.ChildCompanies;
using PWR.Gameplay.CompanySizes;
using PWR.Gameplay.Ratings;
using PWR.Gameplay.Workers;

namespace PWR.Tests;

[TestClass]
public sealed class BackstageManagementRulesTests
{
    private static readonly DateOnly Date=new(2026,12,14);
    private static BackstagePolicies Policies(params BackstagePolicy[] policies)=>new(1,policies.ToHashSet());
    private static BackstageWorker Worker(int id,PrimaryPersonality? p=null,decimal morale=55m,
        BackstagePerception? perception=BackstagePerception.WellKnown,bool roster=true,bool attends=true)=>
        new(id,"Worker "+id,roster,attends,p,morale,perception);
    private static AtmosphereInput Input(params BackstageWorker[] workers)=>new(1,Date,BackstageView.EntireRoster,null,
        workers,Array.Empty<BackstageRelationship>(),BackstageFactorRules.Empty(1),Policies());
    private static IReadOnlySet<string> NoUnapprovedStacking(IReadOnlyList<OtherFactor> _)=>throw new InvalidOperationException("Repeat policy pending.");
    private static AtmosphereResult Run(AtmosphereInput input)=>BackstageManagementRules.Evaluate(input,NoUnapprovedStacking);
    private static ScheduledShow Show(int id,DateOnly date)=>AdvanceBookingRules.CreateOccurrence(id,1,1,date,1) with {Status=ScheduledShowStatus.Completed};
    private static ShowRatingResult Rating(int id,int rating)=>new(id,1,1,new[]{1},rating,null,null,new(.5m,.5m),
        rating,100m,Array.Empty<ProductAimRequirement>(),0,Array.Empty<RatingModifier>(),rating,rating,Array.Empty<string>());

    [TestMethod]
    public void NeutralClassificationAndFinalClampAreIndependentOfMorale()
    {
        var neutral=Run(Input(Worker(1,morale:0m),Worker(2,morale:100m)));
        Assert.AreEqual(55m,neutral.Rating);Assert.AreEqual(AtmosphereClassification.Average,neutral.Classification);
        Assert.AreEqual("Average",neutral.Presentation.LockerRoomMorale);
        Assert.AreEqual(0,neutral.Presentation.NotablePersonalities.Count);
        var positive=Run(Input(Enumerable.Range(1,30).Select(i=>Worker(i,PrimaryPersonality.PeoplePerson,perception:BackstagePerception.MajorStar)).ToArray()));
        Assert.AreEqual(135m,positive.PersonalityTotal);Assert.AreEqual(100m,positive.Rating);
        Assert.AreEqual(0m,Run(Input(Enumerable.Range(1,30).Select(i=>Worker(i,PrimaryPersonality.Bully,perception:BackstagePerception.MajorStar)).ToArray())).Rating);
    }

    [TestMethod]
    public void AllTwentyNinePersonalitiesMatchApprovedMoraleRanges()
    {
        var expected=new Dictionary<PrimaryPersonality,decimal[]>
        {
            {PrimaryPersonality.Professional,new decimal[]{1,1,1,1,1}},
            {PrimaryPersonality.Quiet,new decimal[]{0,0,0,0,0}},
            {PrimaryPersonality.Stalwart,new decimal[]{1,1,1,1,1}},
            {PrimaryPersonality.Relaxed,new decimal[]{0,0,1,1,1}},
            {PrimaryPersonality.Lively,new decimal[]{3,3,3,3,3}},
            {PrimaryPersonality.PartyAnimal,new decimal[]{3,3,3,3,3}},
            {PrimaryPersonality.PeoplePerson,new decimal[]{3,3,3,3,3}},
            {PrimaryPersonality.Irrepressible,new decimal[]{3,3,3,3,3}},
            {PrimaryPersonality.FreeSpirit,new decimal[]{1,1,1,1,1}},
            {PrimaryPersonality.Driven,new decimal[]{0,0,0,0,0}},
            {PrimaryPersonality.Intense,new decimal[]{-3,-1,0,1,3}},
            {PrimaryPersonality.Loner,new decimal[]{-1,-1,-1,-1,-1}},
            {PrimaryPersonality.Prickly,new decimal[]{-3,-3,0,1,1}},
            {PrimaryPersonality.Selfish,new decimal[]{-1,-1,-1,-1,-1}},
            {PrimaryPersonality.Insecure,new decimal[]{-1,-1,1,1,1}},
            {PrimaryPersonality.Needy,new decimal[]{-3,-1,-1,0,0}},
            {PrimaryPersonality.Troublemaker,new decimal[]{-3,-3,-3,-3,-3}},
            {PrimaryPersonality.Agitator,new decimal[]{-3,-3,-1,-1,-1}},
            {PrimaryPersonality.Unpredictable,new decimal[]{0,0,0,0,0}},
            {PrimaryPersonality.Grifter,new decimal[]{-3,-1,0,0,0}},
            {PrimaryPersonality.Bully,new decimal[]{-3,-3,-3,-3,-3}},
            {PrimaryPersonality.Wild,new decimal[]{-1,-1,-1,-1,-1}},
            {PrimaryPersonality.Scumbag,new decimal[]{-3,-3,-3,-3,-3}},
            {PrimaryPersonality.Nurturing,new decimal[]{3,3,3,3,3}},
            {PrimaryPersonality.Mediator,new decimal[]{1,1,1,1,1}},
            {PrimaryPersonality.Arrogant,new decimal[]{-1,-1,-1,-1,-1}},
            {PrimaryPersonality.Manipulative,new decimal[]{-3,-1,0,0,0}},
            {PrimaryPersonality.Resentful,new decimal[]{-3,-3,-1,0,0}},
            {PrimaryPersonality.Pessimistic,new decimal[]{-1,-1,-1,-1,-1}}
        };
        Assert.AreEqual(29,Enum.GetValues<PrimaryPersonality>().Length);
        foreach(var p in Enum.GetValues<PrimaryPersonality>())
            CollectionAssert.AreEqual(expected[p],new decimal[]{10,30,50,70,90}.Select(m=>
                BackstageInfluenceRules.PersonalityBase(p,m,BackstagePerception.Star)).ToArray(),p.ToString());
        foreach(var perception in Enum.GetValues<BackstagePerception>())
        {
            Assert.AreEqual(perception is BackstagePerception.Star or BackstagePerception.MajorStar?1m:-1m,
                BackstageInfluenceRules.PersonalityBase(PrimaryPersonality.Insecure,100m,perception));
            var good=BackstageInfluenceRules.Personality(Worker(1,PrimaryPersonality.PeoplePerson,perception:perception));
            var bad=BackstageInfluenceRules.Personality(Worker(2,PrimaryPersonality.Bully,perception:perception));
            Assert.AreEqual(3m*BackstageInfluenceRules.PerceptionMultiplier(perception),good.Weighted);
            Assert.AreEqual(-good.Weighted,bad.Weighted);
            Assert.IsTrue(good.Notice!.Description.Contains("strongly positive"));
            Assert.IsFalse(good.Notice.Description.Contains("People Person"));
        }
        Assert.AreEqual(0m,BackstageInfluenceRules.PersonalityBase(null,100m,null));
        Assert.AreEqual(3m,BackstageInfluenceRules.Personality(Worker(1,PrimaryPersonality.PeoplePerson,perception:null)).Weighted);
    }

    [TestMethod]
    public void ViewsRecalculateFromActualAttendanceAndCurrentMorale()
    {
        var a=Worker(1,PrimaryPersonality.Intense,85m,BackstagePerception.MajorStar);
        var b=Worker(2,PrimaryPersonality.Bully,attends:false);
        var c=Worker(3,PrimaryPersonality.Professional,roster:false);
        var input=Input(a,b,c) with {Relationships=new[]{new BackstageRelationship(1,2,0,8,0,0,false)}};
        var roster=Run(input);Assert.AreEqual(53.5m,roster.Rating);
        var actual=Run(input with {View=BackstageView.TonightsAttendees,ScheduleUID=10});
        Assert.AreEqual(60.5m,actual.Rating);Assert.AreEqual(0,actual.Relationships.Count);
        Assert.AreEqual(53.5m,Run(input).Rating);
        Assert.AreEqual(44.5m,Run(input with {Workers=new[]{a with {CompanyMorale=15m},b,c}}).Rating);
    }

    [TestMethod]
    public void RelationshipCodesCoexistDeduplicateAndCapOnlyCombinedSum()
    {
        var table=new Dictionary<RelationshipCategory,decimal[]>
        {
            {RelationshipCategory.Family,new decimal[]{0,1,1,1,.5m,1,.5m,.5m,1,1,.5m,.5m}},
            {RelationshipCategory.Personal,new decimal[]{0,.5m,1,2,3,3,-1,-2,-3,-4}},
            {RelationshipCategory.Professional,new decimal[]{0,.5m,1,2,3,1,0,-1,-2,-4}},
            {RelationshipCategory.Romantic,new decimal[]{0,2,2,1,-1,-1,-2}},
            {RelationshipCategory.MentorProtege,new decimal[]{0,2}}
        };
        foreach(var (kind,values) in table)
            CollectionAssert.AreEqual(values,Enumerable.Range(0,values.Length).Select(i=>BackstageInfluenceRules.RelationshipPoints(kind,i)).ToArray());
        var pair=new BackstageRelationship(1,2,0,6,5,0,false);
        var result=Run(Input(Worker(1),Worker(2)) with {Relationships=new[]{pair,pair with {Worker1=2,Worker2=1}}});
        Assert.AreEqual(0m,result.RelationshipTotal);Assert.AreEqual(2,result.Presentation.NotableRelationships.Count);
        var people=Enumerable.Range(1,12).Select(i=>Worker(i)).ToArray();
        var positive=Enumerable.Range(2,11).Select(i=>new BackstageRelationship(1,i,1,4,4,1,true)).ToArray();
        Assert.AreEqual(25m,Run(Input(people) with {Relationships=positive}).RelationshipTotal);
        var negative=positive.Select(p=>p with {Family=0,Personal=9,Professional=9,Romantic=6,MentorProtege=false}).ToArray();
        Assert.AreEqual(-25m,Run(Input(people) with {Relationships=negative}).RelationshipTotal);
        Assert.AreEqual(0,Run(Input(Worker(1),Worker(2)) with {Relationships=new[]{pair with {Personal=0,Professional=6}}}).Relationships.Count);
    }

    [TestMethod]
    public void AllPoliciesAreIndependentExceptExplicitConflictAndDraftDoesNotMutate()
    {
        Assert.AreEqual(17,BackstagePolicyRules.Definitions.Count);
        Assert.AreEqual(17,BackstagePolicyRules.Definitions.Select(d=>d.Field).Distinct().Count());
        var restrictions=BackstagePolicyRules.Definitions.Where(d=>d.Incident.HasValue).Select(d=>d.Policy).ToArray();
        var benefits=BackstagePolicyRules.Definitions.Where(d=>d.Atmosphere>0m).Select(d=>d.Policy).ToArray();
        Assert.AreEqual(7,restrictions.Length);Assert.AreEqual(9,benefits.Length);
        Assert.AreEqual(-6m,BackstagePolicyRules.Atmosphere(Policies(restrictions)));
        Assert.AreEqual(15m,BackstagePolicyRules.Atmosphere(Policies(benefits)));
        var current=Policies(restrictions.Concat(benefits).ToArray());
        Assert.AreEqual(9m,BackstagePolicyRules.Atmosphere(current));
        Assert.AreEqual(1,Run(Input() with {Policies=current}).Presentation.NotableOtherFactors.Count);
        foreach(var d in BackstagePolicyRules.Definitions.Where(d=>d.Incident.HasValue))
            Assert.AreEqual(d.IncidentModifier,BackstagePolicyRules.IncidentModifier(current,d.Incident!.Value));
        Assert.AreEqual(0m,BackstagePolicyRules.IncidentModifier(current,PolicyIncidentCategory.Other));
        var draft=BackstagePolicyRules.Draft(current,BackstagePolicy.DirtyDoctor,true);
        Assert.IsTrue(current.Enabled.Contains(BackstagePolicy.NoDrugs));Assert.IsFalse(draft.Enabled.Contains(BackstagePolicy.NoDrugs));
        Assert.AreEqual(0m,BackstagePolicyRules.Atmosphere(Policies(BackstagePolicy.DirtyDoctor)));
        Assert.IsTrue(BackstagePolicyRules.Save(current,draft).Changed);
        Assert.IsFalse(BackstagePolicyRules.Save(draft,draft).Changed);
        Assert.IsTrue(BackstagePolicyRules.Draft(draft,BackstagePolicy.NoDrugs,true).Enabled.Contains(BackstagePolicy.NoDrugs));
        Assert.IsFalse(BackstagePolicyRules.Draft(draft,BackstagePolicy.NoDrugs,true).Enabled.Contains(BackstagePolicy.DirtyDoctor));
        Assert.ThrowsExactly<InvalidOperationException>(()=>BackstagePolicyRules.Atmosphere(Policies(BackstagePolicy.DirtyDoctor,BackstagePolicy.NoDrugs)));
    }

    [TestMethod]
    public void ActivitiesIncidentsManagementAndDisciplineUseExactTerms()
    {
        CollectionAssert.AreEqual(new[]{new FactorTerms(1,7),new FactorTerms(2,14),new FactorTerms(3,14),new FactorTerms(3,14),new FactorTerms(5,30)},
            Enum.GetValues<BackstageActivity>().Select(BackstageFactorRules.ActivityTerms).ToArray());
        CollectionAssert.AreEqual(new[]{new FactorTerms(1,7),new FactorTerms(3,14),new FactorTerms(5,30),new FactorTerms(-1,7),new FactorTerms(-3,14),new FactorTerms(-5,30)},
            Enum.GetValues<BackstageIncidentSeverity>().Select(BackstageFactorRules.IncidentTerms).ToArray());
        CollectionAssert.AreEqual(new[]{new FactorTerms(1,7),new FactorTerms(2,14),new FactorTerms(3,14),new FactorTerms(5,30),new FactorTerms(-5,null),new FactorTerms(-5,30),new FactorTerms(-5,30)},
            Enum.GetValues<BackstageManagementDecision>().Select(BackstageFactorRules.ManagementTerms).ToArray());
        CollectionAssert.AreEqual(new[]{new FactorTerms(3,14),new FactorTerms(1,7),new FactorTerms(0,0),new FactorTerms(-1,7),new FactorTerms(-3,14)},
            Enum.GetValues<CollectiveDisciplineReaction>().Select(BackstageFactorRules.DisciplineTerms).ToArray());
    }

    [TestMethod]
    public void TemporaryAndOngoingEffectsSurviveRecalculationAndNeverReplay()
    {
        var state=BackstageFactorRules.RecordActivity(BackstageFactorRules.Empty(1),"activity:1",Date,BackstageActivity.WorkerFood,"Food provided.").State;
        Assert.IsFalse(BackstageFactorRules.RecordManagement(state,"activity:1",Date,BackstageManagementDecision.ComplimentaryMeal,"Same food.").Applied);
        Assert.AreEqual(1m,Run(Input() with {Factors=state,Date=Date.AddDays(6)}).OtherFactorTotal);
        Assert.AreEqual(0m,Run(Input() with {Factors=state,Date=Date.AddDays(7)}).OtherFactorTotal);
        Assert.IsFalse(BackstageFactorRules.RecordActivity(state,"activity:1",Date.AddDays(8),BackstageActivity.WorkerFood,"Old event.").Applied);
        state=BackstageFactorRules.RecordManagement(state,"finance:1",Date,BackstageManagementDecision.UnpaidWages,"Unpaid wages.").State;
        Assert.AreEqual(-5m,Run(Input() with {Factors=state,Date=Date.AddYears(1)}).OtherFactorTotal);
        state=BackstageFactorRules.ResolveOngoing(state,"finance:1",Date.AddDays(20)).State;
        Assert.AreEqual(0m,Run(Input() with {Factors=state,Date=Date.AddDays(20)}).OtherFactorTotal);
        Assert.IsFalse(BackstageFactorRules.RecordManagement(state,"finance:1",Date,BackstageManagementDecision.UnpaidWages,"Old issue.").Applied);
        Assert.IsFalse(BackstageFactorRules.RecordIncident(state,"incident:1",Date,null,"No collective severity.").Applied);
        state=BackstageFactorRules.RecordDiscipline(state,"discipline:1",Date,CollectiveDisciplineReaction.StrongDisapproval,"Disapproval.").State;
        Assert.AreEqual(-3m,Run(Input() with {Factors=state,Date=Date.AddDays(10)}).OtherFactorTotal);
    }

    [TestMethod]
    public void LatestEligibleShowReplacesPreviousEvenWhenNeutral()
    {
        var state=BackstageFactorRules.RecordShow(BackstageFactorRules.Empty(1),Show(1,Date),SupplementaryShowKind.Event,Rating(1,94),72,"Summersonic").State;
        Assert.AreEqual(3m,Run(Input() with {Factors=state}).OtherFactorTotal);
        Assert.IsFalse(BackstageFactorRules.RecordShow(state,Show(2,Date.AddDays(1)),SupplementaryShowKind.WeeklyTelevision,Rating(2,0),100,"TV").Applied);
        Assert.IsFalse(BackstageFactorRules.RecordShow(state,Show(2,Date.AddDays(1)),SupplementaryShowKind.HouseShow,Rating(2,0),100,"House").Applied);
        state=BackstageFactorRules.RecordShow(state,Show(2,Date.AddDays(1)),SupplementaryShowKind.TVSpecial,Rating(2,80),75,"Neutral").State;
        Assert.AreEqual(0m,Run(Input() with {Factors=state,Date=Date.AddDays(1)}).OtherFactorTotal);
        Assert.IsFalse(BackstageFactorRules.RecordShow(state,Show(1,Date),SupplementaryShowKind.Event,Rating(1,94),72,"Summersonic").Applied);
        foreach(var (gap,points,days) in new[]{(-41,-5,30),(-40,-3,14),(-21,-3,14),(-20,-1,7),(-11,-1,7),(-10,0,0),(10,0,0),(11,1,7),(20,1,7),(21,3,14),(40,3,14),(41,5,30)})
            Assert.AreEqual(new FactorTerms(points,days),BackstageFactorRules.ShowTerms(50+gap,50));
    }

    [TestMethod]
    public void ConfirmedSizeChangesAndRepeatedFactorPolicyAreExplicit()
    {
        var current=new CompanySizeState(1,CompanySize.National,0,SizeTransitionStatus.None,null);
        var unchanged=new CompanySizeChange(current,CompanySize.National,CompanySize.Continental,false,new(0,0,0,0),null,null,null);
        Assert.IsFalse(BackstageFactorRules.RecordSizeChange(BackstageFactorRules.Empty(1),"size:1",Date,unchanged,"DNA").Applied);
        var confirmed=unchanged with {Changed=true,State=current with {CurrentSize=CompanySize.Continental,TransitionStatus=SizeTransitionStatus.WarmingUp,TransitionEndDate=Date.AddDays(90)}};
        var state=BackstageFactorRules.RecordSizeChange(BackstageFactorRules.Empty(1),"size:1",Date,confirmed,"DNA").State;
        Assert.AreEqual(5m,Run(Input() with {Factors=state}).OtherFactorTotal);
        Assert.AreEqual(0m,Run(Input() with {Factors=state,Date=Date.AddDays(30)}).OtherFactorTotal);
        var decline=confirmed with {PreviousSize=CompanySize.Continental,State=current with {TransitionStatus=SizeTransitionStatus.CoolingDown,TransitionEndDate=Date.AddDays(90)}};
        state=BackstageFactorRules.RecordSizeChange(state,"size:2",Date.AddDays(1),decline,"DNA").State;
        var input=Input() with {Factors=state,Date=Date.AddDays(1)};
        Assert.ThrowsExactly<InvalidOperationException>(()=>Run(input));
        // Explicit test fixture only, not a production stacking rule.
        Assert.AreEqual(-5m,BackstageManagementRules.Evaluate(input,rows=>new HashSet<string>{"size:2"}).OtherFactorTotal);
    }

    [TestMethod]
    public void AllAtmosphereBandsUseApprovedRelativeIncidentModifiers()
    {
        decimal[] positives={-.90m,-.75m,-.50m,-.25m,-.10m,0m,.25m,.50m,.75m,1m};
        decimal[] negatives={1m,.75m,.50m,.25m,.10m,0m,-.25m,-.50m,-.75m,-.90m};
        for(int i=0;i<10;i++)
        {
            var classification=BackstageManagementRules.Classify(i*10+5);
            Assert.AreEqual((AtmosphereClassification)i,classification);
            Assert.AreEqual(new AtmosphereIncidentModifiers(positives[i],negatives[i]),BackstageManagementRules.IncidentModifiers(classification));
        }
        Assert.AreEqual(.07m,BackstageManagementRules.AdjustIncidentProbability(.04m,AtmosphereClassification.Excellent,true));
        Assert.AreEqual(.004m,BackstageManagementRules.AdjustIncidentProbability(.04m,AtmosphereClassification.Exceptional,false));
        Assert.AreEqual(AtmosphereClassification.Toxic,BackstageManagementRules.Classify(0));
        Assert.AreEqual(AtmosphereClassification.Exceptional,BackstageManagementRules.Classify(100));
    }
}
