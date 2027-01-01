using System.Data;
using System.Globalization;
using PWR.Gameplay.Creative;
using PWR.Gameplay.Momentum;
using PWR.ViewModels;

namespace PWR.Services;

/// <summary>Maps the existing save's records into an independent, read-only assessment snapshot.</summary>
internal static class CreativeSaveReader
{
    private static object? Value(DataRow? r, string name) =>
        r is not null && r.Table.Columns.Contains(name) && r[name] != DBNull.Value ? r[name] : null;
    private static int? Code(DataRow? r, string name) =>
        int.TryParse(Convert.ToString(Value(r, name), CultureInfo.InvariantCulture), NumberStyles.Integer,
            CultureInfo.InvariantCulture, out int n) ? n : null;
    private static decimal? Rating(DataRow? r, string name) =>
        decimal.TryParse(Convert.ToString(Value(r, name), CultureInfo.InvariantCulture), NumberStyles.Number,
            CultureInfo.InvariantCulture, out decimal n) && n is >= 0 and <= 100 ? n : null;
    private static string Text(DataRow? r, string name) =>
        Convert.ToString(Value(r, name), CultureInfo.InvariantCulture)?.Trim() ?? "";
    private static bool Flag(DataRow? r, string name) => Value(r, name) is bool b ? b : Code(r, name) is int i && i != 0;
    private static DateTime? Date(DataRow? r, string name) => Value(r, name) is DateTime d && d.Year >= 1900 ? d.Date : null;

    internal static decimal? AreaAverage(DataRow? row, string area)
    {
        var values = WorkerSpecializedLayouts.PopularityRegions.Where(r => r.Area == area)
            .Select(r => Rating(row, r.Column)).ToArray();
        return values.Length > 0 && values.All(v => v.HasValue) ? values.Average(v => v!.Value) : null;
    }

    internal static string HomeArea(int? location)
    {
        if (location is null) return "";
        try { return ContractSaveService.HomeArea(location.Value); }
        catch (System.IO.InvalidDataException)
        {
            // The older imports also contain explicit area codes in Based_In.
            // Canonical region IDs 9..80 always take precedence.
            return location switch { 1 => "United States", 2 => "Canada", 3 => "Mexico", 4 => "British Isles",
                5 => "Europe", 6 => "Japan", 7 => "India", 8 => "Oceania", 81 => "South America",
                82 => "Africa", 83 => "Continental Asia", _ => "" };
        }
    }

    internal static bool Willing(DataRow worker, string area)
    {
        string? field = area switch
        {
            "United States" => "USA", "Canada" => "Canada", "Mexico" => "Mexico", "British Isles" => "UK",
            "Europe" => "Europe", "Japan" => "Japan", "India" => "India", "Oceania" => "OZ",
            "South America" => "SouthAmerica", "Africa" => "Africa", "Continental Asia" => "ContinentalAsia", _ => null
        };
        return field is not null && Flag(worker, field);
    }

    internal static decimal? Momentum(DataRow contract)
    {
        // WorkerMomentumState.Classification uses LTM (the persisted company-specific headline score).
        if (Value(contract, "LongTermMomentum") is not null) return Rating(contract, "LongTermMomentum");
        // Verified original import rows omit all three later presentation codes and use a raw score.
        bool legacy = Value(contract, "RosterUsage") is null &&
                      Value(contract, "LastTurn") is null && Value(contract, "GimmickStatus") is null;
        if (legacy) return Rating(contract, "Momentum");
        int? code = Code(contract, "Momentum");
        // Pre-initialization ordinal is not itself a score; 0/Random is unknown.
        return code is >= 1 and <= 10
            ? WorkerMomentumRules.StartingScore((MomentumClass)(code.Value - 1)) : null;
    }

    internal static bool InBusiness(DataRow worker, DateTime date)
    {
        if (Flag(worker, "Deceased") || Flag(worker, "LeftTheBusiness") ||
            Date(worker, "Death") is DateTime death && death <= date.Date ||
            Date(worker, "Debut") is DateTime debut && debut > date.Date)
            return false;
        // Same status mapping used by the editor; retired workers can still perform promos.
        return Code(worker, "GameStatus") is null or 1;
    }
    private static bool InRing(DataRow worker) =>
        !Flag(worker, "Retired") && !Flag(worker, "NonWrestler") &&
        Code(worker, "InRingStatus") is null or 1 &&
        (Value(worker, "Active") is null || Flag(worker, "Active"));

    private static bool WrestlingRole(DataRow contract) =>
        (Flag(contract, "Wrestler") || Flag(contract, "PartTime")) && (Code(contract, "RosterUsage") ?? 0) is 0 or 1;
    private static bool PromoRole(DataRow contract, bool inRing) =>
        (inRing && WrestlingRole(contract)) ||
        (Flag(contract, "RoleManager") && (Code(contract, "RosterUsage") ?? 0) is 0 or 2 or 8) ||
        (Flag(contract, "Personality") && (Code(contract, "RosterUsage") ?? 0) is 0 or 3 or 8);
    internal static bool? Employment(DataRow contract, DateTime date) =>
        CreativeAssessmentRules.ActiveContract(Code(contract, "ContractType"), Date(contract, "ContractBegins"),
            Code(contract, "ExpiresIn"), date);

    internal static (CreativeContext Context, IReadOnlyList<CreativeCandidate> Workers) Read(
        int companyUid, DateTime date, Func<string, IReadOnlyList<DataRow>> rows)
    {
        var companies = rows("tblCompany");
        var company = companies.SingleOrDefault(r => Code(r, "FedUID") == companyUid);
        if (company is null) return (new("Company", false, null), []);
        string companyName = Text(company, "Name");
        string area = HomeArea(Code(company, "Based_In"));
        var product = rows("tblCompanyProduct").FirstOrDefault(r => Code(r, "FedUID") == companyUid);
        var powerRows = rows("tblCompanyPower");
        var power = powerRows.FirstOrDefault(r => Code(r, "FedUID") == companyUid);
        // Management and player identities are never assessment candidates, even if they
        // also have a wrestling/promo contract. Historical positions in closed companies
        // are not current appointments.
        var operatingCompanies = companies.Where(r =>
                Code(r, "FedUID") == companyUid ||
                (Date(r, "CompanyOpens") is not DateTime opens || opens <= date.Date) &&
                (Date(r, "CompanyClosed") is not DateTime closes || closes > date.Date))
            .Select(r => Code(r, "FedUID")).OfType<int>().ToHashSet();
        var excluded = powerRows.Where(r => Code(r, "FedUID") is int employer && operatingCompanies.Contains(employer))
            .SelectMany(r => new[] { Code(r, "Owner"), Code(r, "HeadBooker") })
            .Concat(rows("tblPlayerInfo").Select(r => Code(r, "WorkerUID")))
            .OfType<int>().Where(uid => uid > 0).ToHashSet();
        var companyPop = rows("tblCompanyPopularity").FirstOrDefault(r => Code(r, "FedUID") == companyUid);
        var allContracts = rows("tblContract").Where(r => Code(r, "Employee") is > 0)
            .GroupBy(r => Code(r, "Employee")!.Value).ToDictionary(g => g.Key, g => g.ToArray());
        var skillRows = rows("tblWorkerSkills").Where(r => Code(r, "WorkerUID") is > 0)
            .GroupBy(r => Code(r, "WorkerUID")!.Value).ToDictionary(g => g.Key, g => g.First());
        var popRows = rows("tblWorkerPopularity").Where(r => Code(r, "WorkerUID") is > 0)
            .GroupBy(r => Code(r, "WorkerUID")!.Value).ToDictionary(g => g.Key, g => g.First());
        var workers = rows("tblWorker").Where(r => Code(r, "WorkerUID") is > 0)
            .GroupBy(r => Code(r, "WorkerUID")!.Value).ToDictionary(g => g.Key, g => g.First());
        var activeEmployees = new HashSet<int>();
        var producerEmployees = new HashSet<int>();
        var candidates = new List<CreativeCandidate>();
        foreach (var (uid, worker) in workers)
        {
            if (!InBusiness(worker, date)) continue;
            var workerContracts = allContracts.GetValueOrDefault(uid) ?? [];
            var companyContracts = workerContracts.Where(r => Code(r, "Employer") == companyUid &&
                Employment(r, date) == true).OrderByDescending(r => Date(r, "ContractBegins"))
                .ThenBy(r => Code(r, "UID")).ToArray();
            var contract = companyContracts.FirstOrDefault();
            bool free = workerContracts.All(r => Employment(r, date) == false);
            if (contract is null && !free) continue;
            if (contract is not null)
            {
                activeEmployees.Add(uid);
                if (companyContracts.Any(r => Flag(r, "Producer") && (Code(r, "RosterUsage") ?? 0) is 0 or 7 or 8))
                    producerEmployees.Add(uid);
            }
            // Keep the employee available for staff attribution above, but never rank them.
            if (excluded.Contains(uid) || Flag(worker, "User")) continue;
            bool inRing = InRing(worker);
            bool wrestler = inRing && (contract is null
                ? Flag(worker, "Wrestler") || Flag(worker, "Part_Time")
                : WrestlingRole(contract));
            bool promo = contract is not null && PromoRole(contract, inRing);
            if (!wrestler && !promo) continue;
            string name = Text(contract, "Name");
            if (name.Length == 0) name = Text(worker, "Name");
            if (name.Length == 0) continue;
            string picture = Text(contract, "Picture");
            if (picture.Length == 0) picture = Text(worker, "Picture");
            skillRows.TryGetValue(uid, out var skillRow);
            popRows.TryGetValue(uid, out var popRow);
            var skills = new Dictionary<string, decimal>(StringComparer.Ordinal);
            foreach (var field in WorkerSpecializedLayouts.SkillColumns)
                if (Rating(skillRow, field) is decimal rating) skills[field] = rating;
            candidates.Add(new(uid, name, picture,
                CreativeAssessmentRules.Age(Date(worker, "Born"), date),
                Code(worker, "Gender") ?? 0, Code(worker, "Pronouns") ?? 0, wrestler, promo,
                free, Willing(worker, area), Code(contract, "Push"), Code(contract, "Alignment") ?? 0,
                AreaAverage(popRow, area), contract is null ? null : Momentum(contract), skills));
        }
        bool Staff(params string[] roles) => roles.Any(role => Code(power, role) is int uid && activeEmployees.Contains(uid));
        return (new(companyName.Length > 0 ? companyName : "Company", Flag(product, "FaceHeelDivide"),
            AreaAverage(companyPop, area),
            Staff("HeadBooker", "BookingTeam1", "BookingTeam2", "BookingTeam3", "BookingTeam4", "BookingTeam5"),
            producerEmployees.Count > 0 || Staff("SeniorProducer"), Staff("HeadMensTrainer", "HeadWomensTrainer")), candidates);
    }
}
