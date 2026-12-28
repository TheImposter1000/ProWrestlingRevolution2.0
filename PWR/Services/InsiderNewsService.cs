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

public sealed record InsiderStory(string Title, string Body, string PortraitName = "",
    string Caption = "", ImageSource? Portrait = null)
{
    public int Number { get; init; }
    public InsiderFeaturedWorker? FeaturedWorker { get; init; }
    public string HeadlineText => $"{Number}. {Title}";
}
public sealed record InsiderEra(DateTime? Date, string DatabaseTitle, string Description,
    int? ActiveWorkers, int? ActiveCompanies);
public sealed record InsiderPower500Entry(int RankingYear, int RankingPosition, int WorkerUid);
public sealed record InsiderFeaturedWorker(int WorkerUid, string Name, string Biography,
    IReadOnlyList<string> CompanyNames, IReadOnlyList<string> TitleNames, ImageSource? Portrait = null)
{
    public string Caption => CompanyNames.Count > 0
        ? string.Join(" / ", CompanyNames).ToUpperInvariant()
        : "POWER 500 #1";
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
        var era = new InsiderEra(date, Text(info, "DatabaseTitle"), Text(info, "Description"),
            workerCountKnown ? activeWorkers : null, companyCountKnown ? activeCompanies : null);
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
            "Welcome to PWR Insider, your source for professional wrestling news, show results, rankings, championship histories and industry developments. Follow the promotions and personalities shaping the wrestling world as events unfold.");

        var eraText = era.Date is DateTime date
            ? $"As the calendar reaches {date.ToString("MMMM yyyy", CultureInfo.InvariantCulture)}, PWR Insider takes a look at the state of professional wrestling."
            : "PWR Insider takes a look at the state of professional wrestling.";
        if (!string.IsNullOrWhiteSpace(era.DatabaseTitle))
            eraText += $" This era is represented by {era.DatabaseTitle}.";
        if (era.ActiveWorkers is int workerCount && era.ActiveCompanies is int companyCount)
            eraText += $" The industry currently features {workerCount:N0} active workers across {companyCount:N0} active promotions.";
        else if (era.ActiveWorkers is int workersKnown)
            eraText += $" The industry currently features {workersKnown:N0} active workers.";
        else if (era.ActiveCompanies is int companiesKnown)
            eraText += $" The industry currently features {companiesKnown:N0} active promotions.";
        if (!string.IsNullOrWhiteSpace(era.Description))
            eraText += "\n\n" + era.Description.Trim();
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
            var text = $"{leader.Name} takes the spotlight as the number one ranked wrestler in the {edition} Power 500, the latest edition recorded for the current era.";
            if (leader.CompanyNames.Count > 0)
                text += $" Their listed company affiliations include {string.Join(", ", leader.CompanyNames)}.";
            if (leader.TitleNames.Count > 0)
                text += $" They currently hold {string.Join(", ", leader.TitleNames)}.";
            if (!string.IsNullOrWhiteSpace(leader.Biography))
                text += "\n\n" + leader.Biography.Trim();
            face = new InsiderStory("The Face of Wrestling", text, leader.Name.ToUpperInvariant(), leader.Caption, leader.Portrait)
                { FeaturedWorker = leader };
        }
        else
        {
            var text = year is int recordedYear
                ? $"The {recordedYear} Power 500 is on record, but its number one wrestler could not be verified. PWR Insider will feature the recorded leader once that ranking is available."
                : "No Power 500 edition is available for the current era. PWR Insider will feature the number one ranked wrestler once an official edition is recorded.";
            face = new InsiderStory("The Face of Wrestling", text);
        }

        return [welcome, state, face];
    }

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
