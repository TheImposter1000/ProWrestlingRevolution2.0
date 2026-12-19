using Microsoft.VisualStudio.TestTools.UnitTesting;
using PWR.Booking;
using PWR.Gameplay.CompanyRelationships;

namespace PWR.Tests;

[TestClass]
public sealed class CompanyRelationshipRulesTests
{
    private static readonly DateOnly Date=new(2026,12,10);
    private static HashSet<int> Companies()=>new(){1,2,3,4,5};
    private static CompanyRelationship Rel(int uid=1,int a=1,int b=2)=>new(uid,"Relationship",a,b);
    private static CompanyRelationship[] Empty()=>Array.Empty<CompanyRelationship>();
    private static RelationshipChange Action(int actor,int recipient,RelationshipAction action,IEnumerable<CompanyRelationship> rows,
        bool accepted=true,bool player=true,int? receiving=null)
    {
        var existing = rows.ToArray();
        int next = existing.Select(row => row.UID).DefaultIfEmpty(0).Max(), history = 200;
        return CompanyRelationshipRules.Apply(1,actor,recipient,action,Date,existing,Companies(),new HashSet<int>(),accepted,player,
            true,true,()=>++next,()=>++history,receivingPermissionCompany:receiving);
    }

    [TestMethod]
    public void OpinionsAreDirectionalAndStartingMidpointsMatchAllClasses()
    {
        foreach(var classification in Enum.GetValues<CompanyOpinionClass>())
            Assert.AreEqual(classification,CompanyRelationshipRules.Classify(CompanyRelationshipRules.ProposedStartingOpinion(classification)));
        Assert.AreEqual(-90,CompanyRelationshipRules.ProposedStartingOpinion(CompanyOpinionClass.ExtremelyNegative));
        Assert.AreEqual(90,CompanyRelationshipRules.ProposedStartingOpinion(CompanyOpinionClass.ExtremelyPositive));
        var r=Action(1,2,RelationshipAction.Friendly,Empty()).Relationships.Single();
        Assert.AreEqual(0,r.Company1Opinion);
        Assert.AreEqual(10,r.Company2Opinion);
        var agreement=Action(1,2,RelationshipAction.TalentTrading,new[]{r}).Relationships.Single();
        Assert.AreEqual(10,agreement.Company1Opinion);
        Assert.AreEqual(20,agreement.Company2Opinion);
        var ended=Action(1,2,RelationshipAction.EndTalentTrading,new[]{agreement}).Relationships.Single();
        Assert.AreEqual(10,ended.Company1Opinion);
        Assert.AreEqual(10,ended.Company2Opinion);
        Assert.AreEqual(100,CompanyRelationshipRules.AdjustOpinion(99,50));
        Assert.AreEqual(-100,CompanyRelationshipRules.AdjustOpinion(-99,-35));
        Assert.ThrowsExactly<ArgumentException>(()=>CompanyRelationshipRules.Validate(new[]{Rel(),Rel(2,2,1)},Companies()));
    }

    [TestMethod]
    public void SisterProtectionPropagatesWithoutRepeatedDeclarations()
    {
        var sisters=new[]{Rel(1,2,3) with {SisterCompanies=true},Rel(2,3,4) with {SisterCompanies=true}};
        var result=Action(1,2,RelationshipAction.DeclareWar,sisters);
        Assert.IsTrue(CompanyRelationshipRules.DeclaredWar(CompanyRelationshipRules.Find(result.Relationships,1,2)!,1));
        Assert.IsTrue(CompanyRelationshipRules.DeclaredWar(CompanyRelationshipRules.Find(result.Relationships,3,1)!,3));
        // Protection triggers on the receiving company's sisters, not arbitrary friendly links.
        Assert.AreEqual(result.Entries.Count,result.Entries.Select(e=>(e.InitiatingCompanyUID,e.ReceivingCompanyUID)).Distinct().Count());
        Assert.ThrowsExactly<InvalidOperationException>(()=>Action(2,3,RelationshipAction.DeclareWar,sisters));
        Assert.ThrowsExactly<InvalidOperationException>(()=>Action(1,2,RelationshipAction.SisterCompanies,Empty(),player:false));
    }

    [TestMethod]
    public void RecoveryAndProposalCooldownUseCalendarBoundaries()
    {
        var r=Rel() with {Company1Opinion=-50,Company2Opinion=10};
        var month=new DateOnly(2026,12,1);
        var recovered=CompanyRelationshipRules.RecoverMonth(r,month,null,false);
        Assert.AreEqual(-49,recovered.Company1Opinion);
        Assert.AreEqual(9,recovered.Company2Opinion);
        Assert.AreEqual(recovered,CompanyRelationshipRules.RecoverMonth(recovered,month,month,false));
        Assert.AreEqual(r,CompanyRelationshipRules.RecoverMonth(r,month,null,true));
        var war=r with {Company1DeclaredWar=true};
        Assert.AreEqual(war,CompanyRelationshipRules.RecoverMonth(war,month,null,false));
        var proposal=CompanyRelationshipRules.Propose(1,1,2,RelationshipProposalType.NoStealing,Date,true,Array.Empty<RejectedRelationshipProposal>());
        var rejected=CompanyRelationshipRules.Reject(proposal,Date);
        Assert.IsFalse(CompanyRelationshipRules.CanPropose(1,2,RelationshipProposalType.NoStealing,Date.AddDays(29),new[]{rejected}));
        Assert.IsTrue(CompanyRelationshipRules.CanPropose(1,2,RelationshipProposalType.NoStealing,Date.AddDays(30),new[]{rejected}));
        Assert.IsTrue(CompanyRelationshipRules.CanPropose(2,1,RelationshipProposalType.NoStealing,Date,new[]{rejected}));
    }

    [TestMethod]
    public void RecruitmentAndDevelopmentalNetworkPreserveRestrictions()
    {
        var protectedRelationship=Rel() with {NoStealing=true};
        Assert.IsFalse(CompanyRelationshipRules.Recruitment(1,new[]{2},new[]{protectedRelationship},false,false,_=>true).Allowed);
        Assert.IsTrue(CompanyRelationshipRules.Recruitment(1,new[]{1,2},new[]{protectedRelationship},true,false,_=>false).Allowed);
        Assert.IsTrue(CompanyRelationshipRules.Recruitment(1,new[]{2},new[]{protectedRelationship},false,true,_=>false).Allowed);
        var war=Rel() with {Company2DeclaredWar=true};
        Assert.IsFalse(CompanyRelationshipRules.Recruitment(1,new[]{2},new[]{war},false,false,_=>false).Allowed);
        CollectionAssert.AreEqual(new[]{2},CompanyRelationshipRules.Recruitment(1,new[]{2},new[]{war},false,false,_=>true).EmployersToLeave.ToArray());
        var dev=Action(1,2,RelationshipAction.DevelopmentalAgreement,Empty(),receiving:2).Relationships;
        Assert.ThrowsExactly<ArgumentException>(()=>Action(3,2,RelationshipAction.DevelopmentalAgreement,dev,receiving:2));
        Assert.ThrowsExactly<ArgumentException>(()=>Action(2,3,RelationshipAction.DevelopmentalAgreement,dev,receiving:3));
        Assert.IsTrue(CompanyRelationshipRules.TradingAccess(protectedRelationship,true));
    }

    [TestMethod]
    public void CashBoostConservesMoneyAndCounterprogrammingIsNotAutomatic()
    {
        var result=CompanyRelationshipRules.CashBoost(1,Rel(),1,100m,1000m,20m,Date,new HashSet<int>(),_=>7,()=>2);
        Assert.AreEqual(900m,result.SendingFunds);
        Assert.AreEqual(120m,result.ReceivingFunds);
        Assert.AreEqual(7,result.Change.Relationships.Single().Company2Opinion);
        var a=AdvanceBookingRules.CreateOccurrence(1,1,1,Date,1);
        var b=AdvanceBookingRules.CreateOccurrence(2,2,1,Date,1);
        var collision=CounterprogrammingRules.Evaluate(new(a,Array.Empty<CompetitiveBroadcast>()),new(b,Array.Empty<CompetitiveBroadcast>()));
        Assert.IsTrue(collision.TicketCompetition);
        Assert.AreEqual(0m,CounterprogrammingRules.FanLoyaltyChange(1,a with {Status=ScheduledShowStatus.Completed},
            Array.Empty<CounterprogrammingCommitment>(),_=>throw new InvalidOperationException()));
        var targeted=CounterprogrammingRules.Target(a,b,Date,true);
        Assert.IsTrue(targeted.IsCounterprogramming);
        Assert.AreEqual((int?)2,targeted.TargetShowUID);
    }
}
