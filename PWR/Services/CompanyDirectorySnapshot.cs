using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace PWR.Services;

public sealed record CompanyRecentResult(int CompanyUid, int ShowUid, string Name, DateTime Date,
    int? ShowType, double? Rating)
{
    public string DisplayText
    {
        get
        {
            var type = ShowType switch { 2 => " (TV)", 3 => " (TV special)", _ => "" };
            var rating = Rating is > 0 and <= 100 ? $" (Rating: {Rating.Value.ToString("0.##", CultureInfo.InvariantCulture)})" : "";
            return Name + type + " - " + Date.ToString("ddd dd MMM yyyy", CultureInfo.InvariantCulture) + rating;
        }
    }
}

public sealed record CompanyDirectoryEntry(CompanySelectionData Company, bool? UserControlled,
    IReadOnlyList<InsiderStory> News, IReadOnlyList<CompanyRecentResult> Results)
{
    public IReadOnlyList<InsiderRegionPopularity> HomeAreaPopularity { get; init; } = [];
    public int CompanyUid => Company.CompanyUid;
    public string Name => Company.Name;
    public string Title => Name + (string.IsNullOrWhiteSpace(Company.Initials) ? "" : $" ({Company.Initials})")
        + (UserControlled switch { true => ", User controlled", false => ", AI controlled", _ => "" });
}

public sealed record CompanyDirectorySnapshot(IReadOnlyList<CompanyDirectoryEntry> Companies, int? PlayerCompanyUid)
{
    public static CompanyDirectorySnapshot Empty { get; } = new([], null);
}

public static class CompanyDirectoryProjection
{
    public static bool IsOpen(DateTime? opened, DateTime? closed, bool closedFlag, DateTime? asOf) =>
        asOf is DateTime today && !closedFlag && (opened is null || opened.Value.Date <= today.Date)
        && (closed is null || closed.Value.Date > today.Date);

    public static IReadOnlyList<InsiderStory> RecentNews(IEnumerable<InsiderStory> news, int companyUid, DateTime? asOf) =>
        companyUid <= 0 || asOf is not DateTime date ? [] : news
            .Where(s => s.RelatedCompanyUid == companyUid && s.PublishedDate is DateTime published && published.Date <= date.Date)
            .OrderByDescending(s => s.PublishedDate).Take(3).ToArray();

    public static IReadOnlyList<CompanyRecentResult> RecentResults(IEnumerable<CompanyRecentResult> results,
        int companyUid, DateTime? asOf) =>
        companyUid <= 0 || asOf is not DateTime date ? [] : results
            .Where(r => r.CompanyUid == companyUid && r.ShowUid > 0 && r.Date.Date <= date.Date &&
                !string.IsNullOrWhiteSpace(r.Name))
            .GroupBy(r => r.ShowUid).Where(g => g.Count() == 1).Select(g => g.Single())
            .OrderByDescending(r => r.Date).ThenByDescending(r => r.ShowUid).Take(3).ToArray();
}