using PWR.Gameplay.ChildCompanies;
using PWR.Services;
using PWR.Simulation;
using Category = PWR.Services.InsiderAwardCategory;

namespace PWR.Gameplay.Awards;

// These are logical evidence roles, not new persisted classification IDs.
public enum AwardPerformanceRole { Wrestler, Manager, PlayByPlay, ColourCommentator, Referee }
public enum AwardSubjectKind { Worker, TagTeam, Match, Card, Company }

public sealed record AwardPeriod(DateOnly Start, DateOnly End)
{
    public int Year => End.Year;
    public bool Contains(DateOnly date) => date >= Start && date <= End;
    public static AwardPeriod ForYear(DateOnly gameStart, int year)
    {
        if (year < gameStart.Year || year >= 9999) throw new ArgumentOutOfRangeException(nameof(year));
        return new(year == gameStart.Year ? gameStart : new DateOnly(year, 1, 1), new DateOnly(year, 12, 31));
    }

    // Only the actual completed December 31 PM -> January 1 AM boundary generates awards.
    public static AwardPeriod? AtRollover(GameClock completed, GameClock next)
    {
        GameAdvancementRules.Validate(completed);
        GameAdvancementRules.Validate(next);
        if (completed.Phase != GamePhase.PM || next.Phase != GamePhase.AM ||
            completed.GameStartDate != next.GameStartDate || next.CurrentGameDate != completed.CurrentGameDate.AddDays(1))
            throw new ArgumentException("Awards must use the actual completed advancement boundary.");
        return next.CurrentGameDate.DayOfYear == 1 ? ForYear(completed.GameStartDate, completed.CurrentGameDate.Year) : null;
    }
}

public sealed record AwardWorker(int Uid, string Name, int GenderCode, DateOnly? Born);
public sealed record AwardCompany(int Uid, string Name);
public sealed record AwardPerformance(int WorkerUid, string Name, AwardPerformanceRole Role, decimal? Rating, int? Side = null);
// History UIDs, immutable names, and actual recorded scores only. CompanyUid is null for
// a verified independent show; the explicit Independent flag protects ambiguous imports.
public sealed record AwardShow(int Uid, int? CompanyUid, bool Independent, DateOnly Date, string Name,
    string CompanyName, int? ShowDefinitionUid, decimal? Rating);
public sealed record AwardMatch(int Uid, int ShowHistoryUid, int? MatchTypeUid, string Name,
    decimal? Rating, CompanySize? CompanySizeAtMatch, IReadOnlyList<AwardPerformance> Performances);
public sealed record AwardAngle(int Uid, int ShowHistoryUid, IReadOnlyList<AwardPerformance> Performances);
// Source must supply recognized team membership intervals, including disbanded teams.
// Dates are inclusive start / exclusive end; do not infer historical members from today's roster.
public sealed record AwardTeamTenure(int TeamUid, string Name, int FirstUid, int SecondUid, DateOnly From, DateOnly? Until);
public sealed record AwardPopularityWindow(int CompanyUid, DateOnly Start, DateOnly End,
    IReadOnlyDictionary<int, decimal> Beginning, IReadOnlyDictionary<int, decimal> Closing);

public sealed record AwardEvidence(
    IReadOnlyList<AwardWorker> Workers,
    IReadOnlyList<AwardCompany> Companies,
    IReadOnlyList<AwardShow> Shows,
    IReadOnlyList<AwardMatch> Matches,
    IReadOnlyList<AwardAngle> Angles,
    IReadOnlyList<AwardTeamTenure> Teams,
    IReadOnlyList<AwardPopularityWindow> Popularity,
    IReadOnlySet<Category> CompleteCategories);

public sealed record AwardParticipantSnapshot(int WorkerUid, string Name, int? Side);
public sealed record AwardSubject(AwardSubjectKind Kind, int Uid, string Name, int? CompanyUid = null,
    int? ShowHistoryUid = null, int? ShowDefinitionUid = null, int? MatchTypeUid = null,
    DateOnly? Date = null, string? ShowName = null, string? CompanyName = null,
    IReadOnlyList<AwardParticipantSnapshot>? Participants = null)
{
    // Canonical identity is based on the original record UID, not today's display name.
    public string Key => $"{Kind.ToString().ToLowerInvariant()}:{Uid}";
}
public sealed record AwardNominee(AwardSubject Subject, decimal Score, int QualifyingCount, decimal? SecondaryScore = null);
public sealed record AwardRanking(Category Category, IReadOnlyList<AwardNominee> Candidates,
    bool EvidenceComplete, IReadOnlyList<string> Diagnostics);

// No approved residual tie policy exists. The source can explicitly supply a
// deterministic ordering policy for unresolved exact ties, never a score modifier.
public delegate IReadOnlyList<AwardNominee> AwardTieResolver(Category category, IReadOnlyList<AwardNominee> tied);

public static class AnnualAwardRules
{
    public const int MinimumMatches = 10;
    public const int MinimumShows = 10;
    public static IReadOnlyList<Category> WorldwideCategories { get; } = Array.AsReadOnly(Enum.GetValues<Category>());
    public static IReadOnlyList<Category> CompanyCategories { get; } = Array.AsReadOnly(WorldwideCategories.Where(c => c is not
        (Category.MaleIndependentWrestler or Category.FemaleIndependentWrestler or Category.Company or Category.MostImprovedCompany)).ToArray());

    // TODO(PWR-EYA-02): obtain approved residual tie policy and mixed/non-binary/multi-member team mapping.
    // An explicitly supplied UID ordering is available for technical fixtures; not a new gameplay scoring factor.
    public static IReadOnlyList<AwardNominee> StableUidTieOrder(Category _, IReadOnlyList<AwardNominee> tied) =>
        Array.AsReadOnly(tied.OrderBy(n => n.Subject.Uid).ToArray());

    private static bool Valid(decimal? value) => value is >= 0 and <= 100;
    private static bool Male(int code) => code is 1 or 2 or 4;
    private static bool Female(int code) => code is 5 or 6 or 8;
    private static bool Gender(AwardWorker worker, bool female) => female ? Female(worker.GenderCode) : Male(worker.GenderCode);
    private static int? Age(DateOnly? born, DateOnly on)
    {
        if (born is not DateOnly date || date > on) return null;
        int age = on.Year - date.Year;
        if (date > on.AddYears(-age)) age--;
        return age;
    }

    private static bool Independent(AwardShow show, AwardMatch match) =>
        show.Independent || show.CompanyUid.HasValue && match.CompanySizeAtMatch is CompanySize.Local or CompanySize.Territorial or CompanySize.Regional;

    private static bool IsFemale(Category c) => c is Category.FemaleWrestler or Category.FemaleYoungWrestler or Category.FemaleVeteranWrestler
        or Category.FemaleTagTeam or Category.FemaleIndependentWrestler or Category.FemaleManager or Category.FemalePlayByPlay
        or Category.FemaleColourCommentator or Category.FemaleReferee;
    private static AwardPerformanceRole Role(Category c) => c switch
    {
        Category.MaleManager or Category.FemaleManager => AwardPerformanceRole.Manager,
        Category.MalePlayByPlay or Category.FemalePlayByPlay => AwardPerformanceRole.PlayByPlay,
        Category.MaleColourCommentator or Category.FemaleColourCommentator => AwardPerformanceRole.ColourCommentator,
        Category.MaleReferee or Category.FemaleReferee => AwardPerformanceRole.Referee,
        _ => AwardPerformanceRole.Wrestler
    };

    private static AwardPerformance[] RoleRecords(IReadOnlyList<AwardPerformance> performances, AwardPerformanceRole role) =>
        performances.Where(p => p.Role == role).GroupBy(p => p.WorkerUid).Select(g =>
        {
            var records = g.Distinct().ToArray();
            if (records.Length != 1) throw new InvalidOperationException("Conflicting recorded individual performances for one occurrence and role.");
            if (records[0].WorkerUid <= 0) throw new InvalidOperationException("Individual performance requires an original worker identity.");
            return records[0];
        }).ToArray();

    public static AwardRanking Rank(Category category, AwardPeriod period, int? companyUid, AwardEvidence evidence,
        AwardTieResolver? unresolvedTie = null)
    {
        if (!Enum.IsDefined(category) || companyUid is <= 0 || companyUid.HasValue && !CompanyCategories.Contains(category))
            throw new ArgumentException("This award is not available within the requested scope.");
        if (period.Start.Year != period.End.Year || period.Start > period.End || period.End.Month != 12 || period.End.Day != 31)
            throw new ArgumentException("Assess one calendar year, or the save's partial first calendar year.");
        var notes = new List<string>();
        if (!evidence.CompleteCategories.Contains(category))
            return new(category, [], false, ["The source has not confirmed complete historical evidence for this category."]);
        var allShows = evidence.Shows.ToDictionary(s => s.Uid);
        var shows = allShows.Values.Where(s => period.Contains(s.Date) && (!companyUid.HasValue || s.CompanyUid == companyUid))
            .ToDictionary(s => s.Uid);
        if (shows.Values.Any(s => s.Uid <= 0 || s.CompanyUid is <= 0 || s.Independent && s.CompanyUid.HasValue))
            throw new InvalidOperationException("Invalid completed show identity or independent-company mapping.");
        var matches = evidence.Matches.ToDictionary(m => m.Uid).Values.Where(m => shows.ContainsKey(m.ShowHistoryUid)).ToArray();
        var angles = evidence.Angles.ToDictionary(a => a.Uid).Values.Where(a => shows.ContainsKey(a.ShowHistoryUid)).ToArray();
        var workers = evidence.Workers.ToDictionary(w => w.Uid);
        var companies = evidence.Companies.ToDictionary(c => c.Uid);
        var result = new List<AwardNominee>();
        bool female = IsFemale(category);

        switch (category)
        {
            case Category.MaleTagTeam:
            case Category.FemaleTagTeam:
            {
                var teamMatches = new List<(AwardTeamTenure Team, AwardMatch Match, AwardShow Show, AwardPerformance First, AwardPerformance Second)>();
                foreach (var match in matches)
                {
                    var show = shows[match.ShowHistoryUid];
                    var wrestlers = RoleRecords(match.Performances, AwardPerformanceRole.Wrestler).ToDictionary(w => w.WorkerUid);
                    var applicable = evidence.Teams.Where(t => t.TeamUid > 0 && t.FirstUid != t.SecondUid && t.From <= show.Date &&
                        (!t.Until.HasValue || show.Date < t.Until.Value) && wrestlers.TryGetValue(t.FirstUid, out var a) &&
                        wrestlers.TryGetValue(t.SecondUid, out var b) && a.Side is > 0 && a.Side == b.Side).ToArray();
                    // Two incompatible historical identities for the same pair cannot both be credited.
                    foreach (var pair in applicable.GroupBy(t => (Math.Min(t.FirstUid, t.SecondUid), Math.Max(t.FirstUid, t.SecondUid))))
                    {
                        var entries = pair.Distinct().ToArray();
                        if (entries.Select(t => t.TeamUid).Distinct().Count() != 1)
                        {
                            notes.Add($"Match {match.Uid}: ambiguous historical tag team identity.");
                            continue;
                        }
                        var team = entries.OrderByDescending(t => t.From).First();
                        var a = wrestlers[team.FirstUid]; var b = wrestlers[team.SecondUid];
                        if (!workers.TryGetValue(a.WorkerUid, out var wa) || !workers.TryGetValue(b.WorkerUid, out var wb))
                        { notes.Add($"Match {match.Uid}: missing team member identity."); continue; }
                        if (!Gender(wa, female) || !Gender(wb, female)) continue;
                        if (!Valid(a.Rating) || !Valid(b.Rating))
                        { notes.Add($"Match {match.Uid}: missing team member rating."); continue; }
                        teamMatches.Add((team, match, show, a, b));
                    }
                }
                foreach (var group in teamMatches.GroupBy(x => x.Team.TeamUid))
                {
                    var byMatch = group.GroupBy(x => x.Match.Uid).ToArray();
                    if (byMatch.Any(g => g.Count() != 1))
                    {
                        notes.Add($"Team {group.Key}: multiple incompatible partner pairs in one match.");
                        continue;
                    }
                    var together = byMatch.Select(g => g.Single()).ToArray();
                    if (together.Length < MinimumMatches) continue;
                    if (together.Select(x => (Math.Min(x.First.WorkerUid, x.Second.WorkerUid),
                        Math.Max(x.First.WorkerUid, x.Second.WorkerUid))).Distinct().Count() != 1)
                    {
                        notes.Add($"Team {group.Key}: incompatible historical partner identities.");
                        continue;
                    }
                    var latest = together.OrderByDescending(x => x.Show.Date).ThenByDescending(x => x.Match.Uid).First();
                    var participants = Array.AsReadOnly(new[] {
                        new AwardParticipantSnapshot(latest.First.WorkerUid, latest.First.Name, latest.First.Side),
                        new AwardParticipantSnapshot(latest.Second.WorkerUid, latest.Second.Name, latest.Second.Side) });
                    result.Add(new(new(AwardSubjectKind.TagTeam, group.Key, latest.Team.Name, Participants: participants),
                        together.Average(x => (x.First.Rating!.Value + x.Second.Rating!.Value) / 2), together.Length));
                }
                break;
            }
            case Category.Match:
                foreach (var m in matches)
                {
                    if (!Valid(m.Rating)) { notes.Add($"Match {m.Uid}: no valid final match rating."); continue; }
                    var show = shows[m.ShowHistoryUid];
                    var wrestlers = RoleRecords(m.Performances, AwardPerformanceRole.Wrestler);
                    decimal? secondary = wrestlers.Length > 0 && wrestlers.All(w => Valid(w.Rating))
                        ? wrestlers.Average(w => w.Rating!.Value) : null;
                    var participants = Array.AsReadOnly(wrestlers.Select(w => new AwardParticipantSnapshot(w.WorkerUid, w.Name, w.Side)).ToArray());
                    result.Add(new(new(AwardSubjectKind.Match, m.Uid, m.Name, show.CompanyUid, show.Uid, show.ShowDefinitionUid,
                        m.MatchTypeUid, show.Date, show.Name, show.CompanyName, participants), m.Rating!.Value, 1, secondary));
                }
                break;
            case Category.Card:
                foreach (var show in shows.Values)
                {
                    if (!Valid(show.Rating)) { notes.Add($"Show {show.Uid}: no valid final show rating."); continue; }
                    var card = matches.Where(m => m.ShowHistoryUid == show.Uid && Valid(m.Rating)).ToArray();
                    decimal? secondary = card.Length > 0 ? card.Average(m => m.Rating!.Value) : null;
                    result.Add(new(new(AwardSubjectKind.Card, show.Uid, show.Name, show.CompanyUid, show.Uid,
                        show.ShowDefinitionUid, Date: show.Date, ShowName: show.Name, CompanyName: show.CompanyName),
                        show.Rating!.Value, 1, secondary));
                }
                break;
            case Category.Company:
            case Category.MostImprovedCompany:
                foreach (var group in shows.Values.Where(s => s.CompanyUid.HasValue && Valid(s.Rating)).GroupBy(s => s.CompanyUid!.Value))
                {
                    var count = group.Count();
                    if (count < MinimumShows) continue;
                    if (!companies.TryGetValue(group.Key, out var company))
                    { notes.Add($"Company {group.Key}: missing company identity."); continue; }
                    decimal score;
                    if (category == Category.Company) score = group.Average(s => s.Rating!.Value);
                    else
                    {
                        var windows = evidence.Popularity.Where(w => w.CompanyUid == group.Key && w.Start == period.Start && w.End == period.End).ToArray();
                        if (windows.Length != 1 || !CompleteRegions(windows[0].Beginning) || !CompleteRegions(windows[0].Closing))
                        { notes.Add($"Company {group.Key}: no authoritative complete annual popularity baseline and closing snapshot."); continue; }
                        score = Enumerable.Range(1, 72).Sum(i => windows[0].Closing[i] - windows[0].Beginning[i]);
                        if (score <= 0) continue;
                    }
                    result.Add(new(new(AwardSubjectKind.Company, company.Uid, company.Name, company.Uid), score, count));
                }
                break;
            default:
            {
                var role = Role(category);
                bool independent = category is Category.MaleIndependentWrestler or Category.FemaleIndependentWrestler;
                bool young = category is Category.MaleYoungWrestler or Category.FemaleYoungWrestler;
                bool veteran = category is Category.MaleVeteranWrestler or Category.FemaleVeteranWrestler;
                var matchPerformances = matches.Where(m => !independent || Independent(shows[m.ShowHistoryUid], m))
                    .SelectMany(m => RoleRecords(m.Performances, role).Select(p => (Match: m, Performance: p))).ToArray();
                var validMatches = matchPerformances.Where(x => Valid(x.Performance.Rating)).ToArray();
                foreach (var missing in matchPerformances.Where(x => !Valid(x.Performance.Rating)))
                    notes.Add($"Match {missing.Match.Uid}: missing {role} rating for worker {missing.Performance.WorkerUid}.");
                if (independent && matches.Any(m => !shows[m.ShowHistoryUid].Independent && !m.CompanySizeAtMatch.HasValue))
                    notes.Add("Some matches have no verified company size at the time of the match.");
                var managerAngles = role == AwardPerformanceRole.Manager
                    ? angles.SelectMany(a => RoleRecords(a.Performances, role)).ToArray() : [];
                foreach (var missing in managerAngles.Where(p => !Valid(p.Rating)))
                    notes.Add($"Manager angle rating missing for worker {missing.WorkerUid}.");
                var angleRatings = managerAngles.Where(p => Valid(p.Rating)).ToLookup(p => p.WorkerUid);
                foreach (var group in validMatches.GroupBy(x => x.Performance.WorkerUid))
                {
                    var count = group.Count();
                    if (count < MinimumMatches) continue;
                    if (!workers.TryGetValue(group.Key, out var worker))
                    { notes.Add($"Worker {group.Key}: missing worker identity."); continue; }
                    if (!Gender(worker, female)) continue;
                    int? age = Age(worker.Born, period.End);
                    if ((young && age is not (>= 0 and < 25)) || (veteran && age is not >= 40)) continue;
                    var rated = group.Select(x => x.Performance.Rating!.Value).Concat(angleRatings[group.Key].Select(p => p.Rating!.Value));
                    var latest = group.OrderByDescending(x => shows[x.Match.ShowHistoryUid].Date).ThenByDescending(x => x.Match.Uid).First();
                    string name = string.IsNullOrWhiteSpace(latest.Performance.Name) ? worker.Name : latest.Performance.Name;
                    result.Add(new(new(AwardSubjectKind.Worker, group.Key, name), rated.Average(), count));
                }
                break;
            }
        }
        // No category uses number of appearances as a score. It is a fallback only for performance averages.
        var ordered = Order(category, result, unresolvedTie);
        return new(category, Array.AsReadOnly(ordered.ToArray()), true, Array.AsReadOnly(notes.Distinct().ToArray()));
    }

    private static bool CompleteRegions(IReadOnlyDictionary<int, decimal> values) =>
        values.Count == 72 && Enumerable.Range(1, 72).All(i => values.TryGetValue(i, out var v) && Valid(v));

    private static IEnumerable<AwardNominee> Order(Category category, List<AwardNominee> result, AwardTieResolver? unresolved)
    {
        foreach (var primary in result.GroupBy(n => n.Score).OrderByDescending(g => g.Key))
        {
            if (primary.Count() == 1) { yield return primary.Single(); continue; }
            IEnumerable<IGrouping<decimal, AwardNominee>> secondary;
            if (category is Category.Match or Category.Card)
                secondary = primary.GroupBy(n => primary.All(x => x.SecondaryScore.HasValue) ? n.SecondaryScore!.Value : 0m).OrderByDescending(g => g.Key);
            else if (category == Category.MostImprovedCompany)
                secondary = primary.GroupBy(_ => 0m);
            else secondary = primary.GroupBy(n => (decimal)n.QualifyingCount).OrderByDescending(g => g.Key);
            foreach (var group in secondary)
            {
                var tied = group.ToArray();
                if (tied.Length == 1) { yield return tied[0]; continue; }
                if (unresolved is null) throw new InvalidOperationException($"Residual exact tie for {category}; an explicit source tie policy is required.");
                var resolved = unresolved(category, Array.AsReadOnly(tied));
                if (resolved.Count != tied.Length || !resolved.ToHashSet().SetEquals(tied))
                    throw new InvalidOperationException("Tie resolution may order only the original tied nominees.");
                foreach (var nominee in resolved) yield return nominee;
            }
        }
    }
}
