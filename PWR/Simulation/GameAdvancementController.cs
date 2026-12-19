using PWR.Gameplay.GameSettings;
namespace PWR.Simulation;

// The world implementation owns all durable state, source ordering, show interactions, actual
// transactions and verified stage/checkpoint semantics. No fake daily processing or date writes.
public interface IAdvancementWorld
{
    // Lease must exclude concurrent management mutation and other advances for the same save.
    ValueTask<IAsyncDisposable> AcquireAdvancementLeaseAsync();
    ValueTask<AdvanceSnapshot> ReadAsync();
    // Atomically verify expected clock, current player Decisions and other restrictions and persist PM.
    // Multi must additionally recheck current player show eligibility before entering PM.
    ValueTask EnterPMAsync(GameClock expectedAM,AdvanceMode mode);
    // Resume only uncompleted source stages from authoritative persisted PM. Complete exactly once
    // and commit next AM, or return at a legitimate source-required player workflow in PM.
    // No cancellation token: Spacebar never aborts an in-progress transaction/day.
    ValueTask<PMProcessingResult> ProcessPMAsync(GameClock expectedPM,bool allowPlayerShowWorkflow);
    // Mark only actual just-generated eligible Mail delivery identities handled; preserve messages.
    // The source Mail system owns its own idempotent transaction and load reconciliation.
    ValueTask AcknowledgeImportantMailAsync(GameClock expectedAM,IReadOnlyList<string> deliveryOrigins);
    // Safe fully completed boundary only; active save and separate yearly recovery copy are independent.
    // Source must persist/checkpoint idempotently and reconcile actual failure/recovery on load.
    ValueTask SaveCompletedBoundaryAsync(CompletedBoundarySaveRequest request);
}
public sealed record PMProcessingResult(GameClock Clock,bool RequiresPlayerWorkflow);

public sealed class GameAdvancementController
{
    // TODO(PWR-GA-04): bind actual source PM ordering, player booking, AI, daily/periodic checkpoints and atomic rollover.
    // TODO(PWR-GA-05): wire WPF progress, Spacebar, management lease and safe failure/load handling.
    // TODO(PWR-GA-06): bind Mail JustGenerated acknowledgments, Diary, preferences and actual UI notifications.
    private readonly IAdvancementWorld _world;
    private readonly object _sync=new();
    private bool _running,_multi,_stopRequested;
    public GameAdvancementController(IAdvancementWorld world)=>_world=world??throw new ArgumentNullException(nameof(world));
    public bool IsRunning {get{lock(_sync)return _running;}}
    public bool RequestSpacebarStop()
    {
        lock(_sync)
        {
            if(!_running||!_multi)return false;
            _stopRequested=true;return true;
        }
    }
    private bool ManualRequested {get{lock(_sync)return _stopRequested;}}
    public async Task<AdvanceResult> RunAsync(AdvanceMode mode,AdvanceSelection? selection=null,
        IProgress<AdvanceProgress>? progress=null)
    {
        lock(_sync)
        {
            if(_running)throw new InvalidOperationException("An advancement is already active.");
            _running=true;_multi=mode==AdvanceMode.Multi;_stopRequested=false;
        }
        try
        {
            await using var lease=await _world.AcquireAdvancementLeaseAsync();
            var snapshot=await _world.ReadAsync();
            var plan=GameAdvancementRules.Plan(snapshot,mode,selection);
            int days=0;GameClock? completedPM=null;
            while(true)
            {
                GameAdvancementRules.Validate(snapshot.Clock);
                progress?.Report(GameAdvancementRules.Progress(snapshot,plan,days));
                if(snapshot.Clock.Phase==GamePhase.AM)
                {
                    var reasons=GameAdvancementRules.AtAM(snapshot,plan,ManualRequested,days);
                    // Consume newly delivered notification state even when interruption is disabled or Single Advance.
                    // Preserve messages and all actual source decisions; calculate reasons before acknowledgement.
                    if(snapshot.NewImportantMailOrigins.Count>0)
                        await _world.AcknowledgeImportantMailAsync(snapshot.Clock,
                            Array.AsReadOnly(snapshot.NewImportantMailOrigins.Distinct(StringComparer.Ordinal).ToArray()));
                    if(completedPM is not null)
                    {
                        var request=GameSettingsRules.CompletedBoundary(completedPM,snapshot.Clock,snapshot.AutoSave,snapshot.AnnualBackup);
                        if(request.AutoSave||request.AnnualBackupYear.HasValue)
                            await _world.SaveCompletedBoundaryAsync(request);
                        completedPM=null;
                    }
                    if(reasons!=AdvanceStopReason.None)
                        return new(snapshot.Clock,reasons,days,GameSettingsRules.Landing(snapshot.ReturnToOffice));
                    // Source must revalidate authoritative state at the transaction boundary.
                    // A manual request accepted before the next cycle begins cannot be skipped.
                    bool stop;
                    lock(_sync)stop=_stopRequested&&_multi;
                    if(stop)return new(snapshot.Clock,AdvanceStopReason.Manual,days,GameSettingsRules.Landing(snapshot.ReturnToOffice));
                    PWR.Gameplay.Decisions.DecisionRules.RequireAdvancementAllowed(snapshot.Player,snapshot.Decisions,
                        snapshot.IndependentRestrictionsAllow);
                    var am=snapshot.Clock;
                    await _world.EnterPMAsync(am,mode);
                    snapshot=await _world.ReadAsync();
                    if(snapshot.Clock!=(am with {Phase=GamePhase.PM}))
                        throw new InvalidOperationException("Source did not enter the expected PM.");
                    progress?.Report(GameAdvancementRules.Progress(snapshot,plan,days));
                }
                var pm=snapshot.Clock;
                // A persisted PM may be resumed; no ordinary Decision/Mail stop in mid-PM.
                // Multi never executes a player show, even on a legitimate persisted PM.
                if(mode==AdvanceMode.Multi&&snapshot.PlayerShowDates.Contains(pm.CurrentGameDate))
                    return new(pm,AdvanceStopReason.PlayerWorkflow,days);
                var outcome=await _world.ProcessPMAsync(pm,mode==AdvanceMode.Single);
                snapshot=await _world.ReadAsync();
                if(outcome.Clock!=snapshot.Clock)
                    throw new InvalidOperationException("Processing result must match committed source state.");
                if(outcome.RequiresPlayerWorkflow)
                {
                    if(snapshot.Clock!=pm)throw new InvalidOperationException("Player workflow must retain the active PM.");
                    return new(snapshot.Clock,AdvanceStopReason.PlayerWorkflow,days);
                }
                if(snapshot.Clock!=new GameClock(pm.CurrentGameDate.AddDays(1),pm.GameStartDate,GamePhase.AM))
                    throw new InvalidOperationException("Complete one PM and roll over to the next AM exactly once.");
                days=checked(days+1);completedPM=pm;
                // Re-read and evaluate every stop together at next AM. Do not auto-resume.
            }
        }
        finally
        {
            lock(_sync){_running=false;_multi=false;_stopRequested=false;}
        }
    }
}
