using System;
using System.Collections.Generic;
using System.Data;
using System.Data.OleDb;
using System.Globalization;
using System.Linq;
using PWR.Editor;

namespace PWR.Database;

public sealed record CompanyGeneralRecord(
    IReadOnlyDictionary<string, object?> Values,
    IReadOnlyDictionary<string, Type> CompanyColumnTypes,
    string Biography,
    IReadOnlyDictionary<string, object?> BackstageValues,
    IReadOnlyDictionary<string, Type> BackstageColumnTypes,
    IReadOnlyDictionary<string, IReadOnlyList<WorkerOption>> ReferenceOptions);

public sealed record CompanyGeneralListItem(object Uid, string Name, string Initials = "");

/// <summary>
/// Reads and writes tblCompany, tblCompanyBio, and tblCompanyBackstage in the
/// selected editable database copy only.
/// </summary>
public sealed class CompanyGeneralDatabaseService
{
    private readonly string _path;

    public CompanyGeneralDatabaseService(string path) =>
        _path = AccessDatabaseService.ValidateMdbPath(path);

    private OleDbConnection Open(bool writable = false)
    {
        var builder = new OleDbConnectionStringBuilder
        {
            Provider = "Microsoft.ACE.OLEDB.12.0",
            DataSource = _path
        };
        if (!writable) builder["Mode"] = "Read";
        var connection = new OleDbConnection(builder.ConnectionString);
        connection.Open();
        return connection;
    }

    private sealed record Column(string Name, Type Type, bool AutoIncrement);

    private static Dictionary<string, Column> Columns(OleDbConnection connection, string table)
    {
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT * FROM " + Quote(table) + " WHERE 1=0";
        using var reader = command.ExecuteReader(CommandBehavior.SchemaOnly | CommandBehavior.KeyInfo);
        var schema = reader.GetSchemaTable() ?? throw new InvalidOperationException("Unable to inspect " + table);
        var result = new Dictionary<string, Column>(StringComparer.OrdinalIgnoreCase);
        foreach (DataRow row in schema.Rows)
        {
            var name = (string)row["ColumnName"];
            var type = row["DataType"] as Type ?? typeof(string);
            bool auto = schema.Columns.Contains("IsAutoIncrement")
                && row["IsAutoIncrement"] is bool isAuto && isAuto;
            result.Add(name, new Column(name, type, auto));
        }
        return result;
    }

    private static string BiographyColumn(IReadOnlyDictionary<string, Column> columns)
    {
        if (!columns.ContainsKey("FedUID"))
            throw new InvalidOperationException("tblCompanyBio is missing FedUID.");
        var textColumns = columns.Values
            .Where(c => !c.Name.Equals("FedUID", StringComparison.OrdinalIgnoreCase))
            .ToArray();
        if (textColumns.Length != 1 || textColumns[0].Type != typeof(string))
            throw new InvalidOperationException(
                "tblCompanyBio must have FedUID and one text profile column. Found: " +
                string.Join(", ", columns.Keys));
        return textColumns[0].Name;
    }

    public IReadOnlyList<CompanyGeneralListItem> List()
    {
        using var connection = Open();
        using var command = connection.CreateCommand();
        var columns = Columns(connection, "tblCompany");
        var initials = columns.ContainsKey("Initals") ? "Initals" : columns.ContainsKey("Initials") ? "Initials" : null;
        command.CommandText = "SELECT [FedUID], [Name]" + (initials is null ? "" : ", " + Quote(initials))
            + " FROM [tblCompany] ORDER BY [Name], [FedUID]";
        using var reader = command.ExecuteReader();
        var result = new List<CompanyGeneralListItem>();
        while (reader.Read())
        {
            if (!reader.IsDBNull(0))
                result.Add(new CompanyGeneralListItem(
                    reader.GetValue(0),
                    reader.IsDBNull(1) ? "(Unnamed company)" : reader.GetString(1),
                    initials is null || reader.IsDBNull(2) ? "" : Convert.ToString(reader.GetValue(2), CultureInfo.InvariantCulture) ?? ""));
        }
        return result;
    }

    public CompanyGeneralRecord Read(object? fedUid)
    {
        using var connection = Open();
        var companyColumns = Columns(connection, "tblCompany");
        var bioColumns = Columns(connection, "tblCompanyBio");
        var backstageColumns = Columns(connection, "tblCompanyBackstage");
        var bioField = BiographyColumn(bioColumns);

        var values = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
        if (fedUid is not null)
        {
            using var command = connection.CreateCommand();
            command.CommandText = "SELECT * FROM [tblCompany] WHERE [FedUID]=?";
            command.Parameters.AddWithValue("@p1", fedUid);
            using var reader = command.ExecuteReader();
            if (!reader.Read())
                throw new InvalidOperationException("The selected company no longer exists.");
            for (var i = 0; i < reader.FieldCount; i++)
                values[reader.GetName(i)] = reader.IsDBNull(i) ? null : reader.GetValue(i);
        }

        var biography = "";
        if (fedUid is not null)
        {
            using var command = connection.CreateCommand();
            command.CommandText = "SELECT " + Quote(bioField) + " FROM [tblCompanyBio] WHERE [FedUID]=?";
            command.Parameters.AddWithValue("@p1", fedUid);
            var result = command.ExecuteScalar();
            biography = result is null or DBNull
                ? ""
                : Convert.ToString(result, CultureInfo.InvariantCulture) ?? "";
        }

        var backstageValues = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
        if (fedUid is not null && backstageColumns.ContainsKey("FedUID"))
        {
            using var bcmd = connection.CreateCommand();
            bcmd.CommandText = "SELECT * FROM [tblCompanyBackstage] WHERE [FedUID]=?";
            bcmd.Parameters.AddWithValue("@p1", fedUid);
            using var breader = bcmd.ExecuteReader();
            if (breader.Read())
            {
                for (var i = 0; i < breader.FieldCount; i++)
                    backstageValues[breader.GetName(i)] = breader.IsDBNull(i) ? null : breader.GetValue(i);
            }
        }

        var references = new Dictionary<string, IReadOnlyList<WorkerOption>>(StringComparer.OrdinalIgnoreCase);
        AddReferenceOptions(connection, references, "HomeArena", "tblVenuesAndLocations",
            ["UID", "VenueUID", "LocationUID"], ["Name", "VenueName", "RecordName"]);
        AddReferenceOptions(connection, references, "Mediagroup", "tblMediaGroup",
            ["UID", "MediaGroupUID"], ["Name", "MediaGroupName", "RecordName"]);
        AddReferenceOptions(connection, references, "Alliance", "tblAlliance",
            ["UID", "AllianceUID"], ["Name", "AllianceName", "RecordName"]);

        var workerOptions = CompanyContractWorkerOptions.Read(connection, fedUid);
        references["TheFace"] = workerOptions;
        references["Heir"] = workerOptions;
        references["CommentaryTeam1"] = workerOptions;
        references["CommentaryTeam2"] = workerOptions;
        references["CommentaryTeam3"] = workerOptions;

        return new CompanyGeneralRecord(
            values,
            companyColumns.ToDictionary(x => x.Key, x => x.Value.Type, StringComparer.OrdinalIgnoreCase),
            biography,
            backstageValues,
            backstageColumns.ToDictionary(x => x.Key, x => x.Value.Type, StringComparer.OrdinalIgnoreCase),
            references);
    }

    public IReadOnlyList<WorkerOption> ReadContractedWorkers(object? fedUid)
    {
        using var connection = Open();
        return CompanyContractWorkerOptions.Read(connection, fedUid);
    }

    private static IReadOnlyList<WorkerOption> ReadReferenceList(
        OleDbConnection connection,
        string table,
        IReadOnlyList<string> idCandidates,
        IReadOnlyList<string> nameCandidates)
    {
        var result = new List<WorkerOption> { new(0, "None") };
        try
        {
            var columns = Columns(connection, table);
            string? id = idCandidates.FirstOrDefault(columns.ContainsKey);
            string? label = nameCandidates.FirstOrDefault(columns.ContainsKey);
            if (id is null || label is null) return result;

            using var cmd = connection.CreateCommand();
            cmd.CommandText = "SELECT " + Quote(id) + ", " + Quote(label)
                + " FROM " + Quote(table)
                + " WHERE " + Quote(id) + " IS NOT NULL ORDER BY " + Quote(label);
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                if (reader.IsDBNull(0)) continue;
                var number = Convert.ToInt32(reader.GetValue(0), CultureInfo.InvariantCulture);
                var name = reader.IsDBNull(1)
                    ? table + " #" + number
                    : Convert.ToString(reader.GetValue(1), CultureInfo.InvariantCulture) ?? "";
                if (number > 0) result.Add(new WorkerOption(number, name));
            }
        }
        catch (OleDbException)
        {
            // Missing optional reference tables never block editing the company.
        }
        return result;
    }

    private static void AddReferenceOptions(
        OleDbConnection connection,
        IDictionary<string, IReadOnlyList<WorkerOption>> output,
        string field,
        string table,
        IReadOnlyList<string> idCandidates,
        IReadOnlyList<string> nameCandidates)
    {
        output[field] = ReadReferenceList(connection, table, idCandidates, nameCandidates);
    }

    private static object ConvertInput(object input, Type type, string name)
    {
        if (input is bool flag)
        {
            if (type == typeof(bool)) return flag;
            if (type == typeof(string)) return flag ? "Yes" : "No";
            return Convert.ChangeType(flag ? 1 : 0, type, CultureInfo.InvariantCulture);
        }

        var value = Convert.ToString(input, CultureInfo.InvariantCulture)?.Trim() ?? "";
        if (value.Length == 0) return DBNull.Value;
        if (type == typeof(string)) return value;

        try
        {
            if (type == typeof(DateTime))
            {
                if (!DateTime.TryParse(value, CultureInfo.CurrentCulture, DateTimeStyles.None, out var date))
                    throw new FormatException();
                return date;
            }
            if (type == typeof(Guid)) return Guid.Parse(value);
            if (type == typeof(bool))
            {
                if (bool.TryParse(value, out var yes)) return yes;
                return value == "1";
            }
            if (type == typeof(decimal))
            {
                var cleaned = value.Replace("$", "", StringComparison.Ordinal).Replace(",", "", StringComparison.Ordinal);
                return decimal.Parse(cleaned, NumberStyles.Number | NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture);
            }
            return Convert.ChangeType(value, type, CultureInfo.InvariantCulture);
        }
        catch (Exception ex) when (ex is FormatException or OverflowException or InvalidCastException)
        {
            throw new ArgumentException($"Enter a valid value for {name}.", ex);
        }
    }

    private static string Quote(string column) => "[" + column.Replace("]", "]]") + "]";

    private static OleDbCommand Command(
        OleDbConnection connection,
        OleDbTransaction transaction,
        string sql,
        IEnumerable<object?> parameters)
    {
        var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = sql;
        foreach (var value in parameters)
            command.Parameters.AddWithValue("@p", value ?? DBNull.Value);
        return command;
    }

    public object Save(
        object? fedUid,
        IReadOnlyDictionary<string, object> submitted,
        string? biography,
        IReadOnlyDictionary<string, object>? backstageSubmitted = null)
    {
        if (biography is not null)
            PWR.Validation.DescriptiveTextRules.Validate(biography, "Biography");

        using var connection = Open(writable: true);
        var companyColumns = Columns(connection, "tblCompany");
        var bioColumns = Columns(connection, "tblCompanyBio");
        var backstageColumns = backstageSubmitted is { Count: > 0 }
            ? Columns(connection, "tblCompanyBackstage")
            : null;
        var bioField = BiographyColumn(bioColumns);

        if (!companyColumns.TryGetValue("FedUID", out var id))
            throw new InvalidOperationException("tblCompany is missing FedUID.");

        var changes = submitted
            .Where(kv => !kv.Key.Equals("FedUID", StringComparison.OrdinalIgnoreCase) && companyColumns.ContainsKey(kv.Key))
            .Select(kv => (Column: companyColumns[kv.Key], Value: ConvertInput(kv.Value, companyColumns[kv.Key].Type, kv.Key)))
            .ToList();

        if (fedUid is null && !changes.Any(x =>
            x.Column.Name.Equals("Name", StringComparison.OrdinalIgnoreCase)
            && x.Value is string s && !string.IsNullOrWhiteSpace(s)))
            throw new ArgumentException("A company name is required.");

        using var transaction = connection.BeginTransaction();
        try
        {
            if (fedUid is null)
            {
                if (!id.AutoIncrement)
                {
                    if (id.Type != typeof(int) && id.Type != typeof(long)
                        && id.Type != typeof(short) && id.Type != typeof(byte))
                        throw new InvalidOperationException("FedUID has no approved automatic key generator.");

                    using var next = Command(connection, transaction, "SELECT MAX([FedUID]) FROM [tblCompany]", []);
                    var max = next.ExecuteScalar();
                    var number = max is null or DBNull ? 1L : checked(Convert.ToInt64(max, CultureInfo.InvariantCulture) + 1);
                    fedUid = Convert.ChangeType(number, id.Type, CultureInfo.InvariantCulture);
                    changes.Insert(0, (id, fedUid));
                }

                using var insert = Command(connection, transaction,
                    "INSERT INTO [tblCompany] (" + string.Join(", ", changes.Select(x => Quote(x.Column.Name))) +
                    ") VALUES (" + string.Join(", ", changes.Select(_ => "?")) + ")",
                    changes.Select(x => x.Value));
                if (insert.ExecuteNonQuery() != 1)
                    throw new InvalidOperationException("The company was not created.");

                if (id.AutoIncrement)
                {
                    using var identity = Command(connection, transaction, "SELECT @@IDENTITY", []);
                    fedUid = Convert.ChangeType(
                        identity.ExecuteScalar() ?? throw new InvalidOperationException("New company ID not returned."),
                        id.Type, CultureInfo.InvariantCulture);
                }
            }
            else if (changes.Count > 0)
            {
                using var update = Command(connection, transaction,
                    "UPDATE [tblCompany] SET " + string.Join(", ", changes.Select(x => Quote(x.Column.Name) + "=?")) +
                    " WHERE [FedUID]=?",
                    changes.Select(x => x.Value).Append(fedUid));
                if (update.ExecuteNonQuery() != 1)
                    throw new InvalidOperationException("The company could not be updated.");
            }

            if (fedUid is null)
                throw new InvalidOperationException("FedUID could not be determined.");

            if (biography is not null)
            {
                using var existing = Command(connection, transaction,
                    "SELECT COUNT(*) FROM [tblCompanyBio] WHERE [FedUID]=?", [fedUid]);
                var hasBio = Convert.ToInt32(existing.ExecuteScalar(), CultureInfo.InvariantCulture) > 0;
                using var saveBio = hasBio
                    ? Command(connection, transaction,
                        "UPDATE [tblCompanyBio] SET " + Quote(bioField) + "=? WHERE [FedUID]=?",
                        [biography, fedUid])
                    : Command(connection, transaction,
                        "INSERT INTO [tblCompanyBio] ([FedUID], " + Quote(bioField) + ") VALUES (?,?)",
                        [fedUid, biography]);
                if (saveBio.ExecuteNonQuery() != 1)
                    throw new InvalidOperationException("The company biography could not be saved.");
            }

            if (backstageSubmitted is { Count: > 0 } && backstageColumns is not null && backstageColumns.ContainsKey("FedUID"))
            {
                var backstageChanges = backstageSubmitted
                    .Where(kv => !kv.Key.Equals("FedUID", StringComparison.OrdinalIgnoreCase) && backstageColumns.ContainsKey(kv.Key))
                    .Select(kv => (Column: backstageColumns[kv.Key], Value: ConvertInput(kv.Value, backstageColumns[kv.Key].Type, kv.Key)))
                    .ToList();

                if (backstageChanges.Count > 0)
                {
                    using var existsCmd = Command(connection, transaction,
                        "SELECT COUNT(*) FROM [tblCompanyBackstage] WHERE [FedUID]=?", [fedUid]);
                    var hasRow = Convert.ToInt32(existsCmd.ExecuteScalar(), CultureInfo.InvariantCulture) > 0;
                    using var saveBackstage = hasRow
                        ? Command(connection, transaction,
                            "UPDATE [tblCompanyBackstage] SET " +
                            string.Join(", ", backstageChanges.Select(x => Quote(x.Column.Name) + "=?")) +
                            " WHERE [FedUID]=?",
                            backstageChanges.Select(x => x.Value).Append(fedUid))
                        : Command(connection, transaction,
                            "INSERT INTO [tblCompanyBackstage] ([FedUID], " +
                            string.Join(", ", backstageChanges.Select(x => Quote(x.Column.Name))) +
                            ") VALUES (?," + string.Join(", ", backstageChanges.Select(_ => "?")) + ")",
                            new object?[] { fedUid }.Concat(backstageChanges.Select(x => x.Value)));
                    if (saveBackstage.ExecuteNonQuery() != 1)
                        throw new InvalidOperationException("The company backstage rules could not be saved.");
                }
            }

            transaction.Commit();
            return fedUid;
        }
        catch
        {
            transaction.Rollback();
            throw;
        }
    }
}