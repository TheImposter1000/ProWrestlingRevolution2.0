using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows.Media;

namespace PWR.Services;

// Domain categories, not database lookup codes. The existing global awards editor
// stores one row per year and separate fields for each of these 22 awards.
public enum InsiderAwardCategory
{
    MaleWrestler, FemaleWrestler, MaleYoungWrestler, FemaleYoungWrestler,
    MaleVeteranWrestler, FemaleVeteranWrestler, MaleTagTeam, FemaleTagTeam,
    MaleIndependentWrestler, FemaleIndependentWrestler, MaleManager, FemaleManager,
    MalePlayByPlay, FemalePlayByPlay, MaleColourCommentator, FemaleColourCommentator,
    MaleReferee, FemaleReferee, Company, MostImprovedCompany, Card, Match
}

public sealed record InsiderAwardResult(InsiderAwardCategory Category, string SubjectKey,
    string Name, ImageSource? Image = null, InsiderFeaturedWorker? Worker = null)
{
    public int? CompanyUid { get; init; }
}
public sealed record InsiderAwardEdition(int Year, IReadOnlyList<InsiderAwardResult> Awards);

// A snapshot from the real awards evaluator, never an official award or an
// estimate from present-day popularity. The evaluator must freeze January-June.
public sealed record InsiderMidyearReport(int Year, DateTime PeriodStart, DateTime PeriodEnd,
    IReadOnlyList<InsiderAwardResult> Leaders);
public sealed record InsiderDatedStory(DateTime Published, string Origin, InsiderStory Story);

public static class InsiderAwardNews
{
    public static string Name(InsiderAwardCategory category) => category switch
    {
        InsiderAwardCategory.MaleWrestler => "Male Wrestler of the Year",
        InsiderAwardCategory.FemaleWrestler => "Female Wrestler of the Year",
        InsiderAwardCategory.MaleYoungWrestler => "Male Young Wrestler of the Year",
        InsiderAwardCategory.FemaleYoungWrestler => "Female Young Wrestler of the Year",
        InsiderAwardCategory.MaleVeteranWrestler => "Male Veteran Wrestler of the Year",
        InsiderAwardCategory.FemaleVeteranWrestler => "Female Veteran Wrestler of the Year",
        InsiderAwardCategory.MaleTagTeam => "Male Tag Team of the Year",
        InsiderAwardCategory.FemaleTagTeam => "Female Tag Team of the Year",
        InsiderAwardCategory.MaleIndependentWrestler => "Male Independent Wrestler of the Year",
        InsiderAwardCategory.FemaleIndependentWrestler => "Female Independent Wrestler of the Year",
        InsiderAwardCategory.MaleManager => "Male Manager of the Year",
        InsiderAwardCategory.FemaleManager => "Female Manager of the Year",
        InsiderAwardCategory.MalePlayByPlay => "Male Play-by-Play Commentator of the Year",
        InsiderAwardCategory.FemalePlayByPlay => "Female Play-by-Play Commentator of the Year",
        InsiderAwardCategory.MaleColourCommentator => "Male Colour Commentator of the Year",
        InsiderAwardCategory.FemaleColourCommentator => "Female Colour Commentator of the Year",
        InsiderAwardCategory.MaleReferee => "Male Referee of the Year",
        InsiderAwardCategory.FemaleReferee => "Female Referee of the Year",
        InsiderAwardCategory.Company => "Company of the Year",
        InsiderAwardCategory.MostImprovedCompany => "Most Improved Company",
        InsiderAwardCategory.Card => "Card of the Year",
        InsiderAwardCategory.Match => "Match of the Year",
        _ => throw new ArgumentOutOfRangeException(nameof(category))
    };

    // Reject conflicting/unknown winners; duplicate identical imports do not
    // count as extra wins. Missing editions/categories never imply a winner.
    private static InsiderAwardResult[] Confirmed(IEnumerable<InsiderAwardResult> awards) =>
        awards.Where(a => Enum.IsDefined(a.Category))
            .GroupBy(a => a.Category)
            .Where(g => g.All(a => !string.IsNullOrWhiteSpace(a.SubjectKey) &&
                !string.IsNullOrWhiteSpace(a.Name)) &&
                g.Select(a => a.SubjectKey).Distinct(StringComparer.Ordinal).Count() == 1)
            .Select(g => g.First()).OrderBy(a => a.Category).ToArray();

    private static InsiderAwardEdition[] Editions(IEnumerable<InsiderAwardEdition> editions, DateTime asOf) =>
        editions.Where(e => e.Year >= 1900 && e.Year < asOf.Year)
            .GroupBy(e => e.Year).Select(g => new InsiderAwardEdition(g.Key,
                // An empty duplicate edition is ignored; conflicting category wins are not.
                Confirmed(g.SelectMany(e => e.Awards))))
            .OrderBy(e => e.Year).ToArray();

    public static InsiderStory StartingStory(DateTime? startDate, IEnumerable<InsiderAwardEdition> editions)
    {
        InsiderAwardEdition[] history = startDate is DateTime start ? Editions(editions, start) : [];
        var latest = history.LastOrDefault();
        var winner = latest?.Awards.SingleOrDefault(a => a.Category == InsiderAwardCategory.MaleWrestler);
        if (latest is not null && winner is not null)
            return AnnualStory(latest.Year, winner, history);
        return latest is not null
            ? new InsiderStory($"Male Wrestler of the Year: {latest.Year}",
                $"The Male Wrestler of the Year winner for {latest.Year} has not been confirmed. Explore the Annual Awards for the available results.")
            : new InsiderStory("Male Wrestler of the Year",
                "The previous Annual Awards results are not yet available. PWR Insider will bring you coverage when the winners are announced.");
    }

    private static bool Repeatable(InsiderAwardCategory category) =>
        category is not (InsiderAwardCategory.Card or InsiderAwardCategory.Match);

    private static string Ordinal(int n) => n switch
    {
        1 => "first", 2 => "second", 3 => "third", 4 => "fourth", 5 => "fifth",
        6 => "sixth", 7 => "seventh", 8 => "eighth", 9 => "ninth", 10 => "tenth",
        _ => n.ToString(CultureInfo.InvariantCulture) +
            (n % 100 is 11 or 12 or 13 ? "th" : (n % 10) switch { 1 => "st", 2 => "nd", 3 => "rd", _ => "th" })
    };

    private static InsiderStory AnnualStory(int year, InsiderAwardResult winner,
        IReadOnlyList<InsiderAwardEdition> history)
    {
        var label = Name(winner.Category);
        var prefix = "";
        if (Repeatable(winner.Category))
        {
            var wins = history.Where(e => e.Year <= year &&
                e.Awards.Any(a => a.Category == winner.Category && a.SubjectKey == winner.SubjectKey))
                .Select(e => e.Year).ToHashSet();
            var streak = 0;
            for (var y = year; wins.Contains(y); y--) streak++;
            prefix = streak > 1 ? $"For the {Ordinal(streak)} consecutive year, " :
                wins.Count > 1 ? $"For the {Ordinal(wins.Count)} time, " : "For the first time, ";
        }
        var verb = winner.Category is InsiderAwardCategory.MaleTagTeam or InsiderAwardCategory.FemaleTagTeam ? "have" : "has";
        var body = $"{prefix}{winner.Name} {verb} been named {label} at the {year} PWR Insider Annual Awards. Visit the Annual Awards to discover the rest of the year's winners.";
        return new InsiderStory($"{label}: {year}", body, winner.Image ?? winner.Worker?.Portrait)
            { FeaturedWorker = winner.Worker, RelatedCompanyUid = winner.CompanyUid };
    }

    public static IReadOnlyList<InsiderDatedStory> AnnualStories(DateTime startDate, DateTime asOf,
        IEnumerable<InsiderAwardEdition> editions)
    {
        var history = Editions(editions, asOf);
        return history.SelectMany(edition => edition.Awards.Select(award =>
                new InsiderDatedStory(new DateTime(edition.Year + 1, 1, 1),
                    $"awards:{edition.Year}:{award.Category}", AnnualStory(edition.Year, award, history))))
            .Where(article => article.Published.Date > startDate.Date && article.Published.Date <= asOf.Date)
            .ToArray();
    }

    public static IReadOnlyList<InsiderDatedStory> MidyearStories(DateTime startDate, DateTime asOf,
        IEnumerable<InsiderMidyearReport> reports)
    {
        return reports.Where(r => r.Year >= 1900 && r.Year <= asOf.Year &&
                r.PeriodStart.Date == new DateTime(r.Year, 1, 1) &&
                r.PeriodEnd.Date == new DateTime(r.Year, 6, 30) &&
                // Do not publish a full six-month review for a partial first year.
                r.PeriodStart.Date >= startDate.Date)
            .GroupBy(r => r.Year).SelectMany(g => Confirmed(g.SelectMany(r => r.Leaders))
                .Select(leader =>
                {
                    var year = g.Key;
                    var label = Name(leader.Category);
                    var verb = leader.Category is InsiderAwardCategory.MaleTagTeam or InsiderAwardCategory.FemaleTagTeam ? "lead" : "leads";
                    var body = $"With the first half of {year} behind us, {leader.Name} currently {verb} the race for {label}. Can that lead hold through the second half of the year, or will another contender take the honour?";
                    return new InsiderDatedStory(new DateTime(year, 7, 1),
                        $"midyear:{year}:{leader.Category}",
                        new InsiderStory($"The Year So Far: {label}", body, leader.Image ?? leader.Worker?.Portrait)
                        { FeaturedWorker = leader.Worker, RelatedCompanyUid = leader.CompanyUid });
                }))
            .Where(a => a.Published.Date > startDate.Date && a.Published.Date <= asOf.Date).ToArray();
    }
}
