using System;
using System.Collections.Generic;
using System.Data;
using System.Data.OleDb;
using System.Globalization;
using System.Linq;
using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace PWR.Services;

public sealed record InsiderStory(string Title, string Body, ImageSource? Portrait = null)
{
    public int Number { get; init; }
    public InsiderFeaturedWorker? FeaturedWorker { get; init; }
    public string HeadlineText => $"{Number}. {Title}";
}
public sealed record InsiderEra(DateTime? Date, int? ActiveWorkers, int? ActiveCompanies,
    int? RisingMarkets = null, int? FallingMarkets = null);
public sealed record InsiderPower500Entry(int RankingYear, int RankingPosition, int WorkerUid);
public sealed record InsiderFeaturedWorker(int WorkerUid, string Name, string Biography,
    IReadOnlyList<string> CompanyNames, IReadOnlyList<string> TitleNames, ImageSource? Portrait = null)
{
    public string ProfileText => string.Join("\n\n", new[]
    {
        CompanyNames.Count > 0 ? "Company affiliations: " + string.Join(", ", CompanyNames) : "",
        TitleNames.Count > 0 ? "Current championships: " + string.Join(", ", TitleNames) : "",
        string.IsNullOrWhiteSpace(Biography) ? "No biography recorded." : Biography
    }.Where(line => line.Length > 0));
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

    public static InsiderSnapshot Load(string saveDatabasePath, string? databaseFolderName = null)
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
        // These are the supported metadata tables used by the existing Database Details editor.
        var info = Read("tblDatabaseInfo").FirstOrDefault()
            ?? Read("tblInfo").FirstOrDefault()
            ?? Read("tblDatabaseDetails").FirstOrDefault();
        DateTime? date = Date(gameInfo, "CurrentGameDate") ?? Date(gameInfo, "GameStartDate");
        if (date is null)
        {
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
        // The industry article uses actual in-world conditions, not the database's
        // editor-facing name or a pasted metadata description.
        var markets = Read("tblGameAreaStatus")
            .Where(row => Bool(row, "ActiveArea") && Int(row, "WrestlingIndustry") is >= 1 and <= 100 &&
                (Value(row, "IndustryRising") is bool || Int(row, "IndustryRising") is 0 or 1 or -1))
            .ToArray();
        var risingMarkets = markets.Count(row => Bool(row, "IndustryRising"));
        var era = new InsiderEra(date,
            workerCountKnown ? activeWorkers : null, companyCountKnown ? activeCompanies : null,
            markets.Length > 0 ? risingMarkets : null,
            markets.Length > 0 ? markets.Length - risingMarkets : null);
        var rankings = Read("tblPower500")
            .Select(row => new InsiderPower500Entry(Int(row, "RankingYear") ?? 0,
                Int(row, "RankingPosition") ?? 0, Int(row, "WorkerUID") ?? 0)).ToArray();

        InsiderFeaturedWorker? FindWorker(int uid)
        {
            var worker = workers.FirstOrDefault(row => Int(row, "WorkerUID") == uid);
            var name = Text(worker, "Name");
            if (worker is null || name.Length == 0) return null;
            var bio = Read("tblWorkerBio").FirstOrDefault(row => Int(row, "WorkerUID") == uid);
            var employerIds = Read("tblContract")
                .Where(row => Int(row, "Employee") == uid &&
                    (Date(row, "ContractBegins") is not DateTime begins || date is null || begins.Date <= date.Value.Date))
                .Select(row => Int(row, "Employer")).Where(id => id is > 0).ToHashSet();
            var affiliations = companies.Where(row => employerIds.Contains(Int(row, "FedUID")))
                .Select(row => Text(row, "Name")).Where(value => value.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(value => value).ToArray();
            var titles = Read("tblTitleBelt")
                .Where(row => Int(row, "Status") == 1 &&
                    new[] { "Holder1", "Holder2", "Holder3" }.Any(key => Int(row, key) == uid))
                .Select(row => Text(row, "TitleName")).Where(value => value.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(value => value).ToArray();
            var pictureFolder = Text(gameInfo, "PictureFolder");
            if (pictureFolder.Length == 0) pictureFolder = Text(info, "PictureFolder");
            if (pictureFolder.Length == 0) pictureFolder = databaseFolderName ?? "";
            var picture = Text(worker, "Picture");
            var path = AvatarSelectionService.ResolveWorkerPicturePath(Path.GetFileName(picture), Path.GetFileName(pictureFolder));
            return new InsiderFeaturedWorker(uid, name, Text(bio, "Profile"), affiliations, titles, LoadPortrait(path));
        }

        var stories = BuildStartingStories(era, rankings, FindWorker);

        var results = CompletedShows(Read("tblShowHistory").Select(r =>
        {
            var name = Text(r, "ShowName");
            if (name.Length == 0) name = Text(r, "RecordName");
            return new InsiderResult(name, Date(r, "ShowDate"), Int(r, "UID"));
        }), date);
        var dateText = date?.ToString("dddd dd MMMM yyyy", CultureInfo.InvariantCulture) ?? "Game date unavailable";
        return new InsiderSnapshot(dateText, stories, results);
    }

    /// <summary>The three approved starter articles; deterministic, no ranking generation or MDB writes.</summary>
    public static IReadOnlyList<InsiderStory> BuildStartingStories(InsiderEra era,
        IEnumerable<InsiderPower500Entry> rankings, Func<int, InsiderFeaturedWorker?> findWorker)
    {
        var welcome = new InsiderStory("Your #1 Wrestling Resource",
            "Welcome to PWR Insider. From the biggest stories in professional wrestling to the latest results around the world, we're here to keep you up to date with the people and promotions shaping the industry.\n\nFollow our coverage of breaking news, major events, championship histories and the annual Power 500.");

        var dateText = era.Date is DateTime date
            ? "As of " + date.ToString("MMMM yyyy", CultureInfo.InvariantCulture) + ", "
            : "Currently, ";
        var eraText = (era.ActiveWorkers, era.ActiveCompanies) switch
        {
            (int workers, int companies) => $"{dateText}professional wrestling has {workers:N0} active workers and {companies:N0} active promotions around the world.",
            (int workers, null) => $"{dateText}there are {workers:N0} active workers in professional wrestling.",
            (null, int companies) => $"{dateText}{companies:N0} promotions are active around the world.",
            _ => era.Date is DateTime currentDate
                ? $"PWR Insider takes a look at the wrestling landscape in {currentDate.ToString("MMMM yyyy", CultureInfo.InvariantCulture)}."
                : "PWR Insider takes a look at the state of professional wrestling around the world."
        };
        if (era.RisingMarkets is int rising && era.FallingMarkets is int falling)
        {
            if (rising > 0 && falling > 0)
                eraText += $"\n\nIndustry conditions are improving in {MarketCount(rising)}, while {MarketCount(falling)} {(falling == 1 ? "is" : "are")} experiencing a downturn.";
            else if (rising > 0)
                eraText += $"\n\nThe wrestling industry is gaining ground in {MarketCount(rising)}.";
            else if (falling > 0)
                eraText += $"\n\nThe industry faces declining conditions in {MarketCount(falling)}.";
        }
        var state = new InsiderStory("The State of the Wrestling Industry", eraText);

        // The editor stores an edition year, not a publication date. Never select
        // a future edition or invent a #1 using popularity, skills or a lower rank.
        InsiderPower500Entry[] eligible = era.Date is DateTime current
            ? rankings.Where(entry => entry.RankingYear >= 1900 && entry.RankingYear <= current.Year &&
                entry.RankingPosition is >= 1 and <= 500).ToArray()
            : [];
        var year = eligible.Length == 0 ? (int?)null : eligible.Max(entry => entry.RankingYear);
        var leaders = eligible.Where(entry => entry.RankingYear == year && entry.RankingPosition == 1)
            .Select(entry => entry.WorkerUid).Distinct().ToArray();
        InsiderStory face;
        if (year is int edition && leaders.Length == 1 && leaders[0] > 0 &&
            findWorker(leaders[0]) is { } leader && !string.IsNullOrWhiteSpace(leader.Name))
        {
            var text = $"{leader.Name} has been named the number one wrestler in the {edition} Power 500.";
            if (leader.CompanyNames.Count == 1)
            {
                text += leader.TitleNames.Count > 0
                    ? $" The {leader.CompanyNames[0]} standout currently holds the {JoinNames(leader.TitleNames)}."
                    : $" The wrestler competes for {leader.CompanyNames[0]}.";
            }
            else if (leader.CompanyNames.Count > 1)
            {
                text += $" The wrestler competes for {JoinNames(leader.CompanyNames)}.";
                if (leader.TitleNames.Count > 0)
                    text += $" The wrestler also holds the {JoinNames(leader.TitleNames)}.";
            }
            else if (leader.TitleNames.Count > 0)
                text += $" The top-ranked wrestler currently holds the {JoinNames(leader.TitleNames)}.";
            // A biography belongs in the worker profile, not pasted into a news report.
            face = new InsiderStory("The Face of Wrestling", text, leader.Portrait)
                { FeaturedWorker = leader };
        }
        else
        {
            var text = year is int recordedYear
                ? $"The number one position in the {recordedYear} Power 500 has not yet been confirmed. We will bring you the news when the top spot is announced."
                : "The latest Power 500 rankings are not yet available. We will bring you the results as soon as the standings are announced.";
            face = new InsiderStory("The Face of Wrestling", text);
        }

        return [welcome, state, face];
    }

    private static string MarketCount(int count) => count == 1 ? "one region" : $"{count:N0} regions";

    private static string JoinNames(IReadOnlyList<string> values) => values.Count switch
    {
        0 => "",
        1 => values[0],
        2 => values[0] + " and " + values[1],
        _ => string.Join(", ", values.Take(values.Count - 1)) + " and " + values[^1]
    };

    internal static ImageSource? LoadPortrait(string file)
    {
        if (string.IsNullOrWhiteSpace(file) || !File.Exists(file)) return null;
        try
        {
            using var stream = File.OpenRead(file);
            var image = BitmapFrame.Create(stream, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
            image.Freeze();
            return image;
        }
        catch (IOException) { return null; }
        catch (NotSupportedException) { return null; }
        catch (FileFormatException) { return null; }
        catch (UnauthorizedAccessException) { return null; }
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
