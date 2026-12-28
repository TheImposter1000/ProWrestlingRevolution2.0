using System;
using System.Collections.Generic;
using System.Data;
using System.Data.OleDb;
using System.Globalization;
using System.Linq;

namespace PWR.Database;

public enum DataCheckSeverity
{
    Error,
    Warning
}

public sealed record DataCheckIssue(
    DataCheckSeverity Severity,
    string Category,
    string Record,
    string Message)
{
    public string SeverityLabel => Severity == DataCheckSeverity.Error ? "ERROR" : "WARNING";
}

public sealed record DataCheckReport(
    IReadOnlyList<DataCheckIssue> Issues,
    int ErrorCount,
    int WarningCount,
    string Summary);

/// <summary>
/// Read-only TEW-style integrity and playability validator for an editable PWR MDB.
/// Checks required database details, broken foreign keys, duplicate records,
/// contract/role inconsistencies, and basic game-area readiness.
/// </summary>
public static class DataCheckService
{
    public static DataCheckReport Run(string databasePath)
    {
        var validated = AccessDatabaseService.ValidateMdbPath(databasePath);
        var issues = new List<DataCheckIssue>();

        var builder = new OleDbConnectionStringBuilder
        {
            Provider = "Microsoft.ACE.OLEDB.12.0",
            DataSource = validated
        };
        builder["Mode"] = "Read";

        using var conn = new OleDbConnection(builder.ConnectionString);
        conn.Open();

        var schema = InspectTables(conn);

        CheckDatabaseDetails(conn, schema, issues);

        var workerIds = LoadIdSet(conn, schema, "tblWorker", "WorkerUID");
        var companyIds = LoadIdSet(conn, schema, "tblCompany", "FedUID");
        var allianceIds = LoadIdSet(conn, schema, "tblAlliance", "UID");
        var brandIds = LoadIdSet(conn, schema, "tblCompanyBrand", "UID");
        var tvShowIds = LoadIdSet(conn, schema, "tblTVShow", "UID");

        CheckWorkers(conn, schema, issues);
        CheckCompanies(conn, schema, issues);
        CheckContracts(conn, schema, workerIds, companyIds, brandIds, issues);
        CheckTagTeams(conn, schema, workerIds, companyIds, issues);
        CheckStables(conn, schema, workerIds, companyIds, issues);
        CheckTitleBelts(conn, schema, companyIds, brandIds, issues);
        CheckEventsAndTvShows(conn, schema, companyIds, brandIds, tvShowIds, issues);
        CheckAlliances(conn, schema, allianceIds, companyIds, issues);
        CheckBroadcastingAgreements(conn, schema, companyIds, tvShowIds, issues);

        var ordered = issues
            .OrderBy(i => i.Severity == DataCheckSeverity.Error ? 0 : 1)
            .ThenBy(i => i.Category, StringComparer.OrdinalIgnoreCase)
            .ThenBy(i => i.Record, StringComparer.OrdinalIgnoreCase)
            .ToArray();

        var errors = ordered.Count(i => i.Severity == DataCheckSeverity.Error);
        var warnings = ordered.Count(i => i.Severity == DataCheckSeverity.Warning);

        var summary = errors == 0 && warnings == 0
            ? "No issues found. Database passed all Data Check validations."
            : $"{errors} error(s), {warnings} warning(s) found.";

        return new DataCheckReport(ordered, errors, warnings, summary);
    }

    private static Dictionary<string, HashSet<string>> InspectTables(OleDbConnection conn)
    {
        var result = new Dictionary<string, HashSet<string>>(StringComparer.OrdinalIgnoreCase);
        using var schema = conn.GetSchema("Tables");
        foreach (DataRow row in schema.Rows)
        {
            var type = Convert.ToString(row["TABLE_TYPE"]) ?? "";
            if (!type.Equals("TABLE", StringComparison.OrdinalIgnoreCase)) continue;
            var name = Convert.ToString(row["TABLE_NAME"]) ?? "";
            if (string.IsNullOrWhiteSpace(name)) continue;

            using var cmd = conn.CreateCommand();
            cmd.CommandText = "SELECT * FROM " + Quote(name) + " WHERE 1=0";
            using var reader = cmd.ExecuteReader(CommandBehavior.SchemaOnly);
            var cols = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (var i = 0; i < reader.FieldCount; i++)
                cols.Add(reader.GetName(i));
            result[name] = cols;
        }
        return result;
    }

    private static void CheckDatabaseDetails(
        OleDbConnection conn,
        Dictionary<string, HashSet<string>> schema,
        List<DataCheckIssue> issues)
    {
        var infoTable = new[] { "tblDatabaseInfo", "tblInfo", "tblDatabaseDetails" }
            .FirstOrDefault(schema.ContainsKey);

        if (infoTable is null)
        {
            issues.Add(new(DataCheckSeverity.Error, "Database Details", "(Missing Table)",
                "No Database Details table (tblInfo / tblDatabaseInfo) was found."));
            return;
        }

        var cols = schema[infoTable];
        var checkCols = new[] { "DatabaseTitle", "GameStartMonth", "GameStartYear", "PPVRatingUnit", "TVRatingUnit" }
            .Where(cols.Contains)
            .ToArray();

        if (checkCols.Length > 0)
        {
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "SELECT " + string.Join(", ", checkCols.Select(Quote)) + " FROM " + Quote(infoTable);
            using var r = cmd.ExecuteReader();
            if (!r.Read())
            {
                issues.Add(new(DataCheckSeverity.Error, "Database Details", infoTable,
                    "No Database Details row exists. Open Database Details and click Save."));
            }
            else
            {
                var row = ReadRowMap(r, checkCols);
                var title = AsString(row.GetValueOrDefault("DatabaseTitle"));
                if (string.IsNullOrWhiteSpace(title))
                    issues.Add(new(DataCheckSeverity.Error, "Database Details", infoTable,
                        "Database Title is blank."));

                if (row.TryGetValue("GameStartMonth", out var monthObj))
                {
                    var month = AsInt(monthObj);
                    if (month is < 1 or > 12)
                        issues.Add(new(DataCheckSeverity.Error, "Database Details", infoTable,
                            $"Game Start Month ({month}) must be between 1 and 12."));
                }

                if (row.TryGetValue("GameStartYear", out var yearObj))
                {
                    var year = AsInt(yearObj);
                    if (year is < 1900 or > 2100)
                        issues.Add(new(DataCheckSeverity.Warning, "Database Details", infoTable,
                            $"Game Start Year ({year}) is outside the standard 1900–2100 range."));
                }

                if (row.TryGetValue("PPVRatingUnit", out var ppvObj) && AsInt(ppvObj) < 1)
                    issues.Add(new(DataCheckSeverity.Error, "Database Details", infoTable,
                        "PPV Rating Unit must be at least 1."));

                if (row.TryGetValue("TVRatingUnit", out var tvObj) && AsInt(tvObj) < 1)
                    issues.Add(new(DataCheckSeverity.Error, "Database Details", infoTable,
                        "TV Rating Unit must be at least 1."));

                if (r.Read())
                    issues.Add(new(DataCheckSeverity.Error, "Database Details", infoTable,
                        $"Expected exactly 1 row in {infoTable}, but multiple rows were found."));
            }
        }

        if (schema.TryGetValue("tblGameAreaStatus", out var areaCols) && areaCols.Contains("AreaUID"))
        {
            var areaRows = 0;
            var activeAreas = 0;
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "SELECT [AreaUID]" + (areaCols.Contains("ActiveArea") ? ", [ActiveArea]" : "") +
                              " FROM [tblGameAreaStatus]";
            using var r = cmd.ExecuteReader();
            while (r.Read())
            {
                areaRows++;
                if (areaCols.Contains("ActiveArea") && !r.IsDBNull(1) && AsBool(r.GetValue(1)))
                    activeAreas++;
            }

            if (areaRows == 0)
                issues.Add(new(DataCheckSeverity.Warning, "Game Areas", "tblGameAreaStatus",
                    "tblGameAreaStatus is empty. Open Database Details and click Save to sync all 11 areas."));
            else if (areaCols.Contains("ActiveArea") && activeAreas == 0)
                issues.Add(new(DataCheckSeverity.Error, "Game Areas", "tblGameAreaStatus",
                    "No active game areas are enabled."));
        }
    }

    private static void CheckWorkers(
        OleDbConnection conn,
        Dictionary<string, HashSet<string>> schema,
        List<DataCheckIssue> issues)
    {
        if (!schema.TryGetValue("tblWorker", out var cols) || !cols.Contains("WorkerUID"))
            return;

        var selectCols = new[] { "WorkerUID", "Name", "Short Name", "Active", "Deceased", "Born", "Debut", "Death",
                                 "Wrestler", "Manager", "Personality", "PlayByPlay", "Color", "Referee", "Producer", "NonWrestler" }
            .Where(cols.Contains).ToArray();

        var seenIds = new HashSet<int>();
        var nameCounts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        var total = 0;

        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT " + string.Join(", ", selectCols.Select(Quote)) + " FROM [tblWorker]";
        using var r = cmd.ExecuteReader();
        while (r.Read())
        {
            total++;
            var row = ReadRowMap(r, selectCols);
            var id = AsInt(row.GetValueOrDefault("WorkerUID"));
            var name = AsString(row.GetValueOrDefault("Name"));
            var label = string.IsNullOrWhiteSpace(name) ? $"WorkerUID {id}" : $"{name} (#{id})";

            if (!seenIds.Add(id))
                issues.Add(new(DataCheckSeverity.Error, "Workers", label, $"Duplicate WorkerUID {id}."));

            if (string.IsNullOrWhiteSpace(name))
                issues.Add(new(DataCheckSeverity.Error, "Workers", label, "Worker Name is blank."));
            else
                nameCounts[name.Trim()] = nameCounts.GetValueOrDefault(name.Trim()) + 1;

            var born = AsDate(row.GetValueOrDefault("Born"));
            var debut = AsDate(row.GetValueOrDefault("Debut"));
            var death = AsDate(row.GetValueOrDefault("Death"));
            var active = AsBool(row.GetValueOrDefault("Active"));
            var deceased = AsBool(row.GetValueOrDefault("Deceased"));

            if (born.HasValue && debut.HasValue && debut.Value < born.Value)
                issues.Add(new(DataCheckSeverity.Error, "Workers", label, "Debut date is earlier than Birth date."));

            if (born.HasValue && death.HasValue && death.Value < born.Value)
                issues.Add(new(DataCheckSeverity.Error, "Workers", label, "Death date is earlier than Birth date."));

            if (active && deceased)
                issues.Add(new(DataCheckSeverity.Warning, "Workers", label, "Worker is marked both Active and Deceased."));

            var roleCols = new[] { "Wrestler", "Manager", "Personality", "PlayByPlay", "Color", "Referee", "Producer", "NonWrestler" }
                .Where(row.ContainsKey).ToArray();
            if (roleCols.Length > 0 && active && !roleCols.Any(c => AsBool(row[c])))
                issues.Add(new(DataCheckSeverity.Warning, "Workers", label, "Active worker has no role selected."));
        }

        if (total == 0)
            issues.Add(new(DataCheckSeverity.Warning, "Workers", "tblWorker", "No workers found in database."));

        foreach (var (name, count) in nameCounts.Where(kv => kv.Value > 1))
            issues.Add(new(DataCheckSeverity.Warning, "Workers", name, $"Duplicate worker name appears {count} times."));
    }

    private static void CheckCompanies(
        OleDbConnection conn,
        Dictionary<string, HashSet<string>> schema,
        List<DataCheckIssue> issues)
    {
        if (!schema.TryGetValue("tblCompany", out var cols) || !cols.Contains("FedUID"))
            return;

        var selectCols = new[] { "FedUID", "Name", "Initals", "CompanyOpens", "CompanyClosed", "Money" }
            .Where(cols.Contains).ToArray();

        var seenIds = new HashSet<int>();
        var nameCounts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        var total = 0;

        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT " + string.Join(", ", selectCols.Select(Quote)) + " FROM [tblCompany]";
        using var r = cmd.ExecuteReader();
        while (r.Read())
        {
            total++;
            var row = ReadRowMap(r, selectCols);
            var id = AsInt(row.GetValueOrDefault("FedUID"));
            var name = AsString(row.GetValueOrDefault("Name"));
            var label = string.IsNullOrWhiteSpace(name) ? $"FedUID {id}" : $"{name} (#{id})";

            if (!seenIds.Add(id))
                issues.Add(new(DataCheckSeverity.Error, "Companies", label, $"Duplicate FedUID {id}."));

            if (string.IsNullOrWhiteSpace(name))
                issues.Add(new(DataCheckSeverity.Error, "Companies", label, "Company Name is blank."));
            else
                nameCounts[name.Trim()] = nameCounts.GetValueOrDefault(name.Trim()) + 1;

            if (row.ContainsKey("Initals") && string.IsNullOrWhiteSpace(AsString(row["Initals"])))
                issues.Add(new(DataCheckSeverity.Warning, "Companies", label, "Company Initials are blank."));

            var opens = AsDate(row.GetValueOrDefault("CompanyOpens"));
            var closed = AsDate(row.GetValueOrDefault("CompanyClosed"));
            if (opens.HasValue && closed.HasValue && closed.Value < opens.Value)
                issues.Add(new(DataCheckSeverity.Error, "Companies", label, "Company Closed date is earlier than Opens date."));
        }

        if (total == 0)
            issues.Add(new(DataCheckSeverity.Warning, "Companies", "tblCompany", "No companies found in database."));

        foreach (var (name, count) in nameCounts.Where(kv => kv.Value > 1))
            issues.Add(new(DataCheckSeverity.Warning, "Companies", name, $"Duplicate company name appears {count} times."));
    }

    private static void CheckContracts(
        OleDbConnection conn,
        Dictionary<string, HashSet<string>> schema,
        HashSet<int> workerIds,
        HashSet<int> companyIds,
        HashSet<int> brandIds,
        List<DataCheckIssue> issues)
    {
        if (!schema.TryGetValue("tblContract", out var cols) || !cols.Contains("UID"))
            return;

        var selectCols = new[] { "UID", "Name", "Employee", "Employer", "Brand" }
            .Where(cols.Contains).ToArray();

        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT " + string.Join(", ", selectCols.Select(Quote)) + " FROM [tblContract]";
        using var r = cmd.ExecuteReader();
        while (r.Read())
        {
            var row = ReadRowMap(r, selectCols);
            var id = AsInt(row.GetValueOrDefault("UID"));
            var name = AsString(row.GetValueOrDefault("Name"));
            var label = string.IsNullOrWhiteSpace(name) ? $"Contract #{id}" : $"{name} (#{id})";

            var emp = AsInt(row.GetValueOrDefault("Employee"));
            var comp = AsInt(row.GetValueOrDefault("Employer"));
            var brand = AsInt(row.GetValueOrDefault("Brand"));

            if (emp <= 0 || !workerIds.Contains(emp))
                issues.Add(new(DataCheckSeverity.Error, "Contracts", label, $"References missing worker (Employee={emp})."));
            if (comp <= 0 || !companyIds.Contains(comp))
                issues.Add(new(DataCheckSeverity.Error, "Contracts", label, $"References missing company (Employer={comp})."));
            if (brand > 0 && brandIds.Count > 0 && !brandIds.Contains(brand))
                issues.Add(new(DataCheckSeverity.Warning, "Contracts", label, $"References missing brand (Brand={brand})."));
        }
    }

    private static void CheckTagTeams(
        OleDbConnection conn,
        Dictionary<string, HashSet<string>> schema,
        HashSet<int> workerIds,
        HashSet<int> companyIds,
        List<DataCheckIssue> issues)
    {
        if (!schema.TryGetValue("tblTagTeam", out var cols) || !cols.Contains("UID"))
            return;

        var selectCols = new[] { "UID", "TeamName", "Partner1", "Partner2", "FedUID" }
            .Where(cols.Contains).ToArray();

        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT " + string.Join(", ", selectCols.Select(Quote)) + " FROM [tblTagTeam]";
        using var r = cmd.ExecuteReader();
        while (r.Read())
        {
            var row = ReadRowMap(r, selectCols);
            var id = AsInt(row.GetValueOrDefault("UID"));
            var name = AsString(row.GetValueOrDefault("TeamName"));
            var label = string.IsNullOrWhiteSpace(name) ? $"Tag Team #{id}" : $"{name} (#{id})";

            if (string.IsNullOrWhiteSpace(name))
                issues.Add(new(DataCheckSeverity.Error, "Tag Teams", label, "Tag team name is blank."));

            var p1 = AsInt(row.GetValueOrDefault("Partner1"));
            var p2 = AsInt(row.GetValueOrDefault("Partner2"));
            var fed = AsInt(row.GetValueOrDefault("FedUID"));

            if (p1 <= 0 || !workerIds.Contains(p1))
                issues.Add(new(DataCheckSeverity.Error, "Tag Teams", label, $"Partner 1 references missing worker ({p1})."));
            if (p2 <= 0 || !workerIds.Contains(p2))
                issues.Add(new(DataCheckSeverity.Error, "Tag Teams", label, $"Partner 2 references missing worker ({p2})."));
            if (p1 > 0 && p1 == p2)
                issues.Add(new(DataCheckSeverity.Error, "Tag Teams", label, "Partner 1 and Partner 2 are the same worker."));
            if (fed > 0 && !companyIds.Contains(fed))
                issues.Add(new(DataCheckSeverity.Error, "Tag Teams", label, $"References missing company (FedUID={fed})."));
        }
    }

    private static void CheckStables(
        OleDbConnection conn,
        Dictionary<string, HashSet<string>> schema,
        HashSet<int> workerIds,
        HashSet<int> companyIds,
        List<DataCheckIssue> issues)
    {
        if (!schema.TryGetValue("tblStable", out var cols) || !cols.Contains("UID"))
            return;

        var memberCols = Enumerable.Range(1, 30).Select(i => "Member" + i).Where(cols.Contains).ToArray();
        var selectCols = new[] { "UID", "Name", "FedUID" }.Where(cols.Contains).Concat(memberCols).ToArray();

        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT " + string.Join(", ", selectCols.Select(Quote)) + " FROM [tblStable]";
        using var r = cmd.ExecuteReader();
        while (r.Read())
        {
            var row = ReadRowMap(r, selectCols);
            var id = AsInt(row.GetValueOrDefault("UID"));
            var name = AsString(row.GetValueOrDefault("Name"));
            var label = string.IsNullOrWhiteSpace(name) ? $"Stable #{id}" : $"{name} (#{id})";

            if (string.IsNullOrWhiteSpace(name))
                issues.Add(new(DataCheckSeverity.Error, "Stables", label, "Stable name is blank."));

            var fed = AsInt(row.GetValueOrDefault("FedUID"));
            if (fed > 0 && !companyIds.Contains(fed))
                issues.Add(new(DataCheckSeverity.Error, "Stables", label, $"References missing company (FedUID={fed})."));

            var members = new HashSet<int>();
            foreach (var mCol in memberCols)
            {
                var wid = AsInt(row.GetValueOrDefault(mCol));
                if (wid <= 0) continue;
                if (!workerIds.Contains(wid))
                    issues.Add(new(DataCheckSeverity.Error, "Stables", label, $"{mCol} references missing worker ({wid})."));
                else if (!members.Add(wid))
                    issues.Add(new(DataCheckSeverity.Warning, "Stables", label, $"Worker #{wid} is listed more than once."));
            }
        }
    }

    private static void CheckTitleBelts(
        OleDbConnection conn,
        Dictionary<string, HashSet<string>> schema,
        HashSet<int> companyIds,
        HashSet<int> brandIds,
        List<DataCheckIssue> issues)
    {
        if (!schema.TryGetValue("tblTitleBelt", out var cols) || !cols.Contains("UID"))
            return;

        var selectCols = new[] { "UID", "TitleName", "FedUID", "Brand" }.Where(cols.Contains).ToArray();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT " + string.Join(", ", selectCols.Select(Quote)) + " FROM [tblTitleBelt]";
        using var r = cmd.ExecuteReader();
        while (r.Read())
        {
            var row = ReadRowMap(r, selectCols);
            var id = AsInt(row.GetValueOrDefault("UID"));
            var name = AsString(row.GetValueOrDefault("TitleName"));
            var label = string.IsNullOrWhiteSpace(name) ? $"Title #{id}" : $"{name} (#{id})";

            if (string.IsNullOrWhiteSpace(name))
                issues.Add(new(DataCheckSeverity.Error, "Titles", label, "Title name is blank."));

            var fed = AsInt(row.GetValueOrDefault("FedUID"));
            if (fed <= 0 || !companyIds.Contains(fed))
                issues.Add(new(DataCheckSeverity.Error, "Titles", label, $"References missing company (FedUID={fed})."));

            var brand = AsInt(row.GetValueOrDefault("Brand"));
            if (brand > 0 && brandIds.Count > 0 && !brandIds.Contains(brand))
                issues.Add(new(DataCheckSeverity.Warning, "Titles", label, $"References missing brand (Brand={brand})."));
        }
    }

    private static void CheckEventsAndTvShows(
        OleDbConnection conn,
        Dictionary<string, HashSet<string>> schema,
        HashSet<int> companyIds,
        HashSet<int> brandIds,
        HashSet<int> tvShowIds,
        List<DataCheckIssue> issues)
    {
        if (schema.TryGetValue("tblEvent", out var eCols) && eCols.Contains("UID"))
        {
            var selectCols = new[] { "UID", "Name", "FedUID", "Brand", "AssociatedTVShow" }.Where(eCols.Contains).ToArray();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "SELECT " + string.Join(", ", selectCols.Select(Quote)) + " FROM [tblEvent]";
            using var r = cmd.ExecuteReader();
            while (r.Read())
            {
                var row = ReadRowMap(r, selectCols);
                var id = AsInt(row.GetValueOrDefault("UID"));
                var name = AsString(row.GetValueOrDefault("Name"));
                var label = string.IsNullOrWhiteSpace(name) ? $"Event #{id}" : $"{name} (#{id})";

                if (string.IsNullOrWhiteSpace(name))
                    issues.Add(new(DataCheckSeverity.Error, "Events", label, "Event name is blank."));

                var fed = AsInt(row.GetValueOrDefault("FedUID"));
                if (fed <= 0 || !companyIds.Contains(fed))
                    issues.Add(new(DataCheckSeverity.Error, "Events", label, $"References missing company (FedUID={fed})."));

                var brand = AsInt(row.GetValueOrDefault("Brand"));
                if (brand > 0 && brandIds.Count > 0 && !brandIds.Contains(brand))
                    issues.Add(new(DataCheckSeverity.Warning, "Events", label, $"References missing brand (Brand={brand})."));

                var tv = AsInt(row.GetValueOrDefault("AssociatedTVShow"));
                if (tv > 0 && tvShowIds.Count > 0 && !tvShowIds.Contains(tv))
                    issues.Add(new(DataCheckSeverity.Warning, "Events", label, $"References missing TV show (AssociatedTVShow={tv})."));
            }
        }

        if (schema.TryGetValue("tblTVShow", out var tCols) && tCols.Contains("UID"))
        {
            var selectCols = new[] { "UID", "Name", "FedUID", "Brand" }.Where(tCols.Contains).ToArray();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "SELECT " + string.Join(", ", selectCols.Select(Quote)) + " FROM [tblTVShow]";
            using var r = cmd.ExecuteReader();
            while (r.Read())
            {
                var row = ReadRowMap(r, selectCols);
                var id = AsInt(row.GetValueOrDefault("UID"));
                var name = AsString(row.GetValueOrDefault("Name"));
                var label = string.IsNullOrWhiteSpace(name) ? $"TV Show #{id}" : $"{name} (#{id})";

                if (string.IsNullOrWhiteSpace(name))
                    issues.Add(new(DataCheckSeverity.Error, "TV Shows", label, "TV Show name is blank."));

                var fed = AsInt(row.GetValueOrDefault("FedUID"));
                if (fed <= 0 || !companyIds.Contains(fed))
                    issues.Add(new(DataCheckSeverity.Error, "TV Shows", label, $"References missing company (FedUID={fed})."));

                var brand = AsInt(row.GetValueOrDefault("Brand"));
                if (brand > 0 && brandIds.Count > 0 && !brandIds.Contains(brand))
                    issues.Add(new(DataCheckSeverity.Warning, "TV Shows", label, $"References missing brand (Brand={brand})."));
            }
        }
    }

    private static void CheckAlliances(
        OleDbConnection conn,
        Dictionary<string, HashSet<string>> schema,
        HashSet<int> allianceIds,
        HashSet<int> companyIds,
        List<DataCheckIssue> issues)
    {
        if (!schema.TryGetValue("tblAllianceMembership", out var cols) || !cols.Contains("UID"))
            return;

        var selectCols = new[] { "UID", "RecordName", "AllianceUID", "FedUID" }.Where(cols.Contains).ToArray();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT " + string.Join(", ", selectCols.Select(Quote)) + " FROM [tblAllianceMembership]";
        using var r = cmd.ExecuteReader();
        while (r.Read())
        {
            var row = ReadRowMap(r, selectCols);
            var id = AsInt(row.GetValueOrDefault("UID"));
            var name = AsString(row.GetValueOrDefault("RecordName"));
            var label = string.IsNullOrWhiteSpace(name) ? $"Membership #{id}" : $"{name} (#{id})";

            var allianceUid = AsInt(row.GetValueOrDefault("AllianceUID"));
            var fedUid = AsInt(row.GetValueOrDefault("FedUID"));

            if (allianceUid <= 0 || !allianceIds.Contains(allianceUid))
                issues.Add(new(DataCheckSeverity.Error, "Alliances", label, $"References missing alliance (AllianceUID={allianceUid})."));
            if (fedUid <= 0 || !companyIds.Contains(fedUid))
                issues.Add(new(DataCheckSeverity.Error, "Alliances", label, $"References missing company (FedUID={fedUid})."));
        }
    }

    private static void CheckBroadcastingAgreements(
        OleDbConnection conn,
        Dictionary<string, HashSet<string>> schema,
        HashSet<int> companyIds,
        HashSet<int> tvShowIds,
        List<DataCheckIssue> issues)
    {
        if (!schema.TryGetValue("tblBroadcastingAgreement", out var cols) || !cols.Contains("UID"))
            return;

        var selectCols = new[] { "UID", "RecordName", "FedUID", "TVShow" }.Where(cols.Contains).ToArray();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT " + string.Join(", ", selectCols.Select(Quote)) + " FROM [tblBroadcastingAgreement]";
        using var r = cmd.ExecuteReader();
        while (r.Read())
        {
            var row = ReadRowMap(r, selectCols);
            var id = AsInt(row.GetValueOrDefault("UID"));
            var name = AsString(row.GetValueOrDefault("RecordName"));
            var label = string.IsNullOrWhiteSpace(name) ? $"Broadcast Deal #{id}" : $"{name} (#{id})";

            var fed = AsInt(row.GetValueOrDefault("FedUID"));
            var tv = AsInt(row.GetValueOrDefault("TVShow"));

            if (fed <= 0 || !companyIds.Contains(fed))
                issues.Add(new(DataCheckSeverity.Error, "Broadcasting", label, $"References missing company (FedUID={fed})."));
            if (tv > 0 && tvShowIds.Count > 0 && !tvShowIds.Contains(tv))
                issues.Add(new(DataCheckSeverity.Warning, "Broadcasting", label, $"References missing TV show (TVShow={tv})."));
        }
    }

    private static HashSet<int> LoadIdSet(
        OleDbConnection conn,
        Dictionary<string, HashSet<string>> schema,
        string table,
        string idColumn)
    {
        var ids = new HashSet<int>();
        if (!schema.TryGetValue(table, out var cols) || !cols.Contains(idColumn))
            return ids;

        using var cmd = conn.CreateCommand();
        cmd.CommandText = $"SELECT {Quote(idColumn)} FROM {Quote(table)}";
        using var r = cmd.ExecuteReader();
        while (r.Read())
        {
            if (!r.IsDBNull(0))
                ids.Add(Convert.ToInt32(r.GetValue(0), CultureInfo.InvariantCulture));
        }
        return ids;
    }

    private static Dictionary<string, object?> ReadRowMap(OleDbDataReader reader, string[] cols)
    {
        var map = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
        for (var i = 0; i < cols.Length; i++)
            map[cols[i]] = reader.IsDBNull(i) ? null : reader.GetValue(i);
        return map;
    }

    private static string Quote(string name) => "[" + name.Replace("]", "]]") + "]";
    private static string AsString(object? v) => v is null ? "" : Convert.ToString(v, CultureInfo.InvariantCulture) ?? "";
    private static int AsInt(object? v)
    {
        if (v is null) return 0;
        return int.TryParse(Convert.ToString(v, CultureInfo.InvariantCulture), NumberStyles.Any, CultureInfo.InvariantCulture, out var n) ? n : 0;
    }
    private static bool AsBool(object? v)
    {
        if (v is null) return false;
        if (v is bool b) return b;
        return AsInt(v) != 0;
    }
    private static DateTime? AsDate(object? v)
    {
        if (v is DateTime dt) return dt;
        return null;
    }
}