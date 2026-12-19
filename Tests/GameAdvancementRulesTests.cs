using PWR.Gameplay.GameSettings;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using PWR.Gameplay.Decisions;
using PWR.Simulation;

namespace PWR.Tests;
[TestClass]
public sealed class GameAdvancementRulesTests
{
    private static readonly DateOnly Date=new(2026,4,10);
    private static DecisionCandidate Matter()=>new(new("Hiring","1"),null,15,DecisionWorkflow.Delayed,true,true,true,
        "Worker","Contract response","Hiring");
    private static AdvanceSnapshot Snapshot(DateOnly date,GamePhase phase=GamePhase.AM)=>
        new(new(date,Date,phase),new(1,new HashSet<int>{15}),Array.Empty<DecisionCandidate>(),
            Array.Empty<DateOnly>(),Array.Empty<string>(),false,true);
    // Test fake only, not a production world. Emulates committed clock and authoritative source facts.
    private sealed class World : IAdvancementWorld
    {
        private sealed class Lease : IAsyncDisposable { public ValueTask DisposeAsync()=>ValueTask.CompletedTask; }
        public AdvanceSnapshot State=Snapshot(Date);
        public List<DateOnly> Processed=new();
        public List<bool> AllowPlayer=new();
        public Action<World>? DuringPM;
        public bool PauseForPlayer;
        public bool Fail;
        public int Entered,MailAcknowledgments;
        public List<CompletedBoundarySaveRequest> Saves=new();
        public ValueTask SaveCompletedBoundaryAsync(CompletedBoundarySaveRequest request)
        {Assert.AreEqual(State.Clock,request.CompletedAM);Saves.Add(request);return ValueTask.CompletedTask;}
        public ValueTask<IAsyncDisposable> AcquireAdvancementLeaseAsync()=>ValueTask.FromResult<IAsyncDisposable>(new Lease());
        public ValueTask<AdvanceSnapshot> ReadAsync()=>ValueTask.FromResult(State);
        public ValueTask EnterPMAsync(GameClock expectedAM,AdvanceMode mode)
        {
            Assert.AreEqual(State.Clock,expectedAM);Entered++;
            State=State with {Clock=State.Clock with {Phase=GamePhase.PM}};return ValueTask.CompletedTask;
        }
        public ValueTask<PMProcessingResult> ProcessPMAsync(GameClock expectedPM,bool allowPlayerShowWorkflow)
        {
            Assert.AreEqual(State.Clock,expectedPM);AllowPlayer.Add(allowPlayerShowWorkflow);
            if(Fail)throw new InvalidOperationException("Source failure.");
            if(PauseForPlayer)return ValueTask.FromResult(new PMProcessingResult(State.Clock,true));
            DuringPM?.Invoke(this);Processed.Add(expectedPM.CurrentGameDate);
            State=State with {Clock=State.Clock with {Phase=GamePhase.AM,CurrentGameDate=expectedPM.CurrentGameDate.AddDays(1)}};
            return ValueTask.FromResult(new PMProcessingResult(State.Clock,false));
        }
        public ValueTask AcknowledgeImportantMailAsync(GameClock expectedAM,IReadOnlyList<string> origins)
        {
            Assert.AreEqual(State.Clock,expectedAM);MailAcknowledgments++;
            State=State with {NewImportantMailOrigins=Array.Empty<string>()};return ValueTask.CompletedTask;
        }
    }
    [TestMethod]
    public void ElevenDestinationsUseGameCalendar()
    {
        var s=Snapshot(Date) with {PlayerShowDates=new[]{Date.AddDays(5)}};
        Assert.AreEqual(11,Enum.GetValues<AdvanceDestination>().Length);
        Assert.AreEqual((DateOnly?)Date.AddDays(10),GameAdvancementRules.Destination(s,new(AdvanceDestination.CustomDays,10)));
        Assert.AreEqual((DateOnly?)Date.AddDays(5),GameAdvancementRules.Destination(s,new(AdvanceDestination.NextShow)));
        Assert.AreEqual((DateOnly?)new DateOnly(2026,4,12),GameAdvancementRules.Destination(s,new(AdvanceDestination.EndOfWeek)));
        Assert.AreEqual((DateOnly?)new DateOnly(2026,4,30),GameAdvancementRules.Destination(s,new(AdvanceDestination.EndOfMonth)));
        Assert.AreEqual((DateOnly?)new DateOnly(2026,12,31),GameAdvancementRules.Destination(s,new(AdvanceDestination.EndOfYear)));
        var years=new[]{AdvanceDestination.OneYear,AdvanceDestination.TwoYears,AdvanceDestination.ThreeYears,
            AdvanceDestination.FourYears,AdvanceDestination.FiveYears};
        for(int i=0;i<years.Length;i++)Assert.AreEqual((DateOnly?)Date.AddYears(i+1),GameAdvancementRules.Destination(s,new(years[i])));
        Assert.IsNull(GameAdvancementRules.Destination(s,new(AdvanceDestination.Unlimited)));
        Assert.ThrowsExactly<InvalidOperationException>(()=>GameAdvancementRules.Destination(Snapshot(Date),new(AdvanceDestination.NextShow)));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(()=>GameAdvancementRules.Destination(s,new(AdvanceDestination.CustomDays,0)));
    }
    [TestMethod]
    public async Task SingleAndMultiProcessSameConsecutivePMs()
    {
        var one=new World();var c=new GameAdvancementController(one);
        for(int i=0;i<3;i++)Assert.AreEqual(AdvanceStopReason.SingleCycleComplete,(await c.RunAsync(AdvanceMode.Single)).Reasons);
        var many=new World();var result=await new GameAdvancementController(many).RunAsync(AdvanceMode.Multi,new(AdvanceDestination.CustomDays,3));
        CollectionAssert.AreEqual(one.Processed,many.Processed);
        Assert.AreEqual(one.State.Clock,result.Clock);Assert.AreEqual(3,result.CompletedDays);
        Assert.AreEqual(AdvanceStopReason.Destination,result.Reasons);
    }
    [TestMethod]
    public async Task PendingDecisionStopsAtNextAMWithOverlappingReasons()
    {
        var w=new World();w.DuringPM=x=>x.State=x.State with {Decisions=new[]{Matter()},PlayerShowDates=new[]{Date.AddDays(1)},
            NewImportantMailOrigins=new[]{"delivery1"},EligibleDiaryAlert=true};
        var c=new GameAdvancementController(w);
        var result=await c.RunAsync(AdvanceMode.Multi,new(AdvanceDestination.CustomDays,1));
        Assert.AreEqual(Date.AddDays(1),result.Clock.CurrentGameDate);Assert.AreEqual(GamePhase.AM,result.Clock.Phase);
        Assert.AreEqual(AdvanceStopReason.Decision|AdvanceStopReason.PlayerShow|AdvanceStopReason.ImportantMail|
            AdvanceStopReason.DiaryAlert|AdvanceStopReason.Destination,result.Reasons);
        Assert.AreEqual(1,w.MailAcknowledgments);Assert.AreEqual(1,w.Processed.Count);
        var blocked=await c.RunAsync(AdvanceMode.Single);
        Assert.AreEqual(AdvanceStopReason.Decision,blocked.Reasons);Assert.AreEqual(1,w.Entered);
        w.State=w.State with {Decisions=Array.Empty<DecisionCandidate>()};w.DuringPM=null;
        var resumed=await c.RunAsync(AdvanceMode.Single);
        Assert.AreEqual(Date.AddDays(2),resumed.Clock.CurrentGameDate);
        Assert.IsTrue(w.AllowPlayer.Last());Assert.AreEqual(1,w.MailAcknowledgments);
    }
    [TestMethod]
    public async Task PlayerShowStopsMultiIncludingCurrentDayAndNewSchedule()
    {
        var w=new World();w.State=w.State with {PlayerShowDates=new[]{Date}};
        var c=new GameAdvancementController(w);
        Assert.AreEqual(AdvanceStopReason.PlayerShow,(await c.RunAsync(AdvanceMode.Multi,new(AdvanceDestination.Unlimited))).Reasons);
        Assert.AreEqual(0,w.Entered);
        w.State=w.State with {PlayerShowDates=Array.Empty<DateOnly>()};
        w.DuringPM=x=>x.State=x.State with {PlayerShowDates=new[]{Date.AddDays(1)}};
        var result=await c.RunAsync(AdvanceMode.Multi,new(AdvanceDestination.OneYear));
        Assert.AreEqual(Date.AddDays(1),result.Clock.CurrentGameDate);Assert.AreEqual(AdvanceStopReason.PlayerShow,result.Reasons);
    }
    [TestMethod]
    public async Task SpacebarFinishesCurrentDayAndDoesNotRestart()
    {
        var w=new World();var c=new GameAdvancementController(w);
        Assert.IsFalse(c.RequestSpacebarStop());
        w.DuringPM=_=>{Assert.IsTrue(c.RequestSpacebarStop());Assert.IsTrue(c.RequestSpacebarStop());};
        var result=await c.RunAsync(AdvanceMode.Multi,new(AdvanceDestination.Unlimited));
        Assert.AreEqual(1,w.Processed.Count);Assert.AreEqual(AdvanceStopReason.Manual,result.Reasons);
        Assert.IsFalse(c.IsRunning);Assert.IsFalse(c.RequestSpacebarStop());
        w.DuringPM=null;
        Assert.AreEqual(AdvanceStopReason.SingleCycleComplete,(await c.RunAsync(AdvanceMode.Single)).Reasons);
    }
    [TestMethod]
    public async Task PersistedPMResumesWithoutReenteringAndFailuresRemainVisible()
    {
        var w=new World();w.State=Snapshot(Date,GamePhase.PM) with {Decisions=new[]{Matter()}};
        var c=new GameAdvancementController(w);
        var resumed=await c.RunAsync(AdvanceMode.Single);
        Assert.AreEqual(0,w.Entered);Assert.AreEqual(Date.AddDays(1),resumed.Clock.CurrentGameDate);
        Assert.AreEqual(AdvanceStopReason.SingleCycleComplete|AdvanceStopReason.Decision,resumed.Reasons);
        w.State=w.State with {Decisions=Array.Empty<DecisionCandidate>()};w.Fail=true;
        await Assert.ThrowsExactlyAsync<InvalidOperationException>(()=>c.RunAsync(AdvanceMode.Single));
        Assert.IsFalse(c.IsRunning);Assert.AreEqual(GamePhase.PM,w.State.Clock.Phase);
        w.Fail=false;w.PauseForPlayer=true;
        var waiting=await c.RunAsync(AdvanceMode.Single);
        Assert.AreEqual(AdvanceStopReason.PlayerWorkflow,waiting.Reasons);Assert.AreEqual(1,w.Entered);
    }
    [TestMethod]
    public async Task MailMasterSwitchConsumesDeliveryWithoutBypassingMandatoryStops()
    {
        var w=new World();w.State=w.State with {StopForMail=false,ReturnToOffice=false};
        w.DuringPM=x=>{if(x.Processed.Count==0)x.State=x.State with {NewImportantMailOrigins=new[]{"mail"}};};
        var c=new GameAdvancementController(w);
        var result=await c.RunAsync(AdvanceMode.Multi,new(AdvanceDestination.CustomDays,2));
        Assert.AreEqual(AdvanceStopReason.Destination,result.Reasons);
        Assert.AreEqual(ManagementLanding.News,result.Landing);Assert.AreEqual(1,w.MailAcknowledgments);
        Assert.AreEqual(2,w.Saves.Count);
        w.State=w.State with {StopForMail=true,ReturnToOffice=true,Decisions=new[]{Matter()},PlayerShowDates=new[]{w.State.Clock.CurrentGameDate}};
        var blocked=await c.RunAsync(AdvanceMode.Multi,new(AdvanceDestination.Unlimited));
        Assert.AreEqual(AdvanceStopReason.Decision|AdvanceStopReason.PlayerShow,blocked.Reasons);
        Assert.AreEqual(ManagementLanding.CompanyOffice,blocked.Landing);Assert.AreEqual(2,w.Entered);
    }
    [TestMethod]
    public async Task AnnualBackupIndependentOfAutoSaveAtCompletedYearBoundary()
    {
        var w=new World();w.State=Snapshot(new DateOnly(2026,12,31)) with {AutoSave=false,AnnualBackup=true};
        var c=new GameAdvancementController(w);
        await c.RunAsync(AdvanceMode.Single);
        Assert.AreEqual(1,w.Saves.Count);Assert.IsFalse(w.Saves[0].AutoSave);
        Assert.AreEqual((int?)2027,w.Saves[0].AnnualBackupYear);
        await c.RunAsync(AdvanceMode.Single);
        Assert.AreEqual(1,w.Saves.Count);
    }
}
