using PWR.Validation;
namespace PWR.Gameplay.Broadcasting;

public enum OriginalProgrammingType : byte { Documentary=1,BehindTheScenes,RealityShow,InterviewShow,CountdownShow,TrainingSeries,OriginalSeries }
public enum ProductionFormat { Standalone,LimitedSeries,RecurringSeries }
public enum ProductionMethod { Individual,Continuous,FullSeason }
public enum EpisodeStatus { Planned,InProduction,ReadyForRelease,Scheduled,Released,Cancelled }
public enum ReleaseStrategy { Individual,Scheduled,Weekly,Biweekly,Monthly,FullSeason }
public enum ProductionCostTier { VeryLow,Low,Moderate,High,VeryHigh }
public enum ProgrammeSubjectType { Event,Storyline,Championship,Faction,TrainingFacility,Worker }
public sealed record ProgrammeSubject(ProgrammeSubjectType Type,int UID);
public sealed record OriginalProgramme(int UID,int BroadcasterUID,string Name,string Description,
    OriginalProgrammingType Type,ProductionFormat Format,IReadOnlyList<int> FeaturedWorkers,DateOnly CreatedOn);
public sealed record OriginalEpisode(int UID,int Number,string Name,string Description,IReadOnlyList<int> FeaturedWorkers,
    ProgrammeSubject? Subject,EpisodeStatus Status,DateOnly? ProductionStart=null,DateOnly? ProductionEnd=null,
    DateOnly? ScheduledRelease=null,DateOnly? ActualRelease=null,decimal? Reception=null,long? InitialViewership=null);
public sealed record OriginalSeason(int UID,int ProgrammeUID,int Number,ProductionMethod Method,
    ReleaseStrategy? Strategy,IReadOnlyList<OriginalEpisode> Episodes,decimal ProductionCost,DateOnly? ProductionStart=null,
    DateOnly? ProductionEnd=null);
public sealed record ProgrammeBroadcast(int UID,int BroadcasterUID,int EpisodeUID,DateOnly Date,bool IsRerun,
    long Viewership,decimal AdvertisingRevenue);
public sealed record EpisodeRelease(OriginalEpisode Episode,ProgrammeBroadcast Broadcast,IReadOnlyList<int> FeaturedWorkerUIDs);
public sealed record ProgrammeRotation(int BroadcasterUID,int ProgrammeUID,bool Active,DateOnly AddedOn,DateOnly? LastBroadcastOn);
public static class OriginalProgrammingRules
{
    // TODO(PWR-OP-01): Finalize production costs, periods and quality using Production Values, type, method and episode count.
    // TODO(PWR-OP-02): Finalize individual/continuous production scheduling, commercial weekly default and release sequencing.
    // TODO(PWR-OP-03): Finalize reception, premiere audience, one-time worker exposure and subscriber/loyalty effects.
    // TODO(PWR-OP-04): Finalize commercial rerun audience, rotation scheduling, history and advertising revenue.
    // TODO(PWR-OP-05): Finalize renewal, cancellation, type-change, AI and transactional persistence policies.
    public static bool SupportsMethod(BroadcastType type,ProductionMethod method)=>
        Enum.IsDefined(method)&&(type==BroadcastType.InternetSubscription||
        type==BroadcastType.InternetCommercial&&method==ProductionMethod.FullSeason);
    public static bool SupportsRelease(BroadcastType type,ReleaseStrategy strategy)=>
        Enum.IsDefined(strategy)&&(type==BroadcastType.InternetSubscription||
        type==BroadcastType.InternetCommercial&&strategy==ReleaseStrategy.Weekly);
    public static ProductionCostTier CostTier(OriginalProgrammingType type)=>type switch
    {
        OriginalProgrammingType.InterviewShow=>ProductionCostTier.VeryLow,
        OriginalProgrammingType.CountdownShow or OriginalProgrammingType.TrainingSeries=>ProductionCostTier.Low,
        OriginalProgrammingType.BehindTheScenes=>ProductionCostTier.Moderate,
        OriginalProgrammingType.Documentary or OriginalProgrammingType.RealityShow=>ProductionCostTier.High,
        OriginalProgrammingType.OriginalSeries=>ProductionCostTier.VeryHigh,_=>throw new ArgumentOutOfRangeException(nameof(type))
    };
    public static OriginalProgramme CreateProgramme(OwnedBroadcaster b,int uid,string name,string description,
        OriginalProgrammingType type,ProductionFormat format,IEnumerable<int> workers,DateOnly date)
    {
        if(!OwnedBroadcasterRules.Operational(b,date)||!OwnedBroadcasterRules.HasProgramming(b.Definition.Type)||
            uid<=0||string.IsNullOrWhiteSpace(name)||!Enum.IsDefined(type)||!Enum.IsDefined(format))
            throw new InvalidOperationException("Invalid programme.");
        DescriptiveTextRules.Validate(description,nameof(description));
        // No employment, injury, retirement or availability filter.
        return new(uid,b.Definition.Id,name,description,type,format,Array.AsReadOnly(workers.Distinct().ToArray()),date);
    }
    public static bool CanRenew(OriginalProgramme programme,OriginalSeason current)=>
        programme.Format==ProductionFormat.RecurringSeries&&current.ProgrammeUID==programme.UID&&
        current.Episodes.Count>0&&current.Episodes.All(e=>e.Status==EpisodeStatus.Released);
    public static OriginalSeason CreateSeason(OriginalProgramme programme,OwnedBroadcaster b,int uid,
        ProductionMethod method,IEnumerable<OriginalEpisode> episodes,OriginalSeason? previous=null)
    {
        var rows=episodes.OrderBy(e=>e.Number).ToArray();
        foreach(var episode in rows)DescriptiveTextRules.Validate(episode.Description,nameof(episode.Description));
        if(programme.BroadcasterUID!=b.Definition.Id||b.ClosedOn.HasValue||uid<=0||!SupportsMethod(b.Definition.Type,method)||
            rows.Length==0||programme.Format==ProductionFormat.Standalone&&rows.Length!=1||
            previous is not null&&!CanRenew(programme,previous)||rows.Select(e=>e.UID).Distinct().Count()!=rows.Length||
            !rows.Select(e=>e.Number).SequenceEqual(Enumerable.Range(1,rows.Length))||
            rows.Any(e=>e.UID<=0||e.Status!=EpisodeStatus.Planned||string.IsNullOrWhiteSpace(e.Name)))
            throw new InvalidOperationException("Invalid season.");
        return new(uid,programme.UID,previous is null?1:checked(previous.Number+1),method,
            b.Definition.Type==BroadcastType.InternetCommercial?ReleaseStrategy.Weekly:null,
            Array.AsReadOnly(rows.Select(e=>e with {FeaturedWorkers=Array.AsReadOnly(e.FeaturedWorkers.Distinct().ToArray())}).ToArray()),0m);
    }
    // Caller supplies cost determined automatically by production policy, never player budget.
    public static OriginalSeason StartProduction(OriginalSeason season,OwnedBroadcaster b,DateOnly date,
        IEnumerable<int> episodeUIDs,decimal calculatedCost)
    {
        var selected=episodeUIDs.ToHashSet();
        if(!OwnedBroadcasterRules.Operational(b,date)||!SupportsMethod(b.Definition.Type,season.Method)||calculatedCost<0m||
            selected.Count==0||selected.Any(id=>!season.Episodes.Any(e=>e.UID==id&&e.Status==EpisodeStatus.Planned))||
            season.Method==ProductionMethod.FullSeason&&selected.Count!=season.Episodes.Count||
            season.Method==ProductionMethod.Individual&&selected.Count!=1)
            throw new InvalidOperationException("Invalid production start.");
        return season with {ProductionStart=season.ProductionStart??date,ProductionCost=season.ProductionCost+calculatedCost,
            Episodes=Array.AsReadOnly(season.Episodes.Select(e=>selected.Contains(e.UID)?
                e with {Status=EpisodeStatus.InProduction,ProductionStart=date}:e).ToArray())};
    }
    // Production completion grants no audience effects. Commercial episodes receive automatic weekly dates.
    public static OriginalSeason CompleteProduction(OriginalSeason season,OwnedBroadcaster b,DateOnly date,
        IEnumerable<int> episodeUIDs,DateOnly? approvedCommercialPremiere=null)
    {
        var selected=episodeUIDs.ToHashSet();
        if(!OwnedBroadcasterRules.Operational(b,date)||!SupportsMethod(b.Definition.Type,season.Method)||
            selected.Count==0||selected.Any(id=>!season.Episodes.Any(e=>e.UID==id&&e.Status==EpisodeStatus.InProduction&&e.ProductionStart<=date))||
            season.Method==ProductionMethod.FullSeason&&selected.Count!=season.Episodes.Count)
            throw new InvalidOperationException("Invalid completion.");
        bool commercial=b.Definition.Type==BroadcastType.InternetCommercial;
        var first=approvedCommercialPremiere??date;
        if(commercial&&first<date)throw new ArgumentException("Premiere cannot precede completion.");
        var rows=season.Episodes.Select(e=>!selected.Contains(e.UID)?e:e with
        {
            Status=commercial?EpisodeStatus.Scheduled:EpisodeStatus.ReadyForRelease,ProductionEnd=date,
            ScheduledRelease=commercial?first.AddDays(checked((e.Number-1)*7)):null
        }).ToArray();
        return season with {Episodes=Array.AsReadOnly(rows),
            ProductionEnd=rows.All(e=>e.ProductionEnd.HasValue)?date:null};
    }
    public static OriginalSeason ScheduleSubscription(OriginalSeason season,OwnedBroadcaster b,
        ReleaseStrategy strategy,IEnumerable<int> episodeUIDs,DateOnly today,DateOnly firstRelease)
    {
        var selected=episodeUIDs.ToHashSet();
        if(!OwnedBroadcasterRules.Operational(b,today)||b.Definition.Type!=BroadcastType.InternetSubscription||
            !SupportsRelease(b.Definition.Type,strategy)||firstRelease<today||selected.Count==0||
            selected.Any(id=>!season.Episodes.Any(e=>e.UID==id&&e.Status is EpisodeStatus.ReadyForRelease or EpisodeStatus.Scheduled))||
            (strategy is ReleaseStrategy.Individual or ReleaseStrategy.Scheduled)&&selected.Count!=1||
            strategy==ReleaseStrategy.FullSeason&&selected.Count!=season.Episodes.Count)
            throw new InvalidOperationException("Only completed subscription content may be scheduled.");
        int i=0;
        var rows=season.Episodes.OrderBy(e=>e.Number).Select(e=>
        {
            if(!selected.Contains(e.UID))return e;
            int index=i++;
            var release=strategy switch {ReleaseStrategy.Weekly=>firstRelease.AddDays(index*7),
                ReleaseStrategy.Biweekly=>firstRelease.AddDays(index*14),ReleaseStrategy.Monthly=>firstRelease.AddMonths(index),
                _=>firstRelease};
            return e with {Status=EpisodeStatus.Scheduled,ScheduledRelease=release};
        }).ToArray();
        return season with {Strategy=strategy,Episodes=Array.AsReadOnly(rows)};
    }
    public static bool Due(OriginalEpisode episode,DateOnly date)=>
        episode.Status==EpisodeStatus.Scheduled&&episode.ScheduledRelease.HasValue&&episode.ScheduledRelease<=date;
    public static bool HasAudienceValue(OriginalEpisode e)=>e.Status==EpisodeStatus.Released;
    public static EpisodeRelease Release(OriginalProgramme programme,OriginalEpisode episode,OwnedBroadcaster b,
        DateOnly date,int historyUID,bool manual,decimal reception,long viewers,decimal advertising,
        IReadOnlySet<int> previouslyReleasedEpisodeUIDs)
    {
        bool commercial=b.Definition.Type==BroadcastType.InternetCommercial;
        if(programme.BroadcasterUID!=b.Definition.Id||!OwnedBroadcasterRules.Operational(b,date)||
            !OwnedBroadcasterRules.HasProgramming(b.Definition.Type)||historyUID<=0||
            previouslyReleasedEpisodeUIDs.Contains(episode.UID)||
            !(Due(episode,date)||!commercial&&manual&&episode.Status==EpisodeStatus.ReadyForRelease)||
            commercial&&manual||reception is <0m or >100m||viewers<0||advertising<0m||!commercial&&advertising!=0m)
            throw new InvalidOperationException("Episode cannot be released.");
        var released=episode with {Status=EpisodeStatus.Released,ActualRelease=date,Reception=reception,InitialViewership=viewers};
        return new(released,new(historyUID,b.Definition.Id,episode.UID,date,false,viewers,advertising),
            Array.AsReadOnly(programme.FeaturedWorkers.Concat(episode.FeaturedWorkers).Distinct().ToArray()));
    }
    public static OriginalSeason ApplyRelease(OriginalSeason season,EpisodeRelease release)
    {
        var old=season.Episodes.Single(e=>e.UID==release.Episode.UID);
        if(old.Status==EpisodeStatus.Released)throw new InvalidOperationException("Episode already released.");
        return season with {Episodes=Array.AsReadOnly(season.Episodes.Select(e=>e.UID==old.UID?release.Episode:e).ToArray())};
    }
    public static IReadOnlyList<int> OnDemandCatalogue(OwnedBroadcaster b,IEnumerable<OriginalEpisode> episodes,DateOnly date)=>
        OwnedBroadcasterRules.Operational(b,date)&&b.Definition.Type==BroadcastType.InternetSubscription?
        Array.AsReadOnly(episodes.Where(HasAudienceValue).Select(e=>e.UID).Distinct().ToArray()):Array.Empty<int>();
    public static ProgrammeRotation SetRotation(OwnedBroadcaster b,OriginalProgramme programme,
        IEnumerable<OriginalEpisode> episodes,bool active,DateOnly date,ProgrammeRotation? previous=null)
    {
        if(!OwnedBroadcasterRules.Operational(b,date)||b.Definition.Type!=BroadcastType.InternetCommercial||
            programme.BroadcasterUID!=b.Definition.Id||active&&!episodes.Any(HasAudienceValue))
            throw new InvalidOperationException("Ineligible rerun rotation.");
        return new(b.Definition.Id,programme.UID,active,previous?.AddedOn??date,previous?.LastBroadcastOn);
    }
    public static ProgrammeBroadcast Rerun(OwnedBroadcaster b,ProgrammeRotation rotation,OriginalProgramme programme,
        OriginalEpisode episode,DateOnly date,int historyUID,long viewers,decimal advertising)
    {
        if(!OwnedBroadcasterRules.Operational(b,date)||b.Definition.Type!=BroadcastType.InternetCommercial||
            !rotation.Active||rotation.BroadcasterUID!=b.Definition.Id||rotation.ProgrammeUID!=programme.UID||
            programme.BroadcasterUID!=b.Definition.Id||!HasAudienceValue(episode)||episode.ActualRelease>date||
            viewers<0||advertising<0m||historyUID<=0)throw new InvalidOperationException("Rerun is not authorized.");
        // No production expense or worker exposure award on this result.
        return new(historyUID,b.Definition.Id,episode.UID,date,true,viewers,advertising);
    }
    public static OriginalEpisode Cancel(OriginalEpisode episode)=>
        episode.Status is EpisodeStatus.Released or EpisodeStatus.Cancelled?throw new InvalidOperationException("Cannot cancel historical release."):
        episode with {Status=EpisodeStatus.Cancelled,ScheduledRelease=null};
}
