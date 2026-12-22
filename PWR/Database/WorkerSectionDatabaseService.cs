using System;
using System.Collections.Generic;
using System.Data;
using System.Data.OleDb;
using System.Globalization;
using System.Linq;
using PWR.Editor;

namespace PWR.Database;

public sealed record WorkerSectionColumn(
    string Name, Type Type, bool IsKey, bool AutoIncrement, int MaxLength);

public sealed record WorkerSectionRow(object? Key,
    IReadOnlyDictionary<string, object?> Values, string Label);

public sealed record WorkerSectionData(
    WorkerSectionDefinition Section,
    string KeyColumn, string WorkerColumn,
    IReadOnlyList<WorkerSectionColumn> Columns,
    IReadOnlyList<WorkerSectionRow> Rows,
    string? Error = null)
{
    public bool Available => Error is null;

    // For tblContract in Company Mode, identifies the company/employer foreign key column.
    public string? CompanyColumn { get; init; }

    // First day of tblInfo's GameStartMonth / GameStartYear for new contracts.
    public DateTime? DefaultContractStartDate { get; init; }

    // tblContract reference labels are loaded from the selected Access database,
    // never from fabricated company, worker, brand or moveset lists.
    public IReadOnlyDictionary<string, IReadOnlyList<WorkerOption>> ReferenceOptions { get; init; }
        = new Dictionary<string, IReadOnlyList<WorkerOption>>(StringComparer.OrdinalIgnoreCase);
    public IReadOnlyDictionary<int, string> EmployerLogos { get; init; }
        = new Dictionary<int, string>();
    public IReadOnlyDictionary<int, IReadOnlyList<WorkerOption>> EmployerDivisions { get; init; }
        = new Dictionary<int, IReadOnlyList<WorkerOption>>();
    public IReadOnlyDictionary<int, IReadOnlyList<WorkerOption>> EmployerBrands { get; init; }
        = new Dictionary<int, IReadOnlyList<WorkerOption>>();
}

/// <summary>
/// Read/write adapter for worker-owned tables in the selected editable MDB.
/// Schema is inspected at runtime. No missing table or field is ever created.
/// For one-to-one tables, the row has the worker's UID. For child collections,
/// the row has an independent key and an explicit Worker or WorkerUID reference.
/// </summary>
public sealed class WorkerSectionDatabaseService
{
    private readonly string _path;

    public WorkerSectionDatabaseService(string databasePath) =>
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

    private static IReadOnlyList<WorkerOption> ReadReferences(
        OleDbConnection connection, string table,
        string[] ids, string[] labels, string[]? fallbackLabels = null)
    {
        try
        {
            var columns = Columns(connection, table);
            var id = FindColumn(columns, ids);
            var label = FindColumn(columns, labels);
            var fallback = fallbackLabels is not null ? FindColumn(columns, fallbackLabels) : null;
            if (id is null || (label is null && fallback is null)) return [];
            var primary = label ?? fallback!;
            var hasFallback = fallback is not null
                && !fallback.Equals(primary, StringComparison.OrdinalIgnoreCase);
            using var command = connection.CreateCommand();
            command.CommandText = "SELECT " + Quote(id) + ", " + Quote(primary)
                + (hasFallback ? ", " + Quote(fallback!) : "")
                + " FROM " + Quote(table) + " WHERE " + Quote(id) + " IS NOT NULL";
            using var reader = command.ExecuteReader();
            var result = new List<WorkerOption>();
            while (reader.Read())
            {
                if (reader.IsDBNull(0)) continue;
                if (!int.TryParse(Convert.ToString(reader.GetValue(0), CultureInfo.InvariantCulture),
                        NumberStyles.Integer, CultureInfo.InvariantCulture, out var code)) continue;
                var name = reader.IsDBNull(1) ? "" :
                    Convert.ToString(reader.GetValue(1), CultureInfo.CurrentCulture)?.Trim() ?? "";
                if (string.IsNullOrWhiteSpace(name) && hasFallback && !reader.IsDBNull(2))
                    name = Convert.ToString(reader.GetValue(2), CultureInfo.CurrentCulture)?.Trim() ?? "";
                if (!string.IsNullOrWhiteSpace(name))
                    result.Add(new WorkerOption(code, name));
            }
            return result.DistinctBy(option => option.Code).OrderBy(option => option.Label).ToArray();
        }
        catch (OleDbException) { return []; }
        catch (InvalidOperationException) { return []; }
    }

    private static IReadOnlyList<WorkerOption> WithNone(IReadOnlyList<WorkerOption> options) =>
        new[] { new WorkerOption(0, "None") }
            .Concat(options.Where(option => option.Code != 0))
            .ToArray();

    private static DateTime? ReadDatabaseStartDate(OleDbConnection connection)
    {
        try
        {
            var columns = Columns(connection, "tblInfo");
            var monthCol = FindColumn(columns, "GameStartMonth");
            var yearCol = FindColumn(columns, "GameStartYear");
            if (monthCol is null || yearCol is null) return null;
            using var command = connection.CreateCommand();
            command.CommandText = "SELECT TOP 1 " + Quote(monthCol) + ", " + Quote(yearCol)
                + " FROM [tblInfo]";
            using var reader = command.ExecuteReader();
            if (!reader.Read() || reader.IsDBNull(0) || reader.IsDBNull(1)) return null;
            if (!int.TryParse(Convert.ToString(reader.GetValue(0), CultureInfo.InvariantCulture),
                    NumberStyles.Integer, CultureInfo.InvariantCulture, out var month))
                return null;
            if (!int.TryParse(Convert.ToString(reader.GetValue(1), CultureInfo.InvariantCulture),
                    NumberStyles.Integer, CultureInfo.InvariantCulture, out var year))
                return null;
            if (month < 1 || month > 12 || year < 1 || year > 9999) return null;
            return new DateTime(year, month, 1);
        }
        catch (OleDbException) { return null; }
        catch (InvalidOperationException) { return null; }
    }

    private static IReadOnlyDictionary<string, IReadOnlyList<WorkerOption>> ContractReferences(
        OleDbConnection connection)
    {
        var references = new Dictionary<string, IReadOnlyList<WorkerOption>>(
            StringComparer.OrdinalIgnoreCase);
        // Contracts display company initials (e.g. DNA), falling back to full name only if initials are blank.
        var company = ReadReferences(connection, "tblCompany",
            ["FedUID", "UID", "CompanyUID"],
            ["Initals", "Initials"],
            ["Name", "CompanyName"]);
        if (company.Count == 0)
            company = ReadReferences(connection, "tblFed",
                ["FedUID", "UID"],
                ["Initals", "Initials"],
                ["Name", "FedName"]);
        if (company.Count > 0) references["Employer"] = company;
        var workers = ReadReferences(connection, "tblWorker",
            ["WorkerUID", "UID"], ["Name", "ShortName"]);
        if (workers.Count > 0) references["Employee"] = workers;
        references["Manager"] = WithNone(workers);
        var movesets = ReadReferences(connection, "tblMoveSet",
            ["UID", "MoveSetUID"], ["Record Name", "Name", "MoveSetName", "RecordName"]);
        if (movesets.Count == 0)
            movesets = ReadReferences(connection, "tblMoveset",
                ["UID", "MovesetUID"], ["Record Name", "Name", "MovesetName", "RecordName"]);
        references["Moveset"] = WithNone(movesets);
        var brand = ReadReferences(connection, "tblCompanyBrand",
            ["UID", "BrandUID"], ["BrandName", "Name"]);
        references["Brand"] = WithNone(brand);
        return references;
    }

    private static readonly string[] CompanyColumnNames =
        ["Company", "CompanyUID", "Employer", "EmployerUID", "Promotion", "PromotionUID", "Fed", "FedUID"];

    // Only offer references for columns that actually exist in this Access table.
    // Both history editors and Alter Egos use the same company and moveset
    // dictionaries as contracts, sourced from the selected database itself.
    private static IReadOnlyDictionary<string, IReadOnlyList<WorkerOption>> SectionReferences(
        OleDbConnection connection, WorkerSectionDefinition section,
        IReadOnlyList<WorkerSectionColumn> columns)
    {
        if (section.Key == "contracts") return ContractReferences(connection);
        var result = new Dictionary<string, IReadOnlyList<WorkerOption>>(
            StringComparer.OrdinalIgnoreCase);
        if (section.Key is not ("jobhistory" or "businesshistory" or "alteregos"))
            return result;
        var companies = ReadReferences(connection, "tblCompany",
            ["FedUID", "UID", "CompanyUID"], ["Name", "CompanyName", "Initals", "Initials"]);
        if (companies.Count == 0)
            companies = ReadReferences(connection, "tblFed",
                ["FedUID", "UID"], ["Name", "FedName", "Initals", "Initials"]);
        if (companies.Count > 0)
            foreach (var name in CompanyColumnNames)
                if (columns.Any(column => column.Name.Equals(name,
                        StringComparison.OrdinalIgnoreCase)))
                    result[name] = companies;
        if (section.Key == "alteregos")
        {
            // An empty Company/FedUID reference is the original database's
            // "No Restrictions" choice, not a new company or numeric code.
            foreach (var name in CompanyColumnNames)
            {
                if (columns.Any(column => column.Name.Equals(name,
                        StringComparison.OrdinalIgnoreCase)
                        && column.Type != typeof(string)))
                {
                    var choices = result.TryGetValue(name, out var existing)
                        ? existing : Array.Empty<WorkerOption>();
                    result[name] = choices.Prepend(
                        new WorkerOption(null, "No Restrictions")).ToArray();
                }
            }
            var movesets = ReadReferences(connection, "tblMoveSet",
                ["UID", "MoveSetUID"], ["Record Name", "Name", "MoveSetName", "RecordName"]);
            if (movesets.Count == 0)
                movesets = ReadReferences(connection, "tblMoveset",
                    ["UID", "MovesetUID"], ["Record Name", "Name", "MovesetName", "RecordName"]);
            if (movesets.Count > 0)
                foreach (var name in new[] { "Moveset", "MoveSet" })
                    if (columns.Any(column => column.Name.Equals(name,
                            StringComparison.OrdinalIgnoreCase)))
                        result[name] = movesets;
        }
        return result;
    }

    private static IReadOnlyDictionary<int, string> ContractEmployerLogos(
        OleDbConnection connection)
    {
        try
        {
            var columns = Columns(connection, "tblCompany");
            var id = FindColumn(columns, "FedUID", "UID", "CompanyUID");
            var picture = FindColumn(columns, "Logo", "LogoName", "Picture", "LogoFileName");
            if (id is null || picture is null) return new Dictionary<int, string>();
            using var command = connection.CreateCommand();
            command.CommandText = "SELECT " + Quote(id) + ", " + Quote(picture)
                + " FROM [tblCompany] WHERE " + Quote(id) + " IS NOT NULL";
            using var reader = command.ExecuteReader();
            var result = new Dictionary<int, string>();
            while (reader.Read())
            {
                if (reader.IsDBNull(0) || reader.IsDBNull(1)) continue;
                if (!int.TryParse(Convert.ToString(reader.GetValue(0), CultureInfo.InvariantCulture),
                        NumberStyles.Integer, CultureInfo.InvariantCulture, out var code)) continue;
                var file = Convert.ToString(reader.GetValue(1), CultureInfo.CurrentCulture);
                if (!string.IsNullOrWhiteSpace(file))
                    result[code] = file;
            }
            return result;
        }
        catch (OleDbException) { return new Dictionary<int, string>(); }
        catch (InvalidOperationException) { return new Dictionary<int, string>(); }
    }

    private static IReadOnlyDictionary<int, IReadOnlyList<WorkerOption>> ContractEmployerDivisions(
        OleDbConnection connection)
    {
        try
        {
            var columns = Columns(connection, "tblCompanyProduct");
            var id = FindColumn(columns, "FedUID", "UID", "CompanyUID", "Company");
            if (id is null) return new Dictionary<int, IReadOnlyList<WorkerOption>>();
            var slots = new List<(int Slot, string Column)>();
            for (var i = 1; i <= 10; i++)
            {
                var name = FindColumn(columns, "Division" + i.ToString(CultureInfo.InvariantCulture));
                if (name is not null) slots.Add((i, name));
            }
            if (slots.Count == 0) return new Dictionary<int, IReadOnlyList<WorkerOption>>();
            using var command = connection.CreateCommand();
            command.CommandText = "SELECT " + Quote(id) + ", "
                + string.Join(", ", slots.Select(s => Quote(s.Column)))
                + " FROM [tblCompanyProduct] WHERE " + Quote(id) + " IS NOT NULL";
            using var reader = command.ExecuteReader();
            var result = new Dictionary<int, IReadOnlyList<WorkerOption>>();
            while (reader.Read())
            {
                if (reader.IsDBNull(0)) continue;
                if (!int.TryParse(Convert.ToString(reader.GetValue(0), CultureInfo.InvariantCulture),
                        NumberStyles.Integer, CultureInfo.InvariantCulture, out var companyId))
                    continue;
                var list = new List<WorkerOption> { new WorkerOption(0, "None") };
                for (var idx = 0; idx < slots.Count; idx++)
                {
                    if (reader.IsDBNull(idx + 1)) continue;
                    var label = Convert.ToString(reader.GetValue(idx + 1), CultureInfo.CurrentCulture)?.Trim();
                    if (!string.IsNullOrWhiteSpace(label))
                        list.Add(new WorkerOption(slots[idx].Slot, label));
                }
                result[companyId] = list.ToArray();
            }
            return result;
        }
        catch (OleDbException) { return new Dictionary<int, IReadOnlyList<WorkerOption>>(); }
        catch (InvalidOperationException) { return new Dictionary<int, IReadOnlyList<WorkerOption>>(); }
    }

    private static IReadOnlyDictionary<int, IReadOnlyList<WorkerOption>> ContractEmployerBrands(
        OleDbConnection connection)
    {
        try
        {
            var columns = Columns(connection, "tblCompanyBrand");
            var brandId = FindColumn(columns, "UID", "BrandUID");
            var companyId = FindColumn(columns, "FedUID", "CompanyUID", "Company");
            var name = FindColumn(columns, "BrandName", "Name");
            if (brandId is null || companyId is null || name is null)
                return new Dictionary<int, IReadOnlyList<WorkerOption>>();
            using var command = connection.CreateCommand();
            command.CommandText = "SELECT " + Quote(companyId) + ", " + Quote(brandId) + ", " + Quote(name)
                + " FROM [tblCompanyBrand] WHERE " + Quote(companyId) + " IS NOT NULL AND "
                + Quote(brandId) + " IS NOT NULL";
            using var reader = command.ExecuteReader();
            var grouped = new Dictionary<int, List<WorkerOption>>();
            while (reader.Read())
            {
                if (reader.IsDBNull(0) || reader.IsDBNull(1)) continue;
                if (!int.TryParse(Convert.ToString(reader.GetValue(0), CultureInfo.InvariantCulture),
                        NumberStyles.Integer, CultureInfo.InvariantCulture, out var employer))
                    continue;
                if (!int.TryParse(Convert.ToString(reader.GetValue(1), CultureInfo.InvariantCulture),
                        NumberStyles.Integer, CultureInfo.InvariantCulture, out var uid) || uid == 0)
                    continue;
                var label = reader.IsDBNull(2) ? "" :
                    Convert.ToString(reader.GetValue(2), CultureInfo.CurrentCulture)?.Trim() ?? "";
                if (string.IsNullOrWhiteSpace(label)) continue;
                if (!grouped.TryGetValue(employer, out var list))
                {
                    list = [];
                    grouped[employer] = list;
                }
                list.Add(new WorkerOption(uid, label));
            }
            return grouped.ToDictionary(
                pair => pair.Key,
                pair => (IReadOnlyList<WorkerOption>)WithNone(
                    pair.Value.DistinctBy(o => o.Code).OrderBy(o => o.Label).ToArray()));
        }
        catch (OleDbException) { return new Dictionary<int, IReadOnlyList<WorkerOption>>(); }
        catch (InvalidOperationException) { return new Dictionary<int, IReadOnlyList<WorkerOption>>(); }
    }

    /// <summary>
    /// Resolve the two verified tblAlternative identity layouts without confusing
    /// the alter ego record's primary key with its parent worker reference.
    /// Original: WorkerUID = record key, Worker = parent worker.
    /// Renamed: UID = record key, WorkerUID = parent worker.
    /// No database schema change is performed.
    /// </summary>
    public static (string WorkerColumn, string KeyColumn)? ResolveAlterEgoIdentityColumns(
        IReadOnlyList<WorkerSectionColumn> columns)
    {
        var uid = FindColumn(columns, "UID");
        var workerUid = FindColumn(columns, "WorkerUID");
        var worker = FindColumn(columns, "Worker");

        if (uid is not null && workerUid is not null)
            return (workerUid, uid);

        if (uid is null && workerUid is not null && worker is not null)
            return (worker, workerUid);

        return null;
    }

    public WorkerSectionData Read(WorkerSectionDefinition section, object workerUid, bool companyMode = false)
    {
        ArgumentNullException.ThrowIfNull(workerUid);
        using var connection = Open();
        List<WorkerSectionColumn> columns;
        try
        {
            columns = Columns(connection, section.Table);
        }
        catch (OleDbException)
        {
            return new WorkerSectionData(section, "", "", [], [],
                section.Label + " is unavailable because " + section.Table + " is not in the selected database.");
        }
        // tblAlternative's original record key was named WorkerUID while its
        // parent-worker reference was Worker. Generic field-name priority
        // mistakenly selected the record key as the foreign key.
        var alterEgoIdentity = section.Key.Equals("alteregos", StringComparison.OrdinalIgnoreCase)
            ? ResolveAlterEgoIdentityColumns(columns) : null;
        var contracts = section.Key.Equals("contracts", StringComparison.OrdinalIgnoreCase);
        // tblContract has both Employee (worker foreign key) and Wrestler
        // (a Yes/No role flag). Never mistake the Wrestler checkbox for the key.
        string? foreignKey = alterEgoIdentity?.WorkerColumn
            ?? (contracts
                ? FindColumn(columns, "Employee", "WorkerUID", "WorkerID", "WorkerId")
                : section.MultipleRecords
                    ? FindColumn(columns, "WorkerUID", "Worker", "WorkerID", "WorkerId", "Wrestler")
                    : companyMode
                        ? FindColumn(columns, "FedUID", "CompanyUID", "WorkerUID", "UID", "WorkerID")
                        : FindColumn(columns, "WorkerUID", "UID", "WorkerID"));
        if (foreignKey is null)
            return new WorkerSectionData(section, "", "", columns, [],
                section.Table + " has no verified worker identity column. No records were changed.");

        string? companyColumn = contracts ? FindColumn(columns, CompanyColumnNames) : null;
        if (companyMode && contracts && companyColumn is null)
            return new WorkerSectionData(section, "", foreignKey, columns, [],
                section.Table + " has no verified company identity column. No records were changed.");

        var filterColumn = companyMode && contracts ? companyColumn! : foreignKey;

        string? rowKey = alterEgoIdentity?.KeyColumn
            ?? (section.MultipleRecords
                ? FindColumn(columns.Where(c =>
                        !c.Name.Equals(foreignKey, StringComparison.OrdinalIgnoreCase)
                        && (companyColumn is null || !c.Name.Equals(companyColumn, StringComparison.OrdinalIgnoreCase))),
                    "UID", "RecordUID", "AlternativeUID", "ContractUID", "AttributeUID")
                    ?? columns.FirstOrDefault(c => c.IsKey &&
                        !c.Name.Equals(foreignKey, StringComparison.OrdinalIgnoreCase)
                        && (companyColumn is null || !c.Name.Equals(companyColumn, StringComparison.OrdinalIgnoreCase)))?.Name
                : FindColumn(columns, foreignKey));
        if (section.Key.Equals("attributes", StringComparison.OrdinalIgnoreCase))
        {
            // The actual Access schema is UID, WorkerUID, Attribute, Hidden,
            // Permanent and Strutter. UID identifies the assignment.
            rowKey = FindColumn(columns, "UID");
            if (rowKey is null || !columns.Any(c =>
                    c.Name.Equals("Attribute", StringComparison.OrdinalIgnoreCase)))
                return new WorkerSectionData(section, "", foreignKey, columns, [],
                    "tblAttribute must contain UID and Attribute. Detected columns: "
                    + string.Join(", ", columns.Select(c => c.Name)));
        }
        if (rowKey is null)
            return new WorkerSectionData(section, "", foreignKey, columns, [],
                section.Table + " has no verified record key. Detected columns: "
                + string.Join(", ", columns.Select(c => c.Name)));

        var records = new List<WorkerSectionRow>();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT * FROM " + Quote(section.Table)
            + " WHERE " + Quote(filterColumn) + "=?";
        command.Parameters.AddWithValue("@owner", workerUid);
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            var values = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
            for (var i = 0; i < reader.FieldCount; i++)
                values.Add(reader.GetName(i), reader.IsDBNull(i) ? null : reader.GetValue(i));
            var key = values.GetValueOrDefault(rowKey);
            var label = new[] { "RecordName", "Name", "AltName", "Title", "EmployerInitials" }
                .Select(name => values.GetValueOrDefault(name))
                .Select(value => Convert.ToString(value, CultureInfo.CurrentCulture))
                .FirstOrDefault(value => !string.IsNullOrWhiteSpace(value))
                ?? section.Label + " #" + Convert.ToString(key, CultureInfo.InvariantCulture);
            if (section.Key.Equals("attributes", StringComparison.OrdinalIgnoreCase)
                && values.TryGetValue("Attribute", out var rawAttribute)
                && int.TryParse(Convert.ToString(rawAttribute, CultureInfo.InvariantCulture),
                    out var attributeCode)
                && PWR.Gameplay.Attributes.WorkerAttributeRegistry.Definitions.TryGetValue(
                    attributeCode, out var attributeDefinition))
                label = attributeDefinition.Name;
            records.Add(new WorkerSectionRow(key, values, label));
        }
        var references = SectionReferences(connection, section, columns);
        if (section.Key is "jobhistory" or "businesshistory")
        {
            var employmentCodes = section.Key == "jobhistory"
                ? WorkerDropdownCatalog.JobHistory : WorkerDropdownCatalog.BusinessHistory;
            records = records.Select(row =>
            {
                var employerColumn = CompanyColumnNames
                    .FirstOrDefault(name => row.Values.TryGetValue(name, out var value)
                        && value is not null);
                if (employerColumn is null) return row;
                var raw = row.Values[employerColumn];
                if (!int.TryParse(Convert.ToString(raw, CultureInfo.InvariantCulture),
                        out var companyCode)) return row;
                if (!references.TryGetValue(employerColumn, out var companies))
                    return row;
                var employerName = companies.FirstOrDefault(item => item.Code == companyCode)?.Label;
                if (string.IsNullOrWhiteSpace(employerName)) return row;
                var typeName = row.Values.TryGetValue("EmploymentType", out var kind)
                    && int.TryParse(Convert.ToString(kind, CultureInfo.InvariantCulture),
                        out var code) ? employmentCodes.Label(code) : "";
                return row with
                {
                    Label = string.IsNullOrEmpty(typeName)
                    ? employerName : employerName + " | " + typeName
                };
            }).ToList();
        }
        return new WorkerSectionData(section, rowKey, foreignKey, columns, records)
        {
            CompanyColumn = companyColumn,
            DefaultContractStartDate = contracts ? ReadDatabaseStartDate(connection) : null,
            ReferenceOptions = references,
            EmployerLogos = contracts ? ContractEmployerLogos(connection) :
                new Dictionary<int, string>(),
            EmployerDivisions = contracts ? ContractEmployerDivisions(connection) :
                new Dictionary<int, IReadOnlyList<WorkerOption>>(),
            EmployerBrands = contracts ? ContractEmployerBrands(connection) :
                new Dictionary<int, IReadOnlyList<WorkerOption>>()
        };
    }

    private static object ConvertInput(object? input, WorkerSectionColumn column)
    {
        if (input is null) return DBNull.Value;
        if (input is bool flag)
        {
            if (column.Type == typeof(bool)) return flag;
            if (column.Type == typeof(string)) return flag ? "Yes" : "No";
            return Convert.ChangeType(flag ? 1 : 0, column.Type, CultureInfo.InvariantCulture);
        }
        var text = Convert.ToString(input, CultureInfo.InvariantCulture)?.Trim() ?? "";
        if (text.Length == 0) return DBNull.Value;
        if (column.Type == typeof(string))
        {
            if (column.MaxLength > 0 && text.Length > column.MaxLength)
                throw new ArgumentException(column.Name + " must not exceed "
                    + column.MaxLength.ToString(CultureInfo.InvariantCulture) + " characters.");
            return text;
        }
        try
        {
            if (column.Type == typeof(DateTime))
            {
                if (!DateTime.TryParse(text, CultureInfo.CurrentCulture, DateTimeStyles.None, out var date))
                    throw new FormatException();
                return date;
            }
            if (column.Type == typeof(Guid)) return Guid.Parse(text);
            if (column.Type == typeof(bool))
            {
                if (bool.TryParse(text, out var yes)) return yes;
                if (text is "1" or "0") return text == "1";
                throw new FormatException();
            }
            return Convert.ChangeType(text, column.Type, CultureInfo.InvariantCulture);
        }
        catch (Exception ex) when (ex is FormatException or OverflowException or InvalidCastException)
        {
            throw new ArgumentException("Enter a valid value for " + column.Name + ".", ex);
        }
    }

    private static OleDbCommand Command(
        OleDbConnection connection, OleDbTransaction transaction,
        string sql, IEnumerable<object?> parameters)
    {
        var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = sql;
        foreach (var value in parameters)
            command.Parameters.AddWithValue("@p", value ?? DBNull.Value);
        return command;
    }

    public object Save(WorkerSectionData schema, object workerUid, object? rowKey,
        IReadOnlyDictionary<string, object> edits, object? companyUid = null)
    {
        if (!schema.Available) throw new InvalidOperationException(schema.Error);
        var isCompanyContract = companyUid is not null
            && !string.IsNullOrWhiteSpace(schema.CompanyColumn);
        using var connection = Open(writable: true);
        var columns = Columns(connection, schema.Section.Table);
        var workerColumn = columns.FirstOrDefault(c =>
            c.Name.Equals(schema.WorkerColumn, StringComparison.OrdinalIgnoreCase));
        var keyColumn = columns.FirstOrDefault(c =>
            c.Name.Equals(schema.KeyColumn, StringComparison.OrdinalIgnoreCase));
        var companyColumn = isCompanyContract
            ? columns.FirstOrDefault(c =>
                c.Name.Equals(schema.CompanyColumn!, StringComparison.OrdinalIgnoreCase))
            : null;
        if (workerColumn is null || keyColumn is null || (isCompanyContract && companyColumn is null))
            throw new InvalidOperationException("The worker table schema changed. Reopen this section.");
        var allowed = columns.Where(column => !column.IsKey && !column.AutoIncrement
            && !column.Name.Equals(schema.WorkerColumn, StringComparison.OrdinalIgnoreCase)
            && !column.Name.Equals(schema.KeyColumn, StringComparison.OrdinalIgnoreCase)
            && (!isCompanyContract || !column.Name.Equals(schema.CompanyColumn!, StringComparison.OrdinalIgnoreCase)))
            .ToDictionary(c => c.Name, StringComparer.OrdinalIgnoreCase);
        var changes = edits
            .Where(pair => !isCompanyContract
                || !pair.Key.Equals(schema.CompanyColumn!, StringComparison.OrdinalIgnoreCase))
            .Select(pair =>
            {
                if (!allowed.TryGetValue(pair.Key, out var column))
                    throw new InvalidOperationException("This field cannot be edited: " + pair.Key);
                return (Column: column, Value: ConvertInput(pair.Value, column));
            }).ToList();

        using var transaction = connection.BeginTransaction();
        try
        {
            if (rowKey is not null)
            {
                if (isCompanyContract)
                {
                    var updateFields = new List<(WorkerSectionColumn Column, object Value)>
                    {
                        (workerColumn, ConvertInput(workerUid, workerColumn))
                    };
                    updateFields.AddRange(changes);
                    using var update = Command(connection, transaction,
                        "UPDATE " + Quote(schema.Section.Table) + " SET "
                        + string.Join(", ", updateFields.Select(p => Quote(p.Column.Name) + "=?"))
                        + " WHERE " + Quote(schema.KeyColumn) + "=? AND "
                        + Quote(schema.CompanyColumn!) + "=?",
                        updateFields.Select(p => (object?)p.Value)
                            .Concat([rowKey, ConvertInput(companyUid, companyColumn!)]));
                    if (update.ExecuteNonQuery() != 1)
                        throw new InvalidOperationException("The selected contract record could not be updated.");
                }
                else if (changes.Count > 0)
                {
                    using var update = Command(connection, transaction,
                        "UPDATE " + Quote(schema.Section.Table) + " SET "
                        + string.Join(", ", changes.Select(p => Quote(p.Column.Name) + "=?"))
                        + " WHERE " + Quote(schema.KeyColumn) + "=? AND "
                        + Quote(schema.WorkerColumn) + "=?",
                        changes.Select(p => (object?)p.Value).Concat([rowKey, workerUid]));
                    if (update.ExecuteNonQuery() != 1)
                        throw new InvalidOperationException("The selected worker record could not be updated.");
                }
                transaction.Commit();
                return rowKey;
            }

            var insertColumns = new List<string> { schema.WorkerColumn };
            var insertValues = new List<object?>
            {
                isCompanyContract ? ConvertInput(workerUid, workerColumn) : workerUid
            };
            if (isCompanyContract)
            {
                insertColumns.Add(schema.CompanyColumn!);
                insertValues.Add(ConvertInput(companyUid, companyColumn!));
            }
            var key = keyColumn;

            if (!schema.Section.MultipleRecords)
            {
                if (key.AutoIncrement && key.Name.Equals(schema.WorkerColumn,
                    StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException(
                        "This worker table uses an automatic shared identity. A missing row cannot be created safely.");
                // Shared one-to-one records are linked to the current worker.
                rowKey = workerUid;
            }
            else if (!key.AutoIncrement)
            {
                // Access Number fields may be exposed as Decimal/Double rather than Int32.
                // These are valid UID storage types provided the generated key is integral.
                if (key.Type != typeof(int) && key.Type != typeof(long)
                    && key.Type != typeof(short) && key.Type != typeof(byte)
                    && key.Type != typeof(decimal) && key.Type != typeof(double)
                    && key.Type != typeof(float))
                    throw new InvalidOperationException("No approved record key generator for "
                        + key.Name + " (detected type " + key.Type.Name + ").");
                using var maxCommand = Command(connection, transaction,
                    "SELECT MAX(" + Quote(schema.KeyColumn) + ") FROM " + Quote(schema.Section.Table), []);
                var max = maxCommand.ExecuteScalar();
                var number = max is null or DBNull ? 1L :
                    checked(Convert.ToInt64(max, CultureInfo.InvariantCulture) + 1L);
                rowKey = Convert.ChangeType(number, key.Type, CultureInfo.InvariantCulture);
                insertColumns.Add(key.Name);
                insertValues.Add(rowKey);
            }

            foreach (var pair in changes)
            {
                insertColumns.Add(pair.Column.Name);
                insertValues.Add(pair.Value);
            }
            using var insert = Command(connection, transaction,
                "INSERT INTO " + Quote(schema.Section.Table) + " ("
                + string.Join(", ", insertColumns.Select(Quote))
                + ") VALUES (" + string.Join(", ", insertColumns.Select(_ => "?")) + ")",
                insertValues);
            if (insert.ExecuteNonQuery() != 1)
                throw new InvalidOperationException("The worker record could not be created.");
            if (schema.Section.MultipleRecords && key.AutoIncrement)
            {
                using var identity = Command(connection, transaction, "SELECT @@IDENTITY", []);
                rowKey = Convert.ChangeType(identity.ExecuteScalar()
                    ?? throw new InvalidOperationException("No record identity was returned."),
                    key.Type, CultureInfo.InvariantCulture);
            }
            transaction.Commit();
            return rowKey ?? throw new InvalidOperationException("No worker record key was returned.");
        }
        catch
        {
            transaction.Rollback();
            throw;
        }
    }

    public void SaveAttributeDraft(WorkerSectionData schema, object workerUid,
        IReadOnlyList<(object? Key, int Code, bool Hidden, bool Permanent)> draft)
    {
        if (!schema.Available || schema.Section.Key != "attributes")
            throw new InvalidOperationException("Attributes are unavailable.");
        if (draft.Select(item => item.Code).Distinct().Count() != draft.Count)
            throw new InvalidOperationException("Duplicate attributes are not permitted.");
        for (var i = 0; i < draft.Count; i++)
            for (var j = i + 1; j < draft.Count; j++)
                if (PWR.Gameplay.Attributes.WorkerAttributeRegistry.Incompatible(
                        draft[i].Code, draft[j].Code))
                    throw new InvalidOperationException("Conflicting attributes cannot be saved.");
        using var connection = Open(writable: true);
        var columns = Columns(connection, schema.Section.Table);
        var key = columns.First(c => c.Name.Equals(schema.KeyColumn, StringComparison.OrdinalIgnoreCase));
        using var transaction = connection.BeginTransaction();
        try
        {
            var retainedKeys = draft.Where(d => d.Key is not null
                && !Convert.ToString(d.Key, CultureInfo.InvariantCulture)!.StartsWith("pending:",
                    StringComparison.Ordinal)).Select(d => d.Key).ToArray();
            using (var existing = Command(connection, transaction,
                "SELECT " + Quote(schema.KeyColumn) + " FROM " + Quote(schema.Section.Table)
                + " WHERE " + Quote(schema.WorkerColumn) + "=?", [workerUid]))
            using (var reader = existing.ExecuteReader())
            {
                var removed = new List<object>();
                while (reader.Read())
                {
                    var value = reader.GetValue(0);
                    if (!retainedKeys.Any(k => Equals(Convert.ToString(k, CultureInfo.InvariantCulture),
                        Convert.ToString(value, CultureInfo.InvariantCulture))))
                        removed.Add(value);
                }
                reader.Close();
                foreach (var value in removed)
                {
                    using var delete = Command(connection, transaction,
                        "DELETE FROM " + Quote(schema.Section.Table) + " WHERE "
                        + Quote(schema.KeyColumn) + "=? AND " + Quote(schema.WorkerColumn) + "=?",
                        [value, workerUid]);
                    delete.ExecuteNonQuery();
                }
            }
            long next = 1;
            if (!key.AutoIncrement)
            {
                using var max = Command(connection, transaction,
                    "SELECT MAX(" + Quote(schema.KeyColumn) + ") FROM "
                    + Quote(schema.Section.Table), []);
                var value = max.ExecuteScalar();
                next = value is null or DBNull ? 1 :
                    checked(Convert.ToInt64(value, CultureInfo.InvariantCulture) + 1);
            }
            foreach (var item in draft)
            {
                if (item.Key is not null &&
                    !Convert.ToString(item.Key, CultureInfo.InvariantCulture)!.StartsWith(
                        "pending:", StringComparison.Ordinal))
                {
                    var updates = new List<string> { Quote("Attribute") + "=?" };
                    var parameters = new List<object?> { item.Code };
                    foreach (var (name, value) in new[] { ("Hidden", (object)item.Hidden),
                        ("Permanent", (object)item.Permanent) })
                        if (columns.Any(c => c.Name.Equals(name, StringComparison.OrdinalIgnoreCase)))
                        {
                            updates.Add(Quote(name) + "=?");
                            parameters.Add(value);
                        }
                    parameters.Add(item.Key);
                    parameters.Add(workerUid);
                    using var update = Command(connection, transaction,
                        "UPDATE " + Quote(schema.Section.Table) + " SET "
                        + string.Join(", ", updates) + " WHERE " + Quote(schema.KeyColumn)
                        + "=? AND " + Quote(schema.WorkerColumn) + "=?", parameters);
                    if (update.ExecuteNonQuery() != 1)
                        throw new InvalidOperationException("Could not update saved attribute.");
                    continue;
                }
                if (!PWR.Gameplay.Attributes.WorkerAttributeRegistry.Definitions.TryGetValue(
                        item.Code, out var definition))
                    throw new InvalidOperationException("Unknown attribute " + item.Code);
                var names = new List<string> { schema.WorkerColumn, "Attribute" };
                var values = new List<object?> { workerUid, item.Code };
                if (!key.AutoIncrement)
                {
                    names.Add(key.Name);
                    values.Add(Convert.ChangeType(next++, key.Type, CultureInfo.InvariantCulture));
                }
                foreach (var (name, value) in new[] { ("Attribute Name", (object)definition.Name),
                    ("Hidden", (object)item.Hidden), ("Permanent", (object)item.Permanent) })
                    if (columns.Any(c => c.Name.Equals(name, StringComparison.OrdinalIgnoreCase)))
                    {
                        names.Add(name);
                        values.Add(value);
                    }
                using var insert = Command(connection, transaction,
                    "INSERT INTO " + Quote(schema.Section.Table) + " ("
                    + string.Join(", ", names.Select(Quote)) + ") VALUES ("
                    + string.Join(", ", names.Select(_ => "?")) + ")", values);
                if (insert.ExecuteNonQuery() != 1)
                    throw new InvalidOperationException("Could not save attribute.");
            }
            transaction.Commit();
        }
        catch
        {
            transaction.Rollback();
            throw;
        }
    }

    public object AssignAttribute(WorkerSectionData schema, object workerUid, int attributeCode,
        bool hidden, bool permanent)
    {
        if (!schema.Available || !schema.Section.Key.Equals("attributes", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("The attributes table is not available.");
        if (!PWR.Gameplay.Attributes.WorkerAttributeRegistry.Definitions.TryGetValue(
                attributeCode, out var incoming))
            throw new ArgumentException("Unrecognized attribute code.");
        using var connection = Open(writable: true);
        var columns = Columns(connection, schema.Section.Table);
        var attributeColumn = columns.FirstOrDefault(c => c.Name.Equals("Attribute", StringComparison.OrdinalIgnoreCase))
            ?? throw new InvalidOperationException("Missing Attribute column.");
        var key = columns.First(c => c.Name.Equals(schema.KeyColumn, StringComparison.OrdinalIgnoreCase));
        using var transaction = connection.BeginTransaction();
        try
        {
            var conflicts = new List<object>();
            using (var select = Command(connection, transaction,
                "SELECT " + Quote(schema.KeyColumn) + ", " + Quote(attributeColumn.Name)
                + " FROM " + Quote(schema.Section.Table) + " WHERE "
                + Quote(schema.WorkerColumn) + "=?", [workerUid]))
            using (var reader = select.ExecuteReader())
            {
                while (reader.Read())
                {
                    var existing = Convert.ToInt32(reader.GetValue(1), CultureInfo.InvariantCulture);
                    if (existing == attributeCode)
                        throw new InvalidOperationException(incoming.Name + " is already assigned.");
                    if (PWR.Gameplay.Attributes.WorkerAttributeRegistry.Definitions.TryGetValue(
                            existing, out _) &&
                        PWR.Gameplay.Attributes.WorkerAttributeRegistry.Incompatible(existing, attributeCode))
                        conflicts.Add(reader.GetValue(0));
                }
            }
            // The editor may replace conflicting assignments, including permanent ones.
            // Perform replacement and insertion in one transaction to avoid partial saves.
            foreach (var conflictingKey in conflicts)
            {
                using var delete = Command(connection, transaction,
                    "DELETE FROM " + Quote(schema.Section.Table) + " WHERE "
                    + Quote(schema.KeyColumn) + "=? AND " + Quote(schema.WorkerColumn) + "=?",
                    [conflictingKey, workerUid]);
                if (delete.ExecuteNonQuery() != 1)
                    throw new InvalidOperationException("Could not replace a conflicting attribute.");
            }
            var names = new List<string> { schema.WorkerColumn, attributeColumn.Name };
            var values = new List<object?> { workerUid, attributeCode };
            if (!key.AutoIncrement)
            {
                if (key.Type != typeof(int) && key.Type != typeof(long)
                    && key.Type != typeof(short) && key.Type != typeof(byte)
                    && key.Type != typeof(decimal) && key.Type != typeof(double)
                    && key.Type != typeof(float))
                    throw new InvalidOperationException("UID must be numeric.");
                using var maxCommand = Command(connection, transaction,
                    "SELECT MAX(" + Quote(schema.KeyColumn) + ") FROM " + Quote(schema.Section.Table), []);
                var max = maxCommand.ExecuteScalar();
                var next = max is null or DBNull ? 1L :
                    checked(Convert.ToInt64(max, CultureInfo.InvariantCulture) + 1L);
                names.Add(key.Name);
                values.Add(Convert.ChangeType(next, key.Type, CultureInfo.InvariantCulture));
            }
            foreach (var (name, value) in new[] { ("Attribute Name", (object)incoming.Name),
                ("Hidden", (object)hidden), ("Permanent", (object)permanent) })
                if (columns.Any(c => c.Name.Equals(name, StringComparison.OrdinalIgnoreCase)))
                {
                    names.Add(name);
                    values.Add(value);
                }
            using (var insert = Command(connection, transaction,
                "INSERT INTO " + Quote(schema.Section.Table) + " ("
                + string.Join(", ", names.Select(Quote)) + ") VALUES ("
                + string.Join(", ", names.Select(_ => "?")) + ")", values))
                if (insert.ExecuteNonQuery() != 1)
                    throw new InvalidOperationException("Attribute insertion failed.");
            object result;
            if (key.AutoIncrement)
            {
                using var identity = Command(connection, transaction, "SELECT @@IDENTITY", []);
                result = identity.ExecuteScalar()
                    ?? throw new InvalidOperationException("Missing inserted UID.");
            }
            else result = values[names.IndexOf(key.Name)]!;
            transaction.Commit();
            return result;
        }
        catch
        {
            transaction.Rollback();
            throw;
        }
    }

    public void Delete(WorkerSectionData schema, object workerUid, object rowKey, bool companyMode = false)
    {
        if (!schema.Available) throw new InvalidOperationException(schema.Error);
        if (!schema.Section.MultipleRecords)
            throw new InvalidOperationException("The worker's shared section row cannot be deleted.");
        var ownerColumn = companyMode && !string.IsNullOrWhiteSpace(schema.CompanyColumn)
            ? schema.CompanyColumn!
            : schema.WorkerColumn;
        using var connection = Open(writable: true);
        using var transaction = connection.BeginTransaction();
        try
        {
            using var command = Command(connection, transaction,
                "DELETE FROM " + Quote(schema.Section.Table) + " WHERE "
                + Quote(schema.KeyColumn) + "=? AND " + Quote(ownerColumn) + "=?",
                [rowKey, workerUid]);
            if (command.ExecuteNonQuery() != 1)
                throw new InvalidOperationException("The selected record could not be deleted.");
            transaction.Commit();
        }
        catch
        {
            transaction.Rollback();
            throw;
        }
    }
}