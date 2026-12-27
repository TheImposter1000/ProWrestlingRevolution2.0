using System;
using System.Collections.Generic;
using System.Data.OleDb;
using System.Globalization;
using System.Linq;
using PWR.Database;

namespace PWR.Services;

/// <summary>
/// Shared name-suggestion service backed by the five tblGenerate* tables in the active database:
/// tblGenerateName, tblGenerateShow, tblGenerateStable, tblGenerateTeam, and tblGenerateTitle.
/// </summary>
public static class NameSuggestionService
{
    private static readonly Random Rng = new();

    private static readonly Dictionary<string, string> NationalityToGroupColumn = new(StringComparer.OrdinalIgnoreCase)
    {
        ["American"] = "AmericanCanadian",
        ["Canadian"] = "AmericanCanadian",
        ["Japanese"] = "Japanese",
        ["Mexican"] = "Mexican",
        ["English"] = "English",
        ["British"] = "English",
        ["Scottish"] = "Scottish",
        ["Welsh"] = "Welsh",
        ["Irish"] = "Irish",
        ["Northern Irish"] = "Irish",
        ["Australian"] = "Oceanic",
        ["New Zealander"] = "Oceanic",
        ["Samoan"] = "Polynesian",
        ["Tongan"] = "Polynesian",
        ["Hawaiian"] = "Polynesian",
        ["Brazilian"] = "Brazilian",
        ["Argentine"] = "SouthAmerican",
        ["Chilean"] = "SouthAmerican",
        ["Colombian"] = "SouthAmerican",
        ["Peruvian"] = "SouthAmerican",
        ["Venezuelan"] = "SouthAmerican",
        ["Puerto Rican"] = "Caribbean",
        ["Jamaican"] = "Caribbean",
        ["Cuban"] = "Caribbean",
        ["Dominican"] = "Caribbean",
        ["French"] = "French",
        ["Italian"] = "Italian",
        ["Dutch"] = "Dutch",
        ["German"] = "German",
        ["Austrian"] = "German",
        ["Swiss"] = "German",
        ["Spanish"] = "Spanish",
        ["Croatian"] = "Balkan",
        ["Serbian"] = "Balkan",
        ["Bulgarian"] = "Balkan",
        ["Turkish"] = "Turkish",
        ["Greek"] = "Greek",
        ["Swedish"] = "Swedish",
        ["Polish"] = "Polish",
        ["Norwegian"] = "Norwegian",
        ["Finnish"] = "Finnish",
        ["Danish"] = "Danish",
        ["Czech"] = "Czech",
        ["Slovak"] = "Czech",
        ["Filipino"] = "SouthEastAsian",
        ["Thai"] = "SouthEastAsian",
        ["Vietnamese"] = "SouthEastAsian",
        ["Hungarian"] = "Hungarian",
        ["Indian"] = "Indian",
        ["Romanian"] = "Romanian",
        ["Belgian"] = "Belgian",
        ["Icelandic"] = "Icelandic",
        ["Estonian"] = "Baltic",
        ["Latvian"] = "Baltic",
        ["Lithuanian"] = "Baltic",
        ["Portuguese"] = "Portuguese",
        ["Chinese"] = "Chinese",
        ["Korean"] = "Korean",
        ["South Korean"] = "Korean",
        ["Iranian"] = "Iranian",
        ["Russian"] = "Russian",
        ["Ukrainian"] = "EasternSlavic",
        ["Pakistani"] = "Pakistani",
        ["Bangladeshi"] = "Bangladeshi",
        ["Sri Lankan"] = "SriLankan",
        ["Nepalese"] = "Nepalese",
        ["Egyptian"] = "NorthAfrican",
        ["South African"] = "SouthernAfrican",
        ["Fijian"] = "Melanesian",
        ["Israeli"] = "Israeli",
        ["Maltese"] = "Maltese"
    };

    private static OleDbConnection OpenReadConnection(string databasePath)
    {
        var builder = new OleDbConnectionStringBuilder
        {
            Provider = "Microsoft.ACE.OLEDB.12.0",
            DataSource = AccessDatabaseService.ValidateMdbPath(databasePath)
        };
        builder["Mode"] = "Read";
        var connection = new OleDbConnection(builder.ConnectionString);
        connection.Open();
        return connection;
    }

    public static string? SuggestWorkerName(
        string databasePath,
        bool isFemale,
        string? nationalityLabel = null,
        string? currentName = null)
    {
        string? groupCol = null;
        if (!string.IsNullOrWhiteSpace(nationalityLabel)
            && NationalityToGroupColumn.TryGetValue(nationalityLabel.Trim(), out var mapped))
        {
            groupCol = mapped;
        }

        using var connection = OpenReadConnection(databasePath);

        var firstCol = isFemale ? "FemaleFirstName" : "MaleFirstName";
        var lastCol = isFemale ? "FemaleSurname" : "MaleSurname";

        var firstNames = QueryWorkerNamePool(connection, firstCol, groupCol, regularOnly: true);
        var surnames = QueryWorkerNamePool(connection, lastCol, groupCol, regularOnly: true);
        var singles = QueryWorkerNamePool(connection, firstCol, groupCol, regularOnly: false);

        if (firstNames.Count == 0 && groupCol is not null)
            firstNames = QueryWorkerNamePool(connection, firstCol, null, regularOnly: true);
        if (surnames.Count == 0 && groupCol is not null)
            surnames = QueryWorkerNamePool(connection, lastCol, null, regularOnly: true);
        if (singles.Count == 0 && groupCol is not null)
            singles = QueryWorkerNamePool(connection, firstCol, null, regularOnly: false);

        if (firstNames.Count > 0 && surnames.Count > 0)
        {
            for (var attempt = 0; attempt < 8; attempt++)
            {
                var candidate = $"{Pick(firstNames)} {Pick(surnames)}";
                if (!string.Equals(candidate, currentName, StringComparison.OrdinalIgnoreCase))
                    return candidate;
            }
            return $"{Pick(firstNames)} {Pick(surnames)}";
        }

        if (singles.Count > 0)
            return PickDistinct(singles, currentName);

        // Final fallback: any name in tblGenerateName
        var any = QuerySingleTextColumn(connection, "SELECT [Name] FROM [tblGenerateName]");
        return any.Count > 0 ? PickDistinct(any, currentName) : null;
    }

    public static string? SuggestShowName(
        string databasePath,
        bool forEvent,
        bool forTV,
        string? currentName = null)
    {
        using var connection = OpenReadConnection(databasePath);

        var where = new List<string>();
        if (forEvent && !forTV) where.Add("[ForEvent] = True");
        else if (forTV && !forEvent) where.Add("[ForTV] = True");
        else if (forEvent && forTV) where.Add("([ForEvent] = True OR [ForTV] = True)");

        var sql = where.Count > 0
            ? $"SELECT [Name] FROM [tblGenerateShow] WHERE {string.Join(" AND ", where)}"
            : "SELECT [Name] FROM [tblGenerateShow]";

        var pool = QuerySingleTextColumn(connection, sql);
        if (pool.Count == 0 && where.Count > 0)
            pool = QuerySingleTextColumn(connection, "SELECT [Name] FROM [tblGenerateShow]");

        return pool.Count > 0 ? PickDistinct(pool, currentName) : null;
    }

    public static string? SuggestStableName(
        string databasePath,
        int? dispositionCode = null,
        int? genderLimitCode = null,
        string? currentName = null)
    {
        using var connection = OpenReadConnection(databasePath);

        var where = new List<string>();
        if (dispositionCode == 1) where.Add("[Face] = True");
        else if (dispositionCode == 2) where.Add("[Heel] = True");

        if (genderLimitCode == 1) where.Add("[StableMale] = True");
        else if (genderLimitCode == 2) where.Add("[StableFemale] = True");

        var sql = where.Count > 0
            ? $"SELECT [Name] FROM [tblGenerateStable] WHERE {string.Join(" AND ", where)}"
            : "SELECT [Name] FROM [tblGenerateStable]";

        var pool = QuerySingleTextColumn(connection, sql);
        if (pool.Count == 0 && where.Count > 0)
            pool = QuerySingleTextColumn(connection, "SELECT [Name] FROM [tblGenerateStable]");

        return pool.Count > 0 ? PickDistinct(pool, currentName) : null;
    }

    public static string? SuggestTagTeamName(
        string databasePath,
        int? genderLimitCode = null,
        string? currentName = null)
    {
        using var connection = OpenReadConnection(databasePath);

        var where = new List<string>();
        if (genderLimitCode == 1) where.Add("[TeamNameMale] = True");
        else if (genderLimitCode == 2) where.Add("[TeamNameFemale] = True");

        var sql = where.Count > 0
            ? $"SELECT [Name] FROM [tblGenerateTeam] WHERE {string.Join(" AND ", where)}"
            : "SELECT [Name] FROM [tblGenerateTeam]";

        var pool = QuerySingleTextColumn(connection, sql);
        if (pool.Count == 0 && where.Count > 0)
            pool = QuerySingleTextColumn(connection, "SELECT [Name] FROM [tblGenerateTeam]");

        return pool.Count > 0 ? PickDistinct(pool, currentName) : null;
    }

    public static string? SuggestTitleName(
        string databasePath,
        int? titleTypeCode = null,
        int? titleLevelCode = null,
        string? companyInitials = null,
        string? currentName = null)
    {
        using var connection = OpenReadConnection(databasePath);

        var where = new List<string>();
        if (titleTypeCode == 1) where.Add("[Singles] = True");
        else if (titleTypeCode == 2) where.Add("[TagTeam] = True");
        else if (titleTypeCode == 3) where.Add("[Trios] = True");

        if (titleLevelCode == 1) where.Add("[Primary] = True");
        else if (titleLevelCode == 2) where.Add("[Secondary] = True");
        else if (titleLevelCode == 3) where.Add("[Tertiary] = True");

        var sql = where.Count > 0
            ? $"SELECT [TitleName], [Postfix] FROM [tblGenerateTitle] WHERE {string.Join(" AND ", where)}"
            : "SELECT [TitleName], [Postfix] FROM [tblGenerateTitle]";

        var pool = QueryTitleRows(connection, sql);
        if (pool.Count == 0 && where.Count > 0)
            pool = QueryTitleRows(connection, "SELECT [TitleName], [Postfix] FROM [tblGenerateTitle]");

        if (pool.Count == 0) return null;

        var formatted = pool.Select(row =>
            row.Postfix && !string.IsNullOrWhiteSpace(companyInitials)
                ? $"{companyInitials.Trim()} {row.TitleName}"
                : row.TitleName).ToList();

        return PickDistinct(formatted, currentName);
    }

    private static List<string> QueryWorkerNamePool(
        OleDbConnection connection,
        string flagColumn,
        string? groupColumn,
        bool regularOnly)
    {
        var where = new List<string> { $"[{flagColumn}] = True" };
        if (regularOnly) where.Add("([NameType] = 1 OR [NameType] IS NULL)");
        if (!string.IsNullOrWhiteSpace(groupColumn)) where.Add($"[{groupColumn}] = True");

        var sql = $"SELECT [Name] FROM [tblGenerateName] WHERE {string.Join(" AND ", where)}";
        return QuerySingleTextColumn(connection, sql);
    }

    private static List<string> QuerySingleTextColumn(OleDbConnection connection, string sql)
    {
        var result = new List<string>();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = sql;
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            if (reader.IsDBNull(0)) continue;
            var val = Convert.ToString(reader.GetValue(0), CultureInfo.InvariantCulture)?.Trim();
            if (!string.IsNullOrWhiteSpace(val))
                result.Add(val);
        }
        return result;
    }

    private static List<(string TitleName, bool Postfix)> QueryTitleRows(OleDbConnection connection, string sql)
    {
        var result = new List<(string, bool)>();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = sql;
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            if (reader.IsDBNull(0)) continue;
            var name = Convert.ToString(reader.GetValue(0), CultureInfo.InvariantCulture)?.Trim();
            if (string.IsNullOrWhiteSpace(name)) continue;
            var postfix = !reader.IsDBNull(1) && Convert.ToBoolean(reader.GetValue(1), CultureInfo.InvariantCulture);
            result.Add((name, postfix));
        }
        return result;
    }

    private static string Pick(IReadOnlyList<string> items) => items[Rng.Next(items.Count)];

    private static string PickDistinct(IReadOnlyList<string> items, string? currentName)
    {
        if (items.Count <= 1 || string.IsNullOrWhiteSpace(currentName))
            return Pick(items);

        for (var attempt = 0; attempt < 8; attempt++)
        {
            var candidate = Pick(items);
            if (!string.Equals(candidate, currentName, StringComparison.OrdinalIgnoreCase))
                return candidate;
        }
        return Pick(items);
    }
}