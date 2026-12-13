namespace PWR.Gameplay.Ratings;

public enum MatchAim : byte { Regular=0,WorkCrowd,CalmCrowd,WildBrawl,HighSpots,TechnicalMasterclass,Comedy,Storytelling,Mayhem,CarCrash,StealShow,Spectacle,Epic,DreamMatch,OnceInALifetime }
public enum AimOutcome { Success,PlacementFailure,ExecutionFailure }
public enum MatchRule : byte { OneFall=1,TwoOfThreeFalls,MostFalls,Elimination,TotalElimination }
public enum EntranceType : byte { Regular=1,Timed=2 }
public enum FinishType { Clean,Tainted,Cheap }
public enum VictoryCondition { Pinfall,Submission,CountOut,Disqualification,TimeLimit,Stoppage,TableBreak,ItemRetrieval,CageEscape,ThrowFromRing,FirstBlood,TrapWithinItem,Strip,TenCount,TenCountFollowingPinfall,ThrowFromScaffold,KnockOut,SetOnFire,TouchEachCorner,Surrender,JudgesDecision,CrossFinishLine }
public enum ExactFinish { Pinfall,FlashPinfall,Submission,TenCount,Stoppage,KnockOut,CountOut,IntentionalCountOut,Disqualification,IntentionalDisqualification,RageDisqualification,InjuryStoppage,KayfabeInjuryFinish,ManagerInterference,OutsideInterference,BotchedInterference,DistractionFinish,SportsEntertainment,DustyCountOut,DustyDisqualification,ScrewyReferee,UnanimousDecision,MajorityDecision,SplitDecision,DoublePinfall,DoubleCountOut,DoubleDisqualification,TimeLimitDraw,DoubleStoppage,DoubleTenCount,DoubleKnockOut,DrawDecision,TableBreak,ItemRetrieval,CageEscape,ThrowFromRing,FirstBlood,TrapWithinItem,Strip,TenCountFollowingPinfall,ThrowFromScaffold,SetOnFire,TouchEachCorner,Surrender,CrossFinishLine }
public sealed record FinishSelection(ExactFinish Exact,FinishType? Type,VictoryCondition Condition,int? WinningSide,
    int? ResponsibleWorkerUID=null,int? AffectedWorkerUID=null,int? InjuryUID=null,int? KayfabeRecoveryDays=null);
public sealed record MatchNotes(bool OpenMatch=false,bool CallInRing=false,bool Script=false,bool AllOut=false,bool SlowBuild=false,
    bool Overbook=false,bool BanSpinal=false,bool BanHighRisk=false,bool AllowSpinal=false,bool AllowHighRisk=false,
    bool LuchaDeApuesta=false,bool CrazyBump=false,bool StuntBump=false,bool DisableTournamentCheck=false,
    bool ScrewjobPinfall=false,bool ScrewjobSubmission=false);
public sealed record SpecialMatchWorker(int WorkerUID,bool MajorStar,decimal WorldwidePopularity,decimal HallOfImmortalsProgress,bool Inducted);
public sealed record SinglesEncounter(int Worker1,int Worker2,DateOnly Date);
public sealed record AimEvaluation(MatchAim Aim,AimOutcome Outcome,decimal Ability,decimal StartingHeat);
public static class MatchBookingRules
{
    // TODO(PWR-MR-07): Connect existing Match Type structure/conditions/finish codes and injury/creative interaction.
    // TODO(PWR-MR-08): Finalize Match Aim aggregation, placement/failure, special match history and expectations.
    // TODO(PWR-MR-09): Integrate external involvement, extras, actual worker objections, title/tournament/storyline effects.
    public static IReadOnlyList<int> TeamSizes(int code)=>Array.AsReadOnly(code switch
    {
        >=1 and <=6=>new[]{code,code},>=7 and <=14=>Enumerable.Repeat(1,code-4).ToArray(),
        >=15 and <=18=>Enumerable.Repeat(2,code-12).ToArray(),>=19 and <=20=>Enumerable.Repeat(3,code-16).ToArray(),
        21=>new[]{1,2},22=>new[]{1,3},23=>new[]{1,4},24=>new[]{2,3},25=>new[]{2,4},26=>new[]{3,4},
        >=27 and <=67=>Enumerable.Repeat(1,code-17).ToArray(),_=>throw new ArgumentOutOfRangeException(nameof(code))
    });
    public static bool IsBattleRoyal(int code)=>code is >=27 and <=67;
    public static bool IsTag(int code)=>TeamSizes(code).Any(s=>s>1);
    public static void ValidateStructure(int code,IReadOnlyList<MatchWorker> workers)
    {
        if(workers.Any(w=>w.UID<=0||w.Side<=0||!w.Available)||workers.Select(w=>w.UID).Distinct().Count()!=workers.Count||
            !TeamSizes(code).OrderBy(x=>x).SequenceEqual(workers.GroupBy(w=>w.Side).Select(g=>g.Count()).OrderBy(x=>x)))
            throw new InvalidOperationException("Participants do not match the existing Match Type structure.");
    }
    public static MatchNotes EffectiveNotes(MatchAim aim,MatchNotes n)=>n with
    {AllOut=n.AllOut||aim is MatchAim.WildBrawl or MatchAim.CarCrash or MatchAim.StealShow,Overbook=n.Overbook||aim==MatchAim.Mayhem};
    public static void ValidateNotes(MatchNotes n,MatchAim aim,IReadOnlyDictionary<int,IndividualFocus> focus)
    {
        if(n.OpenMatch&&focus.Values.Any(f=>f.Domination||f.Burial)||n.CallInRing&&n.Script||
            n.AllOut&&(n.SlowBuild||aim==MatchAim.CalmCrowd)||n.BanSpinal&&n.AllowSpinal||n.BanHighRisk&&n.AllowHighRisk||
            focus.Values.Count(f=>f.Domination)>1||n.ScrewjobPinfall&&n.ScrewjobSubmission)
            throw new InvalidOperationException("Incompatible Road Agent Notes.");
    }
    public static bool IsDraw(ExactFinish f)=>f is ExactFinish.DoublePinfall or ExactFinish.DoubleCountOut or
        ExactFinish.DoubleDisqualification or ExactFinish.TimeLimitDraw or ExactFinish.DoubleStoppage or
        ExactFinish.DoubleTenCount or ExactFinish.DoubleKnockOut or ExactFinish.DrawDecision;
    private static VictoryCondition? RequiredCondition(ExactFinish f)=>f switch
    {
        ExactFinish.Pinfall or ExactFinish.FlashPinfall or ExactFinish.DoublePinfall=>VictoryCondition.Pinfall,
        ExactFinish.Submission=>VictoryCondition.Submission,ExactFinish.TenCount or ExactFinish.DoubleTenCount=>VictoryCondition.TenCount,
        ExactFinish.Stoppage or ExactFinish.DoubleStoppage or ExactFinish.InjuryStoppage=>VictoryCondition.Stoppage,
        ExactFinish.KnockOut or ExactFinish.DoubleKnockOut=>VictoryCondition.KnockOut,
        ExactFinish.CountOut or ExactFinish.IntentionalCountOut or ExactFinish.DustyCountOut or ExactFinish.DoubleCountOut=>VictoryCondition.CountOut,
        ExactFinish.Disqualification or ExactFinish.IntentionalDisqualification or ExactFinish.RageDisqualification or ExactFinish.DustyDisqualification or ExactFinish.DoubleDisqualification=>VictoryCondition.Disqualification,
        ExactFinish.TimeLimitDraw=>VictoryCondition.TimeLimit,
        ExactFinish.UnanimousDecision or ExactFinish.MajorityDecision or ExactFinish.SplitDecision or ExactFinish.DrawDecision=>VictoryCondition.JudgesDecision,
        ExactFinish.TableBreak=>VictoryCondition.TableBreak,ExactFinish.ItemRetrieval=>VictoryCondition.ItemRetrieval,
        ExactFinish.CageEscape=>VictoryCondition.CageEscape,ExactFinish.ThrowFromRing=>VictoryCondition.ThrowFromRing,
        ExactFinish.FirstBlood=>VictoryCondition.FirstBlood,ExactFinish.TrapWithinItem=>VictoryCondition.TrapWithinItem,
        ExactFinish.Strip=>VictoryCondition.Strip,ExactFinish.TenCountFollowingPinfall=>VictoryCondition.TenCountFollowingPinfall,
        ExactFinish.ThrowFromScaffold=>VictoryCondition.ThrowFromScaffold,ExactFinish.SetOnFire=>VictoryCondition.SetOnFire,
        ExactFinish.TouchEachCorner=>VictoryCondition.TouchEachCorner,ExactFinish.Surrender=>VictoryCondition.Surrender,
        ExactFinish.CrossFinishLine=>VictoryCondition.CrossFinishLine,_=>null
    };
    public static bool CompatibleFinish(FinishSelection f,IReadOnlySet<VictoryCondition> allowed,Func<FinishSelection,bool> specialCompatibility)
    {
        if(!Enum.IsDefined(f.Exact)||!Enum.IsDefined(f.Condition)||!allowed.Contains(f.Condition)||
            RequiredCondition(f.Exact) is {} condition&&condition!=f.Condition)return false;
        if(IsDraw(f.Exact))return f.WinningSide is null&&f.Type is null;
        if(f.WinningSide is not >0||f.Type is null||!Enum.IsDefined(f.Type.Value))return false;
        return f.Exact switch
        {
            ExactFinish.CountOut or ExactFinish.IntentionalCountOut or ExactFinish.Disqualification or ExactFinish.IntentionalDisqualification or
            ExactFinish.RageDisqualification or ExactFinish.DustyCountOut or ExactFinish.DustyDisqualification=>f.Type==FinishType.Cheap,
            ExactFinish.ManagerInterference or ExactFinish.OutsideInterference or ExactFinish.BotchedInterference or ExactFinish.DistractionFinish=>
                f.Type==FinishType.Tainted&&f.ResponsibleWorkerUID is >0,
            ExactFinish.ScrewyReferee=>f.Type is FinishType.Tainted or FinishType.Cheap,
            ExactFinish.UnanimousDecision or ExactFinish.MajorityDecision or ExactFinish.SplitDecision=>f.Type==FinishType.Clean,
            ExactFinish.SportsEntertainment=>true,
            ExactFinish.InjuryStoppage or ExactFinish.KayfabeInjuryFinish=>specialCompatibility(f),
            _=>f.Type is FinishType.Clean or FinishType.Tainted
        };
    }
    public static decimal ResultProgressionFactor(FinishSelection f)=>(f.Type switch
    {null=>1m,FinishType.Clean=>1m,FinishType.Tainted=>.75m,FinishType.Cheap=>.25m,_=>throw new ArgumentOutOfRangeException(nameof(f))})*
        (f.Exact==ExactFinish.FlashPinfall?.90m:1m);
    public static decimal Contradiction(FinishSelection finish,IReadOnlyList<MatchWorker> workers,
        IReadOnlyDictionary<int,IndividualFocus> focus)
    {
        var penalties=new List<decimal>{0m};
        foreach(var w in workers)
        {
            var f=focus.GetValueOrDefault(w.UID,new());bool wins=w.Side==finish.WinningSide;
            if(f.Domination)
            {
                if(!finish.WinningSide.HasValue)penalties.Add(.10m);
                else if(!wins)penalties.Add(finish.Type==FinishType.Tainted?.05m:.10m);
                if(finish.Exact is ExactFinish.FlashPinfall or ExactFinish.MajorityDecision)penalties.Add(.05m);
                if(finish.Exact==ExactFinish.SplitDecision)penalties.Add(.10m);
            }
            if(f.KeepStrong&&!wins&&finish.Type==FinishType.Clean)penalties.Add(.05m);
            if(f.Burial&&wins&&finish.Type==FinishType.Clean)penalties.Add(.15m);
        }
        return penalties.Max();
    }
    public static bool SpecialEligibility(MatchAim aim,int structure,IReadOnlyList<SpecialMatchWorker> workers,
        IEnumerable<SinglesEncounter> history,DateOnly date)
    {
        if(aim is not (MatchAim.DreamMatch or MatchAim.OnceInALifetime))return true;
        if(structure!=1||workers.Count!=2||workers.Select(w=>w.WorkerUID).Distinct().Count()!=2||
            workers.Any(w=>!w.MajorStar||MatchWorkerRules.Score(w.WorldwidePopularity)<50m))return false;
        var ids=workers.Select(w=>w.WorkerUID).ToHashSet();
        var encounters=history.Where(h=>h.Worker1!=h.Worker2&&ids.Contains(h.Worker1)&&ids.Contains(h.Worker2)&&h.Date<=date);
        return aim==MatchAim.DreamMatch?!encounters.Any(h=>h.Date>=date.AddYears(-2)):
            !encounters.Any()&&workers.All(w=>w.Inducted||MatchWorkerRules.Score(w.HallOfImmortalsProgress)>=75m);
    }
    public static decimal AimAbility(MatchAim aim,MatchWorker w,IReadOnlySet<PrimarySkill> applicable)
    {
        decimal P(PrimarySkill s)=>MatchWorkerRules.Score(w.Primary[s]);
        return aim switch
        {
            MatchAim.WorkCrowd=>.60m*w.Charisma+.25m*w.Psychology+.15m*w.Acting,
            MatchAim.CalmCrowd=>.60m*w.Psychology+.25m*w.Selling+.15m*w.Experience,
            MatchAim.WildBrawl=>.70m*P(PrimarySkill.Brawling)+.30m*w.Psychology,
            MatchAim.HighSpots=>.65m*P(PrimarySkill.Aerial)+.20m*w.Athleticism+.15m*w.Psychology,
            MatchAim.TechnicalMasterclass=>.70m*P(PrimarySkill.Technical)+.20m*w.Psychology+.10m*w.Basics,
            MatchAim.Comedy=>.50m*w.Charisma+.40m*w.Acting+.10m*w.Psychology,
            MatchAim.Storytelling=>.50m*w.Psychology+.30m*w.Acting+.20m*w.Selling,
            MatchAim.Mayhem=>.40m*w.Psychology+.30m*w.Acting+.20m*w.Basics+.10m*w.Charisma,
            MatchAim.CarCrash=>.35m*P(PrimarySkill.Flashiness)+.25m*P(PrimarySkill.Hardcore)+.20m*w.Athleticism+.20m*w.Psychology,
            MatchAim.StealShow=>.50m*MatchWorkerRules.WrestlingAbility(w,applicable)+.30m*w.Psychology+.20m*w.Basics,
            MatchAim.Spectacle=>.40m*w.Psychology+.30m*w.StarQuality+.20m*w.Charisma+.10m*w.Acting,
            MatchAim.Epic=>.40m*w.Psychology+.30m*MatchWorkerRules.WrestlingAbility(w,applicable)+.20m*w.Selling+.10m*w.Basics,
            _=>throw new ArgumentOutOfRangeException(nameof(aim))
        };
    }
    public static AimEvaluation EvaluateAim(MatchAim aim,IReadOnlyList<MatchWorker> workers,IReadOnlySet<PrimarySkill> applicable,
        decimal heat,bool crowdManagement,decimal minutes,decimal companyPopularity,bool specialEligible,
        Func<MatchAim,IReadOnlyList<decimal>,decimal> aggregate,Func<MatchAim,decimal,bool> durationPolicy,
        Func<MatchAim,decimal,bool> workCrowdPlacement)
    {
        if(!Enum.IsDefined(aim)||workers.Count==0||minutes<=0m)throw new ArgumentException("Invalid match aim.");
        heat=crowdManagement?MatchWorkerRules.Score(heat):50m;
        if(aim==MatchAim.Regular)return new(aim,AimOutcome.Success,0m,heat);
        if(aim is MatchAim.DreamMatch or MatchAim.OnceInALifetime)
        {
            if(!specialEligible)throw new InvalidOperationException("Special match eligibility not satisfied.");
            return new(aim,durationPolicy(aim,minutes)?AimOutcome.Success:AimOutcome.ExecutionFailure,0m,
                crowdManagement?MatchWorkerRules.Clamp(heat+20m):50m);
        }
        var (minimumHeat,required)=aim switch
        {
            MatchAim.WorkCrowd=>(0,60),MatchAim.CalmCrowd=>(71,70),
            MatchAim.WildBrawl or MatchAim.HighSpots=>(60,65),MatchAim.TechnicalMasterclass=>(31,70),
            MatchAim.Comedy or MatchAim.Storytelling=>(0,65),MatchAim.Mayhem=>(51,60),MatchAim.CarCrash=>(66,65),
            MatchAim.StealShow=>(60,75),MatchAim.Spectacle or MatchAim.Epic=>(70,75),_=>throw new ArgumentOutOfRangeException(nameof(aim))
        };
        if(crowdManagement&&(heat<minimumHeat||aim==MatchAim.WorkCrowd&&!workCrowdPlacement(aim,heat)))
            return new(aim,AimOutcome.PlacementFailure,0m,heat);
        decimal ability=MatchWorkerRules.Score(aggregate(aim,workers.Select(w=>AimAbility(aim,w,applicable)).ToArray()));
        bool additional=(aim!=MatchAim.CarCrash||workers.Any(w=>w.Psychology>=70m))&&
            (aim is not (MatchAim.Spectacle or MatchAim.Epic)||workers.Any(w=>w.Psychology>=80m)&&workers.Average(w=>w.Popularity)>=companyPopularity);
        return new(aim,ability>=required&&additional&&durationPolicy(aim,minutes)?AimOutcome.Success:AimOutcome.ExecutionFailure,ability,heat);
    }
}
