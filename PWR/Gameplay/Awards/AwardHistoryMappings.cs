using System.Collections.ObjectModel;
using Category = PWR.Services.InsiderAwardCategory;

namespace PWR.Gameplay.Awards;

/// <summary>Verified existing award fields, not new classification codes or a write adapter.</summary>
public static class AwardHistoryMappings
{
    public const string WorldwideTable = "tblEndOfYearAwards";
    public const string CompanyTable = "tblEndOfYearCompanyAwards";
    public const string YearField = "AwardsYear";
    public const string CompanyField = "FedUID";

    public static IReadOnlyList<string> ExistingFields(Category category, bool company)
    {
        if (company && !AnnualAwardRules.CompanyCategories.Contains(category))
            throw new ArgumentException("This category has no Company Award storage.");
        string[] fields = category switch
        {
            Category.MaleWrestler => new[] { "MaleOverallWrestler" },
            Category.FemaleWrestler => new[] { "FemaleOverallWrestler" },
            Category.MaleYoungWrestler => new[] { "MaleYoungWrestler" },
            Category.FemaleYoungWrestler => new[] { "FemaleYoungWrestler" },
            Category.MaleVeteranWrestler => new[] { "MaleVeteranWrestler" },
            Category.FemaleVeteranWrestler => new[] { "FemaleVeteranWrestler" },
            Category.MaleTagTeam => new[] { "MaleTagTeam1", "MaleTagTeam2" },
            Category.FemaleTagTeam => new[] { "FemaleTagTeam1", "FemaleTagTeam2" },
            Category.MaleIndependentWrestler => new[] { "MaleIndependentWrestler" },
            Category.FemaleIndependentWrestler => new[] { "FemaleIndependentWrestler" },
            Category.MaleManager => new[] { "MaleManager" },
            Category.FemaleManager => new[] { "FemaleManager" },
            Category.MalePlayByPlay => new[] { "MalePlayByPlay" },
            Category.FemalePlayByPlay => new[] { "FemalePlayByPlay" },
            Category.MaleColourCommentator => new[] { "MaleColourCommentator" },
            Category.FemaleColourCommentator => new[] { "FemaleColourCommentator" },
            Category.MaleReferee => new[] { "MaleReferee" },
            Category.FemaleReferee => new[] { "FemaleReferee" },
            Category.Company => new[] { "CompanyOfTheYear" },
            Category.MostImprovedCompany => new[] { "MostImprovedCompany" },
            Category.Card => company ? ["CardOfTheYearEvent"] : ["CardOfTheYearCompany", "CardOfTheYearEvent"],
            Category.Match => (company ? new[] { "MatchOfTheYearCard", "MatchOfTheYearType" }
                : new[] { "MatchOfTheYearCompany", "MatchOfTheYearCard", "MatchOfTheYearType" })
                .Concat(Enumerable.Range(1, 6).Select(i => $"MatchOfTheYearCompetitor{i}"))
                .Concat(Enumerable.Range(1, 6).Select(i => $"MatchOfTheYearTeam{i}")).ToArray(),
            _ => throw new ArgumentOutOfRangeException(nameof(category))
        };
        // Company and global history are wide yearly rows. These verified fields alone do
        // NOT retain historical match/show IDs, entire participant list or custom presentation.
        return Array.AsReadOnly(fields);
    }
}

public sealed record AwardPopularitySnapshot(int CompanyUid, DateOnly Date, IReadOnlyDictionary<int, decimal> Regions);

public static class AwardPopularityBaselineRules
{
    // TODO(PWR-EYA-03): capture these exact snapshots with Save/new game and advancement
    // transactions. Never reconstruct initial popularity from present-day values.
    public static AwardPopularitySnapshot Capture(int companyUid, DateOnly date, IReadOnlyDictionary<int, decimal> regions)
    {
        if (companyUid <= 0 || regions.Count != 72 ||
            !Enumerable.Range(1, 72).All(i => regions.TryGetValue(i, out var value) && value is >= 0 and <= 100))
            throw new ArgumentException("A company popularity snapshot requires all 72 verified regions.");
        return new(companyUid, date, new ReadOnlyDictionary<int, decimal>(regions.ToDictionary(p => p.Key, p => p.Value)));
    }
    public static AwardPopularityWindow Window(AwardPeriod period, AwardPopularitySnapshot beginning, AwardPopularitySnapshot close)
    {
        if (beginning.CompanyUid != close.CompanyUid || beginning.Date != period.Start || close.Date != period.End)
            throw new ArgumentException("Popularity snapshots must belong to the same company and exact approved assessment boundaries.");
        var first = Capture(beginning.CompanyUid, beginning.Date, beginning.Regions);
        var last = Capture(close.CompanyUid, close.Date, close.Regions);
        return new(first.CompanyUid, first.Date, last.Date, first.Regions, last.Regions);
    }
}
