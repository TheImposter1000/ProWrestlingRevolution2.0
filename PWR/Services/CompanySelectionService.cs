using System;
using System.Collections.Generic;
using System.Data;
using System.Data.OleDb;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using PWR.Editor;

namespace PWR.Services;

public sealed record CompanySelectionLine(string Label, string Value);
public sealed record CompanySelectionShow(string Name, string Details);

public sealed class CompanySelectionData
{
    public int CompanyUid { get; init; }
    public string Name { get; init; } = "";
    public string Initials { get; init; } = "";
    public int? OwnerWorkerUid { get; init; }
    public int? HeadBookerWorkerUid { get; init; }
    public IReadOnlyList<int> ContractedWorkerUids { get; init; } = [];
    public IReadOnlyList<int> ExclusiveWorkerUids { get; init; } = [];
    public string ProfileTitle => string.IsNullOrWhiteSpace(Initials)
        ? Name + ", AI controlled" : $"{Name} ({Initials}), AI controlled";
    public string Biography { get; init; } = "";
    public ImageSource? Logo { get; init; }
    public string Founded { get; init; } = "—";
    public int? SizeCode { get; init; }
    public string Size { get; init; } = "—";
    public string Ranking { get; init; } = "—";
    public string Finances { get; init; } = "—";
    public string BasedIn { get; init; } = "—";
    public string Product { get; init; } = "—";
    public string Prestige { get; init; } = "—";
    public string Momentum { get; init; } = "—";
    public string RosterCount { get; init; } = "—";
    public string TagTeams { get; init; } = "—";
    public string Championships { get; init; } = "—";
    public string ActiveEvents { get; init; } = "—";
    public IReadOnlyList<CompanySelectionLine> Personnel { get; init; } = [];
    public IReadOnlyList<string> Roster { get; init; } = [];
    public IReadOnlyList<CompanySelectionShow> Shows { get; init; } = [];
    public IReadOnlyList<CompanySelectionLine> Profile => [
        new("Founded:", Founded), new("Size:", Size), new("Ranking:", Ranking),
        new("Finances:", Finances), new("Based In:", BasedIn), new("Product:", Product)];
    public IReadOnlyList<CompanySelectionLine> Status => [
        new("Prestige", Prestige), new("Momentum", Momentum), new("Roster Size", RosterCount),
        new("Tag Teams", TagTeams), new("Championships", Championships), new("Active Events", ActiveEvents)];
}

/// <summary>Loads company selection from the new game's copied MDB. Never writes to it.</summary>
public static class CompanySelectionService
{
    private sealed class Row : Dictionary<string, object?>
    {
        public Row() : base(StringComparer.OrdinalIgnoreCase) { }
    }

    public static IReadOnlyList<CompanySelectionData> Load(NewGameSession session)
    {
        using var connection = SaveDatabase.Open(SaveDatabase.ValidateSession(session), readOnly: true);
        var schema = connection.GetSchema("Tables");
        var tables = schema.Rows.Cast<DataRow>()
            .Select(r => Convert.ToString(r["TABLE_NAME"]) ?? "")
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        List<Row>? Read(string table, bool required = false)
        {
            if (!tables.Contains(table))
            {
                if (required) throw new InvalidOperationException($"The save is missing {table}.");
                return null;
            }
            using var command = new OleDbCommand($"SELECT * FROM [{table}]", connection);
            using var reader = command.ExecuteReader();
            var rows = new List<Row>();
            while (reader.Read())
            {
                var row = new Row();
                for (int i = 0; i < reader.FieldCount; i++)
                    row[reader.GetName(i)] = reader.IsDBNull(i) ? null : reader.GetValue(i);
                rows.Add(row);
            }
            return rows;
        }
        var companies = Read("tblCompany", true)!;
        if (companies.Count > 0 && (!companies[0].ContainsKey("FedUID") || !companies[0].ContainsKey("Name")))
            throw new InvalidOperationException("tblCompany is missing FedUID or Name.");
        var date = SaveDatabase.RequireGameDate(connection);
        var workers = (Read("tblWorker") ?? []).Where(r => Number(r, "WorkerUID") > 0)
            .GroupBy(r => Number(r, "WorkerUID")!.Value)
            .ToDictionary(g => g.Key, g => Text(g.First(), "Name"));
        var bios = Read("tblCompanyBio");
        var powers = Read("tblCompanyPower");
        var products = Read("tblCompanyProduct");
        var contracts = Read("tblContract");
        var tags = Read("tblTagTeam");
        var titles = Read("tblTitleBelt");
        var events = Read("tblEvent");
        var shows = Read("tblTVShow");
        var pictureFolder = PicturePack.ReadConfiguredName(connection, save: true,
            sourceDatabaseName: Path.GetFileName(Path.TrimEndingDirectorySeparator(session.SourceDatabaseFolder)));
        static IEnumerable<Row> ForCompany(List<Row>? rows, int uid, string key = "FedUID") =>
            (rows ?? []).Where(r => Number(r, key) == uid);
        string WorkerName(int? uid) => uid is > 0 && workers.TryGetValue(uid.Value, out var name) ? name : "";

        var result = new List<CompanySelectionData>();
        foreach (var row in companies)
        {
            if (Number(row, "FedUID") is not int uid || uid <= 0) continue;
            var opened = Date(row, "CompanyOpens");
            var closed = Date(row, "CompanyClosed");
            if (Flag(row, "CompanyClosed") || (opened.HasValue && opened.Value.Date > date.Date)
                || (closed.HasValue && closed.Value.Date <= date.Date)) continue;
            var name = Text(row, "Name");
            if (string.IsNullOrWhiteSpace(name)) continue;
            var bio = ForCompany(bios, uid).FirstOrDefault();
            var power = ForCompany(powers, uid).FirstOrDefault();
            var product = ForCompany(products, uid).FirstOrDefault();
            var activeContracts = ForCompany(contracts, uid, "Employer")
                .Where(r => Number(r, "Employee") > 0 && (Date(r, "ContractBegins") is not DateTime begins || begins.Date <= date.Date))
                .ToArray();
            var rosterRows = activeContracts.GroupBy(r => Number(r, "Employee")!.Value)
                .Select(g => g.OrderByDescending(r => Number(r, "Push") ?? 0).First())
                .OrderByDescending(r => Number(r, "Push") ?? 0)
                .ThenBy(r => WorkerName(Number(r, "Employee")), StringComparer.CurrentCultureIgnoreCase)
                .ToArray();
            string ContractName(Row r)
            {
                var contractName = Text(r, "Name");
                return string.IsNullOrWhiteSpace(contractName) ? WorkerName(Number(r, "Employee")) : contractName;
            }
            var personnel = new List<CompanySelectionLine>();
            void AddPersonnel(int? workerUid, string role)
            {
                var worker = WorkerName(workerUid);
                if (!string.IsNullOrWhiteSpace(worker)) personnel.Add(new(worker, role));
            }
            AddPersonnel(Number(power, "Owner"), "Owner");
            AddPersonnel(Number(power, "HeadBooker"), "Booker");
            AddPersonnel(Number(row, "TheFace"), "Figurehead");
            foreach (var contract in rosterRows.Where(r => Number(r, "Push") == 6))
            {
                if (personnel.Count >= 8) break;
                var worker = ContractName(contract);
                if (worker.Length > 0 && !personnel.Any(p => p.Label == worker))
                    personnel.Add(new(worker, Lookup(DatabaseClassificationCatalog.Contract.PushOptions, Number(contract, "Push"))));
            }
            string Count(List<Row>? source, int count, string noun) => source is null ? "—" : $"{count:N0} {noun}";
            string biography = bio is null ? "" : bio.Where(kv => !kv.Key.Equals("FedUID", StringComparison.OrdinalIgnoreCase))
                .Select(kv => kv.Value).OfType<string>().FirstOrDefault() ?? "";
            var size = Number(row, "CompanySize");
            var rank = Number(row, "Ranking");
            var finance = Value(row, "Money");
            var tv = ForCompany(shows, uid).Where(r => !Flag(r, "Dormant"))
                .Select(r => new CompanySelectionShow(Text(r, "Name"),
                    string.Join("  •  ", new[] {
                        Lookup(DatabaseClassificationCatalog.CompanyRecords.TVShowType, Number(r, "ShowType")),
                        Lookup(DatabaseClassificationCatalog.CompanyRecords.DayOfWeekOptions, Number(r, "ShownOn")),
                        Lookup(DatabaseClassificationCatalog.CompanyRecords.TVLength, Number(r, "Length"))
                    }.Where(x => x != "—"))))
                .Where(s => s.Name.Length > 0).OrderBy(s => s.Name, StringComparer.CurrentCultureIgnoreCase).ToArray();
            result.Add(new CompanySelectionData
            {
                CompanyUid = uid, Name = name, Initials = Text(row, "Initals"), Biography = biography,
                OwnerWorkerUid = Number(power, "Owner"), HeadBookerWorkerUid = Number(power, "HeadBooker"),
                ContractedWorkerUids = activeContracts.Select(r => Number(r, "Employee")!.Value).Distinct().ToArray(),
                ExclusiveWorkerUids = activeContracts.Where(r => Flag(r, "Exclusive"))
                    .Select(r => Number(r, "Employee")!.Value).Distinct().ToArray(),
                Logo = FindLogo(Text(row, "Logo"), pictureFolder),
                Founded = opened?.ToString("dd MMM yyyy", CultureInfo.InvariantCulture) is string founding
                    ? founding + " - Present" : "—",
                SizeCode = size, Size = Lookup(DatabaseClassificationCatalog.CompanySize, size),
                Ranking = rank is > 0 ? $"Ranked {rank} in world" : "—",
                Finances = finance is IFormattable ? Convert.ToDecimal(finance, CultureInfo.InvariantCulture).ToString("$#,##0;-$#,##0;$0", CultureInfo.InvariantCulture) : "—",
                BasedIn = Lookup(DatabaseClassificationCatalog.CompanyGeneral.Location, Number(row, "Based_In")),
                Product = Lookup(DatabaseClassificationCatalog.CompanyRecords.ProductPresets, Number(product, "ProductPreset")),
                Prestige = Rating(row, "Prestige"), Momentum = Rating(row, "Momentum"),
                RosterCount = Count(contracts, rosterRows.Length, "workers"),
                TagTeams = Count(tags, ForCompany(tags, uid).Count(r => Number(r, "TeamType") is >= 1 and <= 3), "tag teams"),
                Championships = Count(titles, ForCompany(titles, uid).Count(r => Number(r, "Status") == 1), "titles"),
                ActiveEvents = Count(events, ForCompany(events, uid).Count(r => Number(r, "Status") == 1), "active events"),
                Personnel = personnel, Roster = rosterRows.Select(ContractName).Where(n => n.Length > 0).ToArray(),
                Shows = tv
            });
        }
        return result.OrderBy(c => c.Name, StringComparer.CurrentCultureIgnoreCase).ToArray();
    }

    // The company list already excludes companies that are not open on the save date.
    // Resolve identity by UID, never roster display names or company initials.
    internal static CompanySelectionData? FindAssignedCompany(int workerUid, IReadOnlyList<CompanySelectionData> companies)
    {
        if (workerUid <= 0) return null;
        int Priority(CompanySelectionData company)
        {
            if (company.OwnerWorkerUid == workerUid) return 4;
            if (company.HeadBookerWorkerUid == workerUid) return 3;
            if (company.ExclusiveWorkerUids.Contains(workerUid)) return 2;
            if (company.ContractedWorkerUids.Contains(workerUid)) return 1;
            return 0;
        }
        return companies.Select(c => (Company: c, Priority: Priority(c)))
            .Where(c => c.Priority > 0)
            .OrderByDescending(c => c.Priority)
            .ThenBy(c => c.Company.Name, StringComparer.CurrentCultureIgnoreCase)
            .ThenBy(c => c.Company.CompanyUid)
            .Select(c => c.Company).FirstOrDefault();
    }

    private static object? Value(Row? row, string key) => row is not null && row.TryGetValue(key, out var value) ? value : null;
    private static string Text(Row? row, string key) => Convert.ToString(Value(row, key), CultureInfo.InvariantCulture)?.Trim() ?? "";
    private static int? Number(Row? row, string key) => int.TryParse(Text(row, key), NumberStyles.Integer, CultureInfo.InvariantCulture, out var n) ? n : null;
    private static DateTime? Date(Row? row, string key) => Value(row, key) is DateTime d && d.Year > 1900 ? d : null;
    private static bool Flag(Row? row, string key) => Value(row, key) is true || Value(row, key) is not DateTime && Number(row, key) is 1 or -1;
    private static string Rating(Row row, string key) => Number(row, key) is int rating ? $"{rating}/100" : "—";
    private static string Lookup(IReadOnlyList<WorkerOption> options, int? code) =>
        code.HasValue ? options.FirstOrDefault(o => o.Code == code)?.Label ?? "—" : "—";

    internal static ImageSource? FindLogo(string name, string folder) =>
        // Old records sometimes contain a full path. Read only its filename from
        // the resolved pack, never the old absolute location or another pack.
        new PicturePack(folder).Load(Path.GetFileName(name), "Logos") ?? SkinAssets.NoLogo;
}
