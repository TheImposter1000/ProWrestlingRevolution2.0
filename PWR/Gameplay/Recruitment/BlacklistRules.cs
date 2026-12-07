namespace PWR.Gameplay.Recruitment;

// Original worker identity, not a display name or Alter Ego.
// These two properties describe the existing tblBlacklist fields, not a schema migration.
public sealed record BlacklistEntry(int WorkerUID, DateOnly BlacklistDate);

// Personal state for one saved game. Deliberately contains no employer/company ID.
// Snapshots are immutable to callers; employment changes do not change this state.
public sealed class PlayerRecruitmentPreferences
{
    public IReadOnlyList<BlacklistEntry> Blacklist { get; }
    public IReadOnlyList<int> ShortlistWorkerUIDs { get; }

    public PlayerRecruitmentPreferences(IEnumerable<BlacklistEntry> blacklist, IEnumerable<int> shortlistWorkerUIDs)
    {
        ArgumentNullException.ThrowIfNull(blacklist);
        ArgumentNullException.ThrowIfNull(shortlistWorkerUIDs);
        var entries = blacklist.ToArray();
        if (entries.Select(e => e.WorkerUID).Distinct().Count() != entries.Length)
            throw new ArgumentException("A worker may have only one Blacklist record.", nameof(blacklist));
        var blocked = entries.Select(e => e.WorkerUID).ToHashSet();
        Blacklist = Array.AsReadOnly(entries);
        // Blacklist takes precedence even if a loaded Shortlist contains a stale entry.
        ShortlistWorkerUIDs = Array.AsReadOnly(shortlistWorkerUIDs.Distinct().Where(id => !blocked.Contains(id)).ToArray());
    }

    public bool IsBlacklisted(int originalWorkerUID) => Blacklist.Any(e => e.WorkerUID == originalWorkerUID);
    public bool IsShortlisted(int originalWorkerUID) => ShortlistWorkerUIDs.Contains(originalWorkerUID);
}

// Explicit contexts avoid applying a recruitment preference as a global worker-visibility filter.
public enum WorkerAccessContext
{
    CharactersSearch, TalentScout, LocalHiring, Shortlist,
    Blacklist, WorkerProfile, Roster, CompanyManagement, Booking,
    HistoricalRecords, CompletedShowResults, Rankings, PwrDaily,
    OtherUnaffected
}

public enum BlacklistGameplayPhase { AM, PM }

// This is a view projection of current worker information, not an additional stored Blacklist field.
public sealed record BlacklistWorkerDetails(int WorkerUID, string Name, string Picture, string EmploymentStatus);
public sealed record BlacklistDisplayEntry(BlacklistEntry Entry, BlacklistWorkerDetails? Worker);

public static class BlacklistRules
{
    // TODO(PWR-BL-01): Verify actual tblBlacklist field types and unique identity handling.
    // Persist only WorkerUID and BlacklistDate in the player's save; no new fields or tables.
    // TODO(PWR-BL-02): Connect profile/recruitment commands, atomic Shortlist removal, and AM/PM navigation.
    // Integrate the explicit recruitment filters; do not apply them to AI, contracts or world visibility.

    public static bool CanAccess(BlacklistGameplayPhase phase) =>
        phase is BlacklistGameplayPhase.AM or BlacklistGameplayPhase.PM;

    // Return a new personal preference snapshot. The caller persists both changes atomically.
    // Adding an already-blacklisted worker is a no-op, retaining the original date.
    public static PlayerRecruitmentPreferences Add(PlayerRecruitmentPreferences state, int originalWorkerUID,
        DateOnly gameDate)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (state.IsBlacklisted(originalWorkerUID)) return state;
        return new PlayerRecruitmentPreferences(
            state.Blacklist.Append(new BlacklistEntry(originalWorkerUID, gameDate)),
            state.ShortlistWorkerUIDs.Where(id => id != originalWorkerUID));
    }

    // Do not automatically shortlist a removed worker. There is no expiry operation.
    public static PlayerRecruitmentPreferences Remove(PlayerRecruitmentPreferences state, int originalWorkerUID)
    {
        ArgumentNullException.ThrowIfNull(state);
        return !state.IsBlacklisted(originalWorkerUID) ? state :
            new PlayerRecruitmentPreferences(state.Blacklist.Where(e => e.WorkerUID != originalWorkerUID),
                state.ShortlistWorkerUIDs);
    }

    public static bool CanShortlist(PlayerRecruitmentPreferences state, int originalWorkerUID) =>
        !state.IsBlacklisted(originalWorkerUID);

    // Guard for future Shortlist integration. Do not change the Blacklist implicitly.
    public static PlayerRecruitmentPreferences AddToShortlist(PlayerRecruitmentPreferences state, int originalWorkerUID)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (!CanShortlist(state, originalWorkerUID) || state.IsShortlisted(originalWorkerUID)) return state;
        return new PlayerRecruitmentPreferences(state.Blacklist, state.ShortlistWorkerUIDs.Append(originalWorkerUID));
    }

    // This predicate adds no restrictions to unrelated eligibility rules. Existing employees
    // remain accessible through roster/management/booking and profiles, even when blacklisted.
    public static bool AllowsWorker(PlayerRecruitmentPreferences state, int originalWorkerUID,
        WorkerAccessContext context, bool playerRecruitment)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (!playerRecruitment) return true;
        return context switch
        {
            WorkerAccessContext.CharactersSearch or WorkerAccessContext.TalentScout or
            WorkerAccessContext.LocalHiring or WorkerAccessContext.Shortlist => !state.IsBlacklisted(originalWorkerUID),
            _ => true
        };
    }

    public static IEnumerable<T> Filter<T>(PlayerRecruitmentPreferences state, IEnumerable<T> workers,
        Func<T,int> originalWorkerUID, WorkerAccessContext context, bool playerRecruitment)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(workers);
        ArgumentNullException.ThrowIfNull(originalWorkerUID);
        if (!playerRecruitment || context is not (WorkerAccessContext.CharactersSearch or
            WorkerAccessContext.TalentScout or WorkerAccessContext.LocalHiring or WorkerAccessContext.Shortlist))
            return workers;
        var blocked = state.Blacklist.Select(e => e.WorkerUID).ToHashSet();
        return workers.Where(w => !blocked.Contains(originalWorkerUID(w)));
    }

    // Resolve live profile information each time; no cached picture, employment status or Alter Ego.
    // Retain an entry if the profile lookup fails rather than silently deleting save data.
    public static IReadOnlyList<BlacklistDisplayEntry> DisplayEntries(PlayerRecruitmentPreferences state,
        Func<int,BlacklistWorkerDetails?> currentWorker)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(currentWorker);
        return Array.AsReadOnly(state.Blacklist.Select(entry =>
        {
            var details = currentWorker(entry.WorkerUID);
            if (details is not null && details.WorkerUID != entry.WorkerUID)
                throw new InvalidOperationException("Worker profile does not match original WorkerUID.");
            return new BlacklistDisplayEntry(entry, details);
        }).ToArray());
    }
}
