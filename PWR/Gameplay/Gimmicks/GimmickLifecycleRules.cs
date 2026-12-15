using PWR.Booking;
using PWR.Gameplay.Ratings;
using PWR.Gameplay.Management;
namespace PWR.Gameplay.Gimmicks;

// Logical state only. Storage, canonical identity and event keys must be mapped to actual contracts/history.
// Identity is supplied by the future character recognition service, never derived from display name.
public sealed record GimmickCharacter(int CharacterUID,string Name,GimmickBasis Basis,decimal Effectiveness,decimal Lifespan,
    decimal Consumed,GimmickTraits Traits,DateOnly Debuted,DateOnly? Retired,DateOnly? AdjustmentAvailable,
    DateOnly? LegendarySince)
{
    public GimmickClass Rating=>GimmickRules.Classify(Effectiveness);
    public GimmickStatus Status=>GimmickRules.Status(Consumed,Lifespan);
}
public sealed record PlannedGimmick(int ActionUID,int CharacterUID,string Name,GimmickBasis Basis,int? IdeaUID,bool Returning);
public sealed record ContractGimmickState(int ContractUID,int WorkerUID,int CompanyUID,GimmickAlignment Alignment,
    GimmickCharacter? Active,IReadOnlyList<GimmickCharacter> Previous,PlannedGimmick? Planned,DateOnly? LastDebut,DateOnly? LastTurn,
    DateOnly? LastProcessedMonth,IReadOnlySet<int> QualifyingShows,IReadOnlySet<int> DevelopedShows,IReadOnlySet<int> ProcessedActions);
public sealed record GimmickChange(ContractGimmickState State,bool Applied,bool RatingChanged,bool StatusChanged,int? ConsumedIdeaUID=null,bool NewCharacterDebut=false,GimmickClass? CompletedTurnReception=null);
public sealed record GimmickAdjustmentResult(GimmickChange Change,bool Success,bool DisadvantageRemoved);
public sealed record GimmickProfile(string Name,GimmickBasis Basis,GimmickClass Rating,GimmickStatus Status,GimmickAdvantage? Advantage,GimmickDisadvantage? Disadvantage);
public sealed record GimmickDevelopmentComparison(int SegmentUID,decimal ActualCrowd,decimal ExpectedCrowd);
public sealed record GimmickSignatureState(int WorkerUID,IReadOnlySet<int> RecognizedCharacterUIDs);
public sealed record GimmickSignatureResult(GimmickSignatureState State,bool NewlyRecognized,bool NeedsAttributeAssignment);

public static class GimmickLifecycleRules
{
    // TODO(PWR-GI-09): Canonical character recognition across contracts, returning cooldown/frequency and cosmetic vs actual change.
    // TODO(PWR-GI-10): Completed show, debut/adjustment/turn execution and atomic Creative Idea consumption; actual booking/objections.
    // TODO(PWR-GI-11): Actual crowd comparison without Gimmick self-reinforcement, eligibility and same-show transitions.
    // TODO(PWR-GI-12): Signature recognition assignment/removal, consecutive portrayal across companies, initialized historical dates.
    // TODO(PWR-GI-13): Actual persistence, month checkpoints, partial months and deduplication after load.
    // TODO(PWR-GI-14): Roster/profile/editor, developmental instruction/promotion, contract/Alter Ego and management integration.
    public static ContractGimmickState Empty(int contract,int worker,int company,GimmickAlignment alignment)
    {
        if(contract<=0||worker<=0||company<=0||!Enum.IsDefined(alignment))throw new ArgumentException("Invalid contract identity.");
        return new(contract,worker,company,alignment,null,Array.Empty<GimmickCharacter>(),null,null,null,null,new HashSet<int>(),new HashSet<int>(),new HashSet<int>());
    }
    public static GimmickProfile Profile(GimmickCharacter c)=>new(c.Name,c.Basis,c.Rating,c.Status,c.Traits.Advantage,c.Traits.Disadvantage);
    private static void ValidateCharacter(GimmickCharacter c)
    {
        if(c.CharacterUID<=0||string.IsNullOrWhiteSpace(c.Name)||c.Effectiveness is <0m or >100m||c.Consumed<0m||c.Lifespan<=0m||
            c.Retired.HasValue&&c.Retired.Value<c.Debuted||c.LegendarySince.HasValue&&(c.LegendarySince.Value<c.Debuted||c.Rating!=GimmickClass.Legendary))
            throw new InvalidOperationException("Invalid saved character.");
        _=GimmickRules.Definition(c.Basis);_=GimmickRules.CheckLifespan(c.Rating,c.Lifespan);GimmickRules.ValidateTraits(c.Traits);
    }
    public static ContractGimmickState PreserveSaved(ContractGimmickState state)
    {
        if(state.ContractUID<=0||state.CompanyUID<=0||state.WorkerUID<=0||!Enum.IsDefined(state.Alignment)||
            state.Active?.Retired is not null||state.Previous.Any(x=>x.Retired is null)||
            state.Previous.Select(x=>x.CharacterUID).Distinct().Count()!=state.Previous.Count||
            state.Previous.Any(x=>x.CharacterUID==state.Active?.CharacterUID)||
            state.QualifyingShows.Any(x=>x<=0)||state.DevelopedShows.Any(x=>x<=0)||state.ProcessedActions.Any(x=>x<=0))
            throw new InvalidOperationException("Invalid contract gimmick state.");
        if(state.Active is not null)ValidateCharacter(state.Active);
        foreach(var c in state.Previous)ValidateCharacter(c);
        return state;
    }
    private static GimmickCharacter NewCharacter(int identity,GimmickPresentation p,decimal score,DateOnly date,
        Func<GimmickClass,decimal> lifespan,Func<GimmickClass,GimmickTraits> traits)
    {
        if(identity<=0||string.IsNullOrWhiteSpace(p.Name)||score is <0m or >100m)throw new ArgumentException("Invalid character.");
        _=GimmickRules.Definition(p.Basis);
        var rating=GimmickRules.Classify(score);var t=traits(rating);GimmickRules.ValidateTraits(t);
        return new(identity,p.Name,p.Basis,score,GimmickRules.CheckLifespan(rating,lifespan(rating)),0m,t,date,null,null,rating==GimmickClass.Legendary?date:null);
    }
    // Starting classes are authoritative. Supply hidden starting values and Random resolution, never reroll a loaded state.
    public static ContractGimmickState Initialize(ContractGimmickState state,int characterUID,GimmickPresentation presentation,
        GimmickClass startingRating,GimmickStatus startingStatus,DateOnly date,Func<decimal> randomInitial,
        Func<GimmickClass,decimal> startingScore,Func<GimmickClass,decimal> lifespan,Func<GimmickClass,GimmickTraits> traits,
        Func<GimmickStatus> randomStatus,Func<GimmickStatus,decimal,decimal> startingConsumption,
        DateOnly? knownDebut,DateOnly? knownLegendarySince)
    {
        PreserveSaved(state);
        if(state.Active is not null||state.Previous.Count!=0||state.LastDebut.HasValue)throw new InvalidOperationException("Do not reinitialize an existing state.");
        decimal score=startingRating==GimmickClass.Random?randomInitial():startingScore(startingRating);
        if(score is <0m or >100m||startingRating!=GimmickClass.Random&&GimmickRules.Classify(score)!=startingRating)throw new InvalidOperationException("Starting class mismatch.");
        var c=NewCharacter(characterUID,presentation,score,knownDebut??date,lifespan,traits);
        var status=startingStatus==GimmickStatus.Random?randomStatus():startingStatus;
        _=GimmickRules.StatusModifier(status);
        decimal consumed=startingConsumption(status,c.Lifespan);
        if(GimmickRules.Status(consumed,c.Lifespan)!=status)throw new InvalidOperationException("Starting status mismatch.");
        if(knownDebut>date||knownLegendarySince>date)throw new ArgumentException("Future historic date.");
        // Unknown pregame tenure is not fabricated; qualification begins at initialization until history is approved.
        c=c with {Consumed=consumed,LegendarySince=c.Rating==GimmickClass.Legendary?knownLegendarySince??date:null};
        ValidateCharacter(c);
        return state with {Active=c,LastDebut=knownDebut,QualifyingShows=new HashSet<int>()};
    }
    public static ContractGimmickState Plan(ContractGimmickState state,PlannedGimmick plan,bool authorized)
    {
        PreserveSaved(state);
        if(!authorized||plan.ActionUID<=0||plan.CharacterUID<=0||string.IsNullOrWhiteSpace(plan.Name)||
            plan.IdeaUID is <=0||state.ProcessedActions.Contains(plan.ActionUID)||state.Active?.CharacterUID==plan.CharacterUID||
            plan.Returning!=state.Previous.Any(x=>x.CharacterUID==plan.CharacterUID)||plan.Returning&&plan.IdeaUID.HasValue)
            throw new InvalidOperationException("Invalid or unauthorized planned gimmick.");
        _=GimmickRules.Definition(plan.Basis);
        return state with {Planned=plan};
    }
    public static ContractGimmickState Cancel(ContractGimmickState state)=>state with {Planned=null};
    private static GimmickChange Unchanged(ContractGimmickState s)=>new(s,false,false,false);
    private static GimmickChange Changed(ContractGimmickState before,ContractGimmickState after,int? idea=null)=>
        new(after,true,before.Active?.Rating!=after.Active?.Rating,before.Active?.Status!=after.Active?.Status,idea);
    private static HashSet<int> Add(IReadOnlySet<int> set,int id)=>new HashSet<int>(set){id};
    private static void Completed(ContractGimmickState state,ScheduledShow show)
    {
        if(show.CompanyUID!=state.CompanyUID||show.ScheduleUID<=0||show.Status!=ScheduledShowStatus.Completed)
            throw new InvalidOperationException("Use an authoritative completed show in the contracted company.");
    }
    private static ContractGimmickState Activate(ContractGimmickState state,GimmickCharacter next,int action,DateOnly date)
    {
        var history=state.Previous.Where(x=>x.CharacterUID!=next.CharacterUID).ToList();
        if(state.Active is not null)
        {
            if(date<state.Active.Debuted)throw new InvalidOperationException("Invalid debut order.");
            history.Add(state.Active with {Retired=date});
        }
        return state with {Active=next,Previous=history.AsReadOnly(),Planned=null,LastDebut=date,ProcessedActions=Add(state.ProcessedActions,action)};
    }
    public static GimmickChange Debut(ContractGimmickState state,int action,ScheduledShow show,bool appearedOnscreen,bool authorized,
        IReadOnlyDictionary<GimmickSkill,decimal> skills,decimal product,IReadOnlySet<int> attributes,bool substantiallyDifferentFromSignature,
        CreativeDeployment? idea,decimal promotionPoints,Func<decimal> variation,Func<GimmickClass,decimal> lifespan,Func<GimmickClass,GimmickTraits> traits)
    {
        PreserveSaved(state);if(state.ProcessedActions.Contains(action))return Unchanged(state);Completed(state,show);
        var plan=state.Planned;
        if(!appearedOnscreen||!authorized||plan is null||plan.ActionUID!=action||plan.Returning||plan.IdeaUID!=idea?.Idea.UID)
            throw new InvalidOperationException("Actual authorized planned debut required.");
        decimal points=GimmickRules.IdeaPoints(idea,state.CompanyUID,action,state.WorkerUID,show.ShowDate);
        decimal score=GimmickRules.Initial(plan.Basis,skills,product,attributes,substantiallyDifferentFromSignature,points,
            GimmickRules.DebutPenalty(state.LastDebut,show.ShowDate),promotionPoints,variation());
        var next=NewCharacter(plan.CharacterUID,new(plan.Name,plan.Basis),score,show.ShowDate,lifespan,traits);
        // Month attribution across a midmonth switch is pending; caller must resolve it before processing month.
        return Changed(state,Activate(state,next,action,show.ShowDate),plan.IdeaUID) with {NewCharacterDebut=true};
    }
    public static GimmickChange Return(ContractGimmickState state,int action,ScheduledShow show,bool appearedOnscreen,bool authorized,
        Func<GimmickCharacter,DateOnly,DateOnly?> resolveCooldown,Func<DateOnly?,DateOnly,DateOnly?> resolveFrequencyHistory)
    {
        PreserveSaved(state);if(state.ProcessedActions.Contains(action))return Unchanged(state);Completed(state,show);
        var p=state.Planned;
        if(!appearedOnscreen||!authorized||p is null||p.ActionUID!=action||!p.Returning||p.IdeaUID.HasValue)throw new InvalidOperationException("Actual authorized revival required.");
        var old=state.Previous.Single(x=>x.CharacterUID==p.CharacterUID);
        if(p.Basis!=old.Basis)throw new InvalidOperationException("A revived character retains its basis.");
        var date=show.ShowDate;var restored=old with {Name=p.Name,Consumed=old.Consumed*(1m-GimmickRules.ReturnRecovery(old.Retired!.Value,date)),
            Debuted=date,Retired=null,AdjustmentAvailable=resolveCooldown(old,date),LegendarySince=old.Rating==GimmickClass.Legendary?date:null};
        return Changed(state,Activate(state,restored,action,date) with {LastDebut=resolveFrequencyHistory(state.LastDebut,date)});
    }
    private static GimmickCharacter Reclassify(GimmickCharacter c,decimal score,DateOnly date,Func<GimmickClass,decimal,decimal> newLifespan)
    {
        if(date<c.Debuted)throw new InvalidOperationException("Invalid development date.");
        decimal value=Math.Clamp(score,0m,100m);var rating=GimmickRules.Classify(value);
        if(rating==c.Rating)return c with {Effectiveness=value};
        decimal life=GimmickRules.CheckLifespan(rating,newLifespan(rating,c.Lifespan));
        return c with {Effectiveness=value,Lifespan=life,Consumed=c.Consumed/c.Lifespan*life,LegendarySince=rating==GimmickClass.Legendary?date:null};
    }
    public static GimmickAdjustmentResult Adjust(ContractGimmickState state,int action,DateOnly date,GimmickAdjustment level,
        decimal acting,decimal charisma,IReadOnlySet<int> ids,bool authorized,Func<decimal> roll,Func<GimmickClass,decimal,decimal> newLifespan)
    {
        PreserveSaved(state);
        if(state.ProcessedActions.Contains(action))return new(Unchanged(state),false,false);
        var c=state.Active??throw new InvalidOperationException("No active character.");
        if(action<=0||!authorized||date<c.Debuted||c.AdjustmentAvailable>date)throw new InvalidOperationException("Adjustment unavailable.");
        var terms=GimmickRules.Adjustment(level);
        bool success=GimmickRules.Roll(GimmickRules.AdjustmentChance(level,acting,charisma,c.Basis,ids),roll());
        bool removed=success&&c.Traits.Disadvantage.HasValue&&GimmickRules.Roll(terms.RemoveDisadvantagePercent,roll());
        var next=success?c with {Consumed=c.Consumed*(1m-terms.Recovery),Traits=removed?c.Traits with {Disadvantage=null}:c.Traits}:
            Reclassify(c,c.Effectiveness+terms.FailurePoints,date,newLifespan);
        next=next with {AdjustmentAvailable=date.AddMonths(terms.CooldownMonths)};
        return new(Changed(state,state with {Active=next,ProcessedActions=Add(state.ProcessedActions,action)}),success,removed);
    }
    public static GimmickChange RetainTurn(ContractGimmickState state,int action,ScheduledShow show,GimmickAlignment alignment,
        GimmickClass reception,bool authorized)
    {
        PreserveSaved(state);if(state.ProcessedActions.Contains(action))return Unchanged(state);Completed(state,show);
        var c=state.Active??throw new InvalidOperationException("No active character.");
        if(action<=0||!authorized||alignment==state.Alignment||!Enum.IsDefined(alignment)||show.ShowDate<c.Debuted)throw new InvalidOperationException("Invalid turn.");
        _=GimmickRules.TurnPenalty(state.LastTurn,show.ShowDate);
        return Changed(state,state with {Alignment=alignment,LastTurn=show.ShowDate,
            Active=c with {Consumed=c.Consumed*(1m-GimmickRules.TurnRecovery(reception))},ProcessedActions=Add(state.ProcessedActions,action)}) with {CompletedTurnReception=reception};
    }
    // For adjust/change turns apply the actual adjustment/debut plan first, then update alignment in the same transaction.
    // No ordinary reception freshness benefit. Never call for a merely planned or failed-to-execute change.
    public static GimmickChange FinishOtherTurn(ContractGimmickState before,GimmickChange executed,int action,ScheduledShow show,
        GimmickAlignment alignment,GimmickTurnOption option,bool authorized,GimmickClass? completedReception=null)
    {
        Completed(before,show);
        if(!executed.Applied||!authorized||option is not (GimmickTurnOption.Adjust or GimmickTurnOption.Change)||
            before.ProcessedActions.Contains(action)||!executed.State.ProcessedActions.Contains(action)||
            executed.State.ContractUID!=before.ContractUID||alignment==before.Alignment||!Enum.IsDefined(alignment)||
            (option==GimmickTurnOption.Adjust&&before.Active?.CharacterUID!=executed.State.Active?.CharacterUID)||
            (option==GimmickTurnOption.Change&&before.Active?.CharacterUID==executed.State.Active?.CharacterUID))throw new InvalidOperationException("Invalid completed turn.");
        _=GimmickRules.TurnPenalty(before.LastTurn,show.ShowDate);
        if(completedReception.HasValue)_=GimmickRules.TurnRecovery(completedReception.Value);
        return Changed(before,executed.State with {Alignment=alignment,LastTurn=show.ShowDate},executed.ConsumedIdeaUID) with
            {NewCharacterDebut=executed.NewCharacterDebut,CompletedTurnReception=completedReception};
    }
    public static GimmickChange CompleteShow(ContractGimmickState state,ScheduledShow show,int actualCharacterUID,bool onscreen,bool unbroadcastHouse,
        IReadOnlyList<GimmickDevelopmentComparison> comparisons,IReadOnlySet<int> ids,Func<decimal,decimal> fractionalPolicy,
        Func<IReadOnlyList<decimal>,GimmickCharacter,IReadOnlySet<int>,decimal> mixedDevelopment,
        Func<GimmickClass,decimal,decimal> newLifespan,Func<decimal,decimal,decimal,decimal>? combineDevelopment=null)
    {
        PreserveSaved(state);Completed(state,show);
        if(state.DevelopedShows.Contains(show.ScheduleUID))return Unchanged(state);
        var c=state.Active??throw new InvalidOperationException("No active character.");
        if(c.CharacterUID!=actualCharacterUID||show.ShowDate<c.Debuted||state.LastProcessedMonth.HasValue&&show.ShowDate<=state.LastProcessedMonth.Value||
            comparisons.Any(x=>x.SegmentUID<=0||x.ActualCrowd is <0m or >100m||x.ExpectedCrowd is <0m or >100m)||
            comparisons.Select(x=>x.SegmentUID).Distinct().Count()!=comparisons.Count||!onscreen&&comparisons.Count>0)
            throw new InvalidOperationException("Use authoritative single-character eligible comparison snapshots.");
        var values=comparisons.Select(x=>GimmickRules.SegmentDevelopment(x.ActualCrowd-x.ExpectedCrowd,fractionalPolicy)).ToArray();
        decimal delta=values.Length==0?0m:values.Any(v=>v<0m)&&values.Any(v=>v>0m)?mixedDevelopment(values,c,ids):
            GimmickRules.ModifyDevelopment(values.Average(),c.Rating,c.Basis,ids,c.Traits,combineDevelopment);
        var next=Reclassify(c,c.Effectiveness+delta,show.ShowDate,newLifespan);
        return Changed(state,state with {Active=next,DevelopedShows=Add(state.DevelopedShows,show.ScheduleUID),
            QualifyingShows=onscreen&&!unbroadcastHouse?Add(state.QualifyingShows,show.ScheduleUID):state.QualifyingShows});
    }
    public static GimmickChange EndMonth(ContractGimmickState state,DateOnly monthEnd,bool signature,
        bool completeSingleCharacterMonth,Func<decimal,decimal,decimal,decimal> combine)
    {
        PreserveSaved(state);
        if(monthEnd.Day!=DateTime.DaysInMonth(monthEnd.Year,monthEnd.Month))throw new ArgumentException("Use calendar month end.");
        if(state.LastProcessedMonth==monthEnd)return Unchanged(state);
        if(state.LastProcessedMonth>monthEnd||state.LastProcessedMonth.HasValue&&new DateOnly(state.LastProcessedMonth.Value.Year,state.LastProcessedMonth.Value.Month,1).AddMonths(1)!=new DateOnly(monthEnd.Year,monthEnd.Month,1)||
            !completeSingleCharacterMonth)throw new InvalidOperationException("Resolve skipped, partial or mixed-character month before processing.");
        var c=state.Active??throw new InvalidOperationException("No active character.");
        if(c.Debuted>new DateOnly(monthEnd.Year,monthEnd.Month,1))throw new InvalidOperationException("Partial debut month requires policy.");
        var next=c with {Consumed=c.Consumed+GimmickRules.Deterioration(state.QualifyingShows.Count,signature,c.Traits,combine)};
        return Changed(state,state with {Active=next,LastProcessedMonth=monthEnd,QualifyingShows=new HashSet<int>()});
    }
    public static bool SignatureEligible(GimmickCharacter c,DateOnly date)=>
        c.Retired is null&&c.Rating==GimmickClass.Legendary&&date>=c.Debuted.AddMonths(36)&&
        c.LegendarySince.HasValue&&date>=c.LegendarySince.Value.AddMonths(12);
    public static GimmickSignatureResult Recognize(GimmickSignatureState signature,ContractGimmickState contract,DateOnly date,bool hasAttribute462)
    {
        if(signature.WorkerUID!=contract.WorkerUID)throw new ArgumentException("Worker identity mismatch.");
        var c=contract.Active;
        if(c is null||!SignatureEligible(c,date)||signature.RecognizedCharacterUIDs.Contains(c.CharacterUID))return new(signature,false,false);
        return new(signature with {RecognizedCharacterUIDs=Add(signature.RecognizedCharacterUIDs,c.CharacterUID)},true,!hasAttribute462);
    }
    public static bool IsRecognized(GimmickSignatureState signature,int worker,int character)=>signature.WorkerUID==worker&&signature.RecognizedCharacterUIDs.Contains(character);
}
