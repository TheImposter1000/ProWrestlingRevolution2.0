using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using PWR.Editor;

namespace PWR.Services;

public static partial class InsiderNewsService
{
    // Read the same snapshot as Insider and Office; no second MDB connection, no DB mutations.
    private static CompanyDirectorySnapshot ReadCompanyDirectory(DateTime? date,
        Func<string, List<Row>> read, HashSet<string> schema, IReadOnlyList<InsiderStory> news,
        string pictureFolder, int? playerCompanyUid, bool controlKnown)
    {
        if (date is not DateTime today) return CompanyDirectorySnapshot.Empty;

        var workers = read("tblWorker").Where(r => Int(r, "WorkerUID") is > 0)
            .GroupBy(r => Int(r, "WorkerUID")!.Value).Where(g => g.Count() == 1)
            .ToDictionary(g => g.Key, g => g.Single());
        string WorkerName(int? uid) => uid is int id && workers.TryGetValue(id, out var worker) ? Text(worker, "Name") : "";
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
        static string Lookup(IReadOnlyList<WorkerOption> options, int? code) =>
            code is int value ? options.FirstOrDefault(o => o.Code == value)?.Label ?? "—" : "—";
        static string Rating(Row row, string field) => Number(row, field) is double value && value is >= 0 and <= 100
            ? value.ToString("0.##", CultureInfo.InvariantCulture) + "/100" : "—";
        string Count(string table, int count, string noun) =>
            schema.Contains(table) ? $"{count:N0} {noun}" : "—";

        var directory = new List<CompanyDirectoryEntry>();
        foreach (var row in read("tblCompany").Where(r => Int(r, "FedUID") is > 0)
                     .GroupBy(r => Int(r, "FedUID")!.Value).Where(g => g.Count() == 1).Select(g => g.Single()))
        {
            var uid = Int(row, "FedUID")!.Value;
            var name = Text(row, "Name");
            var opened = Date(row, "CompanyOpens");
            if (name.Length == 0 || !CompanyDirectoryProjection.IsOpen(opened, Date(row, "CompanyClosed"),
                Bool(row, "CompanyClosed"), today)) continue;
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
            AddPerson(Int(power, "HeadBooker"), "Head Booker");
            AddPerson(Int(row, "TheFace"), "Figurehead");
            foreach (var contract in roster.Where(r => Int(r, "Push") == 6))
            {
                if (personnel.Count >= 8) break;
                if (Int(contract, "Employee") is int workerId && featured.Add(workerId) && ContractName(contract) is { Length: > 0 } wrestler)
                    personnel.Add(new(wrestler, Lookup(DatabaseClassificationCatalog.Contract.PushOptions, 6)));
            }
            var rosterNames = roster.Select(ContractName).Where(n => n.Length > 0).ToArray();
            var tv = shows[uid].Where(r => Has(r, "Dormant") && !Bool(r, "Dormant"))
                .Select(r => Text(r, "Name")).Where(n => n.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(n => n, StringComparer.OrdinalIgnoreCase).Select(n => new CompanySelectionShow(n, "")).ToArray();
            var size = Int(row, "CompanySize");
            var rank = Int(row, "Ranking");
            var finance = decimal.TryParse(Text(row, "Money"), NumberStyles.Number, CultureInfo.InvariantCulture, out var money)
                ? money.ToString("$#,##0;-$#,##0;$0", CultureInfo.InvariantCulture) : "—";
            var info = new CompanySelectionData
            {
                CompanyUid = uid, Name = name, Initials = initials, Biography = biography,
                Logo = CompanySelectionService.FindLogo(Text(row, "Logo"), pictureFolder),
                Founded = opened is DateTime start ? start.ToString("dd MMMM yyyy", CultureInfo.InvariantCulture) + " - Present" : "—",
                SizeCode = size, Size = Lookup(DatabaseClassificationCatalog.CompanySize, size),
                Ranking = rank is > 0 ? $"Ranked #{rank} in world" : "—", Finances = finance,
                BasedIn = Lookup(DatabaseClassificationCatalog.CompanyGeneral.Location, Int(row, "Based_In")),
                Product = Lookup(DatabaseClassificationCatalog.CompanyRecords.ProductPresets, Int(product, "ProductPreset")),
                Prestige = Rating(row, "Prestige"), Momentum = Rating(row, "Momentum"),
                RosterCount = Count("tblContract", rosterNames.Length, "workers"),
                TagTeams = Count("tblTagTeam", tags[uid].Count(r => Int(r, "TeamType") is >= 1 and <= 3), "tag teams"),
                Championships = Count("tblTitleBelt", titles[uid].Count(r => Int(r, "Status") == 1), "titles"),
                ActiveEvents = Count("tblEvent", events[uid].Count(r => Int(r, "Status") == 1), "active events"),
                Personnel = personnel, Roster = rosterNames, Shows = tv
            };
            bool? controlled = uid == playerCompanyUid ? true : controlKnown ? false : null;
            directory.Add(new(info, controlled, CompanyDirectoryProjection.RecentNews(news, uid, date),
                CompanyDirectoryProjection.RecentResults(results, uid, date)));
        }
        return new(directory.OrderBy(c => c.Name, StringComparer.OrdinalIgnoreCase).ToArray(), playerCompanyUid);
    }
}
