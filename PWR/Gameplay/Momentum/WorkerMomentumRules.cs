using PWR.Gameplay.Ratings;
using PWR.Gameplay.CommercialPartnerships;
using PWR.Gameplay.Storylines;
using PWR.Gameplay.CompanyPopularity;
using PWR.Gameplay.Gimmicks;

namespace PWR.Gameplay.Momentum;

// Semantic classifications only: never interpret legacy editor ordinal as a score/new code.
public enum MomentumClass { IceCold,VeryCold,Cold,CoolingDown,Lukewarm,Neutral,WarmingUp,Hot,RedHot,WhiteHot }
public enum BookingOutcome { Neutral,ExtremelyPositive,VeryPositive,Positive,Negative,VeryNegative,ExtremelyNegative }
public enum MomentumMatchResult { Victory,Defeat,Draw,NoContest }
public enum MomentumTitleResult { Won,Defended,Lost }
public sealed record MomentumTitleOutcome(decimal Prestige,MomentumTitleResult Result);
public sealed record MomentumComponents(decimal Result,decimal Performance,decimal Championship,decimal FinalBossBonus);
public static class WorkerMomentumRules
{
    // TODO(PWR-WM-01): Legacy conversion and Random initialization supplied; no new stored IDs.
    // TODO(PWR-WM-02): Existing Crowd band preserved; reconcile fractional label/STM and LTM gap boundaries.
    // TODO(PWR-WM-05): Actual opposition identities and equal-Perception balance.
    // TODO(PWR-WM-06): Component-level focus/finish/title/Final Boss combination.
    // TODO(PWR-WM-07): Reduced/multipart angle outcomes.
    // TODO(PWR-WM-08): Unusual title results and multiple titles.
    // TODO(PWR-WM-09): Missing Fan Success and outside-show posting.
    // TODO(PWR-WM-10): Turn Reception, stacking, successful development and reset edge cases.
    public static decimal Score(decimal score)=>MatchWorkerRules.Score(score);
    public static MomentumClass Classify(decimal score)=>(MomentumClass)MatchWorkerRules.Band(score);
    public static decimal StartingScore(MomentumClass classification)=>Enum.IsDefined(classification)?5m+10m*(int)classification:throw new ArgumentOutOfRangeException(nameof(classification));
    public static string Label(MomentumClass c)=>c switch
    {
        MomentumClass.IceCold=>"Ice Cold",MomentumClass.VeryCold=>"Very Cold",MomentumClass.CoolingDown=>"Cooling Down",
        MomentumClass.WarmingUp=>"Warming Up",MomentumClass.RedHot=>"Red Hot",MomentumClass.WhiteHot=>"White Hot",
        MomentumClass.Cold=>"Cold",MomentumClass.Lukewarm=>"Lukewarm",MomentumClass.Neutral=>"Neutral",MomentumClass.Hot=>"Hot",
        _=>throw new ArgumentOutOfRangeException(nameof(c))
    };
    public static decimal Outcome(BookingOutcome outcome)=>outcome switch
    {BookingOutcome.ExtremelyPositive=>15m,BookingOutcome.VeryPositive=>10m,BookingOutcome.Positive=>5m,BookingOutcome.Neutral=>0m,
        BookingOutcome.Negative=>-5m,BookingOutcome.VeryNegative=>-10m,BookingOutcome.ExtremelyNegative=>-15m,_=>throw new ArgumentOutOfRangeException(nameof(outcome))};
    public static decimal AdvanceLongTerm(decimal stm,decimal ltm,Func<decimal,decimal> fractionalGap)
    {
        decimal gap=Score(stm)-Score(ltm),abs=Math.Abs(gap);
        decimal move=abs<=5m?0m:abs<=10m?1m:abs<=20m?2m:abs<=30m?3m:abs<=40m?4m:5m;
        if(abs>5m&&abs<6m||abs>10m&&abs<11m||abs>20m&&abs<21m||abs>30m&&abs<31m||abs>40m&&abs<41m)
        {
            move=fractionalGap(abs);
            if(move is <0m or >5m||move!=decimal.Truncate(move))throw new InvalidOperationException("Resolve fractional gap within approved movement bands.");
        }
        return Math.Clamp(ltm+Math.Sign(gap)*Math.Min(abs,move),0m,100m);
    }
    public static decimal OpponentPoints(MomentumMatchResult result,WorldwidePerception opponent)
    {
        if(!Enum.IsDefined(opponent)||!Enum.IsDefined(result))throw new ArgumentOutOfRangeException();
        return result switch
        {
            MomentumMatchResult.Victory=>new[]{2m,4m,5m,8m,10m}[(int)opponent],
            MomentumMatchResult.Defeat=>new[]{-10m,-8m,-5m,-4m,-2m}[(int)opponent],_=>0m
        };
    }
    public static decimal ResultPoints(MomentumMatchResult result,IReadOnlyList<WorldwidePerception> opposition,FinishSelection finish,IndividualFocus focus)
    {
        if(!Enum.IsDefined(result))throw new ArgumentOutOfRangeException(nameof(result));
        bool won=result==MomentumMatchResult.Victory,draw=result is MomentumMatchResult.Draw or MomentumMatchResult.NoContest;
        MatchWorkerRules.ValidateFocus(focus,won,draw);
        if(draw)return 0m;
        if(!finish.WinningSide.HasValue||opposition.Count==0)throw new InvalidOperationException("Use actual result and eligible opposition.");
        decimal points=opposition.Average(o=>OpponentPoints(result,o))*MatchBookingRules.ResultProgressionFactor(finish);
        var f=MatchWorkerRules.Progression(focus);
        return points>0m?points*(focus.Burial?0m:f.MomentumGain)*(focus.Domination&&won?1.50m:1m):
            points*f.MomentumLoss*(focus.Burial?2m:1m);
    }
    public static decimal Performance(decimal? value)
    {
        if(!value.HasValue)return 0m;
        return Score(value.Value) switch {<20m=>-5m,<30m=>-4m,<40m=>-3m,<50m=>-2m,<60m=>0m,<70m=>1m,<80m=>2m,<90m=>3m,<95m=>4m,_=>5m};
    }
    public static decimal Championship(MomentumTitleOutcome title)
    {
        decimal p=Score(title.Prestige) switch {<20m=>1m,<40m=>2m,<60m=>3m,<80m=>5m,<90m=>8m,_=>10m};
        return title.Result switch {MomentumTitleResult.Won=>p,MomentumTitleResult.Defended=>p*.50m,MomentumTitleResult.Lost=>-p,_=>throw new ArgumentOutOfRangeException()};
    }
    public static decimal StorylineAward(StorylineParticipant p,Func<StorylineParticipant,decimal> missingFanSuccess)
    {
        if(!p.FanSuccess.HasValue||p.FanSuccessSamples==0)return missingFanSuccess(p);
        decimal points=Score(p.FanSuccess.Value) switch {<20m=>-15m,<40m=>-10m,<60m=>0m,<80m=>5m,<90m=>10m,_=>15m};
        return points*(p.Role switch {ParticipantRole.Central=>1m,ParticipantRole.Major=>.75m,ParticipantRole.Supporting=>.50m,ParticipantRole.Minor=>.25m,_=>throw new ArgumentOutOfRangeException()});
    }
    public static decimal Turn(GimmickClass reception)=>reception switch
    {GimmickClass.Awful=>-15m,GimmickClass.Poor=>-10m,GimmickClass.Average=>0m,GimmickClass.VeryGood=>5m,GimmickClass.Great=>10m,GimmickClass.Legendary=>15m,_=>throw new ArgumentOutOfRangeException()};
    public static bool Reboot(decimal ltm,GimmickClass newRating)=>Classify(ltm)<MomentumClass.Neutral&&newRating is GimmickClass.Great or GimmickClass.Legendary;
    public static decimal PositiveTrait(decimal earned,GimmickTraits? traits)=>earned>0m&&traits is not null?earned*(1m+GimmickRules.TraitEffects(traits).PositiveMomentum):earned;
    public static decimal PopularityFactor(decimal stm,bool gain,bool enabled=true)
    {
        if(!enabled)return 1m;
        int band=MatchWorkerRules.Band(stm);
        return gain?new[]{.25m,.40m,.55m,.75m,.90m,1m,1.10m,1.20m,1.35m,1.50m}[band]:
            new[]{1.50m,1.35m,1.20m,1.10m,1m,1m,.90m,.80m,.65m,.50m}[band];
    }
    public static decimal ModifyPopularity(decimal earned,decimal preShowSTM,bool enabled=true)=>earned==0m?0m:earned*PopularityFactor(preShowSTM,earned>0m,enabled);
    public static int? ApathyThreshold(WorldwidePerception p)=>p switch
    {WorldwidePerception.Unknown=>null,WorldwidePerception.Recognisable=>20,WorldwidePerception.WellKnown=>16,WorldwidePerception.Star=>12,WorldwidePerception.MajorStar=>8,_=>throw new ArgumentOutOfRangeException()};
    public static decimal ApathyPenalty(int count,WorldwidePerception p)
    {
        if(count<0)throw new ArgumentOutOfRangeException(nameof(count));
        int? threshold=ApathyThreshold(p);
        if(!threshold.HasValue)return 0m;
        return (count-threshold.Value) switch {<=0=>0m,<=5=>-1m,<=10=>-2m,<=15=>-3m,_=>-5m};
    }
    public static bool AdvancesApathy(PopularityShowType type)=>type is PopularityShowType.ATelevision or PopularityShowType.RegularEvent or PopularityShowType.SpecialEvent or PopularityShowType.MajorEvent or PopularityShowType.FlagshipEvent;
    public static decimal ReturningScore(decimal previousLTM,DateOnly departure,DateOnly returnDate)
    {
        if(returnDate<departure)throw new ArgumentException("Return precedes departure.");
        decimal fraction=returnDate<departure.AddMonths(3)?1m:returnDate<departure.AddMonths(6)?.75m:returnDate<departure.AddMonths(12)?.50m:returnDate<departure.AddMonths(24)?.25m:0m;
        return 55m+(Score(previousLTM)-55m)*fraction;
    }
    public static decimal ReducedStaffPerformance(IEnumerable<decimal> eligibleIndividualRatings)
    {
        var ratings=eligibleIndividualRatings.Select(Score).ToArray();
        return ratings.Length==0?0m:Performance(ratings.Average())*.25m;
    }
}
