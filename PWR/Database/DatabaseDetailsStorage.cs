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
/// All supported layouts have one metadata row per participating table, except
/// the normalized tblGameAreaStatus table which stores one row per game area
/// (AreaUID, ActiveArea, Economy, EconomyRising, WrestlingIndustry, IndustryRising, YoungLion).
/// No table or column is created, dropped or migrated by this adapter.
/// </summary>
public static class DatabaseDetailsStorage
{
    public sealed record TableFields(string Table, IReadOnlyList<string> Columns);
    public sealed record Snapshot(IReadOnlyDictionary<string, object?> Values,
        IReadOnlyDictionary<string, bool> Exists, IReadOnlyList<TableFields> Layout);

    public sealed record MarketConditionRoll(byte Value, bool Rising);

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

    private static readonly string[] RequiredGameAreaStatusColumns =
    {
        "AreaUID", "ActiveArea", "Economy", "EconomyRising",
        "WrestlingIndustry", "IndustryRising", "YoungLion"
    };

    /// <summary>
    /// Converts a DatabaseDetails.MarketCondition code (0-6) into a numeric 1-100
    /// value and rising flag:
    ///   0 = Random (1-100, random direction)
    ///   1 = High and Rising (70-100, true)
    ///   2 = High and Falling (70-100, false)
    ///   3 = Average and Rising (35-69, true)
    ///   4 = Average and Falling (35-69, false)
    ///   5 = Low and Rising (1-34, true)
    ///   6 = Low and Falling (1-34, false)
    /// </summary>
    public static MarketConditionRoll RollMarketCondition(int presetCode, Random? rng = null)
    {
        var random = rng ?? Random.Shared;
        return presetCode switch
        {
            1 => new MarketConditionRoll((byte)random.Next(70, 101), true),
            2 => new MarketConditionRoll((byte)random.Next(70, 101), false),
            3 => new MarketConditionRoll((byte)random.Next(35, 70), true),
            4 => new MarketConditionRoll((byte)random.Next(35, 70), false),
            5 => new MarketConditionRoll((byte)random.Next(1, 35), true),
            6 => new MarketConditionRoll((byte)random.Next(1, 35), false),
            _ => new MarketConditionRoll((byte)random.Next(1, 101), random.Next(2) == 1)
        };
    }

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
            // When tblInfo holds all 69 columns and tblGameAreaStatus is the normalized
            // 7-column table (AreaUID, ActiveArea, Economy, ...), read/write tblInfo directly
            // and sync tblGameAreaStatus on Save.
            if (Columns.All(c => Has("tblInfo", c)) &&
                RequiredGameAreaStatusColumns.All(c => Has("tblGameAreaStatus", c)))
            {
                return Single("tblInfo");
            }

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
        var schema = Inspect(connection);
        var layout = ResolveLayout(schema);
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

            // If the normalized 7-column tblGameAreaStatus table is present, auto-sync
            // each game area's ActiveArea, rolled Economy (1-100) and WrestlingIndustry (1-100)
            // values plus their Rising flags from the saved tblInfo presets.
            if (schema.TryGetValue("tblGameAreaStatus", out var statusCols) &&
                RequiredGameAreaStatusColumns.All(c => statusCols.Contains(c, StringComparer.OrdinalIgnoreCase)))
            {
                SyncGameAreaStatus(connection, tx, original.Values, values);
            }

            tx.Commit();
        }
        catch
        {
            tx.Rollback();
            throw;
        }
    }

    private static void SyncGameAreaStatus(
        OleDbConnection connection,
        OleDbTransaction tx,
        IReadOnlyDictionary<string, object?> originalValues,
        IReadOnlyDictionary<string, object?> changedValues)
    {
        var existingAreaIds = new HashSet<int>();
        using (var existingCmd = connection.CreateCommand())
        {
            existingCmd.Transaction = tx;
            existingCmd.CommandText = "SELECT [AreaUID] FROM [tblGameAreaStatus]";
            using var reader = existingCmd.ExecuteReader();
            while (reader.Read())
            {
                if (!reader.IsDBNull(0))
                    existingAreaIds.Add(Convert.ToInt32(reader.GetValue(0), CultureInfo.InvariantCulture));
            }
        }

        object? GetEffectiveValue(string column, object? fallback)
        {
            if (changedValues.TryGetValue(column, out var updated)) return updated;
            if (originalValues.TryGetValue(column, out var orig) && orig is not null) return orig;
            return fallback;
        }

        for (var i = 0; i < AreaDefinitions.Count; i++)
        {
            var area = AreaDefinitions[i];
            var areaUid = i + 1;

            var activeKey = area.Prefix + "AreaStatus";
            var industryKey = area.Prefix + "IndustryLevel";
            var economyKey = area.Prefix + "EconomyLevel";

            var rowExists = existingAreaIds.Contains(areaUid);
            var anyChanged = changedValues.ContainsKey(activeKey) ||
                             changedValues.ContainsKey(industryKey) ||
                             changedValues.ContainsKey(economyKey);

            // Only insert missing rows or update rows whose preset changed.
            if (rowExists && !anyChanged)
                continue;

            var isActive = Convert.ToBoolean(GetEffectiveValue(activeKey, area.DefaultActive), CultureInfo.InvariantCulture);
            var industryPreset = Convert.ToInt32(GetEffectiveValue(industryKey, 0), CultureInfo.InvariantCulture);
            var economyPreset = Convert.ToInt32(GetEffectiveValue(economyKey, 0), CultureInfo.InvariantCulture);

            var industryRoll = RollMarketCondition(industryPreset);
            var economyRoll = RollMarketCondition(economyPreset);

            using var cmd = connection.CreateCommand();
            cmd.Transaction = tx;
            if (rowExists)
            {
                cmd.CommandText =
                    "UPDATE [tblGameAreaStatus] " +
                    "SET [ActiveArea] = ?, [Economy] = ?, [EconomyRising] = ?, " +
                    "[WrestlingIndustry] = ?, [IndustryRising] = ? " +
                    "WHERE [AreaUID] = ?";
                cmd.Parameters.AddWithValue("@p0", isActive);
                cmd.Parameters.AddWithValue("@p1", economyRoll.Value);
                cmd.Parameters.AddWithValue("@p2", economyRoll.Rising);
                cmd.Parameters.AddWithValue("@p3", industryRoll.Value);
                cmd.Parameters.AddWithValue("@p4", industryRoll.Rising);
                cmd.Parameters.AddWithValue("@p5", areaUid);
            }
            else
            {
                cmd.CommandText =
                    "INSERT INTO [tblGameAreaStatus] " +
                    "([AreaUID], [ActiveArea], [Economy], [EconomyRising], [WrestlingIndustry], [IndustryRising], [YoungLion]) " +
                    "VALUES (?, ?, ?, ?, ?, ?, ?)";
                cmd.Parameters.AddWithValue("@p0", areaUid);
                cmd.Parameters.AddWithValue("@p1", isActive);
                cmd.Parameters.AddWithValue("@p2", economyRoll.Value);
                cmd.Parameters.AddWithValue("@p3", economyRoll.Rising);
                cmd.Parameters.AddWithValue("@p4", industryRoll.Value);
                cmd.Parameters.AddWithValue("@p5", industryRoll.Rising);
                cmd.Parameters.AddWithValue("@p6", false);
            }

            cmd.ExecuteNonQuery();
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