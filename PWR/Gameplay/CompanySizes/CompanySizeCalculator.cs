using System;
using System.Collections.Generic;
using System.Linq;

using PWR.Gameplay.ChildCompanies;

namespace PWR.Gameplay.CompanySizes;

// PWR company growth criteria. These are eligibility rules, not spillover percentages.
public static class CompanySizeCalculator
{
    private sealed record Market(string Key, string Label, string Continent, int Required,
        Dictionary<string, string[]> Expansion);

    private static readonly Market[] Markets =
    [
        new("America", "United States", "North America", 7, new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
        {
            ["Great Lakes"] = ["Tri State", "Mid Atlantic", "Mid West"],
            ["Mid Atlantic"] = ["South East", "Great Lakes", "Tri State"],
            ["Mid South"] = ["Mid West", "South West", "South East"],
            ["Mid West"] = ["North West", "Mid South", "Great Lakes"],
            ["New England"] = ["Tri State"],
            ["North West"] = ["Mid West"],
            ["South East"] = ["Mid Atlantic", "Mid South"],
            ["South West"] = ["Mid South"],
            ["Tri State"] = ["New England", "Mid Atlantic", "Great Lakes"],
            ["Puerto Rico"] = ["South East"],
            ["Hawaii"] = ["South West", "North West"],
        }),
        new("Canada", "Canada", "North America", 5, new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
        {
            ["Alberta"] = ["Saskatchewan", "British Columbia"],
            ["British Columbia"] = ["Alberta"],
            ["Manitoba"] = ["Saskatchewan", "Ontario"],
            ["Ontario"] = ["Quebec", "Manitoba"],
            ["Quebec"] = ["The Maritimes", "Ontario"],
            ["Saskatchewan"] = ["Alberta", "Manitoba"],
            ["The Maritimes"] = ["Quebec"],
        }),
        new("Mexico", "Mexico", "North America", 4, new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
        {
            ["Centro"] = ["Noreste", "Noroccidente", "Sureste", "Sur", "Occidente"],
            ["Noreste"] = ["Noroccidente", "Centro", "Occidente"],
            ["Noroccidente"] = ["Noreste", "Centro", "Occidente"],
            ["Occidente"] = ["Noreste", "Noroccidente", "Centro"],
            ["Sur"] = ["Sureste", "Centro"],
            ["Sureste"] = ["Sur", "Centro"],
        }),
        new("British Isles", "British Isles", "Europe", 4, new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
        {
            ["Midlands"] = ["Northern England", "Southern England", "Wales"],
            ["Northern England"] = ["Midlands", "Wales"],
            ["Southern England"] = ["Midlands", "Wales"],
            ["Scotland"] = ["Northern England", "Ireland"],
            ["Ireland"] = ["Scotland"],
            ["Wales"] = ["Midlands", "Southern England", "Northern England"],
        }),
        new("Japan", "Japan", "Asia", 5, new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
        {
            ["Chubu"] = ["Tohoku", "Kansai", "Kanto", "Chugoku"],
            ["Chugoku"] = ["Shikoku", "Kyushu", "Kansai", "Chubu"],
            ["Hokkaido"] = ["Tohoku"],
            ["Kansai"] = ["Chugoku", "Chubu", "Shikoku", "Kyushu"],
            ["Kanto"] = ["Tohoku", "Chubu"],
            ["Kyushu"] = ["Chugoku", "Shikoku"],
            ["Shikoku"] = ["Kyushu", "Chugoku", "Kansai"],
            ["Tohoku"] = ["Kanto", "Chubu", "Hokkaido"],
        }),
        new("Europe", "Europe", "Europe", 5, new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
        {
            ["Central Europe"] = ["Western Europe", "Southern Europe"],
            ["Eastern Europe"] = ["Eastern-Central Europe"],
            ["Eastern-Central Europe"] = ["Eastern Europe"],
            ["Iberia"] = ["Western Europe", "Southern Mediterranean"],
            ["Northern Europe"] = ["Central Europe"],
            ["Southern Europe"] = ["Central Europe"],
            ["Southern Mediterranean"] = ["Western Europe", "Iberia"],
            ["Western Europe"] = ["Iberia", "Southern Mediterranean", "Central Europe", "Northern Europe"],
        }),
        new("Oceania", "Oceania", "Oceania", 5, new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
        {
            ["New South Wales"] = ["Queensland", "Victoria"],
            ["Queensland"] = ["New South Wales", "Victoria"],
            ["South Australia"] = ["New South Wales", "Queensland", "Victoria"],
            ["Victoria"] = ["New South Wales", "Queensland"],
            ["Western Australia"] = ["South Australia"],
            ["Tasmania"] = ["Victoria"],
            ["New Zealand"] = ["New South Wales", "Victoria"],
        }),
        new("India", "India", "Asia", 3, new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
        {
            ["Northern India"] = ["Eastern India", "Southern India", "Western India"],
            ["Eastern India"] = ["Northern India", "Southern India", "Western India"],
            ["Southern India"] = ["Northern India", "Eastern India", "Western India"],
            ["Western India"] = ["Northern India", "Eastern India", "Southern India"],
        }),
        new("South America", "South America", "South America", 3, new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
        {
            ["Northern South America"] = ["Andean Region"],
            ["Andean Region"] = ["Northern South America"],
            ["Brazil"] = ["Southern Cone"],
            ["Southern Cone"] = ["Andean Region"],
            ["Other South America"] = ["Northern South America"],
        }),
        new("Africa", "Africa", "Africa", 3, new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
        {
            ["North Africa"] = ["West Africa"],
            ["West Africa"] = ["Central Africa"],
            ["Central Africa"] = ["West Africa"],
            ["East Africa"] = ["Central Africa", "Southern Africa"],
            ["Southern Africa"] = ["East Africa"],
        }),
        new("Asia", "Continental Asia", "Asia", 3, new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
        {
            ["China"] = ["Korea"],
            ["Korea"] = ["China"],
            ["Southeast Asia"] = ["China"],
            ["Central Asia"] = ["Western Asia"],
            ["Western Asia"] = ["Central Asia"],
        }),
    ];

    public static IReadOnlyList<string> HomeRegionNames { get; } = Array.AsReadOnly(
        Markets.SelectMany(m => m.Expansion.Keys).ToArray());

    // Shared canonical keys; region identity comes from the actual database mapping.
    // Expansion relationships are size criteria, never Spillover rates.
    public static IReadOnlyList<string> RegionKeys { get; } = Array.AsReadOnly(
        Markets.SelectMany(m => m.Expansion.Keys.Select(r => m.Key + "/" + r)).ToArray());

    private static (Market Market, string Region)? Resolve(string? location)
    {
        if (string.IsNullOrWhiteSpace(location)) return null;
        string value = location.Trim();
        foreach (var market in Markets)
        foreach (string region in market.Expansion.Keys)
            if (string.Equals(value, region, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(value, market.Key + "/" + region, StringComparison.OrdinalIgnoreCase))
                return (market, region);
        return null;
    }

    public static bool HasHomeRegion(string? location) => Resolve(location).HasValue;

    public static CompanySize Calculate(string? location, IReadOnlyDictionary<string, int>? ratings,
        int maximumSizeCode = 0)
    {
        var home = Resolve(location);
        if (home is null || ratings is null) return CompanySize.Local;
        var (market, region) = home.Value;
        int Rating(Market m, string r) => ratings.TryGetValue(m.Key + "/" + r, out int v)
            ? Math.Clamp(v, 0, 100) : 0;
        bool Complete(Market m, int min) => m.Expansion.Keys.All(r => Rating(m, r) >= min);
        bool Expansion(int min) => market.Expansion[region].Any(r => Rating(market, r) >= min);
        bool Coverage(int min) => market.Expansion.Keys.Count(r => Rating(market, r) >= min) >= market.Required;
        var domestic = Markets.Where(m => m != market && m.Continent == market.Continent).ToArray();
        var overseas = Markets.Where(m => m.Continent != market.Continent).ToArray();
        CompanySize size = CompanySize.Local;
        // Each tier can only be reached after satisfying every preceding tier.
        if (Rating(market, region) >= 20)
        {
            size = CompanySize.Territorial;
            if (Rating(market, region) >= 40 && Expansion(20))
            {
                size = CompanySize.Regional;
                if (Rating(market, region) >= 60 && Coverage(40) && Expansion(40))
                {
                    size = CompanySize.National;
                    bool continental = domestic.Length == 0
                        ? Complete(market, 75)
                        : Rating(market, region) >= 75 && Coverage(75) && Expansion(75)
                          && domestic.Any(m => Complete(m, 50));
                    if (continental)
                    {
                        size = CompanySize.Continental;
                        if (overseas.Any(m => Complete(m, 65)))
                        {
                            size = CompanySize.International;
                            if (Complete(market, 80) &&
                                Markets.Where(m => Complete(m, 80))
                                    .Select(m => m.Continent).Distinct().Count() >= 4)
                                size = CompanySize.Global;
                        }
                    }
                }
            }
        }
        if (maximumSizeCode is >= 1 and <= 7)
            size = CompanySizeRules.FromCode(Math.Min(CompanySizeRules.Code(size), maximumSizeCode));
        return size;
    }

    public static string? GetHomeRegionName(string? location) => Resolve(location)?.Region;

    // Explain the actual result without changing the qualification rules.
    public static string DescribeCalculatedSize(string? location,
        IReadOnlyDictionary<string, int>? ratings, int maximumSizeCode = 0)
    {
        var home = Resolve(location);
        if (home is null)
            return "This company is considered a Local company because no valid base region has been selected. Select a base region in Company General to calculate its size from popularity.";

        var (market, region) = home.Value;
        CompanySize qualifiedSize = Calculate(location, ratings);
        CompanySize size = Calculate(location, ratings, maximumSizeCode);
        string geography = qualifiedSize switch
        {
            CompanySize.Local or CompanySize.Territorial => $"{region} ({market.Label})",
            CompanySize.Regional or CompanySize.National => $"{region} and the wider {market.Label} market",
            CompanySize.Continental => Markets.Count(m => m.Continent == market.Continent) == 1
                ? $"all regions of {market.Label}"
                : $"{market.Label} and the relevant markets within {market.Continent}",
            CompanySize.International or CompanySize.Global => $"{market.Label} and the qualifying international markets",
            _ => region
        };

        if ((int)size < (int)qualifiedSize)
            return $"Based on the popularity values in {geography}, this company qualifies for {qualifiedSize} size. However, its Maximum Company Size setting limits it to {size} size.";

        string article = size == CompanySize.International ? "an" : "a";
        return $"Based on the popularity values in {geography}, this company is considered {article} {size} company.";
    }

    public sealed record CriteriaRow(string Size, string Milestone, string Requirement);

    // One structured row per size, using the same region data as Calculate.
    public static IReadOnlyList<CriteriaRow> GetCriteriaRows(string? location)
    {
        var home = Resolve(location);
        if (home is null)
            return new CriteriaRow[]
            {
                new("Local", "STARTING OUT", "Automatically qualifies. No minimum popularity."),
                new("Territorial", "LAYING THE FOUNDATION", "20 popularity in the home region."),
                new("Regional", "BUILDING A FANBASE", "40 in the home region and 20 in a designated expansion region."),
                new("National", "SECURE AND EXPAND", "60 at home and 40 in at least 60% of the home market, rounded up, including a designated expansion region."),
                new("Continental", "CONTINENTAL EXPANSION", "75 across the required home regions and 50 throughout another market on the same continent, or 75 throughout the entire home market if no other domestic market exists."),
                new("International", "INTERNATIONAL EXPANSION", "Maintain Continental requirements and achieve 65 throughout a complete overseas market."),
                new("Global", "GLOBAL REACH", "Maintain International requirements and achieve 80 throughout the home market and a complete market on each of three other continents.")
            };

        var (market, region) = home.Value;
        string expansion = string.Join(" or ", market.Expansion[region]);
        var domestic = Markets.Where(m => m != market && m.Continent == market.Continent).ToArray();
        string continental = domestic.Length == 0
            ? $"Achieve 75 throughout all {market.Expansion.Count} regions of {market.Label}."
            : $"Achieve 75 in {market.Required} regions of {market.Label}, including {region} and at least one of ({expansion}), plus 50 throughout {string.Join(" or ", domestic.Select(m => m.Label))}.";
        string overseas = string.Join(", ", Markets.Where(m => m.Continent != market.Continent).Select(m => m.Label));
        return new CriteriaRow[]
        {
            new("Local", "STARTING OUT", "Automatically qualifies. No minimum popularity."),
            new("Territorial", "LAYING THE FOUNDATION", $"Achieve 20 popularity in {region}."),
            new("Regional", "BUILDING A FANBASE", $"Achieve 40 in {region} and 20 in {expansion}."),
            new("National", "SECURE AND EXPAND", $"Achieve 60 in {region} and 40 in {market.Required - 1} other regions of {market.Label}, including at least one of ({expansion})."),
            new("Continental", "CONTINENTAL EXPANSION", continental),
            new("International", "INTERNATIONAL EXPANSION", $"Maintain Continental requirements and achieve 65 throughout one eligible overseas market: {overseas}."),
            new("Global", "GLOBAL REACH", $"Maintain International requirements and achieve 80 throughout {market.Label} and a complete market on each of three other continents.")
        };
    }

    public static string Describe(string? location, int maximumSizeCode = 0)
    {
        string cap = maximumSizeCode is >= 1 and <= 7
            ? CompanySizeRules.FromCode(maximumSizeCode).ToString() : "No Limit";
        return string.Join("\n\n", GetCriteriaRows(location).Select(row =>
            $"{row.Size}: {row.Requirement}")) +
            "\n\nEvery size requires all preceding tiers. Max Size: " + cap;
    }
}
