using PWR.Gameplay.Preferences;
using PWR.Gameplay.Morale;
using PWR.Gameplay.Momentum;
using PWR.Gameplay.Gimmicks;
using PWR.Gameplay.Attributes;
using PWR.Booking;
using PWR.Gameplay.Commentary;
using PWR.Gameplay.Management;
using PWR.Gameplay.Storylines;
using PWR.Gameplay.TagTeams;

namespace PWR.Gameplay.Ratings;

public enum MatchProductFeature { Traditional,Mainstream,Comedy,Cult,Risque,Modern,Realism,HyperRealism,Hardcore,LuchaLibre,Pure,Daredevil }
public sealed record ProductRatingWeights(decimal Wrestling,decimal Crowd,decimal MinimumMinutes);
public sealed record RatedParticipant(int WorkerUID,decimal Performance,decimal Crowd,decimal SurvivalSeconds);
public sealed record TagExperiencePair(int Worker1,int Worker2,decimal Experience);
public sealed record RatingModifier(string Name,decimal Fraction);
public sealed record CountdownMatchHypeContext(ScheduledShow Show,int ActualMatchUID,int AdvanceMatchUID,
    IReadOnlyList<MatchHype> Effects,IReadOnlySet<int> ConsumedAdvanceMatchUIDs);
public sealed record MatchRatingResult(int MatchUID,IReadOnlyList<PerformanceResult> Performances,IReadOnlyList<RatedParticipant> Participants,
    decimal WrestlingRating,decimal CrowdRating,decimal PreliminarySegmentRating,decimal SegmentRating,
    decimal StartingHeat,decimal EndingHeat,AimEvaluation Aim,StaffEvaluation Producer,RefereeEvaluation Referees,
    MatchCommentaryEvaluation Commentary,IReadOnlyList<ChemistryDiscovery> ChemistryDiscoveries,
    IReadOnlyList<RatingModifier> WrestlingModifiers,IReadOnlyList<RatingModifier> CrowdModifiers,
    IReadOnlyList<RatingModifier> SegmentModifiers,IReadOnlyList<string> Reports,CreativeDeployment? CreativeFinish,
    IReadOnlyDictionary<int,ProgressionFactors> Progression,decimal ResultProgressionFactor,
    FinishSelection OfficialFinish,FallResult? Falls,EliminationResult? Elimination);
public sealed record MatchRatingInput(int MatchUID,int CompanyUID,int Structure,MatchRule Rule,EntranceType Entrances,
    IReadOnlyList<MatchWorker> Workers,IReadOnlySet<PrimarySkill> ApplicableSkills,WrestlingStyle Style,
    decimal WrestlingMinutes,decimal SegmentMinutes,MatchAim Aim,MatchNotes Notes,IReadOnlyDictionary<int,IndividualFocus> Focus,
    FinishSelection Finish,IReadOnlySet<VictoryCondition> AllowedVictoryConditions,
    IReadOnlyDictionary<MatchProductFeature,int> ProductFeatures,ProducerStats Producer,RefereeStats Referee,RefereeStats? Replacement,
    decimal? OriginalRefereeMinutes,int PreviousGuestMatches,bool IsBroadcast,IReadOnlyList<CommentatorSkills> Commentators,
    IReadOnlyList<CommentaryExperienceEntry> CommentaryHistory,IReadOnlyList<ManagerStats> Managers,
    IReadOnlyList<TagExperiencePair> TagExperience,IReadOnlyDictionary<int,decimal> SurvivalSeconds,
    IReadOnlyList<Storyline> ApplicableStorylines,decimal CrowdHeat,bool CrowdManagement,decimal CompanyPopularity,
    bool SpecialAimEligible,bool AlignmentPenaltyApplies,IReadOnlyDictionary<int,decimal> EligibleExecutionPenalties,
    IReadOnlyDictionary<ChemistryKey,MatchChemistryLevel> EstablishedChemistry,IReadOnlySet<ChemistryKey> EvaluatedChemistry);
public sealed record MatchRatingPolicies(Func<decimal,decimal> Variation,Func<decimal> ChemistryRoll,
    Func<MatchWorker,decimal,decimal> ComfortableDuration,Func<MatchWorker,decimal,decimal> Morale,
    Func<decimal,IReadOnlyList<decimal>,decimal> IndividualCombination,
    Func<decimal,IReadOnlyList<decimal>,decimal> WrestlingCombination,Func<decimal,IReadOnlyList<decimal>,decimal> CrowdCombination,
    Func<MatchAim,IReadOnlyList<decimal>,decimal> AimAggregation,Func<MatchAim,decimal,bool> AimDuration,
    Func<MatchAim,decimal,bool> WorkCrowdPlacement,Func<AimEvaluation,decimal,decimal> UnresolvedHeatMovement,
    Func<FinishSelection,bool> SpecialFinishCompatibility,Func<MatchRatingInput,decimal> LongDominationCrowdPenalty,
    Func<MatchRatingInput,IReadOnlyList<RatingModifier>> AdditionalSegmentModifiers);

public static class MatchRatingRules
{
    // TODO(PWR-MR-10): Approve team experience overlap, modifier ordering/combination, long Domination and Product restrictions.
    // TODO(PWR-MR-11): Finalize regular/failure Crowd Heat movement, aim-specific adjustments and fractional bands.
    // TODO(PWR-MR-12): Integrate actual execution, creative consumption, injuries, history, Dirt Sheet and once-only postmatch effects.
    public static decimal HighestWeight(int participants,bool crowd)
    {
        if(participants<2)throw new ArgumentOutOfRangeException(nameof(participants));
        // 020B revises standard Crowd weighting to share Wrestling weighting.
        return participants>=9?1m/participants:.80m-.10m*(participants-2);
    }
    public static IReadOnlyDictionary<int,decimal> Weights(IReadOnlyList<RatedParticipant> participants,bool crowd,bool equal=false,int? dominant=null)
    {
        if(participants.Count<2||participants.Select(p=>p.WorkerUID).Distinct().Count()!=participants.Count)
            throw new ArgumentException("Invalid participants.");
        int n=participants.Count;
        if(dominant.HasValue&&!participants.Any(p=>p.WorkerUID==dominant.Value))throw new ArgumentException("Unknown dominant wrestler.");
        decimal top=equal?1m/n:HighestWeight(n,crowd);
        int best=dominant??participants.OrderByDescending(p=>crowd?p.Crowd:p.Performance).First().WorkerUID;
        return participants.ToDictionary(p=>p.WorkerUID,p=>p.WorkerUID==best?top:(1m-top)/(n-1));
    }
    public static decimal Weighted(IReadOnlyList<RatedParticipant> participants,bool crowd,bool equal=false,int? dominant=null)
    {
        var weights=Weights(participants,crowd,equal,dominant);
        return participants.Sum(p=>weights[p.WorkerUID]*(crowd?p.Crowd:p.Performance));
    }
    public static decimal BattleRoyalWrestling(IReadOnlyList<RatedParticipant> participants)
    {
        if(participants.Count<2||participants.Any(p=>p.SurvivalSeconds<=0m))throw new ArgumentException("Actual participation required.");
        return participants.Sum(p=>p.Performance*p.SurvivalSeconds)/participants.Sum(p=>p.SurvivalSeconds);
    }
    public static decimal BattleRoyalCrowd(IReadOnlyList<RatedParticipant> participants)
    {
        if(participants.Count<2)throw new ArgumentException("Battle Royal participants required.");
        var sorted=participants.OrderByDescending(p=>p.Crowd).ToArray();
        int top=(int)Math.Ceiling(sorted.Length*.20m);
        return sorted.Take(top).Average(p=>p.Crowd)*.60m+sorted.Skip(top).Average(p=>p.Crowd)*.40m;
    }
    public static decimal TagBonus(decimal experience)=>TagExperienceRules.Bonus(experience);
    public static decimal SellingPenalty(decimal selling,decimal wrestling)
    {
        decimal gap=MatchWorkerRules.Score(wrestling)-MatchWorkerRules.Score(selling);
        return gap<=10m?0m:gap<=20m?.05m:gap<=30m?.10m:gap<=40m?.15m:.20m;
    }
    public static decimal ExecutionModifier(decimal ability)=>MatchWorkerRules.Score(ability) switch
        {<20m=>-.25m,<40m=>-.20m,<50m=>-.15m,<60m=>-.10m,<70m=>-.05m,<80m=>0m,<90m=>.05m,_=>.10m};
    public static decimal CallInRing(IReadOnlyList<MatchWorker> workers)=>workers.Max(w=>w.Psychology)*.70m+workers.Average(w=>w.Experience)*.30m;
    public static decimal Script(IReadOnlyList<MatchWorker> workers,decimal producer)=>producer*.70m+workers.Average(w=>w.Basics)*.30m;
    public static decimal Overbook(IReadOnlyList<MatchWorker> workers,decimal producer)=>producer*.40m+workers.Average(w=>w.Acting)*.35m+workers.Max(w=>w.Psychology)*.25m;
    public static decimal MomentumModifier(decimal momentum,bool enabled=true)=>enabled?(MatchWorkerRules.Band(momentum)-5)*.05m:0m;
    // TODO(PWR-GI-11): Supply contract-specific freshness for actual execution; legacy callers may omit it until wired.
    public static decimal GimmickModifier(GimmickClass gimmick,GimmickStatus? freshness=null)=>
        freshness.HasValue?GimmickRules.CrowdModifier(gimmick,freshness.Value):GimmickRules.RatingModifier(gimmick);
    public static decimal IndividualCrowdBase(MatchWorker worker)=>MatchWorkerRules.Score(worker.Popularity)*.70m+
        MatchWorkerRules.Score(worker.Charisma)*.20m+MatchWorkerRules.Score(worker.StarQuality)*.10m;
    public static decimal StorylineModifier(decimal heat,decimal crowd)
    {
        decimal d=MatchWorkerRules.Score(heat)-MatchWorkerRules.Score(crowd),a=Math.Abs(d);
        return Math.Sign(d)*(a<=10m?0m:a<=20m?.025m:a<=30m?.05m:a<=40m?.10m:.15m);
    }
    public static decimal HeatModifier(decimal heat,bool enabled)=>enabled?
        new decimal[]{-.20m,-.15m,-.10m,-.05m,0m,0m,.025m,.05m,.075m,.10m}[MatchWorkerRules.Band(heat)]:0m;
    public static string HeatClass(decimal heat)=>new[]{"Dead","Disinterested","Very Cold","Cold","Neutral","Engaged","Warm","Hot","Red Hot","White Hot"}[MatchWorkerRules.Band(heat)];
    public static int HeatMovement(decimal crowd)=>MatchWorkerRules.Score(crowd) switch
        {<20m=>1,<40m=>2,<55m=>3,<65m=>4,<75m=>5,<85m=>6,<90m=>7,<95m=>8,<100m=>9,_=>10};
    public static decimal NextHeat(AimEvaluation aim,decimal crowd,bool enabled,Func<AimEvaluation,decimal,decimal> pending)
    {
        if(!enabled)return 50m;
        decimal? factor=aim.Outcome switch
        {
            AimOutcome.Success=>aim.Aim switch
            {MatchAim.WorkCrowd=>1.5m,MatchAim.CalmCrowd=>-2.5m,MatchAim.WildBrawl or MatchAim.HighSpots or MatchAim.Mayhem=>2m,
                MatchAim.TechnicalMasterclass=>0m,MatchAim.Comedy=>-1m,MatchAim.Storytelling=>1m,
                MatchAim.CarCrash or MatchAim.StealShow=>2.5m,MatchAim.Spectacle or MatchAim.Epic=>3m,_=>null},
            AimOutcome.ExecutionFailure=>aim.Aim switch
            {MatchAim.TechnicalMasterclass or MatchAim.Comedy or MatchAim.Mayhem or MatchAim.StealShow=>-2m,
                MatchAim.Storytelling=>-1.5m,MatchAim.CarCrash or MatchAim.Spectacle or MatchAim.Epic=>-2.5m,_=>null},
            _=>null
        };
        decimal movement=factor.HasValue?factor.Value*HeatMovement(crowd):pending(aim,crowd);
        if(aim.Aim==MatchAim.WorkCrowd&&aim.Outcome==AimOutcome.ExecutionFailure&&movement>0m)
            throw new InvalidOperationException("Work Crowd failure cannot increase Heat.");
        return MatchWorkerRules.Clamp(aim.StartingHeat+movement);
    }
    public static ProductRatingWeights Product(IReadOnlyDictionary<MatchProductFeature,int> features)
    {
        if(features.Any(p=>!Enum.IsDefined(p.Key)||p.Value<0||p.Value>5))throw new ArgumentException("Invalid Product feature.");
        var keys=features.Where(p=>p.Value==5).Select(p=>p.Key).ToArray();
        if(keys.Length==0)return new(.50m,.50m,10m);
        decimal w=keys.Average(k=>k switch
        {MatchProductFeature.Mainstream or MatchProductFeature.Comedy or MatchProductFeature.Risque=>.30m,
            MatchProductFeature.Modern or MatchProductFeature.Realism or MatchProductFeature.HyperRealism or MatchProductFeature.Pure=>.70m,_=>.50m});
        decimal duration=keys.Average(k=>k switch
        {MatchProductFeature.Mainstream or MatchProductFeature.Comedy or MatchProductFeature.Risque=>5m,
            MatchProductFeature.Hardcore or MatchProductFeature.Daredevil=>8m,
            MatchProductFeature.Modern or MatchProductFeature.Realism=>12m,
            MatchProductFeature.HyperRealism or MatchProductFeature.Pure=>15m,_=>10m});
        return new(w,1m-w,duration);
    }
    public static decimal DurationCeiling(decimal actual,decimal minimum,bool battleRoyal)
    {
        if(actual<0m||minimum<=0m)throw new ArgumentException("Invalid duration.");
        if(battleRoyal)return 100m;
        return (actual / minimum) switch {<.20m=>40m,<.40m=>60m,<.60m=>75m,<.80m=>85m,<1m=>95m,_=>100m};
    }
    public static decimal SlowBuildPenalty(decimal minutes)=>minutes switch {<5m=>.20m,<10m=>.15m,<15m=>.10m,<20m=>.05m,_=>0m};
    public static decimal FinalSegment(decimal preliminary,IEnumerable<RatingModifier> modifiers)=>
        MatchWorkerRules.Clamp(preliminary*(1m+modifiers.Sum(m=>m.Fraction)));
    public static string Description(int displayedRating)=>displayedRating switch
    {
        <0 or >100=>throw new ArgumentOutOfRangeException(nameof(displayedRating)),
        <=10=>"Abysmal",<=20=>"Terrible",<=30=>"Awful",<=40=>"Poor",<=50=>"Mediocre",
        <=60=>"Decent",<=70=>"Good",<=80=>"Great",<=90=>"Excellent",<=99=>"Exceptional",_=>"Legendary"
    };
    public static int Display(decimal rating)=>(int)Math.Round(MatchWorkerRules.Clamp(rating),0,MidpointRounding.AwayFromZero);
    public static IReadOnlyList<RatingModifier> DirtSheet(MatchRatingResult result,bool enabled)=>enabled?
        Array.AsReadOnly(result.WrestlingModifiers.Concat(result.CrowdModifiers).Concat(result.SegmentModifiers).ToArray()):Array.Empty<RatingModifier>();

    // Use the existing Creative system's one success draw. Call only for actual execution,
    // after authoritative booking/incident validation. Caller commits returned consumption,
    // rating and match checkpoint together; a processed match must load its saved result.
    public static CreativeDeployment? ExecuteCreativeFinish(MatchRatingInput match,CreativeIdea idea,
        CreativeIdeaAssignment assignment,int? actualWinnerUID,DateOnly date,IEnumerable<CreativeIdea> stored,
        IReadOnlySet<int> processedMatchUIDs,Func<decimal> roll)
    {
        if(processedMatchUIDs.Contains(match.MatchUID))throw new InvalidOperationException("Match already processed.");
        if(idea.Type!=CreativeIdeaType.CreativeFinish||idea.CompanyUID!=match.CompanyUID||
            assignment.Action!=new CreativeActionKey(match.CompanyUID,CreativeIdeaType.CreativeFinish,match.MatchUID)||
            assignment.IdeaUID!=idea.UID||!match.Finish.WinningSide.HasValue||
            actualWinnerUID is not >0||!match.Workers.Any(w=>w.UID==actualWinnerUID&&w.Side==match.Finish.WinningSide)||
            idea.Restriction!=0&&idea.Restriction!=actualWinnerUID)
            return null;
        var actual=new CreativeAction(assignment.Action,match.Workers.Select(w=>w.UID).ToArray(),actualWinnerUID,null);
        return CreativeIdeaRules.Execute(idea,assignment,actual,date,stored,roll);
    }

    // Execute only actual resolved match details. Injuries/finish overrides and fall/elimination
    // simulation must precede this call. No separate progression formulas or persistence side effects.
    public static MatchRatingResult Evaluate(MatchRatingInput m,MatchRatingPolicies p,CreativeDeployment? creative=null,
        FallResult? falls=null,EliminationResult? elimination=null,CountdownMatchHypeContext? countdownHype=null,AttributeRatingContext? attributes=null,MomentumSnapshot? momentum=null,MoraleSnapshot? morale=null,StaffSupervision? supervision=null,PlayerPreferenceContext? preferences=null)
    {
        bool Enabled(PlayerPreference preference,bool legacy=true)=>PlayerPreferenceRules.Enabled(preferences,m.CompanyUID,preference,legacy);
        morale=PlayerPreferenceRules.Morale(preferences,m.CompanyUID,morale);
        momentum=PlayerPreferenceRules.Momentum(preferences,m.CompanyUID,momentum);
        m=m with {CrowdManagement=Enabled(PlayerPreference.CrowdManagement,m.CrowdManagement)};
        if(morale is not null&&morale.CompanyUID!=m.CompanyUID)throw new ArgumentException("Morale snapshot company mismatch.");
        if(momentum is not null&&momentum.CompanyUID!=m.CompanyUID)throw new ArgumentException("Momentum snapshot company mismatch.");
        if(m.MatchUID<=0||m.CompanyUID<=0||m.WrestlingMinutes<=0m||m.SegmentMinutes<m.WrestlingMinutes||
            !Enum.IsDefined(m.Rule)||!Enum.IsDefined(m.Entrances)||!MatchBookingRules.CompatibleFinish(m.Finish,m.AllowedVictoryConditions,p.SpecialFinishCompatibility)||
            m.Finish.WinningSide.HasValue&&!m.Workers.Any(w=>w.Side==m.Finish.WinningSide))
            throw new InvalidOperationException("Invalid resolved match.");
        MatchBookingRules.ValidateStructure(m.Structure,m.Workers);
        var notes=MatchBookingRules.EffectiveNotes(m.Aim,m.Notes);
        MatchBookingRules.ValidateNotes(notes,m.Aim,m.Focus);
        if(m.Focus.Keys.Any(id=>!m.Workers.Any(w=>w.UID==id)))throw new ArgumentException("Unknown focus worker.");
        foreach(var w in m.Workers)
        {
            var focus=m.Focus.GetValueOrDefault(w.UID,new());
            MatchWorkerRules.ValidateFocus(focus,w.Side==m.Finish.WinningSide,!m.Finish.WinningSide.HasValue);
            if(attributes is not null&&AttributeEffectRules.UnderdogRestriction(attributes.Of(w.UID),focus))
                throw new InvalidOperationException("Life Long Underdog cannot use Domination or Keep Strong.");
        }
        bool royal=MatchBookingRules.IsBattleRoyal(m.Structure),tag=MatchBookingRules.IsTag(m.Structure);
        bool fallMatch=m.Rule is MatchRule.TwoOfThreeFalls or MatchRule.MostFalls;
        bool eliminationMatch=m.Rule is MatchRule.Elimination or MatchRule.TotalElimination;
        if(fallMatch!=(falls is not null)||eliminationMatch!=(elimination is not null)||royal&&!eliminationMatch)
            throw new InvalidOperationException("Supply the actual validated specialized match result before rating.");
        decimal specializedPenalty=0m;
        if(falls is not null)
        {
            var sides=m.Workers.Select(w=>w.Side).ToHashSet();
            if(falls.WinningSide!=m.Finish.WinningSide||!sides.SetEquals(falls.Scores.Keys)||
                falls.Falls.Any(f=>!sides.Contains(f.WinningSide))||
                falls.Scores.Any(x=>x.Value!=falls.Falls.Count(f=>f.WinningSide==x.Key))||
                falls.WinningSide.HasValue&&(falls.Falls.Count==0||falls.Falls.Last().Finish!=m.Finish.Exact))
                throw new InvalidOperationException("Fall sequence contradicts actual finish.");
            if(m.Rule==MatchRule.TwoOfThreeFalls)
            {
                if(sides.Count!=2||falls.Scores.Values.Any(x=>x<0||x>2)||
                    (falls.WinningSide.HasValue?falls.Scores[falls.WinningSide.Value]!=2||falls.Scores.Values.Sum()>3:
                    falls.Scores.Values.Distinct().Count()!=1||falls.Scores.Values.Max()>1))
                    throw new InvalidOperationException("Invalid two out of three falls score.");
                var dominantWorker=m.Workers.SingleOrDefault(w=>m.Focus.GetValueOrDefault(w.UID,new()).Domination);
                if(dominantWorker is not null)specializedPenalty=SpecializedMatchRules.TwoOfThreeDominationPenalty(falls,dominantWorker.Side);
            }
        }
        if(elimination is not null)
        {
            if(elimination.Records.Count!=m.Workers.Count||
                !m.Workers.Select(w=>w.UID).ToHashSet().SetEquals(elimination.Records.Select(r=>r.WorkerUID))||
                elimination.Records.Any(r=>r.Side!=m.Workers.Single(w=>w.UID==r.WorkerUID).Side||
                    r.SurvivalSeconds<=0||r.SurvivalSeconds>m.WrestlingMinutes*60m||
                    r.Survived&&r.Side!=m.Finish.WinningSide)||
                !elimination.Records.Any(r=>r.Survived)||elimination.ContradictionPenalty is <0m or >.15m)
                throw new InvalidOperationException("Elimination result contradicts actual participants or finish.");
            m=m with {SurvivalSeconds=elimination.Records.ToDictionary(r=>r.WorkerUID,r=>(decimal)r.SurvivalSeconds)};
            specializedPenalty=elimination.ContradictionPenalty;
        }
        if(royal&&(m.SurvivalSeconds.Count!=m.Workers.Count||m.Workers.Any(w=>!m.SurvivalSeconds.TryGetValue(w.UID,out var seconds)||seconds<=0m||seconds>m.WrestlingMinutes*60m)))
            throw new InvalidOperationException("Use validated actual Battle Royal participation.");
        if(m.Managers.Any(x=>x.UID<=0||x.UID==x.ClientUID||!m.Workers.Any(w=>w.UID==x.ClientUID))||
            m.Managers.Select(x=>(x.UID,x.ClientUID)).Distinct().Count()!=m.Managers.Count)throw new ArgumentException("Invalid managers.");
        if((notes.ScrewjobPinfall&&!m.AllowedVictoryConditions.Contains(VictoryCondition.Pinfall))||
            (notes.ScrewjobSubmission&&!m.AllowedVictoryConditions.Contains(VictoryCondition.Submission)))throw new InvalidOperationException("Screwjob requires permitted victory condition.");
        var aim=MatchBookingRules.EvaluateAim(m.Aim,m.Workers,m.ApplicableSkills,m.CrowdHeat,m.CrowdManagement,m.WrestlingMinutes,
            m.CompanyPopularity,m.SpecialAimEligible,p.AimAggregation,p.AimDuration,p.WorkCrowdPlacement);
        var producer=MatchStaffRules.Producer(m.Producer,m.SegmentMinutes,morale,SeniorStaffOperationsRules.Supervisor(supervision,m.CompanyUID,SeniorStaffPosition.SeniorProducer));
        var refs=MatchStaffRules.EvaluateReferees(m.Referee,m.Replacement,m.WrestlingMinutes,m.OriginalRefereeMinutes,m.PreviousGuestMatches,attributes,morale,SeniorStaffOperationsRules.Supervisor(supervision,m.CompanyUID,SeniorStaffPosition.SeniorReferee));
        var discoveries=new Dictionary<ChemistryKey,ChemistryDiscovery>();
        MatchChemistryLevel? Chemistry(ChemistryKey key)
        {
            if(!discoveries.TryGetValue(key,out var d)){d=MatchChemistryRules.Discover(key,m.EstablishedChemistry,m.EvaluatedChemistry,p.ChemistryRoll);discoveries.Add(key,d);}
            return d.Level;
        }
        MatchChemistryLevel? ChemistryEffect(ChemistryKey key)
        {var actual=Chemistry(key);return Enabled(PlayerPreference.ChemistryEffects)?actual:null;}
        var performances=m.Workers.Select(w=>MatchWorkerRules.Evaluate(morale is null?w:w with {Morale=morale.For(w.UID)},m.ApplicableSkills,m.Style,m.Focus.GetValueOrDefault(w.UID,new()),
            royal?m.SurvivalSeconds[w.UID]/60m:m.WrestlingMinutes,tag,royal,notes.AllOut,notes.SlowBuild,notes.Script,m.Aim==MatchAim.StealShow,
            p.Variation,p.ComfortableDuration,m.EligibleExecutionPenalties.GetValueOrDefault(w.UID),morale is null?p.Morale:(_,value)=>value,p.IndividualCombination,
            attributes?.Of(w.UID),attributes is null?0m:AttributeEffectRules.Match(attributes.Of(w.UID),attributes.Match(w.UID),m.Aim,m.Rule,notes,
                m.Focus.GetValueOrDefault(w.UID,new()),royal?m.SurvivalSeconds[w.UID]/60m:m.WrestlingMinutes,royal),Enabled(PlayerPreference.WorkerFatigueEffects),Enabled(PlayerPreference.RingRustEffects))).ToArray();
        var rated=m.Workers.Select(w=>
        {
            var managers=m.Managers.Where(x=>x.ClientUID==w.UID).Select(x=>MatchStaffRules.ManagerModifier(x with
                {Chemistry=ChemistryEffect(ChemistryKey.Create(x.UID,x.ClientUID,MatchChemistryType.Managing))},morale)).ToArray();
            var facts=attributes?.Match(w.UID);
            var effective=attributes is null?w:w with {StarQuality=AttributeEffectRules.StarQuality(attributes.Of(w.UID),w.StarQuality,facts!.SeasonFinale,facts.HistoricEvent)};
            decimal crowd=MatchWorkerRules.Clamp(p.CrowdCombination(IndividualCrowdBase(effective),new[]{Enabled(PlayerPreference.Momentum)?momentum?.Crowd(w.UID)??MomentumModifier(w.LongTermMomentum):0m,
                Enabled(PlayerPreference.GimmickEffects)?GimmickModifier(w.Gimmick,w.Freshness):0m,managers.DefaultIfEmpty(0m).Average()}));
            if(attributes is not null)crowd=AttributeEffectRules.Rating(crowd,AttributeCalculation.CrowdContribution,
                AttributeEffectRules.Crowd(attributes.Of(w.UID),facts!.HomeRegion,facts.SeasonFinale,m.Aim));
            return new RatedParticipant(w.UID,performances.Single(x=>x.WorkerUID==w.UID).Final,crowd,m.SurvivalSeconds.GetValueOrDefault(w.UID));
        }).ToArray();
        int? dominant=m.Focus.Where(x=>x.Value.Domination).Select(x=>(int?)x.Key).SingleOrDefault();
        decimal wrestling=royal?BattleRoyalWrestling(rated):Weighted(rated,false,notes.OpenMatch,dominant);
        if(!royal&&m.TagExperience.Count>0)
        {
            var weights=Weights(rated,false,notes.OpenMatch,dominant);
            var used=new HashSet<int>();
            foreach(var pair in TagExperienceRules.NormalizeRatingPairs(m.TagExperience))
            {
                var a=m.Workers.Single(w=>w.UID==pair.Worker1);var b=m.Workers.Single(w=>w.UID==pair.Worker2);
                if(a.Side!=b.Side||!used.Add(a.UID)||!used.Add(b.UID))throw new InvalidOperationException("Resolve overlapping team experience before evaluation.");
                wrestling+=rated.Where(r=>r.WorkerUID==a.UID||r.WorkerUID==b.UID).Sum(r=>r.Performance*weights[r.WorkerUID])*(TagBonus(pair.Experience)+(attributes is not null&&AttributeEffectRules.TagSpecialist(attributes.Of(a.UID),attributes.Of(b.UID),pair.Experience, Chemistry(ChemistryKey.Create(a.UID,b.UID,MatchChemistryType.TeamingWith)))?.10m:0m));
            }
        }
        var wm=new List<RatingModifier>();var cm=new List<RatingModifier>();var sm=new List<RatingModifier>();
        void Add(List<RatingModifier> list,string name,decimal value){if(value!=0m)list.Add(new(name,value));}
        var pairs=MatchChemistryRules.WrestlingPairs(m.Workers);
        Add(wm,"Wrestling Chemistry",pairs.Average(k=>MatchChemistryRules.Points(ChemistryEffect(k)))/100m);
        Add(wm,"Domination",dominant.HasValue?-.05m:0m);
        Add(wm,"Keep Strong",m.Focus.Values.Any(x=>x.KeepStrong)?-.03m:0m);
        Add(wm,"Protect",m.Focus.Values.Any(x=>x.Protect)?-.05m:0m);
        Add(wm,"Call in Ring",notes.CallInRing?ExecutionModifier(CallInRing(m.Workers)):0m);
        Add(wm,"Script",notes.Script?ExecutionModifier(Script(m.Workers,producer.EffectiveAbility)):0m);
        Add(wm,"Move restrictions",(notes.BanSpinal?-.03m:0m)+(notes.BanHighRisk?-.05m:0m));
        if(notes.Overbook)wrestling=wrestling*.75m+Overbook(m.Workers,producer.EffectiveAbility)*.25m;
        var product=Product(m.ProductFeatures);
        wrestling=Math.Min(DurationCeiling(m.WrestlingMinutes,product.MinimumMinutes,royal),
            MatchWorkerRules.Clamp(p.WrestlingCombination(wrestling,wm.Select(x=>x.Fraction).ToArray())));
        decimal crowdRating=royal?BattleRoyalCrowd(rated):Weighted(rated,true);
        if(Enabled(PlayerPreference.StorylineHeatEffects))Add(cm,"Storyline Heat",m.ApplicableStorylines.Where(s=>s.CompanyUID==m.CompanyUID&&StorylineSegmentRules.CanReceiveRatingModifier(s,true))
            .GroupBy(s=>s.UID).Select(g=>StorylineModifier(g.First().Heat!.Current,crowdRating)).DefaultIfEmpty(0m).Average());
        Add(cm,"Crowd Heat",HeatModifier(aim.StartingHeat,m.CrowdManagement));
        // 020C: only the actual imported match receives its occurrence-specific Hype.
        // Commit the advance-match consumption marker with the match result.
        if(countdownHype is not null)
        {
            if(countdownHype.ActualMatchUID!=m.MatchUID||countdownHype.Show.CompanyUID!=m.CompanyUID)
                throw new InvalidOperationException("Countdown Hype does not match this actual match.");
            Add(cm,"Countdown Match Hype",EventSupplementaryProgrammeRules.MatchCrowdHype(
                countdownHype.Show,countdownHype.AdvanceMatchUID,countdownHype.Effects,countdownHype.ConsumedAdvanceMatchUIDs));
        }
        Add(cm,"Special Guest Referee",refs.GuestCrowdBonus);
        Add(cm,"Slow Build",notes.SlowBuild?-SlowBuildPenalty(m.WrestlingMinutes):0m);
        Add(cm,"Long Domination",dominant.HasValue&&m.WrestlingMinutes>=15m?-p.LongDominationCrowdPenalty(m):0m);
        Add(cm,"Lucha De Apuesta",notes.LuchaDeApuesta&&m.ProductFeatures.GetValueOrDefault(MatchProductFeature.LuchaLibre)==5?.10m:0m);
        Add(cm,"Special bump",notes.CrazyBump||notes.StuntBump?.05m:0m);
        Add(cm,"Alignment contradiction",m.AlignmentPenaltyApplies&&(m.Finish.Exact is ExactFinish.IntentionalCountOut or ExactFinish.IntentionalDisqualification)?-.05m:0m);
        crowdRating=MatchWorkerRules.Clamp(p.CrowdCombination(crowdRating,cm.Select(x=>x.Fraction).ToArray()));
        decimal preliminary=wrestling*product.Wrestling+crowdRating*product.Crowd;
        decimal psychology=MatchStaffRules.PsychologyModifier(MatchStaffRules.AssistedPsychology(m.Workers.Max(w=>w.Psychology),m.Producer.Psychology));
        Add(sm,"Match Psychology",notes.Script&&psychology<0m?psychology*.25m:psychology);
        Add(sm,"Selling",-SellingPenalty(m.Workers.Average(w=>w.Selling),wrestling));
        Add(sm,"Producer",producer.Modifier);Add(sm,"Refereeing",refs.Modifier);Add(sm,"Guest Referee overuse",-refs.GuestOverusePenalty);
        var commentary=MatchStaffRules.Commentary(m.IsBroadcast,m.Commentators,m.CommentaryHistory,ChemistryEffect,preliminary,morale);
        Add(sm,"Commentary",commentary.Modifier);
        Add(sm,"Booking contradiction",-Math.Max(specializedPenalty,MatchBookingRules.Contradiction(m.Finish,m.Workers,m.Focus)));
        if(creative is {Consumed:true})
        {
            if(creative.Idea.Type!=CreativeIdeaType.CreativeFinish||creative.Action.CompanyUID!=m.CompanyUID||
                creative.Action.ActionUID!=m.MatchUID||creative.Outcome is null||
                creative.Idea.Restriction!=0&&!m.Workers.Any(w=>w.UID==creative.Idea.Restriction&&w.Side==m.Finish.WinningSide))
                throw new InvalidOperationException("Invalid Creative Finish execution.");
            Add(sm,"Creative Finish",creative.Outcome==CreativeIdeaOutcome.Success?.10m:-.10m);
        }
        sm.AddRange(p.AdditionalSegmentModifiers(m));
        decimal final=FinalSegment(preliminary,sm),endingHeat=NextHeat(aim,crowdRating,m.CrowdManagement,p.UnresolvedHeatMovement);
        var reports=new List<string>();
        if(wm.Any(x=>x.Name=="Wrestling Chemistry"))reports.Add(wm.Single(x=>x.Name=="Wrestling Chemistry").Fraction>0m?
            "The wrestlers displayed good Chemistry.":"The match suffered from poor Chemistry.");
        if(performances.Any(x=>x.StaminaPenalty>0m))reports.Add("The match suffered because the wrestlers were unable to maintain the required pace.");
        if(producer.Modifier>0m)reports.Add("The Producer did a good job.");
        if(producer.WorkloadRelief>0m)reports.Add("The Senior Producer helped coordinate match preparation and reduce workload strain.");
        if(refs.Original.WorkloadRelief>0m||refs.Replacement is {WorkloadRelief:>0m})reports.Add("The Senior Referee helped reduce officiating workload strain.");
        if(producer.Overworked)reports.Add("The Producer exceeded their workload capacity.");
        if(refs.Original.Overworked||refs.Replacement?.Overworked==true)reports.Add("A referee exceeded their workload capacity.");
        if(refs.GuestOverusePenalty>0m)reports.Add("The show overused Special Guest Referees.");
        if(sm.Any(x=>x.Name=="Selling"))reports.Add("The match suffered from poor selling.");
        if(creative is {Consumed:true})reports.Add(creative.Outcome==CreativeIdeaOutcome.Success?"The creative finish was successful.":"The creative finish was unsuccessful.");
        if(commentary.Missing)reports.Add("This broadcast match had no commentary.");
        if(elimination is not null)reports.AddRange(elimination.Reports);
        return new(m.MatchUID,Array.AsReadOnly(performances),Array.AsReadOnly(rated),wrestling,crowdRating,preliminary,final,
            aim.StartingHeat,endingHeat,aim,producer,refs,commentary,Array.AsReadOnly(discoveries.Values.ToArray()),wm.AsReadOnly(),cm.AsReadOnly(),sm.AsReadOnly(),
            reports.AsReadOnly(),creative,m.Workers.ToDictionary(w=>w.UID,w=>MatchWorkerRules.Progression(m.Focus.GetValueOrDefault(w.UID,new()))),
            MatchBookingRules.ResultProgressionFactor(m.Finish),m.Finish,falls,elimination);
    }
}
