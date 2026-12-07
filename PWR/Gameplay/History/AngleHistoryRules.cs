namespace PWR.Gameplay.History;

public enum AnglePlacement : byte { PreShow=1,MainShow=2,PostShow=3 }
// Int32 is Access Long Integer. Ratings remain nullable for imported unknown results.
public sealed record AngleHistoryEntry(int UID,string RecordName,int ShowHistory,int AngleOrder,
    int? AngleRating,int? AngleDuration,AnglePlacement AnglePlacement,string? AngleOutput);
public sealed record AngleParticipantHistory(int UID,int AngleHistory,int Worker,string WorkerName,
    int ParticipantOrder,int? IndividualRating);
public sealed record AngleHistoryResult(AngleHistoryEntry Angle,IReadOnlyList<AngleParticipantHistory> Participants);
public sealed record FinalAngleParticipant(int Worker,string RingName,int? IndividualRating);
public sealed record CompletedAngle(string Name,int ShowHistoryUID,int SharedSegmentOrder,AnglePlacement Placement,
    bool Performed,int ActualDurationSeconds,int? FinalRating,string? WrittenOutput,bool PreserveOutput,
    IReadOnlyList<IReadOnlyList<int>> CompletedPartWorkerUIDs,IReadOnlyList<FinalAngleParticipant> FinalParticipants);
public readonly record struct HistoricalSegmentOrder(int Order,AnglePlacement Placement);

public static class AngleHistoryRules
{
    // TODO(PWR-AH-01): Verify/migrate three approved Long Integer fields and related relationships/queries;
    // review Show History UID capacity separately. Preserve IDs and existing AngleOutput.
    // TODO(PWR-AH-02): Finalize aggregate individual angle performance rating in Angle Booking; history never calculates ratings.
    // TODO(PWR-AH-03): Connect completed-show transaction, ID allocation and history display; prevent duplicate writes.
    public static bool ValidRating(int? rating)=>rating is null or >=0 and <=100;
    public static string FormatDuration(int? seconds)
    {
        if(seconds is null) return "";
        if(seconds.Value<0) throw new ArgumentOutOfRangeException(nameof(seconds));
        return $"{seconds.Value/60:00}:{seconds.Value%60:00}";
    }

    public static bool ValidSharedSequence(IEnumerable<HistoricalSegmentOrder> segments)
    {
        var rows=segments.ToArray();
        return rows.All(r=>r.Order>0 && Enum.IsDefined(r.Placement)) &&
            rows.Select(r=>r.Order).Distinct().Count()==rows.Length;
    }

    public static int AllocateLongUID(ISet<int> used)
    {
        // Same positive first-unused convention as the legacy history allocator.
        for(long id=1;id<=int.MaxValue;id++) if(used.Add((int)id)) return (int)id;
        throw new InvalidOperationException("No positive Access Long Integer UID remains.");
    }

    // Input contains final aggregate ratings from Angle Booking, and worker IDs from performed parts.
    // One result per completed angle; no separate persisted part records.
    public static AngleHistoryResult? Create(CompletedAngle completed,ISet<int> usedAngleIDs,ISet<int> usedParticipantIDs)
    {
        if(!completed.Performed) return null;
        if(completed.ShowHistoryUID<=0 || completed.SharedSegmentOrder<=0 ||
            !Enum.IsDefined(completed.Placement) || completed.ActualDurationSeconds<0 ||
            !ValidRating(completed.FinalRating) || completed.FinalRating is null ||
            completed.CompletedPartWorkerUIDs.Count is <1 or >5)
            throw new ArgumentException("Invalid completed angle.",nameof(completed));
        var participants=completed.FinalParticipants.ToArray();
        var expected=completed.CompletedPartWorkerUIDs.SelectMany(p=>p).ToHashSet();
        if(participants.Any(p=>p.Worker<=0 || !ValidRating(p.IndividualRating) || p.IndividualRating is null ||
            string.IsNullOrWhiteSpace(p.RingName)) ||
            participants.Select(p=>p.Worker).Distinct().Count()!=participants.Length ||
            !expected.SetEquals(participants.Select(p=>p.Worker)))
            throw new ArgumentException("Supply one final participant rating and historical name per performed worker.");
        var angleID=AllocateLongUID(usedAngleIDs);
        var rows=participants.Select((p,i)=>new AngleParticipantHistory(AllocateLongUID(usedParticipantIDs),
            angleID,p.Worker,p.RingName,i+1,p.IndividualRating)).ToArray();
        return new(new(angleID,completed.Name,completed.ShowHistoryUID,completed.SharedSegmentOrder,
            completed.FinalRating,completed.ActualDurationSeconds,completed.Placement,
            completed.PreserveOutput?completed.WrittenOutput:null),Array.AsReadOnly(rows));
    }
}
