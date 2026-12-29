using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using PWR.Editor;
using PWR.Gameplay.ChildCompanies;
using PWR.Gameplay.CompanySizes;

namespace PWR.Services;

public static partial class InsiderNewsService
{
    private static readonly (string MarketKey, string AreaName, (string Name, string Column)[] Regions)[] DirectoryHomeAreas =
    [
        ("America", "United States", [
            ("Great Lakes", "Over1"), ("Mid Atlantic", "Over2"), ("Mid South", "Over3"), ("Mid West", "Over4"),
            ("New England", "Over5"), ("North West", "Over6"), ("South East", "Over7"), ("South West", "Over8"),
            ("Tri State", "Over9"), ("Puerto Rico", "Over10"), ("Hawaii", "Over11")
        ]),
        ("Canada", "Canada", [
            ("The Maritimes", "Over12"), ("Quebec", "Over13"), ("Ontario", "Over14"), ("Alberta", "Over15"),
            ("Saskatchewan", "Over16"), ("Manitoba", "Over17"), ("British Columbia", "Over18")
        ]),
        ("Mexico", "Mexico", [
            ("Noreste", "Over19"), ("Noroccidente", "Over20"), ("Occidente", "Over21"),
            ("Centro", "Over22"), ("Sur", "Over23"), ("Sureste", "Over24")
        ]),
        ("British Isles", "British Isles", [
            ("Midlands", "Over25"), ("Northern England", "Over26"), ("Southern England", "Over27"),
            ("Scotland", "Over28"), ("Ireland", "Over29"), ("Wales", "Over30")
        ]),
        ("Europe", "Europe", [
            ("Central Europe", "Over31"), ("Eastern Europe", "Over32"), ("Eastern-Central Europe", "Over33"),
            ("Iberia", "Over34"), ("Northern Europe", "Over35"), ("Southern Europe", "Over36"),
            ("Southern Mediterranean", "Over37"), ("Western Europe", "Over38")
        ]),
        ("Japan", "Japan", [
            ("Tohoku", "Over39"), ("Kanto", "Over40"), ("Chubu", "Over41"), ("Kansai", "Over42"),
            ("Chugoku", "Over43"), ("Shikoku", "Over44"), ("Kyushu", "Over45"), ("Hokkaido", "Over46")
        ]),
        ("India", "India", [
            ("Northern India", "Over47"), ("Eastern India", "Over48"), ("Southern India", "Over49"), ("Western India", "Over50")
        ]),
        ("Oceania", "Oceania", [
            ("New South Wales", "Over51"), ("Queensland", "Over52"), ("South Australia", "Over53"),
            ("Victoria", "Over54"), ("Western Australia", "Over55"), ("Tasmania", "Over56"), ("New Zealand", "Over57")
        ]),
        ("South America", "South America", [
            ("Northern South America", "Over58"), ("Andean Region", "Over59"),
            ("Brazil", "Over60"), ("Southern Cone", "Over61"), ("Other South America", "Over62")
        ]),
        ("Africa", "Africa", [
            ("North Africa", "Over63"), ("West Africa", "Over64"), ("Central Africa", "Over65"),
            ("East Africa", "Over66"), ("Southern Africa", "Over67")
        ]),
        ("Asia", "Continental Asia", [
            ("China", "Over68"), ("Korea", "Over69"), ("Southeast Asia", "Over70"),
            ("Central Asia", "Over71"), ("Western Asia", "Over72")
        ])
    ];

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
    private static CompanyDirectorySnapshot ReadCompanyDirectory(DateTime? date,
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
        double WorkerAvgPopularity(int workerId)
        {
            if (!workerPops.TryGetValue(workerId, out var popRow)) return 0;
            double sum = 0;
            for (var i = 1; i <= 72; i++)
            {
                var value = Number(popRow, "Over" + i) ?? 0;
                if (value > 0) sum += value;
            }
            return sum / 72.0;
        }
        Dictionary<string, int> BuildCompanyRatings(Row? popRow)
        {
            var ratings = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            foreach (var area in DirectoryHomeAreas)
                foreach (var region in area.Regions)
                {
                    var raw = popRow is null ? 0 : (Number(popRow, region.Column) ?? 0);
                    ratings[area.MarketKey + "/" + region.Name] = Math.Clamp((int)Math.Round(raw, MidpointRounding.AwayFromZero), 0, 100);
                }
            return ratings;
        }
        IReadOnlyList<InsiderRegionPopularity> ReadHomeAreaPopularity(string basedIn, Row? popRow)
        {
            var matched = DirectoryHomeAreas.FirstOrDefault(a =>
                a.Regions.Any(r => r.Name.Equals(basedIn, StringComparison.OrdinalIgnoreCase)) ||
                a.AreaName.Equals(basedIn, StringComparison.OrdinalIgnoreCase) ||
                a.MarketKey.Equals(basedIn, StringComparison.OrdinalIgnoreCase) ||
                (basedIn.Equals("East-Central Europe", StringComparison.OrdinalIgnoreCase) && a.MarketKey == "Europe") ||
                (basedIn.Equals("South Mediterranean", StringComparison.OrdinalIgnoreCase) && a.MarketKey == "Europe"));
            if (matched.Regions is null)
            {
                matched = popRow is null
                    ? DirectoryHomeAreas[0]
                    : DirectoryHomeAreas
                        .OrderByDescending(a => a.Regions.Average(r => Math.Max(0, Number(popRow, r.Column) ?? 0)))
                        .First();
            }
            return matched.Regions.Select(r =>
            {
                var raw = popRow is null ? 0 : (Number(popRow, r.Column) ?? 0);
                var score = Math.Clamp((int)Math.Round(raw, MidpointRounding.AwayFromZero), 0, 100);
                return new InsiderRegionPopularity(r.Name, score);
            }).ToArray();
        }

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
            var size = CompanySizeCalculator.Calculate(basedIn == "—" ? null : basedIn, ratings);
            var sizeCode = CompanySizeRules.Code(size);
            var avgPop = ratings.Values.Average();
            var prestige = Number(row, "Prestige") ?? 0;
            return (Uid: uid, Name: Text(row, "Name"), SizeName: size.ToString(), SizeCode: sizeCode, AvgPop: avgPop, Prestige: prestige);
        })
            .OrderByDescending(s => s.SizeCode)
            .ThenByDescending(s => s.AvgPop)
            .ThenByDescending(s => s.Prestige)
            .ThenBy(s => s.Name, StringComparer.OrdinalIgnoreCase)
            .Select((s, index) => (s.Uid, s.SizeName, s.SizeCode, WorldRank: index + 1))
            .ToDictionary(s => s.Uid, s => (s.SizeName, s.SizeCode, s.WorldRank));

        ILookup<int, Row> ByCompany(string table, string key = "FedUID") => read(table)
            .Where(r => Int(r, key) is > 0).ToLookup(r => Int(r, key)!.Value);
        var bios = ByCompany("tblCompanyBio");
        var powers = ByCompany("tblCompanyPower");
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
            // Recorded contracts whose start is not in the future; do not invent expiry rules.
            var roster = contracts[uid]
                .Where(r => Int(r, "Employee") is int id && workers.TryGetValue(id, out var w) &&
                    !Bool(w, "Deceased") && !Bool(w, "Dead") &&
                    (Date(w, "Death") is not DateTime death || death.Date > today.Date) &&
                    (Date(r, "ContractBegins") is not DateTime begins || begins.Date <= today.Date))
                .GroupBy(r => Int(r, "Employee")!.Value)
                .Select(g => g.OrderByDescending(r => Int(r, "Push") ?? 0)
                    .ThenByDescending(r => Date(r, "ContractBegins")).First())
                .OrderByDescending(r => Int(r, "Push") ?? 0)
                .ThenBy(r => WorkerName(Int(r, "Employee")), StringComparer.OrdinalIgnoreCase).ToArray();
            string ContractName(Row r) => Text(r, "Name") is { Length: > 0 } contractName
                ? contractName : WorkerName(Int(r, "Employee"));

            var personnel = new List<CompanySelectionLine>();
            var featured = new HashSet<int>();
            void AddPerson(int? id, string role)
            {
                if (id is not int person) return;
                var workerName = WorkerName(person);
                if (workerName.Length == 0) return;
                personnel.Add(new(workerName, role));
                featured.Add(person);
            }
            AddPerson(Int(power, "Owner"), "Owner");
            AddPerson(Int(power, "HeadBooker"), "Booker");

            var majorStarsAdded = 0;
            foreach (var contract in roster
                .Where(r => Int(r, "Push") == 6 && Int(r, "Employee") is int)
                .OrderByDescending(r => WorkerAvgPopularity(Int(r, "Employee")!.Value))
                .ThenBy(r => ContractName(r), StringComparer.OrdinalIgnoreCase))
            {
                if (majorStarsAdded >= 6) break;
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
            var hasStanding = standings.TryGetValue(uid, out var standing);
            var sizeCode = hasStanding ? standing.SizeCode : Int(row, "CompanySize");
            var sizeText = hasStanding ? standing.SizeName : CatalogLabel(DatabaseClassificationCatalog.CompanySize, sizeCode);
            var rank = hasStanding ? standing.WorldRank : Int(row, "Ranking");
            var finance = decimal.TryParse(Text(row, "Money"), NumberStyles.Number, CultureInfo.InvariantCulture, out var money)
                ? money.ToString("$#,##0;-$#,##0;$0", CultureInfo.InvariantCulture) : "—";
            var basedIn = CatalogLabel(DatabaseClassificationCatalog.CompanyGeneral.Location, Int(row, "Based_In"));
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
                RosterCount = Count("tblContract", rosterNames.Length, "workers"),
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
                HomeAreaPopularity = ReadHomeAreaPopularity(basedIn, companyPopRow)
            });
        }
        return new(directory.OrderBy(c => c.Name, StringComparer.OrdinalIgnoreCase).ToArray(), playerCompanyUid);
    }
}