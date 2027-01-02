using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using PWR.Editor;
using PWR.Gameplay.ChildCompanies;
using PWR.Gameplay.CompanySizes;
using PWR.Gameplay.Creative;
using PWR.ViewModels;

namespace PWR.Services;

public static partial class InsiderNewsService
{
    private static string DirectoryMarketKey(string area) => area switch
    {
        "United States" => "America",
        "Continental Asia" => "Asia",
        _ => area
    };

    private static string DirectoryPrestigeLabel(double? raw)
    {
        if (raw is not double value || value < 0) return "—";
        var score = Math.Clamp((int)Math.Round(value, MidpointRounding.AwayFromZero), 0, 100);
        return score switch
        {
            <= 10 => "No Prestige",
            <= 25 => "Very Low Prestige",
            <= 45 => "Minor Prestige",
            <= 65 => "Prestigious",
            <= 84 => "Very Prestigious",
            _ => "Extremely Prestigious"
        };
    }

    private static string DirectoryMomentumLabel(double? raw)
    {
        if (raw is not double value || value < 0) return "—";
        var score = Math.Clamp((int)Math.Round(value, MidpointRounding.AwayFromZero), 0, 100);
        return score switch
        {
            <= 10 => "No Momentum",
            <= 25 => "Very Little Momentum",
            <= 45 => "Low Momentum",
            <= 65 => "Solid Momentum",
            <= 84 => "A Lot of Momentum",
            _ => "Huge Momentum"
        };
    }

    // Read the same snapshot as Insider and Office; no second MDB connection, no DB mutations.
    internal static CompanyDirectorySnapshot ReadCompanyDirectory(DateTime? date,
        Func<string, List<Row>> read, HashSet<string> schema, IReadOnlyList<InsiderStory> news,
        string pictureFolder, int? playerCompanyUid, bool controlKnown)
    {
        if (date is not DateTime today) return CompanyDirectorySnapshot.Empty;

        var workers = read("tblWorker").Where(r => Int(r, "WorkerUID") is > 0)
            .GroupBy(r => Int(r, "WorkerUID")!.Value).Where(g => g.Count() == 1)
            .ToDictionary(g => g.Key, g => g.Single());
        var workerPops = read("tblWorkerPopularity").Where(r => Int(r, "WorkerUID") is > 0)
            .GroupBy(r => Int(r, "WorkerUID")!.Value)
            .ToDictionary(g => g.Key, g => g.First());
        var companyPops = read("tblCompanyPopularity").Where(r => Int(r, "FedUID") is > 0)
            .GroupBy(r => Int(r, "FedUID")!.Value)
            .ToDictionary(g => g.Key, g => g.First());

        static string CatalogLabel(IReadOnlyList<WorkerOption> options, int? code) =>
            code is int value ? options.FirstOrDefault(o => o.Code == value)?.Label ?? "—" : "—";

        string WorkerName(int? uid) => uid is int id && workers.TryGetValue(id, out var worker) ? Text(worker, "Name") : "";
        static bool InBusiness(Row worker, DateTime today) =>
            !Bool(worker, "Deceased") && !Bool(worker, "Dead") && !Bool(worker, "LeftTheBusiness") &&
            (Date(worker, "Death") is not DateTime death || death.Date > today.Date) &&
            (Date(worker, "Debut") is not DateTime debut || debut.Date <= today.Date) &&
            Int(worker, "GameStatus") is null or 1;

        static bool WrestlingRole(Row contract, Row worker) =>
            !Bool(worker, "Retired") && !Bool(worker, "NonWrestler") &&
            Int(worker, "InRingStatus") is null or 1 &&
            (Value(worker, "Active") is null || Bool(worker, "Active")) &&
            (Bool(contract, "Wrestler") || Bool(contract, "PartTime")) &&
            (Int(contract, "RosterUsage") ?? 0) is 0 or 1;

        static double? Rating(Row? row, string column) =>
            Number(row, column) is double value && value is >= 0 and <= 100 ? value : null;

        double? WorkerAreaPopularity(int workerId, string area)
        {
            if (!workerPops.TryGetValue(workerId, out var popRow)) return null;
            var scores = WorkerSpecializedLayouts.PopularityRegions.Where(r => r.Area == area)
                .Select(r => Rating(popRow, r.Column)).ToArray();
            return scores.Length > 0 && scores.All(v => v.HasValue) ? scores.Average(v => v!.Value) : null;
        }

        static Dictionary<string, int> BuildCompanyRatings(Row? popRow) =>
            WorkerSpecializedLayouts.PopularityRegions.Where(r => Rating(popRow, r.Column).HasValue)
                .ToDictionary(r => DirectoryMarketKey(r.Area) + "/" + r.Region,
                    r => (int)Math.Round(Rating(popRow, r.Column)!.Value, MidpointRounding.AwayFromZero),
                    StringComparer.OrdinalIgnoreCase);

        static IReadOnlyList<InsiderRegionPopularity> ReadHomeAreaPopularity(string area, Row? popRow) =>
            WorkerSpecializedLayouts.PopularityRegions.Where(r => r.Area == area && Rating(popRow, r.Column).HasValue)
                .Select(r => new InsiderRegionPopularity(r.Region,
                    (int)Math.Round(Rating(popRow, r.Column)!.Value, MidpointRounding.AwayFromZero))).ToArray();

        var openCompanyRows = read("tblCompany").Where(r => Int(r, "FedUID") is > 0)
            .GroupBy(r => Int(r, "FedUID")!.Value).Where(g => g.Count() == 1).Select(g => g.Single())
            .Where(row => Text(row, "Name").Length > 0 &&
                CompanyDirectoryProjection.IsOpen(Date(row, "CompanyOpens"), Date(row, "CompanyClosed"),
                    Bool(row, "CompanyClosed"), today))
            .ToArray();

        var standings = openCompanyRows.Select(row =>
        {
            var uid = Int(row, "FedUID")!.Value;
            var basedIn = CatalogLabel(DatabaseClassificationCatalog.CompanyGeneral.Location, Int(row, "Based_In"));
            companyPops.TryGetValue(uid, out var popRow);
            var ratings = BuildCompanyRatings(popRow);
            var sizeCode = Int(row, "CompanySize");
            var sizeName = CatalogLabel(DatabaseClassificationCatalog.CompanySize, sizeCode);
            if (sizeName == "—" && CompanySizeCalculator.HasHomeRegion(basedIn) &&
                CompanySizeCalculator.RegionKeys.All(ratings.ContainsKey))
            {
                var size = CompanySizeCalculator.Calculate(basedIn, ratings, Int(row, "MaxSize") ?? 0);
                sizeCode = CompanySizeRules.Code(size);
                sizeName = size.ToString();
            }
            if (sizeName == "—") sizeCode = null;
            var avgPop = ratings.Count == CompanySizeCalculator.RegionKeys.Count ? (double?)ratings.Values.Average() : null;
            return (Uid: uid, Name: Text(row, "Name"), SizeName: sizeName, SizeCode: sizeCode,
                AvgPop: avgPop, Prestige: Number(row, "Prestige"));
        }).ToArray();
        var calculatedRanks = standings.Where(s => s.SizeCode.HasValue && s.AvgPop.HasValue)
            .OrderByDescending(s => s.SizeCode).ThenByDescending(s => s.AvgPop)
            .ThenByDescending(s => s.Prestige).ThenBy(s => s.Name, StringComparer.OrdinalIgnoreCase)
            .Select((s, index) => (s.Uid, Rank: index + 1)).ToDictionary(s => s.Uid, s => s.Rank);
        var standingByUid = standings.ToDictionary(s => s.Uid);

        ILookup<int, Row> ByCompany(string table, string key = "FedUID") => read(table)
            .Where(r => Int(r, key) is > 0).ToLookup(r => Int(r, key)!.Value);
        var bios = ByCompany("tblCompanyBio");
        var powers = ByCompany("tblCompanyPower");
        var playerRows = read("tblPlayerInfo");
        var operatingUids = openCompanyRows.Select(r => Int(r, "FedUID")!.Value).ToHashSet();
        var management = operatingUids.SelectMany(id => powers[id])
            .SelectMany(r => new[] { Int(r, "Owner"), Int(r, "HeadBooker") })
            .Concat(playerRows.Select(r => Int(r, "WorkerUID")))
            .OfType<int>().Where(id => id > 0).ToHashSet();
        var player = playerRows.Count == 1 ? playerRows[0] : null;
        var products = ByCompany("tblCompanyProduct");
        var contracts = ByCompany("tblContract", "Employer");
        var tags = ByCompany("tblTagTeam");
        var titles = ByCompany("tblTitleBelt");
        var events = ByCompany("tblEvent");
        var shows = ByCompany("tblTVShow");
        var results = read("tblShowHistory")
            .Where(r => Int(r, "UID") is > 0 && Int(r, "FedUID") is > 0 && Date(r, "ShowDate") is not null)
            .Select(r => new CompanyRecentResult(Int(r, "FedUID")!.Value, Int(r, "UID")!.Value,
                Text(r, "ShowName") is { Length: > 0 } name ? name : Text(r, "RecordName"),
                Date(r, "ShowDate")!.Value, Int(r, "ShowType"), Number(r, "OverallRating")))
            .ToArray();
        static Row? Unique(IEnumerable<Row> records) => records.Take(2).ToArray() is { Length: 1 } rows ? rows[0] : null;
        string Count(string table, int count, string noun) =>
            schema.Contains(table) ? $"{count:N0} {noun}" : "—";

        var directory = new List<CompanyDirectoryEntry>();
        foreach (var row in openCompanyRows)
        {
            var uid = Int(row, "FedUID")!.Value;
            var name = Text(row, "Name");
            var opened = Date(row, "CompanyOpens");
            var bio = Unique(bios[uid]);
            var power = Unique(powers[uid]);
            var product = Unique(products[uid]);
            var initials = Text(row, "Initals");
            if (initials.Length == 0) initials = Text(row, "Initials");
            // Same verified company biography structure as the editor: one non-key text field.
            var bioValues = bio is null ? Array.Empty<string>() : bio
                .Where(p => !p.Key.Equals("FedUID", StringComparison.OrdinalIgnoreCase))
                .Select(p => p.Value).OfType<string>().Take(2).ToArray();
            var biography = bioValues.Length == 1 ? bioValues[0] : "";
            // Use the existing contract activity rules, not mere presence of a contract record.
            var roster = contracts[uid]
                .Where(r => Int(r, "Employee") is int id && workers.TryGetValue(id, out var w) &&
                    InBusiness(w, today) &&
                    CreativeAssessmentRules.ActiveContract(Int(r, "ContractType"), Date(r, "ContractBegins"),
                        Int(r, "ExpiresIn"), today) == true)
                .GroupBy(r => Int(r, "Employee")!.Value)
                .Select(g => g.OrderByDescending(r => Date(r, "ContractBegins"))
                    .ThenBy(r => Int(r, "UID")).First())
                .OrderByDescending(r => Int(r, "Push") ?? 0)
                .ThenBy(r => WorkerName(Int(r, "Employee")), StringComparer.OrdinalIgnoreCase).ToArray();
            string ContractName(Row r) => Text(r, "Name") is { Length: > 0 } contractName
                ? contractName : WorkerName(Int(r, "Employee"));

            var personnel = new List<CompanySelectionLine>();
            var featured = new HashSet<int>();
            void AddPerson(int? id, string role, bool showUnassigned)
            {
                if (id is > 0)
                {
                    var workerName = WorkerName(id);
                    personnel.Add(new(workerName.Length > 0 ? workerName : "Worker record unavailable", role));
                    featured.Add(id.Value);
                }
                else if (showUnassigned)
                    personnel.Add(new(id == 0 ? "Unassigned" : "Not recorded", role));
            }
            // Power structure is independent of contracts. Older saves may only have
            // a verified player assignment; never override a recorded power appointment.
            int? Leadership(string field)
            {
                if (powers[uid].Skip(1).Any()) return null;
                int? id = Int(power, field);
                if (id is > 0) return id;
                if (Int(player, "CompanyUID") == uid && Int(player, "WorkerUID") is int playerId &&
                    playerId > 0 && WorkerName(playerId).Length > 0 &&
                    (Int(player, "Role") == (int)SavedPlayerRole.Owner ||
                     field == "HeadBooker" && Int(player, "Role") == (int)SavedPlayerRole.HeadBooker))
                    return playerId;
                return id;
            }
            AddPerson(Leadership("Owner"), "Owner", true);
            AddPerson(Leadership("HeadBooker"), "Head Booker", true);
            AddPerson(Int(row, "TheFace"), "Figurehead", false);
            AddPerson(Int(row, "Heir"), "Figurehead Heir", false);

            var homeArea = CreativeSaveReader.HomeArea(Int(row, "Based_In"));
            var majorStarsAdded = 0;
            foreach (var candidate in roster
                .Where(r => Int(r, "Push") == CreativeAssessmentRules.MainEventer &&
                    Int(r, "Employee") is int id && !management.Contains(id) &&
                    !Bool(workers[id], "User") && WrestlingRole(r, workers[id]))
                .Select(r => (Contract: r, Popularity: WorkerAreaPopularity(Int(r, "Employee")!.Value, homeArea)))
                .Where(c => c.Popularity.HasValue)
                .OrderByDescending(c => c.Popularity)
                .ThenBy(c => ContractName(c.Contract), StringComparer.OrdinalIgnoreCase))
            {
                if (majorStarsAdded >= 6) break;
                var contract = candidate.Contract;
                if (Int(contract, "Employee") is int workerId && featured.Add(workerId) && ContractName(contract) is { Length: > 0 } wrestler)
                {
                    personnel.Add(new(wrestler, "Major Star"));
                    majorStarsAdded++;
                }
            }

            var rosterNames = roster.Select(ContractName).Where(n => n.Length > 0).ToArray();
            var tv = shows[uid].Where(r => Has(r, "Dormant") && !Bool(r, "Dormant"))
                .Select(r => Text(r, "Name")).Where(n => n.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(n => n, StringComparer.OrdinalIgnoreCase).Select(n => new CompanySelectionShow(n, "")).ToArray();
            var standing = standingByUid[uid];
            var sizeCode = standing.SizeCode;
            var sizeText = standing.SizeName;
            var rank = Int(row, "Ranking");
            if (rank is not > 0)
                rank = calculatedRanks.TryGetValue(uid, out int calculatedRank) ? calculatedRank : null;
            var finance = decimal.TryParse(Text(row, "Money"), NumberStyles.Number, CultureInfo.InvariantCulture, out var money)
                ? money.ToString("$#,##0;-$#,##0;$0", CultureInfo.InvariantCulture) : "—";
            var basedIn = CatalogLabel(DatabaseClassificationCatalog.CompanyGeneral.Location, Int(row, "Based_In"));
            if (basedIn == "—" && homeArea.Length > 0) basedIn = homeArea;
            companyPops.TryGetValue(uid, out var companyPopRow);

            var info = new CompanySelectionData
            {
                CompanyUid = uid,
                Name = name,
                Initials = initials,
                Biography = biography,
                Logo = CompanySelectionService.FindLogo(Text(row, "Logo"), pictureFolder),
                Founded = opened is DateTime start ? start.ToString("dd MMMM yyyy", CultureInfo.InvariantCulture) + " - Present" : "—",
                SizeCode = sizeCode,
                Size = sizeText,
                Ranking = rank is > 0 ? $"Ranked #{rank} in world" : "—",
                Finances = finance,
                BasedIn = basedIn,
                Product = CatalogLabel(DatabaseClassificationCatalog.CompanyRecords.ProductPresets, Int(product, "ProductPreset")),
                Prestige = DirectoryPrestigeLabel(Number(row, "Prestige")),
                Momentum = DirectoryMomentumLabel(Number(row, "Momentum")),
                RosterCount = Count("tblContract", roster.Length, "workers"),
                TagTeams = Count("tblTagTeam", tags[uid].Count(r => Int(r, "TeamType") is >= 1 and <= 3), "tag teams"),
                Championships = Count("tblTitleBelt", titles[uid].Count(r => Int(r, "Status") == 1), "titles"),
                ActiveEvents = Count("tblEvent", events[uid].Count(r => Int(r, "Status") == 1), "active events"),
                Personnel = personnel,
                Roster = rosterNames,
                Shows = tv
            };
            bool? controlled = uid == playerCompanyUid ? true : controlKnown ? false : null;
            directory.Add(new(info, controlled, CompanyDirectoryProjection.RecentNews(news, uid, date),
                CompanyDirectoryProjection.RecentResults(results, uid, date))
            {
                HomeAreaPopularity = ReadHomeAreaPopularity(homeArea, companyPopRow)
            });
        }
        return new(directory.OrderBy(c => c.Name, StringComparer.OrdinalIgnoreCase).ToArray(), playerCompanyUid);
    }
}