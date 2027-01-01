using System.Data;
using System.Data.OleDb;
using System.Globalization;
using PWR.Editor;

namespace PWR.Database;

public sealed record WorkerGeneralRecord(
    IReadOnlyDictionary<string, object?> Values,
    IReadOnlyDictionary<string, Type> WorkerColumnTypes,
    string Biography,
    IReadOnlyDictionary<string, IReadOnlyList<string>> Options)
{
    // Reference fields need real names rather than raw numeric IDs.
    public IReadOnlyDictionary<string, IReadOnlyList<WorkerOption>> ReferenceOptions { get; init; }
        = new Dictionary<string, IReadOnlyList<WorkerOption>>(StringComparer.OrdinalIgnoreCase);
    public IReadOnlyDictionary<string, object?> HealthValues { get; init; }
        = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
    public IReadOnlyDictionary<string, Type> HealthColumnTypes { get; init; }
        = new Dictionary<string, Type>(StringComparer.OrdinalIgnoreCase);
}

public sealed record WorkerGeneralListItem(object Uid, string Name);

/// <summary>
/// Reads and writes the selected default database copy only. The master template
/// and all attached worker tables other than tblWorkerBio are never modified.
/// </summary>
public sealed class WorkerGeneralDatabaseService
{
    private static readonly string[] WorkerGeneralSelectionColumns =
    [
        "Sexuality", "Hair", "Race", "Gender", "Nationality", "Pronouns",
        "BasedIn", "Hometown", "CompetesAgainst", "Relationship", "BodyType",
        "Style", "Loyalty", "LoyaltyType", "Moveset", "Mask",
        "FaceGimmicks_Basis", "HeelGimmicks_Basis", "CareerGoals"
    ];
    private readonly string _path;
    public WorkerGeneralDatabaseService(string path) => _path = AccessDatabaseService.ValidateMdbPath(path);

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
        command.CommandText = "SELECT * FROM [" + table + "] WHERE 1=0";
        using var reader = command.ExecuteReader(CommandBehavior.SchemaOnly | CommandBehavior.KeyInfo);
        var schema = reader.GetSchemaTable() ?? throw new InvalidOperationException("Unable to inspect " + table);
        var result = new Dictionary<string, Column>(StringComparer.OrdinalIgnoreCase);
        foreach (DataRow row in schema.Rows)
        {
            var name = (string)row["ColumnName"];
            var type = row["DataType"] as Type ?? typeof(string);
            bool auto = schema.Columns.Contains("IsAutoIncrement") &&
                row["IsAutoIncrement"] is bool isAuto && isAuto;
            result.Add(name, new Column(name, type, auto));
        }
        return result;
    }

    private static void EnsureHometownColumnSupportsGlobalCodes(OleDbConnection connection)
    {
        using var alter = connection.CreateCommand();
        alter.CommandText = "ALTER TABLE [tblWorker] ALTER COLUMN [Hometown] INTEGER";
        alter.ExecuteNonQuery();
    }

    // The default database defines the biography field. Never assume its name.
    // WorkerUID is the foreign key; the sole remaining column stores the text.
    private static string BiographyColumn(IReadOnlyDictionary<string, Column> columns)
    {
        if (!columns.ContainsKey("WorkerUID"))
            throw new InvalidOperationException("tblWorkerBio is missing WorkerUID.");
        var textColumns = columns.Values
            .Where(c => !c.Name.Equals("WorkerUID", StringComparison.OrdinalIgnoreCase))
            .ToArray();
        if (textColumns.Length != 1 || textColumns[0].Type != typeof(string))
            throw new InvalidOperationException(
                "tblWorkerBio must have WorkerUID and one text biography column. Found: " +
                string.Join(", ", columns.Keys));
        return textColumns[0].Name;
    }

    public IReadOnlyList<WorkerGeneralListItem> List()
    {
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT [WorkerUID], [Name] FROM [tblWorker] ORDER BY [Name], [WorkerUID]";
        using var reader = command.ExecuteReader();
        var result = new List<WorkerGeneralListItem>();
        while (reader.Read())
        {
            if (!reader.IsDBNull(0))
                result.Add(new WorkerGeneralListItem(reader.GetValue(0),
                    reader.IsDBNull(1) ? "(Unnamed worker)" : reader.GetString(1)));
        }
        return result;
    }

    public WorkerGeneralRecord Read(object? uid)
    {
        using var connection = Open();
        var workerColumns = Columns(connection, "tblWorker");
        var biographyColumns = Columns(connection, "tblWorkerBio");
        if (!biographyColumns.ContainsKey("WorkerUID"))
            throw new InvalidOperationException("Worker biography is missing WorkerUID.");
        var textColumn = BiographyColumn(biographyColumns);

        var values = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
        if (uid is not null)
        {
            using var command = connection.CreateCommand();
            command.CommandText = "SELECT * FROM [tblWorker] WHERE [WorkerUID]=?";
            command.Parameters.AddWithValue("@p1", uid);
            using var reader = command.ExecuteReader();
            if (!reader.Read()) throw new InvalidOperationException("The selected worker no longer exists.");
            for (var i = 0; i < reader.FieldCount; i++)
                values[reader.GetName(i)] = reader.IsDBNull(i) ? null : reader.GetValue(i);
        }

        var biography = "";
        if (uid is not null)
        {
            using var command = connection.CreateCommand();
            command.CommandText = "SELECT [" + textColumn.Replace("]", "]]") + "] FROM [tblWorkerBio] WHERE [WorkerUID]=?";
            command.Parameters.AddWithValue("@p1", uid);
            var result = command.ExecuteScalar();
            biography = result is null or DBNull ? "" : Convert.ToString(result, CultureInfo.InvariantCulture) ?? "";
        }
        var options = new Dictionary<string, IReadOnlyList<string>>(StringComparer.OrdinalIgnoreCase);
        foreach (var column in WorkerGeneralSelectionColumns)
        {
            if (!workerColumns.ContainsKey(column)) continue;
            using var choices = connection.CreateCommand();
            choices.CommandText = "SELECT DISTINCT " + Quote(column) + " FROM [tblWorker] WHERE " + Quote(column) + " IS NOT NULL";
            using var result = choices.ExecuteReader();
            var list = new List<string>();
            while (result.Read())
            {
                var candidate = Convert.ToString(result.GetValue(0), CultureInfo.InvariantCulture);
                if (!string.IsNullOrWhiteSpace(candidate)) list.Add(candidate);
            }
            options[column] = list.Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(v => v, StringComparer.OrdinalIgnoreCase).ToArray();
        }
        var references = new Dictionary<string, IReadOnlyList<WorkerOption>>(
            StringComparer.OrdinalIgnoreCase);
        AddReferenceOptions(connection, references, "Loyalty", "tblCompany",
            ["FedUID", "UID", "CompanyUID"], ["Name", "CompanyName"]);
        AddReferenceOptions(connection, references, "Moveset", "tblMoveSet",
            ["UID", "MoveSetUID"], ["Name", "MoveSetName", "RecordName"]);

        var healthValues = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
        var healthColumns = Columns(connection, "tblWorkerHealth");
        if (uid is not null && healthColumns.ContainsKey("WorkerUID"))
        {
            using var hcmd = connection.CreateCommand();
            hcmd.CommandText = "SELECT * FROM [tblWorkerHealth] WHERE [WorkerUID]=?";
            hcmd.Parameters.AddWithValue("@p1", uid);
            using var hreader = hcmd.ExecuteReader();
            if (hreader.Read())
            {
                for (var i = 0; i < hreader.FieldCount; i++)
                    healthValues[hreader.GetName(i)] = hreader.IsDBNull(i) ? null : hreader.GetValue(i);
            }
        }

        return new WorkerGeneralRecord(values,
            workerColumns.ToDictionary(x => x.Key, x => x.Value.Type, StringComparer.OrdinalIgnoreCase),
            biography, options)
        {
            ReferenceOptions = references,
            HealthValues = healthValues,
            HealthColumnTypes = healthColumns.ToDictionary(x => x.Key, x => x.Value.Type, StringComparer.OrdinalIgnoreCase)
        };
    }
    private static void AddReferenceOptions(
        OleDbConnection connection,
        IDictionary<string, IReadOnlyList<WorkerOption>> output,
        string field, string table,
        IReadOnlyList<string> idCandidates, IReadOnlyList<string> nameCandidates)
    {
        try
        {
            var columns = Columns(connection, table);
            string? id = idCandidates.FirstOrDefault(columns.ContainsKey);
            string? label = nameCandidates.FirstOrDefault(columns.ContainsKey);
            if (id is null || label is null) return;
            using var cmd = connection.CreateCommand();
            cmd.CommandText = "SELECT " + Quote(id) + ", " + Quote(label)
                + " FROM " + Quote(table)
                + " WHERE " + Quote(id) + " IS NOT NULL ORDER BY " + Quote(label);
            using var reader = cmd.ExecuteReader();
            var result = new List<WorkerOption> { new(0, "None") };
            while (reader.Read())
            {
                if (reader.IsDBNull(0)) continue;
                var number = Convert.ToInt32(reader.GetValue(0), CultureInfo.InvariantCulture);
                var name = reader.IsDBNull(1) ? table + " #" + number
                    : Convert.ToString(reader.GetValue(1), CultureInfo.InvariantCulture) ?? "";
                if (number > 0) result.Add(new WorkerOption(number, name));
            }
            output[field] = result;
        }
        catch (OleDbException)
        {
            // Missing optional reference tables never block editing the worker.
        }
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
            return Convert.ChangeType(value, type, CultureInfo.InvariantCulture);
        }
        catch (Exception ex) when (ex is FormatException or OverflowException or InvalidCastException)
        {
            throw new ArgumentException($"Enter a valid value for {name}.", ex);
        }
    }

    private static string Quote(string column) => "[" + column.Replace("]", "]]") + "]";

    private static OleDbCommand Command(OleDbConnection connection, OleDbTransaction transaction, string sql, IEnumerable<object?> parameters)
    {
        var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = sql;
        foreach (var value in parameters)
            command.Parameters.AddWithValue("@p", value ?? DBNull.Value);
        return command;
    }

    public object Save(object? uid, IReadOnlyDictionary<string, object> submitted, string? biography,
    IReadOnlyDictionary<string, object>? healthSubmitted = null)
    {
        if (biography is not null)
            PWR.Validation.DescriptiveTextRules.Validate(biography, "Biography");
        using var connection = Open(writable: true);
        var workerColumns = Columns(connection, "tblWorker");

        // Auto-widen legacy Byte Hometown columns to Integer when saving a global hometown code > 255.
        if (submitted.TryGetValue("Hometown", out var rawHometown) &&
            workerColumns.TryGetValue("Hometown", out var hometownCol) &&
            hometownCol.Type == typeof(byte) &&
            int.TryParse(Convert.ToString(rawHometown, CultureInfo.InvariantCulture)?.Trim(),
                NumberStyles.Integer, CultureInfo.InvariantCulture, out var hometownCode) &&
            hometownCode > byte.MaxValue)
        {
            EnsureHometownColumnSupportsGlobalCodes(connection);
            workerColumns = Columns(connection, "tblWorker");
        }

        var bioColumns = Columns(connection, "tblWorkerBio");
        var healthColumns = healthSubmitted is { Count: > 0 }
            ? Columns(connection, "tblWorkerHealth") : null;
        var bioField = BiographyColumn(bioColumns);
        if (!workerColumns.TryGetValue("WorkerUID", out var id))
            throw new InvalidOperationException("tblWorker is missing WorkerUID.");

        var changes = submitted.Where(kv => workerColumns.ContainsKey(kv.Key))
            .Select(kv => (Column: workerColumns[kv.Key], Value: ConvertInput(kv.Value, workerColumns[kv.Key].Type, kv.Key)))
            .ToList();
        if (uid is null && !changes.Any(x => x.Column.Name.Equals("Name", StringComparison.OrdinalIgnoreCase) &&
                                             x.Value is string s && !string.IsNullOrWhiteSpace(s)))
            throw new ArgumentException("A worker name is required.");

        using var transaction = connection.BeginTransaction();
        try
        {
            if (uid is null)
            {
                if (!id.AutoIncrement)
                {
                    if (id.Type != typeof(int) && id.Type != typeof(long) &&
                        id.Type != typeof(short) && id.Type != typeof(byte))
                        throw new InvalidOperationException("WorkerUID has no approved automatic key generator.");
                    using var next = Command(connection, transaction, "SELECT MAX([WorkerUID]) FROM [tblWorker]", []);
                    var max = next.ExecuteScalar();
                    var number = max is null or DBNull ? 1L : checked(Convert.ToInt64(max, CultureInfo.InvariantCulture) + 1);
                    uid = Convert.ChangeType(number, id.Type, CultureInfo.InvariantCulture);
                    changes.Insert(0, (id, uid));
                }
                using var insert = Command(connection, transaction,
                    "INSERT INTO [tblWorker] (" + string.Join(", ", changes.Select(x => Quote(x.Column.Name))) +
                    ") VALUES (" + string.Join(", ", changes.Select(_ => "?")) + ")",
                    changes.Select(x => x.Value));
                if (insert.ExecuteNonQuery() != 1)
                    throw new InvalidOperationException("The worker was not created.");
                if (id.AutoIncrement)
                {
                    using var identity = Command(connection, transaction, "SELECT @@IDENTITY", []);
                    uid = Convert.ChangeType(identity.ExecuteScalar() ?? throw new InvalidOperationException("New worker ID not returned."),
                        id.Type, CultureInfo.InvariantCulture);
                }
            }
            else if (changes.Count > 0)
            {
                using var update = Command(connection, transaction,
                    "UPDATE [tblWorker] SET " + string.Join(", ", changes.Select(x => Quote(x.Column.Name) + "=?")) +
                    " WHERE [WorkerUID]=?", changes.Select(x => x.Value).Append(uid));
                if (update.ExecuteNonQuery() != 1)
                    throw new InvalidOperationException("The worker could not be updated.");
            }

            if (uid is null) throw new InvalidOperationException("WorkerUID could not be determined.");
            if (biography is not null)
            {
                using var existing = Command(connection, transaction,
                    "SELECT COUNT(*) FROM [tblWorkerBio] WHERE [WorkerUID]=?", [uid]);
                var hasBio = Convert.ToInt32(existing.ExecuteScalar(), CultureInfo.InvariantCulture) > 0;
                using var saveBio = hasBio
                    ? Command(connection, transaction,
                        "UPDATE [tblWorkerBio] SET " + Quote(bioField) + "=? WHERE [WorkerUID]=?",
                        [biography, uid])
                    : Command(connection, transaction,
                        "INSERT INTO [tblWorkerBio] ([WorkerUID], " + Quote(bioField) + ") VALUES (?,?)",
                        [uid, biography]);
                if (saveBio.ExecuteNonQuery() != 1)
                    throw new InvalidOperationException("The worker biography could not be saved.");
            }

            if (healthSubmitted is { Count: > 0 })
            {
                if (healthColumns is not null && healthColumns.TryGetValue("WorkerUID", out _))
                {
                    var healthChanges = healthSubmitted
                        .Where(kv => !kv.Key.Equals("WorkerUID", StringComparison.OrdinalIgnoreCase) && healthColumns.ContainsKey(kv.Key))
                        .Select(kv => (Column: healthColumns[kv.Key], Value: ConvertInput(kv.Value, healthColumns[kv.Key].Type, kv.Key)))
                        .ToList();
                    if (healthChanges.Count > 0)
                    {
                        using var existsCmd = Command(connection, transaction,
                            "SELECT COUNT(*) FROM [tblWorkerHealth] WHERE [WorkerUID]=?", [uid]);
                        var hasHealth = Convert.ToInt32(existsCmd.ExecuteScalar(), CultureInfo.InvariantCulture) > 0;
                        using var saveHealth = hasHealth
                            ? Command(connection, transaction,
                                "UPDATE [tblWorkerHealth] SET " + string.Join(", ", healthChanges.Select(x => Quote(x.Column.Name) + "=?")) +
                                " WHERE [WorkerUID]=?",
                                healthChanges.Select(x => x.Value).Append(uid))
                            : Command(connection, transaction,
                                "INSERT INTO [tblWorkerHealth] ([WorkerUID], " + string.Join(", ", healthChanges.Select(x => Quote(x.Column.Name))) +
                                ") VALUES (?," + string.Join(", ", healthChanges.Select(_ => "?")) + ")",
                                new object?[] { uid }.Concat(healthChanges.Select(x => x.Value)));
                        if (saveHealth.ExecuteNonQuery() != 1)
                            throw new InvalidOperationException("The worker health could not be saved.");
                    }
                }
            }

            transaction.Commit();
            return uid;
        }
        catch
        {
            transaction.Rollback();
            throw;
        }
    }
}