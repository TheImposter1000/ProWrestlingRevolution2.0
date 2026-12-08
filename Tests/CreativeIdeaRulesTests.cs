using Microsoft.VisualStudio.TestTools.UnitTesting;
using PWR.Gameplay.Management;

namespace PWR.Tests;
[TestClass]
public sealed class CreativeIdeaRulesTests
{
    private static readonly DateOnly Date=new(2026,12,8);
    private static CreativeIdea[] Empty()=>Array.Empty<CreativeIdea>();
    [TestMethod]
    public void ApprovedWeightsAndProposedInterpolationMatch()
    {
        CollectionAssert.AreEqual(new decimal[]{12,12,11,30,14,13,8},CreativeIdeaRules.ProposedWeights(30m).ToArray());
        CollectionAssert.AreEqual(new decimal[]{10,10,10,30,15,15,10},CreativeIdeaRules.ProposedWeights(50m).ToArray());
        CollectionAssert.AreEqual(new decimal[]{6,6,8,30,17,19,14},CreativeIdeaRules.ProposedWeights(90m).ToArray());
        CollectionAssert.AreEqual(new decimal[]{11,11,10.5m,30,14.5m,14,9},CreativeIdeaRules.ProposedWeights(40m).ToArray());
        Assert.AreEqual(100m,CreativeIdeaRules.ProposedWeights(73m).Sum());
        Assert.AreEqual(CreativeSuccessRating.ExtremelyRisky,CreativeIdeaRules.Rating(24));
        Assert.AreEqual(CreativeSuccessRating.VeryRisky,CreativeIdeaRules.Rating(25));
        Assert.AreEqual(CreativeSuccessRating.ANearCertainty,CreativeIdeaRules.Rating(90));
    }
    [TestMethod]
    public void PurchaseCostsEnergyAndWorkerIdeasAreFreeAndRestricted()
    {
        var rolls=new Queue<decimal>(new[]{75m,95m,99m});
        var purchase=CreativeIdeaRules.Purchase(new(1,50m,null),1,"Finish",CreativeIdeaType.CreativeFinish,50m,Date,Empty(),
            new[]{10},CreativeIdeaRules.ProposedWeights,()=>rolls.Dequeue(),(min,max)=>min);
        Assert.AreEqual(0m,purchase.State.Balance);
        Assert.AreEqual(10,purchase.Draft.Restriction);
        Assert.AreEqual(90,purchase.Draft.Success);
        Assert.AreEqual(Date.AddDays(180),purchase.Draft.Expires);
        var stored=CreativeIdeaRules.Accept(purchase.Draft,Date,Empty());
        Assert.ThrowsExactly<InvalidOperationException>(()=>CreativeIdeaRules.Accept(purchase.Draft,Date,stored));
        var worker=CreativeIdeaRules.GenerateWorkerIdea(2,1,11,"Character",CreativeIdeaType.CharacterIdea,30m,true,true,Date,
            stored,CreativeIdeaRules.ProposedWeights,()=>0m,(min,max)=>min);
        Assert.AreEqual(11,worker.Restriction);
        Assert.AreEqual(Date.AddDays(30),worker.Expires);
        Assert.AreEqual(0,CreativeIdeaRules.Discard(1,1,stored).Count);
    }
    [TestMethod]
    public void DeploymentUsesActualWinnerAndSingleOutcomeRoll()
    {
        var idea=new CreativeIdea(1,1,"Finish",CreativeIdeaType.CreativeFinish,87,10,Date.AddDays(30));
        var action=new CreativeAction(new(1,CreativeIdeaType.CreativeFinish,100),new[]{10,11},10,null);
        var assignment=CreativeIdeaRules.Assign(idea,action,Date,new[]{idea},Array.Empty<CreativeIdeaAssignment>());
        Assert.ThrowsExactly<InvalidOperationException>(()=>CreativeIdeaRules.Assign(idea,action,Date,new[]{idea},new[]{assignment}));
        var wrongWinner=CreativeIdeaRules.Execute(idea,assignment,action with {WinnerUID=11},Date,new[]{idea},()=>throw new InvalidOperationException());
        Assert.IsFalse(wrongWinner.Consumed);
        Assert.IsNull(wrongWinner.Outcome);
        var success=CreativeIdeaRules.Execute(idea,assignment,action,Date,new[]{idea},()=>86.99m);
        Assert.AreEqual((CreativeIdeaOutcome?)CreativeIdeaOutcome.Success,success.Outcome);
        Assert.IsTrue(success.Consumed);
        var failure=CreativeIdeaRules.Execute(idea,assignment,action,Date,new[]{idea},()=>87m);
        Assert.AreEqual((CreativeIdeaOutcome?)CreativeIdeaOutcome.Failure,failure.Outcome);
        Assert.IsTrue(failure.Consumed);
        Assert.ThrowsExactly<InvalidOperationException>(()=>CreativeIdeaRules.Execute(idea,assignment,action,Date,Empty(),()=>0m));
    }
    [TestMethod]
    public void ExpirationAndNamesAreValidated()
    {
        var idea=new CreativeIdea(1,1,"Angle",CreativeIdeaType.AngleIdea,50,0,Date);
        Assert.IsNotNull(CreativeIdeaRules.ExpiryNotice(idea,Date,false));
        Assert.AreEqual(0,CreativeIdeaRules.Expire(new[]{idea},Date.AddDays(1)).Count);
        Assert.IsFalse(CreativeIdeaRules.ValidName(new string('a',51)));
        Assert.ThrowsExactly<ArgumentException>(()=>CreativeIdeaRules.Rename(idea,"Other",new[]{idea,idea with {UID=2,Name="other"}}));
    }
}
