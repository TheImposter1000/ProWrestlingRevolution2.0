using System;
using System.Collections.Generic;
using System.Linq;
using PWR.Editor;
using PWR.Gameplay.CompanySizes;

namespace PWR.Services;

public static partial class InsiderNewsService
{
    private sealed record RegionMap(string AreaKey, string CalculatorMarketKey, string AreaTitle, (string Label, string CalculatorName, int OverIndex)[] Regions);

    private static readonly RegionMap[] PopularityAreas =
    [
        new("United States", "America", "UNITED STATES", [
            ("Great Lakes", "Great Lakes", 1), ("Mid Atlantic", "Mid Atlantic", 2), ("Mid South", "Mid South", 3),
            ("Mid West", "Mid West", 4), ("New England", "New England", 5), ("North West", "North West", 6),
            ("South East", "South East", 7), ("South West", "South West", 8), ("Tri State", "Tri State", 9),
            ("Puerto Rico", "Puerto Rico", 10), ("Hawaii", "Hawaii", 11)
        ]),
        new("Canada", "Canada", "CANADA", [
            ("Alberta", "Alberta", 12), ("British Columbia", "British Columbia", 13), ("Manitoba", "Manitoba", 14),
            ("Ontario", "Ontario", 15), ("Quebec", "Quebec", 16), ("Saskatchewan", "Saskatchewan", 17),
            ("The Maritimes", "The Maritimes", 18)
        ]),
        new("Mexico", "Mexico", "MEXICO", [
            ("Centro", "Centro", 19), ("Noreste", "Noreste", 20), ("Noroccidente", "Noroccidente", 21),
            ("Occidente", "Occidente", 22), ("Sur", "Sur", 23), ("Sureste", "Sureste", 24)
        ]),
        new("British Isles", "British Isles", "BRITISH ISLES", [
            ("Midlands", "Midlands", 25), ("Northern England", "Northern England", 26), ("Southern England", "Southern England", 27),
            ("Ireland", "Ireland", 29), ("Scotland", "Scotland", 28), ("Wales", "Wales", 30)
        ]),
        new("Japan", "Japan", "JAPAN", [
            ("Chubu", "Chubu", 39), ("Chugoku", "Chugoku", 40), ("Hokkaido", "Hokkaido", 41), ("Kansai", "Kansai", 42),
            ("Kanto", "Kanto", 43), ("Kyushu", "Kyushu", 44), ("Shikoku", "Shikoku", 45), ("Tohoku", "Tohoku", 46)
        ]),
        new("Europe", "Europe", "EUROPE", [
            ("Central Europe", "Central Europe", 31), ("Eastern Europe", "Eastern Europe", 32),
            ("East-Central Europe", "Eastern-Central Europe", 33), ("Iberia", "Iberia", 34),
            ("Northern Europe", "Northern Europe", 35), ("Southern Europe", "Southern Europe", 36),
            ("South Mediterranean", "Southern Mediterranean", 37), ("Western Europe", "Western Europe", 38)
        ]),
        new("Oceania", "Oceania", "OCEANIA", [
            ("New South Wales", "New South Wales", 51), ("New Zealand", "New Zealand", 57), ("Queensland", "Queensland", 52),
            ("South Australia", "South Australia", 53), ("Tasmania", "Tasmania", 56), ("Victoria", "Victoria", 54),
            ("Western Australia", "Western Australia", 55)
        ]),
        new("India", "India", "INDIA", [
            ("Eastern India", "Eastern India", 48), ("Northern India", "Northern India", 47),
            ("Southern India", "Southern India", 49), ("Western India", "Western India", 50)
        ]),
        new("South America", "South America", "SOUTH AMERICA", [
            ("Northern South America", "Northern South America", 58), ("Andean Region", "Andean Region", 59),
            ("Brazil", "Brazil", 60), ("Southern Cone", "Southern Cone", 61), ("Other South America", "Other South America", 62)
        ]),
        new("Africa", "Africa", "AFRICA", [
            ("North Africa", "North Africa", 63), ("West Africa", "West Africa", 64),
            ("Central Africa", "Central Africa", 65), ("East Africa", "East Africa", 66), ("Southern Africa", "Southern Africa", 67)
        ]),
        new("Continental Asia", "Asia", "CONTINENTAL ASIA", [
            ("China", "China", 68), ("Korea", "Korea", 69),
            ("Southeast Asia", "Southeast Asia", 70), ("Central Asia", "Central Asia", 71), ("Western Asia", "Western Asia", 72)
        ])
    ];

    private sealed record CompanyStanding(int SizeCode, string SizeLabel, int WorldRank);

    private static string CatalogLabel(IReadOnlyList<WorkerOption> options, int? code) =>
        code is int value ? options.FirstOrDefault(o => o.Code == value)?.Label ?? "" : "";

    private static string CompanyPrestigeName(int prestige) => prestige switch
    {
        <= 10 => "No Prestige",
        <= 25 => "Very Low Prestige",
        <= 45 => "Minor Prestige",
        <= 65 => "Prestigious",
        <= 84 => "Very Prestigious",
        _ => "Extremely Prestigious"
    };

    private static string CompanyMomentumName(int momentum) => momentum switch
    {
        <= 10 => "No Momentum",
        <= 25 => "Very Little Momentum",
        <= 45 => "Low Momentum",
        <= 65 => "Solid Momentum",
        <= 84 => "A Lot of Momentum",
        _ => "Huge Momentum"
    };

    private static Dictionary<int, CompanyStanding> CalculateCompanyStandings(Func<string, List<Row>> read)
    {
        var entries = ReadCompanyRankings(read, "");
        return entries.ToDictionary(c => c.CompanyUid, c => new CompanyStanding(c.SizeCode, c.Size, c.WorldRank));
    }

    private static IReadOnlyList<InsiderPopularWorker> ReadPopularWorkers(DateTime current, Func<string, List<Row>> read, string pictureFolder)
    {
        var companies = read("tblCompany")
            .Where(r => Int(r, "FedUID") is > 0)
            .GroupBy(r => Int(r, "FedUID")!.Value)
            .ToDictionary(g => g.Key, g => g.First());

        var bios = read("tblWorkerBio")
            .Where(r => Int(r, "WorkerUID") is > 0)
            .GroupBy(r => Int(r, "WorkerUID")!.Value)
            .ToDictionary(g => g.Key, g => ReadBioText(g.First()));

        var popByWorker = read("tblWorkerPopularity")
            .Where(r => Int(r, "WorkerUID") is > 0)
            .GroupBy(r => Int(r, "WorkerUID")!.Value)
            .ToDictionary(g => g.Key, g => g.First());

        var contractsByWorker = read("tblContract")
            .Where(r => Int(r, "Employee") is > 0)
            .GroupBy(r => Int(r, "Employee")!.Value)
            .ToDictionary(g => g.Key, g => g.OrderByDescending(c => Int(c, "Push") ?? 0).First());

        var list = new List<InsiderPopularWorker>();
        foreach (var row in read("tblWorker"))
        {
            if (Int(row, "WorkerUID") is not int uid || uid <= 0) continue;
            var name = Text(row, "Name");
            if (name.Length == 0) continue;
            if (Bool(row, "Deceased") || Bool(row, "Dead")) continue;

            var isActive = !Has(row, "Active") || Bool(row, "Active");
            var contract = contractsByWorker.GetValueOrDefault(uid);
            var employerId = contract is null ? 0 : Int(contract, "Employer") ?? 0;
            var companyRow = employerId > 0 ? companies.GetValueOrDefault(employerId) : null;
            var companyName = companyRow is null ? "Free Agent" : FormatCompanyLabel(companyRow);

            var pushCode = contract is null ? (int?)null : Int(contract, "Push");
            var pushName = contract is null ? "Free Agent" : CatalogLabel(DatabaseClassificationCatalog.Contract.PushOptions, pushCode);
            if (string.IsNullOrWhiteSpace(pushName)) pushName = "Active Roster";

            var age = CalculateAge(Date(row, "Born"), current);
            var popRow = popByWorker.GetValueOrDefault(uid);
            var areas = ReadAreas(popRow);
            var (momentumScore, momentumLabel) = ReadWorkerMomentum(row, contract);
            var portrait = AvatarSelectionService.ResolveWorkerPicturePath(Text(row, "Picture"), pictureFolder) ?? "";

            list.Add(new InsiderPopularWorker(
                uid,
                name,
                companyName,
                pushName,
                age,
                bios.GetValueOrDefault(uid, ""),
                momentumScore,
                momentumLabel,
                portrait,
                isActive,
                pushCode == 6,
                contract is null,
                areas));
        }

        return list.OrderByDescending(w => w.AvgWorldPop).ThenBy(w => w.Name, StringComparer.OrdinalIgnoreCase).ToArray();
    }

    private static IReadOnlyList<InsiderCompanyRankingEntry> ReadCompanyRankings(Func<string, List<Row>> read, string pictureFolder)
    {
        var bios = read("tblCompanyBio")
            .Where(r => Int(r, "FedUID") is > 0)
            .GroupBy(r => Int(r, "FedUID")!.Value)
            .ToDictionary(g => g.Key, g => ReadBioText(g.First()));

        var popByCompany = read("tblCompanyPopularity")
            .Where(r => Int(r, "FedUID") is > 0)
            .GroupBy(r => Int(r, "FedUID")!.Value)
            .ToDictionary(g => g.Key, g => g.First());

        var raw = new List<InsiderCompanyRankingEntry>();
        foreach (var row in read("tblCompany"))
        {
            if (Int(row, "FedUID") is not int uid || uid <= 0) continue;
            var name = Text(row, "Name");
            if (name.Length == 0) continue;
            if (Date(row, "CompanyClosed") is not null) continue;

            var initials = Text(row, "Initals");
            if (initials.Length == 0) initials = Text(row, "Initials");

            var basedIn = CatalogLabel(DatabaseClassificationCatalog.CompanyGeneral.Location, Int(row, "Based_In"));
            var popRow = popByCompany.GetValueOrDefault(uid);
            var areas = ReadAreas(popRow);
            var ratings = BuildCalculatorRatings(popRow);

            var recordedSizeCode = Int(row, "CompanySize");
            var sizeLabel = CatalogLabel(DatabaseClassificationCatalog.CompanySize, recordedSizeCode);
            int sizeCode;
            if (!string.IsNullOrWhiteSpace(sizeLabel) && recordedSizeCode is > 0)
            {
                sizeCode = recordedSizeCode.Value;
            }
            else
            {
                var maxSizeCap = Int(row, "MaxSize") ?? 0;
                var calculated = CompanySizeCalculator.Calculate(basedIn, ratings, maxSizeCap);
                sizeCode = CompanySizeRules.Code(calculated);
                sizeLabel = calculated.ToString();
            }

            var ranking = Int(row, "Ranking") ?? 0;
            var prestige = ReadScore(row, "Prestige") ?? 0;
            var momentum = ReadScore(row, "Momentum") ?? 50;
            var homeArea = InferHomeAreaKey(basedIn, areas);

            raw.Add(new InsiderCompanyRankingEntry(
                ranking > 0 ? ranking : int.MaxValue,
                uid,
                name,
                initials,
                sizeLabel,
                sizeCode,
                prestige,
                CompanyPrestigeName(prestige),
                momentum,
                CompanyMomentumName(momentum),
                basedIn,
                homeArea,
                bios.GetValueOrDefault(uid, ""),
                Text(row, "Logo"),
                pictureFolder,
                areas));
        }

        var ordered = raw
            .OrderBy(c => c.WorldRank)
            .ThenByDescending(c => c.SizeCode)
            .ThenByDescending(c => c.AvgWorldPop)
            .ThenByDescending(c => c.Prestige)
            .ThenBy(c => c.Name, StringComparer.OrdinalIgnoreCase)
            .ToArray();

        return ordered.Select((c, i) => c.WorldRank == int.MaxValue ? c with { WorldRank = i + 1 } : c).ToArray();
    }

    private static (int Score, string Label) ReadWorkerMomentum(Row workerRow, Row? contractRow)
    {
        var raw = ReadScore(contractRow, "Momentum") ?? ReadScore(workerRow, "Momentum");
        if (raw is null) return (55, "Neutral");

        if (raw.Value is >= 1 and <= 10)
        {
            var label = CatalogLabel(DatabaseClassificationCatalog.Contract.MomentumOptions, raw.Value);
            var midpointScore = 5 + 10 * (raw.Value - 1);
            return (midpointScore, string.IsNullOrWhiteSpace(label) ? "Neutral" : label);
        }
        if (raw.Value == 0)
        {
            return (55, "Neutral");
        }

        var bandIndex = Math.Clamp(raw.Value / 10, 0, 9);
        var bandLabel = CatalogLabel(DatabaseClassificationCatalog.Contract.MomentumOptions, bandIndex + 1);
        return (raw.Value, string.IsNullOrWhiteSpace(bandLabel) ? "Neutral" : bandLabel);
    }

    private static Dictionary<string, int> BuildCalculatorRatings(Row? popRow)
    {
        var map = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        if (popRow is null) return map;
        foreach (var area in PopularityAreas)
        {
            foreach (var r in area.Regions)
            {
                map[$"{area.CalculatorMarketKey}/{r.CalculatorName}"] = ReadRegionScore(popRow, r.OverIndex);
            }
        }
        return map;
    }

    private static IReadOnlyList<InsiderAreaPopularity> ReadAreas(Row? popRow) =>
        PopularityAreas.Select(area => new InsiderAreaPopularity(
            area.AreaKey,
            area.AreaTitle,
            area.Regions.Select(r => new InsiderRegionPopularity(r.Label, ReadRegionScore(popRow, r.OverIndex))).ToArray()))
        .ToArray();

    private static int ReadRegionScore(Row? row, int overIndex)
    {
        if (row is null) return 0;
        var val = ReadScore(row, $"Over{overIndex}") ?? ReadScore(row, $"Pop{overIndex}") ?? 0;
        return Math.Clamp(val, 0, 100);
    }

    private static int? ReadScore(Row? row, string key)
    {
        if (row is null || !Has(row, key)) return null;
        if (Number(row, key) is double d) return Math.Clamp((int)Math.Round(d), 0, 100);
        if (Int(row, key) is int i) return Math.Clamp(i, 0, 100);
        return null;
    }

    private static string ReadBioText(Row row)
    {
        var profile = Text(row, "Profile");
        if (profile.Length > 0) return profile;
        var bio = Text(row, "Biography");
        if (bio.Length > 0) return bio;
        foreach (var pair in row)
        {
            if (pair.Key.EndsWith("UID", StringComparison.OrdinalIgnoreCase)) continue;
            if (pair.Value is string s && !string.IsNullOrWhiteSpace(s)) return s.Trim();
        }
        return "";
    }

    private static int? CalculateAge(DateTime? born, DateTime current)
    {
        if (born is not DateTime b || b.Year < 1850 || b > current) return null;
        var age = current.Year - b.Year;
        if (b.Date > current.Date.AddYears(-age)) age--;
        return age is >= 14 and <= 110 ? age : null;
    }

    private static string FormatCompanyLabel(Row companyRow)
    {
        var name = Text(companyRow, "Name");
        var initials = Text(companyRow, "Initals");
        if (initials.Length == 0) initials = Text(companyRow, "Initials");
        return initials.Length > 0 && !name.Contains($"({initials})", StringComparison.OrdinalIgnoreCase)
            ? $"{name} ({initials})"
            : name;
    }

    private static string InferHomeAreaKey(string basedIn, IReadOnlyList<InsiderAreaPopularity> areas)
    {
        if (!string.IsNullOrWhiteSpace(basedIn))
        {
            if (basedIn.Contains("USA", StringComparison.OrdinalIgnoreCase) ||
                basedIn.Contains("United States", StringComparison.OrdinalIgnoreCase) ||
                basedIn.Contains("America", StringComparison.OrdinalIgnoreCase))
                return "United States";

            foreach (var area in PopularityAreas)
            {
                if (basedIn.Contains(area.AreaKey, StringComparison.OrdinalIgnoreCase) ||
                    basedIn.Contains(area.CalculatorMarketKey, StringComparison.OrdinalIgnoreCase))
                    return area.AreaKey;
                if (area.Regions.Any(r => basedIn.Contains(r.Label, StringComparison.OrdinalIgnoreCase)))
                    return area.AreaKey;
            }
        }

        return areas.OrderByDescending(a => a.Average).FirstOrDefault()?.Key ?? "United States";
    }
}