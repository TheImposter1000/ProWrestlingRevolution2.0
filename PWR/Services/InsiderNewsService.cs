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
// One record per completed show. Identity and date are retained for a future show report, not displayed in the news list.
public sealed record InsiderResult(string Name, DateTime? ShowDate = null, int? ShowHistoryUid = null);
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

        var results = CompletedShows(Read("tblShowHistory").Select(r =>
        {
            var name = Text(r, "ShowName");
            if (name.Length == 0) name = Text(r, "RecordName");
            return new InsiderResult(name, Date(r, "ShowDate"), Int(r, "UID"));
        }), date);
        var dateText = date?.ToString("dddd dd MMMM yyyy", CultureInfo.InvariantCulture) ?? "Game date unavailable";
        return new InsiderSnapshot(dateText, stories, results);
    }

    // Keep every completed show occurrence in date order for the scrollable list.
    // Do not join match history, manufacture match summaries, or limit the list to three shows.
    public static IReadOnlyList<InsiderResult> CompletedShows(IEnumerable<InsiderResult> shows, DateTime? currentGameDate) =>
        shows.Where(show => !string.IsNullOrWhiteSpace(show.Name) &&
                            show.ShowDate is DateTime played &&
                            (currentGameDate is null || played.Date <= currentGameDate.Value.Date))
             .OrderByDescending(show => show.ShowDate)
             .ThenByDescending(show => show.ShowHistoryUid)
             .ToArray();

    private static bool Has(Row? row, string key) => row is not null && row.ContainsKey(key);
    private static object? Value(Row? row, string key) => row is not null && row.TryGetValue(key, out var value) ? value : null;
    private static string Text(Row? row, string key) => Convert.ToString(Value(row, key), CultureInfo.InvariantCulture)?.Trim() ?? "";
    private static int? Int(Row? row, string key) => int.TryParse(Text(row, key), NumberStyles.Integer, CultureInfo.InvariantCulture, out var n) ? n : null;
    private static DateTime? Date(Row? row, string key) => Value(row, key) is DateTime value && value.Year > 1900 ? value : null;
    private static bool Bool(Row? row, string key) => Value(row, key) is true || Int(row, key) is 1 or -1;
}
