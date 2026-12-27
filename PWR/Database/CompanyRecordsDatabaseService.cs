using System;
using System.Collections.Generic;
using System.Data;
using System.Data.OleDb;
using System.Globalization;
using System.Linq;
using PWR.Editor;

namespace PWR.Database;

public sealed record CompanyRecordRow(
    object? Key,
    IReadOnlyDictionary<string, object?> Values,
    string DisplayName,
    string Subtitle);

public sealed record CompanyRecordData(
    string TableName,
    string KeyColumn,
    string CompanyColumn,
    bool MultipleRecords,
    string CompanyDisplayName,
    IReadOnlyList<WorkerSectionColumn> Columns,
    IReadOnlyList<CompanyRecordRow> Rows,
    IReadOnlyList<WorkerOption> Workers,
    IReadOnlyList<WorkerOption> Brands,
    IReadOnlyList<WorkerOption> Venues,
    IReadOnlyList<WorkerOption> TVShows,
    IReadOnlyList<WorkerOption>? Companies = null,
    IReadOnlyList<WorkerOption>? Events = null,
    string? Error = null)
{
    public bool Available => Error is null;
}

/// <summary>
/// Shared read/write Access database service for Company Product (tblCompanyProduct),
/// Events (tblEvent), TV Shows (tblTVShow), Tag Teams (tblTagTeam), and Stables (tblStable).
/// </summary>
public sealed class CompanyRecordsDatabaseService
{
    private readonly string _path;

    public CompanyRecordsDatabaseService(string databasePath) =>
        _path = AccessDatabaseService.ValidateMdbPath(databasePath);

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

    private static string Quote(string name) => "[" + name.Replace("]", "]]") + "]";

    private static List<WorkerSectionColumn> Columns(OleDbConnection connection, string table)
    {
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT * FROM " + Quote(table) + " WHERE 1=0";
        using var reader = command.ExecuteReader(CommandBehavior.SchemaOnly | CommandBehavior.KeyInfo);
        var schema = reader.GetSchemaTable()
            ?? throw new InvalidOperationException("Cannot inspect the table " + table + ".");
        var columns = new List<WorkerSectionColumn>();
        foreach (DataRow row in schema.Rows)
        {
            var name = (string)row["ColumnName"];
            var type = row["DataType"] as Type ?? typeof(string);
            var isKey = schema.Columns.Contains("IsKey") && row["IsKey"] is bool key && key;
            var auto = schema.Columns.Contains("IsAutoIncrement")
                && row["IsAutoIncrement"] is bool identity && identity;
            var size = schema.Columns.Contains("ColumnSize")
                && row["ColumnSize"] is int length ? length : 0;
            columns.Add(new WorkerSectionColumn(name, type, isKey, auto, size));
        }
        return columns;
    }

    private static string? FindColumn(IEnumerable<WorkerSectionColumn> columns, params string[] names) =>
        names.Select(name => columns.FirstOrDefault(c =>
            c.Name.Equals(name, StringComparison.OrdinalIgnoreCase))?.Name)
            .FirstOrDefault(name => name is not null);

    public CompanyRecordData Read(string tableName, bool multipleRecords, object companyUid)
    {
        try
        {
            using var connection = Open();
            var columns = Columns(connection, tableName);
            var companyCol = FindColumn(columns, "FedUID", "CompanyUID")
                ?? throw new InvalidOperationException(tableName + " does not contain a FedUID column.");
            var keyCol = multipleRecords
                ? (FindColumn(columns, "UID", "ID") ?? companyCol)
                : companyCol;

            var companyName = ReadCompanyDisplayName(connection, companyUid);
            var workers = ReadOptions(connection, "tblWorker", ["WorkerUID", "UID", "ID"], ["Name", "Short Name", "ShortName"], null, null);
            var brands = ReadOptions(connection, "tblCompanyBrand", ["UID", "ID"], ["BrandName", "Name"], "FedUID", companyUid);
            var venues = ReadOptions(connection, "tblVenuesAndLocations", ["UID", "VenueUID", "ID"], ["Name", "VenueName"], null, null, "Anywhere");
            var tvShows = ReadOptions(connection, "tblTVShow", ["UID", "ID"], ["Name"], "FedUID", companyUid);
            var companies = ReadOptions(connection, "tblCompany", ["UID", "FedUID", "ID"], ["Name", "Initials"], null, null);
            var events = ReadOptions(connection, "tblEvent", ["UID", "ID"], ["Name"], "FedUID", companyUid);

            var rows = new List<CompanyRecordRow>();
            var companyColInfo = columns.First(c => c.Name.Equals(companyCol, StringComparison.OrdinalIgnoreCase));

            using var command = connection.CreateCommand();
            command.CommandText = "SELECT * FROM " + Quote(tableName) + " WHERE " + Quote(companyCol) + " = ?";
            AddParameter(command, companyUid, companyColInfo.Type);

            using var reader = command.ExecuteReader();
            while (reader.Read())
            {
                var values = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
                for (var i = 0; i < reader.FieldCount; i++)
                {
                    var name = reader.GetName(i);
                    values[name] = reader.IsDBNull(i) ? null : reader.GetValue(i);
                }

                values.TryGetValue(keyCol, out var keyVal);
                var display = BuildDisplayName(tableName, values, keyVal);
                var subtitle = BuildSubtitle(tableName, values, workers);
                rows.Add(new CompanyRecordRow(keyVal, values, display, subtitle));
            }

            rows = rows
                .OrderBy(r => r.DisplayName, StringComparer.CurrentCultureIgnoreCase)
                .ToList();

            return new CompanyRecordData(
                tableName, keyCol, companyCol, multipleRecords, companyName,
                columns, rows, workers, brands, venues, tvShows, companies, events);
        }
        catch (Exception ex)
        {
            return new CompanyRecordData(
                tableName, multipleRecords ? "UID" : "FedUID", "FedUID", multipleRecords, "Company",
                [], [], [new WorkerOption(0, "None")], [new WorkerOption(0, "None")],
                [new WorkerOption(0, "Anywhere")], [new WorkerOption(0, "None")],
                [new WorkerOption(0, "None")], [new WorkerOption(0, "None")],
                $"Unable to load {tableName}: {ex.Message}");
        }
    }

    public object? Save(
        string tableName, bool multipleRecords, object companyUid,
        object? recordKey, IReadOnlyDictionary<string, object?> values)
    {
        using var connection = Open(writable: true);
        var columns = Columns(connection, tableName);
        var companyCol = FindColumn(columns, "FedUID", "CompanyUID")
            ?? throw new InvalidOperationException(tableName + " does not contain a FedUID column.");
        var keyCol = multipleRecords
            ? (FindColumn(columns, "UID", "ID") ?? companyCol)
            : companyCol;

        var companyColInfo = columns.First(c => c.Name.Equals(companyCol, StringComparison.OrdinalIgnoreCase));
        var keyColInfo = columns.First(c => c.Name.Equals(keyCol, StringComparison.OrdinalIgnoreCase));

        var exists = false;
        var targetKey = multipleRecords ? recordKey : companyUid;
        if (targetKey is not null)
        {
            using var check = connection.CreateCommand();
            check.CommandText = "SELECT COUNT(*) FROM " + Quote(tableName) + " WHERE " + Quote(keyCol) + " = ?";
            AddParameter(check, targetKey, keyColInfo.Type);
            exists = Convert.ToInt32(check.ExecuteScalar(), CultureInfo.InvariantCulture) > 0;
        }

        var writable = columns
            .Where(c => !c.AutoIncrement
                && !c.Name.Equals(keyCol, StringComparison.OrdinalIgnoreCase)
                && !c.Name.Equals(companyCol, StringComparison.OrdinalIgnoreCase)
                && values.ContainsKey(c.Name))
            .ToList();

        if (exists && targetKey is not null)
        {
            if (writable.Count == 0) return targetKey;
            using var update = connection.CreateCommand();
            update.CommandText = "UPDATE " + Quote(tableName) + " SET "
                + string.Join(", ", writable.Select(c => Quote(c.Name) + " = ?"))
                + " WHERE " + Quote(keyCol) + " = ?";
            foreach (var col in writable)
                AddParameter(update, values[col.Name], col.Type);
            AddParameter(update, targetKey, keyColInfo.Type);
            update.ExecuteNonQuery();
            return targetKey;
        }

        var insertCols = new List<WorkerSectionColumn>();
        var insertVals = new List<object?>();

        object? assignedKey = targetKey;
        if (!keyColInfo.AutoIncrement)
        {
            if (multipleRecords)
            {
                assignedKey = NextKey(connection, tableName, keyCol);
            }
            else
            {
                assignedKey = companyUid;
            }
            insertCols.Add(keyColInfo);
            insertVals.Add(assignedKey);
        }

        if (!companyCol.Equals(keyCol, StringComparison.OrdinalIgnoreCase))
        {
            insertCols.Add(companyColInfo);
            insertVals.Add(companyUid);
        }

        foreach (var col in writable)
        {
            insertCols.Add(col);
            insertVals.Add(values[col.Name]);
        }

        using (var insert = connection.CreateCommand())
        {
            insert.CommandText = "INSERT INTO " + Quote(tableName) + " ("
                + string.Join(", ", insertCols.Select(c => Quote(c.Name)))
                + ") VALUES ("
                + string.Join(", ", insertCols.Select(_ => "?"))
                + ")";
            for (var i = 0; i < insertCols.Count; i++)
                AddParameter(insert, insertVals[i], insertCols[i].Type);
            insert.ExecuteNonQuery();
        }

        if (keyColInfo.AutoIncrement)
        {
            using var idCmd = connection.CreateCommand();
            idCmd.CommandText = "SELECT @@IDENTITY";
            var scalar = idCmd.ExecuteScalar();
            if (scalar is not null && scalar != DBNull.Value)
                assignedKey = Convert.ToInt32(scalar, CultureInfo.InvariantCulture);
        }

        return assignedKey;
    }

    public void Delete(string tableName, object recordKey)
    {
        using var connection = Open(writable: true);
        var columns = Columns(connection, tableName);
        var keyCol = FindColumn(columns, "UID", "ID")
            ?? throw new InvalidOperationException(tableName + " does not contain a UID key column.");
        var keyColInfo = columns.First(c => c.Name.Equals(keyCol, StringComparison.OrdinalIgnoreCase));

        using var command = connection.CreateCommand();
        command.CommandText = "DELETE FROM " + Quote(tableName) + " WHERE " + Quote(keyCol) + " = ?";
        AddParameter(command, recordKey, keyColInfo.Type);
        command.ExecuteNonQuery();
    }

    private static int NextKey(OleDbConnection connection, string tableName, string keyCol)
    {
        using var cmd = connection.CreateCommand();
        cmd.CommandText = "SELECT MAX(" + Quote(keyCol) + ") FROM " + Quote(tableName);
        var scalar = cmd.ExecuteScalar();
        if (scalar is null || scalar == DBNull.Value) return 1;
        return Convert.ToInt32(scalar, CultureInfo.InvariantCulture) + 1;
    }

    private static IReadOnlyList<WorkerOption> ReadOptions(
        OleDbConnection connection, string table,
        string[] idCols, string[] labelCols,
        string? filterCol, object? filterValue, string zeroLabel = "None")
    {
        var list = new List<WorkerOption> { new(0, zeroLabel) };
        try
        {
            var cols = Columns(connection, table);
            var id = FindColumn(cols, idCols);
            var label = FindColumn(cols, labelCols);
            if (id is null || label is null) return list;

            var filter = filterCol is not null ? FindColumn(cols, filterCol) : null;
            using var cmd = connection.CreateCommand();
            cmd.CommandText = "SELECT " + Quote(id) + ", " + Quote(label) + " FROM " + Quote(table)
                + " WHERE " + Quote(id) + " IS NOT NULL"
                + (filter is not null && filterValue is not null ? " AND " + Quote(filter) + " = ?" : "");
            if (filter is not null && filterValue is not null)
            {
                var filterType = cols.First(c => c.Name.Equals(filter, StringComparison.OrdinalIgnoreCase)).Type;
                AddParameter(cmd, filterValue, filterType);
            }

            var items = new List<WorkerOption>();
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                if (reader.IsDBNull(0)) continue;
                var code = Convert.ToInt32(reader.GetValue(0), CultureInfo.InvariantCulture);
                if (code <= 0) continue;
                var text = reader.IsDBNull(1) ? "" : Convert.ToString(reader.GetValue(1), CultureInfo.InvariantCulture)?.Trim() ?? "";
                if (string.IsNullOrWhiteSpace(text))
                    text = "#" + code.ToString(CultureInfo.InvariantCulture);
                items.Add(new WorkerOption(code, text));
            }

            list.AddRange(items
                .GroupBy(o => o.Code)
                .Select(g => g.First())
                .OrderBy(o => o.Label, StringComparer.CurrentCultureIgnoreCase));
        }
        catch (OleDbException)
        {
            // Keep "0 = None" if lookup table is missing.
        }
        return list;
    }

    private static string ReadCompanyDisplayName(OleDbConnection connection, object companyUid)
    {
        try
        {
            var cols = Columns(connection, "tblCompany");
            var id = FindColumn(cols, "FedUID", "CompanyUID", "UID");
            var initials = FindColumn(cols, "Initals", "Initials");
            var name = FindColumn(cols, "Name");
            if (id is null || (initials is null && name is null))
                return "Company #" + Convert.ToString(companyUid, CultureInfo.InvariantCulture);

            var selects = new List<string>();
            if (initials is not null) selects.Add(Quote(initials));
            if (name is not null) selects.Add(Quote(name));

            using var cmd = connection.CreateCommand();
            cmd.CommandText = "SELECT " + string.Join(", ", selects) + " FROM [tblCompany] WHERE " + Quote(id) + " = ?";
            AddParameter(cmd, companyUid, typeof(int));

            using var reader = cmd.ExecuteReader();
            if (reader.Read())
            {
                var idx = 0;
                if (initials is not null)
                {
                    var val = reader.IsDBNull(idx) ? null : Convert.ToString(reader.GetValue(idx), CultureInfo.InvariantCulture)?.Trim();
                    idx++;
                    if (!string.IsNullOrWhiteSpace(val)) return val;
                }
                if (name is not null && idx < reader.FieldCount)
                {
                    var val = reader.IsDBNull(idx) ? null : Convert.ToString(reader.GetValue(idx), CultureInfo.InvariantCulture)?.Trim();
                    if (!string.IsNullOrWhiteSpace(val)) return val;
                }
            }
        }
        catch (OleDbException) { }
        return "Company #" + Convert.ToString(companyUid, CultureInfo.InvariantCulture);
    }

    private static string BuildDisplayName(string tableName, IReadOnlyDictionary<string, object?> values, object? key)
    {
        string? Pick(params string[] cols)
        {
            foreach (var col in cols)
            {
                if (values.TryGetValue(col, out var v) && v is not null)
                {
                    var s = Convert.ToString(v, CultureInfo.InvariantCulture)?.Trim();
                    if (!string.IsNullOrWhiteSpace(s)) return s;
                }
            }
            return null;
        }

        return Pick("TitleName", "BrandName", "Name", "TeamName", "RecordName", "StyleName")
            ?? $"{tableName} #{Convert.ToString(key, CultureInfo.InvariantCulture)}";
    }

    private static string BuildSubtitle(
        string tableName,
        IReadOnlyDictionary<string, object?> values,
        IReadOnlyList<WorkerOption> workers)
    {
        int IntOf(string col)
        {
            if (!values.TryGetValue(col, out var v) || v is null) return 0;
            try { return Convert.ToInt32(v, CultureInfo.InvariantCulture); } catch { return 0; }
        }
        string LabelOf(IReadOnlyList<WorkerOption> list, int code) =>
            list.FirstOrDefault(o => o.Code == code)?.Label ?? code.ToString(CultureInfo.InvariantCulture);

        if (tableName.Equals("tblEvent", StringComparison.OrdinalIgnoreCase))
            return $"{LabelOf(DatabaseClassificationCatalog.CompanyRecords.EventType, IntOf("EventType"))} • {LabelOf(DatabaseClassificationCatalog.CompanyRecords.EventStatus, IntOf("Status"))}";

        if (tableName.Equals("tblTVShow", StringComparison.OrdinalIgnoreCase))
            return $"{LabelOf(DatabaseClassificationCatalog.CompanyRecords.TVShowType, IntOf("ShowType"))} • Held: {LabelOf(DatabaseClassificationCatalog.CompanyRecords.DayOfWeekOptions, IntOf("HeldOn"))}";

        if (tableName.Equals("tblTagTeam", StringComparison.OrdinalIgnoreCase))
        {
            var p1 = LabelOf(workers, IntOf("Partner1"));
            var p2 = LabelOf(workers, IntOf("Partner2"));
            return $"{p1} & {p2}";
        }

        if (tableName.Equals("tblStable", StringComparison.OrdinalIgnoreCase))
            return $"{LabelOf(DatabaseClassificationCatalog.CompanyRecords.StableDisposition, IntOf("Disposition"))} • {LabelOf(DatabaseClassificationCatalog.CompanyRecords.StableStatus, IntOf("Status"))}";

        if (tableName.Equals("tblTitleBelt", StringComparison.OrdinalIgnoreCase))
            return $"{LabelOf(DatabaseClassificationCatalog.CompanyRecords.TitleLevel, IntOf("TitleLevel"))} {LabelOf(DatabaseClassificationCatalog.CompanyRecords.TitleType, IntOf("TitleType"))} • {LabelOf(DatabaseClassificationCatalog.CompanyRecords.TitleStatus, IntOf("Status"))}";

        if (tableName.Equals("tblCompanyBrand", StringComparison.OrdinalIgnoreCase))
            return $"Brand";

        return "";
    }

    private static void AddParameter(OleDbCommand command, object? value, Type targetType)
    {
        var param = command.CreateParameter();
        if (value is null || value == DBNull.Value)
        {
            param.Value = DBNull.Value;
        }
        else if (targetType == typeof(byte))
        {
            param.OleDbType = OleDbType.UnsignedTinyInt;
            param.Value = Convert.ToByte(value, CultureInfo.InvariantCulture);
        }
        else if (targetType == typeof(short))
        {
            param.OleDbType = OleDbType.SmallInt;
            param.Value = Convert.ToInt16(value, CultureInfo.InvariantCulture);
        }
        else if (targetType == typeof(int))
        {
            param.OleDbType = OleDbType.Integer;
            param.Value = Convert.ToInt32(value, CultureInfo.InvariantCulture);
        }
        else if (targetType == typeof(decimal))
        {
            param.OleDbType = OleDbType.Numeric;
            param.Value = Convert.ToDecimal(value, CultureInfo.InvariantCulture);
        }
        else if (targetType == typeof(bool))
        {
            param.OleDbType = OleDbType.Boolean;
            param.Value = Convert.ToBoolean(value, CultureInfo.InvariantCulture);
        }
        else if (targetType == typeof(DateTime))
        {
            param.OleDbType = OleDbType.Date;
            param.Value = Convert.ToDateTime(value, CultureInfo.InvariantCulture);
        }
        else
        {
            param.OleDbType = OleDbType.VarWChar;
            param.Value = Convert.ToString(value, CultureInfo.InvariantCulture) ?? "";
        }
        command.Parameters.Add(param);
    }
}