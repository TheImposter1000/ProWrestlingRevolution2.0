using Microsoft.VisualStudio.TestTools.UnitTesting;
using PWR.Gameplay.Feuds;
using PWR.Gameplay.Storylines;

namespace PWR.Tests;

[TestClass]
public sealed class FeudRulesTests
{
    private static readonly DateOnly Date=new(2026,12,18);
    private static Feud Example(int uid=1,int company=2)=>new(uid,company,Date.AddDays(-40),"Public title rivalry",
        new[]{10,20,30,40,50,60},new[]{101});
    private static Storyline Story(int uid,int company,DateOnly start,IReadOnlyList<int> workers,string description)
    {
        var draft=StorylineLifecycleRules.CreateDraft(uid,company,"Rivalry",description,StorylineType.ChampionshipRivalry,start,
            workers.Select(w=>(w,ParticipantRole.Central)));
        return draft with {Status=StorylineStatus.Active,StartedOn=start,StageStartedOn=start,LastActiveOn=start,
            Heat=new StorylineHeat(55,60,60,57m,Array.Empty<HeatSample>())};
    }
    [TestMethod]
    public void AiFeudsHaveUnlimitedParticipantsAndPublicOverviewOnly()
    {
        var feud=Example();
        var state=FeudRules.Start(FeudRules.Empty(),feud,1,feud.WorkerUIDs.ToHashSet(),true);
        var publicView=FeudRules.Overview(state,2,1,Date);
        Assert.IsTrue(publicView.Enabled);Assert.AreEqual(6,publicView.Feuds.Single().WorkerUIDs.Count);
        Assert.AreEqual(40,publicView.Feuds.Single().AgeDays);
        CollectionAssert.AreEqual(new[]{101},publicView.Feuds.Single().ChampionshipUIDs.ToArray());
        Assert.IsFalse(FeudRules.Overview(state,1,1,Date).Enabled);
        Assert.AreEqual(0,FeudRules.Overview(state,1,1,Date).Feuds.Count);
        Assert.ThrowsExactly<InvalidOperationException>(()=>FeudRules.Start(state,Example(2,1),1,feud.WorkerUIDs.ToHashSet(),true));
        Assert.ThrowsExactly<ArgumentException>(()=>FeudRules.Preserve(feud with {WorkerUIDs=new[]{10,10}}));
    }
    [TestMethod]
    public void ContinuationAndHistoryPreserveParticipantsAndDates()
    {
        var feud=Example();var state=FeudRules.Start(FeudRules.Empty(),feud,1,feud.WorkerUIDs.ToHashSet(),true);
        state=FeudRules.Continue(state,2,1,1,"Updated public recap",new[]{101},true);
        Assert.AreEqual(feud.StartedOn,state.Active.Single().StartedOn);
        state=FeudRules.Conclude(state,2,1,1,Date,true);
        Assert.AreEqual(0,state.Active.Count);Assert.AreEqual(6,state.History.Single().Feud.WorkerUIDs.Count);
        Assert.AreEqual(Date,state.History.Single().EndedOn);
        Assert.AreEqual(1,FeudRules.Conclude(state,2,1,1,Date,true).History.Count);
        Assert.AreEqual(1,FeudRules.BookingHistory(state,2,1).Count);
    }
    [TestMethod]
    public void SwitchBothDirectionsPreservesPublicFactsAndExistingHistoryWithoutRewards()
    {
        var feud=Example();var oldStory=Story(10,1,Date.AddDays(-50),new[]{70,80},"Private future plans");
        var historical=oldStory with {UID=11,Status=StorylineStatus.Completed,EndedOn=Date.AddDays(-1)};
        var historicalFeud=new CompletedFeud(Example(3,2),Date.AddDays(-1));
        var state=new NarrativeControlState(1,new FeudState(new[]{feud},new[]{historicalFeud}),new[]{oldStory,historical},
            Array.Empty<FeudControlReceipt>());
        var mappedStory=Story(12,2,feud.StartedOn,feud.WorkerUIDs,feud.PublicDescription);
        var mappedFeud=new Feud(2,1,oldStory.StartedOn!.Value,"Established public feud",new[]{70,80},new[]{102});
        var request=new FeudControlRequest("switch:1",1,2,Date,new[]{new FeudToStoryline(1,mappedStory)},new[]{new StorylineToFeud(10,mappedFeud)});
        var result=FeudControlRules.Convert(state,request,true,true);
        Assert.IsTrue(result.Applied);Assert.AreEqual((int?)2,result.State.PlayerCompanyUID);
        Assert.AreEqual(1,result.State.Feuds.Active.Count);Assert.AreEqual(1,result.State.Feuds.Active.Single().CompanyUID);
        Assert.AreEqual("Established public feud",result.State.Feuds.Active.Single().PublicDescription);
        Assert.AreEqual(oldStory.StartedOn,result.State.Feuds.Active.Single().StartedOn);
        Assert.AreEqual(1,result.State.Feuds.History.Count);
        Assert.AreEqual(2,result.State.Storylines.Count);
        Assert.AreEqual(60,result.State.Storylines.Single(s=>s.UID==12).Heat!.Current);
        Assert.AreEqual(6,result.State.Storylines.Single(s=>s.UID==12).Participants.Count);
        Assert.AreEqual(0,result.State.Storylines.Single(s=>s.UID==12).Developments.Count);
        Assert.AreEqual(StorylineStatus.Completed,result.State.Storylines.Single(s=>s.UID==11).Status);
        CollectionAssert.AreEqual(new[]{101},result.State.Transfers.Single().FormerFeuds.Single().ChampionshipUIDs.ToArray());
        Assert.AreEqual("Private future plans",result.State.Transfers.Single().FormerStorylines.Single().Description);
        Assert.IsFalse(FeudControlRules.Convert(result.State,request,true,true).Applied);
        Assert.AreEqual(1,result.State.Transfers.Count);
    }
    [TestMethod]
    public void UnresolvedMappingsAndDraftsDoNotPartiallyConvert()
    {
        var feud=Example();var state=new NarrativeControlState(null,new FeudState(new[]{feud},Array.Empty<CompletedFeud>()),
            Array.Empty<Storyline>(),Array.Empty<FeudControlReceipt>());
        var request=new FeudControlRequest("takeover",null,2,Date,Array.Empty<FeudToStoryline>(),Array.Empty<StorylineToFeud>());
        Assert.IsFalse(FeudControlRules.Convert(state,request,true,false).Applied);
        Assert.AreSame(state,FeudControlRules.Convert(state,request,true,true).State);
        var draft=StorylineLifecycleRules.CreateDraft(5,1,"Private draft","Private",StorylineType.Other,Date,new[]{(10,ParticipantRole.Central)});
        var draftState=state with {PlayerCompanyUID=1,Storylines=new[]{draft}};
        var pending=FeudControlRules.Convert(draftState,request with {PreviousPlayerCompanyUID=1},true,true);
        Assert.IsFalse(pending.Applied);Assert.AreSame(draftState,pending.State);Assert.IsTrue(pending.Pending.Count>0);
    }
}
