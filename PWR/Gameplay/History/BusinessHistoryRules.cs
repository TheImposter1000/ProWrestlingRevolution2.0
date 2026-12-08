namespace PWR.Gameplay.History;

// Existing employment codes supplied by the 013 specification.
public enum BusinessEmploymentType : byte
{
    Owner=1, HeadBooker=2, OwnerAndHeadBooker=3, Executive=4, CreativeTeamMember=5, TalentRelations=6
}

// Domain projection of tblBusinessHistory. Preserve unknown imported dates, never invent them.
// New gameplay records always receive an actual StartDate.
public sealed record BusinessHistoryEntry(int UID,int WorkerUID,int CompanyUID,
    BusinessEmploymentType EmploymentType,DateOnly? StartDate,DateOnly? EndDate);
public sealed record BusinessHistoryChange(IReadOnlyList<BusinessHistoryEntry> History,
    IReadOnlyList<BusinessHistoryEntry> Started,IReadOnlyList<BusinessHistoryEntry> Ended);

public static class BusinessHistoryRules
{
    // TODO(PWR-BH-01): Verify both physical tblBusinessHistory schemas, existing IDs, RecordName/status
    // mapping and nullable historical dates. Retain original editor fields and six approved codes.
    // TODO(PWR-BH-02): Confirm concurrent management positions, combined Owner/Head Booker treatment,
    // same-day transitions and interpretation of imported open-ended records against actual appointments.
    // TODO(PWR-BH-03): Integrate authoritative management changes for every player/AI company,
    // starting data, profile display and atomic history persistence. No employment or performance effects.

    public static string EmploymentName(BusinessEmploymentType type)=>type switch
    {
        BusinessEmploymentType.Owner=>"Owner",
        BusinessEmploymentType.HeadBooker=>"Head Booker",
        BusinessEmploymentType.OwnerAndHeadBooker=>"Owner and Head Booker",
        BusinessEmploymentType.Executive=>"Executive",
        BusinessEmploymentType.CreativeTeamMember=>"Creative Team Member",
        BusinessEmploymentType.TalentRelations=>"Talent Relations",
        _=>throw new ArgumentOutOfRangeException(nameof(type))
    };

    public static bool ValidEntry(BusinessHistoryEntry entry)=>
        entry.UID>0&&entry.WorkerUID>0&&entry.CompanyUID>0&&Enum.IsDefined(entry.EmploymentType)&&
        (!entry.StartDate.HasValue||!entry.EndDate.HasValue||entry.EndDate.Value>=entry.StartDate.Value);

    // Open-ended entries represent ongoing positions, pending verification of legacy status mapping.
    public static bool Ongoing(BusinessHistoryEntry entry)=>!entry.EndDate.HasValue;

    // Resolve the existing combined classification without creating duplicate owner/booker records.
    // Other independently held management positions remain separate records for review.
    public static IReadOnlyList<BusinessEmploymentType> NormalizePositions(IEnumerable<BusinessEmploymentType> positions)
    {
        var roles=positions.ToHashSet();
        if(roles.Any(r=>!Enum.IsDefined(r)))throw new ArgumentException("Unknown business employment type.");
        if(roles.Contains(BusinessEmploymentType.OwnerAndHeadBooker)||
            roles.Contains(BusinessEmploymentType.Owner)&&roles.Contains(BusinessEmploymentType.HeadBooker))
        {
            roles.Remove(BusinessEmploymentType.Owner);
            roles.Remove(BusinessEmploymentType.HeadBooker);
            roles.Add(BusinessEmploymentType.OwnerAndHeadBooker);
        }
        return Array.AsReadOnly(roles.OrderBy(r=>(byte)r).ToArray());
    }

    private static BusinessHistoryEntry[] ValidateHistory(IEnumerable<BusinessHistoryEntry> history)
    {
        var rows=history.ToArray();
        if(rows.Any(r=>!ValidEntry(r))||rows.Select(r=>r.UID).Distinct().Count()!=rows.Length)
            throw new ArgumentException("Invalid or duplicate business history identity.");
        return rows;
    }

    // Import preserves the original identities and dates. Do not synthesize a new employment term
    // merely because a game is initialized or loaded.
    public static IReadOnlyList<BusinessHistoryEntry> PreserveStartingHistory(IEnumerable<BusinessHistoryEntry> history)=>
        Array.AsReadOnly(ValidateHistory(history));

    // Supply the complete current position set for this worker/company pair, after the actual
    // management change has been approved. An empty set explicitly ends all of this pair's positions.
    // Other workers/companies and completed history are untouched. The same rules serve player and AI.
    public static BusinessHistoryChange ReconcilePositions(int workerUID,int companyUID,DateOnly date,
        IEnumerable<BusinessEmploymentType> currentPositions,IEnumerable<BusinessHistoryEntry> history,
        Func<int> allocateUID)
    {
        if(workerUID<=0||companyUID<=0)throw new ArgumentException("Invalid employment identity.");
        var rows=ValidateHistory(history);
        var desired=NormalizePositions(currentPositions);
        var scoped=rows.Where(r=>r.WorkerUID==workerUID&&r.CompanyUID==companyUID).ToArray();
        var active=scoped.Where(Ongoing).ToArray();
        if(active.Select(r=>r.EmploymentType).Distinct().Count()!=active.Length||
            scoped.Any(r=>r.StartDate.HasValue&&r.StartDate.Value>date||
                r.EndDate.HasValue&&r.EndDate.Value>date))
            throw new InvalidOperationException("Resolve duplicate active or future-dated employment records first.");

        var ended=active.Where(r=>!desired.Contains(r.EmploymentType))
            .Select(r=>r with {EndDate=date}).ToArray();
        var endedByID=ended.ToDictionary(r=>r.UID);
        var used=rows.Select(r=>r.UID).ToHashSet();
        var started=new List<BusinessHistoryEntry>();
        foreach(var role in desired.Where(r=>!active.Any(a=>a.EmploymentType==r)))
        {
            var uid=allocateUID();
            if(uid<=0||!used.Add(uid))throw new InvalidOperationException("Duplicate or invalid history UID.");
            started.Add(new(uid,workerUID,companyUID,role,date,null));
        }
        var result=rows.Select(r=>endedByID.TryGetValue(r.UID,out var replacement)?replacement:r)
            .Concat(started).ToArray();
        return new(Array.AsReadOnly(result),started.AsReadOnly(),Array.AsReadOnly(ended));
    }

    // Pure worker-profile projection, never a source of hiring, skill or performance modifiers.
    public static IReadOnlyList<BusinessHistoryEntry> WorkerHistory(int workerUID,IEnumerable<BusinessHistoryEntry> history)=>
        Array.AsReadOnly(history.Where(r=>r.WorkerUID==workerUID).ToArray());
}
