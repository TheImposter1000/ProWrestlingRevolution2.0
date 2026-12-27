using System;
using System.Collections.Generic;
using System.Data;
using System.Data.OleDb;
using System.Globalization;
using System.Linq;

namespace PWR.Database;

/// <summary>
/// Database Details belongs to the selected editable MDB. Inspect the installed
/// tables and named columns instead of assuming one historical table layout.
/// All supported layouts have one metadata row per participating table.
/// No table or column is created, dropped or migrated by this adapter.
/// </summary>
public static class DatabaseDetailsStorage
{
    public sealed record TableFields(string Table, IReadOnlyList<string> Columns);
    public sealed record Snapshot(IReadOnlyDictionary<string, object?> Values,
        IReadOnlyDictionary<string, bool> Exists, IReadOnlyList<TableFields> Layout);

    public static IReadOnlyList<string> IdentityColumns { get; } = Array.AsReadOnly(new[]
    {
        "DatabaseTitle", "Description", "Version", "Author", "PictureFolder",
        "GameStartMonth", "GameStartYear", "RestrictedAreas", "StartDataVariance",
        "PPVRatingUnit", "TVRatingUnit", "BackgroundLogos", "DefaultBackdrop", "CelebrityGeneration"
    });

    public static IReadOnlyList<(string Prefix, string DisplayName, bool DefaultActive)> AreaDefinitions { get; } =
        Array.AsReadOnly(new (string Prefix, string DisplayName, bool DefaultActive)[]
        {
            ("USA", "USA", true), ("Canada", "Canada", true), ("Mexico", "Mexico", true),
            ("BritishIsles", "British Isles", true), ("Europe", "Europe", true),
            ("Japan", "Japan", true), ("India", "India", true), ("Oceania", "Oceania", true),
            ("SouthAmerica", "South America", false), ("Africa", "Africa", false),
            ("ContinentalAsia", "Continental Asia", false)
        });

    public static IReadOnlyList<string> AreaPrefixes { get; } =
        Array.AsReadOnly(AreaDefinitions.Select(area => area.Prefix).ToArray());

    public static IReadOnlyList<string> Columns { get; } = Array.AsReadOnly(
        IdentityColumns.Concat(AreaPrefixes.Select(p => p + "AreaStatus"))
        .Concat(AreaPrefixes.SelectMany(p => new[] {
            p + "IndustryLevel", p + "EconomyLevel", p + "MensIndyShows", p + "WomensIndyShows"
        })).ToArray());

    public static IReadOnlyList<TableFields> ResolveLayout(
        IReadOnlyDictionary<string, IReadOnlyCollection<string>> schema)
    {
        var tables = new Dictionary<string, IReadOnlyCollection<string>>(schema, StringComparer.OrdinalIgnoreCase);
        bool Has(string table, string column) => tables.TryGetValue(table, out var fields) &&
            fields.Contains(column, StringComparer.OrdinalIgnoreCase);

        IReadOnlyList<TableFields> Single(string table)
        {
            var missing = Columns.Where(c => !Has(table, c)).ToArray();
            if (missing.Length != 0)
                throw new InvalidOperationException($"Database Details table {table} is missing: {string.Join(", ", missing)}.");
            return [new TableFields(table, Columns)];
        }

        // Current 69-column PWR schema takes priority.
        if (tables.ContainsKey("tblDatabaseInfo")) return Single("tblDatabaseInfo");

        // Earlier PWR schemas stored the identity and game area values separately.
        // Accept the wide singleton-table layout only when every named field exists.
        if (tables.ContainsKey("tblInfo") && tables.ContainsKey("tblGameAreaStatus"))
        {
            var info = new List<string>();
            var areas = new List<string>();
            var missing = new List<string>();
            foreach (var column in Columns)
            {
                var preferInfo = IdentityColumns.Contains(column);
                var first = preferInfo ? "tblInfo" : "tblGameAreaStatus";
                var second = preferInfo ? "tblGameAreaStatus" : "tblInfo";
                var owner = Has(first, column) ? first : Has(second, column) ? second : null;
                if (owner == "tblInfo") info.Add(column);
                else if (owner == "tblGameAreaStatus") areas.Add(column);
                else missing.Add(column);
            }
            if (missing.Count > 0)
                throw new InvalidOperationException("Database Details split schema is missing named fields: " +
                    string.Join(", ", missing) + ". No data was changed.");
            return new[] { new TableFields("tblInfo", info.AsReadOnly()), new TableFields("tblGameAreaStatus", areas.AsReadOnly()) }
                .Where(t => t.Columns.Count > 0).ToArray();
        }

        if (tables.ContainsKey("tblDatabaseDetails")) return Single("tblDatabaseDetails");
        if (tables.ContainsKey("tblInfo")) return Single("tblInfo");
        throw new InvalidOperationException("No supported Database Details table exists in the selected MDB.");
    }

    private static string Quote(string name) => "[" + name.Replace("]", "]]") + "]";

    private static Dictionary<string, IReadOnlyCollection<string>> Inspect(OleDbConnection connection)
    {
        var result = new Dictionary<string, IReadOnlyCollection<string>>(StringComparer.OrdinalIgnoreCase);
        using var schema = connection.GetSchema("Tables");
        foreach (DataRow row in schema.Rows)
        {
            var name = Convert.ToString(row["TABLE_NAME"]) ?? "";
            if (!new[] { "tblDatabaseInfo", "tblDatabaseDetails", "tblInfo", "tblGameAreaStatus" }
                .Contains(name, StringComparer.OrdinalIgnoreCase)) continue;
            using var cmd = connection.CreateCommand();
            cmd.CommandText = "SELECT * FROM " + Quote(name) + " WHERE 1=0";
            using var reader = cmd.ExecuteReader(CommandBehavior.SchemaOnly);
            result[name] = Enumerable.Range(0, reader.FieldCount).Select(reader.GetName).ToArray();
        }
        return result;
    }

    public static Snapshot Read(OleDbConnection connection)
    {
        var layout = ResolveLayout(Inspect(connection));
        var values = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
        var exists = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
        foreach (var part in layout)
        {
            using var cmd = connection.CreateCommand();
            cmd.CommandText = "SELECT " + string.Join(", ", part.Columns.Select(Quote)) + " FROM " + Quote(part.Table);
            using var reader = cmd.ExecuteReader();
            exists[part.Table] = reader.Read();
            if (!exists[part.Table]) continue;
            for (int i = 0; i < part.Columns.Count; i++)
                values[part.Columns[i]] = reader.IsDBNull(i) ? null : reader.GetValue(i);
            if (reader.Read())
                throw new InvalidOperationException($"Database Details requires a single row in {part.Table}; multiple rows were found. No data was changed.");
        }
        return new Snapshot(values, exists, layout);
    }

    public static void Save(OleDbConnection connection, Snapshot original, IReadOnlyDictionary<string, object?> values)
    {
        var layout = ResolveLayout(Inspect(connection));
        if (!layout.Select(t => t.Table + ":" + string.Join(",", t.Columns))
            .SequenceEqual(original.Layout.Select(t => t.Table + ":" + string.Join(",", t.Columns)), StringComparer.OrdinalIgnoreCase))
            throw new InvalidOperationException("Database Details schema changed. Reopen the editor before saving.");

        using var tx = connection.BeginTransaction();
        try
        {
            foreach (var part in layout)
            {
                using (var count = connection.CreateCommand())
                {
                    count.Transaction = tx;
                    count.CommandText = "SELECT COUNT(*) FROM " + Quote(part.Table);
                    var rows = Convert.ToInt32(count.ExecuteScalar(), CultureInfo.InvariantCulture);
                    if (rows != (original.Exists[part.Table] ? 1 : 0))
                        throw new InvalidOperationException($"Database Details rows in {part.Table} changed. Reopen the editor before saving.");
                }
                var existing = original.Exists[part.Table];
                // Update only changed values; keep null and unknown values that the user did not change.
                var columns = existing ? part.Columns.Where(values.ContainsKey).ToArray() : part.Columns.ToArray();
                if (columns.Length == 0) continue;
                // Older MDBs store logical flags as Byte values (0/1); newer ones
                // may use Access Yes/No. Inspect the actual column type before binding.
                var types = new Dictionary<string, Type>(StringComparer.OrdinalIgnoreCase);
                using (var typeCommand = connection.CreateCommand())
                {
                    typeCommand.Transaction = tx;
                    typeCommand.CommandText = "SELECT " + string.Join(", ", columns.Select(Quote)) +
                        " FROM " + Quote(part.Table) + " WHERE 1=0";
                    using var reader = typeCommand.ExecuteReader(CommandBehavior.SchemaOnly);
                    for (int i = 0; i < reader.FieldCount; i++)
                        types[reader.GetName(i)] = reader.GetFieldType(i);
                }
                using var cmd = connection.CreateCommand();
                cmd.Transaction = tx;
                cmd.CommandText = existing
                    ? "UPDATE " + Quote(part.Table) + " SET " + string.Join(", ", columns.Select(c => Quote(c) + " = ?"))
                    : "INSERT INTO " + Quote(part.Table) + " (" + string.Join(", ", columns.Select(Quote)) +
                        ") VALUES (" + string.Join(", ", columns.Select(_ => "?")) + ")";
                for (var i = 0; i < columns.Length; i++)
                    cmd.Parameters.AddWithValue("@p" + i,
                        ToStorageValue(values.TryGetValue(columns[i], out var value) ? value : null, types[columns[i]]));
                if (cmd.ExecuteNonQuery() != 1)
                    throw new InvalidOperationException($"Database Details could not save exactly one row in {part.Table}.");
            }
            tx.Commit();
        }
        catch
        {
            tx.Rollback();
            throw;
        }
    }

    public static object ToStorageValue(object? value, Type columnType)
    {
        if (value is null) return DBNull.Value;
        if (value is bool flag)
        {
            // Convert explicitly: Access true can otherwise become -1 in numeric columns.
            if (columnType == typeof(byte)) return (byte)(flag ? 1 : 0);
            if (columnType == typeof(short)) return (short)(flag ? 1 : 0);
            if (columnType == typeof(int)) return flag ? 1 : 0;
            if (columnType == typeof(long)) return flag ? 1L : 0L;
        }
        return value;
    }

    public static DateTime? ReadStartDate(OleDbConnection connection)
    {
        var schema = Inspect(connection);
        foreach (var table in new[] { "tblDatabaseInfo", "tblInfo", "tblDatabaseDetails" })
        {
            if (!schema.TryGetValue(table, out var cols) ||
                !cols.Contains("GameStartMonth", StringComparer.OrdinalIgnoreCase) ||
                !cols.Contains("GameStartYear", StringComparer.OrdinalIgnoreCase)) continue;
            using var cmd = connection.CreateCommand();
            cmd.CommandText = $"SELECT [GameStartMonth], [GameStartYear] FROM {Quote(table)}";
            using var r = cmd.ExecuteReader();
            if (!r.Read() || r.IsDBNull(0) || r.IsDBNull(1)) return null;
            var month = Convert.ToInt32(r.GetValue(0), CultureInfo.InvariantCulture);
            var year = Convert.ToInt32(r.GetValue(1), CultureInfo.InvariantCulture);
            if (r.Read() || month is < 1 or > 12 || year is < 1 or > 9999) return null;
            return new DateTime(year, month, 1);
        }
        return null;
    }
}
