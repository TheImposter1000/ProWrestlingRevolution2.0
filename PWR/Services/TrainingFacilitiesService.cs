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

public sealed record TrainingFacilityAlumnus(
    int WorkerUid,
    string Name,
    DateTime? DebutDate)
{
    public string DisplayLine => DebutDate.HasValue
        ? $"{Name} ({DebutDate.Value.ToString("dd MMMM yyyy", CultureInfo.InvariantCulture)})"
        : Name;
}

public sealed record PerformanceCentreAttendee(
    int WorkerUid,
    string Name,
    string StatusNote)
{
    public string DisplayLine => string.IsNullOrWhiteSpace(StatusNote)
        ? Name
        : $"{Name} ({StatusNote})";
}

public sealed record TrainingFacilityItem(
    int Uid,
    string Name,
    string LogoFileName,
    ImageSource? Logo,
    string Profile,
    int FacilityType,
    int OwnerCompanyUid,
    string OwnerCompanyName,
    string OwnerCompanyInitials,
    int ManagingCompanyUid,
    string ManagingCompanyName,
    int LocationCode,
    string LocationName,
    int Training,
    int Facilities,
    int GraduatesCode,
    int AiGraduateHiringCode,
    int GraduationCode,
    int TryoutDurationDays,
    bool AllowGraduations,
    DateTime? SetToOpen,
    DateTime? SetToClose,
    int ClosureType,
    int MinGraduateWeight,
    int MaxGraduateWeight,
    IReadOnlyList<string> TaughtStyles,
    bool TeachesAllStyles,
    IReadOnlyList<TrainingFacilityAlumnus> Alumni,
    IReadOnlyList<PerformanceCentreAttendee> PerformanceCentreAttendees)
{
    public bool IsPerformanceCentre => FacilityType == 3;

    public string FacilityTypeLabel => FacilityType switch
    {
        1 => "wrestling school",
        2 => "dojo",
        3 => "performance centre",
        _ => "training facility"
    };

    public string FacilityTypeDisplayName => FacilityType switch
    {
        1 => "Wrestling School",
        2 => "Dojo",
        3 => "Performance Centre",
        _ => "Training Facility"
    };

    public string HeadlineText
    {
        get
        {
            if (!string.IsNullOrWhiteSpace(OwnerCompanyName))
            {
                string article = StartsWithVowelSound(OwnerCompanyName) ? "an" : "a";
                return $"{Name}, {article} {OwnerCompanyName} {FacilityTypeLabel}";
            }

            return $"{Name}, an independent {FacilityTypeLabel}";
        }
    }

    public string ActiveDateRangeText
    {
        get
        {
            string start = SetToOpen.HasValue
                ? SetToOpen.Value.ToString("dd MMMM yyyy", CultureInfo.InvariantCulture)
                : "Established";
            string end = SetToClose.HasValue
                ? SetToClose.Value.ToString("dd MMMM yyyy", CultureInfo.InvariantCulture)
                : "Present";
            return $"{start} - {end}";
        }
    }

    public string OwnershipText
    {
        get
        {
            if (!string.IsNullOrWhiteSpace(OwnerCompanyInitials))
                return $"Owned By {OwnerCompanyInitials}";
            if (!string.IsNullOrWhiteSpace(OwnerCompanyName))
                return $"Owned By {OwnerCompanyName}";
            return "Independent";
        }
    }

    private static bool StartsWithVowelSound(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return false;

        char first = char.ToUpperInvariant(text.Trim()[0]);
        return first is 'A' or 'E' or 'I' or 'O' or 'U';
    }
}

public static class TrainingFacilitiesService
{
    private static readonly (string Column, string DisplayName)[] StyleColumns =
    [
        ("Regular", "Regular Wrestler"),
        ("Entertainer", "Entertainer"),
        ("Comedy", "Comedy"),
        ("Powerhouse", "Powerhouse"),
        ("Impactful", "Impactful"),
        ("Striker", "Striker"),
        ("Brawler", "Brawler"),
        ("Hardcore", "Hardcore"),
        ("Psychopath", "Psychopath"),
        ("Luchador", "Luchador"),
        ("HighFlyer", "High Flyer"),
        ("Technician", "Technician"),
        ("TechnicianFlyer", "Technician Flyer"),
        ("TechnicianStriker", "Technician Striker"),
        ("Daredevil", "Daredevil"),
        ("MMACrossover", "MMA Crossover")
    ];

    public static IReadOnlyList<TrainingFacilityItem> LoadFacilities(string? databasePath, string? pictureFolder)
    {
        if (string.IsNullOrWhiteSpace(databasePath) || !File.Exists(databasePath))
            return [];

        try
        {
            using var conn = OpenConnection(databasePath);
            var tables = GetTableNames(conn);
            if (!tables.Contains("tblTrainingFacility"))
                return [];

            var companies = LoadCompanies(conn, tables);
            var alumniByFacility = LoadAlumniByFacility(conn, tables);
            var attendeesByFacility = LoadPerformanceCentreAttendees(conn, tables);

            var list = new List<TrainingFacilityItem>();
            using var cmd = new OleDbCommand("SELECT * FROM [tblTrainingFacility] ORDER BY [Name]", conn);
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
                int facilityType = ReadInt(reader, cols, "FacilityType", 1);
                int fedUid = ReadInt(reader, cols, "FedUID");
                int managingFedUid = ReadInt(reader, cols, "ManagingFedUID");
                int locationCode = ReadInt(reader, cols, "Location");
                int training = Math.Clamp(ReadInt(reader, cols, "Training"), 0, 100);
                int facilities = Math.Clamp(ReadInt(reader, cols, "Facilities"), 0, 100);
                int graduatesCode = ReadInt(reader, cols, "Graduates", 3);
                int aiHiringCode = ReadInt(reader, cols, "AIGraduateHiring", 1);
                int graduationCode = ReadInt(reader, cols, "Graduation");
                int tryoutDuration = ReadInt(reader, cols, "TryoutDuration", 1);
                bool allowGraduations = ReadBool(reader, cols, "AllowGraduations", true);
                DateTime? setToOpen = ReadDate(reader, cols, "SetToOpen");
                DateTime? setToClose = ReadDate(reader, cols, "SetToClose");
                int closureType = ReadInt(reader, cols, "ClosureType", 1);
                int minWeight = ReadInt(reader, cols, "MinGraduateWeight", 155);
                int maxWeight = ReadInt(reader, cols, "MaxGraduateWeight", 285);

                var taughtStyles = new List<string>();
                foreach (var (col, display) in StyleColumns)
                {
                    if (ReadBool(reader, cols, col))
                        taughtStyles.Add(display);
                }

                bool teachesAllStyles = taughtStyles.Count == StyleColumns.Length;

                companies.TryGetValue(fedUid, out var ownerInfo);
                companies.TryGetValue(managingFedUid, out var managingInfo);

                var alumni = alumniByFacility.TryGetValue(uid, out var foundAlumni)
                    ? foundAlumni
                    : [];

                var attendees = attendeesByFacility.TryGetValue(uid, out var foundAttendees)
                    ? foundAttendees
                    : [];

                var logo = LoadFacilityLogo(pictureFolder, logoFile);

                list.Add(new TrainingFacilityItem(
                    Uid: uid,
                    Name: name,
                    LogoFileName: logoFile,
                    Logo: logo,
                    Profile: profile,
                    FacilityType: facilityType,
                    OwnerCompanyUid: fedUid,
                    OwnerCompanyName: ownerInfo.Name ?? string.Empty,
                    OwnerCompanyInitials: ownerInfo.Initials ?? string.Empty,
                    ManagingCompanyUid: managingFedUid,
                    ManagingCompanyName: managingInfo.Name ?? string.Empty,
                    LocationCode: locationCode,
                    LocationName: ResolveLocationName(locationCode),
                    Training: training,
                    Facilities: facilities,
                    GraduatesCode: graduatesCode,
                    AiGraduateHiringCode: aiHiringCode,
                    GraduationCode: graduationCode,
                    TryoutDurationDays: tryoutDuration,
                    AllowGraduations: allowGraduations,
                    SetToOpen: setToOpen,
                    SetToClose: setToClose,
                    ClosureType: closureType,
                    MinGraduateWeight: minWeight,
                    MaxGraduateWeight: maxWeight,
                    TaughtStyles: taughtStyles,
                    TeachesAllStyles: teachesAllStyles,
                    Alumni: alumni,
                    PerformanceCentreAttendees: attendees));
            }

            return list.OrderBy(f => f.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
        }
        catch
        {
            return [];
        }
    }

    private static Dictionary<int, (string Name, string Initials)> LoadCompanies(
        OleDbConnection conn,
        HashSet<string> tables)
    {
        var map = new Dictionary<int, (string Name, string Initials)>();
        if (!tables.Contains("tblCompany"))
            return map;

        try
        {
            using var cmd = new OleDbCommand("SELECT * FROM [tblCompany]", conn);
            using var reader = cmd.ExecuteReader();
            if (reader is null)
                return map;

            var cols = GetColumnSet(reader);
            while (reader.Read())
            {
                int uid = ReadInt(reader, cols, "UID");
                if (uid <= 0)
                    continue;

                string name = ReadString(reader, cols, "Name");
                string initials = ReadString(reader, cols, "Initials");
                if (string.IsNullOrWhiteSpace(initials))
                    initials = ReadString(reader, cols, "Abbreviation");

                map[uid] = (name, initials);
            }
        }
        catch
        {
            // Ignore optional company lookup errors
        }

        return map;
    }

    private static Dictionary<int, List<TrainingFacilityAlumnus>> LoadAlumniByFacility(
        OleDbConnection conn,
        HashSet<string> tables)
    {
        var map = new Dictionary<int, List<TrainingFacilityAlumnus>>();

        // 1. Check dedicated graduate table if present in database
        string? graduateTable = tables.FirstOrDefault(t =>
            t.Equals("tblTrainingFacilityGraduate", StringComparison.OrdinalIgnoreCase) ||
            t.Equals("tblGraduate", StringComparison.OrdinalIgnoreCase));

        if (!string.IsNullOrWhiteSpace(graduateTable))
        {
            try
            {
                using var cmd = new OleDbCommand($"SELECT * FROM [{graduateTable}]", conn);
                using var reader = cmd.ExecuteReader();
                if (reader is not null)
                {
                    var cols = GetColumnSet(reader);
                    string? facilityCol = FindFirstColumn(cols, "TrainingFacilityUID", "FacilityUID", "DojoUID", "Dojo");
                    string? nameCol = FindFirstColumn(cols, "WorkerName", "Name");
                    string? dateCol = FindFirstColumn(cols, "GraduationDate", "Debut", "DebutDate");

                    if (facilityCol is not null && nameCol is not null)
                    {
                        while (reader.Read())
                        {
                            int facUid = ReadInt(reader, cols, facilityCol);
                            string workerName = ReadString(reader, cols, nameCol);
                            if (facUid <= 0 || string.IsNullOrWhiteSpace(workerName))
                                continue;

                            int workerUid = ReadInt(reader, cols, "WorkerUID");
                            DateTime? debut = dateCol is not null ? ReadDate(reader, cols, dateCol) : null;
                            if (!map.TryGetValue(facUid, out var bucket))
                            {
                                bucket = [];
                                map[facUid] = bucket;
                            }

                            bucket.Add(new TrainingFacilityAlumnus(workerUid, workerName, debut));
                        }
                    }
                }
            }
            catch
            {
                // Fall back to tblWorker check
            }
        }

        // 2. Defensively inspect tblWorker for a training facility link column
        if (map.Count == 0 && tables.Contains("tblWorker"))
        {
            try
            {
                using var cmd = new OleDbCommand("SELECT * FROM [tblWorker]", conn);
                using var reader = cmd.ExecuteReader();
                if (reader is not null)
                {
                    var cols = GetColumnSet(reader);
                    string? facilityCol = FindFirstColumn(cols, "TrainingFacilityUID", "TrainingFacility", "DojoUID", "Dojo", "TrainedAt");
                    if (facilityCol is not null)
                    {
                        string? debutCol = FindFirstColumn(cols, "Debut", "DebutDate");
                        while (reader.Read())
                        {
                            int facUid = ReadInt(reader, cols, facilityCol);
                            if (facUid <= 0)
                                continue;

                            int workerUid = ReadInt(reader, cols, "UID");
                            string workerName = ReadString(reader, cols, "Name");
                            if (string.IsNullOrWhiteSpace(workerName))
                                continue;

                            DateTime? debut = debutCol is not null ? ReadDate(reader, cols, debutCol) : null;
                            if (!map.TryGetValue(facUid, out var bucket))
                            {
                                bucket = [];
                                map[facUid] = bucket;
                            }

                            bucket.Add(new TrainingFacilityAlumnus(workerUid, workerName, debut));
                        }
                    }
                }
            }
            catch
            {
                // Gracefully return empty alumni list if column is absent
            }
        }

        return map;
    }

    private static Dictionary<int, List<PerformanceCentreAttendee>> LoadPerformanceCentreAttendees(
        OleDbConnection conn,
        HashSet<string> tables)
    {
        var map = new Dictionary<int, List<PerformanceCentreAttendee>>();
        if (!tables.Contains("tblContract"))
            return map;

        try
        {
            using var cmd = new OleDbCommand("SELECT * FROM [tblContract]", conn);
            using var reader = cmd.ExecuteReader();
            if (reader is null)
                return map;

            var cols = GetColumnSet(reader);
            string? pcCol = FindFirstColumn(cols, "PerformanceCentreUID", "PerformanceCenterUID", "TrainingFacilityUID", "AssignedFacilityUID");
            if (pcCol is null)
                return map;

            string? nameCol = FindFirstColumn(cols, "Name", "WorkerName");
            if (nameCol is null)
                return map;

            while (reader.Read())
            {
                int facUid = ReadInt(reader, cols, pcCol);
                if (facUid <= 0)
                    continue;

                int workerUid = ReadInt(reader, cols, "WorkerUID");
                string name = ReadString(reader, cols, nameCol);
                if (string.IsNullOrWhiteSpace(name))
                    continue;

                string note = ReadString(reader, cols, "DevelopmentPurpose");
                if (!map.TryGetValue(facUid, out var bucket))
                {
                    bucket = [];
                    map[facUid] = bucket;
                }

                bucket.Add(new PerformanceCentreAttendee(workerUid, name, note));
            }
        }
        catch
        {
            // Optional table/column; return empty cleanly
        }

        return map;
    }

    private static ImageSource? LoadFacilityLogo(string? pictureFolder, string logoFileName)
    {
        if (!string.IsNullOrWhiteSpace(pictureFolder) && !string.IsNullOrWhiteSpace(logoFileName))
        {
            string[] subFolders = ["Dojos", "Training", "TrainingFacilities", "Logos", "Companies", ""];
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
        string ext = Path.GetExtension(databasePath).ToLowerInvariant();
        string provider = ext == ".accdb"
            ? "Microsoft.ACE.OLEDB.12.0"
            : "Microsoft.ACE.OLEDB.12.0";

        var conn = new OleDbConnection($"Provider={provider};Data Source={databasePath};Persist Security Info=False;");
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

    public static string ResolveLocationName(int code) => code switch
    {
        1 => "New England",
        2 => "Tri State",
        3 => "Mid Atlantic",
        4 => "South East",
        5 => "Mid South",
        6 => "Great Lakes",
        7 => "Mid West",
        8 => "South West",
        9 => "North West",
        10 => "Hawaii",
        11 => "Puerto Rico",
        12 => "The Maritimes",
        13 => "Quebec",
        14 => "Ontario",
        15 => "Alberta",
        16 => "Saskatchewan",
        17 => "Manitoba",
        18 => "British Columbia",
        19 => "Norte",
        20 => "Occidente",
        21 => "Centro",
        22 => "Sur",
        23 => "Sureste",
        24 => "Noroccidente",
        25 => "South",
        26 => "Midlands",
        27 => "North",
        28 => "Scotland",
        29 => "Ireland",
        30 => "Hokkaido",
        31 => "Tohoku",
        32 => "Kanto",
        33 => "Chubu",
        34 => "Kinki",
        35 => "Chugoku",
        36 => "Shikoku",
        37 => "Kyushu",
        38 => "Central Europe",
        39 => "Western Europe",
        40 => "Southern Europe",
        41 => "Eastern Europe",
        42 => "Scandinavia",
        43 => "Iberia",
        44 => "New South Wales",
        45 => "Victoria",
        46 => "Queensland",
        47 => "Western Australia",
        48 => "South Australia",
        49 => "New Zealand",
        50 => "Northern India",
        51 => "Southern India",
        52 => "Western India",
        53 => "Eastern India",
        _ => "Unknown Region"
    };
}