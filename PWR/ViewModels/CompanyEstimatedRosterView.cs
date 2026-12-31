using System;
using System.Collections.Generic;
using System.Data.OleDb;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Windows.Input;
using PWR.Database;
using PWR.Editor;

namespace PWR.ViewModels;

public enum RosterCompanySize
{
    Local = 1,
    Territorial = 2,
    Regional = 3,
    National = 4,
    Continental = 5,
    International = 6,
    Global = 7
}

public sealed record EstimatedRosterRow(
    string Position,
    string MinimumText,
    string MaximumText,
    string CurrentText,
    string BalanceText,
    string BalanceBrushHex);

public sealed class CompanyEstimatedRosterViewModel : ViewModelBase
{
    private readonly string _databasePath;
    private readonly object _companyUid;
    private readonly Action _back;

    private string _companyName = "";
    private string _sizeLabel = "Local";
    private string _summaryIntro = "";
    private string _status = "";
    private IReadOnlyList<EstimatedRosterRow> _rows = [];

    public string CompanyName { get => _companyName; private set => Set(ref _companyName, value); }
    public string SizeLabel { get => _sizeLabel; private set => Set(ref _sizeLabel, value); }
    public string SummaryIntro { get => _summaryIntro; private set => Set(ref _summaryIntro, value); }
    public string Status { get => _status; private set => Set(ref _status, value); }
    public IReadOnlyList<EstimatedRosterRow> Rows { get => _rows; private set => Set(ref _rows, value); }

    public ICommand RefreshCommand { get; }
    public ICommand BackCommand { get; }

    public CompanyEstimatedRosterViewModel(string databasePath, object companyUid, Action back)
    {
        _databasePath = AccessDatabaseService.ValidateMdbPath(databasePath);
        _companyUid = companyUid;
        _back = back;

        RefreshCommand = new RelayCommand(Load);
        BackCommand = new RelayCommand(_back);

        Load();
    }

    private OleDbConnection Open()
    {
        var builder = new OleDbConnectionStringBuilder
        {
            Provider = "Microsoft.ACE.OLEDB.12.0",
            DataSource = _databasePath
        };
        builder["Mode"] = "Read";
        var connection = new OleDbConnection(builder.ConnectionString);
        connection.Open();
        return connection;
    }

    private void Load()
    {
        try
        {
            using var connection = Open();
            var companyId = Convert.ToInt32(_companyUid, CultureInfo.InvariantCulture);

            // 1. Company general info (Name, Based_In, LimitSize)
            var (companyName, basedInCode, limitSize) = CompanySizeEngine.ReadCompanyMeta(connection, companyId);
            CompanyName = companyName;

            // 2. Popularity ratings (Over1..Over72 -> Market/Region); defaults to Local unless tier criteria are met
            var ratings = ReadPopularityRatings(connection, companyId);
            var homeLocation = DatabaseClassificationCatalog.WorkerProfile.BasedIn.FirstOrDefault(o => o.Code == basedInCode)?.Label;
            var size = CompanySizeEngine.Calculate(homeLocation, ratings, limitSize);
            SizeLabel = size.ToString();

            // 3. Product settings (GenderSetting, Managers) — default to Men Only (1) & Managers enabled when unset
            int genderSetting = 1;
            bool managersEnabled = true;
            using (var cmd = connection.CreateCommand())
            {
                cmd.CommandText = "SELECT [GenderSetting], [Managers] FROM [tblCompanyProduct] WHERE [FedUID] = ?";
                cmd.Parameters.AddWithValue("@p1", companyId);
                using var r = cmd.ExecuteReader();
                if (r.Read())
                {
                    if (!r.IsDBNull(0))
                    {
                        var gs = ReadInt(r, 0);
                        if (gs is >= 1 and <= 12) genderSetting = gs;
                    }
                    if (!r.IsDBNull(1))
                        managersEnabled = ReadBool(r, 1);
                }
            }

            // 4. Owner name (tblCompanyPower.Owner -> tblWorker.Name)
            var ownerName = "None";
            using (var cmd = connection.CreateCommand())
            {
                cmd.CommandText = "SELECT [Owner] FROM [tblCompanyPower] WHERE [FedUID] = ?";
                cmd.Parameters.AddWithValue("@p1", companyId);
                var scalar = cmd.ExecuteScalar();
                if (scalar is not null && scalar != DBNull.Value)
                {
                    var ownerUid = Convert.ToInt32(scalar, CultureInfo.InvariantCulture);
                    if (ownerUid > 0)
                    {
                        using var wCmd = connection.CreateCommand();
                        wCmd.CommandText = "SELECT [Name] FROM [tblWorker] WHERE [WorkerUID] = ?";
                        wCmd.Parameters.AddWithValue("@p1", ownerUid);
                        var nameObj = wCmd.ExecuteScalar();
                        if (nameObj is not null && nameObj != DBNull.Value)
                        {
                            var found = Convert.ToString(nameObj, CultureInfo.InvariantCulture);
                            if (!string.IsNullOrWhiteSpace(found)) ownerName = found;
                        }
                    }
                }
            }

            // 5. Current contract counts (tblContract + tblWorker.Gender)
            var counts = CountActiveContracts(connection, companyId);

            // 6. Build table rows — always starts from Local (default) and scales up with matched company size tier
            Rows = BuildRosterRows(size, genderSetting, managersEnabled, counts);

            SummaryIntro =
                $"Based on this company's estimated size ({SizeLabel}), product, brands, and owner's preferences ({ownerName}), " +
                "the AI would use the following figures for its roster management (i.e. how many workers to hire for each position " +
                "and potentially when to start releasing people). Please note that these are only estimates and that certain events " +
                "(such as the company being in financial trouble) would cause the AI to use different strategies. These do not affect " +
                "human-controlled companies and are given as an aid for database makers.";

            Status = $"Calculated from {counts.TotalActiveContracts} active contract(s).";
        }
        catch (Exception ex)
        {
            Rows = [];
            SummaryIntro = "Unable to calculate Estimated Roster for this company.";
            Status = "Error: " + ex.Message;
        }
    }

    private static Dictionary<string, int> ReadPopularityRatings(OleDbConnection connection, int companyId)
    {
        var result = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        using var cmd = connection.CreateCommand();
        cmd.CommandText = "SELECT * FROM [tblCompanyPopularity] WHERE [FedUID] = ?";
        cmd.Parameters.AddWithValue("@p1", companyId);
        using var r = cmd.ExecuteReader();
        if (!r.Read()) return result;

        var schemaCols = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        for (var i = 0; i < r.FieldCount; i++)
            schemaCols[r.GetName(i)] = i;

        for (var i = 1; i <= 72; i++)
        {
            if (!schemaCols.TryGetValue($"Over{i}", out var ordinal)) continue;
            var val = r.IsDBNull(ordinal) ? 0 : Math.Clamp(Convert.ToInt32(r.GetValue(ordinal), CultureInfo.InvariantCulture), 0, 100);
            var regionLabel = DatabaseClassificationCatalog.WorkerProfile.BasedIn.FirstOrDefault(o => o.Code == 8 + i)?.Label;
            if (string.IsNullOrWhiteSpace(regionLabel)) continue;

            var resolved = CompanySizeEngine.Resolve(regionLabel);
            if (resolved is not null)
                result[$"{resolved.Value.MarketKey}/{resolved.Value.Region}"] = val;
        }

        return result;
    }

    private sealed record RosterCounts(
        int TotalActiveContracts,
        int MenWrestlers,
        int WomenWrestlers,
        int CombinedWrestlers,
        int Managers,
        int Personalities,
        int PlayByPlay,
        int ColourCommentators,
        int Referees,
        int RoadAgents);

    private static RosterCounts CountActiveContracts(OleDbConnection connection, int companyId)
    {
        var workerGender = new Dictionary<int, int>();
        using (var wCmd = connection.CreateCommand())
        {
            wCmd.CommandText = "SELECT DISTINCT w.[WorkerUID], w.[Gender] FROM [tblWorker] AS w " +
                "INNER JOIN [tblContract] AS c ON w.[WorkerUID] = c.[Employee] WHERE c.[Employer] = ?";
            wCmd.Parameters.Add("?",OleDbType.Integer).Value = companyId;
            using var wr = wCmd.ExecuteReader();
            while (wr.Read())
            {
                var uid = ReadInt(wr, 0);
                if (uid > 0) workerGender[uid] = ReadInt(wr, 1);
            }
        }

        var total = new HashSet<int>();
        var men = new HashSet<int>();
        var women = new HashSet<int>();
        var combined = new HashSet<int>();
        var managers = new HashSet<int>();
        var personalities = new HashSet<int>();
        var pbp = new HashSet<int>();
        var colour = new HashSet<int>();
        var refs = new HashSet<int>();
        var agents = new HashSet<int>();

        using var cmd = connection.CreateCommand();
        cmd.CommandText = "SELECT * FROM [tblContract] WHERE [Employer] = ?";
        cmd.Parameters.AddWithValue("@p1", companyId);
        using var r = cmd.ExecuteReader();

        var cols = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        for (var i = 0; i < r.FieldCount; i++)
            cols[r.GetName(i)] = i;

        bool GetBool(string name) => cols.TryGetValue(name, out var idx) && !r.IsDBNull(idx) && ReadBool(r, idx);
        int GetInt(string name) => cols.TryGetValue(name, out var idx) && !r.IsDBNull(idx) ? ReadInt(r, idx) : 0;

        while (r.Read())
        {
            if (GetBool("Developmental")) continue;
            var employeeUid = GetInt("Employee");
            if (!workerGender.TryGetValue(employeeUid,out var gender)) continue;
            total.Add(employeeUid);
            var competesIn = GetInt("CompetesIn");

            if (GetBool("Wrestler"))
            {
                combined.Add(employeeUid);
                if (competesIn == 2 || (competesIn != 1 && gender == 2))
                    women.Add(employeeUid);
                else
                    men.Add(employeeUid);
            }

            if (GetBool("RoleManager")) managers.Add(employeeUid);
            if (GetBool("Personality")) personalities.Add(employeeUid);
            if (GetBool("PlayByPlay")) pbp.Add(employeeUid);
            if (GetBool("ColourCommentator")) colour.Add(employeeUid);
            if (GetBool("Referee")) refs.Add(employeeUid);
            if (GetBool("Producer")) agents.Add(employeeUid);
        }

        return new RosterCounts(total.Count, men.Count, women.Count, combined.Count, managers.Count, personalities.Count, pbp.Count, colour.Count, refs.Count, agents.Count);
    }

    private static readonly (int Min, int Max)[] WrestlerTable =
        [(12, 18), (19, 24), (25, 34), (35, 48), (45, 60), (55, 75), (70, 100)];
    private static readonly (int Min, int Max)[] ManagerTable =
        [(0, 2), (1, 3), (2, 4), (3, 6), (4, 8), (5, 10), (6, 12)];
    private static readonly (int Min, int Max)[] PersonalityTable =
        [(0, 1), (0, 2), (1, 3), (1, 4), (2, 5), (2, 6), (3, 8)];
    private static readonly (int Min, int Max)[] PlayByPlayTable =
        [(0, 1), (1, 2), (1, 2), (2, 3), (2, 4), (3, 5), (4, 6)];
    private static readonly (int Min, int Max)[] ColourTable =
        [(0, 1), (1, 2), (1, 2), (2, 3), (2, 4), (3, 5), (4, 6)];
    private static readonly (int Min, int Max)[] RefereeTable =
        [(1, 2), (2, 3), (2, 4), (3, 5), (4, 6), (5, 8), (6, 10)];
    private static readonly (int Min, int Max)[] RoadAgentTable =
        [(1, 2), (1, 3), (2, 4), (3, 6), (4, 8), (5, 10), (6, 12)];

    private static (int MenPct, int WomenPct) GenderPercents(int genderSetting) => genderSetting switch
    {
        1 => (100, 0),
        2 => (100, 20),
        3 => (100, 33),
        4 => (100, 50),
        5 => (100, 75),
        6 => (0, 100),
        7 => (20, 100),
        8 => (33, 100),
        9 => (50, 100),
        10 => (75, 100),
        11 => (100, 100),
        _ => (100, 0)
    };

    private static IReadOnlyList<EstimatedRosterRow> BuildRosterRows(
        RosterCompanySize size, int genderSetting, bool managersEnabled, RosterCounts counts)
    {
        var idx = Math.Clamp((int)size - 1, 0, 6);
        var rows = new List<EstimatedRosterRow>();

        if (genderSetting == 12)
        {
            rows.Add(MakeRow("Integrated Division", WrestlerTable[idx], 100, counts.CombinedWrestlers));
        }
        else
        {
            var (menPct, womenPct) = GenderPercents(genderSetting);
            rows.Add(MakeRow("Men's Division", WrestlerTable[idx], menPct, counts.MenWrestlers));
            rows.Add(MakeRow("Women's Division", WrestlerTable[idx], womenPct, counts.WomenWrestlers));
        }

        rows.Add(MakeRow("Managers", ManagerTable[idx], managersEnabled ? 100 : 0, counts.Managers));
        rows.Add(MakeRow("Personalities", PersonalityTable[idx], 100, counts.Personalities));
        rows.Add(MakeRow("Play By Play", PlayByPlayTable[idx], 100, counts.PlayByPlay));
        rows.Add(MakeRow("Colour Commentators", ColourTable[idx], 100, counts.ColourCommentators));
        rows.Add(MakeRow("Referees", RefereeTable[idx], 100, counts.Referees));
        rows.Add(MakeRow("Road Agents", RoadAgentTable[idx], 100, counts.RoadAgents));

        return rows;
    }

    private static EstimatedRosterRow MakeRow(string position, (int Min, int Max) baseRange, int pct, int current)
    {
        if (pct == 0)
            return new EstimatedRosterRow(position, "-", "-", "-", "-", "#7B808E");

        var min = (baseRange.Min * pct + 50) / 100;
        var max = (baseRange.Max * pct + 50) / 100;

        string balanceText;
        string brushHex;
        if (current < min)
        {
            balanceText = (current - min).ToString(CultureInfo.InvariantCulture);
            brushHex = "#FF7A83";
        }
        else if (current > max)
        {
            balanceText = "+" + (current - max).ToString(CultureInfo.InvariantCulture);
            brushHex = "#F2C96B";
        }
        else
        {
            balanceText = "OK";
            brushHex = "#6CD984";
        }

        return new EstimatedRosterRow(
            position,
            min.ToString(CultureInfo.InvariantCulture),
            max.ToString(CultureInfo.InvariantCulture),
            current.ToString(CultureInfo.InvariantCulture),
            balanceText,
            brushHex);
    }

    private static int ReadInt(OleDbDataReader r, int i) =>
        r.IsDBNull(i) ? 0 : Convert.ToInt32(r.GetValue(i), CultureInfo.InvariantCulture);

    private static bool ReadBool(OleDbDataReader r, int i)
    {
        if (r.IsDBNull(i)) return false;
        var v = r.GetValue(i);
        return v is bool b ? b : Convert.ToInt32(v, CultureInfo.InvariantCulture) != 0;
    }
}

/// <summary>
/// Shared company size engine used by both Estimated Roster and Company Popularity
/// (View Size Criteria / Calculate Size).
/// </summary>
public static class CompanySizeEngine
{
    private sealed record Market(string Key, string Label, string Continent, int Required, Dictionary<string, string[]> Expansion);

    private static readonly Market[] Markets =
    [
        new("America", "United States", "North America", 7, new(StringComparer.OrdinalIgnoreCase)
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
            ["Hawaii"] = ["South West", "North West"]
        }),
        new("Canada", "Canada", "North America", 5, new(StringComparer.OrdinalIgnoreCase)
        {
            ["Alberta"] = ["Saskatchewan", "British Columbia"],
            ["British Columbia"] = ["Alberta"],
            ["Manitoba"] = ["Saskatchewan", "Ontario"],
            ["Ontario"] = ["Quebec", "Manitoba"],
            ["Quebec"] = ["The Maritimes", "Ontario"],
            ["Saskatchewan"] = ["Alberta", "Manitoba"],
            ["The Maritimes"] = ["Quebec"]
        }),
        new("Mexico", "Mexico", "North America", 4, new(StringComparer.OrdinalIgnoreCase)
        {
            ["Centro"] = ["Noreste", "Noroccidente", "Sureste", "Sur", "Occidente"],
            ["Noreste"] = ["Noroccidente", "Centro", "Occidente"],
            ["Noroccidente"] = ["Noreste", "Centro", "Occidente"],
            ["Occidente"] = ["Noreste", "Noroccidente", "Centro"],
            ["Sur"] = ["Sureste", "Centro"],
            ["Sureste"] = ["Sur", "Centro"]
        }),
        new("British Isles", "British Isles", "Europe", 4, new(StringComparer.OrdinalIgnoreCase)
        {
            ["Midlands"] = ["Northern England", "Southern England", "Wales"],
            ["Northern England"] = ["Midlands", "Wales"],
            ["Southern England"] = ["Midlands", "Wales"],
            ["Scotland"] = ["Northern England", "Ireland"],
            ["Ireland"] = ["Scotland"],
            ["Wales"] = ["Midlands", "Southern England", "Northern England"]
        }),
        new("Japan", "Japan", "Asia", 5, new(StringComparer.OrdinalIgnoreCase)
        {
            ["Chubu"] = ["Tohoku", "Kansai", "Kanto", "Chugoku"],
            ["Chugoku"] = ["Shikoku", "Kyushu", "Kansai", "Chubu"],
            ["Hokkaido"] = ["Tohoku"],
            ["Kansai"] = ["Chugoku", "Chubu", "Shikoku", "Kyushu"],
            ["Kanto"] = ["Tohoku", "Chubu"],
            ["Kyushu"] = ["Chugoku", "Shikoku"],
            ["Shikoku"] = ["Kyushu", "Chugoku", "Kansai"],
            ["Tohoku"] = ["Kanto", "Chubu", "Hokkaido"]
        }),
        new("Europe", "Europe", "Europe", 5, new(StringComparer.OrdinalIgnoreCase)
        {
            ["Central Europe"] = ["Western Europe", "Southern Europe"],
            ["Eastern Europe"] = ["Eastern-Central Europe"],
            ["Eastern-Central Europe"] = ["Eastern Europe"],
            ["Iberia"] = ["Western Europe", "Southern Mediterranean"],
            ["Northern Europe"] = ["Central Europe"],
            ["Southern Europe"] = ["Central Europe"],
            ["Southern Mediterranean"] = ["Western Europe", "Iberia"],
            ["Western Europe"] = ["Iberia", "Southern Mediterranean", "Central Europe", "Northern Europe"]
        }),
        new("Oceania", "Oceania", "Oceania", 5, new(StringComparer.OrdinalIgnoreCase)
        {
            ["New South Wales"] = ["Queensland", "Victoria"],
            ["Queensland"] = ["New South Wales", "Victoria"],
            ["South Australia"] = ["New South Wales", "Queensland", "Victoria"],
            ["Victoria"] = ["New South Wales", "Queensland"],
            ["Western Australia"] = ["South Australia"],
            ["Tasmania"] = ["Victoria"],
            ["New Zealand"] = ["New South Wales", "Victoria"]
        }),
        new("India", "India", "Asia", 3, new(StringComparer.OrdinalIgnoreCase)
        {
            ["Northern India"] = ["Eastern India", "Southern India", "Western India"],
            ["Eastern India"] = ["Northern India", "Southern India", "Western India"],
            ["Southern India"] = ["Northern India", "Eastern India", "Western India"],
            ["Western India"] = ["Northern India", "Eastern India", "Southern India"]
        }),
        new("South America", "South America", "South America", 3, new(StringComparer.OrdinalIgnoreCase)
        {
            ["Northern South America"] = ["Andean Region"],
            ["Andean Region"] = ["Northern South America"],
            ["Brazil"] = ["Southern Cone"],
            ["Southern Cone"] = ["Andean Region"],
            ["Other South America"] = ["Northern South America"]
        }),
        new("Africa", "Africa", "Africa", 3, new(StringComparer.OrdinalIgnoreCase)
        {
            ["North Africa"] = ["West Africa"],
            ["West Africa"] = ["Central Africa"],
            ["Central Africa"] = ["West Africa"],
            ["East Africa"] = ["Central Africa", "Southern Africa"],
            ["Southern Africa"] = ["East Africa"]
        }),
        new("Asia", "Continental Asia", "Asia", 3, new(StringComparer.OrdinalIgnoreCase)
        {
            ["China"] = ["Korea"],
            ["Korea"] = ["China"],
            ["Southeast Asia"] = ["China"],
            ["Central Asia"] = ["Western Asia"],
            ["Western Asia"] = ["Central Asia"]
        })
    ];

    public static (string Name, int BasedInCode, int LimitSize) ReadCompanyMeta(OleDbConnection connection, int companyId)
    {
        using var cmd = connection.CreateCommand();
        cmd.CommandText = "SELECT [Name], [Based_In], [LimitSize] FROM [tblCompany] WHERE [FedUID] = ?";
        cmd.Parameters.AddWithValue("@p1", companyId);
        using var r = cmd.ExecuteReader();
        if (!r.Read()) return ("Company", 0, 0);
        var name = r.IsDBNull(0) ? "Company" : Convert.ToString(r.GetValue(0), CultureInfo.InvariantCulture) ?? "Company";
        var basedIn = r.IsDBNull(1) ? 0 : Convert.ToInt32(r.GetValue(1), CultureInfo.InvariantCulture);
        var limit = r.IsDBNull(2) ? 0 : Convert.ToInt32(r.GetValue(2), CultureInfo.InvariantCulture);
        return (name, basedIn, limit);
    }

    public sealed record MarketInfo(
        string MarketKey,
        string MarketLabel,
        string Continent,
        string Region,
        int Required,
        int TotalRegions,
        bool HasOtherDomesticMarket,
        string[] ExpansionRegions);

    public static MarketInfo? GetMarketInfo(string? location)
    {
        var resolved = Resolve(location);
        if (resolved is null) return null;
        var m = Markets.First(x => x.Key == resolved.Value.MarketKey);
        var hasOtherDomestic = Markets.Any(x => x.Continent == m.Continent && x.Key != m.Key);
        return new MarketInfo(
            m.Key,
            m.Label,
            m.Continent,
            resolved.Value.Region,
            m.Required,
            m.Expansion.Count,
            hasOtherDomestic,
            m.Expansion[resolved.Value.Region]);
    }

    public static (string MarketKey, string Region)? Resolve(string? location)
    {
        if (string.IsNullOrWhiteSpace(location)) return null;
        var trimmed = location.Trim();
        foreach (var market in Markets)
        {
            foreach (var region in market.Expansion.Keys)
            {
                if (trimmed.Equals(region, StringComparison.OrdinalIgnoreCase) ||
                    trimmed.Equals($"{market.Key}/{region}", StringComparison.OrdinalIgnoreCase))
                    return (market.Key, region);
            }
        }
        return null;
    }

    public static RosterCompanySize Calculate(string? location, IReadOnlyDictionary<string, int>? ratings, int maximumSizeCode = 0)
    {
        var resolved = Resolve(location);
        if (resolved is null || ratings is null)
            return RosterCompanySize.Local;

        var homeMarket = Markets.First(m => m.Key == resolved.Value.MarketKey);
        var homeRegion = resolved.Value.Region;

        int Rating(Market m, string r) =>
            ratings.TryGetValue($"{m.Key}/{r}", out var v) ? Math.Clamp(v, 0, 100) : 0;

        bool Expansion(int threshold) =>
            homeMarket.Expansion[homeRegion].Any(adj => Rating(homeMarket, adj) >= threshold);

        bool Coverage(int threshold) =>
            homeMarket.Expansion.Keys.Count(r => Rating(homeMarket, r) >= threshold) >= homeMarket.Required;

        bool CompleteMarket(Market m, int threshold) =>
            m.Expansion.Keys.All(r => Rating(m, r) >= threshold);

        var size = RosterCompanySize.Local;

        if (Rating(homeMarket, homeRegion) >= 20)
            size = RosterCompanySize.Territorial;

        if (size == RosterCompanySize.Territorial && Rating(homeMarket, homeRegion) >= 40 && Expansion(20))
            size = RosterCompanySize.Regional;

        if (size == RosterCompanySize.Regional && Rating(homeMarket, homeRegion) >= 60 && Coverage(40) && Expansion(40))
            size = RosterCompanySize.National;

        if (size == RosterCompanySize.National)
        {
            var otherDomestic = Markets.Where(m => m.Continent == homeMarket.Continent && m.Key != homeMarket.Key).ToArray();
            var qualifiesContinental = otherDomestic.Length > 0
                ? Rating(homeMarket, homeRegion) >= 75 && Coverage(75) && Expansion(75) && otherDomestic.Any(m => CompleteMarket(m, 50))
                : CompleteMarket(homeMarket, 75);

            if (qualifiesContinental)
                size = RosterCompanySize.Continental;
        }

        if (size == RosterCompanySize.Continental &&
            Markets.Any(m => m.Continent != homeMarket.Continent && CompleteMarket(m, 65)))
            size = RosterCompanySize.International;

        if (size == RosterCompanySize.International && CompleteMarket(homeMarket, 80))
        {
            var continentsAt80 = Markets
                .Where(m => CompleteMarket(m, 80))
                .Select(m => m.Continent)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Count();
            if (continentsAt80 >= 4)
                size = RosterCompanySize.Global;
        }

        if (maximumSizeCode is >= 1 and <= 7)
            size = (RosterCompanySize)Math.Min((int)size, maximumSizeCode);

        return size;
    }

    public static string BuildCriteriaText(string? location, int maximumSizeCode = 0)
    {
        var sb = new StringBuilder();
        var resolved = Resolve(location);
        if (resolved is not null)
        {
            var m = Markets.First(x => x.Key == resolved.Value.MarketKey);
            var adj = string.Join(", ", m.Expansion[resolved.Value.Region]);
            sb.AppendLine($"Home Region: {resolved.Value.Region} ({m.Label} / {m.Continent})");
            sb.AppendLine($"Expansion Regions: {adj}");
            sb.AppendLine($"Home Market Coverage Required: {m.Required} of {m.Expansion.Count} regions (60% rounded up)");
            if (maximumSizeCode is >= 1 and <= 7)
                sb.AppendLine($"Company Size Cap (LimitSize): {(RosterCompanySize)maximumSizeCode}");
            sb.AppendLine();
        }
        else
        {
            sb.AppendLine("Home Region: Not set (defaults to Local until Based In is assigned).");
            sb.AppendLine();
        }

        sb.AppendLine("TIER REQUIREMENTS (Strictly Progressive):");
        sb.AppendLine("1. Local — Default (0+ popularity).");
        sb.AppendLine("2. Territorial — Home region >= 20.");
        sb.AppendLine("3. Regional — Home region >= 40 AND at least 1 expansion region >= 20.");
        sb.AppendLine("4. National — Home region >= 60, 60% of home market >= 40, AND 1 expansion region >= 40.");
        sb.AppendLine("5. Continental — Home >= 75, 60% home market >= 75, 1 expansion >= 75, AND 1 other domestic market completely >= 50 (or entire home market >= 75 if sole market on continent).");
        sb.AppendLine("6. International — Continental + at least 1 complete overseas market >= 65.");
        sb.AppendLine("7. Global — International + complete home market >= 80 + complete markets >= 80 across at least 4 continents.");
        return sb.ToString().TrimEnd();
    }
}