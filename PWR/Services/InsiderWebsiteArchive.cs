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
    public string DateText => Date.ToString("dd MMMM yyyy", CultureInfo.InvariantCulture);
    public string RatingText => Rating?.ToString("0.##", CultureInfo.InvariantCulture) ?? "Not recorded";
}
public sealed record InsiderHallEntry(int Uid, string Name, string Hall, DateTime Inducted,
    bool IsImmortal, bool IsTag, InsiderFeaturedWorker? First, InsiderFeaturedWorker? Second,
    IReadOnlyList<string> Honors)
{
    public string ClassText => $"Class of {Inducted.Year}";
    public string InductionText => $"{Name}  •  Inducted Class of {Inducted.Year}";
}

public sealed record InsiderRegionPopularity(string Name, int Score)
{
    public double BarWidth => Math.Clamp(Score, 0, 100) * 0.56;
}

public sealed record InsiderAreaPopularity(string Key, string Title, IReadOnlyList<InsiderRegionPopularity> Regions)
{
    public int Average => Regions.Count == 0 ? 0 : (int)Math.Round(Regions.Average(r => r.Score));
}

public sealed record InsiderPopularWorker(
    int WorkerUid,
    string Name,
    string CompanyName,
    string Push,
    int? Age,
    string Biography,
    int Momentum,
    string MomentumLabel,
    string PortraitFile,
    bool IsActive,
    bool IsMainEventer,
    bool IsFreeAgent,
    IReadOnlyList<InsiderAreaPopularity> Areas)
{
    public int AvgWorldPop => Areas.Count == 0 ? 0 : (int)Math.Round(Areas.SelectMany(a => a.Regions).DefaultIfEmpty().Average(r => r?.Score ?? 0));
    public string Subtitle
    {
        get
        {
            var parts = new List<string>();
            if (!string.IsNullOrWhiteSpace(CompanyName)) parts.Add(CompanyName);
            if (!string.IsNullOrWhiteSpace(Push)) parts.Add(Push);
            if (Age is > 0) parts.Add($"{Age} Years Old");
            return string.Join("  •  ", parts);
        }
    }
    public string StrongestAreaText
    {
        get
        {
            var best = Areas.OrderByDescending(a => a.Average).FirstOrDefault();
            return best is null ? "-" : $"{ShortAreaName(best.Key)} ({best.Average} Avg)";
        }
    }
    public string MomentumDisplay => string.IsNullOrWhiteSpace(MomentumLabel) ? $"{Momentum}" : $"{MomentumLabel} ({Momentum})";
    public int AreaAverage(string areaKey) => string.Equals(areaKey, "Worldwide", StringComparison.OrdinalIgnoreCase)
        ? AvgWorldPop
        : Areas.FirstOrDefault(a => string.Equals(a.Key, areaKey, StringComparison.OrdinalIgnoreCase))?.Average ?? 0;
    public IReadOnlyList<InsiderRegionPopularity> RegionsFor(string areaKey) =>
        Areas.FirstOrDefault(a => string.Equals(a.Key, areaKey, StringComparison.OrdinalIgnoreCase))?.Regions ?? [];

    internal static string ShortAreaName(string key) => key switch
    {
        "United States" => "USA",
        "British Isles" => "UK",
        _ => key
    };
}

public sealed record InsiderCompanyRankingEntry(
    int WorldRank,
    int CompanyUid,
    string Name,
    string Initials,
    string Size,
    int SizeCode,
    int Prestige,
    string PrestigeLabel,
    int Momentum,
    string MomentumLabel,
    string BasedIn,
    string HomeAreaKey,
    string Biography,
    string LogoName,
    string PictureFolder,
    IReadOnlyList<InsiderAreaPopularity> Areas)
{
    public string DisplayName => string.IsNullOrWhiteSpace(Initials) || Name.Contains($"({Initials})", StringComparison.OrdinalIgnoreCase)
        ? Name.ToUpperInvariant()
        : $"{Name.ToUpperInvariant()} ({Initials.ToUpperInvariant()})";
    public string ListLabel => string.IsNullOrWhiteSpace(Initials) ? Name : Initials;
    public int AvgWorldPop => Areas.Count == 0 ? 0 : (int)Math.Round(Areas.SelectMany(a => a.Regions).DefaultIfEmpty().Average(r => r?.Score ?? 0));
    public string Subtitle
    {
        get
        {
            var parts = new List<string> { $"Ranked #{WorldRank} in the World" };
            if (!string.IsNullOrWhiteSpace(Size)) parts.Add($"{Size} Size");
            if (!string.IsNullOrWhiteSpace(BasedIn)) parts.Add($"Based in {BasedIn}");
            return string.Join("  •  ", parts);
        }
    }
    public string SizePrestigeDisplay => string.IsNullOrWhiteSpace(Size) ? PrestigeLabel : $"{Size} / {PrestigeLabel}";
    public string MomentumDisplay => string.IsNullOrWhiteSpace(MomentumLabel) ? $"{Momentum}" : MomentumLabel;
    public string HomeAreaDisplay
    {
        get
        {
            var area = Areas.FirstOrDefault(a => string.Equals(a.Key, HomeAreaKey, StringComparison.OrdinalIgnoreCase))
                ?? Areas.OrderByDescending(a => a.Average).FirstOrDefault();
            return area is null ? "-" : $"{InsiderPopularWorker.ShortAreaName(area.Key)} ({area.Average} Avg)";
        }
    }
    public int AreaAverage(string areaKey) => string.Equals(areaKey, "Worldwide", StringComparison.OrdinalIgnoreCase)
        ? AvgWorldPop
        : Areas.FirstOrDefault(a => string.Equals(a.Key, areaKey, StringComparison.OrdinalIgnoreCase))?.Average ?? 0;
    public IReadOnlyList<InsiderRegionPopularity> RegionsFor(string areaKey) =>
        Areas.FirstOrDefault(a => string.Equals(a.Key, areaKey, StringComparison.OrdinalIgnoreCase))?.Regions ?? [];
}

public sealed record InsiderWebsiteArchive(DateTime? GameDate,
    IReadOnlyList<InsiderAwardEdition> Awards,
    IReadOnlyList<InsiderRankedWorker> Rankings,
    IReadOnlyList<InsiderHistoricalMatch> Matches,
    IReadOnlyList<InsiderHallEntry> HallEntries,
    IReadOnlyList<InsiderArchiveRow> Diary,
    IReadOnlyList<InsiderAnniversary> Anniversaries)
{
    public IReadOnlyList<InsiderPopularWorker> PopularWorkers { get; init; } = [];
    public IReadOnlyList<InsiderCompanyRankingEntry> CompanyRankings { get; init; } = [];
    public static InsiderWebsiteArchive Empty { get; } = new(null, [], [], [], [], [], []);
}

public sealed record InsiderYearReview(string Placement, string Record, string Average, string High, string Low,
    IReadOnlyList<InsiderHistoricalMatch> Matches);

public static class InsiderWebsiteProjection
{
    public static IReadOnlyList<InsiderRankedWorker> Rankings(IEnumerable<InsiderRankedWorker> source, DateTime? date)
    {
        if (date is not DateTime current) return [];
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
            if (match.Result == 7 && match.WinningSide == 0) draws++;
            else if (sides.Length == 1 && sides[0] >= 1 && sides[0] <= 4 && match.WinningSide >= 1 && match.WinningSide <= 4 &&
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