using System;
using System.Collections.Generic;
using System.Data;
using System.Data.OleDb;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace PWR.Services;

public sealed record AllianceMemberRecord(
    int MembershipUid,
    int AllianceUid,
    int CompanyUid,
    string CompanyName,
    bool IsPermanent,
    bool IsCurrent,
    DateTime? JoinedDate,
    DateTime? DepartedDate)
{
    public string DisplayLine
    {
        get
        {
            if (!IsCurrent && DepartedDate.HasValue)
                return $"{CompanyName} (Left {DepartedDate.Value.ToString("dd MMMM yyyy", CultureInfo.InvariantCulture)})";

            return CompanyName;
        }
    }
}

public sealed record AllianceTitleRecord(
    int TitleUid,
    string Name,
    string HolderName);

public sealed record AllianceItem(
    int Uid,
    string Name,
    string LogoFileName,
    ImageSource? Logo,
    string Profile,
    bool Active,
    DateTime? Founded,
    DateTime? Closed,
    int MaxMembers,
    bool TypePublic,
    bool TypeConsortium,
    bool TypeBordered,
    bool TypeTerritorial,
    bool TypeProtective,
    bool TypeTrading,
    IReadOnlyList<string> EligibleBases,
    IReadOnlyList<string> EligibleSizes,
    IReadOnlyList<string> EligibleProducts,
    IReadOnlyList<string> EligibleGenders,
    IReadOnlyList<AllianceMemberRecord> Members,
    IReadOnlyList<AllianceTitleRecord> Titles)
{
    public string HeadlineText => Active
        ? $"{Name}, an active alliance"
        : $"{Name}, a closed alliance";

    public string ActiveDateRangeText
    {
        get
        {
            string start = Founded.HasValue
                ? Founded.Value.ToString("dd MMMM yyyy", CultureInfo.InvariantCulture)
                : "Established";
            string end = Closed.HasValue
                ? Closed.Value.ToString("dd MMMM yyyy", CultureInfo.InvariantCulture)
                : (Active ? "Present" : "Closed");
            return $"{start} - {end}";
        }
    }

    public IReadOnlyList<AllianceMemberRecord> CurrentMembers =>
        Members
            .Where(m => m.IsCurrent)
            .OrderBy(m => m.CompanyName, StringComparer.CurrentCultureIgnoreCase)
            .ToList();

    public IReadOnlyList<AllianceMemberRecord> FormerMembers =>
        Members
            .Where(m => !m.IsCurrent)
            .OrderByDescending(m => m.DepartedDate ?? DateTime.MinValue)
            .ThenBy(m => m.CompanyName, StringComparer.CurrentCultureIgnoreCase)
            .ToList();

    public string MemberCountText
    {
        get
        {
            int count = CurrentMembers.Count;
            return MaxMembers > 0
                ? $"{count} / {MaxMembers} Members"
                : $"{count} {(count == 1 ? "Member" : "Members")}";
        }
    }

    public IReadOnlyList<string> RulesLines
    {
        get
        {
            var rules = new List<string>();
            if (TypePublic)
                rules.Add("Are affected by other member's fortunes");
            if (TypeConsortium)
                rules.Add("Share their monthly profits equally");
            if (TypeBordered)
                rules.Add("Can only run shows in their home region");
            if (TypeTerritorial)
                rules.Add("Cannot run shows in other member's home regions");
            if (TypeProtective)
                rules.Add("Are protected from having their talent poached by other members");
            if (TypeTrading)
            {
                rules.Add("Can use Alliance Loans to borrow workers");
                rules.Add("Can propose Talent Trades with other members");
            }
            if (rules.Count == 0)
                rules.Add("Have no special alliance restrictions or sharing rules");
            return rules;
        }
    }
}

public static class AlliancesService
{
    private static readonly (string Column, string Label)[] BaseColumns =
    [
        ("EligibleUnitedStates", "United States Companies"),
        ("EligibleCanada", "Canadian Companies"),
        ("EligibleMexico", "Mexican Companies"),
        ("EligibleBritishIsles", "British Isles Companies"),
        ("EligibleEurope", "European Companies"),
        ("EligibleJapan", "Japanese Companies"),
        ("EligibleIndia", "Indian Companies"),
        ("EligibleOceania", "Oceanian Companies"),
        ("EligibleSouthAmerica", "South American Companies"),
        ("EligibleAfrica", "African Companies"),
        ("EligibleContinentalAsia", "Continental Asian Companies")
    ];

    private static readonly (string Column, string Label)[] SizeColumns =
    [
        ("EligibleLocal", "Insignificant Companies"),
        ("EligibleTerritorial", "Tiny Companies"),
        ("EligibleRegional", "Small Companies"),
        ("EligibleNational", "Medium Companies"),
        ("EligibleContinental", "Big Companies"),
        ("EligibleInternational", "Large Companies"),
        ("EligibleGlobal", "Titanic Companies")
    ];

    private static readonly (string Column, string Label)[] ProductColumns =
    [
        ("EligibleTraditional", "Traditional Companies"),
        ("EligibleMainstream", "Mainstream Companies"),
        ("EligibleComedy", "Comedy Companies"),
        ("EligibleCult", "Cult Companies"),
        ("EligibleRisque", "Risqué Companies"),
        ("EligibleModern", "Modern Companies"),
        ("EligibleRealism", "Workrate-Centric Companies"),
        ("EligibleHyperRealism", "MMA-Influenced Companies"),
        ("EligibleHardcore", "Hardcore Companies"),
        ("EligibleLuchaLibre", "Lucha Libre Companies"),
        ("EligiblePure", "Pure Wrestling Companies"),
        ("EligibleDaredevil", "Daredevil Companies")
    ];

    private static readonly (string Column, string Label)[] GenderColumns =
    [
        ("EligibleMenOnly", "Men's Wrestling"),
        ("EligibleWomenOnly", "Women's Wrestling"),
        ("EligibleIntegratedDivision", "Intergender Wrestling")
    ];

    public static IReadOnlyList<AllianceItem> LoadAlliances(string? databasePath, string? pictureFolder)
    {
        if (string.IsNullOrWhiteSpace(databasePath) || !File.Exists(databasePath))
            return [];

        try
        {
            using var conn = OpenConnection(databasePath);
            var tables = GetTableNames(conn);
            if (!tables.Contains("tblAlliance"))
                return [];

            var companies = LoadCompanies(conn, tables);
            var membersByAlliance = LoadMemberships(conn, tables, companies);
            var titlesByAlliance = LoadAllianceTitles(conn, tables);

            var list = new List<AllianceItem>();
            using var cmd = new OleDbCommand("SELECT * FROM [tblAlliance] ORDER BY [Name]", conn);
            using var reader = cmd.ExecuteReader();
            if (reader is null)
                return [];

            var cols = GetColumnSet(reader);

            while (reader.Read())
            {
                int uid = ReadInt(reader, cols, "UID");
                string name = ReadString(reader, cols, "Name");
                if (string.IsNullOrWhiteSpace(name))
                    continue;

                string logoFile = ReadString(reader, cols, "Logo");
                string profile = ReadString(reader, cols, "Profile");
                bool active = ReadBool(reader, cols, "Active", true);
                DateTime? founded = ReadDate(reader, cols, "Founded");
                DateTime? closed = ReadDate(reader, cols, "Closed");
                int maxMembers = ReadInt(reader, cols, "MaxMembers");

                bool typePublic = ReadBool(reader, cols, "TypePublic");
                bool typeConsortium = ReadBool(reader, cols, "TypeConsortium");
                bool typeBordered = ReadBool(reader, cols, "TypeBordered");
                bool typeTerritorial = ReadBool(reader, cols, "TypeTerritorial");
                bool typeProtective = ReadBool(reader, cols, "TypeProtective");
                bool typeTrading = ReadBool(reader, cols, "TypeTrading");

                var eligibleBases = ReadFlagLabels(reader, cols, BaseColumns);
                var eligibleSizes = ReadFlagLabels(reader, cols, SizeColumns);
                var eligibleProducts = ReadFlagLabels(reader, cols, ProductColumns);
                var eligibleGenders = ReadFlagLabels(reader, cols, GenderColumns);

                var members = membersByAlliance.TryGetValue(uid, out var foundMembers)
                    ? foundMembers
                    : [];

                var titles = titlesByAlliance.TryGetValue(uid, out var foundTitles)
                    ? foundTitles
                    : [];

                list.Add(new AllianceItem(
                    Uid: uid,
                    Name: name,
                    LogoFileName: logoFile,
                    Logo: LoadAllianceLogo(pictureFolder, logoFile),
                    Profile: profile,
                    Active: active,
                    Founded: founded,
                    Closed: closed,
                    MaxMembers: maxMembers,
                    TypePublic: typePublic,
                    TypeConsortium: typeConsortium,
                    TypeBordered: typeBordered,
                    TypeTerritorial: typeTerritorial,
                    TypeProtective: typeProtective,
                    TypeTrading: typeTrading,
                    EligibleBases: eligibleBases,
                    EligibleSizes: eligibleSizes,
                    EligibleProducts: eligibleProducts,
                    EligibleGenders: eligibleGenders,
                    Members: members,
                    Titles: titles));
            }

            return list.OrderBy(a => a.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
        }
        catch
        {
            return [];
        }
    }

    public static bool TryJoinAlliance(string? databasePath, int allianceUid, int companyUid, string allianceName, out string message)
    {
        if (string.IsNullOrWhiteSpace(databasePath) || !File.Exists(databasePath))
        {
            message = "No active save database was found.";
            return false;
        }

        if (companyUid <= 0)
        {
            message = "You must be controlling a company to apply for alliance membership.";
            return false;
        }

        try
        {
            using var conn = OpenConnection(databasePath);
            var tables = GetTableNames(conn);
            if (!tables.Contains("tblAllianceMembership"))
            {
                message = "Alliance membership table is not available in this database.";
                return false;
            }

            string companyName = ResolveCompanyName(conn, tables, companyUid);

            using (var checkCmd = new OleDbCommand(
                "SELECT [UID] FROM [tblAllianceMembership] WHERE [AllianceUID] = ? AND [FedUID] = ? AND [CurrentMember] = True",
                conn))
            {
                checkCmd.Parameters.AddWithValue("@p1", allianceUid);
                checkCmd.Parameters.AddWithValue("@p2", companyUid);
                object? existing = checkCmd.ExecuteScalar();
                if (existing is not null && existing != DBNull.Value)
                {
                    message = $"{companyName} is already a current member of {allianceName}.";
                    return false;
                }
            }

            int nextUid = 1;
            using (var maxCmd = new OleDbCommand("SELECT MAX([UID]) FROM [tblAllianceMembership]", conn))
            {
                object? maxObj = maxCmd.ExecuteScalar();
                if (maxObj is not null && maxObj != DBNull.Value &&
                    double.TryParse(Convert.ToString(maxObj, CultureInfo.InvariantCulture), NumberStyles.Any, CultureInfo.InvariantCulture, out double maxVal))
                {
                    nextUid = (int)Math.Round(maxVal) + 1;
                }
            }

            string recordName = $"{companyName} - {allianceName}";
            using (var insertCmd = new OleDbCommand(
                "INSERT INTO [tblAllianceMembership] ([UID], [RecordName], [AllianceUID], [FedUID], [PermanentMember], [CurrentMember], [Joined], [Departed]) " +
                "VALUES (?, ?, ?, ?, ?, ?, ?, ?)", conn))
            {
                insertCmd.Parameters.AddWithValue("@p1", nextUid);
                insertCmd.Parameters.AddWithValue("@p2", recordName);
                insertCmd.Parameters.AddWithValue("@p3", allianceUid);
                insertCmd.Parameters.AddWithValue("@p4", companyUid);
                insertCmd.Parameters.AddWithValue("@p5", false);
                insertCmd.Parameters.AddWithValue("@p6", true);
                insertCmd.Parameters.AddWithValue("@p7", DateTime.Today);
                insertCmd.Parameters.AddWithValue("@p8", DBNull.Value);
                insertCmd.ExecuteNonQuery();
            }

            message = $"{companyName} has joined {allianceName}.";
            return true;
        }
        catch (Exception ex)
        {
            message = $"Could not process membership application: {ex.Message}";
            return false;
        }
    }

    private static List<string> ReadFlagLabels(
        IDataRecord reader,
        HashSet<string> cols,
        (string Column, string Label)[] pairs)
    {
        var results = new List<string>();
        foreach (var (col, label) in pairs)
        {
            if (ReadBool(reader, cols, col))
                results.Add(label);
        }

        return results;
    }

    private static Dictionary<int, string> LoadCompanies(OleDbConnection conn, HashSet<string> tables)
    {
        var map = new Dictionary<int, string>();
        if (!tables.Contains("tblCompany"))
            return map;

        try
        {
            using var cmd = new OleDbCommand("SELECT * FROM [tblCompany]", conn);
            using var reader = cmd.ExecuteReader();
            if (reader is null)
                return map;

            var cols = GetColumnSet(reader);
            string? idCol = FindFirstColumn(cols, "FedUID", "UID");
            if (idCol is null)
                return map;

            while (reader.Read())
            {
                int uid = ReadInt(reader, cols, idCol);
                string name = ReadString(reader, cols, "Name");
                if (uid > 0 && !string.IsNullOrWhiteSpace(name))
                    map[uid] = name;
            }
        }
        catch
        {
            // Ignore optional lookup errors
        }

        return map;
    }

    private static string ResolveCompanyName(OleDbConnection conn, HashSet<string> tables, int companyUid)
    {
        var companies = LoadCompanies(conn, tables);
        return companies.TryGetValue(companyUid, out var name) ? name : "Your company";
    }

    private static Dictionary<int, List<AllianceMemberRecord>> LoadMemberships(
        OleDbConnection conn,
        HashSet<string> tables,
        Dictionary<int, string> companies)
    {
        var map = new Dictionary<int, List<AllianceMemberRecord>>();
        if (!tables.Contains("tblAllianceMembership"))
            return map;

        try
        {
            using var cmd = new OleDbCommand("SELECT * FROM [tblAllianceMembership]", conn);
            using var reader = cmd.ExecuteReader();
            if (reader is null)
                return map;

            var cols = GetColumnSet(reader);
            while (reader.Read())
            {
                int uid = ReadInt(reader, cols, "UID");
                int allianceUid = ReadInt(reader, cols, "AllianceUID");
                int fedUid = ReadInt(reader, cols, "FedUID");
                if (allianceUid <= 0)
                    continue;

                string recordName = ReadString(reader, cols, "RecordName");
                string companyName = companies.TryGetValue(fedUid, out var found)
                    ? found
                    : (!string.IsNullOrWhiteSpace(recordName) ? recordName : $"Company #{fedUid}");

                bool permanent = ReadBool(reader, cols, "PermanentMember");
                bool current = ReadBool(reader, cols, "CurrentMember", true);
                DateTime? joined = ReadDate(reader, cols, "Joined");
                DateTime? departed = ReadDate(reader, cols, "Departed");

                if (!map.TryGetValue(allianceUid, out var bucket))
                {
                    bucket = [];
                    map[allianceUid] = bucket;
                }

                bucket.Add(new AllianceMemberRecord(
                    MembershipUid: uid,
                    AllianceUid: allianceUid,
                    CompanyUid: fedUid,
                    CompanyName: companyName,
                    IsPermanent: permanent,
                    IsCurrent: current,
                    JoinedDate: joined,
                    DepartedDate: departed));
            }
        }
        catch
        {
            // Gracefully return empty memberships if read fails
        }

        return map;
    }

    private static Dictionary<int, List<AllianceTitleRecord>> LoadAllianceTitles(
        OleDbConnection conn,
        HashSet<string> tables)
    {
        var map = new Dictionary<int, List<AllianceTitleRecord>>();
        string? titleTable = tables.FirstOrDefault(t =>
            t.Equals("tblBelt", StringComparison.OrdinalIgnoreCase) ||
            t.Equals("tblTitle", StringComparison.OrdinalIgnoreCase) ||
            t.Equals("tblTitleBelt", StringComparison.OrdinalIgnoreCase));

        if (string.IsNullOrWhiteSpace(titleTable))
            return map;

        try
        {
            using var cmd = new OleDbCommand($"SELECT * FROM [{titleTable}]", conn);
            using var reader = cmd.ExecuteReader();
            if (reader is null)
                return map;

            var cols = GetColumnSet(reader);
            string? allianceCol = FindFirstColumn(cols, "AllianceUID", "Alliance");
            if (allianceCol is null)
                return map;

            string? nameCol = FindFirstColumn(cols, "Name", "TitleName", "BeltName");
            if (nameCol is null)
                return map;

            string? holderCol = FindFirstColumn(cols, "HolderName", "Champion", "Holder1Name");

            while (reader.Read())
            {
                int allianceUid = ReadInt(reader, cols, allianceCol);
                if (allianceUid <= 0)
                    continue;

                int uid = ReadInt(reader, cols, "UID");
                string name = ReadString(reader, cols, nameCol);
                if (string.IsNullOrWhiteSpace(name))
                    continue;

                string holder = holderCol is not null ? ReadString(reader, cols, holderCol) : string.Empty;
                if (!map.TryGetValue(allianceUid, out var bucket))
                {
                    bucket = [];
                    map[allianceUid] = bucket;
                }

                bucket.Add(new AllianceTitleRecord(uid, name, holder));
            }
        }
        catch
        {
            // Optional alliance title lookup
        }

        return map;
    }

    private static ImageSource? LoadAllianceLogo(string? pictureFolder, string logoFileName)
    {
        if (!string.IsNullOrWhiteSpace(pictureFolder) && !string.IsNullOrWhiteSpace(logoFileName))
        {
            string[] subFolders = ["Alliances", "Logos", "Companies", ""];
            foreach (string sub in subFolders)
            {
                string candidate = string.IsNullOrEmpty(sub)
                    ? Path.Combine(pictureFolder, logoFileName)
                    : Path.Combine(pictureFolder, sub, logoFileName);

                if (File.Exists(candidate))
                    return LoadBitmapFrozen(candidate);

                if (!Path.HasExtension(logoFileName))
                {
                    foreach (string ext in new[] { ".png", ".jpg", ".jpeg", ".gif" })
                    {
                        string withExt = candidate + ext;
                        if (File.Exists(withExt))
                            return LoadBitmapFrozen(withExt);
                    }
                }
            }
        }

        return SkinAssets.NoLogo ?? SkinAssets.NoBackdrop;
    }

    private static ImageSource? LoadBitmapFrozen(string path)
    {
        try
        {
            var bmp = new BitmapImage();
            bmp.BeginInit();
            bmp.CacheOption = BitmapCacheOption.OnLoad;
            bmp.UriSource = new Uri(path, UriKind.Absolute);
            bmp.EndInit();
            bmp.Freeze();
            return bmp;
        }
        catch
        {
            return SkinAssets.NoLogo ?? SkinAssets.NoBackdrop;
        }
    }

    private static OleDbConnection OpenConnection(string databasePath)
    {
        var conn = new OleDbConnection($"Provider=Microsoft.ACE.OLEDB.12.0;Data Source={databasePath};Persist Security Info=False;");
        conn.Open();
        return conn;
    }

    private static HashSet<string> GetTableNames(OleDbConnection conn)
    {
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        using var schema = conn.GetOleDbSchemaTable(OleDbSchemaGuid.Tables, [null, null, null, "TABLE"]);
        if (schema is null)
            return names;

        foreach (DataRow row in schema.Rows)
        {
            string? name = row["TABLE_NAME"]?.ToString();
            if (!string.IsNullOrWhiteSpace(name))
                names.Add(name);
        }

        return names;
    }

    private static HashSet<string> GetColumnSet(IDataRecord reader)
    {
        var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < reader.FieldCount; i++)
            set.Add(reader.GetName(i));
        return set;
    }

    private static string? FindFirstColumn(HashSet<string> cols, params string[] candidates)
    {
        foreach (string c in candidates)
        {
            if (cols.Contains(c))
                return c;
        }

        return null;
    }

    private static string ReadString(IDataRecord r, HashSet<string> cols, string col)
    {
        if (!cols.Contains(col))
            return string.Empty;
        object? val = r[col];
        return val is null or DBNull ? string.Empty : Convert.ToString(val, CultureInfo.InvariantCulture)?.Trim() ?? string.Empty;
    }

    private static int ReadInt(IDataRecord r, HashSet<string> cols, string col, int fallback = 0)
    {
        if (!cols.Contains(col))
            return fallback;
        object? val = r[col];
        if (val is null or DBNull)
            return fallback;

        if (double.TryParse(Convert.ToString(val, CultureInfo.InvariantCulture), NumberStyles.Any, CultureInfo.InvariantCulture, out double d))
            return (int)Math.Round(d, MidpointRounding.AwayFromZero);

        return fallback;
    }

    private static bool ReadBool(IDataRecord r, HashSet<string> cols, string col, bool fallback = false)
    {
        if (!cols.Contains(col))
            return fallback;
        object? val = r[col];
        if (val is null or DBNull)
            return fallback;
        if (val is bool b)
            return b;

        string s = Convert.ToString(val, CultureInfo.InvariantCulture)?.Trim() ?? string.Empty;
        if (bool.TryParse(s, out bool parsed))
            return parsed;
        if (double.TryParse(s, NumberStyles.Any, CultureInfo.InvariantCulture, out double d))
            return Math.Abs(d) > 0.0001;

        return fallback;
    }

    private static DateTime? ReadDate(IDataRecord r, HashSet<string> cols, string col)
    {
        if (!cols.Contains(col))
            return null;
        object? val = r[col];
        if (val is null or DBNull)
            return null;
        if (val is DateTime dt)
            return dt.Year > 1900 ? dt : null;

        string s = Convert.ToString(val, CultureInfo.InvariantCulture)?.Trim() ?? string.Empty;
        if (DateTime.TryParse(s, CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime parsed) && parsed.Year > 1900)
            return parsed;

        return null;
    }
}