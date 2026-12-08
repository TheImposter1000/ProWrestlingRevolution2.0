using PWR.Booking;

namespace PWR.Gameplay.Commentary;

// Existing storage codes. Zero appearances have no stored classification.
public enum CommentaryExperienceLevel : byte { VeryLow=1, Low=2, Adequate=3, Excellent=4 }
public enum CommentaryExperienceEffect { NotApplicable, Unclassified, ModeratePenalty, MinorPenalty, NoModifier, ModerateBonus }
public readonly record struct CommentaryPair
{
    public int First { get; }
    public int Second { get; }
    public CommentaryPair(int a,int b)
    {
        if(a<=0||b<=0||a==b)throw new ArgumentException("Pair requires distinct workers.");
        First=Math.Min(a,b); Second=Math.Max(a,b);
    }
}
public sealed record StartingCommentaryExperience(int UID,string RecordName,int Commentator1,int Commentator2,CommentaryExperienceLevel Experience);
public sealed record CommentaryExperienceEntry(int UID,string RecordName,int Commentator1,int Commentator2,CommentaryExperienceLevel Experience,int ShowsTogether)
{
    public CommentaryPair Pair=>new(Commentator1,Commentator2);
}
public sealed record CommentatorSkills(int WorkerUID,decimal PlayByPlay,decimal Colour);
public sealed record CommentaryEvaluation(bool IsBroadcast,bool MissingCommentaryPenalty,decimal? PlayByPlay,decimal? Colour,
    CommentaryExperienceLevel? HighestExperience,CommentaryExperienceEffect ExperienceEffect);
public sealed record CommentaryCompletion(int ScheduleUID,bool Applied,IReadOnlyList<CommentaryExperienceEntry> History,
    IReadOnlyList<CommentaryExperienceEntry> UpdatedPairs,IReadOnlyList<int> SkillDevelopmentWorkerUIDs);

public static class CommentaryExperienceRules
{
    public const int MaximumCommentators=3;
    // TODO(PWR-CE-01): Verify tblCommentaryExperience mappings and proposed Save-only ShowsTogether.
    // TODO(PWR-CE-02): Approve proposed starting counts and reconcile incomplete/duplicate legacy records.
    // TODO(PWR-CE-03): Finalize numerical rating modifiers, zero-appearance evaluation and missing commentary penalty.
    // TODO(PWR-CE-04): Finalize individual skill development and independent Chemistry integration.
    // TODO(PWR-CE-05): Integrate actual broadcast status, assignments, editor, AI and durable completion processing.
    public static CommentaryExperienceLevel? Classify(int shows)
    {
        if(shows<0)throw new ArgumentOutOfRangeException(nameof(shows));
        return shows switch {0=>null,<=25=>CommentaryExperienceLevel.VeryLow,<=75=>CommentaryExperienceLevel.Low,
            <=150=>CommentaryExperienceLevel.Adequate,_=>CommentaryExperienceLevel.Excellent};
    }
    public static int ProposedStartingShows(CommentaryExperienceLevel level)=>level switch
    {
        CommentaryExperienceLevel.VeryLow=>1,CommentaryExperienceLevel.Low=>26,
        CommentaryExperienceLevel.Adequate=>76,CommentaryExperienceLevel.Excellent=>151,
        _=>throw new ArgumentOutOfRangeException(nameof(level))
    };
    private static CommentaryExperienceEntry[] ValidateHistory(IEnumerable<CommentaryExperienceEntry> history)
    {
        var rows=history.ToArray();
        if(rows.Any(r=>r.UID<=0||r.RecordName is null||r.RecordName.Length>255||
            !Enum.IsDefined(r.Experience)||Classify(r.ShowsTogether)!=r.Experience)||
            rows.Select(r=>r.UID).Distinct().Count()!=rows.Length||
            rows.Select(r=>r.Pair).Distinct().Count()!=rows.Length)
            throw new ArgumentException("Invalid or duplicate commentary experience.");
        return rows;
    }
    // New Game supplies the starting policy explicitly; never use it on save load.
    public static IReadOnlyList<CommentaryExperienceEntry> InitializeStarting(IEnumerable<StartingCommentaryExperience> starting,
        Func<CommentaryExperienceLevel,int> startingShows)=>Array.AsReadOnly(ValidateHistory(starting.Select(r=>
            new CommentaryExperienceEntry(r.UID,r.RecordName,r.Commentator1,r.Commentator2,r.Experience,startingShows(r.Experience)))));
    public static IReadOnlyList<CommentaryExperienceEntry> PreserveSaved(IEnumerable<CommentaryExperienceEntry> history)=>
        Array.AsReadOnly(ValidateHistory(history));
    public static bool ValidAssignments(IReadOnlyList<int> workers)=>workers.Count<=MaximumCommentators&&
        workers.All(id=>id>0)&&workers.Distinct().Count()==workers.Count;
    public static IReadOnlyList<CommentaryPair> Pairs(IReadOnlyList<int> workers)
    {
        if(!ValidAssignments(workers))throw new ArgumentException("Assign at most three distinct commentators.");
        var pairs=new List<CommentaryPair>();
        for(int i=0;i<workers.Count;i++)
            for(int j=i+1;j<workers.Count;j++)pairs.Add(new(workers[i],workers[j]));
        return pairs.AsReadOnly();
    }
    public static CommentaryExperienceEffect Effect(CommentaryExperienceLevel? level)=>level switch
    {
        null=>CommentaryExperienceEffect.Unclassified,
        CommentaryExperienceLevel.VeryLow=>CommentaryExperienceEffect.ModeratePenalty,
        CommentaryExperienceLevel.Low=>CommentaryExperienceEffect.MinorPenalty,
        CommentaryExperienceLevel.Adequate=>CommentaryExperienceEffect.NoModifier,
        CommentaryExperienceLevel.Excellent=>CommentaryExperienceEffect.ModerateBonus,
        _=>throw new ArgumentOutOfRangeException(nameof(level))
    };
    // Evaluate before completing this show. Actual occurrence broadcasting is supplied by caller.
    // Chemistry is separate. Unbroadcast shows receive no commentary rating effects.
    public static CommentaryEvaluation Evaluate(bool isBroadcast,IEnumerable<CommentatorSkills> assigned,
        IEnumerable<CommentaryExperienceEntry> history)
    {
        var workers=assigned.ToArray();
        var pairs=Pairs(workers.Select(w=>w.WorkerUID).ToArray());
        if(workers.Any(w=>w.PlayByPlay is <0m or >100m||w.Colour is <0m or >100m))
            throw new ArgumentException("Invalid commentary skill.");
        var entries=ValidateHistory(history).ToDictionary(r=>r.Pair);
        int max=pairs.Select(p=>entries.TryGetValue(p,out var row)?row.ShowsTogether:0).DefaultIfEmpty(0).Max();
        var highest=Classify(max);
        return new(isBroadcast,isBroadcast&&workers.Length==0,
            workers.Length==0?null:workers.Max(w=>w.PlayByPlay),workers.Length==0?null:workers.Max(w=>w.Colour),
            highest,!isBroadcast||pairs.Count==0?CommentaryExperienceEffect.NotApplicable:Effect(highest));
    }
    // Actual completed assignments only. Persist pair updates, individual skill development and
    // existing durable schedule processing checkpoint atomically. No new checkpoint table.
    public static CommentaryCompletion CompleteShow(ScheduledShow show,IReadOnlyList<int> actualCommentators,
        IEnumerable<CommentaryExperienceEntry> history,IReadOnlySet<int> processedScheduleUIDs,
        Func<int> allocateUID,Func<CommentaryPair,string> recordName)
    {
        if(show.Status!=ScheduledShowStatus.Completed||show.ScheduleUID<=0)
            throw new InvalidOperationException("Show must be completed.");
        var pairs=Pairs(actualCommentators);
        var rows=ValidateHistory(history);
        if(processedScheduleUIDs.Contains(show.ScheduleUID))
            return new(show.ScheduleUID,false,Array.AsReadOnly(rows),Array.Empty<CommentaryExperienceEntry>(),Array.Empty<int>());
        var byPair=rows.ToDictionary(r=>r.Pair);
        var used=rows.Select(r=>r.UID).ToHashSet();
        var changes=new List<CommentaryExperienceEntry>();
        foreach(var pair in pairs)
        {
            CommentaryExperienceEntry updated;
            if(byPair.TryGetValue(pair,out var old))
            {
                int count=checked(old.ShowsTogether+1);
                updated=old with {ShowsTogether=count,Experience=Classify(count)!.Value};
            }
            else
            {
                int id=allocateUID();
                string name=recordName(pair);
                if(id<=0||!used.Add(id)||name is null||name.Length>255)
                    throw new InvalidOperationException("Invalid partnership identity.");
                updated=new(id,name,pair.First,pair.Second,CommentaryExperienceLevel.VeryLow,1);
            }
            byPair[pair]=updated;
            changes.Add(updated);
        }
        var result=rows.Select(r=>byPair[r.Pair]).Concat(changes.Where(r=>!rows.Any(old=>old.UID==r.UID))).ToArray();
        return new(show.ScheduleUID,true,Array.AsReadOnly(result),changes.AsReadOnly(),Array.AsReadOnly(actualCommentators.ToArray()));
    }
}
