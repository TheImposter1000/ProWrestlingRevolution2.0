using System;
using System.Collections.Generic;
using System.Data;
using System.Data.OleDb;
using System.Globalization;
using System.Linq;
using PWR.Editor;

namespace PWR.Database;

public sealed record CompanyPowerData(
    string KeyColumn,
    IReadOnlyList<WorkerSectionColumn> Columns,
    IReadOnlyDictionary<string, object?> Values,
    bool RowExists,
    string CompanyDisplayName,
    IReadOnlyList<WorkerOption> WorkerOptions,
    string? Error = null)
{
    public bool Available => Error is null;
}

/// <summary>
/// Read/write adapter for tblCompanyPower in the selected editable MDB.
/// Schema is inspected at runtime. No missing table or field is ever created.
/// </summary>
public sealed class CompanyPowerDatabaseService
{
    private const string TableName = "tblCompanyPower";
    private readonly string _path;

    public CompanyPowerDatabaseService(string databasePath) =>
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

    private static IReadOnlyList<WorkerOption> ReadWorkerOptions(OleDbConnection connection)
    {
        var result = new List<WorkerOption> { new(0, "None") };
        try
        {
            var columns = Columns(connection, "tblWorker");
            var id = FindColumn(columns, "WorkerUID", "UID", "ID");
            var primary = FindColumn(columns, "Name", "Short Name", "ShortName");
            var fallback = FindColumn(columns, "Short Name", "ShortName", "Name");
            if (id is null || (primary is null && fallback is null)) return result;

            var labelCol = primary ?? fallback!;
            var hasFallback = fallback is not null
                && !fallback.Equals(labelCol, StringComparison.OrdinalIgnoreCase);

            using var command = connection.CreateCommand();
            command.CommandText = "SELECT " + Quote(id) + ", " + Quote(labelCol)
                + (hasFallback ? ", " + Quote(fallback!) : "")
                + " FROM [tblWorker] WHERE " + Quote(id) + " IS NOT NULL";

            var workers = new List<WorkerOption>();
            using var reader = command.ExecuteReader();
            while (reader.Read())
            {
                if (reader.IsDBNull(0)) continue;
                var code = Convert.ToInt32(reader.GetValue(0), CultureInfo.InvariantCulture);
                if (code <= 0) continue;
                var text = reader.IsDBNull(1) ? "" : Convert.ToString(reader.GetValue(1), CultureInfo.InvariantCulture)?.Trim() ?? "";
                if (string.IsNullOrWhiteSpace(text) && hasFallback && !reader.IsDBNull(2))
                    text = Convert.ToString(reader.GetValue(2), CultureInfo.InvariantCulture)?.Trim() ?? "";
                if (string.IsNullOrWhiteSpace(text))
                    text = "Worker #" + code.ToString(CultureInfo.InvariantCulture);
                workers.Add(new WorkerOption(code, text));
            }

            result.AddRange(workers
                .GroupBy(option => option.Code)
                .Select(group => group.First())
                .OrderBy(option => option.Label, StringComparer.CurrentCultureIgnoreCase));
        }
        catch (OleDbException)
        {
            // Keep at least "0 = None" if tblWorker is unavailable.
        }
        return result;
    }

    private static string ReadCompanyDisplayName(OleDbConnection connection, object companyUid)
    {
        try
        {
            var columns = Columns(connection, "tblCompany");
            var id = FindColumn(columns, "FedUID", "CompanyUID", "UID");
            var initials = FindColumn(columns, "Initals", "Initials");
            var name = FindColumn(columns, "Name");
            if (id is null || (initials is null && name is null))
                return "Company #" + Convert.ToString(companyUid, CultureInfo.InvariantCulture);

            var selectCols = new List<string>();
            if (initials is not null) selectCols.Add(Quote(initials));
            if (name is not null) selectCols.Add(Quote(name));

            using var command = connection.CreateCommand();
            command.CommandText = "SELECT " + string.Join(", ", selectCols)
                + " FROM [tblCompany] WHERE " + Quote(id) + " = ?";
            AddParameter(command, companyUid, typeof(int));

            using var reader = command.ExecuteReader();
            if (reader.Read())
            {
                var colIndex = 0;
                var initVal = initials is not null && !reader.IsDBNull(colIndex++)
                    ? Convert.ToString(reader.GetValue(colIndex - 1), CultureInfo.InvariantCulture)?.Trim()
                    : null;
                if (!string.IsNullOrWhiteSpace(initVal)) return initVal;

                var nameVal = name is not null && !reader.IsDBNull(colIndex)
                    ? Convert.ToString(reader.GetValue(colIndex), CultureInfo.InvariantCulture)?.Trim()
                    : null;
                if (!string.IsNullOrWhiteSpace(nameVal)) return nameVal;
            }
        }
        catch (OleDbException)
        {
            // Fallback below if tblCompany lookup fails.
        }
        return "Company #" + Convert.ToString(companyUid, CultureInfo.InvariantCulture);
    }

    public CompanyPowerData Read(object companyUid)
    {
        try
        {
            using var connection = Open();
            var columns = Columns(connection, TableName);
            var keyColumn = FindColumn(columns, "FedUID", "CompanyUID", "UID")
                ?? throw new InvalidOperationException("tblCompanyPower does not contain a FedUID key column.");

            var workers = ReadWorkerOptions(connection);
            var companyName = ReadCompanyDisplayName(connection, companyUid);

            var values = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
            var rowExists = false;

            using var command = connection.CreateCommand();
            command.CommandText = "SELECT * FROM " + Quote(TableName) + " WHERE " + Quote(keyColumn) + " = ?";
            var keyType = columns.First(c => c.Name.Equals(keyColumn, StringComparison.OrdinalIgnoreCase)).Type;
            AddParameter(command, companyUid, keyType);

            using var reader = command.ExecuteReader();
            if (reader.Read())
            {
                rowExists = true;
                for (var i = 0; i < reader.FieldCount; i++)
                {
                    var fieldName = reader.GetName(i);
                    values[fieldName] = reader.IsDBNull(i) ? null : reader.GetValue(i);
                }
            }

            return new CompanyPowerData(keyColumn, columns, values, rowExists, companyName, workers);
        }
        catch (Exception ex)
        {
            return new CompanyPowerData(
                "FedUID", [],
                new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase),
                false,
                "Company",
                [new WorkerOption(0, "None")],
                "Unable to load tblCompanyPower: " + ex.Message);
        }
    }

    public void Save(object companyUid, IReadOnlyDictionary<string, object?> values)
    {
        using var connection = Open(writable: true);
        var columns = Columns(connection, TableName);
        var keyColumn = FindColumn(columns, "FedUID", "CompanyUID", "UID")
            ?? throw new InvalidOperationException("tblCompanyPower does not contain a FedUID key column.");
        var keyColInfo = columns.First(c => c.Name.Equals(keyColumn, StringComparison.OrdinalIgnoreCase));

        bool exists;
        using (var check = connection.CreateCommand())
        {
            check.CommandText = "SELECT COUNT(*) FROM " + Quote(TableName) + " WHERE " + Quote(keyColumn) + " = ?";
            AddParameter(check, companyUid, keyColInfo.Type);
            exists = Convert.ToInt32(check.ExecuteScalar(), CultureInfo.InvariantCulture) > 0;
        }

        var writableColumns = columns
            .Where(c => !c.AutoIncrement
                && !c.Name.Equals(keyColumn, StringComparison.OrdinalIgnoreCase)
                && values.ContainsKey(c.Name))
            .ToList();

        if (exists)
        {
            if (writableColumns.Count == 0) return;
            using var update = connection.CreateCommand();
            update.CommandText = "UPDATE " + Quote(TableName) + " SET "
                + string.Join(", ", writableColumns.Select(c => Quote(c.Name) + " = ?"))
                + " WHERE " + Quote(keyColumn) + " = ?";

            foreach (var col in writableColumns)
                AddParameter(update, values[col.Name], col.Type);
            AddParameter(update, companyUid, keyColInfo.Type);
            update.ExecuteNonQuery();
        }
        else
        {
            var insertColumns = new List<WorkerSectionColumn> { keyColInfo };
            insertColumns.AddRange(writableColumns);

            using var insert = connection.CreateCommand();
            insert.CommandText = "INSERT INTO " + Quote(TableName) + " ("
                + string.Join(", ", insertColumns.Select(c => Quote(c.Name)))
                + ") VALUES ("
                + string.Join(", ", insertColumns.Select(_ => "?"))
                + ")";

            AddParameter(insert, companyUid, keyColInfo.Type);
            foreach (var col in writableColumns)
                AddParameter(insert, values[col.Name], col.Type);
            insert.ExecuteNonQuery();
        }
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
        else if (targetType == typeof(bool))
        {
            param.OleDbType = OleDbType.Boolean;
            param.Value = Convert.ToBoolean(value, CultureInfo.InvariantCulture);
        }
        else
        {
            param.Value = value;
        }
        command.Parameters.Add(param);
    }
}