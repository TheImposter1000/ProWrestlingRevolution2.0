using System;
using System.Collections.Generic;
using System.Data;
using System.Data.OleDb;
using System.Globalization;
using System.Linq;
using System.Windows.Media;

namespace PWR.Services;

public sealed record InsiderStory(string Title, string Body, string PortraitName = "",
    string Caption = "", ImageSource? Portrait = null)
{
    public int Number { get; init; }
    public string HeadlineText => $"{Number}. {Title}";
}
public sealed record InsiderResult(string Name, string Description, string Rating);
public sealed record InsiderSnapshot(string DateText, IReadOnlyList<InsiderStory> Stories,
    IReadOnlyList<InsiderResult> Results);

/// <summary>Read-only projection of verified source records. No news generation, phase-code
/// assumptions, game advancement, ownership assignments or database writes.</summary>
public static class InsiderNewsService
{
    private sealed class Row : Dictionary<string, object?>
    {
        public Row() : base(StringComparer.OrdinalIgnoreCase) { }
    }

    public static InsiderSnapshot Load(string saveDatabasePath)
    {
        var builder = new OleDbConnectionStringBuilder
        {
            Provider = "Microsoft.ACE.OLEDB.12.0",
            DataSource = saveDatabasePath
        };
        builder["Mode"] = "Read";
        using var connection = new OleDbConnection(builder.ConnectionString);
        connection.Open();
        var schema = connection.GetSchema("Tables").Rows.Cast<DataRow>()
            .Select(r => Convert.ToString(r["TABLE_NAME"]) ?? "")
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        List<Row> Read(string table)
        {
            var rows = new List<Row>();
            if (!schema.Contains(table)) return rows;
            using var command = new OleDbCommand($"SELECT * FROM [{table}]", connection);
            using var reader = command.ExecuteReader();
            while (reader.Read())
            {
                var row = new Row();
                for (int i = 0; i < reader.FieldCount; i++)
                    row[reader.GetName(i)] = reader.IsDBNull(i) ? null : reader.GetValue(i);
                rows.Add(row);
            }
            return rows;
        }

        // CurrentGameDate is a date, not a logical phase ordinal. GamePhase mapping
        // remains subject to PWR-GA-01; never guess whether the save is AM or PM.
        var gameInfo = Read("tblGameInfo").FirstOrDefault();
        DateTime? date = Date(gameInfo, "CurrentGameDate") ?? Date(gameInfo, "GameStartDate");
        if (date is null)
        {
            var info = Read("tblDatabaseInfo").FirstOrDefault();
            var month = Int(info, "GameStartMonth");
            var year = Int(info, "GameStartYear");
            if (month is >= 1 and <= 12 && year is >= 1900 and <= 2100)
                date = new DateTime(year.Value, month.Value, 1);
            else
                date = Date(info, "GameStartDate");
        }

        var workers = Read("tblWorker");
        var companies = Read("tblCompany");
        var activeWorkers = workers.Count(r => Has(r, "Active") && Bool(r, "Active") && !Bool(r, "Deceased"));
        var workerCountKnown = schema.Contains("tblWorker") && (workers.Count == 0 || workers.All(r => Has(r, "Active")));
        var companyCountKnown = schema.Contains("tblCompany") && date.HasValue &&
            (companies.Count == 0 || companies.All(r => Has(r, "CompanyOpens") && Has(r, "CompanyClosed")));
        var activeCompanies = companies.Count(r => !Bool(r, "CompanyClosed") &&
            (Date(r, "CompanyOpens") is not DateTime opens || opens.Date <= date?.Date) &&
            (Date(r, "CompanyClosed") is not DateTime closes || closes.Date > date?.Date));
        var body = "Welcome to PWR Insider, the official wrestling news network. Stay up to date with the latest wrestling news, show results, championship lineages and company rankings.";
        if (workerCountKnown && companyCountKnown)
            body += $" The current world contains {activeWorkers:N0} active workers and {activeCompanies:N0} active promotions.";
        // The supplied welcome article is UI text; other mockup headlines are
        // design-time only. The save's news/ticker mapping is not approved.
        var stories = new[] { new InsiderStory("Your #1 Wrestling Resource", body) };

        var names = workers.Where(r => Int(r, "WorkerUID") is > 0)
            .GroupBy(r => Int(r, "WorkerUID")!.Value)
            .ToDictionary(g => g.Key, g => Text(g.First(), "Name"));
        var matches = Read("tblMatchHistory").Where(r => Int(r, "ShowHistory") is > 0)
            .ToLookup(r => Int(r, "ShowHistory")!.Value);
        string Worker(int? uid) => uid is int id && id > 0 && names.TryGetValue(id, out var name) ? name : "";
        var results = Read("tblShowHistory")
            .Where(r => Date(r, "ShowDate") is DateTime played && (date is null || played.Date <= date.Value.Date))
            .Where(r => Text(r, "ShowName").Length > 0 || Text(r, "RecordName").Length > 0)
            .OrderByDescending(r => Date(r, "ShowDate"))
            .ThenByDescending(r => Int(r, "UID"))
            .Take(3)
            .Select(r =>
            {
                var name = Text(r, "ShowName");
                if (name.Length == 0) name = Text(r, "RecordName");
                if (Int(r, "ShowType") == 2) name += " (TV)";
                var final = matches[Int(r, "UID") ?? 0]
                    .Where(m => Int(m, "MatchPlacement") == 2)
                    .OrderByDescending(m => Int(m, "MatchOrder")).FirstOrDefault();
                var detail = "Show held " + Date(r, "ShowDate")!.Value.ToString("dd MMM yyyy", CultureInfo.InvariantCulture);
                if (final is not null)
                {
                    var winner = Worker(Int(final, "Victor"));
                    var loser = Worker(Int(final, "Defeated"));
                    var record = Text(final, "RecordName");
                    if (winner.Length > 0 && loser.Length > 0 &&
                        Int(final, "MatchResult") is int resultCode && (resultCode is >= 1 and <= 6 or >= 11 and <= 15))
                        detail = $"Final match: {winner} def. {loser}";
                    else if (record.Length > 0) detail = "Final match: " + record;
                }
                var rating = Int(r, "OverallRating") is int score && score is >= 0 and <= 100
                    ? score.ToString(CultureInfo.InvariantCulture) : "—";
                return new InsiderResult(name, detail, rating);
            }).ToArray();
        var dateText = date?.ToString("dddd dd MMMM yyyy", CultureInfo.InvariantCulture) ?? "Game date unavailable";
        return new InsiderSnapshot(dateText, stories, results);
    }

    private static bool Has(Row? row, string key) => row is not null && row.ContainsKey(key);
    private static object? Value(Row? row, string key) => row is not null && row.TryGetValue(key, out var value) ? value : null;
    private static string Text(Row? row, string key) => Convert.ToString(Value(row, key), CultureInfo.InvariantCulture)?.Trim() ?? "";
    private static int? Int(Row? row, string key) => int.TryParse(Text(row, key), NumberStyles.Integer, CultureInfo.InvariantCulture, out var n) ? n : null;
    private static DateTime? Date(Row? row, string key) => Value(row, key) is DateTime value && value.Year > 1900 ? value : null;
    private static bool Bool(Row? row, string key) => Value(row, key) is true || Int(row, key) is 1 or -1;
}
