using Microsoft.VisualStudio.TestTools.UnitTesting;
using PWR.Gameplay.Decisions;
using PWR.Gameplay.CompanyRelationships;

namespace PWR.Tests;
[TestClass]
public sealed class DecisionRulesTests
{
    private static DecisionPlayerScope Scope()=>new(1,new HashSet<int>{15});
    private static DecisionCandidate Matter(string id="1")=>new(new("Hiring",id),null,15,
        DecisionWorkflow.Delayed,true,true,true,"Worker","Contract response","Hiring");
    [TestMethod]
    public void OnlyActualDelayedAndExceptionalPlayerMattersBlock()
    {
        var row=Matter();
        var rows=new[]{row with {Key=new("Hiring","2"),ActualResponseOrOccurrence=false},
            row with {Key=new("Broadcasting","1"),Workflow=DecisionWorkflow.Instantaneous},
            row with {Key=new("Mail","1"),Workflow=DecisionWorkflow.Informational},
            row with {Key=new("Hiring","3"),MandatoryPlayerAction=false},
            row with {Key=new("Hiring","4"),Outstanding=false},
            row with {Key=new("Hiring","5"),ResponsibleCompanyUID=16},
            row with {Key=new("Hiring","6"),ResponsiblePlayerUID=2},
            row with {Key=new("Hiring","7"),ResponsibleCompanyUID=null}};
        Assert.AreEqual(0,DecisionRules.Read(Scope(),rows).Outstanding.Count);
        Assert.IsTrue(DecisionRules.CanAdvance(Scope(),rows,true));
        var incident=DecisionSourceRules.Backstage("actual-test-1",15,true,true,true,"Worker","Failed drug test");
        var view=DecisionRules.Read(Scope(),rows.Append(incident));
        Assert.IsTrue(view.IlluminatedYellow);Assert.IsTrue(view.BlocksAdvancement);
        Assert.AreEqual(1,view.Outstanding.Count);
        Assert.IsFalse(DecisionRules.CanAdvance(Scope(),rows.Append(incident),true));
    }
    [TestMethod]
    public void PendingProposalDoesNotBlockUntilActualResponse()
    {
        var p=new RelationshipProposal(123,15,16,RelationshipProposalType.TalentTrading,new DateOnly(2026,4,10));
        var waiting=DecisionSourceRules.Relationship(p,15,false,true,"Company","Awaiting reply");
        Assert.IsTrue(DecisionRules.CanAdvance(Scope(),new[]{waiting},true));
        var returned=DecisionSourceRules.Relationship(p,15,true,true,"Company","Actionable counteroffer");
        Assert.IsFalse(DecisionRules.CanAdvance(Scope(),new[]{returned},true));
        var ai=DecisionSourceRules.Relationship(p,16,true,true,"Company","AI handles it");
        Assert.IsTrue(DecisionRules.CanAdvance(Scope(),new[]{ai},true));
    }
    [TestMethod]
    public void SourceOwnedResolutionAndRebuildPreserveMultipleMatters()
    {
        var a=Matter();var b=Matter("2");
        var initial=new[]{a,b};
        Assert.AreEqual(2,DecisionRules.Read(Scope(),initial).Outstanding.Count);
        Assert.AreEqual(a.Key,DecisionRules.ViewAwaitingAction(Scope(),initial,a.Key).Key);
        Assert.IsTrue(DecisionRules.Read(Scope(),initial).IlluminatedYellow); // viewing/closing changes nothing
        var afterFirst=new[]{a with {Outstanding=false},b};
        Assert.AreEqual(1,DecisionRules.Read(Scope(),afterFirst).Outstanding.Count);
        Assert.IsFalse(DecisionRules.CanAdvance(Scope(),afterFirst,true));
        var reload=afterFirst.Select(x=>x with {}).ToArray();
        Assert.AreEqual(b.Key,DecisionRules.Read(Scope(),reload).Outstanding.Single().Key);
        var afterLast=new[]{a with {Outstanding=false},b with {Outstanding=false}};
        Assert.IsFalse(DecisionRules.Read(Scope(),afterLast).IlluminatedYellow);
        Assert.IsTrue(DecisionRules.CanAdvance(Scope(),afterLast,true));
        Assert.IsFalse(DecisionRules.CanAdvance(Scope(),afterLast,false));
        Assert.ThrowsExactly<InvalidOperationException>(()=>DecisionRules.ViewAwaitingAction(Scope(),afterLast,a.Key));
    }
    [TestMethod]
    public void CanonicalIdentityDeduplicatesRefreshAndRejectsConflicts()
    {
        var a=Matter();
        Assert.AreEqual(1,DecisionRules.Read(Scope(),new[]{a,a with {}}).Outstanding.Count);
        Assert.AreEqual(2,DecisionRules.Read(Scope(),new[]{a,a with {Key=new("Renegotiation","1")}}).Outstanding.Count);
        Assert.ThrowsExactly<InvalidOperationException>(()=>DecisionRules.Read(Scope(),new[]{a,a with {Outstanding=false}}));
    }
    [TestMethod]
    public void SharedGateStopsBeforeNextAdvanceAndKeepsNewMatters()
    {
        DecisionRules.RequireAdvancementAllowed(Scope(),Array.Empty<DecisionCandidate>(),true);
        var created=new[]{Matter(),Matter("2")};
        Assert.ThrowsExactly<InvalidOperationException>(()=>DecisionRules.RequireAdvancementAllowed(Scope(),created,true));
        Assert.AreEqual(2,DecisionRules.Read(Scope(),created).Outstanding.Count);
        Assert.ThrowsExactly<InvalidOperationException>(()=>DecisionRules.RequireAdvancementAllowed(Scope(),Array.Empty<DecisionCandidate>(),false));
    }
}
