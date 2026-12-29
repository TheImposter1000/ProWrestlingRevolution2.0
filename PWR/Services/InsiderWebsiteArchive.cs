using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace PWR.Services;

public enum InsiderSection { News, Diary, Ranking, Power500, HallOfImmortals, HallOfFame, AnnualAwards, MostPopular, Records, OnThisDay }
public enum InsiderAnniversaryCategory { Birthdays, Deaths, TitleChanges, MajorEvents, LegendaryMatches, CompanyOpenings, CompanyClosures }
public sealed record InsiderArchiveRow(string Name, string Detail, DateTime Date)
{
    public string DateText => Date.ToString("dd MMMM yyyy", CultureInfo.InvariantCulture);
    public int CompanyUid { get; init; }
    public bool IsEvent { get; init; }
    public bool IsTelevision { get; init; }
}
public sealed record InsiderAnniversary(InsiderAnniversaryCategory Category, string Name, string Detail, DateTime Date);
public sealed record InsiderRankedWorker(int Year, int Position, InsiderFeaturedWorker Worker, string PortraitFile = "")
{
    public string ListText => $"{Position:000}. {Worker.Name}";
}
public sealed record InsiderMatchParticipant(int WorkerUid, int Side);
public sealed record InsiderHistoricalMatch(int Uid, DateTime Date, string Name, string Show, double? Rating,
    int? Result, int? WinningSide, IReadOnlyList<InsiderMatchParticipant> Participants)
{
    public string DateText => Date.ToString("dd MMM yyyy", CultureInfo.InvariantCulture);
    public string RatingText => Rating?.ToString("0.##", CultureInfo.InvariantCulture) ?? "Not recorded";
}
public sealed record InsiderHallEntry(int Uid, string Name, string Hall, DateTime Inducted,
    bool IsImmortal, bool IsTag, InsiderFeaturedWorker? First, InsiderFeaturedWorker? Second,
    IReadOnlyList<string> Honors)
{
    public string ClassText => $"Class of {Inducted.Year}";
    public string InductionText => $"{Name}  •  Inducted Class of {Inducted.Year}";
}
public sealed record InsiderWebsiteArchive(DateTime? GameDate,
    IReadOnlyList<InsiderAwardEdition> Awards,
    IReadOnlyList<InsiderRankedWorker> Rankings,
    IReadOnlyList<InsiderHistoricalMatch> Matches,
    IReadOnlyList<InsiderHallEntry> HallEntries,
    IReadOnlyList<InsiderArchiveRow> Diary,
    IReadOnlyList<InsiderAnniversary> Anniversaries)
{
    public static InsiderWebsiteArchive Empty { get; } = new(null, [], [], [], [], [], []);
}
public sealed record InsiderYearReview(string Placement, string Record, string Average, string High, string Low,
    IReadOnlyList<InsiderHistoricalMatch> Matches);

public static class InsiderWebsiteProjection
{
    public static IReadOnlyList<InsiderRankedWorker> Rankings(IEnumerable<InsiderRankedWorker> source, DateTime? date)
    {
        if (date is not DateTime current) return [];
        // Completed editions only. Conflicting rank or worker identities are not fabricated.
        var rows = source.Where(r => r.Year >= 1900 && r.Year < current.Year && r.Position is >= 1 and <= 500 && r.Worker.WorkerUid > 0)
            .DistinctBy(r => (r.Year, r.Position, r.Worker.WorkerUid)).ToArray();
        return rows.GroupBy(r => (r.Year, r.Position)).Where(g => g.Count() == 1).Select(g => g.Single())
            .GroupBy(r => (r.Year, r.Worker.WorkerUid)).Where(g => g.Count() == 1).Select(g => g.Single())
            .OrderByDescending(r => r.Year).ThenBy(r => r.Position).ToArray();
    }

    public static InsiderYearReview Review(InsiderRankedWorker ranked, IEnumerable<InsiderRankedWorker> rankings,
        IEnumerable<InsiderHistoricalMatch> history, DateTime? asOf)
    {
        var previous = rankings.SingleOrDefault(r => r.Year == ranked.Year - 1 && r.Worker.WorkerUid == ranked.Worker.WorkerUid);
        var placement = $"Placed #{ranked.Position} in {ranked.Year}";
        if (previous is not null)
            placement += previous.Position == ranked.Position ? $", unchanged from {ranked.Year - 1}" :
                $", {(previous.Position > ranked.Position ? "up" : "down")} from #{previous.Position} in {ranked.Year - 1}";
        var matches = history.Where(m => m.Date.Year == ranked.Year && (asOf is null || m.Date.Date <= asOf.Value.Date) &&
                m.Participants.Any(p => p.WorkerUid == ranked.Worker.WorkerUid))
            .DistinctBy(m => m.Uid).OrderByDescending(m => m.Date).ThenByDescending(m => m.Uid).ToArray();
        if (matches.Length == 0)
            return new(placement, "No recorded matches for this year", "Not recorded", "Not recorded", "Not recorded", matches);
        int wins = 0, losses = 0, draws = 0, other = 0;
        foreach (var match in matches)
        {
            var sides = match.Participants.Where(p => p.WorkerUid == ranked.Worker.WorkerUid)
                .Select(p => p.Side).Distinct().ToArray();
            // Existing ShowHistoryResult codes: 7 time-limit draw; 8/9 double finishes; 10 no contest.
            if (match.Result == 7 && match.WinningSide == 0) draws++;
            else if (sides.Length == 1 && sides[0] is >= 1 and <= 4 && match.WinningSide is >= 1 and <= 4 &&
                match.Result is >= 1 and <= 15 && match.Result is not (7 or 8 or 9 or 10))
            {
                if (sides[0] == match.WinningSide) wins++; else losses++;
            }
            else other++;
        }
        var ratings = matches.Where(m => m.Rating is > 0 and <= 100).ToArray();
        string ShowRating(InsiderHistoricalMatch match) => $"{match.RatingText}  •  {match.Show} ({match.DateText})";
        var record = $"{wins} wins, {draws} draws, {losses} losses" + (other > 0 ? $", {other} other/unclassified" : "");
        return new(placement, record, ratings.Length == 0 ? "Not recorded" : ratings.Average(m => m.Rating!.Value).ToString("0.##", CultureInfo.InvariantCulture),
            ratings.Length == 0 ? "Not recorded" : ShowRating(ratings.OrderByDescending(m => m.Rating).First()),
            ratings.Length == 0 ? "Not recorded" : ShowRating(ratings.OrderBy(m => m.Rating).First()), matches);
    }

    public static IReadOnlyList<InsiderAwardEdition> AwardEditions(IEnumerable<InsiderAwardEdition> source, DateTime? date) =>
        date is not DateTime current ? [] : source.Where(e => e.Year >= 1900 && e.Year < current.Year)
            .GroupBy(e => e.Year).Select(g => new InsiderAwardEdition(g.Key,
                g.SelectMany(e => e.Awards).GroupBy(a => a.Category)
                    .Where(a => a.All(x => !string.IsNullOrWhiteSpace(x.Name) && !string.IsNullOrWhiteSpace(x.SubjectKey)) &&
                        a.Select(x => x.SubjectKey).Distinct().Count() == 1)
                    .Select(a => a.First()).OrderBy(a => a.Category).ToArray()))
            .OrderByDescending(e => e.Year).ToArray();

    public static bool Anniversary(DateTime historic, DateTime current, bool includeToday = false) =>
        historic.Month == current.Month && historic.Day == current.Day &&
        (includeToday ? historic.Date <= current.Date : historic.Date < current.Date);
}
