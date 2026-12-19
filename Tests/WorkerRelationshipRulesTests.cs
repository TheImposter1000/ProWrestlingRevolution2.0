using Microsoft.VisualStudio.TestTools.UnitTesting;
using PWR.Gameplay.Backstage;
using PWR.Gameplay.Relationships;
using PWR.Gameplay.Incidents;
using PWR.Gameplay.Morale;
using PWR.Gameplay.Attributes;

namespace PWR.Tests;

[TestClass]
public sealed class WorkerRelationshipRulesTests
{
    private static readonly DateOnly Date=new(2026,12,17);
    private static IReadOnlySet<int> Ids(params int[] ids)=>ids.ToHashSet();
    private static WorkerRelationship Row(int other,PersonalRelationship personal=PersonalRelationship.None,
        ProfessionalRelationship professional=ProfessionalRelationship.None,FamilyRelationship family=FamilyRelationship.None,
        RomanticRelationship romantic=RomanticRelationship.None,int? mentor=null)=>
        WorkerRelationshipRules.Initialize(new(1,other,family,personal,professional,romantic,MentorUID:mentor));

    [TestMethod]
    public void OriginalCodesLabelsAndPoints()
    {
        decimal[][] expected={new decimal[]{0,1,1,1,.5m,1,.5m,.5m,1,1,.5m,.5m},new decimal[]{0,.5m,1,2,3,3,-1,-2,-3,-4},
            new decimal[]{0,.5m,1,2,3,1,0,-1,-2,-4},new decimal[]{0,2,2,1,-1,-1,-2},new decimal[]{0,2}};
        string[][] labels={new[]{"None","Parent & Child","Siblings","Half Siblings","Step Siblings","Grandparent & Grandchild","Uncle/Aunt & Nephew/Niece","Cousins","Step Parent & Step Child","Adoptive Parent & Child","In Laws","Other Relative"},
            new[]{"None","Respect","Friendship","Strong Friendship","Best Friends","Loyalty","Dislike","Strong Dislike","Hatred","Bitter Rivals"},
            new[]{"None","Professional Respect","Strong Professional Respect","Trusted Colleagues","Professional Loyalty","Friendly Competition","Professional Rivalry","Professional Distrust","Professional Resentment","Refuses to Work Together"},
            new[]{"None","Married","Engaged","Dating","Divorced","Broken Up","Permanent Split"},new[]{"No","Yes"}};
        Assert.AreEqual(41,expected.Sum(x=>x.Length));
        for(int category=0;category<expected.Length;category++)
            for(int code=0;code<expected[category].Length;code++)
            {
                Assert.AreEqual(expected[category][code],BackstageInfluenceRules.RelationshipPoints((RelationshipCategory)category,code));
                Assert.AreEqual(labels[category][code],BackstageInfluenceRules.RelationshipLabel((RelationshipCategory)category,code));
            }
        Assert.AreEqual(-2m,RelationshipIntegrationRules.PairPoints(Row(2,PersonalRelationship.Hatred,family:FamilyRelationship.Siblings)));
        Assert.AreEqual(4m,RelationshipIntegrationRules.PairPoints(Row(2,PersonalRelationship.BestFriends,ProfessionalRelationship.ProfessionalRivalry,FamilyRelationship.Siblings)));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(()=>BackstageInfluenceRules.RelationshipLabel(RelationshipCategory.Family,12));
    }

    [TestMethod]
    public void CanonicalRowsDirectionAndIndependentCategories()
    {
        var rows=WorkerRelationshipRules.InitializeRows(new[]{
            new RelationshipSeed(2,1,FamilyRelationship.ParentChild,FamilyRoleWorkerUID:2),
            new RelationshipSeed(1,2,Personal:PersonalRelationship.Friendship,MentorUID:2),
            new RelationshipSeed(2,1,Personal:PersonalRelationship.Friendship,MentorUID:2)
        },Ids(1,2));
        var r=rows.Single();
        Assert.AreEqual(new WorkerPair(1,2),r.Pair);
        Assert.AreEqual(2,r.FamilyRoleWorkerUID!.Value);
        Assert.AreEqual(2,r.MentorUID!.Value);
        Assert.AreEqual(4m,RelationshipIntegrationRules.PairPoints(r));
        Assert.ThrowsExactly<InvalidOperationException>(()=>WorkerRelationshipRules.InitializeRows(new[]{
            new RelationshipSeed(1,2,Personal:PersonalRelationship.Friendship),
            new RelationshipSeed(2,1,Personal:PersonalRelationship.Hatred)},Ids(1,2)));
        Assert.ThrowsExactly<InvalidOperationException>(()=>WorkerRelationshipRules.InitializeRows(new[]{
            new RelationshipSeed(1,2,MentorUID:1),new RelationshipSeed(2,1,MentorUID:2)},Ids(1,2)));
        Assert.ThrowsExactly<ArgumentException>(()=>WorkerRelationshipRules.Neutral(1,1));
        Assert.ThrowsExactly<ArgumentException>(()=>WorkerRelationshipRules.InitializeRows(new[]{new RelationshipSeed(1,3)},Ids(1,2)));
        Assert.IsFalse(WorkerRelationshipRules.HasState(WorkerRelationshipRules.Neutral(1,2)));
        Assert.AreEqual(0,WorkerRelationshipRules.InitializeRows(new[]{new RelationshipSeed(1,2)},Ids(1,2)).Count);
    }

    [TestMethod]
    public void ExactAllProgressionBandsAndInitialValues()
    {
        int[] personalStart={0,20,40,63,90,90,-20,-40,-63,-90};
        int[] professionalStart={0,20,40,63,90,40,0,-25,-55,-85};
        foreach(var c in Enum.GetValues<PersonalRelationship>())Assert.AreEqual(personalStart[(int)c],WorkerRelationshipRules.Starting(c));
        foreach(var c in Enum.GetValues<ProfessionalRelationship>())Assert.AreEqual(professionalStart[(int)c],WorkerRelationshipRules.Starting(c));
        for(int i=-100;i<=100;i++)
        {
            int personal=i<=-76?9:i<=-51?8:i<=-31?7:i<=-11?6:i<=10?0:i<=30?1:i<=50?2:i<=75?3:4;
            int professional=i<=-71?9:i<=-41?8:i<=-11?7:i<=10?0:i<=30?1:i<=50?2:i<=75?3:4;
            Assert.AreEqual((PersonalRelationship)personal,WorkerRelationshipRules.PersonalBand(i));
            Assert.AreEqual((ProfessionalRelationship)professional,WorkerRelationshipRules.ProfessionalBand(i));
        }
        Assert.AreEqual(PersonalRelationship.Loyalty,WorkerRelationshipRules.PersonalBand(76,true));
        Assert.AreEqual(ProfessionalRelationship.FriendlyCompetition,WorkerRelationshipRules.ProfessionalBand(31,true));
        Assert.AreEqual(ProfessionalRelationship.ProfessionalRivalry,WorkerRelationshipRules.ProfessionalBand(-10,rivalry:true));
        Assert.AreEqual(ProfessionalRelationship.ProfessionalDistrust,WorkerRelationshipRules.ProfessionalBand(-11,rivalry:true));
        foreach(var significance in Enum.GetValues<IncidentSignificance>())
            Assert.AreEqual((int)WorkerMoraleRules.Magnitude(significance),WorkerRelationshipRules.Significance(significance));
    }

    [TestMethod]
    public void OrdinaryProgressExactCountersPreviewDuplicateAndClamp()
    {
        var s=WorkerRelationshipRules.Begin(Row(2,family:FamilyRelationship.Siblings));
        var a=WorkerRelationshipRules.Progress(s,"a",RelationshipCategory.Personal,IncidentSignificance.Significant,RelationshipDirection.Positive,true);
        Assert.AreEqual(10,a.State.Relationship.PersonalProgress);
        Assert.AreEqual(PersonalRelationship.None,a.State.Relationship.Personal);
        Assert.IsTrue(WorkerRelationshipRules.HasState(a.State.Relationship));
        var b=WorkerRelationshipRules.Progress(a.State,"b",RelationshipCategory.Personal,IncidentSignificance.Minor,RelationshipDirection.Positive,true);
        Assert.AreEqual(12,b.State.Relationship.PersonalProgress);
        Assert.AreEqual(PersonalRelationship.Respect,b.State.Relationship.Personal);
        Assert.AreEqual(0,b.State.Relationship.ProfessionalProgress);
        var duplicate=WorkerRelationshipRules.Progress(b.State,"a",RelationshipCategory.Personal,IncidentSignificance.Phenomenal,RelationshipDirection.Negative,true);
        Assert.IsFalse(duplicate.Applied);
        Assert.AreEqual(10,duplicate.Outcome!.After.PersonalProgress);
        Assert.AreEqual(b.State,duplicate.State);
        Assert.IsFalse(WorkerRelationshipRules.Progress(b.State,"preview",RelationshipCategory.Personal,IncidentSignificance.Major,RelationshipDirection.Negative,false).Applied);
        var max=WorkerRelationshipRules.Progress(WorkerRelationshipRules.Begin(Row(2,PersonalRelationship.BestFriends)),"up",RelationshipCategory.Personal,
            IncidentSignificance.Phenomenal,RelationshipDirection.Positive,true).State.Relationship;
        Assert.AreEqual(100,max.PersonalProgress);Assert.AreEqual(PersonalRelationship.BestFriends,max.Personal);
        var min=WorkerRelationshipRules.Progress(WorkerRelationshipRules.Begin(Row(2,PersonalRelationship.BitterRivals)),"down",RelationshipCategory.Personal,
            IncidentSignificance.Phenomenal,RelationshipDirection.Negative,true).State.Relationship;
        Assert.AreEqual(-100,min.PersonalProgress);
        var loyalty=WorkerRelationshipRules.Progress(WorkerRelationshipRules.Begin(Row(2,PersonalRelationship.Loyalty)),"loyal",RelationshipCategory.Personal,
            IncidentSignificance.Minor,RelationshipDirection.Negative,true).State.Relationship;
        Assert.AreEqual(PersonalRelationship.Loyalty,loyalty.Personal);
    }

    [TestMethod]
    public void ExceptionsAndExplicitProfessionalRefusal()
    {
        var s=WorkerRelationshipRules.Begin(Row(2,PersonalRelationship.Hatred,ProfessionalRelationship.ProfessionalResentment,FamilyRelationship.Siblings));
        var a=WorkerRelationshipRules.ExceptionalPersonal(s,"repair",PersonalRelationship.Dislike,true);
        Assert.AreEqual(-20,a.State.Relationship.PersonalProgress);
        var b=WorkerRelationshipRules.Progress(a.State,"repair",RelationshipCategory.Personal,IncidentSignificance.Phenomenal,RelationshipDirection.Positive,true);
        Assert.IsFalse(b.Applied);
        Assert.ThrowsExactly<InvalidOperationException>(()=>WorkerRelationshipRules.Progress(a.State,"refusal",RelationshipCategory.Professional,
            IncidentSignificance.Major,RelationshipDirection.Negative,true));
        var refusal=WorkerRelationshipRules.ExceptionalProfessional(a.State,"refusal",ProfessionalRelationship.RefusesToWorkTogether,true,true);
        Assert.IsFalse(WorkerRelationshipRules.CanWorkTogether(refusal.State.Relationship));
        Assert.AreEqual(-85,refusal.State.Relationship.ProfessionalProgress);
        var repair=WorkerRelationshipRules.ExceptionalProfessional(refusal.State,"reconcile",ProfessionalRelationship.ProfessionalDistrust,true);
        Assert.IsTrue(WorkerRelationshipRules.CanWorkTogether(repair.State.Relationship));
        Assert.AreEqual(-25,repair.State.Relationship.ProfessionalProgress);
        Assert.AreEqual(FamilyRelationship.Siblings,repair.State.Relationship.Family);
    }

    [TestMethod]
    public void RomanticChangesRequireActualMutualDevelopmentAndReset()
    {
        var s=WorkerRelationshipRules.Begin(Row(2));
        var ready=WorkerRelationshipRules.Progress(s,"progress",RelationshipCategory.Romantic,IncidentSignificance.Phenomenal,RelationshipDirection.Positive,true);
        Assert.IsTrue(WorkerRelationshipRules.RomanticProgressEligible(ready.State.Relationship,RelationshipDirection.Positive));
        Assert.AreEqual(RomanticRelationship.None,ready.State.Relationship.Romantic);
        var facts=new RomanticEligibility(18,25,true,false,true,true);
        Assert.IsFalse(WorkerRelationshipRules.CanFormRomance(ready.State.Relationship,facts with {FirstAge=17}));
        Assert.IsFalse(WorkerRelationshipRules.CanFormRomance(ready.State.Relationship,facts with {CompatibleSexuality=false}));
        Assert.IsFalse(WorkerRelationshipRules.CanFormRomance(ready.State.Relationship,facts with {ProhibitedFamily=true}));
        Assert.IsFalse(WorkerRelationshipRules.CanFormRomance(ready.State.Relationship,facts with {MutualAcceptance=false}));
        var dating=WorkerRelationshipRules.RomanticChange(ready.State,"date",RomanticRelationship.Dating,true,facts);
        Assert.AreEqual(0,dating.State.Relationship.RomanticProgress);
        var negative=WorkerRelationshipRules.Progress(dating.State,"negative",RelationshipCategory.Romantic,IncidentSignificance.Phenomenal,RelationshipDirection.Negative,true);
        Assert.IsTrue(WorkerRelationshipRules.RomanticProgressEligible(negative.State.Relationship,RelationshipDirection.Negative));
        Assert.AreEqual(RomanticRelationship.Dating,negative.State.Relationship.Romantic);
        var split=WorkerRelationshipRules.RomanticChange(negative.State,"split",RomanticRelationship.PermanentSplit,true,null);
        Assert.AreEqual(0,split.State.Relationship.RomanticProgress);
        Assert.IsFalse(WorkerRelationshipRules.CanFormRomance(split.State.Relationship,facts));
        Assert.ThrowsExactly<ArgumentException>(()=>WorkerRelationshipRules.RomanticChange(split.State,"retry",RomanticRelationship.Dating,true,facts));
    }

    [TestMethod]
    public void DirectionalMentorshipAndRelativeAdditionalMentorPenalty()
    {
        var s=WorkerRelationshipRules.Begin(Row(2));
        var facts=new MentorEligibility(40,25,80,50,90,40,true,true,true,false);
        Assert.IsFalse(WorkerRelationshipRules.CanMentor(s.Relationship,2,facts with {MentorExperience=40}));
        Assert.IsFalse(WorkerRelationshipRules.CanMentor(s.Relationship,2,facts with {SeriousHostility=true}));
        Assert.IsFalse(WorkerRelationshipRules.CanMentor(Row(2,professional:ProfessionalRelationship.RefusesToWorkTogether),2,facts));
        var mentor=WorkerRelationshipRules.EstablishMentor(s,"mentor",2,facts,true);
        Assert.AreEqual(2,mentor.State.Relationship.MentorUID!.Value);
        Assert.AreEqual(2m,RelationshipIntegrationRules.PairPoints(mentor.State.Relationship));
        Assert.AreEqual(1,WorkerRelationshipRules.MentorCount(new[]{mentor.State.Relationship},1));
        Assert.AreEqual(0,WorkerRelationshipRules.MentorCount(new[]{mentor.State.Relationship},2));
        Assert.AreEqual(.02m,WorkerRelationshipRules.AdditionalMentorProbability(.20m,1));
        Assert.AreEqual(.01m,WorkerRelationshipRules.AdditionalMentorProbability(.20m,2));
        Assert.AreEqual(.01m,WorkerRelationshipRules.AdditionalMentorProbability(.20m,3));
        var ended=WorkerRelationshipRules.EndMentor(mentor.State,"end",true);
        Assert.IsNull(ended.State.Relationship.MentorUID);
        Assert.IsTrue(WorkerRelationshipRules.CanMentor(ended.State.Relationship,2,facts));
    }

    [TestMethod]
    public void ScopedPairSumIsolationAndEmploymentInterest()
    {
        var rows=new[]{Row(2,PersonalRelationship.BestFriends,ProfessionalRelationship.TrustedColleagues),
            Row(3,PersonalRelationship.Hatred),Row(4,PersonalRelationship.Dislike),Row(5,PersonalRelationship.Dislike),
            Row(6,PersonalRelationship.Dislike),Row(7,PersonalRelationship.Friendship,ProfessionalRelationship.ProfessionalDistrust)};
        Assert.AreEqual(.10m,RelationshipIntegrationRules.EmploymentFraction(1,Ids(2,3,4,5,6,7),rows));
        Assert.AreEqual(.25m,RelationshipIntegrationRules.EmploymentFraction(1,Ids(2),rows));
        Assert.AreEqual(-.15m,RelationshipIntegrationRules.EmploymentFraction(1,Ids(3,4,5,6),rows));
        Assert.AreEqual(.46m,RelationshipIntegrationRules.EmploymentInterest(.40m,.15m,true));
        Assert.AreEqual(0m,RelationshipIntegrationRules.EmploymentInterest(.40m,.15m,false));
        Assert.AreEqual(0m,RelationshipIntegrationRules.Isolation(1,Ids(2,3,4,5,6),rows).Potential.Influence);
        Assert.AreEqual(0m,RelationshipIntegrationRules.Isolation(1,Ids(3,7),rows).Potential.Influence);
        Assert.AreEqual(-5m,RelationshipIntegrationRules.Isolation(1,Ids(3,4,7),rows).Potential.Influence);
        Assert.AreEqual(-10m,RelationshipIntegrationRules.Isolation(1,Ids(3,4,5,6,7),rows).Potential.Influence);
        var suitability=RelationshipIntegrationRules.SuitabilityInputs(1,Ids(2,3,8),rows).ToDictionary(x=>x.CoworkerUID);
        Assert.AreEqual(100m,suitability[2].PersonalScore);
        Assert.AreEqual(95m,suitability[2].ProfessionalScore);
        Assert.AreEqual(10m,suitability[3].PersonalScore);
        Assert.AreEqual(50m,suitability[8].PersonalScore);
        var included=Ids(1,2,3).ToDictionary(i=>i,i=>new BackstageWorker(i,$"Worker {i}",true,true,null,55m,null));
        Assert.AreEqual(2m,BackstageInfluenceRules.RelationshipTotal(BackstageInfluenceRules.Relationships(included,RelationshipIntegrationRules.Projection(rows))));
    }

    [TestMethod]
    public void EmploymentMoraleStrongestOpposingAndUnresolvedRows()
    {
        var neutral=RelationshipIntegrationRules.EmploymentReaction(Row(2,PersonalRelationship.Hatred,ProfessionalRelationship.ProfessionalResentment,FamilyRelationship.Siblings),RelationshipEmploymentEvent.Hiring);
        Assert.AreEqual(0m,neutral.Net);
        var mentor=Row(2,mentor:2);
        Assert.AreEqual(10m,RelationshipIntegrationRules.EmploymentReaction(mentor,RelationshipEmploymentEvent.Hiring).Net);
        Assert.AreEqual(-10m,RelationshipIntegrationRules.EmploymentReaction(mentor,RelationshipEmploymentEvent.Departure).Net);
        Assert.AreEqual(10m,MoraleSourceRules.Conditional(MoraleCircumstance.ProfessionalHireMentor).Influence);
        Assert.AreEqual(10m,MoraleSourceRules.Conditional(MoraleCircumstance.ProfessionalProtegeAccomplishment).Influence);
        var unresolved=RelationshipIntegrationRules.EmploymentReaction(Row(2,professional:ProfessionalRelationship.ProfessionalRespect),RelationshipEmploymentEvent.Departure);
        Assert.IsFalse(unresolved.Complete);
        Assert.ThrowsExactly<InvalidOperationException>(()=>{var ignored=unresolved.Net;});
        var mixed=RelationshipIntegrationRules.EmploymentReaction(Row(2,PersonalRelationship.Friendship,ProfessionalRelationship.ProfessionalResentment),RelationshipEmploymentEvent.Hiring);
        Assert.AreEqual(-5m,mixed.Net);
        var nonstandard=RelationshipIntegrationRules.EmploymentReaction(Row(2,PersonalRelationship.Friendship,ProfessionalRelationship.ProfessionalDistrust,family:FamilyRelationship.Siblings),RelationshipEmploymentEvent.Hiring);
        Assert.AreEqual(5m,nonstandard.Net);
        var eight=RelationshipIntegrationRules.EmploymentReaction(Row(2,PersonalRelationship.Dislike,family:FamilyRelationship.Siblings),RelationshipEmploymentEvent.Hiring);
        Assert.AreEqual(8m,eight.Net);
        Assert.ThrowsExactly<InvalidOperationException>(()=>RelationshipIntegrationRules.EmploymentCandidate(eight,"hire","Actual hiring",Date,true,true));
        Assert.IsNull(RelationshipIntegrationRules.EmploymentCandidate(eight,"hire","Negotiation",Date,false,true));
        Assert.IsNull(RelationshipIntegrationRules.EmploymentCandidate(neutral,"hire","Actual hiring",Date,true,true));
    }

    [TestMethod]
    public void IsolationGrievanceEscalatesAndRecoversOnce()
    {
        var ledger=WorkerMoraleRules.Initialize(new(1,1),MoraleClass.Neutral,Date,1,WorkerMoraleRules.StandardTier);
        var rows=Enumerable.Range(2,4).Select(i=>Row(i,PersonalRelationship.Dislike)).ToArray();
        MoraleChange Review(MoraleLedger state,int day,int uid,params int[] colleagues)=>RelationshipIntegrationRules.ReconcileIsolation(
            state,RelationshipIntegrationRules.Isolation(1,Ids(colleagues),rows),$"review:{day}",Date.AddDays(day),true,Ids(),()=>uid,true,
            ()=>false,d=>d,d=>d);
        ledger=Review(ledger,0,10,2,3).Ledger;
        Assert.AreEqual(-5m,ledger.Incidents.Single().InitialInfluence);
        Assert.AreEqual(30m,ledger.Incidents.Single().DurationDays);
        var unchanged=Review(ledger,1,11,2,3);
        Assert.IsFalse(unchanged.Applied);
        ledger=Review(unchanged.Ledger,2,12,2,3,4,5).Ledger;
        Assert.IsFalse(Review(ledger,1,11,2,3).Applied);
        Assert.AreEqual(10,ledger.Incidents.Single().UID);
        Assert.AreEqual(-10m,ledger.Incidents.Single().InitialInfluence);
        Assert.AreEqual(60m,ledger.Incidents.Single().DurationDays);
        ledger=Review(ledger,3,13,2).Ledger;
        Assert.AreEqual(Date.AddDays(3),ledger.Incidents.Single().ResolvedOn!.Value);
        Assert.AreEqual(-5m,WorkerMoraleRules.Influence(ledger.Incidents.Single(),Date.AddDays(33)));
        Assert.AreEqual(0m,WorkerMoraleRules.Influence(ledger.Incidents.Single(),Date.AddDays(63)));
    }

    [TestMethod]
    public void DevelopmentMoraleAndConditionalAttributeEffects()
    {
        decimal[] expected={5,10,5,10,10,2,-2,-5,-5,-10,-20,-35,2,5,5,10,-2,-5,-10,-20,-35,5,20,35,20,-2,-10,-2,-20,-35,-35,-50,5,2,2,5,10,5,-5,-10,-20};
        var developments=Enum.GetValues<RelationshipDevelopment>();
        Assert.AreEqual(expected.Length,developments.Length);
        for(int i=0;i<expected.Length;i++)
        {
            var result=RelationshipIntegrationRules.Development(developments[i]);
            Assert.AreEqual(expected[i],result.Influence);
            Assert.AreEqual(WorkerMoraleRules.Duration(WorkerMoraleRules.StandardTier(expected[i])),result.Duration);
        }
        Assert.IsNull(RelationshipIntegrationRules.DevelopmentCandidate(RelationshipDevelopment.PersonalFriendship,"a","Not completed",Date,false,true));
        var romantic=RelationshipIntegrationRules.DevelopmentCandidate(RelationshipDevelopment.RomanticEngagement,"e","Engaged",Date,true,true);
        Assert.AreEqual(AttributeMoraleReason.RomanticDevelopment,romantic!.Reason);
        Assert.AreEqual(.15m,RelationshipAttributeRules.EventProbability(.10m,Ids(68),RelationshipAttributeContext.Reconciliation,true,true,Ids()));
        Assert.AreEqual(.05m,RelationshipAttributeRules.EventProbability(.10m,Ids(44),RelationshipAttributeContext.Reconciliation,true,true,Ids()));
        Assert.AreEqual(.10m,RelationshipAttributeRules.EventProbability(.10m,Ids(68),RelationshipAttributeContext.Reconciliation,true,true,Ids(68)));
        Assert.AreEqual(0m,RelationshipAttributeRules.EventProbability(.10m,Ids(68),RelationshipAttributeContext.Reconciliation,false,true,Ids()));
        Assert.ThrowsExactly<InvalidOperationException>(()=>RelationshipAttributeRules.EventProbability(.10m,Ids(52),RelationshipAttributeContext.Mentoring,true,true,Ids()));
    }
}
