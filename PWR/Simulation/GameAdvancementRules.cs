using PWR.Gameplay.GameSettings;
using PWR.Gameplay.Decisions;

namespace PWR.Simulation;

// Logical phase/options/reasons only. Never write these enum ordinals to tblGameInfo.
public enum GamePhase { AM,PM }
public enum AdvanceMode { Single,Multi }
public enum AdvanceDestination { CustomDays,NextShow,EndOfWeek,EndOfMonth,EndOfYear,OneYear,TwoYears,ThreeYears,FourYears,FiveYears,Unlimited }
[Flags]
public enum AdvanceStopReason
{
    None=0,Destination=1,Decision=2,PlayerShow=4,ImportantMail=8,DiaryAlert=16,Manual=32,
    IndependentRestriction=64,SingleCycleComplete=128,PlayerWorkflow=256
}
public sealed record GameClock(DateOnly CurrentGameDate,DateOnly GameStartDate,GamePhase Phase);
// Source-owned current snapshot. PlayerShowDates include only actual still-relevant scheduled shows
// requiring this player's management, including approved joint promotion booking when implemented.
// Source Mail supplies new eligible delivery identities, never all unread messages.
public sealed record AdvanceSnapshot(GameClock Clock,DecisionPlayerScope Player,IReadOnlyList<DecisionCandidate> Decisions,
    IReadOnlyList<DateOnly> PlayerShowDates,IReadOnlyList<string> NewImportantMailOrigins,bool EligibleDiaryAlert,
    bool IndependentRestrictionsAllow,bool StopForMail=true,bool ReturnToOffice=false,bool AutoSave=true,bool AnnualBackup=true);
public sealed record AdvanceSelection(AdvanceDestination Option,int? Days=null);
public sealed record AdvancePlan(AdvanceMode Mode,DateOnly StartDate,DateOnly? TargetDate,AdvanceSelection? Selection);
public sealed record AdvanceProgress(GameClock Clock,DateOnly? TargetDate,int CompletedDays,int? TotalDays);
public sealed record AdvanceResult(GameClock Clock,AdvanceStopReason Reasons,int CompletedDays,ManagementLanding? Landing=null);

public static class GameAdvancementRules
{
    // TODO(PWR-GA-01): verify tblGameInfo phase/stage/preprocessing mapping and exact saved continuation.
    // TODO(PWR-GA-02): confirm calendar edge conventions, maximum days and Next Show with no target.
    // TODO(PWR-GA-03): use authoritative schedule and 032B/032A/032F state; StopForMail and ReturnToOffice resolved in 032H; actual mappings pending.
    public static void Validate(GameClock clock)
    {
        if(clock.CurrentGameDate<clock.GameStartDate||!Enum.IsDefined(clock.Phase))
            throw new ArgumentException("Invalid authoritative saved clock.");
    }
    public static DateOnly? Destination(AdvanceSnapshot snapshot,AdvanceSelection selection)
    {
        Validate(snapshot.Clock);
        if(!Enum.IsDefined(selection.Option)||selection.Option!=AdvanceDestination.CustomDays&&selection.Days.HasValue)
            throw new ArgumentException("Invalid advancement selection.");
        var date=snapshot.Clock.CurrentGameDate;
        return selection.Option switch
        {
            AdvanceDestination.CustomDays=>selection.Days is >0?date.AddDays(selection.Days.Value):
                throw new ArgumentOutOfRangeException(nameof(selection),"Select a positive number of days."),
            AdvanceDestination.NextShow=>snapshot.PlayerShowDates.Where(d=>d>=date).OrderBy(d=>d)
                .Select(d=>(DateOnly?)d).FirstOrDefault()??throw new InvalidOperationException("No relevant player show is scheduled."),
            AdvanceDestination.EndOfWeek=>date.AddDays((7-(int)date.DayOfWeek)%7),
            AdvanceDestination.EndOfMonth=>new DateOnly(date.Year,date.Month,DateTime.DaysInMonth(date.Year,date.Month)),
            AdvanceDestination.EndOfYear=>new DateOnly(date.Year,12,31),
            AdvanceDestination.OneYear=>date.AddYears(1),AdvanceDestination.TwoYears=>date.AddYears(2),
            AdvanceDestination.ThreeYears=>date.AddYears(3),AdvanceDestination.FourYears=>date.AddYears(4),
            AdvanceDestination.FiveYears=>date.AddYears(5),AdvanceDestination.Unlimited=>null,
            _=>throw new ArgumentOutOfRangeException(nameof(selection))
        };
    }
    public static AdvancePlan Plan(AdvanceSnapshot snapshot,AdvanceMode mode,AdvanceSelection? selection=null)
    {
        Validate(snapshot.Clock);
        if(mode==AdvanceMode.Single&&selection is null)
            return new(mode,snapshot.Clock.CurrentGameDate,snapshot.Clock.CurrentGameDate.AddDays(1),null);
        if(mode!=AdvanceMode.Multi||selection is null)throw new ArgumentException("Select a valid advancement mode and destination.");
        var target=Destination(snapshot,selection);
        if(target<snapshot.Clock.CurrentGameDate||
            target==snapshot.Clock.CurrentGameDate&&snapshot.Clock.Phase==GamePhase.PM)
            throw new InvalidOperationException("The selected AM destination has already passed.");
        return new(mode,snapshot.Clock.CurrentGameDate,target,selection);
    }
    public static AdvanceStopReason AtAM(AdvanceSnapshot snapshot,AdvancePlan plan,bool manualRequested,int completedDays)
    {
        Validate(snapshot.Clock);
        if(snapshot.Clock.Phase!=GamePhase.AM)throw new InvalidOperationException("Ordinary overnight stops are evaluated only at AM.");
        var date=snapshot.Clock.CurrentGameDate;
        var reasons=AdvanceStopReason.None;
        if(DecisionRules.Read(snapshot.Player,snapshot.Decisions).BlocksAdvancement)reasons|=AdvanceStopReason.Decision;
        if(!snapshot.IndependentRestrictionsAllow)reasons|=AdvanceStopReason.IndependentRestriction;
        if(plan.Mode==AdvanceMode.Multi)
        {
            // Re-read schedule each boundary; even already pre-booked shows require AM management.
            if(snapshot.PlayerShowDates.Contains(date))reasons|=AdvanceStopReason.PlayerShow;
            if(plan.TargetDate.HasValue&&date>=plan.TargetDate.Value)reasons|=AdvanceStopReason.Destination;
            if(GameSettingsRules.InterruptForImportantMail(snapshot.StopForMail,true,snapshot.NewImportantMailOrigins.Count>0))reasons|=AdvanceStopReason.ImportantMail;
            if(snapshot.EligibleDiaryAlert)reasons|=AdvanceStopReason.DiaryAlert;
            if(manualRequested)reasons|=AdvanceStopReason.Manual;
        }
        else if(completedDays>0)reasons|=AdvanceStopReason.SingleCycleComplete;
        return reasons;
    }
    public static AdvanceProgress Progress(AdvanceSnapshot snapshot,AdvancePlan plan,int completedDays)=>
        new(snapshot.Clock,plan.TargetDate,completedDays,plan.TargetDate.HasValue?
            plan.TargetDate.Value.DayNumber-plan.StartDate.DayNumber:null);
}
