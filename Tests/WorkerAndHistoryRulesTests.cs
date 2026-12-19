using Microsoft.VisualStudio.TestTools.UnitTesting;
using PWR.Gameplay.Workers;
using PWR.Gameplay.History;

namespace PWR.Tests;

[TestClass]
public sealed class WorkerAndHistoryRulesTests
{
    private static readonly DateOnly Date=new(2026,12,7);
    private static WorkerPresentation Identity(string name)=>new(name,name,"photo.png","",null,"",9,null);
    private static AlterEgo Ego(int id,int usage,int? company=null,AlterEgoCompanyRestriction restriction=AlterEgoCompanyRestriction.In)=>
        new(id,"Ego",10,restriction,company,usage,Identity("Ego"+id),18,40);

    [TestMethod]
    public void AlterEgoCompanyAgeAndWeightedSelection()
    {
        var egos=new[]{Ego(1,100,3),Ego(2,75,3),Ego(3,25,3),Ego(4,100),Ego(5,100,3,AlterEgoCompanyRestriction.AllButIn)};
        Assert.IsTrue(AlterEgoRules.Eligible(egos[0],10,3,18));
        Assert.IsTrue(AlterEgoRules.Eligible(egos[0],10,3,40));
        Assert.IsFalse(AlterEgoRules.Eligible(egos[0],10,3,41));
        Assert.IsFalse(AlterEgoRules.Eligible(egos[0],10,4,25));
        Assert.IsFalse(AlterEgoRules.Eligible(egos[4],10,3,25));
        Assert.AreEqual((int?)1,AlterEgoRules.SelectAtSigning(false,egos,10,3,25,.49));
        Assert.AreEqual((int?)2,AlterEgoRules.SelectAtSigning(false,egos,10,3,25,.50));
        Assert.AreEqual((int?)3,AlterEgoRules.SelectAtSigning(false,egos,10,3,25,.90));
        Assert.IsNull(AlterEgoRules.SelectAtSigning(true,egos,10,3,25,0));
        Assert.IsNull(AlterEgoRules.SelectAtSigning(false,new[]{Ego(1,25,3)},10,3,25,.5));
        Assert.IsNull(AlterEgoRules.SelectAtSigning(false,new[]{Ego(1,0)},10,3,25,0));
        Assert.AreEqual(23,AlterEgoRules.AgeOn(new(2002,12,8),Date));
    }

    [TestMethod]
    public void AlterEgoPresentationIsPerContract()
    {
        var original=new ContractPresentation(1,10,3,null,Identity("Default"));
        var applied=AlterEgoRules.Apply(original,Ego(1,0,3),25);
        Assert.AreEqual((int?)1,applied.ActiveAlterEgoUID);
        Assert.AreEqual(10,applied.WorkerUID);
        Assert.AreEqual("Default",original.Presentation.Name);
        Assert.AreEqual(original,AlterEgoRules.RestoreDefault(applied,original.Presentation));
        Assert.AreEqual(1,AlterEgoRules.SaveDefinition(Array.Empty<AlterEgo>(),Ego(1,0,3)).Count);
    }

    [TestMethod]
    public void HistoryConsolidatesPartsAndPreservesFinalNamesAndDuration()
    {
        var completed=new CompletedAngle("Promo",2,3,AnglePlacement.MainShow,true,185,85,"Final text",true,
            new IReadOnlyList<int>[] {new[]{10},new[]{10,20}},
            new[]{new FinalAngleParticipant(10,"Historical Name",80),new FinalAngleParticipant(20,"Other",90)});
        var used=Enumerable.Range(1,32767).ToHashSet();
        var result=AngleHistoryRules.Create(completed,used,new HashSet<int>())!;
        Assert.AreEqual(32768,result.Angle.UID);
        Assert.AreEqual(2,result.Participants.Count);
        Assert.AreEqual("Historical Name",result.Participants[0].WorkerName);
        Assert.AreEqual("03:05",AngleHistoryRules.FormatDuration(result.Angle.AngleDuration));
        Assert.AreEqual("Final text",result.Angle.AngleOutput);
        Assert.IsTrue(AngleHistoryRules.ValidRating(null));
        Assert.IsNull(AngleHistoryRules.Create(completed with {Performed=false},used,new HashSet<int>()));
        Assert.IsNull(AngleHistoryRules.Create(completed with {PreserveOutput=false},used,new HashSet<int>())!.Angle.AngleOutput);
        Assert.IsFalse(AngleHistoryRules.ValidSharedSequence(new[]{new HistoricalSegmentOrder(1,AnglePlacement.MainShow),new HistoricalSegmentOrder(1,AnglePlacement.MainShow)}));
    }

    [TestMethod]
    public void BehaviourIsGlobalAndDailyProcessingIsIdempotent()
    {
        var initial=new WorkerBehaviour(10,0m,0,0,0,0,0);
        var first=WorkerBehaviourRules.React(initial,new(10,1,7,"Discipline"),BehaviourReaction.MajorPositive,true)!.Behaviour;
        var second=WorkerBehaviourRules.React(first,new(10,2,8,"Discipline"),BehaviourReaction.MinorNegative,true)!.Behaviour;
        Assert.AreEqual(1,second.MajorPositive);
        Assert.AreEqual(1,second.MinorNegative);
        Assert.AreEqual(30,second.BestBehaviour);
        Assert.AreEqual(2m,second.OverallBehaviour);
        Assert.IsFalse(WorkerBehaviourRules.AllowsIncident(second,BehaviourIncidentCategory.ApplicableNegativeConduct));
        Assert.IsTrue(WorkerBehaviourRules.AllowsIncident(second,BehaviourIncidentCategory.Injury));
        Assert.IsTrue(WorkerBehaviourRules.AllowsIncident(second,BehaviourIncidentCategory.LegitimateCreativeDisagreement));
        var day=WorkerBehaviourRules.ProcessDay(new[]{second},Date,Date.AddDays(1));
        Assert.AreEqual(29,day.Records.Single().BestBehaviour);
        Assert.AreEqual(29,WorkerBehaviourRules.ProcessDay(day.Records,day.ProcessedThrough,Date.AddDays(1)).Records.Single().BestBehaviour);
        var next=WorkerBehaviourRules.ProcessDay(day.Records,day.ProcessedThrough,Date.AddDays(2));
        Assert.IsFalse(WorkerBehaviourRules.AllowsIncident(next.Records.Single(),BehaviourIncidentCategory.ApplicableNegativeConduct));
        for(int i=3;i<=30;i++)next=WorkerBehaviourRules.ProcessDay(next.Records,next.ProcessedThrough,Date.AddDays(i));
        Assert.IsTrue(WorkerBehaviourRules.AllowsIncident(next.Records.Single(),BehaviourIncidentCategory.ApplicableNegativeConduct));
        Assert.AreEqual(1,WorkerBehaviourRules.PermittedAttributeChanges(new[]{new AttributeChange(1,true,false),new AttributeChange(2,false,true)}).Count);
        Assert.AreSame(initial,WorkerBehaviourRules.EnsureRecord(10,new[]{initial},_=>throw new InvalidOperationException()));
    }
    [TestMethod]
    public void AlterEgoBiographyUsesSharedLimitOnSaveWithoutTruncatingLegacyPresentation()
    {
        var text=new string('a',5000);
        var original=Ego(1,100);
        var valid=original with {Presentation=original.Presentation with {Biography=text}};
        Assert.AreEqual(text,AlterEgoRules.SaveDefinition(Array.Empty<AlterEgo>(),valid).Single().Presentation.Biography);
        var legacy=valid with {Presentation=valid.Presentation with {Biography=text+"!"}};
        Assert.ThrowsExactly<ArgumentException>(()=>AlterEgoRules.SaveDefinition(new[]{valid},legacy));
        Assert.AreEqual(text+"!",AlterEgoRules.Apply(new ContractPresentation(1,10,3,null,Identity("Default")),legacy,25).Presentation.Biography);
    }
}
