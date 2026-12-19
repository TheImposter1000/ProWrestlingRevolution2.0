using PWR.Gameplay.Momentum;
using PWR.Booking;
using PWR.Gameplay.CompanyPopularity;
using PWR.Gameplay.CommercialPartnerships;
using PWR.Gameplay.Ratings;
using PWR.Gameplay.Attributes;
using PWR.Gameplay.Incidents;

namespace PWR.Gameplay.Popularity;

// Global worker state; no employer field. All records are logical, not approved MDB columns.
public sealed record RegionalWorkerPopularity(int RegionUID,int Popularity,decimal Balance);
public sealed record WorkerPopularityState(int WorkerUID,IReadOnlyList<RegionalWorkerPopularity> Regions,
    DateOnly? LastPublicActivity,DateOnly? LastInactivityMonth);
public enum WorkerAppearanceKind { Match,Angle }
public sealed record WorkerPopularityAppearance(WorkerAppearanceKind Kind,int SegmentUID,decimal Crowd,decimal? Performance,
    bool Reduced,WorkerMatchOutcome? Match=null);
public sealed record PassiveDutyAppearance(PassivePublicDuty Duty,bool PresentedLive);
public sealed record WorkerShowParticipation(int WorkerUID,bool HouseParticipant,
    IReadOnlyList<WorkerPopularityAppearance> Appearances,IReadOnlyList<PassiveDutyAppearance> PassiveDuties,
    IReadOnlySet<int> Attributes,WorkerGimmickEffects? AppearanceGimmick,WorkerGimmickEffects? SpilloverGimmick,
    bool? PassiveResetsInactivity=null);
public sealed record WorkerPopularityFloorPolicy(Func<decimal,int> RoundFractional,
    Func<RegionalWorkerPopularity,int,RegionalWorkerPopularity> ReconcileRaisedFloor);
public sealed record WorkerScopeContext(int WorkerUID,int RegionUID,int PreShowPopularity,decimal EarnedAfterPerformance,
    IReadOnlyDictionary<int,int> PreShowOpponentPopularity,IReadOnlyList<WorkerPopularityAppearance> Appearances,IReadOnlySet<int> Attributes);
public sealed record WorkerScopedChange(decimal Change,decimal AdditionalAttributeFraction=0m);
public sealed record WorkerShowPolicies(Func<decimal,decimal> ZeroExpectedAudience,Func<RegionalBroadcastExposure,decimal> DelayedBroadcast,
    Func<WorkerScopeContext,WorkerScopedChange> MixedScope,Func<WorkerPopularityAppearance,decimal> ReducedProgression,
    Func<WorkerMatchOutcome,decimal> AmbiguousFinalBossReward,Func<IReadOnlyList<PassiveDutyAppearance>,PassiveDutyAppearance> ChoosePassive,
    WorkerPopularityFloorPolicy Floors);
public sealed record WorkerRegionalChange(int RegionUID,int Previous,decimal PreviousBalance,decimal DirectChange,int AfterDirectPopularity,decimal AfterDirectBalance,decimal SpilloverMinimum,
    int Current,decimal CurrentBalance)
{
    public decimal ActualDirectChange=>AfterDirectPopularity-Previous+AfterDirectBalance-PreviousBalance;
}
public sealed record WorkerPopularityResult(WorkerPopularityState State,bool Applied,IReadOnlyList<WorkerRegionalChange> Changes,
    WorldwidePerception PreviousPerception,WorldwidePerception Perception);
public sealed record WorkerShowPopularityResult(int ScheduleUID,bool Applied,IReadOnlyList<WorkerPopularityResult> Workers);
public sealed record WorkerPopularityEventKey(int WorkerUID,string Origin);
public sealed record WorkerPublicityEvent(string Origin,int WorkerUID,DateOnly Date,IncidentSignificance Significance,PublicityOutcome Outcome,
    IReadOnlySet<int> AffectedRegions,bool Mainstream,bool QualifyingPublicActivity);
public sealed record BreakoutAppearance(int WorkerUID,int ScheduleUID,DateOnly Date,int RegionUID,int PreShowPopularity,decimal Crowd,decimal ActualDirectGain);
public static class WorkerPopularityLifecycleRules
{
    // TODO(PWR-WP-01): Actual RegionUID/fields and global Perception consumer mapping.
    // TODO(PWR-WP-02): Authoritative multipart angle crowd/performance reconciliation and reduced roles.
    // TODO(PWR-WP-03): Mixed scoped modifier policy, opponent/finish/individual fall semantics.
    // TODO(PWR-WP-05): Shared Spillover integer floor, remainder and propagation policy.
    // TODO(PWR-WP-08): Breakout history aggregation, cadence and chance; actual acquisition via 022.
    // TODO(PWR-WP-09): Calendar inactivity boundary, initialized history and passive activity eligibility.
    // TODO(PWR-WP-12): Existing external award adapters preserve their own amount, reach and once-only rules.
    // TODO(PWR-WP-13): Actual AI and existing history/Assistant thresholds; identical player/AI calculation.
    // TODO(PWR-WP-14): Persistent fractions and atomic occurrence/event/month/history processing.
    // TODO(PWR-WP-15): Actual passive participation and multi-role precedence.
    private static RegionalCompanyPopularity Shared(RegionalWorkerPopularity r)=>new(r.RegionUID,r.Popularity,r.Balance);
    private static RegionalWorkerPopularity Worker(RegionalCompanyPopularity r)=>new(r.RegionUID,r.Popularity,r.Balance);
    public static RegionalWorkerPopularity Accumulate(RegionalWorkerPopularity region,decimal adjustment)=>
        Worker(CompanyPopularityRules.Accumulate(Shared(region),adjustment));
    public static WorkerPopularityState PreserveSaved(WorkerPopularityState state,IReadOnlyDictionary<int,string> geography)
    {
        // Reuse 019 validation and exact signed balance semantics, not its company-specific modifiers.
        _=CompanyPopularityRules.PreserveSaved(new(state.WorkerUID,state.Regions.Select(Shared).ToArray()),geography);
        if(state.LastInactivityMonth.HasValue&&state.LastInactivityMonth.Value.Day!=DateTime.DaysInMonth(state.LastInactivityMonth.Value.Year,state.LastInactivityMonth.Value.Month))
            throw new ArgumentException("Inactivity checkpoint must identify a month end.");
        return state with {Regions=Array.AsReadOnly(state.Regions.ToArray())};
    }
    public static WorkerPopularityState Initialize(int workerUID,IReadOnlyDictionary<int,int> starting,IReadOnlyDictionary<int,string> geography,DateOnly? knownLastActivity)=>
        PreserveSaved(new(workerUID,starting.Select(x=>new RegionalWorkerPopularity(x.Key,x.Value,0m)).ToArray(),knownLastActivity,null),geography);
    public static decimal WorldwideAverage(WorkerPopularityState state,IReadOnlyDictionary<int,string> geography)=>
        PreserveSaved(state,geography).Regions.Average(r=>(decimal)r.Popularity);
    public static IReadOnlyDictionary<string,decimal> AreaAverages(WorkerPopularityState state,IReadOnlyDictionary<int,string> geography)=>
        PreserveSaved(state,geography).Regions.GroupBy(x=>geography[x.RegionUID].Split('/')[0],StringComparer.Ordinal)
            .ToDictionary(g=>g.Key,g=>g.Average(r=>(decimal)r.Popularity),StringComparer.Ordinal);
    public static WorldwidePerception Perception(WorkerPopularityState state,IReadOnlyDictionary<int,string> geography)=>
        WorkerEndorsementRules.ClassifyPerception(WorldwideAverage(state,geography));

    // Consume existing 020 completed results, never rerate. Opponent facts/defeated identities are authoritative caller data.
    public static WorkerPopularityAppearance FromMatch(MatchRatingInput input,MatchRatingResult result,int workerUID,
        IReadOnlyList<PopularityOpponent> opposition,WorkerTitleOutcome? title=null)
    {
        if(input.MatchUID!=result.MatchUID||result.Participants.Select(x=>x.WorkerUID).Distinct().Count()!=result.Participants.Count)
            throw new ArgumentException("Match result identity mismatch.");
        var w=input.Workers.Single(x=>x.UID==workerUID);
        var p=result.Participants.Single(x=>x.WorkerUID==workerUID);
        var focus=input.Focus.GetValueOrDefault(workerUID,new());
        if(!result.Progression.TryGetValue(workerUID,out var progression)||progression!=MatchWorkerRules.Progression(focus)||
            result.ResultProgressionFactor!=MatchBookingRules.ResultProgressionFactor(result.OfficialFinish))
            throw new InvalidOperationException("Use actual match progression and official finish.");
        var actualOpposition=input.Workers.Where(x=>x.Side!=w.Side&&result.Participants.Any(p=>p.WorkerUID==x.UID)).Select(x=>x.UID).ToHashSet();
        if(!actualOpposition.SetEquals(opposition.Select(x=>x.WorkerUID))||opposition.Select(x=>x.WorkerUID).Distinct().Count()!=opposition.Count)
            throw new ArgumentException("Supply actual opposing participants only, not teammates.");
        bool won=result.OfficialFinish.WinningSide==w.Side;
        return new(WorkerAppearanceKind.Match,result.MatchUID,p.Crowd,p.Performance,false,
            new(won,result.OfficialFinish,focus,w.Charisma,opposition,title));
    }
    public static WorkerPopularityAppearance? FromAngle(AngleRatingResult result,int workerUID,
        Func<IReadOnlyList<AngleIndividual>,AngleProgressionEligibility,(decimal Crowd,decimal? Performance,bool Reduced)> resolveParts)
    {
        var eligibility=result.Progression.SingleOrDefault(x=>x.WorkerUID==workerUID);
        if(eligibility is null||!eligibility.NormalPopularityMomentum&&!eligibility.ReducedPopularityMomentum)return null;
        var actual=result.Parts.SelectMany(x=>x.Individuals).Where(x=>x.WorkerUID==workerUID&&x.Role!=AngleRole.OffScreen&&x.Crowd.HasValue).ToArray();
        if(actual.Length==0)return null;
        var rating=actual.Length==1&&!(eligibility.NormalPopularityMomentum&&eligibility.ReducedPopularityMomentum)?
            (Crowd:actual[0].Crowd!.Value,Performance:actual[0].Performance,Reduced:!eligibility.NormalPopularityMomentum):
            resolveParts(Array.AsReadOnly(actual),eligibility);
        if(rating.Crowd is <0m or >100m||rating.Performance is <0m or >100m||
            rating.Reduced&&!eligibility.ReducedPopularityMomentum||!rating.Reduced&&!eligibility.NormalPopularityMomentum)
            throw new InvalidOperationException("Invalid actual angle progression projection.");
        return new(WorkerAppearanceKind.Angle,result.AngleUID,rating.Crowd,rating.Performance,rating.Reduced);
    }
    private static void ValidateParticipation(WorkerShowParticipation p)
    {
        if(p.WorkerUID<=0||p.Appearances.Any(a=>a.SegmentUID<=0||a.Crowd is <0m or >100m||a.Performance is <0m or >100m||
            !Enum.IsDefined(a.Kind)||(a.Kind==WorkerAppearanceKind.Match)!=(a.Match is not null)||a.Kind==WorkerAppearanceKind.Match&&a.Reduced)||
            p.Appearances.Select(a=>(a.Kind,a.SegmentUID)).Distinct().Count()!=p.Appearances.Count||
            p.PassiveDuties.Any(d=>!Enum.IsDefined(d.Duty))||p.PassiveDuties.Select(d=>d.Duty).Distinct().Count()!=p.PassiveDuties.Count)
            throw new ArgumentException("One eligible individual result per actual segment and passive duty required.");
        foreach(var m in p.Appearances.Where(a=>a.Match is not null).Select(a=>a.Match!))
        {
            if(m.Opposition.Any(o=>o.WorkerUID<=0||o.WorkerUID==p.WorkerUID)||m.Opposition.Select(o=>o.WorkerUID).Distinct().Count()!=m.Opposition.Count||
                m.Won&&!m.Finish.WinningSide.HasValue||AttributeEffectRules.UnderdogRestriction(p.Attributes,m.Focus))
                throw new InvalidOperationException("Invalid actual opponent/result/focus data.");
        }
    }
    private static WorkerPopularityResult Unchanged(WorkerPopularityState s,IReadOnlyDictionary<int,string> geo)
    {var p=Perception(s,geo);return new(s,false,Array.Empty<WorkerRegionalChange>(),p,p);}
    private static WorkerPopularityState PublicActivity(WorkerPopularityState s,DateOnly date)
    {
        if(s.LastPublicActivity.HasValue&&date<s.LastPublicActivity.Value||s.LastInactivityMonth.HasValue&&date<=s.LastInactivityMonth.Value)
            throw new InvalidOperationException("Apply public activity in chronological simulation order.");
        return s with {LastPublicActivity=date};
    }
    // Direct changes computed completely before a single shared floor snapshot. Caller supplies the unresolved rounding/balance policy.
    private static WorkerPopularityResult Apply(WorkerPopularityState before,WorkerPopularityState metadata,IReadOnlyDictionary<int,string> geo,
        IReadOnlyDictionary<int,decimal> direct,decimal spilloverModifier,WorkerPopularityFloorPolicy floorPolicy)
    {
        if(direct.Keys.Any(id=>!geo.ContainsKey(id)))throw new ArgumentException("Unknown adjustment region.");
        var interim=before.Regions.Select(r=>Accumulate(r,direct.GetValueOrDefault(r.RegionUID))).ToArray();
        var floors=StandardSpillover.Floors(interim.ToDictionary(r=>r.RegionUID,r=>r.Popularity),geo,spilloverModifier);
        var updated=interim.Select(r=>
        {
            decimal raw=floors[r.RegionUID];if(raw<=r.Popularity)return r;
            int floor=StandardSpillover.WholeFloor(raw,floorPolicy.RoundFractional);
            if(floor<=r.Popularity)return r;
            var result=floorPolicy.ReconcileRaisedFloor(r,floor);
            if(result.RegionUID!=r.RegionUID||result.Popularity!=floor||result.Popularity+result.Balance<r.Popularity+r.Balance)throw new InvalidOperationException("Reconcile the supplied minimum, not an independent gain.");
            _=Accumulate(result,0m);return result;
        }).ToArray();
        var state=PreserveSaved(metadata with {Regions=Array.AsReadOnly(updated)},geo);
        var prior=before.Regions.ToDictionary(r=>r.RegionUID);var afterDirect=interim.ToDictionary(r=>r.RegionUID);
        var changes=updated.Select(r=>new WorkerRegionalChange(r.RegionUID,prior[r.RegionUID].Popularity,prior[r.RegionUID].Balance,
            direct.GetValueOrDefault(r.RegionUID),afterDirect[r.RegionUID].Popularity,afterDirect[r.RegionUID].Balance,floors[r.RegionUID],r.Popularity,r.Balance)).ToArray();
        return new(state,true,Array.AsReadOnly(changes),Perception(before,geo),Perception(state,geo));
    }
    private static bool SpecialFocus(WorkerMatchOutcome m)=>m.Focus.Protect||m.Focus.KeepStrong||m.Focus.Burial||m.Focus.Domination;
    private static bool HasBoss(WorkerMatchOutcome m)=>m.Won&&m.Opposition.Any(o=>o.Defeated&&o.FinalBoss);
    private static decimal BossBonus(WorkerMatchOutcome m,WorkerShowPolicies policies)
    {
        if(!HasBoss(m))return 0m;
        int count=m.Opposition.Count(o=>o.Defeated&&o.FinalBoss);
        if(count==1&&m.Finish.Type==FinishType.Clean&&m.Finish.Exact!=ExactFinish.FlashPinfall)return .50m;
        decimal supplied=policies.AmbiguousFinalBossReward(m);
        return supplied>=0m?supplied:throw new InvalidOperationException("Invalid Final Boss reward policy.");
    }
    private static WorkerScopedChange Scope(WorkerShowParticipation p,int region,int current,decimal earned,
        IReadOnlyDictionary<int,int> snapshot,WorkerShowPolicies policies)
    {
        var appearances=p.Appearances;var matches=appearances.Where(a=>a.Match is not null).Select(a=>a.Match!).ToArray();
        int Pop(int id)=>snapshot.TryGetValue(id,out var score)?score:throw new InvalidOperationException("Opponent absent from pre-show snapshot.");
        if(earned==0m)return new(0m);
        bool complex=appearances.Count>1&&(appearances.Any(a=>a.Reduced)||matches.Any(m=>SpecialFocus(m)||m.Title is not null||HasBoss(m)||
            p.Attributes.Contains(429)&&m.Opposition.Any(o=>o.WeightDifference>=100m)));
        if(matches.Length==1&&appearances.Count==1)
        {
            var m=matches[0];
            // Multiple simultaneously applicable loss modifiers and non-victory title retention need explicit policy.
            if(earned<0m&&p.Attributes.Contains(429)&&m.Opposition.Any(o=>o.WeightDifference>=100m)&&(m.Focus.Protect||m.Focus.Burial)||
                !m.Won&&m.Title?.Defended==true)complex=true;
        }
        if(complex)
        {
            var scoped=policies.MixedScope(new(p.WorkerUID,region,current,earned,snapshot,appearances,p.Attributes));
            if(scoped.Change!=0m&&Math.Sign(scoped.Change)!=Math.Sign(earned)||scoped.AdditionalAttributeFraction<0m)
                throw new InvalidOperationException("Scoped policy cannot reverse the earned direction.");
            return scoped;
        }
        if(appearances.Count==1&&appearances[0].Reduced)
        {
            decimal factor=policies.ReducedProgression(appearances[0]);
            if(factor is <0m or >1m)throw new InvalidOperationException("Reduced progression outside [0,1].");
            return new(earned*factor);
        }
        decimal value=earned,extra=0m;
        if(earned>0m&&matches.Length>0)
        {
            decimal victory=matches.Average(m=>WorkerPopularityRules.EffectiveVictoryBonus(m,current,Pop));
            decimal title=matches.Length==1&&matches[0].Won&&matches[0].Title is {} t?WorkerPopularityRules.ChampionshipBonus(t):0m;
            value*=1m+victory+title;
            if(matches.Length==1)extra=BossBonus(matches[0],policies);
        }
        if(appearances.Count==1&&matches.Length==1)value=WorkerPopularityRules.ApplyFocus(value,matches[0],p.Attributes);
        return new(value,extra);
    }
    // One completed occurrence/worker, global pre-show snapshot shared by every participant and opponent.
    // Caller commits all returned workers, history and completion markers atomically. Never replay at later broadcast.
    public static WorkerShowPopularityResult CompleteShow(ScheduledShow show,PopularityShowType type,int attendance,
        IReadOnlyDictionary<int,WorkerPopularityState> worldSnapshot,IReadOnlyList<WorkerShowParticipation> participants,
        IReadOnlyDictionary<int,string> geography,IEnumerable<WorkerBroadcastExposure> broadcasts,
        IReadOnlySet<(int ScheduleUID,int WorkerUID)> processed,WorkerShowPolicies policies,MomentumSnapshot? momentum=null)
    {
        StandardSpillover.ValidateGeography(geography);
        if(momentum is not null&&momentum.CompanyUID!=show.CompanyUID)throw new ArgumentException("Momentum snapshot company mismatch.");
        if(show.Status!=ScheduledShowStatus.Completed||show.ScheduleUID<=0||show.CompanyUID<=0||!geography.ContainsKey(show.Region)||
            attendance<0||!Enum.IsDefined(type)||participants.Select(p=>p.WorkerUID).Distinct().Count()!=participants.Count)
            throw new ArgumentException("Authoritative completed show and unique worker participation required.");
        foreach(var p in participants)ValidateParticipation(p);
        if(participants.Count==0||participants.All(p=>processed.Contains((show.ScheduleUID,p.WorkerUID))))return new(show.ScheduleUID,false,Array.Empty<WorkerPopularityResult>());
        if(participants.Any(p=>processed.Contains((show.ScheduleUID,p.WorkerUID))))
            throw new InvalidOperationException("Partial occurrence replay requires original saved result/snapshot.");
        var required=participants.Select(p=>p.WorkerUID).Concat(participants.SelectMany(p=>p.Appearances.Where(a=>a.Match is not null)
            .SelectMany(a=>a.Match!.Opposition.Select(o=>o.WorkerUID)))).Distinct().ToArray();
        var snapshot=required.ToDictionary(id=>id,id=>
        {
            if(!worldSnapshot.TryGetValue(id,out var s)||s.WorkerUID!=id)throw new InvalidOperationException("Missing global pre-show worker state.");
            return PreserveSaved(s,geography);
        });
        var pre=geography.Keys.ToDictionary(region=>region,region=>(IReadOnlyDictionary<int,int>)snapshot.ToDictionary(x=>x.Key,x=>x.Value.Regions.Single(r=>r.RegionUID==region).Popularity));
        var coverage=WorkerPopularityRules.BroadcastFactors(show.ShowDate,type,geography,broadcasts,policies.ZeroExpectedAudience,policies.DelayedBroadcast);
        decimal live=WorkerPopularityRules.AttendanceFactor(attendance);
        var terms=WorkerPopularityRules.ShowTerms(type);var results=new List<WorkerPopularityResult>();
        foreach(var p in participants)
        {
            var s=snapshot[p.WorkerUID];
            bool house=type==PopularityShowType.House,normal=!house&&p.Appearances.Count>0;
            var passiveChoices=p.PassiveDuties.Where(d=>d.Duty!=PassivePublicDuty.Backstage).ToArray();
            PassiveDutyAppearance? passive=null;
            if(!house&&!normal&&passiveChoices.Length>0)
            {
                passive=passiveChoices.Length==1?passiveChoices[0]:policies.ChoosePassive(Array.AsReadOnly(passiveChoices));
                if(!passiveChoices.Contains(passive))throw new InvalidOperationException("Select one qualifying passive role.");
            }
            bool eligible=house?p.HouseParticipant:normal||passive is not null;
            if(!eligible){results.Add(Unchanged(s,geography));continue;}
            bool reset=house||normal||(p.PassiveResetsInactivity??throw new InvalidOperationException("Resolve passive activity reset eligibility."));
            var metadata=reset?PublicActivity(s,show.ShowDate):s;
            int average=normal?WorkerPopularityRules.AverageCrowd(p.Appearances.Select(a=>a.Crowd)):0;
            var perf=p.Appearances.Where(a=>a.Performance.HasValue).Select(a=>a.Performance!.Value).ToArray();
            decimal performance=normal?WorkerPopularityRules.PerformanceFactor(perf.Length==0?null:perf.Average()):1m;
            var direct=s.Regions.ToDictionary(r=>r.RegionUID,r=>
            {
                if(house)return WorkerPopularityRules.HouseGain(r.Popularity,p.HouseParticipant,r.RegionUID==show.Region);
                decimal exposure=coverage[r.RegionUID]+(r.RegionUID==show.Region&&(normal||passive!.PresentedLive)?live:0m);
                if(exposure==0m)return 0m;
                if(passive is not null)
                {
                    decimal passiveEarned=WorkerPopularityRules.PassiveBase(passive.Duty)*terms.Multiplier*exposure;
                    return WorkerPopularityRules.CapShow(momentum?.Popularity(p.WorkerUID,passiveEarned)??passiveEarned,type,r.Popularity);
                }
                decimal basis=WorkerPopularityRules.BaseChange(average,r.Popularity);
                if(basis>0m)basis*=performance;
                var scope=Scope(p,r.RegionUID,r.Popularity,basis,pre[r.RegionUID],policies);
                decimal earned=scope.Change;
                if(earned>0m)earned*=1m+WorkerPopularityRules.PositiveModifier(p.Attributes,p.AppearanceGimmick,false,scope.AdditionalAttributeFraction);
                // 025: use the same frozen pre-show company state as Crowd, before caps/diminishing.
                decimal exposed=earned*terms.Multiplier*exposure;
                return WorkerPopularityRules.CapShow(momentum?.Popularity(p.WorkerUID,exposed)??exposed,type,r.Popularity);
            });
            results.Add(Apply(s,metadata,geography,direct,WorkerPopularityRules.SpilloverModifier(p.Attributes,p.SpilloverGimmick),policies.Floors));
        }
        return new(show.ScheduleUID,true,results.AsReadOnly());
    }
    // External specifically approved awards use their own already-calculated amounts and reach (no ordinary caps).
    // Never apply generic publicity/normal-show modifiers twice to an existing award.
    public static WorkerPopularityResult ApplyExternal(WorkerPopularityState state,string origin,DateOnly date,
        IReadOnlyDictionary<int,string> geography,IReadOnlyDictionary<int,decimal> approvedChanges,bool qualifyingPublicActivity,
        IReadOnlySet<WorkerPopularityEventKey> processed,IReadOnlySet<int> attributes,WorkerGimmickEffects? spilloverGimmick,
        WorkerPopularityFloorPolicy floors)
    {
        state=PreserveSaved(state,geography);
        if(string.IsNullOrWhiteSpace(origin))throw new ArgumentException("Authoritative event identity required.");
        if(processed.Contains(new(state.WorkerUID,origin)))return Unchanged(state,geography);
        var meta=qualifyingPublicActivity?PublicActivity(state,date):state;
        return Apply(state,meta,geography,approvedChanges,WorkerPopularityRules.SpilloverModifier(attributes,spilloverGimmick),floors);
    }
    public static WorkerPopularityResult ApplyPublicity(WorkerPopularityState state,WorkerPublicityEvent evt,
        IReadOnlyDictionary<int,string> geo,IReadOnlySet<int> attributes,WorkerGimmickEffects? publicityGimmick,WorkerGimmickEffects? spilloverGimmick,
        IReadOnlySet<WorkerPopularityEventKey> processed,WorkerPopularityFloorPolicy floors)
    {
        state=PreserveSaved(state,geo);
        if(evt.WorkerUID!=state.WorkerUID||string.IsNullOrWhiteSpace(evt.Origin)||evt.AffectedRegions.Any(r=>!geo.ContainsKey(r)))
            throw new ArgumentException("Use qualified actual publicity and reach.");
        if(processed.Contains(new(state.WorkerUID,evt.Origin)))return Unchanged(state,geo);
        var changes=state.Regions.Where(r=>evt.AffectedRegions.Contains(r.RegionUID)).ToDictionary(r=>r.RegionUID,r=>
            WorkerPopularityRules.PublicityChange(evt.Significance,evt.Outcome,r.Popularity,attributes,publicityGimmick,evt.Mainstream));
        return ApplyExternal(state,evt.Origin,evt.Date,geo,changes,evt.QualifyingPublicActivity,processed,attributes,spilloverGimmick,floors);
    }
    // Exact calendar/initial history policy supplied; never backdate unknown inactivity.
    public static WorkerPopularityResult EndMonth(WorkerPopularityState state,DateOnly monthEnd,IReadOnlyDictionary<int,string> geo,
        Func<DateOnly?,DateOnly,int> inactiveMonths,IReadOnlySet<int> attributes,WorkerGimmickEffects? spilloverGimmick,WorkerPopularityFloorPolicy floors)
    {
        state=PreserveSaved(state,geo);
        if(monthEnd.Day!=DateTime.DaysInMonth(monthEnd.Year,monthEnd.Month))throw new ArgumentException("Use month end.");
        if(state.LastInactivityMonth==monthEnd)return Unchanged(state,geo);
        if(state.LastInactivityMonth.HasValue&&new DateOnly(state.LastInactivityMonth.Value.Year,state.LastInactivityMonth.Value.Month,1).AddMonths(1)!=new DateOnly(monthEnd.Year,monthEnd.Month,1)||
            state.LastPublicActivity>monthEnd)throw new InvalidOperationException("Process consecutive authoritative calendar intervals.");
        decimal loss=WorkerPopularityRules.InactivityLoss(inactiveMonths(state.LastPublicActivity,monthEnd));
        var meta=state with {LastInactivityMonth=monthEnd};
        if(loss==0m){var p=Perception(state,geo);return new(meta,true,Array.Empty<WorkerRegionalChange>(),p,p);}
        return Apply(state,meta,geo,state.Regions.ToDictionary(x=>x.RegionUID,_=>-loss),WorkerPopularityRules.SpilloverModifier(attributes,spilloverGimmick),floors);
    }
    // Historical qualification only, no invented acquisition chance or direct publicity reward.
    // Caller supplies the approved regional/appearance averaging and eligible direct growth interpretation.
    public static bool BreakoutEligible(int worker,DateOnly date,IEnumerable<BreakoutAppearance> history,
        IReadOnlySet<(int WorkerUID,int AttributeUID)> careerAchievements,
        Func<IReadOnlyList<BreakoutAppearance>,decimal> averageCrowdGap,
        Func<IReadOnlyList<BreakoutAppearance>,IReadOnlyDictionary<int,decimal>> regionalDirectGrowth)
    {
        if(worker<=0)throw new ArgumentException("Worker identity required.");
        if(careerAchievements.Contains((worker,495)))return false;
        var window=history.Where(x=>x.Date>=date.AddDays(-90)&&x.Date<=date).ToArray();
        if(window.Any(x=>x.WorkerUID!=worker||x.ScheduleUID<=0||x.RegionUID<=0||x.PreShowPopularity is <0 or >100||x.Crowd is <0m or >100m)||
            window.Select(x=>(x.ScheduleUID,x.RegionUID)).Distinct().Count()!=window.Length)throw new ArgumentException("Invalid actual appearance history.");
        return window.Select(x=>x.ScheduleUID).Distinct().Count()>=10&&averageCrowdGap(Array.AsReadOnly(window))>=15m&&
            regionalDirectGrowth(Array.AsReadOnly(window)).Values.Any(g=>g>=10m);
    }
}
